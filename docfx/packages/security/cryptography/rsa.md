# RSA

`RSA` signs, verifies, encrypts and decrypts with RFC 8017 (PKCS #1 v2.2). It derives from `System.Security.Cryptography.RSA` on every target framework, so code ports by changing its `using` directive. See [Porting from .NET](asymmetric-algorithms.md#porting-from-net).

**Namespace:** `CryptoHives.Foundation.Security.Cryptography.Asymmetric` · [API reference](xref:CryptoHives.Foundation.Security.Cryptography.Asymmetric.RSA)

---

## What Is Supported

| Feature | Supported | Not supported |
|---------|-----------|---------------|
| Signatures | PSS, PKCS#1 v1.5 | — |
| Encryption | OAEP, PKCS#1 v1.5 | OAEP labels |
| Hash algorithms | SHA-1, SHA-256, SHA-384, SHA-512, SHA3-256, SHA3-384, SHA3-512 | MD5, SHA3-224, SHAKE |
| Hash algorithms for verification only | SHA-224, as `new HashAlgorithmName("SHA224")` | — |
| PSS salt | The length of the hash | Other lengths |
| Size of a new key | 1024 to 16384 bits in steps of 64 (macOS: to 8192) | — |
| Size of an imported key | Up to 16384 bits | — |
| Import of a private key | With all parameters (`D`, `P`, `Q`, `DP`, `DQ`, `InverseQ`) | With `D` alone; keys with more than two primes |

What is not supported throws `CryptographicException`.

---

## Signatures

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using RSA rsa = RSA.Create(3072);

byte[] signature = rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
bool valid = rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
```

Use PSS for new designs. PKCS#1 v1.5 signatures are common in certificates and older protocols. `SignHash` and `VerifyHash` take a hash that you computed before, and `SignData` also reads a `Stream`.

To verify with the public key of another party:

```csharp
using RSA publicKey = RSA.Create(new RSAParameters { Modulus = modulus, Exponent = exponent });
bool valid = publicKey.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
```

---

## Encryption

RSA encrypts short data only, such as the key of a symmetric cipher:

```csharp
byte[] ciphertext = rsa.Encrypt(contentKey, RSAEncryptionPadding.OaepSHA256);
byte[] decrypted = rsa.Decrypt(ciphertext, RSAEncryptionPadding.OaepSHA256);
```

| Padding | Longest data | With a 3072-bit key |
|---------|--------------|---------------------|
| `OaepSHA1` | Key size − 42 bytes | 342 bytes |
| `OaepSHA256`, `OaepSHA3_256` | Key size − 66 bytes | 318 bytes |
| `OaepSHA384`, `OaepSHA3_384` | Key size − 98 bytes | 286 bytes |
| `OaepSHA512`, `OaepSHA3_512` | Key size − 130 bytes | 254 bytes |
| `Pkcs1` | Key size − 11 bytes | 373 bytes |

> [!WARNING]
> Use OAEP. PKCS#1 v1.5 encryption is there for older protocols. Whoever learns that the padding was invalid can decrypt messages with many attempts, so do not reveal the exception to the sender.

---

## Keys

| Member | Description |
|--------|-------------|
| `RSA.Create()` | A new key with 2048 bits |
| `RSA.Create(int)` | A new key with the given size |
| `RSA.Create(RSAParameters)` | A copy of the given key |
| `ImportParameters`, `ExportParameters` | The key as big-endian numbers |
| `FromXmlString`, `ToXmlString` | The key as XML (inherited) |
| `ImportFromPem`, `ExportPkcs8PrivateKey` and others | PKCS#8, SubjectPublicKeyInfo and PEM (inherited, .NET 8 and later) |

- **A new key pair comes from the platform**, on first use. All other operations are managed code. On macOS the platform cannot generate more than 8192 bits, which throws `CryptographicException` on first use.
- **Use at least 2048 bits.** Smaller keys are there for old systems.
- Setting `KeySize` to another value discards the current key.
- The inherited members can take a password or return a private key as a `string`, which cannot be erased. Prefer the overloads with spans; see [Erasable Memory](erasable-memory.md).

```csharp
// .NET 8 and later
using RSA publicKey = RSA.Create();
publicKey.ImportFromPem(pem);
```

### Certificates

`RSA` is an in-box `RSA`, so `CertificateRequest` accepts it:

```csharp
// .NET 8 and later
var request = new CertificateRequest("CN=Example", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
using X509Certificate2 certificate = request.CreateSelfSigned(notBefore, notAfter);
```

---

## Exceptions

| Situation | Result |
|-----------|--------|
| The signature is not valid, or has the wrong length | `VerifyData` and `VerifyHash` return `false` |
| The ciphertext, its padding or its length is not valid | `CryptographicException` |
| The data is too long for the key and the padding | `CryptographicException` |
| The key has no private part | `CryptographicException` |
| The key size, hash algorithm or padding is not supported | `CryptographicException` |
| The instance was disposed | `ObjectDisposedException` |

---

## Security Properties

- Private-key operations use blinding. The result is checked with the public key before it is returned, because a faulty result can reveal the primes.
- The code avoids branches and memory accesses that depend on secrets. The JIT gives no guarantee of constant time.
- `Dispose` erases the private key in the instance.
- A quantum computer that is large enough breaks RSA. See [Signature Algorithms](signature-algorithms.md) and [KEM Algorithms](kem-algorithms.md) for the alternatives.

---

## See Also

- [Asymmetric Algorithms](asymmetric-algorithms.md) — overview, and the [differences from .NET](asymmetric-algorithms.md#differences)
- [Test Vectors](specs/Asymmetric-vectors.md)
- [ECDSA and ECDH](ecdsa-ecdh.md)

---

© 2026 The Keepers of the CryptoHives
