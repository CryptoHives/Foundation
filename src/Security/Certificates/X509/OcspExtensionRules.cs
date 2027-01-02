// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Linq;
using System.Security.Cryptography;

/// <summary>
/// The rules for the extensions of OCSP requests and responses (RFC 6960 section 4.4).
/// </summary>
internal static class OcspExtensionRules
{
    /// <summary>
    /// Returns whether an extension belongs in a request.
    /// </summary>
    /// <param name="extension">The extension.</param>
    public static bool IsProcessedInRequest(X509Extension extension) =>
        extension is OcspNonceExtension or OcspAcceptableResponsesExtension or OcspPreferredSignatureAlgorithmsExtension;

    /// <summary>
    /// Returns whether an extension belongs in the request for one certificate.
    /// </summary>
    /// <param name="extension">The extension.</param>
    public static bool IsProcessedInSingleRequest(X509Extension extension) => extension is OcspServiceLocatorExtension;

    /// <summary>
    /// Returns whether an extension belongs in a response.
    /// </summary>
    /// <param name="extension">The extension.</param>
    public static bool IsProcessedInResponse(X509Extension extension) => extension is OcspNonceExtension or OcspExtendedRevokedExtension;

    /// <summary>
    /// Returns whether an extension belongs in the response for one certificate.
    /// </summary>
    /// <param name="extension">The extension.</param>
    public static bool IsProcessedInSingleResponse(X509Extension extension) =>
        extension is OcspCrlReferencesExtension or OcspArchiveCutoffExtension
        || (extension is X509SignedCertificateTimestampsExtension && extension.OidValue == X509SignedCertificateTimestampsExtension.OcspExtensionOid)
        || CrlExtensionRules.IsProcessedInEntry(extension);

    /// <summary>Checks an extension for a new request.</summary>
    /// <param name="extension">The extension, with its own type if it is known.</param>
    /// <exception cref="ArgumentException">The extension is for another place.</exception>
    public static void CheckRequestArgument(X509Extension extension) => Check(extension, IsProcessedInRequest, "OCSP requests");

    /// <summary>Checks an extension for a new request for one certificate.</summary>
    /// <param name="extension">The extension, with its own type if it is known.</param>
    /// <exception cref="ArgumentException">The extension is for another place.</exception>
    public static void CheckSingleRequestArgument(X509Extension extension) =>
        Check(extension, IsProcessedInSingleRequest, "a single OCSP request");

    /// <summary>Checks an extension for a new response.</summary>
    /// <param name="extension">The extension, with its own type if it is known.</param>
    /// <exception cref="ArgumentException">The extension is for another place, or its criticality is wrong.</exception>
    public static void CheckResponseArgument(X509Extension extension)
    {
        Check(extension, IsProcessedInResponse, "OCSP responses");
        if (extension is OcspExtendedRevokedExtension) CertificateExtensionRules.CheckCritical(extension, false);
    }

    /// <summary>Checks an extension for a new response for one certificate.</summary>
    /// <param name="extension">The extension, with its own type if it is known.</param>
    /// <exception cref="ArgumentException">The extension is for another place.</exception>
    public static void CheckSingleResponseArgument(X509Extension extension) =>
        Check(extension, IsProcessedInSingleResponse, "a single OCSP response");

    /// <summary>
    /// Checks the extensions that a caller has passed.
    /// </summary>
    /// <param name="extensions">The extensions, or <c>null</c> for none.</param>
    /// <param name="check">Checks one extension.</param>
    /// <param name="name">The name of the parameter of the caller.</param>
    /// <exception cref="ArgumentException">An extension is malformed, occurs twice or is for another place.</exception>
    public static X509ExtensionCollection CheckArguments(IEnumerable<X509Extension>? extensions, Action<X509Extension> check, string name)
    {
        if (extensions is null) return X509ExtensionCollection.Empty;

        var result = new List<X509Extension>();
        foreach (X509Extension item in extensions)
        {
            X509Extension extension = CertificateExtensionRules.DecodeArgument(item);
            check(extension);
            if (result.Exists(e => e.EncodedOid.Equals(extension.EncodedOid)))
                throw new ArgumentException($"The extension {extension.OidValue} is set twice.", name);
            result.Add(extension);
        }

        return new X509ExtensionCollection(result);
    }

    /// <summary>
    /// Returns whether there is a critical extension that is malformed or not processed.
    /// </summary>
    /// <param name="extensions">The extensions.</param>
    /// <param name="isProcessed">Returns whether an extension is processed.</param>
    public static bool HasUnknownCritical(X509ExtensionCollection extensions, Func<X509Extension, bool> isProcessed) =>
        extensions.Any(extension => extension.Critical && !(isProcessed(extension) && IsWellFormed(extension)));

    /// <summary>
    /// Reads extensions with an explicit tag.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <param name="tagNumber">The number of the tag.</param>
    /// <returns>The extensions, which are empty if the tag is not next.</returns>
    /// <exception cref="AsnContentException">The data is malformed.</exception>
    public static X509ExtensionCollection ReadOptional(AsnReader reader, int tagNumber)
    {
        Asn1Tag tag = X509DerEncoding.ContextTag(tagNumber, isConstructed: true);
        if (!reader.IsNext(tag)) return X509ExtensionCollection.Empty;

        AsnReader wrapper = reader.ReadSequence(tag);
        X509ExtensionCollection extensions = wrapper.ReadExtensions();
        wrapper.ThrowIfNotEmpty();
        return extensions;
    }

    /// <summary>
    /// Writes extensions with an explicit tag, unless there are none.
    /// </summary>
    /// <param name="writer">The writer.</param>
    /// <param name="extensions">The extensions.</param>
    /// <param name="tagNumber">The number of the tag.</param>
    public static void WriteOptional(AsnWriter writer, IReadOnlyCollection<X509Extension> extensions, int tagNumber)
    {
        if (extensions.Count == 0) return;

        using (writer.PushSequence(X509DerEncoding.ContextTag(tagNumber, isConstructed: true)))
        {
            writer.WriteList(extensions, nameof(extensions), static (w, extension) => extension.WriteTo(w));
        }
    }

    private static void Check(X509Extension extension, Func<X509Extension, bool> isProcessed, string target)
    {
        if (!isProcessed(extension) && extension.GetType() != typeof(X509Extension))
            throw new ArgumentException($"The extension {extension.OidValue} is not for {target}.", nameof(extension));
    }

    private static bool IsWellFormed(X509Extension extension)
    {
        try
        {
            X509ExtensionType.Decode(extension);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
