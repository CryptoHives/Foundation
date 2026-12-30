# ECDSA and ECDH

`ECDsa` signs with FIPS 186-5, and `ECDiffieHellman` agrees on a shared secret with NIST SP 800-56A. Both derive from the in-box classes of the same name, so code ports by changing its `using` directive. See [Porting from .NET](asymmetric-algorithms.md#porting-from-net).

**Namespace:** `CryptoHives.Foundation.Security.Cryptography.Asymmetric` · [ECDsa](xref:CryptoHives.Foundation.Security.Cryptography.Asymmetric.ECDsa) · [ECDiffieHellman](xref:CryptoHives.Foundation.Security.Cryptography.Asymmetric.ECDiffieHellman)

---

## What Is Supported

| Feature | Supported | Not supported |
|---------|-----------|---------------|
| Curves | NIST P-256, P-384 and P-521; brainpoolP256r1, brainpoolP384r1 and brainpoolP512r1; secp256k1 | P-192, P-224, other Brainpool curves, binary curves, curves with explicit parameters |
| Hash algorithms | SHA-1, SHA-224, SHA-256, SHA-384, SHA-512, SHA3-256, SHA3-384, SHA3-512, MD5 | Others; pass their hash to `SignHash` |
| Signature formats | `r \|\| s` (IEEE P1363); DER (RFC 3279) on .NET 8 and later | DER before .NET 8 |
| Nonces | Deterministic (RFC 6979) | Random |
| Key derivation | Hash, HMAC, raw shared secret | `DeriveKeyTls` |

| Target framework | `ECDsa` | `ECDiffieHellman` |
|------------------|---------|-------------------|
| .NET 8 and later | ✅ | ✅ |
| .NET Standard 2.1 | ✅ | ✅ |
| .NET Standard 2.0 | ✅ | ❌ |
| .NET Framework 4.7.2 | ✅ | ✅ |
| .NET Framework 4.6.2 | ❌ | ❌ |

The missing types have no in-box base class, or one without the members they need. [Ed25519 and Ed448](eddsa.md) and [X25519 and X448](x25519-x448.md) work on every target framework.

---

## Curves

Select a curve as a member of `ECCurve.NamedCurves`, or by OID:

| Curve | Standard | OID |
|-------|----------|-----|
| `nistP256` | NIST SP 800-186 | 1.2.840.10045.3.1.7 |
| `nistP384` | NIST SP 800-186 | 1.3.132.0.34 |
| `nistP521` | NIST SP 800-186 | 1.3.132.0.35 |
| `brainpoolP256r1` | RFC 5639 | 1.3.36.3.3.2.8.1.1.7 |
| `brainpoolP384r1` | RFC 5639 | 1.3.36.3.3.2.8.1.1.11 |
| `brainpoolP512r1` | RFC 5639 | 1.3.36.3.3.2.8.1.1.13 |
| `secp256k1` | SEC 2 | 1.3.132.0.10 |

```csharp
using ECDsa byName = ECDsa.Create(ECCurve.NamedCurves.nistP384);
using ECDsa byOid = ECDsa.Create(ECCurve.CreateFromValue("1.3.132.0.10"));
```

`secp256k1` is not a member of the in-box `ECCurve.NamedCurves`. All curves work on all platforms, also where the operating system does not have them.

---

## ECDSA

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);

byte[] signature = ecdsa.SignData(data, HashAlgorithmName.SHA256);
bool valid = ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256);
```

A signature is `r || s` with values of fixed size, as with the in-box type. On .NET 8 and later, `DSASignatureFormat.Rfc3279DerSequence` selects the DER format that X.509 and TLS use:

```csharp
byte[] der = ecdsa.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
```

The same key and message always give the same signature, because the nonce is derived from both (RFC 6979). Other implementations verify these signatures as usual.

To verify with the public key of another party:

```csharp
using ECDsa publicKey = ECDsa.Create(new ECParameters {
    Curve = ECCurve.NamedCurves.nistP256,
    Q = new ECPoint { X = x, Y = y }
});
bool valid = publicKey.VerifyData(data, signature, HashAlgorithmName.SHA256);
```

On .NET 8 and later, `CertificateRequest` accepts an `ECDsa`:

```csharp
var request = new CertificateRequest("CN=Example", ecdsa, HashAlgorithmName.SHA256);
using X509Certificate2 certificate = request.CreateSelfSigned(notBefore, notAfter);
```

### Bitcoin and Ethereum

Both use ECDSA with `secp256k1`, but expect more than `ECDsa` does:

| Requirement | Bitcoin | Ethereum | What to do |
|-------------|---------|----------|------------|
| Hash | SHA-256 applied twice | Keccak-256 | Compute the hash and pass it to `SignHash` or `VerifyHash` |
| Small `s` | Nodes do not relay a large `s` by default | Required for transactions | If `s` is larger than half of the group order `n`, replace it with `n - s` |
| Format | DER | `r`, `s` and a recovery value | Encode `r` and the replaced `s` as DER, for example with `AsnWriter`; the recovery value is not available |

`ECDsa` returns `s` as computed, so about half of the signatures need the replacement. Both forms are valid ECDSA signatures, and `VerifyHash` accepts both.

Bitcoin Taproot uses Schnorr signatures (BIP 340), which are not supported.

---

## ECDH

```csharp
using ECDiffieHellman alice = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
using ECDiffieHellman bob = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

byte[] aliceKey = alice.DeriveKeyFromHash(bob.PublicKey, HashAlgorithmName.SHA256);
byte[] bobKey = bob.DeriveKeyFromHash(alice.PublicKey, HashAlgorithmName.SHA256);
// aliceKey and bobKey are identical
```

| Method | Result |
|--------|--------|
| `DeriveKeyMaterial` | The SHA-256 hash of the shared secret |
| `DeriveKeyFromHash` | A hash of the shared secret, with optional data before and after it |
| `DeriveKeyFromHmac` | An HMAC of the shared secret; without a key, the secret is the key |
| `DeriveRawSecretAgreement` | The shared secret, which is the X coordinate of the shared point |

`DeriveRawSecretAgreement` is available on every target framework that has `ECDiffieHellman`, and also accepts the public key as `ECParameters`. The raw shared secret is not a key. Derive keys from it with a KDF such as [HKDF](kdf-algorithms.md#hkdf-hmac-based-extract-and-expand-kdf) and erase it:

```csharp
using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.Kdf;
using CryptoHives.Foundation.Security.Cryptography.Mac;

byte[] secret = bob.DeriveRawSecretAgreement(alicePublicParameters);

try
{
    byte[] key = Hkdf.DeriveKey(k => new HmacSha256(k), secret, outputLength: 32, salt: null, info);
}
finally
{
    CryptographicOperations.ZeroMemory(secret);
}
```

ECDH does not authenticate the other party. Sign the public keys, or use a protocol that authenticates them.

---

## Keys

| Member | Description |
|--------|-------------|
| `Create()` | A new P-256 key |
| `Create(ECCurve)` | A new key on the given curve |
| `Create(ECParameters)` | A copy of the given key |
| `ImportParameters`, `ExportParameters` | The key as big-endian numbers |
| `GenerateKey(ECCurve)` | Replaces the key with a new one |
| `ImportFromPem`, `ExportPkcs8PrivateKey` and others | PKCS#8, SEC 1, SubjectPublicKeyInfo and PEM (inherited, .NET 8 and later) |

- A new key is generated in managed code on first use, unless a key was imported before.
- An import with `D` alone computes the public key.
- An import checks that the public key is on the curve, that the private key is in range, and that both belong together.
- Setting `KeySize` to another value discards the current key and selects the NIST curve of that size.
- `ToXmlString`, `FromXmlString` and `ExportExplicitParameters` are not supported.

---

## Exceptions

| Situation | Result |
|-----------|--------|
| The signature is not valid, or has the wrong length | `VerifyData` and `VerifyHash` return `false` |
| The curve or the hash algorithm is not supported | `CryptographicException` |
| The imported key is not valid | `CryptographicException` |
| The key has no private part | `CryptographicException` |
| The keys of a key agreement have different curves | `ArgumentException` |
| `DeriveKeyTls` | `NotImplementedException` |
| The instance was disposed | `ObjectDisposedException` |

---

## Security Properties

- The code avoids branches and memory accesses that depend on secrets. The JIT gives no guarantee of constant time.
- A weak random number generator cannot reveal the private key through the nonce of a signature. New keys still need good random numbers, which come from the platform.
- `Dispose` erases the private key in the instance.
- A quantum computer that is large enough breaks both algorithms. See [Signature Algorithms](signature-algorithms.md) and [KEM Algorithms](kem-algorithms.md) for the alternatives.

---

## See Also

- [Asymmetric Algorithms](asymmetric-algorithms.md) — overview, and the [differences from .NET](asymmetric-algorithms.md#differences)
- [KDF Algorithms](kdf-algorithms.md)
- [Test Vectors](specs/Asymmetric-vectors.md)

---

© 2026 The Keepers of the CryptoHives
