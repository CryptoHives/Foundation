# Asymmetric Algorithms Reference

This page describes the classical public-key algorithms of the CryptoHives.Foundation.Security.Cryptography package: RSA, ECDSA, ECDH, Ed25519, Ed448, X25519, X448 and finite-field Diffie-Hellman. For the post-quantum algorithms see [KEM Algorithms](kem-algorithms.md) and [Signature Algorithms](signature-algorithms.md).

## Namespace

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
```

---

## Overview

| Type | Operations | Standard | Not available in | Guide |
|------|------------|----------|------------------|-------|
| `RSA` | Signatures, encryption | RFC 8017 | — | [RSA](rsa.md) |
| `ECDsa` | Signatures | FIPS 186-5, RFC 6979 | net462 | [ECDSA and ECDH](ecdsa-ecdh.md) |
| `ECDiffieHellman` | Key agreement | NIST SP 800-56A | net462, netstandard2.0 | [ECDSA and ECDH](ecdsa-ecdh.md) |
| `Ed25519`, `Ed448` | Signatures | RFC 8032 | — | [Ed25519 and Ed448](eddsa.md) |
| `X25519DiffieHellman`, `X448DiffieHellman` | Key agreement | RFC 7748 | — | [X25519 and X448](x25519-x448.md) |
| `FiniteFieldDiffieHellman` | Key agreement | RFC 7919 | — | [Finite-Field Diffie-Hellman](finite-field-dh.md) |

### Which One to Use

| Use case | Recommended | Alternative |
|----------|-------------|-------------|
| Signatures in a new protocol | Ed25519 | ECDSA with P-256 |
| Signatures in X.509, TLS or JOSE | ECDSA with P-256 or P-384 | RSA with PSS, at least 2048 bits |
| Key agreement in a new protocol | X25519 with a KDF | ECDH with P-256 and a KDF |
| Key agreement in OPC UA with RSA certificates | [ffdhe3072](finite-field-dh.md) | — |
| Encryption of a symmetric key for a recipient | [ML-KEM](kem-algorithms.md) | RSA with OAEP |
| Protection from quantum computers | [ML-KEM](kem-algorithms.md), [ML-DSA](signature-algorithms.md) | — |
| Bitcoin (ECDSA) and Ethereum signatures | ECDSA with `secp256k1`, see [what to add](ecdsa-ecdh.md#bitcoin-and-ethereum) | — |

### What Is Not Supported

- DSA and ElGamal
- Finite-field Diffie-Hellman with other groups than ffdhe3072
- Curves other than the seven of `ECDsa` and `ECDiffieHellman`, and curves with explicit parameters
- Ed25519ctx, Ed25519ph and Ed448ph
- Schnorr signatures (BIP 340), which Bitcoin uses for Taproot
- HPKE (RFC 9180) and hybrid schemes such as X-Wing
- X.509 certificates; the in-box `CertificateRequest` accepts `RSA` and `ECDsa`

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
| `RSA` with SHA-3 | Depends on the platform | Supported |
| `RSA` with MD5 | Supported | Not supported |
| `RSA` with SHA-224 | Not supported | Verification only |
| `ECDsa.Create()`, `ECDiffieHellman.Create()` | P-521 | P-256 |
| Curves with explicit parameters | Depends on the platform | Not supported |
| `ECDsa` nonces | Random | Deterministic (RFC 6979) |
| `ECDiffieHellman.DeriveKeyTls` | Supported | Not supported |
| `ECDiffieHellman.PublicKey.ToByteArray` | Supported | Not supported; use `ExportParameters` |

---

## RSA

```csharp
using RSA rsa = RSA.Create(3072);
byte[] signature = rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
bool valid = rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
```

PSS and PKCS#1 v1.5 signatures, OAEP and PKCS#1 v1.5 encryption, key sizes and certificates: see [RSA](rsa.md).

---

## Elliptic Curves

`ECDsa` and `ECDiffieHellman` support P-256, P-384, P-521, brainpoolP256r1, brainpoolP384r1, brainpoolP512r1 and secp256k1. See [ECDSA and ECDH](ecdsa-ecdh.md) for the OIDs, key import and signature formats.

### ECDSA

```csharp
using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
byte[] signature = ecdsa.SignData(data, HashAlgorithmName.SHA256);
bool valid = ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256);
```

### ECDH

```csharp
using ECDiffieHellman ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
byte[] key = ecdh.DeriveKeyFromHash(otherPartyPublicKey, HashAlgorithmName.SHA256);
```

---

## Ed25519 and Ed448

```csharp
using var key = Ed25519.GenerateKey();
byte[] signature = key.SignData(data);
bool valid = key.VerifyData(data, signature);
```

.NET has no such type yet. See [Ed25519 and Ed448](eddsa.md) for contexts, raw keys and what verification accepts.

---

## X25519 and X448

```csharp
using var key = X25519DiffieHellman.GenerateKey();
byte[] publicKey = key.ExportPublicKey();   // send this to the other party
byte[] secret = key.DeriveRawSecretAgreement(otherPartyPublicKey);
```

The secret is the input of a KDF, not a key. See [X25519 and X448](x25519-x448.md) for a complete example.

---

## Finite-Field Diffie-Hellman

```csharp
using var key = FiniteFieldDiffieHellman.GenerateKey(FiniteFieldGroup.Ffdhe3072);
byte[] publicKey = key.ExportPublicKey();   // send this to the other party
byte[] secret = key.DeriveRawSecretAgreement(otherPartyPublicKey);
```

Use it only where a protocol requires it. The secret is the input of a KDF, not a key. See [Finite-Field Diffie-Hellman](finite-field-dh.md) for a complete example.

---

## Key Formats

| Types | PKCS#8, SubjectPublicKeyInfo and PEM |
|-------|--------------------------------------|
| `Ed25519`, `Ed448`, `X25519DiffieHellman`, `X448DiffieHellman` | On every target framework; see [Key Formats](key-formats.md) |
| `RSA`, `ECDsa`, `ECDiffieHellman` | Inherited from the in-box classes, on .NET 8 and later |
| `FiniteFieldDiffieHellman` | None; it imports and exports raw keys only |

On the other target frameworks, `RSA`, `ECDsa` and `ECDiffieHellman` keys are imported and exported with `ImportParameters` and `ExportParameters`.

---

## Security Properties

- **Timing:** operations with private keys are written to avoid branches and memory accesses that depend on secrets. The JIT gives no guarantee of constant time.
- **RSA:** private-key operations use blinding. The result is checked with the public key before it is returned, because a faulty result can reveal the primes.
- **ECDSA, Ed25519 and Ed448:** nonces are derived from the private key and the message (RFC 6979, RFC 8032), so a weak random number generator cannot reveal the private key through them.
- **Key memory:** `Dispose` erases the private key in the instance. Exported keys are copies that you erase with `CryptographicOperations.ZeroMemory`. The key-format members that `RSA`, `ECDsa` and `ECDiffieHellman` inherit can return a private key as a `string`, which cannot be erased; see [Erasable Memory](erasable-memory.md).

---

## Validation

See [Test Vectors](specs/Asymmetric-vectors.md) for the coverage.

| Algorithm | Test vectors | Compared with |
|-----------|--------------|---------------|
| RSA | NIST CAVP | The platform, BouncyCastle |
| ECDSA | RFC 6979 and NIST CAVP (NIST curves) | The platform, BouncyCastle |
| ECDH | NIST CAVP (NIST curves) | The platform, BouncyCastle |
| Ed25519, Ed448 | RFC 8032, NIST ACVP | BouncyCastle |
| X25519, X448 | RFC 7748 | BouncyCastle; X25519 also .NET 11 |
| Finite-field Diffie-Hellman | NIST ACVP (2048-bit groups) | BouncyCastle |

---

## See Also

- [RSA](rsa.md), [ECDSA and ECDH](ecdsa-ecdh.md), [Ed25519 and Ed448](eddsa.md), [X25519 and X448](x25519-x448.md), [Finite-Field Diffie-Hellman](finite-field-dh.md)
- [Key Formats](key-formats.md)
- [KDF Algorithms](kdf-algorithms.md) — derive keys from a shared secret
- [KEM Algorithms](kem-algorithms.md) — ML-KEM, post-quantum key establishment
- [Signature Algorithms](signature-algorithms.md) — ML-DSA and SLH-DSA, post-quantum signatures
- [Erasable Memory](erasable-memory.md)
- [Porting Guide](../../../porting-to-cryptohives.md)
- [Cryptography Package Overview](index.md)

---

© 2026 The Keepers of the CryptoHives
