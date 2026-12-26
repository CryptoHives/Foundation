// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#if !NET462
namespace CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using Bcl = System.Security.Cryptography;

/// <summary>
/// An elliptic curve. Converts from and to the in-box type of the same name.
/// </summary>
public readonly struct ECCurve
{
    private readonly Bcl.ECCurve _curve;

    private ECCurve(Bcl.ECCurve curve) => _curve = curve;

    /// <summary>
    /// Gets the identifier of a named curve.
    /// </summary>
    public Bcl.Oid Oid => _curve.Oid;

    /// <summary>
    /// Gets whether the curve is given by its name and not by its parameters.
    /// </summary>
    public bool IsNamed => _curve.IsNamed;

    /// <summary>
    /// Creates a named curve from its OID.
    /// </summary>
    /// <param name="oidValue">The dotted-decimal OID.</param>
    /// <returns>The curve.</returns>
    public static ECCurve CreateFromValue(string oidValue) => Bcl.ECCurve.CreateFromValue(oidValue);

    /// <summary>
    /// Creates a named curve from its name.
    /// </summary>
    /// <param name="oidFriendlyName">The name, for example "nistP256".</param>
    /// <returns>The curve.</returns>
    public static ECCurve CreateFromFriendlyName(string oidFriendlyName) => Bcl.ECCurve.CreateFromFriendlyName(oidFriendlyName);

    /// <summary>
    /// Creates a named curve from its identifier.
    /// </summary>
    /// <param name="curveOid">The identifier.</param>
    /// <returns>The curve.</returns>
    public static ECCurve CreateFromOid(Bcl.Oid curveOid) => Bcl.ECCurve.CreateFromOid(curveOid);

    /// <summary>
    /// Converts to the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator Bcl.ECCurve(ECCurve value) => value._curve;

    /// <summary>
    /// Converts from the in-box type.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    public static implicit operator ECCurve(Bcl.ECCurve value) => new(value);

    /// <summary>
    /// The named curves that the managed algorithms support.
    /// </summary>
    public static class NamedCurves
    {
        /// <summary>
        /// Gets NIST P-256.
        /// </summary>
        public static ECCurve nistP256 => Bcl.ECCurve.NamedCurves.nistP256;

        /// <summary>
        /// Gets NIST P-384.
        /// </summary>
        public static ECCurve nistP384 => Bcl.ECCurve.NamedCurves.nistP384;

        /// <summary>
        /// Gets NIST P-521.
        /// </summary>
        public static ECCurve nistP521 => Bcl.ECCurve.NamedCurves.nistP521;

        /// <summary>
        /// Gets brainpoolP256r1.
        /// </summary>
        public static ECCurve brainpoolP256r1 => Bcl.ECCurve.NamedCurves.brainpoolP256r1;

        /// <summary>
        /// Gets brainpoolP384r1.
        /// </summary>
        public static ECCurve brainpoolP384r1 => Bcl.ECCurve.NamedCurves.brainpoolP384r1;

        /// <summary>
        /// Gets brainpoolP512r1.
        /// </summary>
        public static ECCurve brainpoolP512r1 => Bcl.ECCurve.NamedCurves.brainpoolP512r1;

        /// <summary>
        /// Gets secp256k1, which the in-box type does not list.
        /// </summary>
        public static ECCurve secp256k1 => Bcl.ECCurve.CreateFromValue("1.3.132.0.10");
    }
}
#endif
