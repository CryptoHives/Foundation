// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates;
using CryptoHives.Foundation.Security.Certificates.X509;
using System;
using System.Formats.Asn1;

/// <summary>
/// Creates certificates that <see cref="X509CertificateBuilder"/> rejects.
/// </summary>
internal static class UncheckedCertificate
{
    /// <summary>Issues a certificate, which has version 1 if there are no extensions.</summary>
    public static X509Certificate Issue(string subject, CertificateKey key, CertificateWithKey issuer, params X509Extension[] extensions)
    {
        Asn1Tag versionTag = X509DerEncoding.ContextTag(0, isConstructed: true);
        Asn1Tag extensionsTag = X509DerEncoding.ContextTag(3, isConstructed: true);
        CertificateSignatureAlgorithm algorithm = issuer.Key.DefaultSignatureAlgorithm!;
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            if (extensions.Length > 0)
            {
                using (writer.PushSequence(versionTag)) writer.WriteInteger(2);
            }

            writer.WriteInteger(1);
            writer.WriteEncodedValue(algorithm.EncodedAlgorithmIdentifier.Span);
            issuer.Certificate.Subject.WriteTo(writer);
            using (writer.PushSequence())
            {
                writer.WriteTime(DateTimeOffset.UtcNow.AddDays(-1));
                writer.WriteTime(DateTimeOffset.UtcNow.AddDays(30));
            }

            X509Name.FromString(subject).WriteTo(writer);
            writer.WriteEncodedValue(key.PublicKey.SubjectPublicKeyInfo.Span);
            if (extensions.Length > 0)
            {
                using (writer.PushSequence(extensionsTag))
                {
                    writer.WriteList(extensions, nameof(extensions), static (w, extension) => extension.WriteTo(w));
                }
            }
        }

        return X509CertificateParser.ParseDer(SignedData.Sign(writer.Encode(), issuer.Key, algorithm));
    }
}
