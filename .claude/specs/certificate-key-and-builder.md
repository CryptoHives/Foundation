# Spec: certificate keys, extensions, and the certificate and CRL builders

Status: draft, not implemented. Base branch: `managed-certificates` (draft PR #382).
Package: `CryptoHives.Foundation.Security.Certificates`, namespace `...Certificates.X509`.

## 1. Goal

Issue X.509 v3 certificates without the platform's certificate stack, with one builder for every
key algorithm, including post-quantum ones. The key decides how a certificate is signed; the
builder has no method per algorithm. CRLs and OCSP responses are signed and verified through
the same keys.

```csharp
using var rsa = RSA.Create(3072);
using var rootKey = CertificateKey.Create(rsa);
using CertificateWithKey root = X509CertificateBuilder.ForSubject("CN=Root")
    .ValidFor(years: 10)
    .AsAuthority()
    .SelfSign(rootKey);

using var mldsa = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65);
using var leafKey = CertificateKey.Create(mldsa);
X509Certificate leaf = X509CertificateBuilder.ForSubject("CN=host")
    .ValidFor(days: 47)
    .WithDnsName("host.example")
    .WithKey(leafKey.PublicKey)
    .IssueFrom(root);

X509Crl crl = X509CrlBuilder.WithNumber(42)
    .ValidFor(days: 7)
    .Revoke(leaf, DateTimeOffset.UtcNow, X509RevocationReason.Superseded)
    .IssueFrom(root);
```

In scope: the key types, the certificate builder, typed extensions for certificates, CRLs and OCSP,
the CRL builder, decoder and verification, OCSP requests and responses, support for short-lived certificates, and the changes to
names, key formats and parsers that they need.

Where .NET has a type for the same purpose, existing code should need few changes. The limits of this goal:

- The extension types have the names, constructors and members of .NET (section 9). They are immutable and reject
  malformed and invalid input, also where .NET accepts it. They do not derive from the .NET types, whose content can be
  changed after a signature was verified.
- The certificate builder, the separate private key and the chain validation keep their own design, as it prevents
  mistakes.
- Code that needs the rest of the .NET API gets an interoperability layer on top of this package when the other steps
  are done. Nothing here is weakened for it.

Chain validation is planned in section 15.

Out of scope, each its own piece of work: PKCS#12, signing requests, conversion to and from
`X509Certificate2`, composite (hybrid) keys. The signing interface must be usable by the request
builder later, so it must not depend on certificates.

## 2. Clean-room rules

The implementation must be written from the RFCs, FIPS documents, this spec and the code on the
base branch only. Do not open, search or diff:

- old branches in this repository that may contain prototyping code
- any checkout or package of other online repositories
- transcripts of earlier sessions about this work

Work in a fresh single-branch clone, so those branches are not present:

```powershell
git clone --single-branch --branch managed-certificates https://github.com/CryptoHives/Foundation.git
```

If one of these sources is seen by accident, stop and tell the user. The author of this spec had
read the excluded library. The API here was designed from the RFCs and this repository; report
anything that looks otherwise.

## 3. Facts about the existing code

Paths are relative to `src/Security/`.

| Area | What is there | Consequence |
| --- | --- | --- |
| `Cryptography/KeyFormats/Spki.cs`, `Pkcs8.cs` | Write and read an algorithm OID **without** parameters; reading rejects parameters | Add support for parameters: RSA needs NULL, EC needs a curve OID. Keep the strict PQC behaviour |
| `Cryptography/Dsa/MLDsa*`, `Dsa/SlhDsa/*`, `Kem/MLKem*` | Complete, with `ImportSubjectPublicKeyInfo`, `ExportSubjectPublicKeyInfo` and PKCS#8 | Use as they are. `SignData`/`VerifyData` with the default context is what certificates need |
| `Cryptography/KeyFormats/PqcKeyOids.cs` | OIDs for all ML-DSA, SLH-DSA and ML-KEM parameter sets | Use, do not repeat |
| `Cryptography/Asymmetric/EC/ECDsaKey.cs` | Signatures are raw `r \|\| s`, each padded to the field size | X.509 needs DER `SEQUENCE { r, s }`; see `Certificates/Common/X509DerEncoding.cs` |
| `Cryptography/Asymmetric/` signing | ECDSA, Ed25519 and Ed448 scalar multiplication depends on the nonce's bit length; RSA reduces modulo the secret primes with branches, and its blinding inverse is variable-time | **Fix first**, as in section 5, "Managed algorithms". New code must not sign with them before that. Verification is fine, as it has no secrets |
| `Certificates/Common/KeyEncoding.cs` | A second implementation of SPKI, PKCS#8 and encrypted PKCS#8 | Do not use in new code. Remove it once nothing calls it |
| `Certificates/X509/X509Name.cs` | Re-encodes names; splits on `,`; no `DC`, escaping or multi-valued RDN | Replace as in section 6 |
| `Certificates/X509/X509CertificateParser.cs` | Does not compare the two signature algorithms; loses extensions if unique identifiers are present | Fix as in section 8 |
| `Certificates/X509/X509CertificateBuilder.cs`, `CertificateProfiles.cs` | One `CreateFor*`/`Build*` pair per algorithm | Replaced by the builder in section 7 |
| `Certificates/X509/X509Extensions.cs` | `ExtensionParsers` reads 17 extensions into tuples; the builders write only some of them | Replaced by typed extensions, section 9 |
| `Certificates/X509/X509CrlBuilder.cs`, `X509CrlParser.cs`, `X509CrlValidator.cs` | One `BuildSigned*` per algorithm; CRL number and authority key identifier, both mandatory, are not written; unknown critical entry extensions are ignored | Replaced as in section 10 |
| `Certificates/X509/OcspResponse.cs` | `VerifySignature` accepts a signature by **any** certificate embedded in the response, so anyone can forge a response | Fix first, as in section 11 |

`MLDsa`, `MLKem`, `SlhDsa`, `CryptographicOperations` and `RandomNumberGenerator` also exist in
`System.Security.Cryptography` on newer targets. Follow the `using OS = System.Security.Cryptography;`
alias pattern of `KeyFormats/`. All public signatures mean **our** PQC types.

## 4. Public types

Signatures are a proposal. Names may change in review; the behaviour in sections 5 to 12 is the
requirement.

```csharp
public enum CertificateKeyAlgorithm { Rsa, RsaPss, ECDsa, Ed25519, Ed448, X25519, X448, MLDsa, SlhDsa, MLKem }

/// Algorithm identifier of a signature: OID plus encoded parameters. Immutable, value equality.
public sealed class CertificateSignatureAlgorithm : IEquatable<CertificateSignatureAlgorithm>
{
    public static CertificateSignatureAlgorithm RsaPkcs1Sha256 { get; }   // also Sha384, Sha512, Sha3_256, Sha3_384, Sha3_512
    public static CertificateSignatureAlgorithm RsaPkcs1Sha1 { get; }     // only with CreateLegacy
    public static CertificateSignatureAlgorithm RsaPssSha256 { get; }     // as for PKCS#1 v1.5
    public static CertificateSignatureAlgorithm ECDsaSha256 { get; }      // as for PKCS#1 v1.5
    public static CertificateSignatureAlgorithm Ed25519 { get; }
    public static CertificateSignatureAlgorithm Ed448 { get; }
    public static CertificateSignatureAlgorithm ForMLDsa(MLDsaAlgorithm algorithm);
    public static CertificateSignatureAlgorithm ForSlhDsa(SlhDsaAlgorithm algorithm);

    public string Oid { get; }
    public ReadOnlyMemory<byte> EncodedAlgorithmIdentifier { get; }
    public HashAlgorithmName? HashAlgorithm { get; }        // null if the whole message is signed
    public RSASignaturePadding? RsaPadding { get; }         // null if not RSA
    public static CertificateSignatureAlgorithm Decode(ReadOnlySpan<byte> algorithmIdentifier);
}

/// Public key only. Immutable, holds no unmanaged state.
public sealed class CertificatePublicKey : IEquatable<CertificatePublicKey>
{
    public static CertificatePublicKey FromSubjectPublicKeyInfo(ReadOnlySpan<byte> source);
    public static CertificatePublicKey FromPem(ReadOnlySpan<char> source);

    public CertificateKeyAlgorithm Algorithm { get; }
    public ReadOnlyMemory<byte> SubjectPublicKeyInfo { get; }
    public ReadOnlyMemory<byte> KeyBits { get; }        // BIT STRING content
    public bool CanVerify { get; }                      // false for X25519, X448, ML-KEM
    public bool VerifyData(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature,
        CertificateSignatureAlgorithm algorithm);
}

/// Signs a digest with a private key that this library cannot read.
public delegate byte[] CertificateDigestSigner(ReadOnlySpan<byte> digest, CertificateSignatureAlgorithm algorithm);
public delegate Task<byte[]> CertificateDigestSignerAsync(ReadOnlyMemory<byte> digest,
    CertificateSignatureAlgorithm algorithm, CancellationToken cancellationToken);

/// How an external signer returns an ECDSA signature: r || s, or a DER SEQUENCE { r, s }.
public enum ECDsaSignatureFormat { Concatenated, Der }

/// A private key and its public key. Abstract so that a key held elsewhere (HSM, key service)
/// can be used by deriving from it.
public abstract class CertificateKey : IDisposable
{
    protected CertificateKey(CertificatePublicKey publicKey);

    public static CertificateKey Create(RSA key);
    public static CertificateKey CreateRsaPss(RSA key, CertificateSignatureAlgorithm? algorithm = null);   // signs with PSS only
    [Obsolete] public static CertificateKey CreateLegacy(RSA key);      // from 1024 bits, SHA-1 possible
    public static CertificateKey Create(ECDsa key);
    public static CertificateKey GenerateECDsa(string curveName);
    public static CertificateKey CreateECDsa(string curveName, ReadOnlySpan<byte> privateKey);
    public static CertificateKey Create(MLDsa key);
    public static CertificateKey Create(SlhDsa key);
    public static CertificateKey Create(MLKem key);
    public static CertificateKey Create(X25519DiffieHellman key);
    public static CertificateKey Create(X448DiffieHellman key);
    public static CertificateKey CreateEd25519(ReadOnlySpan<byte> seed);
    public static CertificateKey CreateEd448(ReadOnlySpan<byte> seed);
    public static CertificateKey ImportPkcs8PrivateKey(ReadOnlySpan<byte> source);      // any algorithm above
    public static CertificateKey ImportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, ReadOnlySpan<byte> source);
    public static CertificateKey ImportFromPem(ReadOnlySpan<char> source);
    public static CertificateKey ImportFromEncryptedPem(ReadOnlySpan<char> source, ReadOnlySpan<char> password);
    public static CertificateKey CreateExternal(CertificatePublicKey publicKey, CertificateDigestSigner signer,
        CertificateSignatureAlgorithm? defaultAlgorithm = null,
        ECDsaSignatureFormat ecdsaFormat = ECDsaSignatureFormat.Concatenated);
    public static CertificateKey CreateExternal(CertificatePublicKey publicKey, CertificateDigestSignerAsync signer,
        CertificateSignatureAlgorithm? defaultAlgorithm = null,
        ECDsaSignatureFormat ecdsaFormat = ECDsaSignatureFormat.Concatenated);

    public CertificatePublicKey PublicKey { get; }
    public abstract bool CanSign { get; }
    public abstract CertificateSignatureAlgorithm? DefaultSignatureAlgorithm { get; }
    public byte[] SignData(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm? algorithm = null);
    protected abstract byte[] SignDataCore(ReadOnlySpan<byte> data, CertificateSignatureAlgorithm algorithm);

    public virtual bool RequiresAsync { get; }          // false; true if only the async methods work
    public Task<byte[]> SignDataAsync(ReadOnlyMemory<byte> data, CertificateSignatureAlgorithm? algorithm = null,
        CancellationToken cancellationToken = default);
    protected virtual Task<byte[]> SignDataCoreAsync(ReadOnlyMemory<byte> data,     // calls SignDataCore
        CertificateSignatureAlgorithm algorithm, CancellationToken cancellationToken);

    public byte[] ExportPkcs8PrivateKey();
    public int GetPkcs8PrivateKeyPemSize();
    public bool TryExportPkcs8PrivateKeyPem(Span<char> destination, out int charsWritten);
    public byte[] ExportEncryptedPkcs8PrivateKey(ReadOnlySpan<char> password, PbeOptions options);
    public string ExportEncryptedPkcs8PrivateKeyPem(ReadOnlySpan<char> password, PbeOptions options);

    public void Dispose();
    protected virtual void Dispose(bool disposing);
}

/// A certificate paired with its private key.
public sealed class CertificateWithKey : IDisposable
{
    public CertificateWithKey(X509Certificate certificate, CertificateKey key, bool ownsKey = false);
    public X509Certificate Certificate { get; }
    public CertificateKey Key { get; }
}
```

`X509Certificate` stays an immutable value without a private key. Gains: `PublicKey`
(`CertificatePublicKey`) and `WithKey(CertificateKey key)`, which returns a `CertificateWithKey`.

### Ownership

- `CertificateKey.Create(RSA)` and `Create(ECDsa)` copy the key parameters and sign with managed code. The
  object passed in is not used afterwards and stays the caller's to dispose.
- `Create` with one of our PQC key types borrows the object. Disposing the `CertificateKey` does not
  dispose it. An imported PQC key belongs to the `CertificateKey` and is disposed with it.
- `CreateExternal` keeps only the public key and the callback. Whatever the callback uses stays the caller's,
  and must live as long as the `CertificateKey`.
- Copied RSA and EC keys and Ed25519 and Ed448 seeds are erased on dispose.
- `SelfSign` borrows its key. `CertificateWithKey.Dispose` disposes the key only if `ownsKey` is
  true, which is meant for importers such as PKCS#12.
- The `CertificateWithKey` constructor throws `ArgumentException` if the key's SPKI differs from the
  certificate's.

### Secrets

Passwords, plaintext private keys, seeds and keys derived from them are secrets.

- No secret is passed, returned or stored as a `string`, in internal code and tests as well. Passwords are
  `ReadOnlySpan<char>` or `ReadOnlySpan<byte>`, as in the PQC key formats.
- A PEM private key is read from `ReadOnlySpan<char>` and written to a `Span<char>` of the caller, through
  the existing `KeyFormats/PemFormat.cs`. Encrypted private keys, certificates, CRLs and public keys may be
  a PEM `string`.
- `Certificates/Common/PemHelper.cs` makes string copies of what it decodes. Use it for public data only, or
  replace it with `PemFormat`.
- Every temporary copy of a secret is erased with our `CryptographicOperations.ZeroMemory`, in a `finally`
  so that it also happens after an exception. Avoid the copy where a span will do.
- Exception messages and `ToString` never contain a secret.
- `CertificateKey` exports the keys that it holds itself as PKCS#8. The export of external keys and derived classes
  throws, so a class for an HSM only implements `SignDataCore` and never needs the key itself.
- `Pkcs12` takes the password as characters, because the MAC and the encryption encode it differently (RFC 7292
  Appendix B.1, RFC 8018). It erases its copies of the password, the derived keys and decrypted content. The
  caller erases the returned private key.

## 5. Key and signature behaviour

### Managed algorithms

Signing, verifying, hashing and key agreement always run in this repository's managed code, on every
target. The platform is used for two things only:

| Platform use | Reason |
| --- | --- |
| Random bytes, through our `RandomNumberGenerator` | The operating system is the only source of entropy |
| Generating an RSA key pair with `RSA.Create` | Finding primes needs reviewed, side-channel safe code, which we do not have. The parameters are exported and the platform object is disposed |

The platform's `RSA` draws on the same kind of system generator as we do, so it offers no better entropy; the
prime search is the reason to use it. No other key type needs the platform: an EC private key is a random
number in [1, n-1], and Ed25519, Ed448, X25519, X448 and the PQC types start from random bytes.

There is no silent fallback to platform signing. A key that cannot be exported, such as one in a TPM, a smart
card, the Windows key store or a key service, makes `Create` throw `CryptographicException` with a message
that names `CreateExternal`. With that, the caller explicitly provides the private-key operation; see
"External signers" below.

Reading legacy encrypted PKCS#8 (TripleDES, RC2) in `KeyFormats/EncryptedPkcs8.cs` keeps using the
platform. Nothing in this spec needs it.

Before managed private-key operations may be used, fix the following under `Cryptography/Asymmetric/`:

| Code | Problem | Fix |
| --- | --- | --- |
| `ECMath.ScalarMul`, `EdwardsCurve.MultiplyBase` | The number of iterations is the bit length of the scalar. For a nonce this can reveal the private key after many signatures | Always iterate over the bit length of the group order, or of the clamped scalar if that is longer |
| `EdwardsCurve`: `ReduceScalar`, `MultiplyAddScalar` | Branches on the nonce hash and on intermediate values of the secret scalar | Fixed iteration count, `ConditionalCopy`, no early exit |
| `RSACore.ModReduce` | Branches while reducing modulo the secret primes | The same |
| `MontgomeryContext.ModExp` | The number of iterations is the bit length of the exponent, also for `dp` and `dq` | Use the length of the prime for secret exponents |
| `RSACore.ModInverse` | Variable-time `BigInteger` inverse of the blinding factor | Invert the product with a second random value, then multiply that value out; or use a constant-time inverse |
| `RSACore.PrivateOp` | The CRT result is returned unchecked. A single calculation fault can reveal a prime | Check the result with the public exponent before returning it |
| `ECDsaCore.Rfc6979K` | Keeps the low bits of the candidate where RFC 6979 §2.3.2 takes the leftmost ones, which differs for P-521; the hash is not reduced modulo n as in §2.3.4 | Follow the RFC |
| All private-key operations | Nonces, scalars, CRT values and blinding factors stay in memory; keys are erased with `Array.Clear` | `CryptographicOperations.ZeroMemory` in a `finally` |

Review every other branch and table index that depends on a secret, in the X25519 and X448 code as well,
and report the result. The JIT gives no guarantee of constant time, so the package documentation must say
that the code is written to avoid secret-dependent branches and memory access, not that it is proven to.

Result for X25519 and X448: no branch or table index depends on the private key or the shared secret. The ladder has a fixed
length and swaps with masks, and the final inversion uses a public exponent. Scalars and ladder values are erased, and so
are the temporary values within `MontgomeryContext`, which take their buffers from `SecretBuffer`.

### Signing

| Key | Private operation | Default signature | Also allowed |
| --- | --- | --- | --- |
| RSA | Managed `RSAPkcs1` and `RSAPss` | PKCS#1 v1.5 with SHA-256 | PKCS#1 with SHA-384/512 and SHA3-256/384/512, PSS with SHA-256/384/512 and SHA3-256/384/512 |
| RSA for PSS only | Managed `RSAPss` | PSS with the hash of the key parameters, or SHA-256 | PSS, as far as the key parameters allow |
| EC P-256, P-384, P-521 | Managed `ECDsaCore`, nonce from RFC 6979 | SHA-256, SHA-384, SHA-512 by curve size | Any of the three, and SHA3-256/384/512 |
| Ed25519, Ed448 | Managed | Itself | Nothing |
| ML-DSA | Managed `MLDsa.SignData`, empty context | Itself | Nothing |
| SLH-DSA | Managed `SlhDsa.SignData`, empty context | Itself | Nothing |
| ML-KEM, X25519, X448 | None; `CanSign` is false | `null` | Nothing |

- An algorithm that does not fit the key throws `ArgumentException` before signing. A key that
  cannot sign throws `InvalidOperationException`.
- RSA keys below 2048 bits are rejected for signing, and SHA-1 is not used for it. The one exception is
  `CertificateKey.CreateLegacy(RSA)`, for old devices such as those that only support the OPC UA policies
  Basic128Rsa15 and Basic256. It accepts keys from 1024 bits, and `RsaPkcs1Sha1` only signs with such a key.
  It is marked `[Obsolete]`, so each use gives a compiler warning, and SHA-256 stays its default. There is no
  legacy option for ECDSA, PSS or external keys.
- Verifying SHA-1 and SHA-224 works; whether it is acceptable is a policy for chain validation.
- Managed ECDSA returns `r || s`; convert it to DER. The ML-DSA and SLH-DSA signature is the raw
  signature as the BIT STRING content.
- `ECDsa.ExportParameters` does not exist on net462. There `Create(ECDsa)` throws
  `PlatformNotSupportedException`. `GenerateECDsa` makes a new key and `CreateECDsa` takes the private key as
  bytes and computes the public key. Both exist on all targets.
- PSS works on every target, including .NET Framework, as it does not depend on the platform.
- A key is checked when it is created: the private key is in range and the public key belongs to it.

### External signers

`CreateExternal` is for RSA and EC keys that cannot be exported. Our managed code hashes the data, and the
callback signs only the digest:

```csharp
// hardwareRsa: an RSA object whose private key stays in the device
using var key = CertificateKey.CreateExternal(issuer.PublicKey,
    (digest, algorithm) => hardwareRsa.SignHash(
        digest.ToArray(), algorithm.HashAlgorithm!.Value, algorithm.RsaPadding!));
var ca = issuer.WithKey(key);                   // signs certificates, CRLs and OCSP responses
```

- The callback gets the plain digest, not a `DigestInfo`, and the algorithm, which gives the hash and the RSA
  padding. For PSS the salt length is the hash length.
- It returns an RSA signature of the modulus length, or for ECDSA `r || s`, each padded to the length of the
  group order in bytes, as `ECDsa.SignHash` does. We convert that to DER. With `ECDsaSignatureFormat.Der` it
  returns DER, which is checked strictly. The format is never guessed. A wrong length or format throws
  `CryptographicException`.
- Every signature from a callback is verified with the public key before it is used. This catches a wrong key,
  padding or format.
- Exceptions from the callback are passed through unchanged.
- `defaultAlgorithm` is for devices that do not support our default. One that does not fit the key throws
  `ArgumentException`.
- Ed25519, Ed448, ML-DSA and SLH-DSA sign the whole message in certificates, not a digest, so `CreateExternal`
  throws `ArgumentException` for them. Such a key is used by deriving from `CertificateKey` and
  implementing `SignDataCore`, or `SignDataCoreAsync` for a remote service.
- The public key comes from the certificate of the key, its SPKI, or a PEM file, so nothing is read from the
  device.

### Asynchronous signers

A key service signs over the network, so its callback is asynchronous:

```csharp
// client: Azure.Security.KeyVault.Keys.Cryptography.CryptographyClient; the key is an RSA key in an HSM
using var key = CertificateKey.CreateExternal(issuer.PublicKey,
    async (digest, algorithm, token) =>
        (await client.SignAsync(SignatureAlgorithm.RS256, digest.ToArray(), token)).Signature,
    CertificateSignatureAlgorithm.RsaPkcs1Sha256);
X509Certificate leaf = await X509CertificateBuilder.ForSubject("CN=host")
    .ValidFor(days: 47)
    .WithDnsName("host.example")
    .WithKey(leafKey.PublicKey)
    .IssueFromAsync(issuer.WithKey(key), cancellationToken);
```

- `SelfSignAsync` and `IssueFromAsync` exist next to every `SelfSign` and `IssueFrom`, for certificates and
  CRLs, and `SignFromAsync` next to `SignFrom` for OCSP responses. They work with every key; local keys complete synchronously.
- With a key that only has an asynchronous callback, `RequiresAsync` is true and the synchronous methods throw
  `InvalidOperationException` naming the asynchronous one. We never block on a task, which can deadlock.
- All checks and the encoding of the signed data run before the first `await`, so a builder that is changed or
  reused meanwhile does not affect the result. Verifying the signature comes after it.
- `ConfigureAwait(false)` throughout. The token is passed to the callback. There are no retries and no
  timeout; those belong to the service's client.
- `Task`, not `ValueTask`: the network call dominates, and .NET Framework needs no extra package.
- The package has no dependency on any cloud SDK. Short examples for the services go into the documentation.

What the services need, from their documentation in December 2026:

| Service | Signs a digest with | ECDSA format | Whole message |
| --- | --- | --- | --- |
| Azure Key Vault Premium, Managed HSM | RSA PKCS#1 and PSS, P-256, P-384, P-521 | RFC 7518, `Concatenated` | Not offered |
| AWS KMS | The same | `Der` | Ed25519, ML-DSA, up to 4096 bytes; above that ML-DSA takes the 64-byte μ |
| Google Cloud KMS | RSA PKCS#1 and PSS, P-256, P-384; no P-521 | `Der` | Ed25519, ML-DSA, SLH-DSA, up to 64 KiB, all in software only |

AWS and Google use a PSS salt of the hash length, as we do. To check for Azure. Google binds the hash and padding
to the key, so `defaultAlgorithm` has to match it. HSMs reached through PKCS#11, such as AWS CloudHSM, use the
synchronous callback.

### Algorithm identifier parameters

| Algorithm | Write | Accept when reading | Source |
| --- | --- | --- | --- |
| `rsaEncryption` key | NULL | NULL | RFC 4055 §1.2, §6 |
| `id-RSASSA-PSS` key | Absent, or PSS parameters | Absent, or PSS parameters | RFC 4055 §1.2, §3.1 |
| `sha*WithRSAEncryption` | NULL | NULL or absent | RFC 4055 §5 |
| RSASSA-PSS | Present; see below | Present; absent hash, MGF, salt and trailer mean the defaults SHA-1, MGF1-SHA-1, 20, 1 | RFC 4055 §3.1 |
| PKCS#1 v1.5 with SHA-3 | NULL | NULL or absent | RFC 9688 §3.1 |
| `ecdsa-with-SHA*`, also with SHA-3 | Absent | Absent | RFC 5758 §3.2, RFC 9688 §3.2 |
| EC public key | Named curve OID | Named curve OID only | RFC 5480 (check) |
| Ed25519, Ed448, X25519, X448 | Absent | Absent | RFC 8410 §3 |
| ML-DSA | Absent | Absent | RFC 9881 §2 |
| SLH-DSA | Absent | Absent | RFC 9909 §3 |
| ML-KEM | Absent | Absent | RFC 9935 §3 |

RSASSA-PSS: write the hash, MGF1 with the same hash, and a salt length equal to the hash length;
omit the trailer. Verification uses the hash and salt length **from the parameters**, requires MGF1
with the same hash, and rejects a trailer other than 1. RFC 4055 §2.1 lets readers see either NULL
or absent parameters in the nested hash identifiers, so accept both. Write
them without parameters, as §2.1 prefers and the platform does.

### Verification

`CertificatePublicKey` rejects an EC point that is not on its curve; `ECDsaCore.Verify` does not check it.

`VerifyData` returns false for a wrong signature, a malformed signature, or an algorithm that does
not fit the key. It throws only for misuse by the caller (`null`, or `CanVerify` is false). A
`catch` without an exception type is not acceptable.

Pre-hash modes are rejected: HashML-DSA must not be used in certificates (RFC 9881 §8.3).
HashSLH-DSA is allowed by RFC 9909 but is not supported in this version.

### Key usage per key type

Validated when a key usage extension is present, for end-entity and CA certificates alike.

| Key | Required | Forbidden | Source |
| --- | --- | --- | --- |
| ML-DSA, SLH-DSA | At least one of digitalSignature, nonRepudiation, keyCertSign, cRLSign | keyEncipherment, dataEncipherment, keyAgreement, encipherOnly, decipherOnly | RFC 9881 §5, RFC 9909 §6 |
| ML-KEM | Exactly keyEncipherment | Everything else | RFC 9935 §5 |
| X25519, X448 | keyAgreement | All except encipherOnly or decipherOnly | RFC 8410 §5 |
| Ed25519, Ed448, end entity | digitalSignature and/or nonRepudiation | The rest (our choice; the RFC has no such list) | RFC 8410 §5 |
| Ed25519, Ed448, CA | At least one of digitalSignature, nonRepudiation, keyCertSign, cRLSign | The rest (our choice) | RFC 8410 §5 |
| RSA, EC | At least one bit | None checked here | RFC 5280 §4.2.1.3 |

`X509KeyUsageFlags` has all flags of RFC 5280, with the values of .NET.

## 6. Names

`X509Name` becomes an immutable name that **keeps its DER encoding**.

- A parsed name returns the bytes it was parsed from. Building never re-encodes it. When issuing,
  the issuer field is a byte copy of the issuer certificate's subject (RFC 5280 §4.1.2.6: it must be
  encoded the same way in both).
- `FromString` and `ToString` follow RFC 4514: last RDN first, `,` between RDNs, `+` within a
  multi-valued RDN, backslash and hex escapes, `#hex` values, dotted-decimal types. Also accept
  quoted values and spaces after separators on input, since users write them. The reversed order is
  what the current code does too.
- Attribute names: CN, O, OU, C, ST, L, STREET, DC, UID, E, SERIALNUMBER. Other types work as
  dotted decimal.
- Encoding of new values: PrintableString for C and SERIALNUMBER, IA5String for DC and E,
  UTF8String for the rest. SET OF members in a multi-valued RDN are sorted as DER requires.
- `Attributes` must be able to show multi-valued RDNs. The current flat list cannot.
- Equality compares type and value, ignoring case and collapsing inner whitespace, and ignores the
  string type. RFC 5280 §7.1 bases this on the LDAP StringPrep profile (RFC 4518), which also
  normalises Unicode; we do not, so document that.
- The empty name is valid.

## 7. Builder

The builder is staged: each stage is an interface that offers only what is valid at that point. A
missing validity, a missing subject key or a CA option on an end-entity certificate does not compile.

| Stage | Reached by | Offers |
| --- | --- | --- |
| Validity | `ForSubject` | `ValidFor`, `ValidBetween` |
| Role | Validity | `AsAuthority`, and everything in the end-entity stage |
| End entity | Any option on the role stage | Common options, end-entity options, `WithKey`, `SelfSign` |
| Authority | `AsAuthority` | Common options, authority options, `WithKey`, `SelfSign` |
| Issue | `WithKey` | `IssueFrom` |

```csharp
public static class X509CertificateBuilder
{
    public static ICertificateValidityStage ForSubject(string distinguishedName);
    public static ICertificateValidityStage ForSubject(X509Name name);
}

public interface ICertificateValidityStage
{
    ICertificateRoleStage ValidFor(int years = 0, int days = 0);
    ICertificateRoleStage ValidFor(TimeSpan duration, TimeSpan backdate = default);
    ICertificateRoleStage ValidBetween(DateTimeOffset notBefore, DateTimeOffset notAfter);
}

public interface ICertificateRoleStage : IEndEntityStage
{
    IAuthorityStage AsAuthority(int? maxIntermediates = null);
}

// Common options; TStage is the stage that continues
public interface ICertificateOptions<TStage>
{
    TStage WithDnsName(string name);
    TStage WithIPAddress(IPAddress address);
    TStage WithUri(string uri);
    TStage WithEmail(string address);
    TStage WithKeyUsage(X509KeyUsageFlags usage);
    TStage WithExtendedKeyUsage(params string[] oids);
    TStage WithCrlDistributionPoint(params string[] uris);
    TStage WithAuthorityInformation(string? ocspUri = null, string? caIssuersUri = null);
    TStage WithSerialNumber(ReadOnlySpan<byte> bigEndian);
    TStage WithoutSubjectKeyIdentifier();
    TStage WithExtension(X509Extension extension);
    TStage SignedWith(CertificateSignatureAlgorithm algorithm);

    ICertificateIssueStage WithKey(CertificatePublicKey key);               // RSA from 2048 bits
    [Obsolete] ICertificateIssueStage WithLegacyKey(CertificatePublicKey key);  // RSA from 1024 bits
    CertificateWithKey SelfSign(CertificateKey key);
    Task<CertificateWithKey> SelfSignAsync(CertificateKey key, CancellationToken cancellationToken = default);
}

public interface IEndEntityStage : ICertificateOptions<IEndEntityStage>
{
    IEndEntityStage WithoutRevocationInformation();     // noRevAvail, section 12
}

public interface IAuthorityStage : ICertificateOptions<IAuthorityStage>
{
    IAuthorityStage WithNameConstraints(X509NameConstraintsExtension constraints);
}

public interface ICertificateIssueStage
{
    X509Certificate IssueFrom(CertificateWithKey issuer);
    Task<X509Certificate> IssueFromAsync(CertificateWithKey issuer, CancellationToken cancellationToken = default);
}
```

Extensions without a method of their own go through `WithExtension` with a type from section 9.

Names, CRL distribution points and service addresses are added by each call; the URIs of one call of
`WithCrlDistributionPoint` lead to the same CRL. The key usage, the extended key usages, the serial number and the
signature algorithm replace those of an earlier call. `AsAuthority` and `WithKey` copy the options, so later changes of
the earlier stage do not affect the next one. Until step 10, `ForSubject` is a member of the old builder class.

One class can implement all stages. It is mutable and not thread-safe. `SelfSign` and `IssueFrom` do
not change it, so one builder can issue several certificates, each with its own random serial number
and, with `ValidFor`, its own start time.

### Defaults

| Field | Default | Source |
| --- | --- | --- |
| Version | 3 | RFC 5280 §4.1.2.1 |
| Serial number | 16 random bytes from our `RandomNumberGenerator`, top bit cleared, first byte not zero | §4.1.2.2 allows at most 20 octets and requires a positive value |
| Validity | None; the first stage asks for it. `ValidFor` starts at signing time, less `backdate`. The end is inclusive, so `notAfter` is the start plus the duration minus one second | §4.1.2.5 |
| Basic constraints | CA: critical with `cA` true. End entity: not written | §4.2.1.9 |
| Key usage | CA: critical, keyCertSign and cRLSign. ML-KEM: critical, keyEncipherment. X25519/X448: critical, keyAgreement. Other end entities: critical, digitalSignature | §4.2.1.3 |
| Subject key identifier | Non-critical, unless `WithoutSubjectKeyIdentifier`. That option is rejected for a CA | §4.2.1.2 |
| Authority key identifier | `IssueFrom`: always, non-critical, the issuer's subject key identifier copied unchanged; computed from the issuer's key if it has none. `SelfSign`: not written, but a typed extension can be added | §4.2.1.1 |
| Subject alternative name | Written if any name was added; critical only if the subject is empty | §4.2.1.6 |

### Encoding rules

- Times are UTC with whole seconds: UTCTime through 2049, GeneralizedTime from 2050 (§4.1.2.5).
  `DateTimeOffset.MaxValue` as `notAfter` becomes `99991231235959Z`, meaning no expiry.
- `tbsCertificate.signature` and `signatureAlgorithm` are the same bytes (§4.1.1.2).
- IPv4 addresses are 4 octets and IPv6 addresses 16 (§4.2.1.6). DNS names, mail addresses and URIs
  are IA5String; non-ASCII input throws, and the message tells the caller to pass the A-label form.
- A default `false` or other DEFAULT value is not written, as DER requires.

### Checks

All checks run before signing and throw `InvalidOperationException` with a message naming the
problem, unless an argument is wrong on its own (`ArgumentException` at the call). Such arguments include the validity, the serial
number, a malformed extension, one that is not for certificates, and one whose criticality RFC 5280 or RFC 9608 forbids.

1. `notAfter` is before `notBefore`, or `notBefore` is before 1950, which UTCTime cannot express.
2. The subject is empty and there is no subject alternative name, or the subject is empty for a CA.
3. An extension occurs twice, including one given both through `WithExtension` and a typed method.
   An extension passed through `WithExtension` replaces the matching default, not a typed call.
4. keyCertSign without `AsAuthority`, or `AsAuthority` with an explicit usage that lacks keyCertSign.
   Exception: `SelfSign` of an end entity allows it, because OPC UA requires it (section 12).
   Only `AsAuthority` makes a CA; basic constraints with `cA` true in `WithExtension` are rejected.
5. Key usage does not fit the subject key (section 5).
6. `AsAuthority` with a key that cannot sign, so an ML-KEM or X25519 CA is impossible.
7. `SelfSign` with a key that cannot sign.
8. The issuer is not a CA, has a key usage without keyCertSign, or has a path length that does not
   allow the certificate being issued (a CA under an issuer with path length 0, or with a
   `maxIntermediates` not smaller than the issuer's).
9. The serial number is zero, negative or longer than 20 octets.
10. An extension is not allowed in this kind of certificate, or with another extension (section 9).

After signing, verify the signature once with the issuer's public key and throw
`CryptographicException` if it fails. This catches calculation faults, and derived keys whose public key does
not belong to the private key.

The certificate's validity is **not** compared with the issuer's; RFC 5280 does not require it.

### Requests

`CsrBuilder.ForSubject` creates PKCS#10 requests (RFC 2986) with the same option names as the certificate builder,
and `Sign` or `SignAsync` with a `CertificateKey`. It writes only the extensions that are set, as the CA decides on
the content. A request has `PublicKey`, which goes into `WithKey`. The CA has to call `VerifySignature` first, and
chooses which requested extensions to copy.

## 8. Parser changes

`X509CertificateParser` needs the following for the types above:

- Keep the exact bytes of issuer and subject (section 6).
- Reject a certificate whose inner and outer signature algorithm identifiers are not byte-equal.
- Read `issuerUniqueID [1]` and `subjectUniqueID [2]` and continue with the extensions.
- Reject duplicate extensions, and data left over at the end of any sequence.
- Accept serial numbers that are zero or negative, which RFC 5280 asks users to handle gracefully.
- Do not fail on an unknown key or signature algorithm. The certificate parses; using its key throws
  `NotSupportedException`.

### Object identifiers and buffers

`AsnReader` and `AsnDecoder` only return an OID as a `string`. Depending on the target and the OID, each
read allocates. The types reworked in steps 3, 5 and 6 avoid this:

- Compare OIDs as DER content bytes, not as text. A `u8` literal of the dotted form does not help, as the
  encoding is binary.
- Keep the known OIDs in one internal table of `static ReadOnlySpan<byte>` properties. A test checks each
  against its dotted form with `AsnWriter`. For PQC, `PqcKeyOids.cs` stays the source; the test covers those
  entries too, so the two cannot differ. Extension types keep the encoded form of their own `ExtensionOid`
  constant in a static field instead, so there is nothing that could differ.
- Use one internal helper to read an OID. It checks for the OBJECT IDENTIFIER tag, takes the content with
  `PeekContentBytes` and advances. Content that matches the table is valid; any other content must still be
  checked as a valid OID encoding, so that malformed input is rejected while parsing.
- `Oid` stays a `string` in the public API, and the public `ExtensionOid` constants stay dotted strings. A
  parsed object creates the string when `Oid` is first read. `Get<T>()`, the duplicate check and the
  algorithm lookup must not read it.
- A parsed certificate, CRL or OCSP response copies its input once. Signed data, names, key, extension values
  and OIDs are slices of that copy, exposed as `ReadOnlyMemory<byte>` instead of the `byte[]` properties of
  today, which also let a caller change a parsed certificate.

### Verify functions

`X509Certificate` gets `VerifySignature(X509Certificate issuer)`, `VerifySignature(CertificatePublicKey
key)` and `VerifySelfSigned()`. They check the signature only, and their documentation must say that a
true result is not trust. All of them, and those of CRL and OCSP, call `CertificatePublicKey.VerifyData`
on the bytes as received. The `X509CertificateValidator` and `X509CrlValidator` classes and the
verification code copied into `OcspResponse` are removed.

Certificate, CRL and OCSP response have the same outer shape: signed data, algorithm, signature. Use one
internal helper to sign and one to read and verify that shape.

## 9. Extensions

Every extension the library reads today, and every one in the tables below, gets a typed class that can
both be built and be decoded. They do not depend on the platform's extension classes, so all targets have
the same set.

```csharp
public class X509Extension                      // no longer sealed
{
    public X509Extension(string oid, ReadOnlySpan<byte> rawData, bool critical);    // also byte[], and Oid for the OID
    public X509Extension(AsnEncodedData encodedExtension, bool critical);           // takes an extension of .NET
    public string OidValue { get; }
    public bool Critical { get; }
    public ReadOnlyMemory<byte> RawDataMemory { get; }

    [Obsolete] public Oid Oid { get; }              // as in .NET, but allocate on each read
    [Obsolete] public byte[] RawData { get; }
}

public sealed class X509CrlNumberExtension : X509Extension      // pattern for all typed extensions
{
    public const string ExtensionOid = "2.5.29.20";
    public X509CrlNumberExtension(BigInteger number);
    public static X509CrlNumberExtension Decode(X509Extension extension);
    public BigInteger Number { get; }
}

public sealed class X509ExtensionCollection
{
    public X509Extension? this[string oid] { get; } // null if absent
    public T? Get<T>() where T : X509Extension;     // null if absent
}
```

- The constructor sets the criticality the RFC asks for. There is a `critical` parameter only where the RFC leaves a
  choice or .NET has one.
- The types that .NET has too use its names and values: `X509BasicConstraintsExtension`, `X509KeyUsageExtension` with
  `X509KeyUsageFlags`, `X509EnhancedKeyUsageExtension`, `X509SubjectKeyIdentifierExtension`,
  `X509AuthorityKeyIdentifierExtension`, `X509SubjectAlternativeNameExtension` and
  `X509AuthorityInformationAccessExtension`. Left out are the setters, `CopyFrom`, `Format` and the empty constructors.
  Members that take or return a .NET certificate, name or public key use the types of this package.
- A member of .NET that copies its data on each read is marked obsolete, and names the member to use instead.
- The key identifier of a key uses the truncated SHA-256 hash by default, where .NET uses SHA-1. The hash algorithm can
  be chosen with `X509SubjectKeyIdentifierHashAlgorithm`.
- The collection returns known extensions as their own type, so that `OfType<T>()` finds them. The properties of a
  malformed one throw, so it is not mistaken for an absent one.
- Decoding is strict DER. Malformed content throws `CryptographicException` when the extension is
  used, not when the certificate is parsed. Wrong criticality in received data is accepted, as the RFC
  5280 rules bind the issuer; exceptions are named below. A `cA` field that is present with its default value
  FALSE is accepted too, as many certificates have it.
- A constructor encodes its arguments and then decodes the result, so both directions share the decoding code.
- Unknown extensions stay available as `X509Extension` with their bytes. A verifier must be able to ask
  which critical extensions it did not understand: `GetCriticalExtensionsExcept(params string[] processedOids)`.
- The existing chain validator rejects precertificates. It does not enforce name constraints, policies or other
  critical extensions until it is reworked.
- Names inside extensions use one `X509GeneralName` type with all nine choices of RFC 5280 §4.2.1.6.
  Today only DNS, mail, URI and IP address exist. Directory names are needed for CRLs; `otherName` carries
  the user principal name of smart card certificates. x400Address and ediPartyName are kept as raw bytes.
- The obsolete OIDs 2.5.29.1 and 2.5.29.7 get no typed class.

### Certificate extensions

"Now" says what the managed code can do today: R reads it, W writes it.

| Extension | OID | Critical | Now | Rules | Source |
| --- | --- | --- | --- | --- | --- |
| Authority key identifier | 2.5.29.35 | No | RW | Write the key identifier; read all three fields | RFC 5280 §4.2.1.1 |
| Subject key identifier | 2.5.29.14 | No | RW | | §4.2.1.2 |
| Key usage | 2.5.29.15 | Yes | RW | Section 5 | §4.2.1.3 |
| Private key usage period | 2.5.29.16 | No | RW | Not in RFC 5280. At least one time; the tags are implicit | RFC 3280 §4.2.1.4 |
| Certificate policies | 2.5.29.32 | Choice | R | Each policy once; CPS URI and user notice qualifiers | §4.2.1.4 |
| Policy mappings | 2.5.29.33 | Yes | - | CA only; never from or to anyPolicy | §4.2.1.5 |
| Subject alternative name | 2.5.29.17 | Only if the subject is empty | RW | At least one name | §4.2.1.6 |
| Issuer alternative name | 2.5.29.18 | No | - | | §4.2.1.7 |
| Basic constraints | 2.5.29.19 | Yes for a CA | RW | Path length only with `cA` | §4.2.1.9 |
| Name constraints | 2.5.29.30 | Yes | R, DNS only | CA only; not empty; DNS, IP, mail, URI and directory names | §4.2.1.10 |
| Policy constraints | 2.5.29.36 | Yes | R | CA only | §4.2.1.11 |
| Extended key usage | 2.5.29.37 | Choice, default no | RW | Not critical with anyExtendedKeyUsage. Add the OCSP signing OID 1.3.6.1.5.5.7.3.9 | §4.2.1.12 |
| CRL distribution points | 2.5.29.31 | No | RW, URI only | `cRLIssuer` and reasons too; omit `cRLIssuer` if it is the certificate issuer | §4.2.1.13 |
| Inhibit anyPolicy | 2.5.29.54 | Yes | R | CA only | §4.2.1.14 |
| Freshest CRL | 2.5.29.46 | No | R | | §4.2.1.15 |
| Authority information access | 1.3.6.1.5.5.7.1.1 | No | RW | | §4.2.2.1 |
| Subject information access | 1.3.6.1.5.5.7.1.11 | No | - | | §4.2.2.2 |
| TLS feature ("must staple") | 1.3.6.1.5.5.7.1.24 | No | RW | List of TLS extension numbers. Under a CA that has it, the same or a larger set | RFC 7633 |
| OCSP no check | 1.3.6.1.5.5.7.48.1.5 | No | RW | Only with the OCSP signing key usage | RFC 6960 §4.2.2.2 |
| No revocation available | 2.5.29.56 | No | - | Section 12 | RFC 9608 |
| Signed certificate timestamps | 1.3.6.1.4.1.11129.2.4.2 | No | - | Read the list and its entries; write it as given. Getting timestamps from a log is out of scope | RFC 6962 §3.3 |
| Precertificate poison | 1.3.6.1.4.1.11129.2.4.3 | Yes | - | NULL. A certificate with it must never be accepted as valid | RFC 6962 §3.1 |

### CRL extensions

| Extension | OID | Critical | Now | Rules | Source |
| --- | --- | --- | --- | --- | --- |
| Authority key identifier | 2.5.29.35 | No | - | Always written | RFC 5280 §5.2.1 |
| Issuer alternative name | 2.5.29.18 | No | - | | §5.2.2 |
| CRL number | 2.5.29.20 | No | - | Always written; 0 or more, at most 20 octets | §5.2.3 |
| Delta CRL indicator | 2.5.29.27 | Yes | RW | `BigInteger`, not `long` as today | §5.2.4 |
| Issuing distribution point | 2.5.29.28 | Yes | RW, partly | Also the only-user, only-CA and only-attribute flags and reasons; at most one of the three flags | §5.2.5 |
| Freshest CRL | 2.5.29.46 | No | - | Not in a delta CRL | §5.2.6 |
| Authority information access | 1.3.6.1.5.5.7.1.1 | No | - | Only the CA issuers method | §5.2.7 |

### CRL entry extensions

| Extension | OID | Critical | Now | Rules | Source |
| --- | --- | --- | --- | --- | --- |
| Reason code | 2.5.29.21 | No | RW | Values 0 to 6 and 8 to 11. Omit for unspecified. removeFromCRL only in delta CRLs | RFC 5280 §5.3.1 |
| Invalidity date | 2.5.29.24 | No | - | GeneralizedTime | §5.3.2 |
| Certificate issuer | 2.5.29.29 | Yes | - | For indirect CRLs. Applies to the following entries until the next one | §5.3.3 |

### OCSP extensions

These come first; the messages that carry them are in section 11.

| Extension | OID | Where | Rules | Source |
| --- | --- | --- | --- | --- |
| Nonce | 1.3.6.1.5.5.7.48.1.2 | Request, response | We send 32 random bytes. Accept 1 to 128 | RFC 9654 §2.1 |
| CRL references | 1.3.6.1.5.5.7.48.1.3 | Single response | URL, number and time, all optional | RFC 6960 §4.4.2 |
| Acceptable responses | 1.3.6.1.5.5.7.48.1.4 | Request | | §4.4.3 |
| Archive cutoff | 1.3.6.1.5.5.7.48.1.6 | Single response | GeneralizedTime | §4.4.4 |
| Service locator | 1.3.6.1.5.5.7.48.1.7 | Single request | | §4.4.6 |
| Preferred signature algorithms | 1.3.6.1.5.5.7.48.1.8 | Request | In order of preference | §4.4.7 |
| Extended revoked | 1.3.6.1.5.5.7.48.1.9 | Response | NULL, never critical | §4.4.8 |
| Signed certificate timestamps | 1.3.6.1.4.1.11129.2.4.5 | Single response | As for certificates | RFC 6962 §3.3 |
| CRL entry extensions | as above | Single response | | RFC 6960 §4.4.5 |

## 10. Certificate revocation lists

### Builder

Same stages and the same signing as the certificate builder. The CRL number and the validity are
mandatory (RFC 5280 §5.2.3, §5.1.2.5), so they are the first two stages.

```csharp
public static class X509CrlBuilder
{
    public static ICrlValidityStage WithNumber(BigInteger number);
}

public interface ICrlValidityStage
{
    ICrlStage ValidFor(int days);
    ICrlStage ValidFor(TimeSpan duration);
    ICrlStage ValidBetween(DateTimeOffset thisUpdate, DateTimeOffset nextUpdate);
}

public interface ICrlStage
{
    ICrlStage Revoke(X509Certificate certificate, DateTimeOffset revokedAt, X509RevocationReason reason = X509RevocationReason.Unspecified);
    ICrlStage Revoke(ReadOnlySpan<byte> serialNumber, DateTimeOffset revokedAt, X509RevocationReason reason = X509RevocationReason.Unspecified);
    ICrlStage Revoke(X509CrlEntry entry);                       // with further entry extensions
    ICrlStage WithEntriesFrom(X509Crl previous, Func<X509CrlEntry, bool>? filter = null);  // carry over to the next CRL
    ICrlStage AsDeltaOf(BigInteger baseCrlNumber);
    ICrlStage WithIssuingDistributionPoint(X509IssuingDistributionPointExtension extension);
    ICrlStage WithExtension(X509Extension extension);
    ICrlStage SignedWith(CertificateSignatureAlgorithm algorithm);

    X509Crl IssueFrom(CertificateWithKey issuer);
    Task<X509Crl> IssueFromAsync(CertificateWithKey issuer, CancellationToken cancellationToken = default);
}
```

`X509CrlEntry` replaces `RevokedCertificate`: serial number, revocation date, extensions, and
`Reason`, `InvalidityDate` and `CertificateIssuer` read from them. `X509RevocationReason` has the names and values of
the .NET type, including `WeakAlgorithmOrKey` (11) from X.509 (2019).

- Always version 2. The issuer name is a byte copy of the issuer certificate's subject. The authority
  key identifier is the issuer's subject key identifier, as for certificates.
- Without entries, the list of revoked certificates is absent, not empty (§5.1.2.6).
- Times follow section 7.
- The issuer needs cRLSign if it has a key usage. It does not have to be a CA: a CA may delegate CRLs to
  another certificate (RFC 5280 §5).
- The signature is verified once after signing, as for certificates.

Checks, with the exceptions of section 7:

1. `nextUpdate` is not after `thisUpdate`.
2. The same certificate is revoked twice. RFC 5280 has no rule for this; rejecting it is our choice.
3. A certificate was not issued by the CRL issuer, unless the issuing distribution point says the CRL is
   indirect. The builder then writes the certificate issuer extension where the issuer changes.
4. removeFromCRL outside a delta CRL, freshest CRL inside one, or a base number that is not below the
   CRL's own number.
5. An extension occurs twice, or an issuing distribution point is empty.

### Decoder

- Follow section 8 for names, algorithm identifiers, duplicate extensions and trailing data.
- Read all entry extensions and keep them. Apply the certificate issuer extension to the entries after it.
- Accept version 1 CRLs and a missing `nextUpdate`, which real CAs still produce. Report the latter in
  `Verify`.
- The PEM label must be `X509 CRL`. Today it is ignored.
- A CRL can have hundreds of thousands of entries. Finding one must not scan the list: index by issuer and
  serial number on first use. The entry objects can be created on demand.

### Verify

```csharp
public bool VerifySignature(X509Certificate issuer);            // signature only
public bool VerifySignature(CertificatePublicKey key);
public CrlVerificationStatus Verify(X509Certificate issuer, DateTimeOffset? time = null);
public CertificateRevocationStatus GetStatus(X509Certificate certificate);
```

`Verify` returns flags, with zero meaning usable: wrong signature, issuer name differs, issuer lacks
cRLSign, authority key identifier does not match, not yet valid, expired, no `nextUpdate`, unknown critical
extension in the list or in any entry. An unknown critical extension makes the whole CRL unusable
(RFC 5280 §5.2, §5.3).

`GetStatus` returns `NotRevoked`, `Revoked` with the entry, or `Unknown`. It is `Unknown` if the CRL does
not cover the certificate: another issuer, or excluded by the issuing distribution point. A delta CRL
alone only answers `Revoked` or `Unknown`; a method that takes the base and the delta combines them, with
removeFromCRL clearing an entry. The caller has to use `Verify` first, and the documentation must say so.
The two `IsRevoked` methods are removed: they compare only the serial number.

A CRL covers a certificate as in RFC 5280 §6.3.3 step b. A CRL for some reasons only, or a distribution point with
reasons, never gives `NotRevoked`. A CRL of another issuer counts only if it is indirect and a distribution point of the
certificate names its issuer. A delta CRL that does not fit the base (§5.2.4) gives `Revoked` from the base, or `Unknown`.

Whether the CRL issuer's own certificate is trusted is decided in chain validation (section 15), which must end at the
same trust anchor as the certificate being checked (RFC 5280 §6.3.3).

## 11. OCSP

**Requests.** `OcspRequest` writes and reads requests with the extensions of section 9. `Decode` is for
responders: it rejects a request that is malformed, names a certificate twice, has a nonce of a wrong length or an
unknown critical extension. The signature of a request is not verified.

**Verification of a response.** The signer must be one of (RFC 6960 §4.2.2.2):

1. the CA that issued the certificate in question, or
2. a certificate issued **directly** by that CA, with the OCSP signing extended key usage, valid at the
   time of checking, or
3. a responder the caller has configured as trusted.

Embedded certificates are only candidates for 2 and are checked in full. The responder ID must match the
signer. `thisUpdate` must not be in the future, `nextUpdate` not in the past, the nonce must match if one
was sent and the response has one, and the certificate ID must be the one asked for and belong to the CA. Unknown
critical extensions make the response unusable.

`OcspResponse.Verify` checks all of this and returns flags, like the one for CRLs. The time, the nonce, a clock
tolerance and the trusted responders are options. The caller checks whether the certificate of a responder without
the no check extension is revoked.

**Signing.** `OcspResponseBuilder` follows the CRL builder: `ValidFor` or `ValidBetween`, then `Good`, `Revoked` or
`Unknown` per certificate ID, `WithNonce`, `SignFrom(responder)` and `SignFromAsync`:

- The signature is over the DER encoding of `ResponseData`, made with `CertificateKey.SignData`. Unlike
  certificates and CRLs, the algorithm identifier appears only once, outside the signed data.
- The signer is a `CertificateWithKey`: the CA itself, or a delegated responder. Such a responder
  certificate can already be issued with section 7: the OCSP signing extended key usage, digitalSignature
  and the no check extension, usually with a short life. Its certificate is embedded in the response.
- The response holds the responder ID (the signer's name, or the SHA-1 hash of its key), the time it was
  produced, and for each certificate its ID, status, `thisUpdate` and `nextUpdate`. Times are
  GeneralizedTime.
- A responder with a key usage needs digitalSignature. This includes the CA itself, whose default key usage does not
  have it (RFC 5280 §4.2.1.3). Verification does not insist on it for the CA, as many CAs leave it out.
- Error responses (`tryLater`, `malformedRequest` and so on) are not signed. `OcspResponse.CreateError` makes them.
- Where the status comes from, and the HTTP side, stay with the caller.

PQC signatures make each response several kilobytes larger. This does not change the API, but is a reason to
prefer short-lived certificates.

## 12. Short-lived certificates and profiles

Short-lived certificates replace revocation: they expire before revoking them would have helped. Public
TLS certificates are limited to 200 days since 2026-03-15, 100 days from 2027-03-15 and 47 days from
2029-03-15 (CA/Browser Forum TLS Baseline Requirements §1.2.2).

### Issuing

- Durations of hours must work, so `ValidFor` takes a `TimeSpan`. Let's Encrypt, for example, uses 160
  hours.
- `backdate` moves the start into the past for clients whose clock is behind. It is part of the duration,
  not added to it, so a limit is never exceeded.
- The end is inclusive: one day is `notBefore` + 86,399 seconds. Getting this wrong exceeds a limit by one
  second.
- `WithoutRevocationInformation` writes the "no revocation available" extension (RFC 9608). The builder
  rejects it together with CRL distribution points, freshest CRL or an OCSP address. It exists only for end
  entities. The CA issuers address is still allowed.
- It is never added automatically. Leaving out all revocation information without the extension is also
  valid, and is what the Baseline Requirements allow for short-lived certificates.
- Renewal happens often, so the builder is reusable, and issuing needs no state besides the issuer. Renewing
  with a new key must be as easy as with the old one.

### Verifying

For chain validation (section 15):

- Skip the revocation check, without an error, for a certificate with a valid "no revocation available"
  extension, or OCSP no check on a responder (RFC 9608 §4).
- A certificate that has the extension but is a CA, or also has CRL or OCSP addresses, is invalid (RFC 9608
  §3).
- An option lets the caller accept an unknown status up to a total lifetime they choose. It is off by default and the
  library has no built-in limit, because such limits change. A certificate that is known to be revoked is still rejected.
- Missing revocation information is reported as "unknown", never as "not revoked".
- The time to check against is a parameter. A clock tolerance can be set and is zero by default; with
  certificates that live for hours, a fixed tolerance would be a large part of their life.

### Profiles

`CertificateProfiles` has extension methods for the role stage, next to `AsAuthority`: `AsTlsServer`,
`AsShortLivedTlsServer`, `AsTlsClient`, `AsOpcUaApplication`, `AsOpcUaAuthority`, `AsOcspResponder`, `AsCodeSigner`,
`AsTimestampAuthority`, `AsEmail`, `AsSpiffeWorkload` and `AsDeviceIdentity`. Each returns a
stage with the right options set, so a caller can still change them. The key usage of an OPC UA application follows from
the key and from whether it signs itself, so one method covers RSA, ECC and self-signed certificates. The names in the
subject and the single URI are checked before signing.

| Profile | Content | Source |
| --- | --- | --- |
| TLS server | DNS names or IP addresses; serverAuth; digitalSignature; no keyEncipherment; empty subject allowed | Baseline Requirements §7.1.2; see section 14 |
| TLS server, short-lived | As above, `TimeSpan` validity, no CRL or OCSP address, no subject key identifier, optional "no revocation available" | Let's Encrypt "shortlived" profile |
| TLS client | clientAuth; digitalSignature | |
| OPC UA application, RSA | CN and O in the subject; exactly one URI, the application URI; DNS name or IP address; digitalSignature, nonRepudiation, keyEncipherment, dataEncipherment; serverAuth and clientAuth; basic constraints present with `cA` false | OPC 10000-6 §6.2.2 |
| OPC UA application, ECC | As above, but only digitalSignature is required, and the extended key usages are optional. The current profile sets the two encipherment bits for ECC too; remove them | §6.2.2 |
| OPC UA application, self-signed | Also keyCertSign and an authority key identifier | §6.2.2 |
| OPC UA CA and its CRL | CN; authority key identifier in both, also for a self-signed CA | §6.2.4, §6.2.5 |
| OCSP responder | OCSP signing; digitalSignature; OCSP no check | RFC 6960 §4.2.2.2 |
| Code signer | codeSigning; digitalSignature | CA/Browser Forum code signing requirements §7.1.2.3 |
| Time stamping authority | Only timeStamping, critical; digitalSignature | RFC 3161 §2.3 |
| E-mail | Addresses; emailProtection; RSA digitalSignature and keyEncipherment, EC digitalSignature and keyAgreement, others by algorithm | CA/Browser Forum S/MIME requirements §7.1.2.3 |
| SPIFFE workload | Exactly one URI, the SPIFFE ID with a path; serverAuth and clientAuth; digitalSignature | X509-SVID §2 to §4 |
| Device identity (IDevID) | Device serial number in the subject; digitalSignature; no extended key usage; usually no expiry | IEEE 802.1AR, RFC 8995 §2.3.1 |

The limits of public CAs on validity, key sizes and policies are not enforced, as private CAs do not need them and they
change often. The policy OIDs of the CA/Browser Forum are constants of `X509PolicyInformation`.

The self-signed OPC UA certificate needs keyCertSign with `cA` false, which RFC 5280 §4.2.1.3 forbids. The
exception in section 7, check 4, exists only for this.

## 13. Work order and tests

Each step is one commit, or PR, that builds on its own.

1. **OCSP fix:** responses signed by an arbitrary embedded certificate must no longer verify. Small, and
   independent of the rest.
2. **Key formats:** parameters in `Spki` and `Pkcs8`, reachable from the Certificates package through
   the existing `InternalsVisibleTo`.
3. **Names:** section 6, `X509GeneralName`, and the parser changes of section 8, including the OID table and
   helper.
4. **Managed private-key operations:** the fixes of section 5, "Managed algorithms", and managed EC key
   generation. Changes the Cryptography package only and does not depend on steps 2 and 3. The existing
   builders already sign with this code, so nothing may be published before this step.
5. **Keys:** `CertificateSignatureAlgorithm`, `CertificatePublicKey`, `CertificateKey`, the verify
   functions and the shared sign and verify helpers.
6. **Extensions:** section 9. First those a certificate or CRL needs, then the rest in any order.
7. **Certificate builder:** section 7, all algorithms at once, as the key hides the difference.
8. **CRL:** builder, decoder and verification, section 10.
9. **Profiles and short-lived certificates:** section 12, without the part on chain validation.
10. **Migration:** move the tests to the new builders, then delete the old `CreateFor*`, `Build*` and
   `ExtensionParsers` members and `KeyEncoding`, which includes replacing the request builder. Nothing has been
   published, so no compatibility is needed.
11. **OCSP:** decoding requests, verification and signing of responses, section 11.
12. **Pooled writers:** `PooledAsnWriter` in `Cryptography/Asn1` is the one pool for both packages. Every
   `AsnWriter` that is created per call comes from it. Writers for static tables stay as they are.
   - Get the writer with `using var`, so it is also returned after an exception, and never use it afterwards.
   - Returning erases the content. This relies on `Reset` and buffer growth erasing the old content, which a test
     checks on every target framework.
   - Writers with more than 1 KB of content are erased but not kept. The pool keeps at most 128 writers.
   - A private key is written directly into its `PrivateKeyInfo`, without a copy in between.
13. **Managed RC2 and TripleDES:** older PFX and encrypted PKCS#8 files use these ciphers. `Rc2Core` (RFC 2268)
   and `TripleDesCore` (NIST SP 800-67) decrypt them on every platform, also where the platform has no RC2.
   - Internal and decryption only, with CBC. RC2 has effective key sizes of 40 and 128 bits in these files,
     TripleDES has two or three keys. New files never use either.
   - The expanded keys are erased.
   - Tested with the vectors of RFC 2268 §5, the NIST example values for TripleDES, and files from BouncyCastle, on
     every platform.

Tests to have, in `tests/Security/Certificates/X509`, parameterised over key types where possible:

- Managed signing: the vectors of RFC 6979 Appendix A.2 for P-256, P-384 and P-521, RFC 8032 §7, and NIST
  vectors for RSA. Signatures verify with the platform and BouncyCastle, and theirs with ours.
- Scalar multiplication is correct for 1, n-1 and scalars with many leading zero bits. The three reductions
  match `BigInteger` for random and edge values.
- A fault injected into one half of the RSA CRT calculation throws, and no signature is returned.
- The only platform algorithm in `src/Security/Certificates` and `Cryptography/Asymmetric` is RSA key
  generation. A test or analyzer rule enforces this, for example with a list of banned symbols.
- A non-exportable platform key is rejected by `Create`, and signs a certificate and a CRL through
  `CreateExternal`. Test RSA with PKCS#1 and PSS, and every EC curve, with a callback on a platform key; on
  Windows also with a non-exportable CNG key.
- `CreateExternal`: the callback gets the expected digest; both ECDSA formats work; another key, the format that
  was not declared and a wrong length are rejected; an Ed25519 or PQC public key is rejected.
- Asynchronous signing, with a callback that completes later on another thread: certificates and CRLs are
  valid; every key type works through the asynchronous methods; changing the builder while a signature is
  pending has no effect; cancellation and exceptions reach the caller; the synchronous methods throw. No test
  needs a cloud account.
- Every signing key type self-signs, and issues a leaf for every key type, including ML-KEM.
- Platform verification: certificates with RSA and ECDSA keys load in the platform's
  `X509Certificate2`, and its chain accepts a leaf under its root. PQC certificates are checked with
  BouncyCastle, if the referenced version supports them, and with the platform on .NET 10 and later
  where `MLDsa.IsSupported`.
- A leaf issued by a platform-made CA with the default name encoding chains in `X509Chain`. This
  fails today because the issuer name is re-encoded.
- Certificates made by the platform's `CertificateRequest` parse and verify, including PSS with
  each hash.
- Example certificates from the RFCs parse and verify: RFC 8410 §10.2, RFC 9881 Appendix C.3,
  RFC 9909 Appendix C.3, RFC 9935 Appendix C.3.
- RFC 4514 §4 examples, plus `DC=`, escaped and quoted commas, and multi-valued RDNs, round-trip.
- One test per check in section 7, and one per accepted or rejected parameter form in section 5.
- Every typed extension round-trips, and matches the bytes written by BouncyCastle or the platform where
  they support it.
- CRLs: every signing key type; load in the platform and BouncyCastle; a CRL made by the platform's
  `CertificateRevocationListBuilder` parses and verifies; empty, delta and indirect CRLs; an unknown
  critical extension in an entry makes the CRL unusable; one test per check in section 10.
- OCSP: a response signed by an unrelated embedded certificate is rejected, as is a responder without the
  OCSP signing usage or issued by another CA. Every signing key type; requests and responses are exchanged with
  BouncyCastle in both directions; one test per check of `Verify`.
- Validity: 47 days and 160 hours give the exact `notAfter`, with and without `backdate`.
- "No revocation available" with each forbidden extension is rejected by the builder.
- No test holds a private key as a PEM `string`.
- The OID table matches the dotted forms. Looking up an extension or algorithm by a known OID allocates no
  string, on targets that can measure it.
- Malformed input to the parsers and to `Decode`, including malformed OIDs, throws
  `CryptographicException` and nothing else.

Follow `CLAUDE.md` for code style, secrets, randomness and testing. Public API needs XML docs. Ask
before committing.

## 14. Open questions

For the user to decide. Work can start with the proposed answer.

| Question | Proposal |
| --- | --- |
| Subject key identifier hash: SHA-1 as in RFC 5280 §4.2.1.2, or truncated SHA-256 (RFC 7093)? | Truncated SHA-256. RFC 5280 lists SHA-1 as a common method only, and the value is opaque to others |
| RSA default: PKCS#1 v1.5 or PSS? | PKCS#1 v1.5, for compatibility. PSS through `SignedWith` |
| ML-DSA keys in AWS KMS for data over 4096 bytes, such as CRLs | Later. Needs a public method that computes μ (FIPS 204), next to the deferred `SignMu` and `VerifyMu` |
| Managed RSA key generation (FIPS 186-5 Appendix A.1) | Not in this version. It would remove the last platform algorithm, but needs its own review |
| Should the CRL builder accept a delegated CRL issuer and indirect CRLs in the first version? | Yes in the decoder, as ignoring them gives wrong answers. In the builder only if it stays small |
| Short-lived profile: add "no revocation available" by default? | No. The caller opts in, as clients may not know it yet |
| Brainpool and secp256k1 | Verify only at first. Step 23 adds signing for Brainpool; secp256k1 stays verify only |
| SHA-224 signatures in chain validation (step 26) | Only with `AllowLegacyAlgorithms`, as for SHA-1 |

To check in the source documents, as they were not verified while writing this spec:

- RFC 5480 for the EC key parameters.
- The TLS Baseline Requirements: the definition of a short-lived certificate (reported as at most 7 days
  since 2026-03-15), how validity is counted, the serial number rule and the extension table in §7.1.2.
  Only a summary of these was available.
- The numbers of the TLS extensions used in the TLS feature extension.
- Which extension and CRL classes the platform has on which target, for the comparison tests.
- The contents of the RFC example appendices, which were only seen in the tables of contents, and
  the licence terms for copying them into the repository.

## 15. Chain validation

Decides whether a certificate can be trusted for a purpose: RFC 5280 §6, as updated by RFC 9618 (policies) and
RFC 9549 (internationalized names), with host names as in RFC 9525. It replaces `X509ChainValidator.Validate`.

The current validator checks dates, the CA flag, key usage, path length, signatures and CRL entries. What is wrong or
missing in it:

- It uses CRLs without verifying their signature or age, and does not report an unknown revocation status.
- It ignores unknown critical extensions, name constraints, policies, the purpose, the host name and OCSP.
- It tries only one issuer per certificate, so a cross-signed CA or a renewed CA with the same name can fail.
- It finds a trusted root only if it is the same object, not one with the same content, and only if it is self-signed.

### API

```csharp
ChainValidationOptions options = ChainValidationOptions.ForTlsServer("host.example");
options.TrustAnchors = [root];
options.Intermediates = receivedCertificates;
options.Crls = crls;
options.OcspResponses = [stapledResponse];

ChainValidationResult result = X509ChainValidator.Validate(leaf, options);
if (!result.IsValid) Reject(result.Status);
```

The options can only be created with a purpose, so that forgetting the purpose or the host name is not possible:

| Method | Checks |
| --- | --- |
| `ForTlsServer(string hostname)` | serverAuth and the host name or IP address |
| `ForTlsClient()` | clientAuth |
| `ForPurpose(string oid)` | Any other extended key usage, without a host name |
| `WithoutPurpose()` | No purpose. The documentation says that the caller has to check it |

| Option | Default | Meaning |
| --- | --- | --- |
| `TrustAnchors` | Empty | The certificates that are trusted. The system's store is never used |
| `Intermediates` | Empty | Untrusted certificates that may be needed for the path |
| `Time`, `ClockTolerance` | Now, zero | As in `OcspVerificationOptions` |
| `Revocation` | `Required` | `Required`: an unknown status is an error. `WhenKnown`: only a revoked certificate is. `None`: no check |
| `Crls`, `OcspResponses` | Empty | The revocation information. Delta CRLs are in the same list |
| `TrustedResponders` | Empty | As in `OcspVerificationOptions` |
| `MaxLifetimeWithoutRevocation` | `null` | An unknown status is no error for an end entity with at most this lifetime (section 12). A known revocation is |
| `AllowLegacyAlgorithms` | `false` | Accepts signatures with SHA-1 and RSA keys from 1024 to 2047 bits, for older devices |
| `MaxPathLength` | 10 | The number of certificates, with the anchor |
| `AcceptedPolicies` | `null` | The policies of which one must be valid. `null` does not require a policy, and `anyPolicy` requires one, whichever it is. An empty list is rejected |
| `InhibitPolicyMapping`, `InhibitAnyPolicy` | `false` | The inputs of RFC 5280 §6.1.1 |

`ChainValidationResult`:

- `Status` has the flags of all certificates, and `IsValid` is true only if it is zero.
- `Elements` has the path from the leaf to the anchor. Each element has the certificate, its own status flags, its
  revocation state and, if it is revoked, the reason and the date.
- `TrustAnchor` is `null` if there was none.
- `Policies` are the valid policies, without qualifiers (RFC 9618 §4.2). They are empty if the path is not valid.

`ChainValidationStatus` keeps its flags except `NameMismatch`, as the path is built by the names, and gets: `WrongPurpose`, `HostNameMismatch`, `NameConstraintViolation`,
`PolicyViolation`, `UnknownCriticalExtension`, `MalformedExtension`, `RevocationStatusUnknown`,
`InvalidRevocationInformation`, `WeakAlgorithm` and `LimitExceeded`. The strings in `Errors` are removed, as the flags per
certificate say the same and code cannot act on text. A later interoperability layer maps the flags to
`X509ChainStatusFlags`.

Malformed or hostile certificates never throw, they set a flag. Only wrong use of the API throws. The old
overload is removed.

The library makes no network requests. The caller fetches issuers, CRLs and OCSP responses, from the addresses in the
extensions or a cache, and calls `Validate` again. `RevocationStatusUnknown` on an element tells where one is missing.

### Building the path

- Candidates for an issuer are the trust anchors first, then the intermediates, if their subject is the issuer name. A
  matching key identifier only changes the order: RFC 5280 uses it to find a certificate, not to reject one.
- All candidates are tried until a path is valid. If none is, the result describes the path with the fewest problems;
  one that ends at an anchor comes before one that does not. A wrong signature counts more than all other problems, as
  nothing below it is checked. Without an anchor, the longest path is described.
- Certificates are compared by their DER encoding. None appears twice in a path.
- Any certificate in `TrustAnchors` is an anchor, also if it is not self-signed. The path ends at the first one.
- If the leaf itself is an anchor, the path has one element. This is how OPC UA and other systems trust a self-signed
  certificate directly. Its dates, purpose and host name are still checked.
- Received certificates can be made to cause much work. One validation has a limit for signature checks (100), for
  steps of the search (1000) and for comparisons of names with constraints. Beyond it, validation stops with `LimitExceeded`. Signatures are checked from the
  anchor down, and the content of a certificate is processed only after its signature was valid (RFC 9618 §6.1).

### Checks

For each certificate below the anchor, starting at the anchor:

1. The signature is valid for the key of the issuer, and the issuer name matches.
2. The time is within the validity.
3. The signature algorithm and the key are not legacy ones, unless allowed. The anchor's own signature is not used, so
   its algorithm does not matter. It is still verified if the anchor is self-signed and is the leaf.
   The key of the anchor must not be a legacy one either. A key that is not supported is treated like a legacy one that
   is not allowed.
4. No unknown critical extension, no precertificate poison and no malformed extension that is processed here.
5. Names are within the name constraints, see below. Policies are processed as in RFC 9618 §5.

Also, for each certificate that issues another one:

6. Version 3, with basic constraints and `cA` true. Version 1 and 2 are rejected as intermediates (§6.1.4 step k). An
   anchor may be version 1, as older roots are, because the caller trusts it explicitly.
7. keyCertSign, if there is a key usage.
8. The path length. Self-issued certificates are not counted.
9. The purpose, if there is an extended key usage. RFC 5280 does not define this for a CA, but public CAs and other
   validators use it as a restriction.

For the leaf:

10. The purpose, host name and revocation, see below.

The path length, name constraints, policies and extended key usage of an anchor certificate also apply, as the CA
asks for them (allowed by RFC 5280 §6.2). The dates of the anchor are checked too, as .NET does.

### Purpose

- The leaf may be used if its extended key usage has the purpose or `anyExtendedKeyUsage`, or if it has none.
- OCSP signing, time stamping and code signing must be named: no extended key usage or
  `anyExtendedKeyUsage` is not enough.
- The key usage, if present, must have one of the bits that RFC 5280 §4.2.1.12 lists for the purpose. For
  example, a TLS client needs digitalSignature or keyAgreement.

### Host name

As in RFC 9525 §6:

- Only DNS names and IP addresses of the subject alternative name count. The common name is never used.
- DNS names are compared label by label, ignoring the case of ASCII letters. An internationalized host is converted to
  A-labels first. One trailing dot of the host is ignored.
- A wildcard must be the whole first label and matches exactly one label.
- An IP address must be equal byte by byte, and never matches a DNS name with the same text.

The same check is public as `X509Certificate.MatchesHostname(string hostname, bool allowWildcards = true)`, named as in .NET,
but without the option to use the common name. It throws for a value that is neither a DNS name nor an IP address, such as
`127.1`, which software reads in different ways.

### Name constraints

RFC 5280 §4.2.1.10 and §6.1.4 step g. They apply to the subject and the alternative names of every certificate below, but
not to a self-issued one, unless it is the leaf.

| Name | Matches a constraint if |
| --- | --- |
| Directory name | The relative names of the constraint are the first ones of the name. Compared like `X509Name.Equals` |
| DNS | It is equal, or has more labels on the left. An empty constraint matches all. A constraint with a leading dot needs at least one more label |
| E-mail | The whole address, the host, or with a leading dot any host below. The part before the `@` is case-sensitive |
| URI | The host is equal, or with a leading dot is below. A URI without a host name is rejected |
| IP address | It has the same family and is in the network |

- An excluded name is rejected even if it is also permitted.
- Constraints of each CA for a name type must all be met. Not building the intersection avoids mistakes.
- A DNS name with a wildcard is permitted only if all names it covers are, and excluded if one of them is.
- The e-mail address in the subject counts if there is no subject alternative name.
- A name or constraint that cannot be compared, such as a host with invalid characters, is rejected.
- If a constraint has another name type, a certificate with a name of this type is rejected. This includes
  internationalized mailboxes (RFC 9598) when there are e-mail constraints.

### Policies

- The graph of RFC 9618 is used, not the tree of RFC 5280, which an attacker can let grow exponentially.
- A path can require a policy itself, through policy constraints, also if the caller did not set `AcceptedPolicies`.
- A policy mapping from or to `anyPolicy` makes the path invalid.
- The anchor is processed as in RFC 5937 §3.2: its policies limit the accepted ones, and its constraints apply from the next
  certificate on, whatever their number is. If the leaf itself is the anchor, it is processed like any other leaf.
- `PolicyViolation` is set on the first certificate where a policy is required and none is valid, so only once.
- The options for policies do not apply to the signer of a CRL, only what the CAs ask for.
- The check counts towards the limit for comparisons, as one certificate can have many policies.

### Revocation

Every certificate of the path except the anchor is checked, RFC 5280 §6.3.3:

- A CRL is used only if `Verify` finds no problem, at the same time and with the same clock tolerance as the path. The rules
  for legacy algorithms also apply to the signatures of CRLs and OCSP responses and to the keys of their signers.
- Nothing is checked below a wrong signature, without a trust anchor, or below a revoked CA. The status there is unknown.
- The signer of a CRL is the certificate that issued the one in question, another certificate of the same CA, for example
  after it changed its key, or the issuer of an indirect CRL. The last two need their own valid path to the **same** anchor,
  from the same certificates, and their own revocation check.
- CRLs that each cover only some reasons are combined. The certificate is not revoked only if all reasons are covered.
  `GetStatus` alone answers "unknown" in this case.
- A delta CRL is combined with every complete CRL that it fits, the newest one first. If it fits none, a revocation in it
  still counts.
- A distribution point name relative to the CRL issuer is compared as a full name.
- An OCSP response is used only if `Verify` finds no problem. The certificate of a delegated responder must have
  the no check extension, or another CRL or response must say that it is not revoked. Otherwise the response does not count.
- With `WhenKnown`, an unknown status of the signer of a CRL or a response is accepted too, but not a revoked one.
- "Revoked" from any usable source wins. On hold is revoked. "Not revoked" needs at least one usable source.
- A revocation also counts if `Time` is before its date. The date is in the result, for callers that check old
  signatures with a trusted time stamp.
- Checking the signer of a CRL or a response must not lead to a loop. If its status depends on itself, it is unknown. This is stricter than PKITS 4.14.30, where the only CRL
  about a CRL issuer is its own: a stolen key could otherwise vouch for itself.
- `InvalidRevocationInformation` is set for a certificate with the "no revocation available" extension that is a CA, or
  that also has CRL or OCSP addresses.
- A malformed distribution point sets `MalformedExtension`, as a revocation could be overlooked.
- With `None`, none of this is checked.

Section 12 has the rules for certificates without revocation information. They set no flag and show the state "unknown".

### Work order

These steps follow those of section 13:

14. **Name matching:** host names and name constraints, internal except `MatchesHostname`. No change of the validator.
15. **Path validation:** the options, the new result, path building and all checks except policies and revocation.
    Replaces the old overload. Options without effect are added by the later steps, also `WhenKnown`. Until step 16, `Validate` reports `RevocationStatusUnknown` unless `Revocation` is `None`,
    so no version accepts more than it has checked.
16. **Revocation:** CRLs and OCSP.
17. **Policies:** RFC 9618, with trust anchors as in RFC 5937.

The last steps add what is still missing. They do not depend on each other, except that step 24 comes last. Step 25 is optional and may also follow it, and steps 23 and 26 belong to PR #382:

18. **Older PEM private keys:** read `RSA PRIVATE KEY` (RFC 8017 Appendix A.1.2) and `EC PRIVATE KEY` (RFC 5915 §4). Encrypted
    files with a `DEK-Info` header are rejected, as their key derivation is weak. New files always use PKCS#8.
19. **X25519 and X448 keys:** the managed code exists, but is internal, and private keys cannot be stored.
    - Public types in the Cryptography package generate a key, import and export it, and derive the shared secret.
      `X25519DiffieHellman` has the members of the .NET 11 type of this name, and `X448DiffieHellman` the same ones.
      No secret is returned as a `string`.
    - Before the code is public, review it: constant time, rejecting an all-zero shared secret (RFC 7748 §6), erasing
      secrets, and the vectors of RFC 7748 §5.2 and §6.
    - `CertificateKey.Create` accepts them, with PKCS#8 (RFC 8410 §7), PEM and PFX. `CanSign` is false, as for ML-KEM.
20. **PBMAC1 for PFX files:** RFC 9579. Reading accepts it, with a limit for the iterations as for the existing MAC. Writing
    it is an option, as older software cannot read it.
21. **Rules for public TLS certificates:** `CertificatePolicyCheck.ForPublicTls` checks a certificate against the Baseline
    Requirements, separately from the validation. The limits that change by date depend on the date of issue. The current
    text has to be read first, see section 14.
22. **OPC UA validation and external EdDSA signers:** what OPC 10000-4 §6.1.3 and the security policies of OPC 10000-7 need beyond
    section 15. The names of new members are agreed with the user first.
    - Allowed algorithms: an option limits the keys and signatures of the whole chain. It can differ for the end entity, the CA
      that issued it, and the CAs above. `ECC_curve25519_*` allows only Ed25519 and `ECC_curve448_*` only Ed448. For NIST and
      Brainpool curves, the end entity and its CA use the curve of the policy, and CAs above may use the next larger one. RSA has
      a range of key lengths. A violation has its own status flag, as OPC UA lets an administrator suppress it.
    - Trust list: a separate mode in which the path always goes up to a self-signed root, and at least one certificate in it must
      be in the list of trusted certificates. The root may come from the list of issuers, which does not make it trusted. All
      certificates are checked, also those above the trusted one, and revocation also for a trusted leaf that a CA issued. The
      default stays that the path ends at the first anchor.
    - Application URI: an option for the expected URI. The certificate must have exactly one URI, and it must be equal.
    - Accepting an end entity with `cA` true, for older devices, is an option and needs revocation checks (OPC 10000-6 §6.2.2).
    - External keys for Ed25519, Ed448, ML-DSA and SLH-DSA: a callback that gets the whole message, synchronous and
      asynchronous. It has its own method name, as a lambda would fit both callbacks and could sign a digest by mistake. The
      signature is verified before it is used, as in section 5, which is updated.
    - Tests: each policy with a matching chain and with one wrong key or signature at every position; a trusted root,
      intermediate and leaf; a root only in the list of issuers; a revoked certificate above and below the trusted one.
    - The secure channel, the certificate stores and the suppression of errors are not part of this package.
23. **Brainpool signing:** P256r1, P384r1 and P512r1 (RFC 5639) for certificates, CRLs, OCSP responses and requests.
    - The default hash is SHA-256, SHA-384 or SHA-512 by curve size, with nonces from RFC 6979, as for the NIST curves.
    - The managed code already signs with these curves (#409), compared with the platform and BouncyCastle. Only this package
      limits them to verification: `GenerateECDsa`, `CreateECDsa`, the default signature and `KnownOids.ForCurve`.
    - `CertificateKey` creates, generates, imports and exports such keys with PKCS#8, PEM and PFX. The managed code is used on
      every platform, as macOS does not support these curves. External keys work too.
    - Tests: all tests for EC keys also run with these curves. Signatures are compared with BouncyCastle, which has the same
      deterministic nonces, and verified by the platform where it supports the curve.
    - Key agreement works with these curves too (#409). The OPC UA policies for P256r1 and P384r1 need both.
24. **Interoperability layer:** the parts of the .NET API that the other steps left out, on top of this package (section 1).
    It also maps `ChainValidationStatus` to `X509ChainStatusFlags`. The list of members is agreed with the user first.
25. **SM2, optional:** only if Chinese certificates are needed, for example TLCP or the TLS 1.3 suites of RFC 8998. It comes
    after the Weierstrass PR of #396, whose field and point code it uses. Written from GB/T 32918 and ISO/IEC 14888-3 only;
    other implementations, such as CryptoBase, are not opened.
    - The curve `sm2p256v1` (OID 1.2.156.10197.1.301) is a prime curve with `a` = -3, so the rules for the NIST curves apply.
    - Signatures: the digest is SM3 over Z_A and the message, where Z_A is SM3 over the length and value of the signer ID,
      the curve parameters and the public key. The default ID is `1234567812345678` (RFC 8998); a different ID is an
      option. The signature formula differs from ECDSA, so it gets its own code, with nonces as in section 5.
    - Certificates: SM2 with SM3 (OID 1.2.156.10197.1.501) for certificates, CRLs, OCSP and requests, with the
      parameter encoding of GM/T 0015, which is checked first. `CertificateKey` creates, imports and exports such keys
      with PKCS#8, PEM and PFX. External keys sign Z_A and the message through the callback that gets the whole message
      (step 22).
    - Key exchange and encryption (GB/T 32918.3 and .4) are left out until a user needs them.
    - Tests: the examples in GB/T 32918, and comparison with BouncyCastle, which supports SM2.
    - Not planned: SM9, as identity-based keys replace certificates and need pairings, and ZUC, which certificates do not use.
26. **More keys and signatures of public PKIs:** identifiers that other software writes, but this package rejects.
    - RSA keys for PSS only (`id-RSASSA-PSS`, 1.2.840.113549.1.1.10), which the TLS 1.3 schemes `rsa_pss_pss_*` use. The key
      signs and verifies with PSS only. Its parameters are optional; if present, the signature must use the same hash, MGF
      and trailer, and at least the same salt length (RFC 4055 §1.2 and §3.3). The key usage must have digitalSignature or
      nonRepudiation; for a CA, keyCertSign or cRLSign is enough as well. PKCS#8, PEM and PFX keep the identifier.
    - SHA-224 with ECDSA (1.2.840.10045.4.3.1), RSA PKCS#1 v1.5 (1.2.840.113549.1.1.14) and PSS: verification only.
    - SHA3-256, SHA3-384 and SHA3-512 with ECDSA (2.16.840.1.101.3.4.3.10 to .12) and RSA PKCS#1 v1.5 (.14 to .16), and with
      PSS, for signing and verification.
    - `CertificateKey.CreateRsaPss` creates a key for PSS only. It is a key algorithm of its own, `RsaPss`, as it has other rules
      for the key usage and does not encrypt.
    - Tests: certificates made by OpenSSL and BouncyCastle for each identifier. Neither makes certificates with PSS and SHA-3, so
      only the signatures are compared with BouncyCastle there. A key for PSS only with a PKCS#1 v1.5 signature,
      a different hash or a shorter salt is not valid.

### Tests

- One test for each rule above, with paths made by our builders, parameterised over the key types where it matters.
- Malformed and changed certificates at every position never throw and are never valid.
- Two roots that cross-sign each other, an expired cross-certificate, and a CA with a new key and the same name
  all give a valid path, in any order of the intermediates.
- Work is limited: many CAs with the same name and key identifier, many names with many constraints, and the policy mappings
  of RFC 9618 §3.2 end quickly.
- Comparison with the platform's `X509Chain`, with custom roots, and with BouncyCastle for the same paths. Intended
  differences are listed in the test.
- The NIST Public Key Interoperability Test Suite (PKITS) covers §6 of RFC 5280, with policies, name constraints and
  CRLs. The files are not checked in. The test code downloads version 1.0.1 from NIST when the tests first need it,
  checks the SHA-256 hash of the archive and keeps it in a cache outside the repository. Without a network the tests are
  skipped with a message, but in CI they fail.
- Nearly all PKITS files use RSA 2048 with SHA-256 and end on 2030-12-31, so the tests set `Time`. The few tests with
  DSA cannot pass, as DSA is not supported; for them the test expects `InvalidSignature`. Two certificates cannot be parsed,
  because their wrong signature does not consist of whole bytes. The same is true for one CRL.
- `CertificateWycheproofTests` runs the Wycheproof files that have encoded keys: public keys with their signatures, also
  for PSS-only keys, and the import and export of private keys.
- The x509-limbo suite covers path validation beyond PKITS, see section 16.

### Out of scope

Downloading, the certificate stores of the system, Certificate Transparency, and the rules for public TLS certificates,
such as the maximum lifetime (step 21 checks them separately).

### Decisions

| Question | Decision |
| --- | --- |
| Is an unknown revocation status an error by default? | Yes. .NET does the same, and the caller can turn it off in one line. Code without CRLs or OCSP has to set `Revocation` |
| Are the dates of a trust anchor checked? | Yes, as .NET does. RFC 5280 does not ask for it, and some devices keep expired roots. They would need an option |
| May any certificate be an anchor, or only a self-signed one? | Any. The caller trusts it explicitly, and it allows trusting one intermediate only. .NET needs a flag for it |
| Reject SHA-1 and RSA below 2048 bits by default? | Yes, with `AllowLegacyAlgorithms`, like the separate API for issuing them |
| Is `anyExtendedKeyUsage` enough for a TLS server? | Yes, as RFC 5280 allows it. The Baseline Requirements forbid it, but private CAs use it |

## 16. Remaining work for PR #382

Before the merge:

- [ ] **Review:** the PR as a whole, by the user: the public API, as renaming is still free, and the decisions below.
- [x] **macOS:** the Brainpool tests that compare with the platform are skipped where it does not support the curve.
- [x] **Formatting:** the whole solution passes `dotnet format`.
- [x] **.NET Framework 4.6.2:** the tests build and run there. Azure runs them only in scheduled and manual builds. Comparisons
      with platform types that 4.6.2 lacks are left out.
- [x] **Sign-off:** a remediation commit adds the `Signed-off-by` that seven commits lacked.
- [x] **CI:** GitHub Actions runs the Certificates tests on Windows and Linux, and on `main` or on request also on macOS.
- [ ] **Code coverage:** look at it again with the results of these runs.
- [x] **netstandard:** `ECDiffieHellman` is not part of netstandard2.0, which lacks the base class. The tests build and run
      against the netstandard libraries.
- [ ] **Test runs:** the full suites on Linux and macOS with the current code, and the full Cryptography suite on .NET 10.
- [ ] **Step 23:** issue certificates, CRLs, OCSP responses and requests with Brainpool keys.
- [x] **Step 26:** RSA keys for PSS only, signatures with SHA-3, and SHA-224 for verification.
- [ ] **Documentation:** a README and docs pages for the Certificates package, with an example that downloads CRLs. Update the
      lists of known gaps and planned work in the PR description.

To decide in the review:

- [ ] Merge as one PR, or split it.
- [ ] Step 18, older PEM private keys. Proposal: include it, as it is small.
- [ ] Whether a helper that downloads CRLs and OCSP responses is wanted. Today the caller does it, see section 15.
- [ ] Whether the Certificates package becomes packable with this PR.
- [ ] Whether the x509-limbo tests come with this PR or right after it.

Proposed for later PRs: step 22, then 20, 21, and 24 last. Step 25 and the other regional, post-quantum and older algorithms
follow after the first release of the package, see #418.

### NIST vectors for the algorithm PRs of #396

The algorithm PRs that come to `main` ahead of this PR are tested with the RFC vectors, BouncyCastle and the platform.
NIST publishes ACVP sample vectors for each of them in `usnistgov/ACVP-Server`, under `gen-val/json-files/`. They are
not used yet. Add them in a later PR, downloaded on first use through `TestDownload` with a pinned SHA-256 from a mirror
release `acvp-archive-<number>`, NIST second, and not checked in:

- **X25519, X448:** `XECDH-SSC-RFC7748` (shared secret), `XECDH-keyGen-RFC7748` and `XECDH-keyVer-RFC7748`. `keyVer`
  rejects a public key with the most significant bit set, which RFC 7748 §5 says to clear and accept. Keep the RFC
  behaviour in `DeriveRawSecretAgreement`, and expect these cases to be accepted, with a comment, or pass them through a
  separate strict check.
- **Ed25519, Ed448:** `EDDSA-KeyGen-1.0`, `EDDSA-KeyVer-1.0`, `EDDSA-SigGen-1.0` and `EDDSA-SigVer-1.0`.
- **RSA:** `RSA-SigGen-FIPS186-5`, `RSA-SigVer-FIPS186-5` and `RSA-SignaturePrimitive-2.0`; `RSA-KeyGen-FIPS186-5` only
  if key generation follows FIPS 186-5 Appendix A.1.
- **ECDSA, ECDH:** `ECDSA-KeyGen/KeyVer/SigGen/SigVer-FIPS186-5` and `KAS-ECC-SSC-Sp800-56Ar3` for the NIST curves.
  secp256k1 and Brainpool are not in them.

### Wycheproof and x509-limbo

Two more suites, both maintained by C2SP under Apache-2.0. They hold test data only. Use the JSON files and nothing
else: do not open their tools, generators or harness code, and not the published results of other implementations.
Download each file on first use through `TestDownload`, from `raw.githubusercontent.com` at a pinned commit with a pinned
SHA-256, keep it in the cache outside the repository and do not check it in. Without a network the tests are skipped
with a message, but in CI they fail.

**Wycheproof** (`C2SP/wycheproof`, `testvectors_v1/`): edge cases and known attacks, such as invalid points, small-order
keys, signature malleability and wrong encodings. They go with the algorithm PRs of #396:

- **X25519, X448:** `x25519_test`, `x448_test`, and `x25519_asn_test`, `x448_asn_test`, `x25519_pem_test`,
  `x448_pem_test` for the key formats.
- **Ed25519, Ed448:** `ed25519_test`, `ed448_test`.
- **RSA:** `rsa_signature_*`, `rsa_pkcs1_*` and `rsa_pss_*`; `rsa_oaep_*` for encryption.
- **ECDSA, ECDH:** `ecdsa_secp{256,384,521}r1_*`, `ecdsa_brainpoolP*_*` and `ecdsa_secp256k1_*` (verify only), with
  both DER and `_p1363` signatures; `ecdh_secp{256,384,521}r1_*` and `ecdh_brainpoolP*_*`. This is where Brainpool
  and secp256k1, which ACVP lacks, get vectors. Leave out the curves we do not support (`secp160*`, `secp192*`,
  `secp224k1`, `sect*`) and the `_webcrypto` and `_jwk` files.

Each case has a `result` of `valid`, `invalid` or `acceptable`, and flags. A `valid` case must pass and an `invalid` one
must fail. For `acceptable`, decide per flag; list the decision with a reason in the test.

**x509-limbo** (`C2SP/x509-limbo`, `limbo.json`): path validation cases for RFC 5280 and the CA/Browser Forum rules,
for example name constraints, path length, key usage, extended key usage and host names. It goes with the chain
validation of section 15. Each case gives the trusted and untrusted certificates, the leaf, a validation time, the
expected peer name and purpose, and whether the path is valid. Map each case to the API of section 15 and compare only
with its expected result. Cases that the API cannot express, and intended differences, are listed in the test with a
reason, like the PKITS exceptions. The file is large, so download it once and share it between the tests.
