// SPDX-FileCopyrightText: 2025 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Cryptography.Hash;

using System;
using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;

/// <summary>
/// Computes a customizable SHAKE128 (cSHAKE128) output.
/// </summary>
/// <remarks>
/// <para>
/// This is a fully managed implementation of cSHAKE128 based on the Keccak sponge
/// construction. It does not rely on OS or hardware cryptographic APIs, ensuring
/// deterministic behavior across all platforms and runtimes.
/// </para>
/// <para>
/// cSHAKE128 is a customizable variant of SHAKE128 defined in NIST SP 800-185.
/// It supports function name (N) and customization string (S) parameters for domain separation.
/// </para>
/// <para>
/// When both N and S are empty, cSHAKE128 is equivalent to SHAKE128.
/// </para>
/// </remarks>
public sealed class CShake128 : KeccakCore, IExtendableOutput
{
    /// <summary>
    /// The default output size in bits.
    /// </summary>
    public const int DefaultOutputBits = 256;

    /// <summary>
    /// The rate in bytes (1344 bits for cSHAKE128).
    /// </summary>
    public const int RateBytes = 168;

    /// <summary>
    /// The capacity in bytes (256 bits for cSHAKE128).
    /// </summary>
    public const int CapacityBytes = 32;

    /// <summary>
    /// The minimum buffer size needed to call a TryEncodeLeft or TryEncodeRight function.
    /// </summary>
    public const int EncodeBufferLength = 9;

    private readonly int _outputBytes;
    private readonly byte[] _encodedFunctionName;
    private readonly byte[] _encodedCustomization;
    private readonly bool _isCustomized;
    private bool _finalized;
    private int _squeezeOffset;

    /// <summary>
    /// Initializes a new instance of the <see cref="CShake128"/> class.
    /// </summary>
    /// <param name="outputBytes">The desired output size in bytes.</param>
    /// <param name="functionName">The function name string N (for NIST-defined functions).</param>
    /// <param name="customization">The customization string S.</param>
    public CShake128(int outputBytes = DefaultOutputBits / 8, string? functionName = null, string? customization = null)
        : this(KeccakDefault, outputBytes,
              functionName == null ? [] : Encoding.UTF8.GetBytes(functionName),
              customization == null ? [] : Encoding.UTF8.GetBytes(customization))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CShake128"/> class with byte array parameters.
    /// </summary>
    /// <param name="outputBytes">The desired output size in bytes.</param>
    /// <param name="functionName">The function name bytes N.</param>
    /// <param name="customization">The customization bytes S.</param>
    public CShake128(int outputBytes, byte[]? functionName, byte[]? customization)
        : this(KeccakDefault, outputBytes, functionName, customization)
    {
    }

    internal CShake128(SimdSupport simdSupport, int outputBytes, byte[]? functionName, byte[]? customization)
        : base(RateBytes, simdSupport)
    {
        if (outputBytes <= 0) throw new ArgumentOutOfRangeException(nameof(outputBytes), "Output size must be positive.");

        _outputBytes = outputBytes;
        _encodedFunctionName = CShake128.EncodeString(functionName ?? Array.Empty<byte>());
        _encodedCustomization = CShake128.EncodeString(customization ?? Array.Empty<byte>());
        _isCustomized = functionName?.Length > 0 || customization?.Length > 0;

        HashSizeValue = outputBytes * 8;
        Initialize();
    }

    /// <inheritdoc/>
    public override string AlgorithmName => "cSHAKE128";

    /// <inheritdoc/>
    public override int BlockSize => RateBytes;

    /// <summary>
    /// Creates a new instance of the <see cref="CShake128"/> class with default parameters.
    /// </summary>
    public static new CShake128 Create() => new();

    /// <summary>
    /// Creates a new instance of the CShake128 hash function with the specified output length, function name, and
    /// customization string.
    /// </summary>
    /// <param name="outputBytes">The desired length, in bytes, of the hash output. Must be a positive integer.</param>
    /// <param name="functionName">An optional function name as a byte array, used to domain-separate the hash function. Can be null if no function
    /// name is required.</param>
    /// <param name="customization">An optional customization string as a byte array, used to further parameterize the hash function. Can be null if
    /// no customization is required.</param>
    /// <returns>A new CShake128 instance configured with the specified output length, function name, and customization string.</returns>
    public static CShake128 Create(int outputBytes, byte[]? functionName = null, byte[]? customization = null)
        => new(KeccakDefault, outputBytes, functionName, customization);

    /// <summary>
    /// Creates a new instance of the <see cref="CShake128"/> class with specified parameters.
    /// </summary>
    /// <param name="outputBytes">The desired output size in bytes.</param>
    /// <param name="functionName">The function name N (for NIST-defined functions).</param>
    /// <param name="customization">The customization string S (user-defined).</param>
    public static CShake128 Create(int outputBytes, string functionName, string? customization = null)
        => new(outputBytes, functionName, customization);

    internal static CShake128 Create(SimdSupport simdSupport, int outputBytes = DefaultOutputBits / 8, byte[]? functionName = null, byte[]? customization = null)
        => new(simdSupport, outputBytes, functionName, customization);

    internal static CShake128 Create(SimdSupport simdSupport, int outputBytes, string functionName, string? customization = null)
        => new(simdSupport, outputBytes,
            Encoding.UTF8.GetBytes(functionName),
            customization == null ? null : Encoding.UTF8.GetBytes(customization));

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ClearBuffer(_encodedFunctionName);
            ClearBuffer(_encodedCustomization);
        }
        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        _finalized = false;
        _squeezeOffset = 0;

        // If customized, absorb bytepad(encode_string(N) || encode_string(S), rate)
        if (_isCustomized)
        {
            AbsorbBytePad();
        }
    }

    /// <inheritdoc/>
    protected override void HashCore(ReadOnlySpan<byte> source)
    {
        if (_finalized) throw new InvalidOperationException("Cannot add data after finalization.");
        base.HashCore(source);
    }

    /// <inheritdoc/>
    protected override bool TryHashFinal(Span<byte> destination, out int bytesWritten)
    {
        if (destination.Length < _outputBytes)
        {
            bytesWritten = 0;
            return false;
        }

        bytesWritten = _outputBytes;
        Squeeze(destination);
        return true;
    }

    /// <summary>
    /// Squeezes output bytes from the XOF state.
    /// </summary>
    /// <param name="output">The buffer to receive the output.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the instance has been disposed.</exception>
    public void Squeeze(Span<byte> output)
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
        if (!_finalized)
        {
            _buffer[RateBytes - 1] = 0x00;

            // Domain separator: 0x04 for cSHAKE (when customized), 0x1F for SHAKE
            byte domainSep = _isCustomized ? (byte)0x04 : (byte)0x1F;
            _buffer[_bufferLength++] = domainSep;

            int clearLen = RateBytes - 1 - _bufferLength;
            if (clearLen > 0)
            {
                _buffer.AsSpan(_bufferLength, clearLen).Clear();
            }
            _bufferLength = RateBytes - 1;

            _buffer[_bufferLength] |= 0x80;

            _keccakCore.Absorb(_buffer, RateBytes);
            _finalized = true;
            _squeezeOffset = 0;
        }

        _keccakCore.SqueezeXof(output, RateBytes, ref _squeezeOffset);
    }

    /// <inheritdoc/>
    public void Absorb(ReadOnlySpan<byte> input)
    {
        HashCore(input);
    }

    /// <inheritdoc/>
    public void Reset()
    {
        Initialize();
    }

    [SkipLocalsInit]
    private void AbsorbBytePad()
    {
        // bytepad(encode_string(N) || encode_string(S), rate)
        byte[] encodedN = _encodedFunctionName;
        byte[] encodedS = _encodedCustomization;

        // left_encode(rate)
        Span<byte> leftEncodedRate = stackalloc byte[EncodeBufferLength];
        if (!CShake128.TryLeftEncode(leftEncodedRate, RateBytes, out int leftEncodedBytes))
        {
            throw new InvalidOperationException("Failed to encode left rate.");
        }

        int totalLen = leftEncodedBytes + encodedN.Length + encodedS.Length;
        int padLen = (_rateBytes - (totalLen % _rateBytes)) % _rateBytes;

        int paddedLength = totalLen + padLen;
        byte[]? pooledBuffer = null;
        Span<byte> paddedBuffer = paddedLength <= _rateBytes ?
            stackalloc byte[_rateBytes] :
            (pooledBuffer = ArrayPool<byte>.Shared.Rent(paddedLength));

        try
        {
            int offset = 0;
            leftEncodedRate.Slice(0, leftEncodedBytes).CopyTo(paddedBuffer.Slice(offset));
            offset += leftEncodedBytes;

            encodedN.AsSpan(0, encodedN.Length).CopyTo(paddedBuffer.Slice(offset));
            offset += encodedN.Length;

            encodedS.AsSpan(0, encodedS.Length).CopyTo(paddedBuffer.Slice(offset));
            paddedBuffer.Slice(totalLen, padLen).Clear();

            // Absorb the bytepad data
            for (int i = 0; i < paddedLength; i += RateBytes)
            {
                int blockLen = Math.Min(RateBytes, paddedBuffer.Length - i);
                if (blockLen == RateBytes)
                {
                    _keccakCore.Absorb(paddedBuffer.Slice(i, RateBytes), RateBytes);
                }
                else
                {
                    paddedBuffer.Slice(i, blockLen).CopyTo(_buffer.AsSpan(_bufferLength));
                    _bufferLength += blockLen;
                }
            }
        }
        finally
        {
            if (pooledBuffer != null)
            {
                // The customization string is chosen by the caller and can hold private data.
                CryptographicOperations.ZeroMemory(pooledBuffer);
                ArrayPool<byte>.Shared.Return(pooledBuffer);
            }
        }
    }

    /// <summary>
    /// Encodes a byte string with its length prefix (encode_string from SP 800-185).
    /// </summary>
    /// <param name="s">The byte string to encode.</param>
    /// <returns>The encoded byte string.</returns>
    [SkipLocalsInit]
    internal static byte[] EncodeString(byte[] s)
    {
        // Length in bits - use long to avoid overflow
        long lengthInBits = (long)s.Length * 8L;
        Span<byte> lenEncoded = stackalloc byte[EncodeBufferLength];
        if (!TryLeftEncode(lenEncoded, lengthInBits, out int lenBytesWritten))
        {
            throw new InvalidOperationException("Failed to encode string length.");
        }
        byte[] result = new byte[lenBytesWritten + s.Length];
        lenEncoded.Slice(0, lenBytesWritten).CopyTo(result);
        Array.Copy(s, 0, result, lenBytesWritten, s.Length);
        return result;
    }

    /// <summary>
    /// Left-encodes an integer (left_encode from SP 800-185).
    /// </summary>
    internal static bool TryLeftEncode(Span<byte> destination, long x, out int bytesWritten)
    {
        if (x < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Value must be non-negative.");
        }

        if (destination.Length < 2)
        {
            bytesWritten = 0;
            return false;
        }

        if (x == 0)
        {
            destination[0] = 1;
            destination[1] = 0;
            bytesWritten = 2;
            return true;
        }

        byte n = 0;
        for (long t = x; t > 0; t >>= 8)
        {
            n++;
        }

        if (destination.Length < n + 1)
        {
            bytesWritten = 0;
            return false;
        }

        // Shifted so the n significant bytes lead the big-endian encoding.
        BinaryStore.WriteUInt64BigEndianTruncated((ulong)x << ((sizeof(long) - n) * 8), destination.Slice(1, n));

        // Write the length byte
        destination[0] = n;
        bytesWritten = n + 1;

        return true;
    }

    /// <summary>
    /// Right-encodes an integer (right_encode from SP 800-185).
    /// </summary>
    internal static bool TryRightEncode(Span<byte> destination, long x, out int bytesWritten)
    {
        if (x < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Value must be non-negative.");
        }

        if (destination.Length < sizeof(long) + 1)
        {
            bytesWritten = 0;
            return false;
        }

        if (x == 0)
        {
            destination[0] = 0;
            destination[1] = 1;
            bytesWritten = 2;
            return true;
        }

        byte n = 0;
        for (long t = x; t > 0; t >>= 8)
        {
            n++;
        }

        if (destination.Length < n + 1)
        {
            bytesWritten = 0;
            return false;
        }

        // Shifted so the n significant bytes lead the big-endian encoding.
        BinaryStore.WriteUInt64BigEndianTruncated((ulong)x << ((sizeof(long) - n) * 8), destination.Slice(0, n));

        // Write the length byte
        destination[n] = n;
        bytesWritten = n + 1;

        return true;
    }
}
