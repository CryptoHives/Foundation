# Ed25519 and Ed448

`Ed25519` and `Ed448` sign with the Edwards-curve algorithm EdDSA of RFC 8032. Both work on every target framework, down to .NET Framework 4.6.2, and need nothing from the operating system.

.NET has no such type yet. The members of `Ed25519` have the names that are [planned for .NET](https://github.com/dotnet/runtime/issues/63174), and `Ed448` has the same members with an optional context.

**Namespace:** `CryptoHives.Foundation.Security.Cryptography.Asymmetric` · [Ed25519](xref:CryptoHives.Foundation.Security.Cryptography.Asymmetric.Ed25519) · [Ed448](xref:CryptoHives.Foundation.Security.Cryptography.Asymmetric.Ed448)

---

## What Is Supported

| | `Ed25519` | `Ed448` |
|---|-----------|---------|
| Security | About 128 bits | About 224 bits |
| Private key | 32 bytes | 57 bytes |
| Public key | 32 bytes | 57 bytes |
| Signature | 64 bytes | 114 bytes |
| Context | — | Up to 255 bytes |
| Key formats | RFC 8410 | RFC 8410 |

| Not supported | Use instead |
|---------------|-------------|
| Ed25519ctx, Ed25519ph, Ed448ph | The variants above; for a context, `Ed448` |
| Signing a `Stream` or data in parts | Data that is in memory as a whole, because signing reads it twice |
| Deriving X25519 keys from Ed25519 keys | A separate key for each purpose |

---

## Usage

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using var key = Ed25519.GenerateKey();
byte[] signature = key.SignData(data);

using var publicKey = Ed25519.ImportPublicKey(key.ExportPublicKey());
bool valid = publicKey.VerifyData(data, signature);
```

Pass the data itself and not its hash, because the algorithm does its own hashing. Without allocations:

```csharp
Span<byte> signature = stackalloc byte[Ed25519.SignatureSizeInBytes];
key.SignData(data, signature);
```

### Context of Ed448

A context separates the signatures of different uses of one key. The verifier needs the same context:

```csharp
byte[] context = Encoding.UTF8.GetBytes("invoice v1");

using var key = Ed448.GenerateKey();
byte[] signature = key.SignData(data, context);
bool valid = key.VerifyData(data, signature, context);
```

---

## Members

| Member | Description |
|--------|-------------|
| `static GenerateKey()` | A new key |
| `static ImportPrivateKey(…)` | From the raw private key; computes the public key |
| `static ImportPublicKey(…)` | From the raw public key; can only verify |
| `ExportPrivateKey()`, `ExportPublicKey()` | The raw keys |
| `SignData(…)` | Signs; `Ed448` takes an optional context |
| `VerifyData(…)` | Verifies; `Ed448` takes an optional context |
| `HasPrivateKey` | Whether the key can sign |
| `static IsSupported` | Always `true` |
| `PrivateKeySizeInBytes`, `PublicKeySizeInBytes`, `SignatureSizeInBytes` | Constants |
| `Dispose()` | Erases the private key |

Each operation has an overload for `byte[]` and one for spans. The members for PKCS#8, SubjectPublicKeyInfo and PEM are on the page [Key Formats](key-formats.md).

### Private Keys of Other Libraries

The private key is the seed of RFC 8032, with 32 bytes for Ed25519. Some libraries, such as libsodium, use 64 bytes: the seed and then the public key. Import the first 32 bytes of such a key.

---

## Exceptions

| Situation | Result |
|-----------|--------|
| The signature is not valid, or has the wrong length | `VerifyData` returns `false` |
| A raw key or a destination has the wrong length | `ArgumentException` |
| The context has more than 255 bytes | `ArgumentException` |
| The public key is not a point on the curve | `CryptographicException` |
| The key has no private part | `CryptographicException` |
| The instance was disposed | `ObjectDisposedException` |

---

## Security Properties

- Signatures are deterministic, so they need no random numbers. Only `GenerateKey` does.
- Verification uses the equation without the cofactor, and rejects a signature whose `S` is not reduced.
- A public key of small order is accepted, as RFC 8032 permits. Protocols that need each signature to belong to only one key must reject such keys themselves.
- The code avoids branches and memory accesses that depend on secrets. The JIT gives no guarantee of constant time.
- A quantum computer that is large enough breaks EdDSA. See [Signature Algorithms](signature-algorithms.md) for ML-DSA and SLH-DSA.

---

## See Also

- [Key Formats](key-formats.md)
- [X25519 and X448](x25519-x448.md) — key agreement
- [Asymmetric Algorithms](asymmetric-algorithms.md)
- [Test Vectors](specs/Asymmetric-vectors.md)

---

© 2026 The Keepers of the CryptoHives
