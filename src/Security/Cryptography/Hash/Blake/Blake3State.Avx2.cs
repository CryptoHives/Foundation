// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Hash;

#if NET8_0_OR_GREATER

using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

/// <summary>
/// BLAKE3 AVX2-accelerated multi-chunk (chunk-parallel) compression.
/// </summary>
/// <remarks>
/// <para>
/// Unlike the SSSE3 single-block path, which vectorizes the four words of a
/// *single* chunk's compression state across one 128-bit register, this file
/// vectorizes *across 8 independent chunks* at once: each of the 16 compression
/// state words becomes its own <see cref="Vector256{UInt32}"/>, where lane <c>j</c>
/// holds that word's value for chunk <c>j</c>. Because chunks are independent
/// Merkle tree leaves, no diagonalize/permute is needed — the column and
/// diagonal G-function groupings are the same fixed indices as the scalar
/// <see cref="Blake3State.Compress"/> reference implementation, just applied
/// element-wise across 8 lanes instead of one word at a time.
/// </para>
/// <para>
/// Message words are transposed from row-major (8 chunks × 16 words) to
/// column-major (16 vectors of 8 lanes) via two 8×8 unpack/permute transposes
/// per block. Plain unaligned loads plus ~40 single-cycle shuffles are far
/// cheaper than 16 <c>vpgatherdd</c> instructions per block, which are
/// microcoded (~1 element/cycle) on AMD Zen and dominated the kernel cost.
/// </para>
/// </remarks>
internal unsafe partial struct Blake3State
{
    internal const int Avx2ChunksPerBatch = 8;
    internal const int Avx2BatchSizeBytes = Avx2ChunksPerBatch * ChunkSizeBytes;

    /// <summary>
    /// Tree level of one aligned 8-chunk batch: a subtree of 2^level chunks, which is what
    /// <see cref="PushSubtreeCv"/> takes. Must stay log2(<see cref="Avx2ChunksPerBatch"/>).
    /// </summary>
    internal const int Avx2BatchLevel = 3;

    /// <summary>
    /// Number of rows allocated for the AVX2 CompressVector256 message buffer,
    /// including three additional rows beyond <c>BlockSizeWords</c>.
    /// </summary>
    private const int MessageBufferRows = BlockSizeWords + 3;

    // Lane i carries counter baseCounter + i, split into low and high halves. The high half comes
    // from the low half's carry rather than a branch, so no lane count appears in the arithmetic.
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void CounterVectors256(ulong baseCounter, out Vector256<uint> low, out Vector256<uint> high)
    {
#if NET10_0_OR_GREATER
        var lowBase = Vector256.Create((uint)baseCounter);
        low = lowBase + Vector256<uint>.Indices;
        high = Vector256.Create((uint)(baseCounter >> 32)) - Vector256.LessThan(low, lowBase);
#else
        low = Vector256.Create(
            (uint)(baseCounter + 0), (uint)(baseCounter + 1), (uint)(baseCounter + 2), (uint)(baseCounter + 3),
            (uint)(baseCounter + 4), (uint)(baseCounter + 5), (uint)(baseCounter + 6), (uint)(baseCounter + 7));
        high = Vector256.Create(
            (uint)((baseCounter + 0) >> 32), (uint)((baseCounter + 1) >> 32),
            (uint)((baseCounter + 2) >> 32), (uint)((baseCounter + 3) >> 32),
            (uint)((baseCounter + 4) >> 32), (uint)((baseCounter + 5) >> 32),
            (uint)((baseCounter + 6) >> 32), (uint)((baseCounter + 7) >> 32));
#endif
    }


    // Fewest complete tail blocks for which the 8-lane pass beats the two-chain kernel plus a
    // serial tail, when the tail rides in a lane (see CommitPartialBatchAvx2).
    private const int MinTailBlocksOverTwoChain = 8;

    /// <summary>
    /// Compresses <paramref name="chunkCount"/> (3..7) independent, full
    /// (1024-byte) chunks with the 8-way kernel by ignoring the surplus lanes.
    /// </summary>
    /// <remarks>
    /// Covers the part of the 8-chunk batch loop's tail that the pair and two-chain kernels
    /// do not take; see <see cref="CommitPartialBatchAvx2"/>. With <paramref name="tailBlocks"/>
    /// above zero, a trailing partial chunk takes the next lane for its complete blocks and
    /// its chaining value after them goes to <paramref name="tailCv"/>.
    /// </remarks>
    /// <param name="source">The full chunks, followed directly by the partial chunk if any.</param>
    /// <param name="chunkCount">Number of full chunks.</param>
    /// <param name="key">The 8-word key/IV words for this hash.</param>
    /// <param name="outCvs">Receives the full chunks' CVs.</param>
    /// <param name="baseCounter">Index of the first chunk.</param>
    /// <param name="baseFlags">Mode flags for the chunk compressions.</param>
    /// <param name="tailBlocks">Complete blocks of the partial chunk, or 0 for none.</param>
    /// <param name="tailCv">Receives the partial chunk's CV after its complete blocks (8 words); unused when <paramref name="tailBlocks"/> is 0.</param>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private static void CompressChunksPartialAvx2(
        byte* source, int chunkCount, uint* key, uint* outCvs, ulong baseCounter, uint baseFlags, int tailBlocks = 0, uint* tailCv = null)
    {
        Debug.Assert(chunkCount > Avx2PairChunksPerBatch && chunkCount < Avx2ChunksPerBatch,
            "the partial kernel compresses three to seven chunks");

        CounterVectors256(baseCounter, out var counterLow, out var counterHigh);
        var blockLenVec = Vector256.Create((uint)BlockSizeBytes);

        // v0..v7 *are* the running chaining value — see CompressChunks8Avx2 for
        // why the separate cv bank is pure shuttling.
        var v0 = Vector256.Create(key[0]);
        var v1 = Vector256.Create(key[1]);
        var v2 = Vector256.Create(key[2]);
        var v3 = Vector256.Create(key[3]);
        var v4 = Vector256.Create(key[4]);
        var v5 = Vector256.Create(key[5]);
        var v6 = Vector256.Create(key[6]);
        var v7 = Vector256.Create(key[7]);

        uint flags = baseFlags | FlagChunkStart;
        var m = stackalloc Vector256<uint>[MessageBufferRows];
        byte* blockBase = source;
        for (int blockIdx = 0; blockIdx < BlocksPerChunk; blockIdx++)
        {
            int lanes = blockIdx < tailBlocks ? chunkCount + 1 : chunkCount;
            for (int j = 0; j < lanes; j++)
            {
                m[j] = Avx.LoadVector256((uint*)(blockBase + j * ChunkSizeBytes));
                m[j + 8] = Avx.LoadVector256((uint*)(blockBase + j * ChunkSizeBytes + (BlockSizeBytes / 2)));
            }

            Transpose8x8(m);
            Transpose8x8(m + 8);

            var v8 = Vector256.Create(IV0); var v9 = Vector256.Create(IV1);
            var v10 = Vector256.Create(IV2); var v11 = Vector256.Create(IV3);
            var v12 = counterLow;
            var v13 = counterHigh;
            var v14 = blockLenVec;
            var v15 = Vector256.Create(flags);

            CompressVector256(
                ref v0, ref v1, ref v2, ref v3, ref v4, ref v5, ref v6, ref v7,
                ref v8, ref v9, ref v10, ref v11, ref v12, ref v13, ref v14, ref v15,
                m);

            v0 = Avx2.Xor(v0, v8);
            v1 = Avx2.Xor(v1, v9);
            v2 = Avx2.Xor(v2, v10);
            v3 = Avx2.Xor(v3, v11);
            v4 = Avx2.Xor(v4, v12);
            v5 = Avx2.Xor(v5, v13);
            v6 = Avx2.Xor(v6, v14);
            v7 = Avx2.Xor(v7, v15);

            if (blockIdx == tailBlocks - 1)
            {
                // m is free until the next block's loads.
                uint* snapshot = (uint*)m;
                Avx.Store(snapshot, v0);
                Avx.Store(snapshot + 8, v1);
                Avx.Store(snapshot + 16, v2);
                Avx.Store(snapshot + 24, v3);
                Avx.Store(snapshot + 32, v4);
                Avx.Store(snapshot + 40, v5);
                Avx.Store(snapshot + 48, v6);
                Avx.Store(snapshot + 56, v7);
                for (int w = 0; w < KeySizeWords; w++)
                {
                    tailCv[w] = snapshot[(w * 8) + chunkCount];
                }
            }

            blockBase += BlockSizeBytes;
            flags = blockIdx >= BlocksPerChunk - 2 ? baseFlags | FlagChunkEnd : baseFlags;
        }

        // Un-transpose straight out of the registers. Unlike the fixed-8 kernel
        // this cannot write dst directly: only chunkCount of the eight lanes
        // hold real chunks, so the transposed CVs still land in m and the
        // bounded loop copies out just the live ones.
        Transpose8x8Into(v0, v1, v2, v3, v4, v5, v6, v7, m);
        for (int chunkIdx = 0; chunkIdx < chunkCount; chunkIdx++)
        {
            Avx.Store(outCvs + chunkIdx * KeySizeWords, m[chunkIdx]);
        }
    }

    /// <summary>
    /// Compresses exactly 8 independent, full (1024-byte) chunks with the
    /// 8-way kernel — the fully-unrolled counterpart of
    /// <see cref="CompressChunksPartialAvx2"/> for the always-full-width case.
    /// </summary>
    /// <remarks>
    /// A runtime <c>chunkCount</c> stops the JIT unrolling the load loop or keeping the
    /// pre-transpose vectors in registers, so the always-8 callers get this fixed-width
    /// twin. <paramref name="chunkCount"/> is always 8 and exists only to match the shared
    /// kernel signature.
    /// </remarks>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private static void CompressChunks8Avx2(byte* source, int chunkCount, uint* key, uint* outCvs, ulong baseCounter, uint baseFlags)
    {
        Debug.Assert(chunkCount == Avx2ChunksPerBatch, "the fixed-8 kernel compresses exactly eight chunks");

        CounterVectors256(baseCounter, out var counterLow, out var counterHigh);
        var blockLenVec = Vector256.Create((uint)BlockSizeBytes);

        // v0..v7 *are* the running chaining value: a block's output CV is
        // v[i] ^ v[i+8], which is exactly what the next block needs in v0..v7.
        // Keeping them live across the loop instead of shuttling through a
        // separate cv0..cv7 bank saves eight register-to-register moves per
        // block and, more importantly, eight simultaneously-live YMM registers
        // in a kernel whose cost is dominated by register pressure.
        var v0 = Vector256.Create(key[0]);
        var v1 = Vector256.Create(key[1]);
        var v2 = Vector256.Create(key[2]);
        var v3 = Vector256.Create(key[3]);
        var v4 = Vector256.Create(key[4]);
        var v5 = Vector256.Create(key[5]);
        var v6 = Vector256.Create(key[6]);
        var v7 = Vector256.Create(key[7]);

        uint flags = baseFlags | FlagChunkStart;
        Vector256<uint>* m = stackalloc Vector256<uint>[MessageBufferRows];
        byte* blockBase = source;
        for (int blockIdx = 0; blockIdx < BlocksPerChunk; blockIdx++)
        {
            // Eight named loads per half, at compile-time-constant offsets —
            // no runtime trip count, so the JIT can keep r0..r7 in registers
            // straight through the inlined transpose below instead of
            // round-tripping them through the m buffer first.
            var r0 = Avx.LoadVector256((uint*)(blockBase + 0 * ChunkSizeBytes));
            var r1 = Avx.LoadVector256((uint*)(blockBase + 1 * ChunkSizeBytes));
            var r2 = Avx.LoadVector256((uint*)(blockBase + 2 * ChunkSizeBytes));
            var r3 = Avx.LoadVector256((uint*)(blockBase + 3 * ChunkSizeBytes));
            var r4 = Avx.LoadVector256((uint*)(blockBase + 4 * ChunkSizeBytes));
            var r5 = Avx.LoadVector256((uint*)(blockBase + 5 * ChunkSizeBytes));
            var r6 = Avx.LoadVector256((uint*)(blockBase + 6 * ChunkSizeBytes));
            var r7 = Avx.LoadVector256((uint*)(blockBase + 7 * ChunkSizeBytes));
            Transpose8x8Into(r0, r1, r2, r3, r4, r5, r6, r7, m);

            r0 = Avx.LoadVector256((uint*)(blockBase + 0 * ChunkSizeBytes + (BlockSizeBytes / 2)));
            r1 = Avx.LoadVector256((uint*)(blockBase + 1 * ChunkSizeBytes + (BlockSizeBytes / 2)));
            r2 = Avx.LoadVector256((uint*)(blockBase + 2 * ChunkSizeBytes + (BlockSizeBytes / 2)));
            r3 = Avx.LoadVector256((uint*)(blockBase + 3 * ChunkSizeBytes + (BlockSizeBytes / 2)));
            r4 = Avx.LoadVector256((uint*)(blockBase + 4 * ChunkSizeBytes + (BlockSizeBytes / 2)));
            r5 = Avx.LoadVector256((uint*)(blockBase + 5 * ChunkSizeBytes + (BlockSizeBytes / 2)));
            r6 = Avx.LoadVector256((uint*)(blockBase + 6 * ChunkSizeBytes + (BlockSizeBytes / 2)));
            r7 = Avx.LoadVector256((uint*)(blockBase + 7 * ChunkSizeBytes + (BlockSizeBytes / 2)));
            Transpose8x8Into(r0, r1, r2, r3, r4, r5, r6, r7, m + 8);

            var v8 = Vector256.Create(IV0); var v9 = Vector256.Create(IV1);
            var v10 = Vector256.Create(IV2); var v11 = Vector256.Create(IV3);
            var v12 = counterLow;
            var v13 = counterHigh;
            var v14 = blockLenVec;
            var v15 = Vector256.Create(flags);

            // With AVX512VL, four G's can be stepped in parallel in the larger SIMD register file.
            if (Avx512F.VL.IsSupported)
            {
                CompressVector256Stepped(
                    ref v0, ref v1, ref v2, ref v3, ref v4, ref v5, ref v6, ref v7,
                    ref v8, ref v9, ref v10, ref v11, ref v12, ref v13, ref v14, ref v15,
                    m);
            }
            else
            {
                CompressVector256(
                    ref v0, ref v1, ref v2, ref v3, ref v4, ref v5, ref v6, ref v7,
                    ref v8, ref v9, ref v10, ref v11, ref v12, ref v13, ref v14, ref v15,
                    m);
            }

            v0 = Avx2.Xor(v0, v8);
            v1 = Avx2.Xor(v1, v9);
            v2 = Avx2.Xor(v2, v10);
            v3 = Avx2.Xor(v3, v11);
            v4 = Avx2.Xor(v4, v12);
            v5 = Avx2.Xor(v5, v13);
            v6 = Avx2.Xor(v6, v14);
            v7 = Avx2.Xor(v7, v15);

            blockBase += BlockSizeBytes;
            flags = blockIdx >= BlocksPerChunk - 2 ? baseFlags | FlagChunkEnd : baseFlags;
        }

        // Un-transpose straight into the caller's buffer: after the transpose
        // element j is chunk j's 8-word CV, and Vector256<uint> is exactly
        // those 8 words, so dst[j] lands at outCvs + j*8 without staging through m.
        Transpose8x8Into(v0, v1, v2, v3, v4, v5, v6, v7, (Vector256<uint>*)outCvs);
    }

    /// <summary>
    /// Squeezes 8 independent, consecutive output blocks (counters
    /// <paramref name="startCounter"/>..+7) into <paramref name="dst"/>
    /// (512 bytes) in one call, reusing the same transpose kernel as chunk
    /// compression.
    /// </summary>
    /// <remarks>
    /// Unlike chunk compression, every lane compresses the *same* message
    /// (<c>_rootBlock</c>) and chaining value (<c>_rootCv</c>) — only the
    /// counter differs per lane — so there is nothing to transpose in: each of
    /// the 16 message words and 8 chaining-value words is simply broadcast to
    /// all 8 lanes. Only the output needs the usual 8×8 un-transpose back to
    /// block-major order, doubled to cover both output halves (the low
    /// CV-style fold every chunk compression already produces, plus the high
    /// <c>v[i+8]^rootCv[i]</c> fold that only a full squeeze output needs).
    /// </remarks>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private void SqueezeRootBlocks8Avx2(Blake3State* core, ulong startCounter, byte* dst)
    {
        uint* rootCv = core->_rootCv;
        uint* rootBlock = core->_rootBlock;
        uint blockLen = _rootBlockLen;
        uint flags = _rootFlags;

        CounterVectors256(startCounter, out var counterLow, out var counterHigh);

        var cv0 = Vector256.Create(rootCv[0]); var cv1 = Vector256.Create(rootCv[1]);
        var cv2 = Vector256.Create(rootCv[2]); var cv3 = Vector256.Create(rootCv[3]);
        var cv4 = Vector256.Create(rootCv[4]); var cv5 = Vector256.Create(rootCv[5]);
        var cv6 = Vector256.Create(rootCv[6]); var cv7 = Vector256.Create(rootCv[7]);

        var v0 = cv0; var v1 = cv1; var v2 = cv2; var v3 = cv3;
        var v4 = cv4; var v5 = cv5; var v6 = cv6; var v7 = cv7;
        var v8 = Vector256.Create(IV0); var v9 = Vector256.Create(IV1);
        var v10 = Vector256.Create(IV2); var v11 = Vector256.Create(IV3);
        var v12 = counterLow;
        var v13 = counterHigh;
        var v14 = Vector256.Create(blockLen);
        var v15 = Vector256.Create(flags);

        // No transpose-in: every lane compresses the same message, so each of
        // the 16 words is simply broadcast rather than gathered per-lane.
        Vector256<uint>* m = stackalloc Vector256<uint>[MessageBufferRows];
        for (int w = 0; w < BlockSizeWords; w++)
        {
            m[w] = Vector256.Create(rootBlock[w]);
        }

        CompressVector256(
            ref v0, ref v1, ref v2, ref v3, ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11, ref v12, ref v13, ref v14, ref v15,
            m);

        // Full 16-word output per block: halves[0..7] = v[i]^v[i+8] (the same
        // fold a chunk CV uses), halves[8..15] = v[i+8]^rootCv[i] (the extra
        // fold only a full squeeze output needs).
        var halves = stackalloc Vector256<uint>[BlockSizeWords];
        halves[0] = Avx2.Xor(v0, v8); halves[8] = Avx2.Xor(v8, cv0);
        halves[1] = Avx2.Xor(v1, v9); halves[9] = Avx2.Xor(v9, cv1);
        halves[2] = Avx2.Xor(v2, v10); halves[10] = Avx2.Xor(v10, cv2);
        halves[3] = Avx2.Xor(v3, v11); halves[11] = Avx2.Xor(v11, cv3);
        halves[4] = Avx2.Xor(v4, v12); halves[12] = Avx2.Xor(v12, cv4);
        halves[5] = Avx2.Xor(v5, v13); halves[13] = Avx2.Xor(v13, cv5);
        halves[6] = Avx2.Xor(v6, v14); halves[14] = Avx2.Xor(v14, cv6);
        halves[7] = Avx2.Xor(v7, v15); halves[15] = Avx2.Xor(v15, cv7);

        Transpose8x8(halves);
        Transpose8x8(halves + 8);

        // Raw pointer stores instead of Span.Slice/CopyTo: the caller always
        // sizes destination to exactly Avx2ChunksPerBatch * BlockSizeBytes, but
        // that guarantee isn't visible across the call boundary, so Slice would
        // otherwise re-check bounds on every one of these 16 stores.
        for (int j = 0; j < Avx2ChunksPerBatch; j++)
        {
            Avx.Store((uint*)(dst + j * BlockSizeBytes), halves[j]);
            Avx.Store((uint*)(dst + j * BlockSizeBytes + (BlockSizeBytes / 2)), halves[j + 8]);
        }
    }

    /// <summary>
    /// Compresses 8 independent parent nodes in parallel: parent <c>j</c>'s
    /// 64-byte message block is the two contiguous child CVs at
    /// <paramref name="childCvs"/> + j·16 words, writing each parent's 8-word
    /// CV contiguously into <paramref name="outCvs"/> (64 words total).
    /// </summary>
    /// <remarks>
    /// All child blocks are loaded before any output is stored, so in-place
    /// reduction (<paramref name="outCvs"/> == <paramref name="childCvs"/>) is
    /// safe. When fewer than 8 parents are needed, the surplus lanes compress
    /// whatever the buffer holds and their outputs are simply ignored — the
    /// caller must guarantee the buffer is at least 8 parent blocks
    /// (512 bytes) long so the loads stay in bounds.
    /// </remarks>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private static void CompressParents8Avx2(uint* childCvs, uint* key, uint* outCvs, uint baseFlags)
    {
        var blockLenVec = Vector256.Create((uint)BlockSizeBytes);
        var iv0 = Vector256.Create(IV0);
        var iv1 = Vector256.Create(IV1);
        var iv2 = Vector256.Create(IV2);
        var iv3 = Vector256.Create(IV3);
        var flagsVec = Vector256.Create(baseFlags | FlagParent);

        Vector256<uint> v0, v1, v2, v3, v4, v5, v6, v7;
        v0 = Vector256.Create(key[0]);
        v1 = Vector256.Create(key[1]);
        v2 = Vector256.Create(key[2]);
        v3 = Vector256.Create(key[3]);
        v4 = Vector256.Create(key[4]);
        v5 = Vector256.Create(key[5]);
        v6 = Vector256.Create(key[6]);
        v7 = Vector256.Create(key[7]);

        // Each parent's 64-byte message block is its two child CVs side by side, so
        // lane j needs childCvs[j*16 .. j*16+15]. The loads feed Transpose8x8Into
        // directly rather than being staged into m and read back: the pointer-form
        // Transpose8x8 would store 8 vectors and immediately reload them, which is
        // 16 memory round-trips this can simply skip.
        Vector256<uint>* m = stackalloc Vector256<uint>[MessageBufferRows];

        Transpose8x8Into(
            Avx.LoadVector256(childCvs + 0 * ParentStrideWords),
            Avx.LoadVector256(childCvs + 1 * ParentStrideWords),
            Avx.LoadVector256(childCvs + 2 * ParentStrideWords),
            Avx.LoadVector256(childCvs + 3 * ParentStrideWords),
            Avx.LoadVector256(childCvs + 4 * ParentStrideWords),
            Avx.LoadVector256(childCvs + 5 * ParentStrideWords),
            Avx.LoadVector256(childCvs + 6 * ParentStrideWords),
            Avx.LoadVector256(childCvs + 7 * ParentStrideWords),
            m);

        Transpose8x8Into(
            Avx.LoadVector256(childCvs + 0 * ParentStrideWords + KeySizeWords),
            Avx.LoadVector256(childCvs + 1 * ParentStrideWords + KeySizeWords),
            Avx.LoadVector256(childCvs + 2 * ParentStrideWords + KeySizeWords),
            Avx.LoadVector256(childCvs + 3 * ParentStrideWords + KeySizeWords),
            Avx.LoadVector256(childCvs + 4 * ParentStrideWords + KeySizeWords),
            Avx.LoadVector256(childCvs + 5 * ParentStrideWords + KeySizeWords),
            Avx.LoadVector256(childCvs + 6 * ParentStrideWords + KeySizeWords),
            Avx.LoadVector256(childCvs + 7 * ParentStrideWords + KeySizeWords),
            m + 8);

        var v8 = iv0; var v9 = iv1; var v10 = iv2; var v11 = iv3;
        var v12 = Vector256<uint>.Zero;   // parent counter is always 0
        var v13 = Vector256<uint>.Zero;
        var v14 = blockLenVec;
        var v15 = flagsVec;

        CompressVector256(
            ref v0, ref v1, ref v2, ref v3, ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11, ref v12, ref v13, ref v14, ref v15,
            m);

        // The fold v[i] ^ v[i+8] goes straight through the transpose into outCvs,
        // matching CompressChunks8Avx2. Staging it back through m would cost 8
        // stores, a reload inside the in-place transpose, and a store loop on the
        // way out, for a result the registers already hold.
        Transpose8x8Into(
            Avx2.Xor(v0, v8), Avx2.Xor(v1, v9), Avx2.Xor(v2, v10), Avx2.Xor(v3, v11),
            Avx2.Xor(v4, v12), Avx2.Xor(v5, v13), Avx2.Xor(v6, v14), Avx2.Xor(v7, v15),
            (Vector256<uint>*)outCvs);
    }

    /// <summary>
    /// The preferred subtree granularity for the batched fast paths: chunk CVs
    /// from consecutive kernel batches accumulate until 64 are available, so
    /// the surplus-lane reduction tail (8→4→2) amortizes over 64 KB instead of
    /// being paid per kernel batch.
    /// </summary>
    internal const int ChunksPerSubtreeGroup = 64;

    /// <summary>
    /// Tree level of one 64-chunk subtree group: a subtree of 2^level chunks, which is what
    /// <see cref="PushSubtreeCv"/> takes. Must stay log2(<see cref="ChunksPerSubtreeGroup"/>).
    /// </summary>
    internal const int SubtreeGroupLevel = 6;


    /// <summary>
    /// Runs every complete 64-chunk subtree group the remaining input allows, using this
    /// tier's 8-wide chunk kernel and 8-lane parent reduction, and returns the advanced
    /// offset.
    /// </summary>
    /// <remarks>
    /// The caller's guard tests both 64-chunk counter alignment and remaining length, but
    /// only length can change while looping: adding <see cref="ChunksPerSubtreeGroup"/> to
    /// an already-aligned counter leaves it aligned, so the loop re-tests length alone.
    /// A group that ends the input is committed through <see cref="DeferRightHalf"/>.
    /// </remarks>
    /// <param name="core">Pointer to the same instance as <see langword="this"/>.</param>
    /// <param name="srcPtr">Pointer to the start of the current <c>Append</c> call's input.</param>
    /// <param name="offset">Byte offset into <paramref name="srcPtr"/> where the first group starts.</param>
    /// <param name="length">Total length of the current <c>Append</c> call's input.</param>
    /// <param name="batchCvs">Caller-owned scratch buffer, at least 64 CVs (512 words) long.</param>
    /// <returns><paramref name="offset"/> advanced past every group compressed.</returns>
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private int CompressSubtreeGroupsAvx2(Blake3State* core, byte* srcPtr, int offset, int length, uint* batchCvs)
    {
        do
        {
            for (int b = 0; b < ChunksPerSubtreeGroup / Avx2ChunksPerBatch; b++)
            {
                CompressChunks8Avx2(
                    srcPtr + offset,
                    Avx2ChunksPerBatch,
                    core->_keyWords,
                    batchCvs + b * Avx2ChunksPerBatch * KeySizeWords,
                    _chunkCounter + (ulong)(b * Avx2ChunksPerBatch),
                    _baseFlags);
                offset += Avx2BatchSizeBytes;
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
    /// Compresses the 2-7 chunk tail left by the 8-chunk batch loop and commits its CVs,
    /// returning the bytes consumed.
    /// </summary>
    /// <remarks>
    /// Only the loads and stores are bounded by the count: the 8-lane kernel's rounds run
    /// full width whatever it is, and surplus lanes are discarded, so 5 chunks cost the same
    /// as 7. Below that the row-oriented kernels take over - one pair chain at exactly 2, two
    /// chains at 3 or 4, interleaved only where the wider register file allows it. Narrowing
    /// the vector instead does not help: halving the lanes does not halve the work.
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
    private int CommitPartialBatchAvx2(Blake3State* core, byte* srcPtr, int offset, int length, uint* batchCvs, bool isFinal)
    {
        int remaining = length - offset;
        int fullChunks = remaining / ChunkSizeBytes;
        Debug.Assert(fullChunks >= 1 && fullChunks < Avx2ChunksPerBatch,
            "the 8-chunk batch loop leaves 1..7 chunks here");

        int tailBytes = remaining - (fullChunks * ChunkSizeBytes);
        Debug.Assert(fullChunks > 1 || (isFinal && tailBytes > BlockSizeBytes),
            "a single chunk is only batched together with a partial chunk");

        if (fullChunks == 1)
        {
            int tailBlocks = (tailBytes - 1) / BlockSizeBytes;
            uint* tailCv = stackalloc uint[KeySizeWords];

            CompressChunkAndTailAvx2(srcPtr + offset, core->_keyWords, batchCvs, _chunkCounter, _baseFlags, tailBlocks, tailCv);
            FinishTailChunk(
                srcPtr + offset + ChunkSizeBytes + (tailBlocks * BlockSizeBytes),
                tailBytes - (tailBlocks * BlockSizeBytes),
                tailCv,
                _chunkCounter + 1,
                batchCvs + KeySizeWords);

            CommitPartialBatchCvsAvx2(core, batchCvs, 2, true);
            return remaining;
        }

        if (isFinal && fullChunks > Avx2PairChunksPerBatch && tailBytes > BlockSizeBytes)
        {
            int tailBlocks = (tailBytes - 1) / BlockSizeBytes;

            if (fullChunks == Avx2PairChunksPerBatch + 1 && !Avx512F.VL.IsSupported)
            {
                uint* tailCv = stackalloc uint[KeySizeWords];
                byte* third = srcPtr + offset + Avx2PairBatchSizeBytes;

                CompressChunks2Avx2(
                    srcPtr + offset, Avx2PairChunksPerBatch, core->_keyWords, batchCvs, _chunkCounter, _baseFlags);
                CompressChunkAndTailAvx2(
                    third, core->_keyWords, batchCvs + (2 * KeySizeWords), _chunkCounter + 2, _baseFlags, tailBlocks, tailCv);
                FinishTailChunk(
                    third + ChunkSizeBytes + (tailBlocks * BlockSizeBytes),
                    tailBytes - (tailBlocks * BlockSizeBytes),
                    tailCv,
                    _chunkCounter + 3,
                    batchCvs + (3 * KeySizeWords));

                CommitPartialBatchCvsAvx2(core, batchCvs, fullChunks + 1, true);
                return remaining;
            }

            // The two-chain kernel is cheaper than the 8-lane pass, so a short tail does not
            // repay switching to it.
            if (fullChunks > Avx2PairX2ChunksPerBatch || !Avx512F.VL.IsSupported || tailBlocks >= MinTailBlocksOverTwoChain)
            {
                byte* tail = srcPtr + offset + (fullChunks * ChunkSizeBytes);
                uint* tailCv = stackalloc uint[KeySizeWords];

                CompressChunksPartialAvx2(
                    srcPtr + offset, fullChunks, core->_keyWords, batchCvs, _chunkCounter, _baseFlags, tailBlocks, tailCv);
                FinishTailChunk(
                    tail + (tailBlocks * BlockSizeBytes),
                    tailBytes - (tailBlocks * BlockSizeBytes),
                    tailCv,
                    _chunkCounter + (ulong)fullChunks,
                    batchCvs + (fullChunks * KeySizeWords));

                CommitPartialBatchCvsAvx2(core, batchCvs, fullChunks + 1, true);
                return remaining;
            }
        }

        bool drainsRemainingInput = tailBytes == 0;

        if (fullChunks == Avx2PairChunksPerBatch)
        {
            CompressChunks2Avx2(
                srcPtr + offset, Avx2PairChunksPerBatch, core->_keyWords, batchCvs, _chunkCounter, _baseFlags);
        }
        // The two-chain kernel needs the 32-register file, a property of the CPU rather than of
        // the selected tier, so it is gated on the hardware alone, like the rotate helpers.
        else if (fullChunks <= Avx2PairX2ChunksPerBatch && Avx512F.VL.IsSupported)
        {
            CompressChunks4Avx2(
                srcPtr + offset, fullChunks, core->_keyWords, batchCvs, _chunkCounter, _baseFlags);
        }
        else if (fullChunks <= Avx2PairX2ChunksPerBatch)
        {
            CompressChunks2Avx2(
                srcPtr + offset, Avx2PairChunksPerBatch, core->_keyWords, batchCvs, _chunkCounter, _baseFlags);
            CompressChunks2Avx2(
                srcPtr + offset + Avx2PairBatchSizeBytes,
                fullChunks - Avx2PairChunksPerBatch,
                core->_keyWords,
                batchCvs + (2 * KeySizeWords),
                _chunkCounter + 2,
                _baseFlags);
        }
        else
        {
            CompressChunksPartialAvx2(
                srcPtr + offset, fullChunks, core->_keyWords, batchCvs, _chunkCounter, _baseFlags);
        }

        CommitPartialBatchCvsAvx2(core, batchCvs, fullChunks, drainsRemainingInput);
        return fullChunks * ChunkSizeBytes;
    }

    // Each tree level of a partial batch gets its own region of the batch buffer, so a subtree
    // root left unpaired on one level is not overwritten by the next level's wide pass.
    private const int PartialBatchLevelStrideWords = Avx512ChunksPerBatch * KeySizeWords;

    /// <summary>
    /// Commits the CVs of a 2-16 chunk partial batch as the aligned subtrees the binary digits
    /// of <paramref name="chunkCount"/> describe, reducing all of them together with one wide
    /// parent pass per tree level instead of merging chunk by chunk.
    /// </summary>
    /// <remarks>
    /// Needs <c>_chunkCounter</c> to be a multiple of 8; otherwise the CVs commit per chunk.
    /// A drained input holds back its smallest subtree as pending, or the right half of a
    /// lone one, since <see cref="FinalizeRoot"/> needs a left sibling on the stack.
    /// </remarks>
    /// <param name="core">Pointer to the same instance as <see langword="this"/>.</param>
    /// <param name="batchCvs">The chunk CVs in their first 16 slots, in the caller's 64-CV scratch buffer.</param>
    /// <param name="chunkCount">Number of chunk CVs, 2..16.</param>
    /// <param name="drainsRemainingInput">Whether the batch ends exactly at the end of the input.</param>
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private void CommitPartialBatchCvsAvx2(Blake3State* core, uint* batchCvs, int chunkCount, bool drainsRemainingInput)
    {
        Debug.Assert(chunkCount >= 2 && chunkCount <= Avx512ChunksPerBatch, "a partial batch has 2..16 chunks");

        if ((_chunkCounter & (Avx2ChunksPerBatch - 1)) != 0)
        {
            CommitBatchChunks(core, batchCvs, 0, drainsRemainingInput ? chunkCount - 1 : chunkCount, drainsRemainingInput);
            return;
        }

        int topLevel = BitOperations.Log2((uint)chunkCount);
        bool deferHalf = drainsRemainingInput && BitOperations.IsPow2(chunkCount);
        int levels = deferHalf ? topLevel - 1 : topLevel;

        // Level k holds chunkCount >> k complete nodes; node j covers chunks [j·2^k, (j+1)·2^k).
        uint* children = batchCvs;
        for (int k = 1; k <= levels; k++)
        {
            uint* parents = batchCvs + (k * PartialBatchLevelStrideWords);
            if ((chunkCount >> k) == 1)
            {
                ComputeParentCv(children, core->_keyWords, parents);
            }
            else
            {
                CompressParents8Avx2(children, core->_keyWords, parents, _baseFlags);
            }

            children = parents;
        }

        if (deferHalf)
        {
            DeferRightHalf(core, children, levels);
            return;
        }

        // The subtree for bit k of chunkCount is the last complete node on level k.
        int pendingLevel = drainsRemainingInput ? BitOperations.TrailingZeroCount(chunkCount) : -1;
        for (int k = topLevel; k >= 0; k--)
        {
            if ((chunkCount & (1 << k)) == 0)
            {
                continue;
            }

            uint* root = batchCvs + (k * PartialBatchLevelStrideWords) + (((chunkCount >> k) - 1) * KeySizeWords);
            if (k == pendingLevel)
            {
                Unsafe.CopyBlock(core->_pendingCv, root, KeySizeBytes);
                _pendingLevel = k;
                _hasPendingCv = true;
                return;
            }

            PushSubtreeCv(core, root, k);
            _chunkCounter += 1UL << k;
        }
    }

    /// <summary>
    /// Reduces <paramref name="chunkCount"/> (a power of two: 8, 16 or 64)
    /// contiguous chunk CVs to a single subtree CV at <paramref name="cvs"/>[0..8)
    /// using wide parent compressions. Levels with at least 8 parents use fully
    /// populated 8-way compressions; only the final 8→4→2 levels run with
    /// surplus lanes, plus one single merge.
    /// </summary>
    /// <remarks>
    /// The buffer must be at least 16 CVs (512 bytes) long regardless of
    /// <paramref name="chunkCount"/> — see <see cref="CompressParents8Avx2"/>
    /// on surplus lanes. In-place group reductions are safe: group <c>g</c>
    /// writes CV slots [g·8, g·8+8) while reading child slots [g·16, g·16+16),
    /// which never overlap for g ≥ 1, and g = 0 loads everything before storing.
    /// </remarks>

    /// <param name="core">Pointer to the instance; only the final 2 → 1 merge needs it.</param>
    /// <param name="cvs">The chunk CVs to reduce, in place; receives the subtree CV at [0..8).</param>
    /// <param name="key">The 8-word key/IV words for this hash.</param>
    /// <param name="chunkCount">Number of chunk CVs to reduce; a power of two.</param>
    /// <param name="baseFlags">Mode flags for the parent compressions.</param>
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private static void ReduceChunkCvsToSubtreeCvAvx2(Blake3State* core, uint* cvs, uint* key, int chunkCount, uint baseFlags)
    {
        ReduceChunkCvsToHalvesAvx2(cvs, key, chunkCount, baseFlags);
        core->ComputeParentCv(cvs, key, cvs);                  // 2 -> 1
    }

    /// <summary>
    /// <see cref="ReduceChunkCvsToSubtreeCvAvx2"/> without the final merge: leaves the CVs of
    /// the subtree's two halves at <paramref name="cvs"/>[0..16).
    /// </summary>
    [MethodImpl(MethodImplOptionsEx.OptimizedLoop)]
    private static void ReduceChunkCvsToHalvesAvx2(uint* cvs, uint* key, int chunkCount, uint baseFlags)
    {
        Debug.Assert(chunkCount is Avx2ChunksPerBatch or Avx512ChunksPerBatch or ChunksPerSubtreeGroup,
            "reduces one 8- or 16-chunk batch or one 64-chunk subtree group");

        // Full-width levels: every 8-parent group is fully populated.
        while (chunkCount >= 16)
        {
            int parents = chunkCount >> 1;
            for (int g = 0; g < parents; g += 8)
            {
                CompressParents8Avx2(cvs + g * ParentStrideWords, key, cvs + g * KeySizeWords, baseFlags);
            }

            chunkCount = parents;
        }

        CompressParents8Avx2(cvs, key, cvs, baseFlags);        // 8 -> 4 (upper 4 lanes ignored)
        CompressParents8Avx2(cvs, key, cvs, baseFlags);        // 4 -> 2 (upper 6 lanes ignored)
    }

    // Mirrors Blake3State.Compress exactly (same message schedule,
    // same G-function groupings), with every uint word replaced by a
    // Vector256<uint> holding that word's value for 8 independent chunks.
    // The 16 state words are ref parameters (not an array) and the method is
    // force-inlined so that, after inlining into the caller's block loop, the
    // state maps onto the 16 YMM registers instead of stack slots.
    //
    // Message words are read into locals up front. Reading m[..] at each GVec instead -
    // which is what the 128-bit compressor does - measurably regresses this width on both
    // register files.
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void CompressVector256(
        ref Vector256<uint> v0, ref Vector256<uint> v1, ref Vector256<uint> v2, ref Vector256<uint> v3,
        ref Vector256<uint> v4, ref Vector256<uint> v5, ref Vector256<uint> v6, ref Vector256<uint> v7,
        ref Vector256<uint> v8, ref Vector256<uint> v9, ref Vector256<uint> v10, ref Vector256<uint> v11,
        ref Vector256<uint> v12, ref Vector256<uint> v13, ref Vector256<uint> v14, ref Vector256<uint> v15,
        Vector256<uint>* m)
    {
        var m0 = m[0]; var m1 = m[1]; var m2 = m[2]; var m3 = m[3];
        var m4 = m[4]; var m5 = m[5]; var m6 = m[6]; var m7 = m[7];
        var m8 = m[8]; var m9 = m[9]; var m10 = m[10]; var m11 = m[11];
        var m12 = m[12]; var m13 = m[13]; var m14 = m[14]; var m15 = m[15];

        // Without vprold the 12- and 7-bit rotates need a scratch register beyond the 16 state
        // words. v1..v3 only ever enter G as 'a', so they wait in m between their G's instead.
        ref Vector256<uint> v1Out = ref v1;
        ref Vector256<uint> v2Out = ref v2;
        ref Vector256<uint> v3Out = ref v3;
        if (!Avx512F.VL.IsSupported)
        {
            m[16] = v1; m[17] = v2; m[18] = v3;
            v1 = ref m[16]; v2 = ref m[17]; v3 = ref m[18];
        }

        // Round 1
        GVec(ref v0, ref v4, ref v8, ref v12, m0, m1);
        GVec(ref v1, ref v5, ref v9, ref v13, m2, m3);
        GVec(ref v2, ref v6, ref v10, ref v14, m4, m5);
        GVec(ref v3, ref v7, ref v11, ref v15, m6, m7);
        GVec(ref v0, ref v5, ref v10, ref v15, m8, m9);
        GVec(ref v1, ref v6, ref v11, ref v12, m10, m11);
        GVec(ref v2, ref v7, ref v8, ref v13, m12, m13);
        GVec(ref v3, ref v4, ref v9, ref v14, m14, m15);

        // Round 2
        GVec(ref v0, ref v4, ref v8, ref v12, m2, m6);
        GVec(ref v1, ref v5, ref v9, ref v13, m3, m10);
        GVec(ref v2, ref v6, ref v10, ref v14, m7, m0);
        GVec(ref v3, ref v7, ref v11, ref v15, m4, m13);
        GVec(ref v0, ref v5, ref v10, ref v15, m1, m11);
        GVec(ref v1, ref v6, ref v11, ref v12, m12, m5);
        GVec(ref v2, ref v7, ref v8, ref v13, m9, m14);
        GVec(ref v3, ref v4, ref v9, ref v14, m15, m8);

        // Round 3
        GVec(ref v0, ref v4, ref v8, ref v12, m3, m4);
        GVec(ref v1, ref v5, ref v9, ref v13, m10, m12);
        GVec(ref v2, ref v6, ref v10, ref v14, m13, m2);
        GVec(ref v3, ref v7, ref v11, ref v15, m7, m14);
        GVec(ref v0, ref v5, ref v10, ref v15, m6, m5);
        GVec(ref v1, ref v6, ref v11, ref v12, m9, m0);
        GVec(ref v2, ref v7, ref v8, ref v13, m11, m15);
        GVec(ref v3, ref v4, ref v9, ref v14, m8, m1);

        // Round 4
        GVec(ref v0, ref v4, ref v8, ref v12, m10, m7);
        GVec(ref v1, ref v5, ref v9, ref v13, m12, m9);
        GVec(ref v2, ref v6, ref v10, ref v14, m14, m3);
        GVec(ref v3, ref v7, ref v11, ref v15, m13, m15);
        GVec(ref v0, ref v5, ref v10, ref v15, m4, m0);
        GVec(ref v1, ref v6, ref v11, ref v12, m11, m2);
        GVec(ref v2, ref v7, ref v8, ref v13, m5, m8);
        GVec(ref v3, ref v4, ref v9, ref v14, m1, m6);

        // Round 5
        GVec(ref v0, ref v4, ref v8, ref v12, m12, m13);
        GVec(ref v1, ref v5, ref v9, ref v13, m9, m11);
        GVec(ref v2, ref v6, ref v10, ref v14, m15, m10);
        GVec(ref v3, ref v7, ref v11, ref v15, m14, m8);
        GVec(ref v0, ref v5, ref v10, ref v15, m7, m2);
        GVec(ref v1, ref v6, ref v11, ref v12, m5, m3);
        GVec(ref v2, ref v7, ref v8, ref v13, m0, m1);
        GVec(ref v3, ref v4, ref v9, ref v14, m6, m4);

        // Round 6
        GVec(ref v0, ref v4, ref v8, ref v12, m9, m14);
        GVec(ref v1, ref v5, ref v9, ref v13, m11, m5);
        GVec(ref v2, ref v6, ref v10, ref v14, m8, m12);
        GVec(ref v3, ref v7, ref v11, ref v15, m15, m1);
        GVec(ref v0, ref v5, ref v10, ref v15, m13, m3);
        GVec(ref v1, ref v6, ref v11, ref v12, m0, m10);
        GVec(ref v2, ref v7, ref v8, ref v13, m2, m6);
        GVec(ref v3, ref v4, ref v9, ref v14, m4, m7);

        // Round 7
        GVec(ref v0, ref v4, ref v8, ref v12, m11, m15);
        GVec(ref v1, ref v5, ref v9, ref v13, m5, m0);
        GVec(ref v2, ref v6, ref v10, ref v14, m1, m9);
        GVec(ref v3, ref v7, ref v11, ref v15, m8, m6);
        GVec(ref v0, ref v5, ref v10, ref v15, m14, m10);
        GVec(ref v1, ref v6, ref v11, ref v12, m2, m12);
        GVec(ref v2, ref v7, ref v8, ref v13, m3, m4);
        GVec(ref v3, ref v4, ref v9, ref v14, m7, m13);

        if (!Avx512F.VL.IsSupported)
        {
            v1Out = v1; v2Out = v2; v3Out = v3;
        }
    }

    // CompressVector256 with each half-round's four G's advanced one step at a time. The JIT
    // emits statements in source order, so this is what interleaves the four chains. Used only
    // for full 8-chunk batches; the shared kernel keeps one G after another.
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void CompressVector256Stepped(
        ref Vector256<uint> v0, ref Vector256<uint> v1, ref Vector256<uint> v2, ref Vector256<uint> v3,
        ref Vector256<uint> v4, ref Vector256<uint> v5, ref Vector256<uint> v6, ref Vector256<uint> v7,
        ref Vector256<uint> v8, ref Vector256<uint> v9, ref Vector256<uint> v10, ref Vector256<uint> v11,
        ref Vector256<uint> v12, ref Vector256<uint> v13, ref Vector256<uint> v14, ref Vector256<uint> v15,
        Vector256<uint>* m)
    {
        var m0 = m[0]; var m1 = m[1]; var m2 = m[2]; var m3 = m[3];
        var m4 = m[4]; var m5 = m[5]; var m6 = m[6]; var m7 = m[7];
        var m8 = m[8]; var m9 = m[9]; var m10 = m[10]; var m11 = m[11];
        var m12 = m[12]; var m13 = m[13]; var m14 = m[14]; var m15 = m[15];

        // Round 1
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m0, m2, m4, m6, m1, m3, m5, m7);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m8, m10, m12, m14, m9, m11, m13, m15);

        // Round 2
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m2, m3, m7, m4, m6, m10, m0, m13);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m1, m12, m9, m15, m11, m5, m14, m8);

        // Round 3
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m3, m10, m13, m7, m4, m12, m2, m14);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m6, m9, m11, m8, m5, m0, m15, m1);

        // Round 4
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m10, m12, m14, m13, m7, m9, m3, m15);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m4, m11, m5, m1, m0, m2, m8, m6);

        // Round 5
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m12, m9, m15, m14, m13, m11, m10, m8);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m7, m5, m0, m6, m2, m3, m1, m4);

        // Round 6
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m9, m11, m8, m15, m14, m5, m12, m1);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m13, m0, m2, m4, m3, m10, m6, m7);

        // Round 7
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v4, ref v5, ref v6, ref v7,
            ref v8, ref v9, ref v10, ref v11,
            ref v12, ref v13, ref v14, ref v15,
            m11, m5, m1, m8, m15, m0, m9, m6);
        GVec4(ref v0, ref v1, ref v2, ref v3,
            ref v5, ref v6, ref v7, ref v4,
            ref v10, ref v11, ref v8, ref v9,
            ref v15, ref v12, ref v13, ref v14,
            m14, m2, m3, m7, m10, m12, m4, m13);
    }

    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void GVec4(
        ref Vector256<uint> a0, ref Vector256<uint> a1, ref Vector256<uint> a2, ref Vector256<uint> a3,
        ref Vector256<uint> b0, ref Vector256<uint> b1, ref Vector256<uint> b2, ref Vector256<uint> b3,
        ref Vector256<uint> c0, ref Vector256<uint> c1, ref Vector256<uint> c2, ref Vector256<uint> c3,
        ref Vector256<uint> d0, ref Vector256<uint> d1, ref Vector256<uint> d2, ref Vector256<uint> d3,
        Vector256<uint> x0, Vector256<uint> x1, Vector256<uint> x2, Vector256<uint> x3,
        Vector256<uint> y0, Vector256<uint> y1, Vector256<uint> y2, Vector256<uint> y3)
    {
        a0 = Avx2.Add(Avx2.Add(a0, x0), b0); a1 = Avx2.Add(Avx2.Add(a1, x1), b1);
        a2 = Avx2.Add(Avx2.Add(a2, x2), b2); a3 = Avx2.Add(Avx2.Add(a3, x3), b3);
        d0 = RotateRight16(Avx2.Xor(d0, a0)); d1 = RotateRight16(Avx2.Xor(d1, a1));
        d2 = RotateRight16(Avx2.Xor(d2, a2)); d3 = RotateRight16(Avx2.Xor(d3, a3));
        c0 = Avx2.Add(c0, d0); c1 = Avx2.Add(c1, d1); c2 = Avx2.Add(c2, d2); c3 = Avx2.Add(c3, d3);
        b0 = RotateRight12(Avx2.Xor(b0, c0)); b1 = RotateRight12(Avx2.Xor(b1, c1));
        b2 = RotateRight12(Avx2.Xor(b2, c2)); b3 = RotateRight12(Avx2.Xor(b3, c3));
        a0 = Avx2.Add(Avx2.Add(a0, y0), b0); a1 = Avx2.Add(Avx2.Add(a1, y1), b1);
        a2 = Avx2.Add(Avx2.Add(a2, y2), b2); a3 = Avx2.Add(Avx2.Add(a3, y3), b3);
        d0 = RotateRight8(Avx2.Xor(d0, a0)); d1 = RotateRight8(Avx2.Xor(d1, a1));
        d2 = RotateRight8(Avx2.Xor(d2, a2)); d3 = RotateRight8(Avx2.Xor(d3, a3));
        c0 = Avx2.Add(c0, d0); c1 = Avx2.Add(c1, d1); c2 = Avx2.Add(c2, d2); c3 = Avx2.Add(c3, d3);
        b0 = RotateRight7(Avx2.Xor(b0, c0)); b1 = RotateRight7(Avx2.Xor(b1, c1));
        b2 = RotateRight7(Avx2.Xor(b2, c2)); b3 = RotateRight7(Avx2.Xor(b3, c3));
    }

    /// <summary>
    /// In-place 8×8 transpose of 32-bit words: on input <c>vecs[j]</c> holds
    /// 8 consecutive words of chunk <c>j</c>; on output <c>vecs[w]</c> holds
    /// word <c>w</c> of all 8 chunks (lane <c>j</c> = chunk <c>j</c>).
    /// </summary>
    /// <remarks>
    /// AVX2 dword/qword unpacks interleave within each 128-bit lane, so the
    /// intermediate names track which source rows (letters) and columns
    /// (digits) each vector holds; the final <c>Permute2x128</c> pass
    /// recombines the half-lanes into fully transposed rows.
    /// Based on the BLAKE3 C implementation, see THIRD-PARTY-NOTICES.txt.
    /// </remarks>
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void Transpose8x8(Vector256<uint>* vecs) =>
        Transpose8x8Into(vecs[0], vecs[1], vecs[2], vecs[3], vecs[4], vecs[5], vecs[6], vecs[7], vecs);

    /// <summary>
    /// Same transpose as <see cref="Transpose8x8"/>, but taking the eight
    /// input rows by value instead of reading them from <paramref name="dst"/>
    /// first. Lets a caller that already has <c>v0..v7</c> as named locals —
    /// straight out of eight <c>Avx.LoadVector256</c> calls, say — feed them
    /// in directly, so the JIT never has to prove a stackalloc round-trip is
    /// redundant: there isn't one.
    /// </summary>
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void Transpose8x8Into(
        Vector256<uint> v0, Vector256<uint> v1, Vector256<uint> v2, Vector256<uint> v3,
        Vector256<uint> v4, Vector256<uint> v5, Vector256<uint> v6, Vector256<uint> v7,
        Vector256<uint>* dst)
    {
        // Interleave 32-bit words of row pairs.
        var ab0145 = Avx2.UnpackLow(v0, v1);
        var ab2367 = Avx2.UnpackHigh(v0, v1);
        var cd0145 = Avx2.UnpackLow(v2, v3);
        var cd2367 = Avx2.UnpackHigh(v2, v3);
        var ef0145 = Avx2.UnpackLow(v4, v5);
        var ef2367 = Avx2.UnpackHigh(v4, v5);
        var gh0145 = Avx2.UnpackLow(v6, v7);
        var gh2367 = Avx2.UnpackHigh(v6, v7);

        // Interleave 64-bit pairs.
        var abcd04 = Avx2.UnpackLow(ab0145.AsUInt64(), cd0145.AsUInt64());
        var abcd15 = Avx2.UnpackHigh(ab0145.AsUInt64(), cd0145.AsUInt64());
        var abcd26 = Avx2.UnpackLow(ab2367.AsUInt64(), cd2367.AsUInt64());
        var abcd37 = Avx2.UnpackHigh(ab2367.AsUInt64(), cd2367.AsUInt64());
        var efgh04 = Avx2.UnpackLow(ef0145.AsUInt64(), gh0145.AsUInt64());
        var efgh15 = Avx2.UnpackHigh(ef0145.AsUInt64(), gh0145.AsUInt64());
        var efgh26 = Avx2.UnpackLow(ef2367.AsUInt64(), gh2367.AsUInt64());
        var efgh37 = Avx2.UnpackHigh(ef2367.AsUInt64(), gh2367.AsUInt64());

        // Recombine 128-bit lanes: 0x20 = low halves, 0x31 = high halves.
        dst[0] = Avx2.Permute2x128(abcd04, efgh04, 0x20).AsUInt32();
        dst[1] = Avx2.Permute2x128(abcd15, efgh15, 0x20).AsUInt32();
        dst[2] = Avx2.Permute2x128(abcd26, efgh26, 0x20).AsUInt32();
        dst[3] = Avx2.Permute2x128(abcd37, efgh37, 0x20).AsUInt32();
        dst[4] = Avx2.Permute2x128(abcd04, efgh04, 0x31).AsUInt32();
        dst[5] = Avx2.Permute2x128(abcd15, efgh15, 0x31).AsUInt32();
        dst[6] = Avx2.Permute2x128(abcd26, efgh26, 0x31).AsUInt32();
        dst[7] = Avx2.Permute2x128(abcd37, efgh37, 0x31).AsUInt32();
    }

    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static void GVec(
        ref Vector256<uint> a, ref Vector256<uint> b,
        ref Vector256<uint> c, ref Vector256<uint> d,
        Vector256<uint> mx, Vector256<uint> my)
    {
        // Each half stores 'a' right after its xor into 'd'to free a register
        // for the rotate that follows.
        var t = Avx2.Add(Avx2.Add(a, mx), b);
        d = RotateRight16(Avx2.Xor(d, t));
        a = t;
        c = Avx2.Add(c, d);
        b = RotateRight12(Avx2.Xor(b, c));
        t = Avx2.Add(Avx2.Add(a, my), b);
        d = RotateRight8(Avx2.Xor(d, t));
        a = t;
        c = Avx2.Add(c, d);
        b = RotateRight7(Avx2.Xor(b, c));
    }

    // vpshufb is lane-local, so each 128-bit half repeats the SSSE3 rotate pattern.
    private static Vector256<byte> RotateMask16x2
    {
        [MethodImpl(MethodImplOptionsEx.HotPath)]
        get => Vector256.Create(
            (byte)2, 3, 0, 1, 6, 7, 4, 5, 10, 11, 8, 9, 14, 15, 12, 13,
            2, 3, 0, 1, 6, 7, 4, 5, 10, 11, 8, 9, 14, 15, 12, 13);
    }

    private static Vector256<byte> RotateMask8x2
    {
        [MethodImpl(MethodImplOptionsEx.HotPath)]
        get => Vector256.Create(
            (byte)1, 2, 3, 0, 5, 6, 7, 4, 9, 10, 11, 8, 13, 14, 15, 12,
            1, 2, 3, 0, 5, 6, 7, 4, 9, 10, 11, 8, 13, 14, 15, 12);
    }

    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static Vector256<uint> RotateRight16(Vector256<uint> value) => Avx512F.VL.IsSupported
        ? Avx512F.VL.RotateRight(value, 16)
        : Avx2.Shuffle(value.AsByte(), RotateMask16x2).AsUInt32();

    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static Vector256<uint> RotateRight12(Vector256<uint> value) => Avx512F.VL.IsSupported
        ? Avx512F.VL.RotateRight(value, 12)
        : Avx2.Or(Avx2.ShiftRightLogical(value, 12), Avx2.ShiftLeftLogical(value, 20));

    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static Vector256<uint> RotateRight8(Vector256<uint> value) => Avx512F.VL.IsSupported
        ? Avx512F.VL.RotateRight(value, 8)
        : Avx2.Shuffle(value.AsByte(), RotateMask8x2).AsUInt32();

    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private static Vector256<uint> RotateRight7(Vector256<uint> value) => Avx512F.VL.IsSupported
        ? Avx512F.VL.RotateRight(value, 7)
        : Avx2.Or(Avx2.ShiftRightLogical(value, 7), Avx2.ShiftLeftLogical(value, 25));
}
#endif
