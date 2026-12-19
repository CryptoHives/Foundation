// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Formats.Asn1;

/// <summary>
/// The outer shape that certificates, CRLs and OCSP responses share: signed content, algorithm and signature.
/// </summary>
internal readonly struct SignedData
{
    private SignedData(
        ReadOnlyMemory<byte> content, ObjectIdentifier algorithm, ReadOnlyMemory<byte> encodedAlgorithm, ReadOnlyMemory<byte> signature)
    {
        Content = content;
        Algorithm = algorithm;
        EncodedAlgorithm = encodedAlgorithm;
        Signature = signature;
    }

    /// <summary>Gets the signed bytes.</summary>
    public ReadOnlyMemory<byte> Content { get; }

    /// <summary>Gets the signature algorithm.</summary>
    public ObjectIdentifier Algorithm { get; }

    /// <summary>Gets the encoded algorithm identifier.</summary>
    public ReadOnlyMemory<byte> EncodedAlgorithm { get; }

    /// <summary>Gets the signature.</summary>
    public ReadOnlyMemory<byte> Signature { get; }

    /// <summary>
    /// Reads the three fields, which refer to the memory of the reader.
    /// </summary>
    /// <param name="reader">The reader positioned at the signed content.</param>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    public static SignedData Read(AsnReader reader)
    {
        ReadOnlyMemory<byte> content = reader.ReadEncodedValue();
        ObjectIdentifier algorithm = reader.ReadAlgorithmIdentifier(out ReadOnlyMemory<byte> encodedAlgorithm);
        return new SignedData(content, algorithm, encodedAlgorithm, reader.ReadBitStringBytes());
    }

    /// <summary>
    /// Reads the algorithm identifier inside the signed content, which has to be the same as the outer one.
    /// </summary>
    /// <param name="reader">The reader positioned at the algorithm identifier.</param>
    /// <exception cref="AsnContentException">The data is malformed, or the algorithm is different.</exception>
    public void CheckInnerAlgorithm(AsnReader reader)
    {
        if (!reader.ReadEncodedValue().Span.SequenceEqual(EncodedAlgorithm.Span))
            throw new AsnContentException("The signature algorithm differs from the one that is signed.");
    }
}
