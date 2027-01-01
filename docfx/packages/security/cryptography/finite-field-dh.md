# Finite-Field Diffie-Hellman

`FiniteFieldDiffieHellman` agrees on a shared secret with the group ffdhe3072 of RFC 7919. It works on every target framework, down to .NET Framework 4.6.2, and needs nothing from the operating system. .NET has no public API for it.

Use it only where a protocol requires it, such as the `RSA_DH` security policies of OPC UA. For a new protocol, [X25519](x25519-x448.md) is faster and has much smaller keys.

**Namespace:** `CryptoHives.Foundation.Security.Cryptography.Asymmetric` · [FiniteFieldDiffieHellman](xref:CryptoHives.Foundation.Security.Cryptography.Asymmetric.FiniteFieldDiffieHellman) · [FiniteFieldGroup](xref:CryptoHives.Foundation.Security.Cryptography.Asymmetric.FiniteFieldGroup)

---

## What Is Supported

| | `FiniteFieldGroup.Ffdhe3072` |
|---|------------------------------|
| Security | About 125 bits |
| Private key | 275 bits in 35 bytes |
| Public key and shared secret | 384 bytes each |

All values are big-endian and padded with zeros to their full size, as TLS 1.3 and OPC UA require.

| Not supported | Use instead |
|---------------|-------------|
| Other groups, and parameters from the caller | `Ffdhe3072` |
| Key derivation in the type itself | A KDF, as in the example below |
| PKCS#8, SubjectPublicKeyInfo and PEM | The raw keys |

---

## Usage

Each party sends its public key to the other one. Derive the keys from the shared secret with a KDF, and include both public keys in the same order on both sides:

```csharp
using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using CryptoHives.Foundation.Security.Cryptography.Kdf;
using CryptoHives.Foundation.Security.Cryptography.Mac;

FiniteFieldGroup group = FiniteFieldGroup.Ffdhe3072;
using var alice = FiniteFieldDiffieHellman.GenerateKey(group);
byte[] alicePublicKey = alice.ExportPublicKey();   // send this to Bob

byte[] secret = new byte[group.SecretAgreementSizeInBytes];
Span<byte> key = stackalloc byte[32];

try
{
    alice.DeriveRawSecretAgreement(bobPublicKey, secret);
    byte[] info = [.. alicePublicKey, .. bobPublicKey];
    Hkdf.DeriveKey(k => new HmacSha256(k), secret, key, salt: default, info);
}
finally
{
    CryptographicOperations.ZeroMemory(secret);
}
```

- **The shared secret is not a key.** Use it only as input of a KDF, and erase it.
- **Use a new key pair for each key agreement.** Otherwise a private key that is revealed later also reveals the earlier sessions.
- **Key agreement does not authenticate the other party.** Sign the public keys, or use a protocol that authenticates them.

### OPC UA

In the `RSA_DH` policies, the public key is the nonce of the client or the server, and the shared secret is the input of HKDF ([Part 6, 6.9](https://reference.opcfoundation.org/specs/OPC-10000-6/6.9.md)). Take the salt and the info for HKDF from the specification instead of the example above.

---

## Members

| Member | Description |
|--------|-------------|
| `static GenerateKey(group)` | A new key |
| `static ImportPrivateKey(group, …)` | From the raw private key; computes the public key |
| `static ImportPublicKey(group, …)` | From the raw public key, which is checked |
| `ExportPrivateKey()`, `ExportPublicKey()` | The raw keys |
| `DeriveRawSecretAgreement(…)` | The shared secret; takes a key object or a raw public key |
| `HasPrivateKey` | Whether the key can derive a secret |
| `Group` | The group, with `PrivateKeySizeInBytes`, `PublicKeySizeInBytes` and `SecretAgreementSizeInBytes` |
| `Dispose()` | Erases the private key |

Except for `GenerateKey`, each operation has an overload for `byte[]` and one for spans.

---

## Exceptions

| Situation | Result |
|-----------|--------|
| A public key `y` that is not in the range `1 < y < p - 1` | `CryptographicException` |
| A private key that is zero or has more than 275 bits | `CryptographicException` |
| A raw key or a destination has the wrong length | `ArgumentException` |
| The keys have different groups | `ArgumentException` |
| The key has no private part | `CryptographicException` |
| The instance was disposed | `ObjectDisposedException` |

---

## Security Properties

- The code avoids branches and memory accesses that depend on secrets, and always processes all 275 bits of the private key. The JIT gives no guarantee of constant time.
- The prime is a safe prime, so the range check leaves no public key that restricts the secret to a small set of values. A public key outside the subgroup of the generator is accepted, as RFC 7919 allows; it reveals at most one bit of the private key.
- A quantum computer that is large enough breaks the algorithm. To protect data against one, combine the shared secret with one of [ML-KEM](kem-algorithms.md).

---

## See Also

- [X25519 and X448](x25519-x448.md), [ECDSA and ECDH](ecdsa-ecdh.md) — key agreement with elliptic curves
- [KDF Algorithms](kdf-algorithms.md)
- [Asymmetric Algorithms](asymmetric-algorithms.md)
- [Test Vectors](specs/Asymmetric-vectors.md)

---

© 2026 The Keepers of the CryptoHives
