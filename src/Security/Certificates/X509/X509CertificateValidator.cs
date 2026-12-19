// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// Provides X.509 certificate signature verification.
/// </summary>
public static class X509CertificateValidator
{
    /// <summary>
    /// Verifies that a certificate's signature was created by the specified issuer certificate.
    /// </summary>
    /// <param name="cert">The certificate to verify.</param>
    /// <param name="issuerCert">The issuer certificate containing the signing public key.</param>
    /// <returns><c>true</c> if the signature is valid; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="cert"/> or <paramref name="issuerCert"/> is <c>null</c>.</exception>
    public static bool VerifySignature(X509Certificate cert, X509Certificate issuerCert)
    {
        if (cert is null) throw new ArgumentNullException(nameof(cert));
        if (issuerCert is null) throw new ArgumentNullException(nameof(issuerCert));

        return VerifyWithPublicKey(cert, issuerCert.SubjectPublicKeyInfoDer);
    }

    /// <summary>
    /// Verifies a self-signed certificate's signature using its own public key.
    /// </summary>
    /// <param name="cert">The self-signed certificate to verify.</param>
    /// <returns><c>true</c> if the signature is valid; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="cert"/> is <c>null</c>.</exception>
    public static bool VerifySelfSigned(X509Certificate cert)
    {
        if (cert is null) throw new ArgumentNullException(nameof(cert));

        return VerifyWithPublicKey(cert, cert.SubjectPublicKeyInfoDer);
    }

    private static bool VerifyWithPublicKey(X509Certificate cert, ReadOnlyMemory<byte> spkiDer) => SignatureVerifier.Verify(
        cert.TbsCertificateDer.Span, cert.SignatureValue.Span, cert.SignatureAlgorithmOid, spkiDer.Span);
}
