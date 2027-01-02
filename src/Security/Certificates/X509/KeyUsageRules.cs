// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;

/// <summary>
/// The key usage that fits the algorithm of a key.
/// </summary>
internal static class KeyUsageRules
{
    private const X509KeyUsageFlags DataSigning = X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation;
    private const X509KeyUsageFlags Signing = DataSigning | X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign;

    public static X509KeyUsageFlags GetDefault(CertificateKeyAlgorithm algorithm, bool isAuthority) => algorithm switch {
        _ when isAuthority => X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign,
        CertificateKeyAlgorithm.MLKem => X509KeyUsageFlags.KeyEncipherment,
        CertificateKeyAlgorithm.X25519 or CertificateKeyAlgorithm.X448 => X509KeyUsageFlags.KeyAgreement,
        _ => X509KeyUsageFlags.DigitalSignature
    };

    /// <summary>
    /// Gets the key usage of an OPC UA application (OPC 10000-6 section 6.2.2).
    /// </summary>
    /// <param name="algorithm">The algorithm of the key.</param>
    /// <param name="isSelfSigned">Whether the certificate is signed with its own key.</param>
    public static X509KeyUsageFlags GetOpcUaApplicationDefault(CertificateKeyAlgorithm algorithm, bool isSelfSigned)
    {
        X509KeyUsageFlags usage = algorithm == CertificateKeyAlgorithm.Rsa
            ? DataSigning | X509KeyUsageFlags.KeyEncipherment | X509KeyUsageFlags.DataEncipherment
            : X509KeyUsageFlags.DigitalSignature;
        return isSelfSigned ? usage | X509KeyUsageFlags.KeyCertSign : usage;
    }

    /// <summary>
    /// Gets the key usage for signing and encrypting e-mail with one key, as far as the key can do both.
    /// </summary>
    /// <param name="algorithm">The algorithm of the key.</param>
    public static X509KeyUsageFlags GetEmailDefault(CertificateKeyAlgorithm algorithm) => algorithm switch {
        CertificateKeyAlgorithm.Rsa => X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment,
        CertificateKeyAlgorithm.ECDsa => X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyAgreement,
        _ => GetDefault(algorithm, isAuthority: false)
    };

    /// <summary>
    /// Returns whether a key usage is allowed.
    /// </summary>
    /// <param name="algorithm">The algorithm of the key.</param>
    /// <param name="usage">The key usage.</param>
    /// <param name="canSignCertificates">Whether the certificate belongs to a CA or is signed with its own key.</param>
    public static bool Fits(CertificateKeyAlgorithm algorithm, X509KeyUsageFlags usage, bool canSignCertificates) => algorithm switch {
        // RFC 9881 section 5, RFC 9909 section 6
        CertificateKeyAlgorithm.MLDsa or CertificateKeyAlgorithm.SlhDsa => HasOnly(usage, Signing),
        // RFC 9935 section 5
        CertificateKeyAlgorithm.MLKem => usage == X509KeyUsageFlags.KeyEncipherment,
        // RFC 8410 section 5, RFC 4055 section 1.2
        CertificateKeyAlgorithm.Ed25519 or CertificateKeyAlgorithm.Ed448 or CertificateKeyAlgorithm.RsaPss =>
            HasOnly(usage, canSignCertificates ? Signing : DataSigning),
        CertificateKeyAlgorithm.X25519 or CertificateKeyAlgorithm.X448 =>
            usage is X509KeyUsageFlags.KeyAgreement
                or (X509KeyUsageFlags.KeyAgreement | X509KeyUsageFlags.EncipherOnly)
                or (X509KeyUsageFlags.KeyAgreement | X509KeyUsageFlags.DecipherOnly),
        _ => usage != X509KeyUsageFlags.None
    };

    private static bool HasOnly(X509KeyUsageFlags usage, X509KeyUsageFlags allowed) =>
        usage != X509KeyUsageFlags.None && (usage & ~allowed) == 0;
}
