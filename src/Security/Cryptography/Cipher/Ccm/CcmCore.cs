// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Cipher;

using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if NET8_0_OR_GREATER
using System.Runtime.Intrinsics;
#endif

/// <summary>
/// Core CCM (Counter with CBC-MAC) operations as specified in RFC 3610.
/// </summary>
/// <remarks>
/// <para>
/// CCM is an authenticated encryption mode for 128-bit block ciphers that combines
/// CBC-MAC for authentication with CTR mode for encryption.
/// </para>
/// <para>
/// <b>Implementation notes:</b>
/// <list type="bullet">
///   <item><description>Defined for 128-bit block ciphers only: AES here, others through <see cref="BlockCipher128"/></description></item>
///   <item><description>Authenticate-then-encrypt construction</description></item>
///   <item><description>Variable tag length (4-16 bytes, even values)</description></item>
///   <item><description>Variable nonce length (7-13 bytes)</description></item>
/// </list>
/// </para>
/// </remarks>
internal unsafe struct CcmCore
{
    /// <summary>
    /// Block size in bytes (128 bits = 16 bytes).
    /// </summary>
    public const int BlockSizeBytes = 16;

    /// <summary>
    /// Minimum tag size in bytes.
    /// </summary>
    public const int MinTagSizeBytes = 4;

    /// <summary>
    /// Maximum tag size in bytes.
    /// </summary>
    public const int MaxTagSizeBytes = 16;

    /// <summary>
    /// Minimum nonce size in bytes.
    /// </summary>
    public const int MinNonceSizeBytes = 7;

    /// <summary>
    /// Maximum nonce size in bytes.
    /// </summary>
    public const int MaxNonceSizeBytes = 13;

    /// <summary>
    /// Maximum number of round key words (AES-256: 4 × (8 + 7) = 60).
    /// </summary>
    private const int MaxRoundKeyWords = 60;

    private fixed uint _roundKeys[MaxRoundKeyWords];
    private readonly int _rounds;
    private readonly BlockCipher128? _blockCipher;
#if NET8_0_OR_GREATER
    private readonly bool _useAes;
#endif

    /// <summary>
    /// Initializes a new instance of the <see cref="CcmCore"/> struct with the specified key and SIMD support.
    /// </summary>
    /// <param name="key">The AES key (16, 24, or 32 bytes).</param>
    /// <param name="simdSupport">The SIMD instruction set to use.</param>
    public CcmCore(ReadOnlySpan<byte> key, SimdSupport simdSupport)
    {
        simdSupport = simdSupport.WithImplicit();

        fixed (uint* p = _roundKeys)
        {
            var roundKeys = new Span<uint>(p, MaxRoundKeyWords);
#if NET8_0_OR_GREATER
            if (AesCoreAesNi.IsSupported && (simdSupport & SimdSupport & SimdSupport.AesNi) != 0)
            {
                _useAes = true;
                _rounds = AesCoreAesNi.ExpandKey(key, MemoryMarshal.Cast<uint, Vector128<byte>>(roundKeys));
            }
            else if (AesCoreArm.IsSupported && (simdSupport & SimdSupport & SimdSupport.ArmAes) != 0)
            {
                _useAes = true;
                _rounds = AesCoreArm.ExpandKey(key, MemoryMarshal.Cast<uint, Vector128<byte>>(roundKeys));
            }
            else
#endif
            {
                _rounds = AesCore.ExpandKey(key, roundKeys);
            }
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CcmCore"/> struct over a non-AES 128-bit block cipher.
    /// </summary>
    /// <param name="blockCipher">The keyed block cipher; <see cref="Clear"/> erases it.</param>
    public CcmCore(BlockCipher128 blockCipher)
    {
        _blockCipher = blockCipher ?? throw new ArgumentNullException(nameof(blockCipher));
    }

    /// <summary>
    /// Gets the SIMD instruction sets supported by AES-CCM on the current platform.
    /// </summary>
    internal static SimdSupport SimdSupport =>
#if NET8_0_OR_GREATER
        (AesCoreAesNi.IsSupported ? SimdSupport.AesNi : SimdSupport.None) |
        (AesCoreArm.IsSupported ? SimdSupport.ArmAes : SimdSupport.None);
#else
        SimdSupport.None;
#endif

    /// <summary>
    /// Clears the round key material.
    /// </summary>
    public void Clear()
    {
        _blockCipher?.Clear();
        fixed (uint* p = _roundKeys)
        {
            CryptographicOperations.ZeroMemory(p, MaxRoundKeyWords);
        }
    }

    /// <summary>
    /// Encrypts and authenticates data using CCM mode with AES.
    /// </summary>
    /// <param name="nonce">The nonce (7-13 bytes).</param>
    /// <param name="plaintext">The plaintext to encrypt.</param>
    /// <param name="associatedData">Additional authenticated data.</param>
    /// <param name="ciphertext">Output buffer for ciphertext.</param>
    /// <param name="tag">Output buffer for authentication tag.</param>
    [SkipLocalsInit]
    public void Encrypt(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> plaintext,
        ReadOnlySpan<byte> associatedData,
        Span<byte> ciphertext,
        Span<byte> tag)
    {
        ValidateParameters(nonce, plaintext, tag);

        int L = 15 - nonce.Length;
        int M = tag.Length;

        // Compute CBC-MAC
        Span<byte> macTag = stackalloc byte[BlockSizeBytes];
        ComputeCbcMac(nonce, plaintext, associatedData, macTag, L, M);

        // Encrypt using CTR mode
        EncryptCtr(nonce, plaintext, ciphertext, L);

        // Encrypt the MAC tag
        Span<byte> s0 = stackalloc byte[BlockSizeBytes];
        FormatCounterBlock(nonce, 0, s0, L);
        EncryptBlockDispatch(s0, s0);

        // XOR MAC with S_0 to get final tag
        for (int i = 0; i < M; i++)
        {
            tag[i] = (byte)(macTag[i] ^ s0[i]);
        }

        CryptographicOperations.ZeroMemory(macTag);
        CryptographicOperations.ZeroMemory(s0);
    }

    /// <summary>
    /// Decrypts and verifies data using CCM mode.
    /// </summary>
    /// <param name="nonce">The nonce (7-13 bytes).</param>
    /// <param name="ciphertext">The ciphertext to decrypt.</param>
    /// <param name="tag">The authentication tag to verify.</param>
    /// <param name="associatedData">Additional authenticated data.</param>
    /// <param name="plaintext">Output buffer for plaintext.</param>
    /// <returns>True if authentication succeeded; otherwise false.</returns>
    [SkipLocalsInit]
    public bool Decrypt(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> ciphertext,
        ReadOnlySpan<byte> tag,
        ReadOnlySpan<byte> associatedData,
        Span<byte> plaintext)
    {
        ValidateParameters(nonce, ciphertext, tag);

        int L = 15 - nonce.Length;
        int M = tag.Length;

        // Decrypt using CTR mode
        DecryptCtr(nonce, ciphertext, plaintext, L);

        // Compute CBC-MAC over decrypted plaintext
        Span<byte> macTag = stackalloc byte[BlockSizeBytes];
        ComputeCbcMac(nonce, plaintext, associatedData, macTag, L, M);

        // Encrypt the computed MAC tag
        Span<byte> s0 = stackalloc byte[BlockSizeBytes];
        FormatCounterBlock(nonce, 0, s0, L);
        EncryptBlockDispatch(s0, s0);

        // XOR to get expected tag
        Span<byte> expectedTag = stackalloc byte[M];
        for (int i = 0; i < M; i++)
        {
            expectedTag[i] = (byte)(macTag[i] ^ s0[i]);
        }

        // Constant-time comparison
        bool authentic = CryptographicOperations.FixedTimeEquals(tag, expectedTag);
        CryptographicOperations.ZeroMemory(macTag);
        CryptographicOperations.ZeroMemory(s0);
        CryptographicOperations.ZeroMemory(expectedTag);
        return authentic;
    }

    [SkipLocalsInit]
    private void ComputeCbcMac(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> message,
        ReadOnlySpan<byte> associatedData,
        Span<byte> mac,
        int L,
        int M)
    {
        // Format B_0 block
        Span<byte> b = stackalloc byte[BlockSizeBytes];
        FormatB0Block(nonce, message.Length, associatedData.Length, L, M, b);

        // Initialize MAC with B_0
        Span<byte> x = stackalloc byte[BlockSizeBytes];
        EncryptBlockDispatch(b, x);

        // Process AAD if present
        if (associatedData.Length > 0)
        {
            ProcessAad(associatedData, x, b);
        }

        CbcMacBlocks(message, x, b);

        // Copy MAC result
        x.Slice(0, M).CopyTo(mac);
        CryptographicOperations.ZeroMemory(x);
        CryptographicOperations.ZeroMemory(b);
    }

    [SkipLocalsInit]
    private void EncryptCtr(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> plaintext,
        Span<byte> ciphertext,
        int L)
    {
        Span<byte> counterBlock = stackalloc byte[BlockSizeBytes];
        Span<byte> keystream = stackalloc byte[BlockSizeBytes];
        ref byte inRef = ref MemoryMarshal.GetReference(plaintext);
        ref byte outRef = ref MemoryMarshal.GetReference(ciphertext.Slice(0, plaintext.Length));
        ref byte ksRef = ref MemoryMarshal.GetReference(keystream);

        nuint offset = 0;
        uint counter = 1; // Start from 1 (0 is used for MAC)

        nuint length = (nuint)plaintext.Length;
        nuint fullBlockLength = length & ~(nuint)(BlockSizeBytes - 1);
        while (offset < fullBlockLength)
        {
            FormatCounterBlock(nonce, counter, counterBlock, L);
            EncryptBlockDispatch(counterBlock, keystream);
            BinaryOperations.Xor128(ref Unsafe.Add(ref inRef, offset), ref ksRef, ref Unsafe.Add(ref outRef, offset));
            offset += BlockSizeBytes;
            counter++;
        }

        if (offset < length)
        {
            FormatCounterBlock(nonce, counter, counterBlock, L);
            EncryptBlockDispatch(counterBlock, keystream);

            BinaryOperations.Xor(ref Unsafe.Add(ref inRef, offset), ref ksRef, ref Unsafe.Add(ref outRef, offset), length - offset);
        }

        CryptographicOperations.ZeroMemory(keystream);
    }

    [SkipLocalsInit]
    private void DecryptCtr(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> ciphertext,
        Span<byte> plaintext,
        int L)
    {
        // CTR decryption is same as encryption
        EncryptCtr(nonce, ciphertext, plaintext, L);
    }

    private static void FormatB0Block(
        ReadOnlySpan<byte> nonce,
        int messageLength,
        int aadLength,
        int L,
        int M,
        Span<byte> b0)
    {
        b0.Clear();

        // Flags byte
        byte flags = (byte)((L - 1) & 0x07);
        flags |= (byte)(((M - 2) / 2) << 3);
        if (aadLength > 0)
        {
            flags |= 0x40;
        }

        b0[0] = flags;

        // Nonce
        nonce.CopyTo(b0.Slice(1, nonce.Length));

        // Message length in the last L bytes, big-endian; the shift makes those bytes lead.
        BinaryStore.WriteUInt64BigEndianTruncated((ulong)messageLength << ((sizeof(ulong) - L) * 8), b0.Slice(BlockSizeBytes - L, L));
    }

    private static void FormatCounterBlock(
        ReadOnlySpan<byte> nonce,
        uint counter,
        Span<byte> block,
        int L)
    {
        block.Clear();

        // Flags byte
        byte flags = (byte)((L - 1) & 0x07);
        block[0] = flags;

        // Nonce
        nonce.CopyTo(block.Slice(1, nonce.Length));

        // Counter in the last L bytes, big-endian; the shift makes those bytes lead.
        BinaryStore.WriteUInt64BigEndianTruncated((ulong)counter << ((sizeof(ulong) - L) * 8), block.Slice(BlockSizeBytes - L, L));
    }

    private void ProcessAad(
        ReadOnlySpan<byte> aad,
        Span<byte> x,
        Span<byte> b)
    {
        b.Clear();
        int pos;

        // Encode AAD length
        // aad.Length is int, so maximum value is int.MaxValue (~2GB)
        // This is always less than 0xFFFFFFFF, so always use medium form for large AAD
        if (aad.Length < 0xFF00)
        {
            // Short form: 2 bytes
            BinaryPrimitives.WriteUInt16BigEndian(b, (ushort)aad.Length);
            pos = sizeof(ushort);
        }
        else
        {
            // Medium form: 6 bytes (0xFFFE + 4 bytes)
            BinaryPrimitives.WriteUInt16BigEndian(b, 0xFFFE);
            BinaryPrimitives.WriteUInt32BigEndian(b.Slice(sizeof(ushort)), (uint)aad.Length);
            pos = sizeof(ushort) + sizeof(uint);
        }

        // Copy AAD
        int aadOffset = 0;
        int remaining = BlockSizeBytes - pos;
        int toCopy = Math.Min(remaining, aad.Length);
        aad.Slice(0, toCopy).CopyTo(b.Slice(pos));
        aadOffset += toCopy;

        // Process first block
        for (int i = 0; i < BlockSizeBytes; i++)
        {
            b[i] ^= x[i];
        }
        EncryptBlockDispatch(b, x);

        CbcMacBlocks(aad.Slice(aadOffset), x, b);
    }

    /// <summary>
    /// Chains <paramref name="data"/> through the CBC-MAC state <paramref name="x"/>, zero-padding the last block.
    /// </summary>
    private void CbcMacBlocks(ReadOnlySpan<byte> data, Span<byte> x, Span<byte> b)
    {
        ref byte dataRef = ref MemoryMarshal.GetReference(data);
        ref byte xRef = ref MemoryMarshal.GetReference(x.Slice(0, BlockSizeBytes));
        ref byte bRef = ref MemoryMarshal.GetReference(b.Slice(0, BlockSizeBytes));

        nuint offset = 0;
        nuint length = (nuint)data.Length;
        nuint fullBlockLength = length & ~(nuint)(BlockSizeBytes - 1);
        while (offset < fullBlockLength)
        {
            BinaryOperations.Xor128(ref Unsafe.Add(ref dataRef, offset), ref xRef, ref bRef);
            EncryptBlockDispatch(b, x);
            offset += BlockSizeBytes;
        }

        if (offset < length)
        {
            b.Clear();
            data.Slice((int)offset).CopyTo(b);
            BinaryOperations.Xor128(ref bRef, ref xRef, ref bRef);
            EncryptBlockDispatch(b, x);
        }
    }

    /// <summary>
    /// Dispatches a single block encryption to the block cipher, or to a hardware-accelerated or managed AES.
    /// </summary>
    [MethodImpl(MethodImplOptionsEx.HotPath)]
    private void EncryptBlockDispatch(Span<byte> input, Span<byte> output)
    {
        if (_blockCipher is not null)
        {
            EncryptBlockCipher(_blockCipher, input, output);
            return;
        }

        fixed (uint* p = _roundKeys)
        {
            var roundKeys = new ReadOnlySpan<uint>(p, MaxRoundKeyWords);
#if NET8_0_OR_GREATER
            if (AesCoreAesNi.IsSupported && _useAes)
            {
                AesCoreAesNi.EncryptBlock(input, output,
                    MemoryMarshal.Cast<uint, Vector128<byte>>(roundKeys), _rounds);
                return;
            }

            if (AesCoreArm.IsSupported && _useAes)
            {
                AesCoreArm.EncryptBlock(input, output,
                    MemoryMarshal.Cast<uint, Vector128<byte>>(roundKeys), _rounds);
                return;
            }
#endif
            AesCore.EncryptBlock(input, output, roundKeys, _rounds);
        }
    }

    // Kept out of EncryptBlockDispatch: a stackalloc there would stop the AES paths inlining.
    [SkipLocalsInit]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void EncryptBlockCipher(BlockCipher128 blockCipher, ReadOnlySpan<byte> input, Span<byte> output)
    {
        // The tag path encrypts S_0 in place, which BlockCipher128 does not allow.
        Span<byte> block = stackalloc byte[BlockSizeBytes];
        input.CopyTo(block);
        blockCipher.EncryptBlock(block, output);
        CryptographicOperations.ZeroMemory(block);
    }

    private static void ValidateParameters(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> tag)
    {
        if (nonce.Length < MinNonceSizeBytes || nonce.Length > MaxNonceSizeBytes)
            throw new ArgumentException($"Nonce must be between {MinNonceSizeBytes} and {MaxNonceSizeBytes} bytes.", nameof(nonce));

        int L = 15 - nonce.Length;
        // A span is shorter than 2^31 bytes, so only a length field under four bytes can be too small.
        if (L < sizeof(int) && data.Length > (1 << (8 * L)) - 1)
            throw new ArgumentException($"Message too large for nonce length {nonce.Length}.", nameof(data));

        if (tag.Length < MinTagSizeBytes || tag.Length > MaxTagSizeBytes)
            throw new ArgumentException($"Tag must be between {MinTagSizeBytes} and {MaxTagSizeBytes} bytes.", nameof(tag));

        // Tag length must be even and in the valid set
        if (tag.Length % 2 != 0)
            throw new ArgumentException("Tag length must be even.", nameof(tag));
    }
}
