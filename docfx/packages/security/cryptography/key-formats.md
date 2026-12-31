# Key Formats

This page describes the import and export of keys as PKCS#8, SubjectPublicKeyInfo and PEM, with and without a password. The same 27 members are on seven types, on every target framework down to .NET Framework 4.6.2:

| Type | Namespace | Private key in PKCS#8 | Standard |
|------|-----------|-----------------------|----------|
| [`Ed25519`, `Ed448`](eddsa.md) | `.Asymmetric` | The raw private key | RFC 8410 |
| [`X25519DiffieHellman`, `X448DiffieHellman`](x25519-x448.md) | `.Asymmetric` | The raw private key | RFC 8410 |
| [`MLKem`](kem-algorithms.md) | `.Kem` | Seed or expanded key | RFC 9935 |
| [`MLDsa`](signature-algorithms.md#ml-dsa-fips-204) | `.Dsa` | Seed or expanded key | RFC 9881 |
| [`SlhDsa`](signature-algorithms.md#slh-dsa-fips-205) | `.Dsa` | The raw private key | RFC 9909 |

[`RSA`](rsa.md#keys), [`ECDsa` and `ECDiffieHellman`](ecdsa-ecdh.md#keys) are not in this table. They inherit the key formats of the in-box classes, on .NET 8 and later. This page does not apply to them. [`FiniteFieldDiffieHellman`](finite-field-dh.md) has no key formats, only raw keys.

**Namespace of the helpers:** `CryptoHives.Foundation.Security.Cryptography` (`PbeOptions`, `PbeEncryptionAlgorithm`, `Pbkdf2Prf`, `CryptographicOperations`)

---

## Public Keys

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using var key = Ed25519.GenerateKey();

byte[] der = key.ExportSubjectPublicKeyInfo();
string pem = key.ExportSubjectPublicKeyInfoPem();

using var fromDer = Ed25519.ImportSubjectPublicKeyInfo(der);
using var fromPem = Ed25519.ImportFromPem(pem.AsSpan());
```

---

## Private Keys with a Password

```csharp
using CryptoHives.Foundation.Security.Cryptography;

var pbe = new PbeOptions(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 600_000);
char[] password = ReadPassword();

try
{
    string pem = key.ExportEncryptedPkcs8PrivateKeyPem(password, pbe);
    using var restored = Ed25519.ImportFromEncryptedPem(pem.AsSpan(), password);
}
finally
{
    CryptographicOperations.ZeroMemory(password);
}
```

| Direction | Schemes |
|-----------|---------|
| Export | PBES2: PBKDF2 with HMAC-SHA-1, SHA-256, SHA-384 or SHA-512, and AES-128, AES-192 or AES-256 in CBC mode |
| Import | PBES2, also with other HMAC functions; the older PKCS#12 schemes with TripleDES or RC2 |

- **The older schemes are for import only.** Older versions of OpenSSL and Windows wrote such files. TripleDES and RC2 are internal, so such files open on every platform.
- **At most 10,000,000 iterations.** Files that need more in total are rejected, and an export with such a count fails. Every derived block counts: AES-192 and AES-256 with HMAC-SHA-1 need two.
- **One error for all causes.** A wrong password, damaged content and a key of another type give the same `CryptographicException`, because an error that tells them apart would help to decrypt the file without the password.

### Characters or Bytes

A password can be given as characters or as bytes, and the two are not interchangeable:

- **Characters** are text. The scheme encodes them, as UTF-8 for PBES2 and as big-endian UTF-16 for the PKCS#12 schemes. Use them for a password that a person typed.
- **Bytes** go to the key derivation function as they are. Use them only to reproduce a derivation that needs exactly these bytes.

For PBES2, characters and their UTF-8 bytes give the same key. See [Characters and bytes](erasable-memory.md#characters-and-bytes-carry-different-things).

---

## Private Keys without a Password

`ExportPkcs8PrivateKey` returns DER. For PEM, provide the buffer, so that you can erase it afterwards:

```csharp
int size = key.GetPkcs8PrivateKeyPemSize();
char[] pem = ArrayPool<char>.Shared.Rent(size);

try
{
    key.TryExportPkcs8PrivateKeyPem(pem, out int charsWritten);
    // ... use pem.AsSpan(0, charsWritten) ...
}
finally
{
    CryptographicOperations.ZeroMemory(pem.AsSpan(0, size));
    ArrayPool<char>.Shared.Return(pem);
}
```

No member takes a password, or returns a private key without a password, as a `string`, because a `string` cannot be erased. [Erasable Memory](erasable-memory.md) has the reasons, and how to port each of the in-box members that this replaces.

### Seeds of ML-KEM and ML-DSA

A private key of these types is stored as a seed, as an expanded key, or as both. A key that was generated or imported from a seed exports the **seed**, any other key the **expanded** key. This is what .NET 10 writes, and a seed survives the round trip:

```csharp
using CryptoHives.Foundation.Security.Cryptography.Dsa;

using var generated = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65);
using var restored = MLDsa.ImportPkcs8PrivateKey(generated.ExportPkcs8PrivateKey());

byte[] seed = restored.ExportMLDsaPrivateSeed();
```

An import with both rejects a seed that does not belong to the expanded key. SLH-DSA has no seed.

---

## Members

| Member | Format |
|--------|--------|
| `ImportSubjectPublicKeyInfo`, `ExportSubjectPublicKeyInfo`, `TryExportSubjectPublicKeyInfo` | Public key, DER |
| `ExportSubjectPublicKeyInfoPem`, `TryExportSubjectPublicKeyInfoPem`, `GetSubjectPublicKeyInfoPemSize` | Public key, PEM |
| `ImportPkcs8PrivateKey`, `ExportPkcs8PrivateKey`, `TryExportPkcs8PrivateKey` | Private key, DER |
| `TryExportPkcs8PrivateKeyPem`, `GetPkcs8PrivateKeyPemSize` | Private key, PEM |
| `ImportEncryptedPkcs8PrivateKey`, `ExportEncryptedPkcs8PrivateKey`, `TryExportEncryptedPkcs8PrivateKey` | Private key with password, DER |
| `ExportEncryptedPkcs8PrivateKeyPem`, `TryExportEncryptedPkcs8PrivateKeyPem` | Private key with password, PEM |
| `ImportFromPem` | PEM of a public key, or of a private key without a password |
| `ImportFromEncryptedPem` | PEM of a private key with a password |

---

## Exceptions

| Situation | Result |
|-----------|--------|
| The data is not valid, or belongs to another algorithm | `CryptographicException` |
| The password is wrong | `CryptographicException` |
| The iteration count is too high | `CryptographicException` |
| The text has no PEM block that fits the method | `ArgumentException` |
| The buffer of a `TryExport…` method is too small | `false`; nothing is written |

---

## Differences from .NET

The in-box post-quantum types have the same key formats since .NET 10, and `X25519DiffieHellman` since .NET 11. Most members port without a change. These do not, and give a compile error:

| In-box | CryptoHives |
|--------|-------------|
| `string` passwords | `ReadOnlySpan<char>` or `ReadOnlySpan<byte>` |
| `string ExportPkcs8PrivateKeyPem()` | `TryExportPkcs8PrivateKeyPem` with `GetPkcs8PrivateKeyPemSize` |
| `ImportFromPem(string)` | `ImportFromPem(ReadOnlySpan<char>)` |
| `PbeParameters` | `PbeOptions` |

```csharp
// System.Security.Cryptography
var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000);

// CryptoHives.Foundation.Security.Cryptography
var pbe = new PbeOptions(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 600_000);
```

`PbeOptions` exists for two reasons:

- `PbeParameters` is not available before .NET Standard 2.1, and this package declares no types in the in-box namespace.
- `PbeParameters` accepts any hash name, but the file format has an identifier for a few functions only. `Pbkdf2Prf` has exactly those that can be written, so a wrong choice does not compile.

A file that imports both `CryptoHives.Foundation.Security.Cryptography` and `System.Security.Cryptography` gets the error CS0104 for the names that both have. Add an alias, such as `using Bcl = System.Security.Cryptography;`.

---

## See Also

- [Erasable Memory](erasable-memory.md)
- [Asymmetric Algorithms](asymmetric-algorithms.md)
- [KEM Algorithms](kem-algorithms.md)
- [Signature Algorithms](signature-algorithms.md)

---

© 2026 The Keepers of the CryptoHives
