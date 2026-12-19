// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

using System;
using System.Collections.Generic;

/// <summary>
/// Remembers for which keys a signature is valid, so that it is verified and counted once.
/// </summary>
/// <param name="verify">Verifies the signature with a key.</param>
internal sealed class SignatureCache(Func<CertificatePublicKey, bool> verify)
{
    private readonly Dictionary<CertificatePublicKey, bool> _results = [];

    /// <summary>
    /// Verifies the signature.
    /// </summary>
    /// <param name="signer">The certificate of the signer.</param>
    /// <param name="limits">The limits. The result has no meaning if they are exceeded.</param>
    public bool IsSignedBy(X509Certificate signer, ValidationLimits limits)
    {
        if (signer.TryGetPublicKey() is not { } key) return false;
        if (_results.TryGetValue(key, out bool isValid)) return isValid;
        if (!limits.TryUseSignature()) return false;

        isValid = verify(key);
        _results.Add(key, isValid);
        return isValid;
    }
}
