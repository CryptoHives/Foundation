// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Hash;

#if NET8_0_OR_GREATER

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

/// <summary>
/// BLAKE3 AVX-512 accelerated multi-chunk (chunk-parallel) compression.
/// </summary>
/// <remarks>
/// <para>
/// The 16-lane analogue of the AVX2 8-way kernel in
/// <c>Blake3State.Avx2.cs</c>: each of the 16 compression state words becomes
/// a <see cref="Vector512{UInt32}"/> where lane <c>j</c> holds that word's
/// value for chunk <c>j</c>, compressing 16 independent chunks (16 KB) per
/// batch. See the AVX2 file for the layout rationale; this file differs only
/// in width-specific details:
/// </para>
/// <para>
/// A 512-bit vector spans a full 64-byte block, so each chunk's block is a
/// single load and one 16×16 dword transpose replaces the two 8×8 passes.
/// Rotates use the native <see cref="Avx512F.RotateRight(Vector512{uint}, byte)"/>
/// (<c>vprord</c>) directly — no fallback needed since this path is only
/// dispatched when <see cref="Avx512F.IsSupported"/>.
/// </para>
/// </remarks>
internal unsafe partial struct Blake3State
{
    internal const int Avx512CounterVectors = 2;
    internal const int Avx512ChunksPerBatch = 16;
    internal const int Avx512BatchSizeBytes = Avx512ChunksPerBatch * ChunkSizeBytes;

    /// <summary>
    /// Tree level of one aligned 16-chunk batch: a subtree of 2^level chunks, which is what
    /// <see cref="PushSubtreeCv"/> takes. Must stay log2(<see cref="Avx512ChunksPerBatch"/>).
    /// </summary>
    internal const int Avx512BatchLevel = 4;

    // Lane i carries counter baseCounter + i, split into low and high halves. The high half comes
    // from the low half's carry rather than a branch, so no lane count appears in the arithmetic.
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void CounterVectors512(ulong baseCounter, out Vector512<uint> low, out Vector512<uint> high)
    {
#if NET10_0_OR_GREATER
        var lowBase = Vector512.Create((uint)baseCounter);
        low = lowBase + Vector512<uint>.Indices;
        high = Vector512.Create((uint)(baseCounter >> 32)) - Vector512.LessThan(low, lowBase);
#else
        low = Vector512.Create(
            (uint)(baseCounter + 0), (uint)(baseCounter + 1), (uint)(baseCounter + 2), (uint)(baseCounter + 3),
            (uint)(baseCounter + 4), (uint)(baseCounter + 5), (uint)(baseCounter + 6), (uint)(baseCounter + 7),
            (uint)(baseCounter + 8), (uint)(baseCounter + 9), (uint)(baseCounter + 10), (uint)(baseCounter + 11),
            (uint)(baseCounter + 12), (uint)(baseCounter + 13), (uint)(baseCounter + 14), (uint)(baseCounter + 15));
        high = Vector512.Create(
            (uint)((baseCounter + 0) >> 32), (uint)((baseCounter + 1) >> 32),
            (uint)((baseCounter + 2) >> 32), (uint)((baseCounter + 3) >> 32),
            (uint)((baseCounter + 4) >> 32), (uint)((baseCounter + 5) >> 32),
            (uint)((baseCounter + 6) >> 32), (uint)((baseCounter + 7) >> 32),
            (uint)((baseCounter + 8) >> 32), (uint)((baseCounter + 9) >> 32),
            (uint)((baseCounter + 10) >> 32), (uint)((baseCounter + 11) >> 32),
            (uint)((baseCounter + 12) >> 32), (uint)((baseCounter + 13) >> 32),
            (uint)((baseCounter + 14) >> 32), (uint)((baseCounter + 15) >> 32));
#endif
    }


    /// <summary>
    /// Runs every complete 64-chunk subtree group the remaining input allows, using this
    /// tier's 16-wide chunk kernel, and returns the advanced offset. See
    /// <see cref="CompressSubtreeGroupsAvx2"/> for why this is specialised per tier and
    /// why the loop tests length alone.
    /// </summary>
    /// <remarks>
    /// The reduction is the <em>8</em>-lane <see cref="ReduceChunkCvsToSubtreeCvAvx2"/>,
    /// not a 16-lane one: reduction width follows the widest available *parent* kernel,
    /// and there is no <c>CompressParents16Avx512</c>. The two widths are independent.
    /// </remarks>
    /// <param name="core">Pointer to the same instance as <see langword="this"/>.</param>
    /// <param name="srcPtr">Pointer to the start of the current <c>Append</c> call's input.</param>
    /// <param name="offset">Byte offset into <paramref name="srcPtr"/> where the first group starts.</param>
    /// <param name="length">Total length of the current <c>Append</c> call's input.</param>
    /// <param name="batchCvs">Caller-owned scratch buffer, at least 64 CVs (512 words) long.</param>
    /// <returns><paramref name="offset"/> advanced past every group compressed.</returns>
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private int CompressSubtreeGroupsAvx512(Blake3State* core, byte* srcPtr, int offset, int length, uint* batchCvs)
    {
        do
        {
            for (int b = 0; b < ChunksPerSubtreeGroup / Avx512ChunksPerBatch; b++)
            {
                CompressChunks16Avx512(
                    srcPtr + offset,
                    Avx512ChunksPerBatch,
                    core->_keyWords,
                    batchCvs + b * Avx512ChunksPerBatch * KeySizeWords,
                    _chunkCounter + (ulong)(b * Avx512ChunksPerBatch),
                    _baseFlags);
                offset += Avx512BatchSizeBytes;
            }

            if (offset == length)
            {
                ReduceChunkCvsToHalvesAvx2(batchCvs, core->_keyWords, ChunksPerSubtreeGroup, _baseFlags);
                DeferRightHalf(core, batchCvs, SubtreeGroupLevel - 1);
                break;
            }

            ReduceChunkCvsToSubtreeCvAvx2(core, batchCvs, core->_keyWords, ChunksPerSubtreeGroup, _baseFlags);
            PushSubtreeCv(core, batchCvs, SubtreeGroupLevel);
            _chunkCounter += ChunksPerSubtreeGroup;
        }
        while (length - offset >= ChunksPerSubtreeGroup * ChunkSizeBytes);

        return offset;
    }

    /// <summary>
    /// Compresses <paramref name="chunkCount"/> (9..16) independent, full (1024-byte) chunks with
    /// the 16-way kernel, writing their chaining values to <paramref name="outCvs"/> (chunk-major).
    /// </summary>
    /// <remarks>
    /// The 16-lane counterpart of <see cref="CompressChunks8Avx2"/>: each block's sixteen
    /// rows are read straight from the chunks by the transpose rather than staged in
    /// <c>m</c> first. Surplus lanes compress zero rows, so no load leaves the input.
    /// All 16 CV slots are written; those past <paramref name="chunkCount"/> are garbage.
    /// </remarks>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private static void CompressChunks16Avx512(byte* source, int chunkCount, uint* key, uint* outCvs, ulong baseCounter, uint baseFlags)
    {
        byte* scratch = stackalloc byte[Avx512ScratchBytes];
        Vector512<uint>* m = Avx512Scratch(scratch);
        Vector512<uint>* cv = m + BlockSizeWords;
        Vector512<uint>* counters = cv + KeySizeWords;

        CounterVectors512(baseCounter, out var counterLow, out var counterHigh);
        counters[0] = counterLow;
        counters[1] = counterHigh;

        for (int i = 0; i < KeySizeWords; i++)
        {
            cv[i] = Vector512.Create(key[i]);
        }

        uint middleFlags = baseFlags;
        uint endFlags = baseFlags | FlagChunkEnd;
        uint flags = baseFlags | FlagChunkStart;
        byte* blockBase = source;

        for (int blockIdx = 0; blockIdx < BlocksPerChunk; blockIdx++)
        {
            Transpose16x16Into(blockBase, ChunkSizeBytes, chunkCount, m);

            CompressVector512(cv, m, counters, flags);

            flags = (blockIdx >= BlocksPerChunk - 2) ? endFlags : middleFlags;
            blockBase += BlockSizeBytes;
        }

        UntransposeCvs8x16(cv, outCvs);
    }

    /// <summary>
    /// Compresses the 9-15 chunk tail left by the 16-chunk batch loop in one 16-lane pass and
    /// commits its CVs, returning the bytes consumed.
    /// </summary>
    /// <remarks>
    /// One 16-lane pass costs less than the 8-chunk batch plus the 8-lane partial pass that
    /// otherwise covers this range. Shorter tails stay with the AVX2 branch. When the input is
    /// final, a trailing partial chunk of more than one block rides in the next lane.
    /// </remarks>
    /// <param name="core">Pointer to the same instance as <see langword="this"/>.</param>
    /// <param name="srcPtr">Pointer to the start of the current <c>Append</c> call's input.</param>
    /// <param name="offset">Byte offset into <paramref name="srcPtr"/> where the tail starts.</param>
    /// <param name="length">Total length of the current <c>Append</c> call's input.</param>
    /// <param name="batchCvs">The caller's 64-CV scratch buffer.</param>
    /// <param name="isFinal">Whether no input follows this call.</param>
    /// <returns>The number of bytes consumed.</returns>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private int CommitPartialBatchAvx512(Blake3State* core, byte* srcPtr, int offset, int length, uint* batchCvs, bool isFinal)
    {
        int remaining = length - offset;
        int fullChunks = remaining / ChunkSizeBytes;
        Debug.Assert(fullChunks > Avx2ChunksPerBatch && fullChunks < Avx512ChunksPerBatch,
            "the 16-chunk batch loop leaves 9..15 chunks here");

        int tailBytes = remaining - (fullChunks * ChunkSizeBytes);
        if (isFinal && tailBytes > BlockSizeBytes)
        {
            int tailBlocks = (tailBytes - 1) / BlockSizeBytes;
            byte* tail = srcPtr + offset + (fullChunks * ChunkSizeBytes);
            uint* tailCv = stackalloc uint[KeySizeWords];

            CompressChunks16TailAvx512(
                srcPtr + offset, fullChunks, tailBlocks, core->_keyWords, batchCvs, tailCv, _chunkCounter, _baseFlags);
            FinishTailChunk(
                tail + (tailBlocks * BlockSizeBytes),
                tailBytes - (tailBlocks * BlockSizeBytes),
                tailCv,
                _chunkCounter + (ulong)fullChunks,
                batchCvs + (fullChunks * KeySizeWords));

            CommitPartialBatchCvsAvx2(core, batchCvs, fullChunks + 1, true);
            return remaining;
        }

        bool drainsRemainingInput = tailBytes == 0;

        CompressChunks16Avx512(
            srcPtr + offset, fullChunks, core->_keyWords, batchCvs, _chunkCounter, _baseFlags);

        CommitPartialBatchCvsAvx2(core, batchCvs, fullChunks, drainsRemainingInput);
        return fullChunks * ChunkSizeBytes;
    }

    /// <summary>
    /// <see cref="CompressChunks16Avx512"/> for <paramref name="chunkCount"/> full chunks plus a
    /// trailing partial chunk in the next lane, whose first <paramref name="tailBlocks"/> blocks
    /// are complete.
    /// </summary>
    /// <remarks>
    /// The partial chunk's lane takes part only while its blocks are complete, then reads zero
    /// rows, so no load leaves the input. Its chaining value is captured after the last
    /// complete block; the caller folds in the final, shorter block.
    /// </remarks>
    /// <param name="source">The full chunks, followed directly by the partial chunk.</param>
    /// <param name="chunkCount">Number of full chunks, 9..15.</param>
    /// <param name="tailBlocks">Complete blocks of the partial chunk, 1..15.</param>
    /// <param name="key">The 8-word key/IV words for this hash.</param>
    /// <param name="outCvs">Receives the full chunks' CVs; slots from <paramref name="chunkCount"/> on are garbage.</param>
    /// <param name="tailCv">Receives the partial chunk's CV after its complete blocks (8 words).</param>
    /// <param name="baseCounter">Index of the first chunk.</param>
    /// <param name="baseFlags">Mode flags for the chunk compressions.</param>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private static void CompressChunks16TailAvx512(
        byte* source, int chunkCount, int tailBlocks, uint* key, uint* outCvs, uint* tailCv, ulong baseCounter, uint baseFlags)
    {
        Debug.Assert(chunkCount > Avx2ChunksPerBatch && chunkCount < Avx512ChunksPerBatch, "the partial chunk needs a free lane");
        Debug.Assert(tailBlocks >= 1 && tailBlocks < BlocksPerChunk, "the partial chunk has 1..15 complete blocks");

        byte* scratch = stackalloc byte[Avx512ScratchBytes];
        Vector512<uint>* m = Avx512Scratch(scratch);
        Vector512<uint>* cv = m + BlockSizeWords;
        Vector512<uint>* counters = cv + KeySizeWords;

        CounterVectors512(baseCounter, out var counterLow, out var counterHigh);
        counters[0] = counterLow;
        counters[1] = counterHigh;

        for (int i = 0; i < KeySizeWords; i++)
        {
            cv[i] = Vector512.Create(key[i]);
        }

        uint middleFlags = baseFlags;
        uint endFlags = baseFlags | FlagChunkEnd;
        uint flags = baseFlags | FlagChunkStart;
        byte* blockBase = source;

        for (int blockIdx = 0; blockIdx < BlocksPerChunk; blockIdx++)
        {
            int lanes = blockIdx < tailBlocks ? chunkCount + 1 : chunkCount;
            Transpose16x16Into(blockBase, ChunkSizeBytes, lanes, m);

            CompressVector512(cv, m, counters, flags);

            if (blockIdx == tailBlocks - 1)
            {
                for (int w = 0; w < KeySizeWords; w++)
                {
                    tailCv[w] = ((uint*)(cv + w))[chunkCount];
                }
            }

            flags = (blockIdx >= BlocksPerChunk - 2) ? endFlags : middleFlags;
            blockBase += BlockSizeBytes;
        }

        UntransposeCvs8x16(cv, outCvs);
    }

    // m (16 vectors), then cv (8) and the two counter vectors; plus slack for 64-byte alignment.
    private const int Avx512ScratchBytes = ((BlockSizeWords + KeySizeWords + Avx512CounterVectors) * 64) + 63;

    // Every vector in the scratch area is read as a 512-bit memory operand by the rounds;
    // aligned to 64 bytes none of those reads can span two cache lines.
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static Vector512<uint>* Avx512Scratch(byte* raw) =>
        (Vector512<uint>*)(((nuint)raw + 63) & ~(nuint)63);

    // Mirrors Blake3State.Compress with each uint word replaced by a Vector512<uint>
    // across 16 chunks, folding one block position back into cv[0..7].
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void CompressVector512(
        Vector512<uint>* cv, Vector512<uint>* m, Vector512<uint>* counters, uint flags)
    {
        var v0 = cv[0];
        var v1 = cv[1];
        var v2 = cv[2];
        var v3 = cv[3];
        var v4 = cv[4];
        var v5 = cv[5];
        var v6 = cv[6];
        var v7 = cv[7];
        var v8 = Vector512.Create(IV0);
        var v9 = Vector512.Create(IV1);
        var v10 = Vector512.Create(IV2);
        var v11 = Vector512.Create(IV3);
        var v12 = counters[0];
        var v13 = counters[1];
        var v14 = Vector512.Create((uint)BlockSizeBytes);
        var v15 = Vector512.Create(flags);

        // Round 1
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 0, 2, 4, 6, 1, 3, 5, 7);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 8, 10, 12, 14, 9, 11, 13, 15);

        // Round 2
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 2, 3, 7, 4, 6, 10, 0, 13);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 1, 12, 9, 15, 11, 5, 14, 8);

        // Round 3
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 3, 10, 13, 7, 4, 12, 2, 14);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 6, 9, 11, 8, 5, 0, 15, 1);

        // Round 4
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 10, 12, 14, 13, 7, 9, 3, 15);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 4, 11, 5, 1, 0, 2, 8, 6);

        // Round 5
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 12, 9, 15, 14, 13, 11, 10, 8);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 7, 5, 0, 6, 2, 3, 1, 4);

        // Round 6
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 9, 11, 8, 15, 14, 5, 12, 1);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 13, 0, 2, 4, 3, 10, 6, 7);

        // Round 7
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 11, 5, 1, 8, 15, 0, 9, 6);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 14, 2, 3, 7, 10, 12, 4, 13);

        cv[0] = Avx512F.Xor(v0, v8);
        cv[1] = Avx512F.Xor(v1, v9);
        cv[2] = Avx512F.Xor(v2, v10);
        cv[3] = Avx512F.Xor(v3, v11);
        cv[4] = Avx512F.Xor(v4, v12);
        cv[5] = Avx512F.Xor(v5, v13);
        cv[6] = Avx512F.Xor(v6, v14);
        cv[7] = Avx512F.Xor(v7, v15);
    }

    // Squeeze twin of CompressVector512, differing only in what an XOF output block needs:
    // blockLen is a parameter (the root block is whatever the final input block was), and
    // both folds are emitted, since a squeeze block is the full 16 words. cv is left
    // untouched so the caller's root CV survives the second fold and the next call.
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void CompressVector512Squeeze(
        Vector512<uint>* cv, Vector512<uint>* m, Vector512<uint>* counters,
        uint blockLen, uint flags)
    {
        var v0 = cv[0];
        var v1 = cv[1];
        var v2 = cv[2];
        var v3 = cv[3];
        var v4 = cv[4];
        var v5 = cv[5];
        var v6 = cv[6];
        var v7 = cv[7];
        var v8 = Vector512.Create(IV0);
        var v9 = Vector512.Create(IV1);
        var v10 = Vector512.Create(IV2);
        var v11 = Vector512.Create(IV3);
        var v12 = counters[0];
        var v13 = counters[1];
        var v14 = Vector512.Create(blockLen);
        var v15 = Vector512.Create(flags);

        // Round 1
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 0, 2, 4, 6, 1, 3, 5, 7);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 8, 10, 12, 14, 9, 11, 13, 15);

        // Round 2
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 2, 3, 7, 4, 6, 10, 0, 13);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 1, 12, 9, 15, 11, 5, 14, 8);

        // Round 3
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 3, 10, 13, 7, 4, 12, 2, 14);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 6, 9, 11, 8, 5, 0, 15, 1);

        // Round 4
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 10, 12, 14, 13, 7, 9, 3, 15);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 4, 11, 5, 1, 0, 2, 8, 6);

        // Round 5
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 12, 9, 15, 14, 13, 11, 10, 8);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 7, 5, 0, 6, 2, 3, 1, 4);

        // Round 6
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 9, 11, 8, 15, 14, 5, 12, 1);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 13, 0, 2, 4, 3, 10, 6, 7);

        // Round 7
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m, 11, 5, 1, 8, 15, 0, 9, 6);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m, 14, 2, 3, 7, 10, 12, 4, 13);

        m[0] = Avx512F.Xor(v0, v8); m[8] = Avx512F.Xor(v8, cv[0]);
        m[1] = Avx512F.Xor(v1, v9); m[9] = Avx512F.Xor(v9, cv[1]);
        m[2] = Avx512F.Xor(v2, v10); m[10] = Avx512F.Xor(v10, cv[2]);
        m[3] = Avx512F.Xor(v3, v11); m[11] = Avx512F.Xor(v11, cv[3]);
        m[4] = Avx512F.Xor(v4, v12); m[12] = Avx512F.Xor(v12, cv[4]);
        m[5] = Avx512F.Xor(v5, v13); m[13] = Avx512F.Xor(v13, cv[5]);
        m[6] = Avx512F.Xor(v6, v14); m[14] = Avx512F.Xor(v14, cv[6]);
        m[7] = Avx512F.Xor(v7, v15); m[15] = Avx512F.Xor(v15, cv[7]);
    }

    /// <summary>
    /// Squeezes <see cref="Avx512ChunksPerBatch"/> consecutive output blocks
    /// (counters <paramref name="startCounter"/> .. +15) into
    /// <paramref name="dst"/>, which must have room for all of them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The 16-wide counterpart of <c>SqueezeRootBlocks8Avx2</c>. Squeeze blocks are
    /// independent - every lane compresses the same root block and chaining value and
    /// only the counter differs - so there is nothing to transpose in: each message
    /// and CV word is broadcast to all 16 lanes.
    /// </para>
    /// <para>
    /// The un-transpose is where the 512-bit width pays twice. 16 lanes by 16 output
    /// words is exactly square, so one <see cref="Transpose16x16Into"/> puts whole blocks
    /// in <c>halves[j]</c> and each block leaves in a single 64-byte store - where the
    /// 8-wide kernel needs two 8x8 transposes and two half-block stores per block.
    /// </para>
    /// </remarks>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private void SqueezeRootBlocks16Avx512(Blake3State* core, ulong startCounter, byte* dst)
    {
        uint* rootCv = core->_rootCv;
        uint* rootBlock = core->_rootBlock;

        byte* scratch = stackalloc byte[Avx512ScratchBytes];
        Vector512<uint>* m = Avx512Scratch(scratch);
        Vector512<uint>* cv = m + BlockSizeWords;
        Vector512<uint>* counters = cv + KeySizeWords;

        for (int w = 0; w < BlockSizeWords; w++)
        {
            m[w] = Vector512.Create(rootBlock[w]);
        }

        for (int i = 0; i < KeySizeWords; i++)
        {
            cv[i] = Vector512.Create(rootCv[i]);
        }

        CounterVectors512(startCounter, out var counterLow, out var counterHigh);
        counters[0] = counterLow;
        counters[1] = counterHigh;

        CompressVector512Squeeze(cv, m, counters, _rootBlockLen, _rootFlags);

        // m[w] holds word w of all 16 blocks; transposed, row j is all 16 words of
        // block j - a whole 64-byte output block, stored straight into dst.
        Transpose16x16Into((byte*)m, sizeof(Vector512<uint>), Avx512ChunksPerBatch, (Vector512<uint>*)dst);
    }

    /// <summary>
    /// Un-transposes the eight CV rows of the 16-way kernel, where <paramref name="cv"/>[w]
    /// holds word <c>w</c> of all 16 chunks, into 16 chunk-major CVs at <paramref name="outCvs"/>.
    /// </summary>
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void UntransposeCvs8x16(Vector512<uint>* cv, uint* outCvs)
    {
        var ab0 = Avx512F.UnpackLow(cv[0], cv[1]);
        var ab2 = Avx512F.UnpackHigh(cv[0], cv[1]);
        var cd0 = Avx512F.UnpackLow(cv[2], cv[3]);
        var cd2 = Avx512F.UnpackHigh(cv[2], cv[3]);
        var ef0 = Avx512F.UnpackLow(cv[4], cv[5]);
        var ef2 = Avx512F.UnpackHigh(cv[4], cv[5]);
        var gh0 = Avx512F.UnpackLow(cv[6], cv[7]);
        var gh2 = Avx512F.UnpackHigh(cv[6], cv[7]);

        // Lane L of abcdN carries words 0..3 of chunk 4L+N, lane L of efghN words 4..7.
        var abcd0 = Avx512F.UnpackLow(ab0.AsUInt64(), cd0.AsUInt64());
        var abcd1 = Avx512F.UnpackHigh(ab0.AsUInt64(), cd0.AsUInt64());
        var abcd2 = Avx512F.UnpackLow(ab2.AsUInt64(), cd2.AsUInt64());
        var abcd3 = Avx512F.UnpackHigh(ab2.AsUInt64(), cd2.AsUInt64());
        var efgh0 = Avx512F.UnpackLow(ef0.AsUInt64(), gh0.AsUInt64());
        var efgh1 = Avx512F.UnpackHigh(ef0.AsUInt64(), gh0.AsUInt64());
        var efgh2 = Avx512F.UnpackLow(ef2.AsUInt64(), gh2.AsUInt64());
        var efgh3 = Avx512F.UnpackHigh(ef2.AsUInt64(), gh2.AsUInt64());

        // Pair lane L of abcdN with lane L of efghN: lanes 0 and 1 give chunks N and 4+N,
        // lanes 2 and 3 give chunks 8+N and 12+N.
        var lowLanes = Vector512.Create(0ul, 1, 8, 9, 2, 3, 10, 11);
        var highLanes = Vector512.Create(4ul, 5, 12, 13, 6, 7, 14, 15);
        StoreCvPair(Avx512F.PermuteVar8x64x2(abcd0, lowLanes, efgh0), outCvs, 0);
        StoreCvPair(Avx512F.PermuteVar8x64x2(abcd1, lowLanes, efgh1), outCvs, 1);
        StoreCvPair(Avx512F.PermuteVar8x64x2(abcd2, lowLanes, efgh2), outCvs, 2);
        StoreCvPair(Avx512F.PermuteVar8x64x2(abcd3, lowLanes, efgh3), outCvs, 3);
        StoreCvPair(Avx512F.PermuteVar8x64x2(abcd0, highLanes, efgh0), outCvs, 8);
        StoreCvPair(Avx512F.PermuteVar8x64x2(abcd1, highLanes, efgh1), outCvs, 9);
        StoreCvPair(Avx512F.PermuteVar8x64x2(abcd2, highLanes, efgh2), outCvs, 10);
        StoreCvPair(Avx512F.PermuteVar8x64x2(abcd3, highLanes, efgh3), outCvs, 11);
    }

    // The low half is the CV of chunk n, the high half that of chunk n + 4.
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void StoreCvPair(Vector512<ulong> pair, uint* outCvs, int n)
    {
        Avx.Store(outCvs + (n * KeySizeWords), pair.AsUInt32().GetLower());
        Avx.Store(outCvs + ((n + 4) * KeySizeWords), pair.AsUInt32().GetUpper());
    }

    /// <summary>
    /// 16×16 transpose of 32-bit words: row <c>j</c> is the 16 words at
    /// <paramref name="rows"/> + <c>j</c>·<paramref name="stride"/> for <c>j</c> &lt; <paramref name="rowCount"/>,
    /// and zero beyond; on output
    /// <paramref name="dst"/>[w] holds word <c>w</c> of all 16 rows (lane <c>j</c> = row <c>j</c>).
    /// All rows are loaded before anything is stored, so <paramref name="dst"/> may
    /// overlap the rows.
    /// </summary>
    /// <remarks>
    /// Same structure as the AVX2 <c>Transpose8x8</c> with one extra level:
    /// dword unpacks, qword unpacks, then two rounds of
    /// <see cref="Avx512F.Shuffle4x128(Vector512{uint}, Vector512{uint}, byte)"/>
    /// (0x88 = even 128-bit lanes, 0xDD = odd lanes) to recombine lanes across
    /// the 4-lane 512-bit registers. Intermediate names track source rows
    /// (letters a–p) and the column each lane group carries.
    /// Based on the BLAKE3 C implementation and Blake3.NET, see THIRD-PARTY-NOTICES.txt.
    /// </remarks>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private static void Transpose16x16Into(byte* rows, nint stride, int rowCount, Vector512<uint>* dst)
    {
        Debug.Assert(rowCount > 8 && rowCount <= Avx512ChunksPerBatch);

        // NoInlining: the flat single-assignment body needs ~48 vector locals, past the
        // inliner's cap, and the caller keeps no ZMM state live across the call. A staged
        // variant would inline but chains through memory, which stalls on hardware that
        // cannot store-forward split 512-bit stores. Here the intermediates stay in
        // registers: 16 loads in, 16 stores out.
        var a = Avx512F.LoadVector512((uint*)(rows + (0 * stride)));
        var b = Avx512F.LoadVector512((uint*)(rows + (1 * stride)));
        var c = Avx512F.LoadVector512((uint*)(rows + (2 * stride)));
        var d = Avx512F.LoadVector512((uint*)(rows + (3 * stride)));
        var e = Avx512F.LoadVector512((uint*)(rows + (4 * stride)));
        var f = Avx512F.LoadVector512((uint*)(rows + (5 * stride)));
        var g = Avx512F.LoadVector512((uint*)(rows + (6 * stride)));
        var h = Avx512F.LoadVector512((uint*)(rows + (7 * stride)));
        var i = Avx512F.LoadVector512((uint*)(rows + (8 * stride)));

        Vector512<uint> j, k, l, m, n, o, p;
        if (rowCount > 9)
        {
            j = Avx512F.LoadVector512((uint*)(rows + (9 * stride)));
            if (rowCount > 10)
            {
                k = Avx512F.LoadVector512((uint*)(rows + (10 * stride)));
                if (rowCount > 11)
                {
                    l = Avx512F.LoadVector512((uint*)(rows + (11 * stride)));
                    if (rowCount > 12)
                    {
                        m = Avx512F.LoadVector512((uint*)(rows + (12 * stride)));
                        if (rowCount > 13)
                        {
                            n = Avx512F.LoadVector512((uint*)(rows + (13 * stride)));
                            if (rowCount > 14)
                            {
                                o = Avx512F.LoadVector512((uint*)(rows + (14 * stride)));
                                if (rowCount > 15)
                                {
                                    p = Avx512F.LoadVector512((uint*)(rows + (15 * stride)));
                                    goto fifteen;
                                }
                                goto fourteen;
                            }
                            goto thirteen;
                        }
                        goto twelve;
                    }
                    goto eleven;
                }
                goto ten;
            }
            goto nine;
        }

        j = Vector512<uint>.Zero;
    nine:
        k = Vector512<uint>.Zero;
    ten:
        l = Vector512<uint>.Zero;
    eleven:
        m = Vector512<uint>.Zero;
    twelve:
        n = Vector512<uint>.Zero;
    thirteen:
        o = Vector512<uint>.Zero;
    fourteen:
        p = Vector512<uint>.Zero;
    fifteen:

        // Interleave 32-bit words of row pairs: lane L of ab0 carries
        // [a,b][col 4L..4L+1], of ab2 carries [a,b][col 4L+2..4L+3].
        var ab0 = Avx512F.UnpackLow(a, b);
        var ab2 = Avx512F.UnpackHigh(a, b);
        var cd0 = Avx512F.UnpackLow(c, d);
        var cd2 = Avx512F.UnpackHigh(c, d);
        var ef0 = Avx512F.UnpackLow(e, f);
        var ef2 = Avx512F.UnpackHigh(e, f);
        var gh0 = Avx512F.UnpackLow(g, h);
        var gh2 = Avx512F.UnpackHigh(g, h);
        var ij0 = Avx512F.UnpackLow(i, j);
        var ij2 = Avx512F.UnpackHigh(i, j);
        var kl0 = Avx512F.UnpackLow(k, l);
        var kl2 = Avx512F.UnpackHigh(k, l);
        var mn0 = Avx512F.UnpackLow(m, n);
        var mn2 = Avx512F.UnpackHigh(m, n);
        var op0 = Avx512F.UnpackLow(o, p);
        var op2 = Avx512F.UnpackHigh(o, p);

        // Interleave 64-bit pairs: lane L of abcdN carries [a,b,c,d][col 4L+N].
        var abcd0 = Avx512F.UnpackLow(ab0.AsUInt64(), cd0.AsUInt64()).AsUInt32();
        var abcd1 = Avx512F.UnpackHigh(ab0.AsUInt64(), cd0.AsUInt64()).AsUInt32();
        var abcd2 = Avx512F.UnpackLow(ab2.AsUInt64(), cd2.AsUInt64()).AsUInt32();
        var abcd3 = Avx512F.UnpackHigh(ab2.AsUInt64(), cd2.AsUInt64()).AsUInt32();
        var efgh0 = Avx512F.UnpackLow(ef0.AsUInt64(), gh0.AsUInt64()).AsUInt32();
        var efgh1 = Avx512F.UnpackHigh(ef0.AsUInt64(), gh0.AsUInt64()).AsUInt32();
        var efgh2 = Avx512F.UnpackLow(ef2.AsUInt64(), gh2.AsUInt64()).AsUInt32();
        var efgh3 = Avx512F.UnpackHigh(ef2.AsUInt64(), gh2.AsUInt64()).AsUInt32();
        var ijkl0 = Avx512F.UnpackLow(ij0.AsUInt64(), kl0.AsUInt64()).AsUInt32();
        var ijkl1 = Avx512F.UnpackHigh(ij0.AsUInt64(), kl0.AsUInt64()).AsUInt32();
        var ijkl2 = Avx512F.UnpackLow(ij2.AsUInt64(), kl2.AsUInt64()).AsUInt32();
        var ijkl3 = Avx512F.UnpackHigh(ij2.AsUInt64(), kl2.AsUInt64()).AsUInt32();
        var mnop0 = Avx512F.UnpackLow(mn0.AsUInt64(), op0.AsUInt64()).AsUInt32();
        var mnop1 = Avx512F.UnpackHigh(mn0.AsUInt64(), op0.AsUInt64()).AsUInt32();
        var mnop2 = Avx512F.UnpackLow(mn2.AsUInt64(), op2.AsUInt64()).AsUInt32();
        var mnop3 = Avx512F.UnpackHigh(mn2.AsUInt64(), op2.AsUInt64()).AsUInt32();

        // First 128-bit lane recombine: abcdefghN holds column N in lanes 0 and 2 (a..d, e..h)
        // and column N+8 in lanes 1 and 3 (0x88 keeps even source lanes, 0xDD odd).
        var abcdefgh0 = Avx512F.Shuffle4x128(abcd0, efgh0, 0x88);
        var abcdefgh1 = Avx512F.Shuffle4x128(abcd1, efgh1, 0x88);
        var abcdefgh2 = Avx512F.Shuffle4x128(abcd2, efgh2, 0x88);
        var abcdefgh3 = Avx512F.Shuffle4x128(abcd3, efgh3, 0x88);
        var abcdefgh4 = Avx512F.Shuffle4x128(abcd0, efgh0, 0xDD);
        var abcdefgh5 = Avx512F.Shuffle4x128(abcd1, efgh1, 0xDD);
        var abcdefgh6 = Avx512F.Shuffle4x128(abcd2, efgh2, 0xDD);
        var abcdefgh7 = Avx512F.Shuffle4x128(abcd3, efgh3, 0xDD);
        var ijklmnop0 = Avx512F.Shuffle4x128(ijkl0, mnop0, 0x88);
        var ijklmnop1 = Avx512F.Shuffle4x128(ijkl1, mnop1, 0x88);
        var ijklmnop2 = Avx512F.Shuffle4x128(ijkl2, mnop2, 0x88);
        var ijklmnop3 = Avx512F.Shuffle4x128(ijkl3, mnop3, 0x88);
        var ijklmnop4 = Avx512F.Shuffle4x128(ijkl0, mnop0, 0xDD);
        var ijklmnop5 = Avx512F.Shuffle4x128(ijkl1, mnop1, 0xDD);
        var ijklmnop6 = Avx512F.Shuffle4x128(ijkl2, mnop2, 0xDD);
        var ijklmnop7 = Avx512F.Shuffle4x128(ijkl3, mnop3, 0xDD);

        // Second recombine: row N of the result holds column N of all 16 rows.
        dst[0] = Avx512F.Shuffle4x128(abcdefgh0, ijklmnop0, 0x88);
        dst[1] = Avx512F.Shuffle4x128(abcdefgh1, ijklmnop1, 0x88);
        dst[2] = Avx512F.Shuffle4x128(abcdefgh2, ijklmnop2, 0x88);
        dst[3] = Avx512F.Shuffle4x128(abcdefgh3, ijklmnop3, 0x88);
        dst[4] = Avx512F.Shuffle4x128(abcdefgh4, ijklmnop4, 0x88);
        dst[5] = Avx512F.Shuffle4x128(abcdefgh5, ijklmnop5, 0x88);
        dst[6] = Avx512F.Shuffle4x128(abcdefgh6, ijklmnop6, 0x88);
        dst[7] = Avx512F.Shuffle4x128(abcdefgh7, ijklmnop7, 0x88);
        dst[8] = Avx512F.Shuffle4x128(abcdefgh0, ijklmnop0, 0xDD);
        dst[9] = Avx512F.Shuffle4x128(abcdefgh1, ijklmnop1, 0xDD);
        dst[10] = Avx512F.Shuffle4x128(abcdefgh2, ijklmnop2, 0xDD);
        dst[11] = Avx512F.Shuffle4x128(abcdefgh3, ijklmnop3, 0xDD);
        dst[12] = Avx512F.Shuffle4x128(abcdefgh4, ijklmnop4, 0xDD);
        dst[13] = Avx512F.Shuffle4x128(abcdefgh5, ijklmnop5, 0xDD);
        dst[14] = Avx512F.Shuffle4x128(abcdefgh6, ijklmnop6, 0xDD);
        dst[15] = Avx512F.Shuffle4x128(abcdefgh7, ijklmnop7, 0xDD);
    }

    // Four independent G's advanced one step at a time: the JIT emits statements in source
    // order, so this is what places the four chains side by side.
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void GVec4(
        ref Vector512<uint> a0, ref Vector512<uint> a1, ref Vector512<uint> a2, ref Vector512<uint> a3,
        ref Vector512<uint> b0, ref Vector512<uint> b1, ref Vector512<uint> b2, ref Vector512<uint> b3,
        ref Vector512<uint> c0, ref Vector512<uint> c1, ref Vector512<uint> c2, ref Vector512<uint> c3,
        ref Vector512<uint> d0, ref Vector512<uint> d1, ref Vector512<uint> d2, ref Vector512<uint> d3,
        Vector512<uint>* m,
        int x0, int x1, int x2, int x3,
        int y0, int y1, int y2, int y3)
    {
        a0 = Avx512F.Add(Avx512F.Add(a0, m[x0]), b0); a1 = Avx512F.Add(Avx512F.Add(a1, m[x1]), b1);
        a2 = Avx512F.Add(Avx512F.Add(a2, m[x2]), b2); a3 = Avx512F.Add(Avx512F.Add(a3, m[x3]), b3);
        d0 = Avx512F.RotateRight(Avx512F.Xor(d0, a0), 16); d1 = Avx512F.RotateRight(Avx512F.Xor(d1, a1), 16);
        d2 = Avx512F.RotateRight(Avx512F.Xor(d2, a2), 16); d3 = Avx512F.RotateRight(Avx512F.Xor(d3, a3), 16);
        c0 = Avx512F.Add(c0, d0); c1 = Avx512F.Add(c1, d1); c2 = Avx512F.Add(c2, d2); c3 = Avx512F.Add(c3, d3);
        b0 = Avx512F.RotateRight(Avx512F.Xor(b0, c0), 12); b1 = Avx512F.RotateRight(Avx512F.Xor(b1, c1), 12);
        b2 = Avx512F.RotateRight(Avx512F.Xor(b2, c2), 12); b3 = Avx512F.RotateRight(Avx512F.Xor(b3, c3), 12);
        a0 = Avx512F.Add(Avx512F.Add(a0, m[y0]), b0); a1 = Avx512F.Add(Avx512F.Add(a1, m[y1]), b1);
        a2 = Avx512F.Add(Avx512F.Add(a2, m[y2]), b2); a3 = Avx512F.Add(Avx512F.Add(a3, m[y3]), b3);
        d0 = Avx512F.RotateRight(Avx512F.Xor(d0, a0), 8); d1 = Avx512F.RotateRight(Avx512F.Xor(d1, a1), 8);
        d2 = Avx512F.RotateRight(Avx512F.Xor(d2, a2), 8); d3 = Avx512F.RotateRight(Avx512F.Xor(d3, a3), 8);
        c0 = Avx512F.Add(c0, d0); c1 = Avx512F.Add(c1, d1); c2 = Avx512F.Add(c2, d2); c3 = Avx512F.Add(c3, d3);
        b0 = Avx512F.RotateRight(Avx512F.Xor(b0, c0), 7); b1 = Avx512F.RotateRight(Avx512F.Xor(b1, c1), 7);
        b2 = Avx512F.RotateRight(Avx512F.Xor(b2, c2), 7); b3 = Avx512F.RotateRight(Avx512F.Xor(b3, c3), 7);
    }
}
#endif
