// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// The kind of certificate whose rules depend on the key or on other options, and so are applied when it is signed.
/// </summary>
internal enum CertificateProfile
{
    None,
    OpcUaApplication,
    OpcUaAuthority,
    Email,
    SpiffeWorkload,
    DeviceIdentity
}
