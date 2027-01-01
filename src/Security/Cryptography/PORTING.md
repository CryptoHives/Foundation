# CryptoHives.Foundation.Security.Cryptography — Guide for LLM Agents

Machine-readable usage + porting guide for coding assistants. All APIs below are verified
against the shipped source. Do not invent members. Human-oriented docs live in `README.md`.

- **Package:** `CryptoHives.Foundation.Security.Cryptography` (0.x — the API is pre-1.0
  and may still change between minor versions)
- **Root namespace:** `CryptoHives.Foundation.Security.Cryptography` with sub-namespaces
  `.Hash`, `.Mac`, `.Kdf`, `.Cipher`, `.Asymmetric`, `.Kem`, `.Dsa`, `.Rng`. The root namespace itself holds
  `CryptographicOperations` (`ZeroMemory`, `FixedTimeEquals`) and the `PbeOptions` family;
  `.Rng` holds `RandomNumberGenerator` (see *Random numbers* below)
- **What it is:** fully managed, deterministic, cross-platform implementations of hashes,
  MACs, KDFs, ciphers, X25519/X448 and finite-field Diffie-Hellman key agreement, RSA, ECDSA/ECDH,
  Ed25519/Ed448, and post-quantum KEMs and signatures. Hash and cipher types **extend the `System.Security.Cryptography` base types**, and `.Kem` / `.Dsa` **mirror their names and
  signatures**, so they are drop-in where those are expected — with the deliberate exceptions
  listed under *Key formats*, which are compile errors rather than silent behaviour changes.
  Hardware intrinsics (AES-NI, ARM Crypto, AVX2, NEON, SSE/SSSE3) are used for performance
  where available but are never required for correctness.

Use these to replace BouncyCastle / third-party crypto, or the BCL types, when you need
managed determinism across all target frameworks (including legacy TFMs where the BCL lacks
e.g. SHA-3, KMAC, or Ascon). Use `.Kem` and `.Dsa` for ML-KEM, ML-DSA and SLH-DSA wherever the
in-box types are missing or `IsSupported` is `false`: .NET Framework, netstandard2.0, .NET 8 and 9,
or a host without CNG or OpenSSL post-quantum support.

> **Never change cryptographic parameters during a port.** Swap the *implementation type*
> only — do not alter algorithm, key size, nonce/IV handling, digest length, or padding. If
> the source uses a weak algorithm (MD5/SHA-1), keep it (the equivalent type exists) and
> flag it; do not silently "upgrade".

---

## Hashing — `…Hash`

`using CryptoHives.Foundation.Security.Cryptography.Hash;`

Concrete types (all but the two ParallelHash types below) extend
`System.Security.Cryptography.HashAlgorithm` and add pooled static one-shot helpers:

```csharp
byte[] digest = SHA256.HashData(data);                          // ReadOnlySpan<byte> or ReadOnlySequence<byte>
bool ok       = SHA256.TryHashData(data, dest, out int written);

using var sha = SHA256.Create();                                // streaming / incremental
sha.AppendData(chunk1); sha.AppendData(chunk2);
sha.TryGetHashAndReset(dest, out int n);
```

Prefer the static `HashData`/`TryHashData` for one-shot cases (allocation-light, accept
`ReadOnlySequence<byte>` — pairs with `ArrayPoolBufferWriter.GetReadOnlySequence()`).
`CShake128` and `CShake256` do not have them; use `Create`.

**Available types (use the exact class name):**
- SHA-2: `SHA224` `SHA256` `SHA384` `SHA512` `SHA512_224` `SHA512_256`
- SHA-3 (FIPS 202): `SHA3_224` `SHA3_256` `SHA3_384` `SHA3_512`
- Keccak (original padding): `Keccak256` `Keccak384` `Keccak512`
- XOF: `Shake128` `Shake256` `CShake128` `CShake256` `TurboShake128` `TurboShake256` `KT128` `KT256`
- BLAKE: `Blake2b` `Blake2s` `Blake3`
- Legacy (kept for compat): `SHA1` `MD5` `Ripemd160`
- Regional/other: `SM3` `Whirlpool` `Kupyna` `Streebog` `Lsh256` `Lsh512` `AsconHash256` `AsconXof128`
- Parallel: `ParallelHash` (static one-shot) `IncrementalParallelHash` (`IDisposable`) — the two
  that do **not** extend `HashAlgorithm`

**XOF (extendable output)** — `Shake*`, `CShake*`, `TurboShake*`, `KT*`, `Blake3`,
`AsconXof128` implement `IExtendableOutput`:
```csharp
void Absorb(ReadOnlySpan<byte> input);   // absorb ALL input first
void Squeeze(Span<byte> output);         // then squeeze arbitrary length (repeatable)
void Reset();
// After the first Squeeze the state is finalized — no more Absorb.
```

`HashAlgorithm.Create(string hashName, bool osVersion = false)` selects the managed
implementation (default) or the OS one (`osVersion: true`) for algorithms the BCL supports.

---

## MAC — `…Mac`

`using CryptoHives.Foundation.Security.Cryptography.Mac;`

Common streaming interface:
```csharp
interface IMac : IDisposable {
    string AlgorithmName { get; }
    int MacSize { get; }
    void Update(ReadOnlySpan<byte> input);
    void Finalize(Span<byte> destination);   // destination >= MacSize
    void Reset();                             // reuse with same key
}
```

HMAC types (`HmacSha256`, `HmacSha1`, `HmacMd5`, `HmacSha384`, `HmacSha512`,
`HmacSha3_256/384/512`) expose:
```csharp
static HmacSha256 Create(byte[] key);
static byte[] Hash(byte[] key, byte[] data);   // one-shot
```

KMAC: `KMac128` / `KMac256`:
```csharp
static KMac128 Create(byte[] key, int outputBytes = 32, string? customization = null);
```
Also available: `AesCmac`, `AesGmac`, `Poly1305Mac`. Keyed BLAKE is in `.Hash`:
`Blake2b.CreateKeyed(key)`, `Blake2s.CreateKeyed(key)` and `Blake3.CreateKeyed(key)`.

---

## KDF — `…Kdf`

`using CryptoHives.Foundation.Security.Cryptography.Kdf;`

KDFs are static classes and take an `HmacFactory` delegate
(`delegate IMac HmacFactory(byte[] key)`), so you choose the underlying PRF explicitly:

```csharp
using CryptoHives.Foundation.Security.Cryptography.Mac;

byte[] okm = Hkdf.DeriveKey(
    key => HmacSha256.Create(key), ikm, outputLength: 32, salt: salt, info: info);
// Also: Hkdf.Extract(factory, ikm, salt) / Hkdf.Expand(factory, prk, outputLength, info)

byte[] dk = Pbkdf2.DeriveKey(
    key => HmacSha256.Create(key), password, salt, iterations, outputLength /* or Span dest */);
```
Also available: `Kbkdf`, `ConcatKdf`, and in `.Hash` the key derivation of BLAKE3,
`Blake3.CreateDeriveKey(context)`.

---

## Cipher — `…Cipher`

`using CryptoHives.Foundation.Security.Cryptography.Cipher;`

**AEAD** implements `IAeadCipher`:
```csharp
interface IAeadCipher : IDisposable {
    int KeySizeBytes, NonceSizeBytes, TagSizeBytes { get; }
    void   Encrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext, Span<byte> ciphertext, Span<byte> tag, ReadOnlySpan<byte> associatedData = default);
    bool   Decrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> tag, Span<byte> plaintext, ReadOnlySpan<byte> associatedData = default);
    byte[] Encrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData = default);            // tag appended
    byte[] Decrypt(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> ciphertextWithTag, ReadOnlySpan<byte> associatedData = default);    // throws on auth failure
}
```
AEAD types: `AesGcm128/192/256`, `AesCcm128/192/256`, `AesGcmSiv128/256` (nonce-misuse
resistant), `ChaCha20Poly1305`, `XChaCha20Poly1305`, `AsconAead128`; GCM and CCM over the regional
ciphers (`Sm4Gcm`, `AriaGcm`, `CamelliaGcm`, `SeedGcm`, `KuznyechikGcm`, `Sm4Ccm`, `AriaCcm`,
`CamelliaCcm`), and `KuznyechikMgm`/`MagmaMgm`. Construct via the static
`Create(key)`, e.g. `using var gcm = AesGcm256.Create(key);` — the AES types take a
`ReadOnlySpan<byte>`, the ChaCha and Ascon types a `byte[]`.

**Block ciphers** extend `SymmetricCipher : System.Security.Cryptography.SymmetricAlgorithm`
(drop-in: set `Key`/`IV`, use `CreateEncryptor()`/`CreateDecryptor()`, or the type's
`Encrypt(plaintext)`/`Decrypt(ciphertext)` convenience methods):
`Aes128/192/256`, `Aria128/192/256`, `Camellia128/192/256`, `Kalyna128/256/512`,
`Kuznyechik`, `Magma`, `Seed`, `Sm4`. Stream cipher: `ChaCha20`.
`Aes128/192/256.Create(key)` fixes the key for the instance's lifetime: `Key`, `KeySize`,
`GenerateKey` and `SetKey` then throw, `Mode`/`Padding`/`IV` stay settable. Prefer it over
`Create()` plus `Key = …` unless the code reads the key back.

**Key wrap:** `AesKeyWrapPad(kek)` has the member names of the in-box `Aes` key wrap methods
(`EncryptKeyWrap`/`DecryptKeyWrap`/`TryDecryptKeyWrap`, the `…Padded` variants,
`GetKeyWrapLength`/`GetKeyWrapPaddedLength`), so `aes.Key = kek; aes.EncryptKeyWrapPadded(x)`
ports to `using var kw = new AesKeyWrapPad(kek); kw.EncryptKeyWrapPadded(x)` on every target.

**Cipher hard rules:** never reuse a `(key, nonce)` pair for AEAD; a `false`/throwing
`Decrypt` means tampering or wrong key — discard the output, never use partial plaintext.
`Dispose()` zeroizes the retained key on every AEAD type, and the operations then throw
`ObjectDisposedException` — so scope the instance with `using` and do not cache one past the
work it was created for.

---

## Key Agreement — `…Asymmetric`

`using CryptoHives.Foundation.Security.Cryptography.Asymmetric;`

X25519 and X448 (RFC 7748). `X25519DiffieHellman` mirrors the type of the same name in .NET 11,
except for the key formats below, and `X448DiffieHellman` has the same members. `IsSupported` is
always `true`.

```csharp
using var key = X25519DiffieHellman.GenerateKey();
byte[] publicKey = key.ExportPublicKey();                  // send this to the other party

byte[] secret = key.DeriveRawSecretAgreement(otherPartyPublicKey);
```

Members (`X` = `X25519DiffieHellman` or `X448DiffieHellman`):

- `static X GenerateKey()`; `static X ImportPrivateKey | ImportPublicKey(ReadOnlySpan<byte>)`, each
  with a `byte[]` overload; `bool HasPrivateKey { get; }`.
- `byte[] ExportPrivateKey() | ExportPublicKey()`, each with a `(Span<byte> destination)` overload.
- `byte[] DeriveRawSecretAgreement(X | byte[])` and
  `void DeriveRawSecretAgreement(X | ReadOnlySpan<byte>, Span<byte> destination)`.
- Constants `PrivateKeySizeInBytes`, `PublicKeySizeInBytes`, `SecretAgreementSizeInBytes`:
  32 bytes for X25519, 56 for X448.
- `Dispose()` zeroizes the private key.

**Hard rules:** the shared secret is *not* a key — run it through a KDF (`Hkdf`) and erase it with
`CryptographicOperations.ZeroMemory`. An invalid public key that gives an all-zero secret throws
`CryptographicException`.

### Finite-field Diffie-Hellman

`FiniteFieldDiffieHellman` (RFC 7919) has no counterpart in .NET. Use it only where a protocol requires it,
such as the `RSA_DH` policies of OPC UA; otherwise use X25519.

```csharp
using var key = FiniteFieldDiffieHellman.GenerateKey(FiniteFieldGroup.Ffdhe3072);
byte[] secret = key.DeriveRawSecretAgreement(otherPartyPublicKey);
```

- The members are those of `X25519DiffieHellman`, without `IsSupported` and the key formats. `GenerateKey`,
  `ImportPrivateKey` and `ImportPublicKey` take the `FiniteFieldGroup` first, which also has the sizes.
- The only group is `Ffdhe3072`: 35 bytes for the private key (275 bits), 384 bytes for the public key and
  the secret, all big-endian and padded with zeros. A library that returns a `BigInteger` drops the zeros.
- A public key outside `1 < y < p - 1` throws `CryptographicException`, on import too.

---

## EdDSA — `…Asymmetric`

`using CryptoHives.Foundation.Security.Cryptography.Asymmetric;`

Ed25519 and Ed448 (RFC 8032). .NET has no such type yet; `Ed25519` has the member names planned for it, and
`Ed448` the same members with an optional context. `IsSupported` is always `true`.

```csharp
using var key = Ed25519.GenerateKey();
byte[] signature = key.SignData(data);
bool valid = key.VerifyData(data, signature);
```

- Import, export, `HasPrivateKey` and `Dispose()` as for `X25519DiffieHellman`. Keys have 32 bytes
  (Ed25519) or 57 bytes (Ed448), and signatures 64 or 114 bytes (`SignatureSizeInBytes`).
- `ImportPublicKey` throws `CryptographicException` for an invalid point; `VerifyData` returns `false` for
  any invalid signature.
- `Ed448` only: `SignData(data, context)` and `VerifyData(data, signature, context)`, at most 255 bytes.
- The private key is the 32- or 57-byte seed. A library that uses 64 bytes for an Ed25519 private key
  (such as libsodium) appends the public key; import the first 32 bytes.
- Pass the data itself, not its hash. Ed25519ctx, Ed25519ph and Ed448ph are not supported.

---

## RSA — `…Asymmetric`

`using CryptoHives.Foundation.Security.Cryptography.Asymmetric;`

RFC 8017 with SHA-1, SHA-256, SHA-384, SHA-512, SHA3-256, SHA3-384 and SHA3-512, and SHA-224 for verification
only. **`RSA`** (all targets) derives from the in-box class of the same name. Replace
`using System.Security.Cryptography;` with the namespace above; the code stays the same. `RSAParameters`,
`RSASignaturePadding`, `RSAEncryptionPadding` and `HashAlgorithmName` are in the same namespace and convert
implicitly from and to the in-box types.

Where `RSA` differs from the in-box type:

- `Create` accepts 1024 to 16384 bits in steps of 64, and `Create()` gives 2048 bits (the in-box type gives
  1024 on .NET Framework). Imported keys can have any size up to 16384 bits. A new key pair comes from the
  platform, on first use; macOS cannot generate more than 8192 bits.
- PSS uses a salt of the hash length, and there is no MD5. SHA-3 does not depend on the platform.
- An import of a private key needs all parameters (`D`, `P`, `Q`, `DP`, `DQ`, `InverseQ`).
- `CryptographicException` and files that need both namespaces: see ECDSA and ECDH below.

```csharp
using RSA rsa = RSA.Create(3072);
byte[] signature = rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
bool valid = rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
```

**Hard rules:** prefer OAEP and PSS. Do not reveal an exception of a decryption with
`RSAEncryptionPadding.Pkcs1` to the sender of the message, since it can be used as a padding oracle.

---

## ECDSA and ECDH — `…Asymmetric`

`using CryptoHives.Foundation.Security.Cryptography.Asymmetric;`

Curves, by name or OID: `nistP256`, `nistP384`, `nistP521`, `brainpoolP256r1`, `brainpoolP384r1`,
`brainpoolP512r1` and `secp256k1`. Coordinates and scalars are big-endian `byte[]`.

- **`ECDsa`** and **`ECDiffieHellman`** derive from the in-box classes of the same name. Replace
  `using System.Security.Cryptography;` with the namespace above; the code stays the same. `ECCurve`,
  `ECPoint`, `ECParameters`, `HashAlgorithmName` and `DSASignatureFormat` (.NET 8 and later) are in the same
  namespace and convert implicitly from and to the in-box types.

Where `ECDsa` and `ECDiffieHellman` differ from the in-box types:

- `Create()` without a curve gives P-256, not P-521.
- They support named curves only, and `DeriveKeyTls` throws. `ECDsa` nonces are deterministic (RFC 6979),
  so the same key and message give the same signature. The net462 build has neither, the
  netstandard2.0 build has only `ECDsa`.
- Do not import both namespaces (CS0104). If a file needs other types of the in-box namespace, keep that
  one and add `using ECDsa = CryptoHives.Foundation.Security.Cryptography.Asymmetric.ECDsa;`.
- There is no `CryptographicException` of ours. Files that catch it need
  `using CryptographicException = System.Security.Cryptography.CryptographicException;`.

```csharp
using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
byte[] signature = ecdsa.SignData(data, HashAlgorithmName.SHA256);      // r || s
bool valid = ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256);

using ECDiffieHellman ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
byte[] key = ecdh.DeriveKeyFromHash(otherPublicKey, HashAlgorithmName.SHA256);
```

**Hard rule:** erase a shared secret with `CryptographicOperations.ZeroMemory`.

---

## Post-Quantum KEM — `…Kem`

`using CryptoHives.Foundation.Security.Cryptography.Kem;`

ML-KEM (FIPS 203), all three parameter sets. **`MLKem` and `MLKemAlgorithm` deliberately carry
the same names and signatures as `System.Security.Cryptography.MLKem` / `MLKemAlgorithm` from
.NET 10**, so porting from the in-box type is a `using` swap, except for the key formats below:

```diff
-using System.Security.Cryptography;
+using CryptoHives.Foundation.Security.Cryptography.Kem;
```

Importing both namespaces in one file is `CS0104` on .NET 10 — that is the intended
consequence of matching the names. Alias one side if a file needs both:
`using Bcl = System.Security.Cryptography;`.

`MLKem.IsSupported` is always `true` here: it is a fully managed implementation and never
depends on Windows CNG or OpenSSL, so it works on every target framework down to net462.

```csharp
using var receiver = MLKem.GenerateKey(MLKemAlgorithm.MLKem768);   // MLKem512 / MLKem768 / MLKem1024
byte[] ek = receiver.ExportEncapsulationKey();

using var sender = MLKem.ImportEncapsulationKey(MLKemAlgorithm.MLKem768, ek);
sender.Encapsulate(out byte[] ciphertext, out byte[] senderSecret);

byte[] receiverSecret = receiver.Decapsulate(ciphertext);          // == senderSecret
```

Members (the full in-box surface except the key formats listed below):

- `static bool IsSupported` — always `true`.
- `static MLKem GenerateKey(MLKemAlgorithm)`, plus a `(MLKemAlgorithm, bool pairwiseConsistencyTest)` overload.
- `static MLKem ImportPrivateSeed | ImportDecapsulationKey | ImportEncapsulationKey(MLKemAlgorithm, ReadOnlySpan<byte>)`,
  each with a `byte[]` overload; `ImportPrivateSeed` also takes `bool pairwiseConsistencyTest`.
- `void Encapsulate(Span<byte> ciphertext, Span<byte> sharedSecret)` and
  `void Encapsulate(out byte[] ciphertext, out byte[] sharedSecret)`.
- `void Decapsulate(ReadOnlySpan<byte> ciphertext, Span<byte> sharedSecret)` and
  `byte[] Decapsulate(byte[] ciphertext)`.
- `byte[] ExportPrivateSeed() | ExportEncapsulationKey() | ExportDecapsulationKey()`, each with a
  `(Span<byte> destination)` overload.
- `MLKemAlgorithm Algorithm { get; }`; `MLKemAlgorithm` exposes `Name`,
  `EncapsulationKeySizeInBytes`, `DecapsulationKeySizeInBytes`, `CiphertextSizeInBytes`,
  `SharedSecretSizeInBytes`, `PrivateSeedSizeInBytes`, and value equality (`IEquatable<>`, `==`, `!=`).
- `Dispose()` zeroizes the retained seed and decapsulation key.

PKCS#8, SubjectPublicKeyInfo and PEM **are** implemented, on every target framework. They have
their own porting rules — see *Key formats* below, which applies equally to `MLDsa` and
`SlhDsa`.

There is also a lower-level stateless API for protocol code that owns its key bytes:
`IKem` with `MLKem512`, `MLKem768`, `MLKem1024` (`MLKem768.Create()`, then
`GenerateKeyPair` / `Encapsulate` / `Decapsulate` taking explicit key spans, plus
deterministic seed overloads). This one has no BCL counterpart.

**KEM hard rules:** the shared secret is *not* a key — run it through a KDF (`Hkdf`) before use.
Decapsulation uses implicit rejection: a tampered ciphertext yields a pseudorandom secret rather
than an error, so never treat "decapsulation succeeded" as authentication.

---

## Post-Quantum Signatures — `…Dsa`

`using CryptoHives.Foundation.Security.Cryptography.Dsa;`

ML-DSA (FIPS 204, three parameter sets) and SLH-DSA (FIPS 205, all twelve). Like `.Kem`, both
**mirror the names and signatures of `System.Security.Cryptography.MLDsa` / `SlhDsa` from
.NET 10**, so porting is a `using` swap, except for the key formats. `IsSupported` is always `true` — fully managed, no CNG
or OpenSSL dependency, works down to net462.

```csharp
using var signer = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65);
byte[] signature = signer.SignData(message, context: default);

using var verifier = MLDsa.ImportMLDsaPublicKey(MLDsaAlgorithm.MLDsa65, signer.ExportMLDsaPublicKey());
bool valid = verifier.VerifyData(message, signature, context: default);
```

Members, both types (`X` = `MLDsa` or `SlhDsa`):

- `static bool IsSupported` — always `true`; `XAlgorithm Algorithm { get; }`.
- `static X GenerateKey(XAlgorithm)`, plus a `(XAlgorithm, bool pairwiseConsistencyTest)` overload.
- `static X ImportXPublicKey | ImportXPrivateKey(XAlgorithm, ReadOnlySpan<byte>)`, each with a
  `byte[]` overload. **ML-DSA only:** `ImportMLDsaPrivateSeed(...)`, also with a
  `(..., bool pairwiseConsistencyTest)` overload. SLH-DSA has no seed import — FIPS 205 keygen
  takes three n-byte seeds, not one.
- `byte[] ExportXPublicKey() | ExportXPrivateKey()`, each with a `(Span<byte>)` overload.
  **ML-DSA only:** `ExportMLDsaPrivateSeed()`.
- `SignData` / `VerifyData` — span triples plus `byte[]` overloads; the context string is the
  **last** parameter, and on the span-writing overload the destination is **second**.
- `SignPreHash` / `VerifyPreHash(hash, [signature,] string hashAlgorithmOid, context)` —
  HashML-DSA §5.4 / HashSLH-DSA §10.2. The caller supplies PH(M) and the dotted OID.
- **ML-DSA only:** `SignMu(externalMu[, destination])` and `VerifyMu(externalMu, signature)` take the 64-byte
  μ of FIPS 204 instead of the message. The signatures are the same kind as those of `SignData`. μ is *not* a
  hash of the message alone; it includes the hash of the public key and the context.
- `Dispose()` zeroizes retained key material.
- `MLDsaAlgorithm`: `MLDsa44`, `MLDsa65`, `MLDsa87`; `Name`, `PublicKeySizeInBytes`,
  `PrivateKeySizeInBytes`, `SignatureSizeInBytes`, `PrivateSeedSizeInBytes`, `MuSizeInBytes`.
- `SlhDsaAlgorithm`: `SlhDsaSha2_128s|f`, `SlhDsaShake128s|f` and the 192/256 equivalents (twelve
  in all); `Name`, `PublicKeySizeInBytes`, `PrivateKeySizeInBytes`, `SignatureSizeInBytes`.

**Signature hard rules:** the `'s'` SLH-DSA parameter sets sign slowly *by design* (~10⁶ hash
invocations) — if a port is choosing a set rather than preserving one, prefer `'f'`. ML-DSA signing
is hedged by default; that is not a bug, and a deterministic signature is not required for
verification to succeed.

---

## Key formats — PKCS#8, SPKI, PEM

Applies to **`MLKem`** (`.Kem`), **`MLDsa`** and **`SlhDsa`** (`.Dsa`), **`X25519DiffieHellman`**,
**`X448DiffieHellman`**, **`Ed25519`** and **`Ed448`** (`.Asymmetric`). All carry the same
27-member block, on every target framework down to net462. Most of it matches the in-box
signatures exactly and ports as a `using` swap:

```csharp
byte[] spki  = key.ExportSubjectPublicKeyInfo();
byte[] pkcs8 = key.ExportPkcs8PrivateKey();
string pem   = key.ExportSubjectPublicKeyInfoPem();
using var imported = MLDsa.ImportPkcs8PrivateKey(pkcs8);
```

Three things differ, and a port that ignores them will not compile — which is the intent.

### 1. No member takes a password as a `string`

**Do not invent these. They do not exist, and their absence is deliberate:**

| Not available | Use instead |
|---|---|
| `ImportEncryptedPkcs8PrivateKey(string, byte[])` | `(ReadOnlySpan<char>, ReadOnlySpan<byte>)` |
| `ExportEncryptedPkcs8PrivateKey(string, …)` | `(ReadOnlySpan<char>, …)` |
| `ExportEncryptedPkcs8PrivateKeyPem(string, …)` | `(ReadOnlySpan<char>, …)` |
| `TryExportEncryptedPkcs8PrivateKey(string, …)` | `(ReadOnlySpan<char>, …)` |
| `ImportFromEncryptedPem(string, string)` | `(ReadOnlySpan<char>, ReadOnlySpan<char>)` |

A `string` is immutable: once a password is in one, nothing can overwrite it, and it stays on the
managed heap until the collector happens to reuse that memory. Passwords are therefore taken only
as spans, so the caller owns storage they can clear.

This is **not** a divergence from .NET generally. `AsymmetricAlgorithm` — the base `RSA`, `ECDsa`
and `DSA` inherit — has never had a `string` password overload either. The in-box PQC types added
them late, for stated reasons of downlevel ergonomics
([dotnet/runtime#115024](https://github.com/dotnet/runtime/issues/115024)); this library targets
those same downlevel frameworks and declined the trade.

Porting a call is mechanical — `"pw"` becomes `"pw".AsSpan()` and compiles. Porting it *properly*
means the password stops being a literal:

```csharp
char[] password = ReadPassword();       // user input, secret store, ...

try
{
    byte[] encrypted = key.ExportEncryptedPkcs8PrivateKey(password, pbe);
}
finally
{
    CryptographicOperations.ZeroMemory(password);
}
```

**Clear it with `CryptographicOperations.ZeroMemory`, not `Array.Clear`.** A clear on a buffer you
are about to drop is a dead store, and a compiler may delete it; `ZeroMemory` is a
non-inlined call that clears with an init-block, so it cannot. This package exposes its own because the in-box type
does not exist below netstandard2.1 and has **no character overload** on any .NET version. Importing
both namespaces in one file is `CS0104` — alias one side,
`using Bcl = System.Security.Cryptography;`.

### 2. Character and byte passwords are not interchangeable

Both overloads exist and they mean different things. Getting this wrong does **not** throw — it
derives a different key and surfaces much later as "the password is incorrect".

| | `ReadOnlySpan<char> password` | `ReadOnlySpan<byte> passwordBytes` |
|---|---|---|
| Carries | the password **as text** | the KDF input **as bytes** |
| Under PBES2 (what we write) | encoded UTF-8 before use | used verbatim |
| Under PKCS#12 (legacy, read-only) | encoded big-endian UTF-16, NUL-terminated | used verbatim |

Under **PBES2 the character encoding *is* UTF-8**, so `"pw"u8` and `"pw".AsSpan()` derive the same
key — for any text, including non-ASCII and astral characters. They part company in exactly two
places:

- **Reading a legacy PKCS#12 file**, where characters become big-endian UTF-16 plus a NUL
  terminator, so `"pw"u8` will not open what `"pw".AsSpan()` wrote.
- **Byte inputs that are not valid UTF-8** — `[0x00, 0xFF, 0x10]` is not the encoding of any
  string, so no character password reaches it. That is what the byte overload is *for*.

When a port has a fixed password (a test vector, a derivation input you do not control), a UTF-8
literal is the better spelling — `"pw"u8` never creates a `String`, which `"pw".ToCharArray()`
does. It is still compiled into the assembly, so it is no more erasable than a literal was.

### 3. `PbeOptions`, not `PbeParameters`; and no allocating plaintext-PEM export

```diff
-var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000);
+var pbe = new PbeOptions(PbeEncryptionAlgorithm.Aes256Cbc, Pbkdf2Prf.HmacSha256, 600_000);
```

`PbeParameters` does not exist below netstandard2.1, and supplying it would mean declaring a type
in `System.Security.Cryptography` — a hard `CS0433` against `Microsoft.Bcl.Cryptography`. This
package declares nothing outside its own namespace. `Pbkdf2Prf` is a closed enum of the PRFs
RFC 8018 gives an OID, so an unencodable choice fails to compile rather than throwing at export.
Reading is not restricted to that set — a file written elsewhere with, say, HMAC-SHA-224 still
opens.

`string ExportPkcs8PrivateKeyPem()` is also absent: its return value *is* the private key, and a
`string` holding one can never be erased. Use the buffer form, sized exactly:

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

`ImportFromPem` likewise takes only `ReadOnlySpan<char>`. Note a `string` converts implicitly, so
`ImportFromPem(someString)` still compiles — the API no longer *forces* a string, it does not
forbid one.

Only two members return a `string`, because what they return is public by construction:
`ExportSubjectPublicKeyInfoPem()` (a public key) and `ExportEncryptedPkcs8PrivateKeyPem(...)`
(ciphertext). For the same reason `ImportFromEncryptedPem(string source, byte[] passwordBytes)`
accepts the encrypted PEM as a `string`; the password is still bytes.

Full reference, including the per-member porting table:
<https://cryptohives.github.io/Foundation/packages/security/cryptography/erasable-memory.html>

---

## Secret handling — `CryptographicOperations`

`using CryptoHives.Foundation.Security.Cryptography;`  (root namespace, not a sub-namespace)

Two operations a compiler is not allowed to optimize away. Both apply across hashing, MAC, KDF,
cipher and key-format code, so they are listed once here rather than in each section.

```csharp
CryptographicOperations.ZeroMemory(Span<byte> | byte[] | Span<char> | char[]);
bool CryptographicOperations.FixedTimeEquals(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right);
bool CryptographicOperations.FixedTimeEquals(ReadOnlySpan<byte> source, byte value);
```

**Replace these during a port:**

| Source pattern | Replace with | Why |
|---|---|---|
| `Array.Clear(key, 0, key.Length)` on a key, password, PRK or plaintext | `CryptographicOperations.ZeroMemory(key)` | A clear on a buffer nothing reads again is a dead store; a compiler may delete it |
| `expected.SequenceEqual(actual)` / `==` / a loop that returns early, on a MAC or tag | `CryptographicOperations.FixedTimeEquals(expected, actual)` | An early-exit compare leaks how many leading bytes matched, which recovers the tag one byte at a time |
| `System.Security.Cryptography.CryptographicOperations.*` | the same call, this namespace | The in-box type does not exist below netstandard2.1, so the original does not compile on net462/net472/netstandard2.0 |

**Two things to know.**

The in-box `ZeroMemory` takes only a `Span<byte>` on **every** .NET version — there has never been a
`char` overload. A password or a PEM document held in `char` storage has no in-box eraser at all,
which is the main reason this type exists.

Importing both this namespace and `System.Security.Cryptography` in one file is `CS0104` on the
shared type name, the same as for `MLKem`/`MLDsa`/`SlhDsa`. Alias one side:
`using Bcl = System.Security.Cryptography;`.

**Do not invent these — not implemented:** `FixedTimeEqualsMask` exists but is internal;
there is no `ZeroMemory` overload for other element types, and no `HashData`-style helper here.
Zeroing cannot reach what you do not own: a `string` can never be erased, and a buffer the runtime
already copied (an encoding step, a grown `List<T>` or `MemoryStream`) leaves the old copy behind.

---

## Random numbers — `…Rng`

`using CryptoHives.Foundation.Security.Cryptography.Rng;`

`RandomNumberGenerator` gives the span-based `Fill` on every target framework, including
net462/net472/netstandard2.0 where the in-box static is missing. Every byte comes from the
platform generator; nothing is generated here.

```csharp
static void Fill(Span<byte> data);   // shared generator, thread-safe — prefer this
static void Fill(byte[] data);
static RandomNumberGenerator Create();
void GetBytes(byte[] data); void GetBytes(byte[] data, int offset, int count); void GetBytes(Span<byte> data);
```

| Source pattern | Replace with |
|---|---|
| `System.Security.Cryptography.RandomNumberGenerator.Fill(span)` on a downlevel target | the same call, this namespace |
| `RandomNumberGenerator.GetBytes(16)` (.NET 6+) | `var b = new byte[16]; RandomNumberGenerator.Fill(b);` |

**Do not invent these — not implemented:** `GetBytes(int)`, `GetInt32`, `GetNonZeroBytes`,
`GetItems`, `GetString`, `GetHexString`, `Shuffle`. The type wraps the in-box generator rather than
deriving from it, so it cannot be passed where a `System.Security.Cryptography.RandomNumberGenerator`
is expected. Importing both namespaces is `CS0104` — alias one side,
`using Bcl = System.Security.Cryptography;`. On netstandard2.1 and later the in-box `Fill` draws
from the same generator, so leave existing calls there alone.

---

## Porting procedure

1. Add `CryptoHives.Foundation.Security.Cryptography`.
2. Swap implementation types only, preserving all crypto parameters (§ note above).
3. Add/keep a known-answer-vector test asserting the new output equals the pre-port output
   for representative inputs.
4. Build clean; run tests.
5. Report: `file:line` → old type → new type; plus any weak algorithm retained for human
   review.

Full cross-package porting guide: <https://cryptohives.github.io/Foundation/porting-to-cryptohives.html>
