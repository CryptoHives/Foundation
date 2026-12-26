# Asymmetric Algorithms Reference

This page describes the classical public-key algorithms of the CryptoHives.Foundation.Security.Cryptography package: RSA, ECDSA, ECDH, Ed25519, Ed448, X25519 and X448. For the post-quantum algorithms see [KEM Algorithms](kem-algorithms.md) and [Signature Algorithms](signature-algorithms.md).

## Namespace

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
```

---

## Overview

| Type | Operations | Standard | Not available in |
|------|------------|----------|------------------|
| [`RSA`](#rsa) | Signatures, encryption | RFC 8017 | — |
| [`ECDsa`](#ecdsa) | Signatures | FIPS 186-5, RFC 6979 | net462 |
| [`ECDiffieHellman`](#ecdh) | Key agreement | NIST SP 800-56A | net462, netstandard2.0 |
| [`Ed25519`, `Ed448`](#ed25519-and-ed448) | Signatures | RFC 8032 | — |
| [`X25519DiffieHellman`, `X448DiffieHellman`](#x25519-and-x448) | Key agreement | RFC 7748 | — |

A quantum computer that is large enough breaks all of these algorithms. For new protocols, combine or replace them with [ML-KEM](kem-algorithms.md) and [ML-DSA](signature-algorithms.md).

---

## Porting from .NET

`RSA`, `ECDsa` and `ECDiffieHellman` have the names of the in-box types and derive from them. To port code, change the `using` directive:

```diff
-using System.Security.Cryptography;
+using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
```

The namespace also has the types that such code names. They convert implicitly from and to the in-box types:

| Used with | Types |
|-----------|-------|
| All three | `HashAlgorithmName` |
| `RSA` | `RSAParameters`, `RSASignaturePadding`, `RSAEncryptionPadding` |
| `ECDsa`, `ECDiffieHellman` | `ECCurve`, `ECPoint`, `ECParameters` |
| `ECDsa` | `DSASignatureFormat` (.NET 8 and later) |

As the classes derive from the in-box ones, you can pass them to APIs that expect those, such as `CertificateRequest`. The members of the base class are available too, for example the PKCS#8 and PEM formats on .NET 8 and later.

### Files That Need Both Namespaces

A file that imports both namespaces gets the error CS0104 for names that both have. Keep the in-box namespace and add an alias for the class instead:

```csharp
using System.Security.Cryptography;
using RSA = CryptoHives.Foundation.Security.Cryptography.Asymmetric.RSA;
```

The package has no `CryptographicException` of its own and throws the in-box one. A file that catches it, but does not import the in-box namespace, needs this alias:

```csharp
using CryptographicException = System.Security.Cryptography.CryptographicException;
```

### Differences

| Type | In-box | CryptoHives |
|------|--------|-------------|
| `RSA.Create()` | 2048 bits, 1024 on .NET Framework | 2048 bits |
| `RSA.Create(int)` | From 512 bits (macOS: 1024) to 16384 bits (macOS: 8192) | 1024 to 16384 bits in steps of 64 (macOS: to 8192) |
| `RSA` with SHA-3 | Depends on the platform | Not supported |
| `ECDsa.Create()`, `ECDiffieHellman.Create()` | P-521 | P-256 |
| Curves with explicit parameters | Depends on the platform | Not supported |
| `ECDsa` nonces | Random | Deterministic (RFC 6979) |
| `ECDiffieHellman.DeriveKeyTls` | Supported | Not supported |

---

## RSA

| Operation | Padding | Hash algorithms |
|-----------|---------|-----------------|
| `SignData`, `SignHash`, `VerifyData`, `VerifyHash` | `RSASignaturePadding.Pss`, `RSASignaturePadding.Pkcs1` | SHA-1, SHA-256, SHA-384, SHA-512 |
| `Encrypt`, `Decrypt` | `RSAEncryptionPadding.OaepSHA1`, `OaepSHA256`, `OaepSHA384`, `OaepSHA512` | As named |
| `Encrypt`, `Decrypt` | `RSAEncryptionPadding.Pkcs1` | — |

```csharp
using RSA rsa = RSA.Create(3072);

byte[] signature = rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
bool valid = rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);

byte[] ciphertext = rsa.Encrypt(contentKey, RSAEncryptionPadding.OaepSHA256);
byte[] decrypted = rsa.Decrypt(ciphertext, RSAEncryptionPadding.OaepSHA256);
```

To verify with the public key of another party:

```csharp
using RSA publicKey = RSA.Create(new RSAParameters { Modulus = modulus, Exponent = exponent });
bool valid = publicKey.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
```

- **Key generation:** a new key pair comes from the platform, on first use. All other operations are managed code.
- **Key sizes:** new keys have 1024 to 16384 bits, in steps of 64. macOS cannot generate more than 8192 bits, which throws `CryptographicException` on first use. Imported keys can have any size up to 16384 bits. Use at least 2048 bits; smaller keys are there for old systems.
- **PSS:** the salt has the length of the hash, as with the in-box type.
- **Encryption:** use OAEP. PKCS#1 v1.5 is there for older protocols. Whoever learns that the padding was invalid can decrypt messages with many attempts, so do not reveal the exception to the sender.

---

## Elliptic Curves

`ECDsa` and `ECDiffieHellman` support these curves, as members of `ECCurve.NamedCurves` or by OID with `ECCurve.CreateFromValue`:

| Curve | Standard | OID |
|-------|----------|-----|
| `nistP256` | NIST SP 800-186 | 1.2.840.10045.3.1.7 |
| `nistP384` | NIST SP 800-186 | 1.3.132.0.34 |
| `nistP521` | NIST SP 800-186 | 1.3.132.0.35 |
| `brainpoolP256r1` | RFC 5639 | 1.3.36.3.3.2.8.1.1.7 |
| `brainpoolP384r1` | RFC 5639 | 1.3.36.3.3.2.8.1.1.11 |
| `brainpoolP512r1` | RFC 5639 | 1.3.36.3.3.2.8.1.1.13 |
| `secp256k1` | SEC 2 | 1.3.132.0.10 |

The in-box `ECCurve.NamedCurves` has no `secp256k1`.

Both types generate a key in managed code on first use, unless a key was imported before. An import throws `CryptographicException` if the public key is not on the curve, if the private key is out of range, or if the two do not belong together.

### ECDSA

```csharp
using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);

byte[] signature = ecdsa.SignData(data, HashAlgorithmName.SHA256);
bool valid = ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256);
```

A signature is `r || s` with values of fixed size (IEEE P1363), as with the in-box type. On .NET 8 and later, `DSASignatureFormat.Rfc3279DerSequence` selects the DER format that X.509 and TLS use:

```csharp
byte[] der = ecdsa.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
```

To verify with the public key of another party:

```csharp
using ECDsa publicKey = ECDsa.Create(new ECParameters {
    Curve = ECCurve.NamedCurves.nistP256,
    Q = new ECPoint { X = x, Y = y }
});
bool valid = publicKey.VerifyData(data, signature, HashAlgorithmName.SHA256);
```

### ECDH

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
| `DeriveKeyFromHmac` | An HMAC of the shared secret |
| `DeriveRawSecretAgreement` | The shared secret, which is the X coordinate of the shared point |

The raw shared secret is not a key. Use it only as input of a KDF such as [HKDF](kdf-algorithms.md#hkdf-hmac-based-extract-and-expand-kdf). `DeriveRawSecretAgreement` is available on every target framework that has `ECDiffieHellman`, and also accepts the public key as `ECParameters`.

---

## Ed25519 and Ed448

.NET has no Ed25519 yet. The members of `Ed25519` have the names that are [planned for .NET](https://github.com/dotnet/runtime/issues/63174), and `Ed448` has the same members with an optional context. Both work on every target framework and are sealed classes without a base class.

| Type | Private and public key | Signature | Key formats |
|------|------------------------|-----------|-------------|
| `Ed25519` | 32 bytes | 64 bytes | RFC 8410 |
| `Ed448` | 57 bytes | 114 bytes | RFC 8410 |

```csharp
using var key = Ed25519.GenerateKey();
byte[] signature = key.SignData(data);

using var publicKey = Ed25519.ImportPublicKey(key.ExportPublicKey());
bool valid = publicKey.VerifyData(data, signature);
```

With Ed448, a context of up to 255 bytes separates the signatures of different uses. The verifier needs the same context:

```csharp
using var key = Ed448.GenerateKey();
byte[] signature = key.SignData(data, context);
bool valid = key.VerifyData(data, signature, context);
```

- The data is not hashed before the call. `SignData` reads it twice, so it must be in memory as a whole.
- The variants Ed25519ctx, Ed25519ph and Ed448ph are not supported.
- The import of a public key throws `CryptographicException` if the encoding is not valid. A public key of small order is accepted, as RFC 8032 permits.
- Verification uses the equation without the cofactor.
- The members for PKCS#8, SubjectPublicKeyInfo and PEM are those of the post-quantum types. See [Key Import and Export](signature-algorithms.md#key-import-and-export).

---

## X25519 and X448

`X25519DiffieHellman` mirrors the type of the same name in .NET 11, and `X448DiffieHellman` has the same members. Both work on every target framework and are sealed classes without a base class.

| Type | Keys and shared secret | Key formats |
|------|------------------------|-------------|
| `X25519DiffieHellman` | 32 bytes | RFC 8410 |
| `X448DiffieHellman` | 56 bytes | RFC 8410 |

```csharp
using var key = X25519DiffieHellman.GenerateKey();
byte[] publicKey = key.ExportPublicKey();   // send this to the other party

byte[] secret = key.DeriveRawSecretAgreement(otherPartyPublicKey);
```

- Use the shared secret only as input of a KDF, and erase it with `CryptographicOperations.ZeroMemory`.
- A public key that leads to an all-zero secret throws `CryptographicException`.
- The members for PKCS#8, SubjectPublicKeyInfo and PEM are those of the post-quantum types. See [Key Import and Export](signature-algorithms.md#key-import-and-export).

---

## Security Properties

- **Timing:** operations with private keys are written to avoid branches and memory accesses that depend on secrets. The JIT gives no guarantee of constant time.
- **RSA:** private-key operations use blinding. The result is checked with the public key before it is returned, because a faulty result can reveal the primes.
- **ECDSA, Ed25519 and Ed448:** nonces are derived from the private key and the message (RFC 6979, RFC 8032), so a weak random number generator cannot reveal the private key through them.
- **Key memory:** `Dispose` erases the private key in the instance. Exported keys are copies that you erase with `CryptographicOperations.ZeroMemory`. The key-format members that `RSA`, `ECDsa` and `ECDiffieHellman` inherit can return a private key as a `string`, which cannot be erased; see [Erasable Memory](erasable-memory.md).

---

## Validation

| Algorithm | Test vectors | Compared with |
|-----------|--------------|---------------|
| RSA | NIST CAVP | The platform, BouncyCastle |
| ECDSA | RFC 6979 and NIST CAVP (NIST curves) | The platform, BouncyCastle |
| ECDH | NIST CAVP (NIST curves) | The platform, BouncyCastle |
| Ed25519, Ed448 | RFC 8032, NIST ACVP | BouncyCastle |
| X25519, X448 | RFC 7748 | BouncyCastle; X25519 also .NET 11 |

---

## See Also

- [KDF Algorithms](kdf-algorithms.md) — derive keys from a shared secret
- [KEM Algorithms](kem-algorithms.md) — ML-KEM, post-quantum key establishment
- [Signature Algorithms](signature-algorithms.md) — ML-DSA and SLH-DSA, post-quantum signatures
- [Erasable Memory](erasable-memory.md)
- [Porting Guide](../../../porting-to-cryptohives.md)
- [Cryptography Package Overview](index.md)

---

© 2026 The Keepers of the CryptoHives
