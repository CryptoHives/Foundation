## 🛡️ CryptoHives Open Source Initiative 🐝

An open, community-driven collection of cryptography and performance libraries for the .NET ecosystem, maintained by **The Keepers of the CryptoHives**.

---

## 🔐 CryptoHives.Foundation.Security.Cryptography

[![NuGet](https://img.shields.io/nuget/v/CryptoHives.Foundation.Security.Cryptography.svg)](https://www.nuget.org/packages/CryptoHives.Foundation.Security.Cryptography)
[![Tests](https://github.com/CryptoHives/Foundation/actions/workflows/buildandtest.yml/badge.svg)](https://github.com/CryptoHives/Foundation/actions/workflows/buildandtest.yml)

Fully managed, OS-independent implementations of hash, MAC, KDF, cipher, RSA, ECDSA, EdDSA, key agreement, and post-quantum KEM and signature algorithms, written from NIST, RFC and ISO specifications and validated against the official test vectors.

No OS crypto dependency means deterministic results on every platform. Where the hardware supports it, intrinsics are used automatically — AES-NI, PCLMULQDQ/VPCLMULQDQ, SSE2, SSSE3, AVX2 and AVX-512 on x86/x64; ARM AES, ARM SHA-1/SHA-2, PMULL and NEON on Arm64 — in some cases outperforming the OS-provided implementation.

---

## 📥 Installation

```bash
dotnet add package CryptoHives.Foundation.Security.Cryptography
```

Targets `net462`, `net472`, `netstandard2.0`, `netstandard2.1`, `net8.0`, `net10.0` and `net11.0`.

---

## ✨ Key Features

- **OS-independent** — identical results on Windows, Linux, macOS, and anywhere else .NET runs
- **Standards-based** — implemented from NIST, RFC, and ISO specifications; validated against official test vectors
- **Hardware-accelerated** — automatic dispatch across AES-NI/AVX2/AVX-512 and the Arm64 crypto and NEON paths, with a scalar fallback always available
- **Allocation-free hot paths** — `Span<byte>`-based APIs, friendly to `stackalloc` and `ArrayPool`
- **XOF streaming** — `IExtendableOutput` (`Absorb` / `Squeeze` / `Reset`) on all XOF algorithms
- **`HashAlgorithm` compatible** — drop-in for anything consuming `System.Security.Cryptography.HashAlgorithm` on every target framework
- **Broad algorithm coverage** — SHA-2/3, Keccak, SHAKE, BLAKE2/3, Ascon, regional ciphers, and more
- **RSA, ECDSA, ECDH** — derived from the in-box classes, so code ports by its `using` directive
- **Ed25519, Ed448, X25519, X448** — on every target framework, including .NET Framework
- **Post-quantum** — ML-KEM, ML-DSA and SLH-DSA (FIPS 203/204/205) with the .NET 10 API on every target framework, including .NET Framework

---

## 🧬 Supported Algorithms

| Family | Algorithms |
|--------|-----------|
| SHA-2 | SHA-224, SHA-256, SHA-384, SHA-512, SHA-512/224, SHA-512/256 |
| SHA-3 | SHA3-224, SHA3-256, SHA3-384, SHA3-512 |
| Keccak | Keccak-256, Keccak-384, Keccak-512 (Ethereum-compatible) |
| SHAKE / cSHAKE | SHAKE128, SHAKE256, cSHAKE128, cSHAKE256 |
| TurboSHAKE / KT | TurboSHAKE128, TurboSHAKE256, KT128, KT256 |
| ParallelHash (SP 800-185) | ParallelHash128, ParallelHash256 |
| BLAKE | BLAKE2b, BLAKE2s, BLAKE3 (all SIMD-accelerated) |
| Ascon | Ascon-Hash256, Ascon-XOF128 (NIST SP 800-232 lightweight) |
| Regional hash | SM3, Streebog, Kupyna, LSH, Whirlpool, RIPEMD-160 |
| Legacy | SHA-1, MD5, HMAC-SHA-1, HMAC-MD5 (backward compatibility only) |
| MAC | HMAC-SHA-256/384/512, HMAC-SHA3-256/384/512, AES-CMAC, AES-GMAC, Poly1305, KMAC128/256, BLAKE2/3 keyed |
| Cipher (AEAD) | AES-GCM (128/192/256), AES-CCM (128/192/256), AES-GCM-SIV (128/256, RFC 8452), ChaCha20-Poly1305, XChaCha20-Poly1305, Ascon-AEAD128; GCM over SM4, ARIA, Camellia, SEED and Kuznyechik; CCM over SM4, ARIA and Camellia; Kuznyechik-MGM and Magma-MGM (RFC 9058) |
| Cipher (block/stream) | AES-128/192/256 (ECB/CBC/CTR, and OFB/CFB/CTS for interoperability), ChaCha20 |
| Cipher (regional) | SM4, ARIA (128/192/256), Camellia (128/192/256), Kuznyechik, Magma, Kalyna (128/256/512), SEED |
| KDF | HKDF, KBKDF, ConcatKDF, PBKDF2, BLAKE3 DeriveKey |
| Key wrap | AES-KW (RFC 3394), AES-KWP (RFC 5649), with the key wrap API of the in-box `Aes` type |
| Key agreement | X25519, X448 (RFC 7748); ECDH over the NIST and Brainpool curves and secp256k1; finite-field Diffie-Hellman with ffdhe3072 (RFC 7919) |
| RSA | PKCS#1 v1.5 and PSS signatures, PKCS#1 v1.5 and OAEP encryption (RFC 8017) |
| ECDSA | NIST P-256/384/521, brainpoolP256r1/P384r1/P512r1 and secp256k1 (FIPS 186-5), with RFC 6979 deterministic nonces |
| EdDSA | Ed25519, Ed448 (RFC 8032) |
| Post-quantum KEM | ML-KEM-512, ML-KEM-768, ML-KEM-1024 (FIPS 203) |
| Post-quantum signatures | ML-DSA-44/65/87 (FIPS 204); SLH-DSA-{SHA2,SHAKE}-{128,192,256}{s,f} (FIPS 205); the HashML-DSA and HashSLH-DSA pre-hash variants |

`MLKem`, `MLDsa` and `SlhDsa` deliberately mirror the names and signatures of .NET 10's in-box types, so moving from them is a `using` swap for everything but the encrypted key exports, which take a `PbeOptions` — and unlike them, `IsSupported` is always `true` on every target down to net462, because nothing here depends on Windows CNG or OpenSSL.

`X25519DiffieHellman` mirrors the type of the same name in .NET 11, and `X448DiffieHellman` has the same members. Both are in the `Asymmetric` namespace and have the same key formats (RFC 8410). An all-zero shared secret, the result of an invalid public key, throws `CryptographicException`.

`FiniteFieldDiffieHellman` has the group ffdhe3072, which the `RSA_DH` security policies of OPC UA need. .NET has no such type. It is in the `Asymmetric` namespace and imports and exports raw keys only.

`Ed25519` has the members that are planned for .NET, which has no such type yet, and `Ed448` has the same members with an optional context. Both are in the `Asymmetric` namespace and have the RFC 8410 key formats.

`RSA` derives from the in-box class of the same name on every target, with `RSAParameters`, `RSASignaturePadding` and `RSAEncryptionPadding` that convert from and to their in-box counterparts. A new key pair comes from the platform. It is in the `Asymmetric` namespace.

`ECDsa` and `ECDiffieHellman` derive from the in-box classes of the same name, `ECDsa` on every target except net462, `ECDiffieHellman` on every target except net462 and netstandard2.0. `ECCurve`, `ECPoint`, `ECParameters`, `HashAlgorithmName` and `DSASignatureFormat` convert from and to their in-box counterparts, so changing the `using` ports the code. See [Asymmetric Algorithms](https://cryptohives.github.io/Foundation/packages/security/cryptography/asymmetric-algorithms.html) for the curves, examples and the differences from .NET.

`AesKeyWrapPad` has the key wrap API of the in-box `Aes` type (KWP from .NET 10, KW from .NET 11) on every target, and `Aes128/192/256.Create(key)` creates an instance whose key is fixed and cannot be read back, as with the AEAD types.

`MLKem`, `MLDsa`, `SlhDsa`, `Ed25519`, `Ed448`, `X25519DiffieHellman` and `X448DiffieHellman` import and export PKCS#8, SubjectPublicKeyInfo and PEM, including PBES2-encrypted private keys; the post-quantum formats match .NET 10 byte for byte. See [Key Formats](https://cryptohives.github.io/Foundation/packages/security/cryptography/key-formats.html). No member of these types takes a password or returns a plaintext private key as a `string`; secrets stay in spans the caller can wipe with `CryptographicOperations.ZeroMemory` — see [Erasable Memory](https://cryptohives.github.io/Foundation/packages/security/cryptography/erasable-memory.html).

---

## 💡 Quick Examples

### Allocation-Free Hash (`Blake3`)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Hash;

using var blake3 = Blake3.Create();
Span<byte> hash = stackalloc byte[32];
blake3.TryComputeHash(data, hash, out _);
```

### XOF Streaming (`Shake256`)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Hash;

// Variable-length output via IExtendableOutput
using var shake = Shake256.Create(outputBytes: 64);
shake.Absorb(context);
shake.Absorb(message);

Span<byte> output = stackalloc byte[64];
shake.Squeeze(output);
shake.Reset(); // Reuse the instance
```

### Keyed Hash / MAC (`HMAC-SHA-256`)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Mac;

using var hmac = new HmacSha256(key);
Span<byte> tag = stackalloc byte[32];

hmac.Update(message);      // call as often as needed
hmac.Finalize(tag);        // writes the 32-byte tag
hmac.Reset();              // reuse the instance for the next message
```

### Authenticated Encryption (`AES-GCM`)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Cipher;
using System.Security.Cryptography;   // for CryptographicException

using var aesGcm = new AesGcm256(key);

// Encrypt
Span<byte> ciphertext = new byte[plaintext.Length];
Span<byte> tag        = stackalloc byte[16];
aesGcm.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);

// Decrypt — returns false (and clears `recovered`) if tag verification fails;
// it does not throw. Always check the result before trusting the output.
Span<byte> recovered = new byte[ciphertext.Length];
if (!aesGcm.Decrypt(nonce, ciphertext, tag, recovered, associatedData))
{
    throw new CryptographicException("Authentication failed.");
}
```

### AES with a Fixed Key and Key Wrap

```csharp
using CryptoHives.Foundation.Security.Cryptography.Cipher;

// The key is fixed for the instance's lifetime; Key, KeySize and GenerateKey throw.
using var aes = Aes256.Create(key);
aes.Mode = CipherMode.CBC;
aes.IV = iv;
byte[] ciphertext = aes.Encrypt(plaintext);

// Same member names as the key wrap methods of System.Security.Cryptography.Aes.
using var kw = new AesKeyWrapPad(kek);
byte[] wrapped = kw.EncryptKeyWrapPadded(keyToWrap);
byte[] unwrapped = kw.DecryptKeyWrapPadded(wrapped); // throws CryptographicException if tampered
```

### Key Agreement (`X25519`)

```csharp
using CryptoHives.Foundation.Security.Cryptography;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using var key = X25519DiffieHellman.GenerateKey();
byte[] publicKey = key.ExportPublicKey();   // send this to the other party

Span<byte> secret = stackalloc byte[X25519DiffieHellman.SecretAgreementSizeInBytes];
key.DeriveRawSecretAgreement(otherPartyPublicKey, secret);
// Derive keys from the secret, for example with HKDF. Do not use it directly.
CryptographicOperations.ZeroMemory(secret);
```

### EdDSA Signatures (`Ed25519`)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using var key = Ed25519.GenerateKey();
byte[] signature = key.SignData(data);
bool valid = key.VerifyData(data, signature);
```

### RSA Signatures (`RSA`)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using RSA rsa = RSA.Create(3072);
byte[] signature = rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
bool valid = rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
```

For encryption use OAEP. Decryption with PKCS#1 v1.5 is there for older protocols: whoever learns that the padding was invalid can decrypt messages with many attempts, so do not reveal the exception to the sender.

### ECDSA Signatures (`ECDsa`)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;

using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
byte[] signature = ecdsa.SignData(data, HashAlgorithmName.SHA256);
bool valid = ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256);
```

The signature is `r || s` with values of fixed size (IEEE P1363), as with the in-box `ECDsa`.

### Post-Quantum Key Encapsulation (`ML-KEM`)

`MLKem` and `MLKemAlgorithm` carry the same names and the same member signatures as
`System.Security.Cryptography.MLKem` from .NET 10, so switching to the managed
implementation is a one-line change — swap the `using`. Only the key formats differ, as described
below:

```diff
-using System.Security.Cryptography;   // .NET 10 only, and only where the OS provides ML-KEM
+using CryptoHives.Foundation.Security.Cryptography.Kem;
```

```csharp
using CryptoHives.Foundation.Security.Cryptography.Kem;

// MLKem.IsSupported is always true here: no OS or hardware dependency,
// on every target framework down to net462.
using var receiver = MLKem.GenerateKey(MLKemAlgorithm.MLKem768);
byte[] encapsulationKey = receiver.ExportEncapsulationKey();

// Sender: encapsulate a shared secret for the receiver.
using var sender = MLKem.ImportEncapsulationKey(MLKemAlgorithm.MLKem768, encapsulationKey);
sender.Encapsulate(out byte[] ciphertext, out byte[] senderSecret);

// Receiver: recover the same shared secret.
byte[] receiverSecret = receiver.Decapsulate(ciphertext);
```

Both the allocating overloads above and the allocation-free span overloads
(`Encapsulate(Span<byte>, Span<byte>)`, `Decapsulate(ReadOnlySpan<byte>, Span<byte>)`) are
available, matching the in-box type.

Keys are validated on import per FIPS 203 §7.2/§7.3, implicit rejection in decapsulation
has no secret-dependent branches, and all three parameter sets are verified against the official
NIST ACVP test vectors plus BouncyCastle and .NET 10 `MLKem` interop tests.

PKCS#8, SubjectPublicKeyInfo and PEM import/export are available on every target framework,
including password-protected PKCS#8 (PBES2). Two things differ from the in-box surface. The
encrypted-export members take a `PbeOptions` rather than the in-box `PbeParameters`, which does not
exist below .NET Standard 2.1; the
[key formats reference](https://cryptohives.github.io/Foundation/packages/security/cryptography/key-formats.html)
explains why. And **no member takes a password, or returns a plaintext private key, as a `string`** —
a `string` cannot be overwritten once created, so passwords are `ReadOnlySpan<char>` or
`ReadOnlySpan<byte>` and the plaintext-PEM export writes into a caller-owned buffer sized by
`GetPkcs8PrivateKeyPemSize()`. The
[erasable memory reference](https://cryptohives.github.io/Foundation/packages/security/cryptography/erasable-memory.html)
lists the twenty-one members this replaces and how to port each.

### Post-Quantum Signatures (`ML-DSA`)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Dsa;

// The API mirrors System.Security.Cryptography.MLDsa from .NET 10,
// but runs fully managed on every target framework down to net462.
using var signer = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65);
byte[] publicKey = signer.ExportMLDsaPublicKey();
byte[] signature = signer.SignData(message);

// Verifier:
using var verifier = MLDsa.ImportMLDsaPublicKey(MLDsaAlgorithm.MLDsa65, publicKey);
bool valid = verifier.VerifyData(message, signature);
```

Hedged signing per FIPS 204 with optional context strings and deterministic variant;
all three parameter sets are verified against the official NIST ACVP test vectors
(byte-exact signatures) plus BouncyCastle and .NET 10 `MLDsa` interop tests.

SLH-DSA (FIPS 205) completes the NIST PQC trio for conservative, hash-based signing —
all 12 parameter sets via `SlhDsa.GenerateKey(SlhDsaAlgorithm.SlhDsaShake128f)` with the
same API shape; prefer the `f` (fast) sets unless minimal signature size is critical.

Both schemes also offer the pre-hash variants (HashML-DSA / HashSLH-DSA) via
`SignPreHash`/`VerifyPreHash` for digest-only signing workflows, accepting all twelve
approved pre-hash functions by OID.

### cSHAKE — Domain-Separated XOF

```csharp
using CryptoHives.Foundation.Security.Cryptography.Hash;

using var cshake = CShake128.Create(
    outputBytes: 32,
    functionName: "MyApp"u8.ToArray(),
    customization: "v1"u8.ToArray());

cshake.Absorb(input);
Span<byte> derived = stackalloc byte[32];
cshake.Squeeze(derived);
```

---

## 📚 Documentation

| Resource | Link |
|----------|------|
| Full package documentation | [cryptohives.github.io/Foundation/packages/security/cryptography](https://cryptohives.github.io/Foundation/packages/security/cryptography/index.html) |
| Hash algorithms guide | [cryptohives.github.io/…/hash-algorithms](https://cryptohives.github.io/Foundation/packages/security/cryptography/hash-algorithms.html) |
| Cipher algorithms guide | [cryptohives.github.io/…/cipher-algorithms](https://cryptohives.github.io/Foundation/packages/security/cryptography/cipher-algorithms.html) |
| XOF mode guide | [cryptohives.github.io/…/xof-mode](https://cryptohives.github.io/Foundation/packages/security/cryptography/xof-mode.html) |
| Benchmarks (interactive dashboard) | [cryptohives.github.io/…/benchmarks](https://cryptohives.github.io/Foundation/packages/security/cryptography/benchmarks.html) |
| MAC algorithms guide | [cryptohives.github.io/…/mac-algorithms](https://cryptohives.github.io/Foundation/packages/security/cryptography/mac-algorithms.html) |
| KDF algorithms guide | [cryptohives.github.io/…/kdf-algorithms](https://cryptohives.github.io/Foundation/packages/security/cryptography/kdf-algorithms.html) |
| Asymmetric algorithms guide (overview, porting from .NET) | [cryptohives.github.io/…/asymmetric-algorithms](https://cryptohives.github.io/Foundation/packages/security/cryptography/asymmetric-algorithms.html) |
| RSA guide | [cryptohives.github.io/…/rsa](https://cryptohives.github.io/Foundation/packages/security/cryptography/rsa.html) |
| ECDSA and ECDH guide | [cryptohives.github.io/…/ecdsa-ecdh](https://cryptohives.github.io/Foundation/packages/security/cryptography/ecdsa-ecdh.html) |
| Ed25519 and Ed448 guide | [cryptohives.github.io/…/eddsa](https://cryptohives.github.io/Foundation/packages/security/cryptography/eddsa.html) |
| X25519 and X448 guide | [cryptohives.github.io/…/x25519-x448](https://cryptohives.github.io/Foundation/packages/security/cryptography/x25519-x448.html) |
| Finite-field Diffie-Hellman guide | [cryptohives.github.io/…/finite-field-dh](https://cryptohives.github.io/Foundation/packages/security/cryptography/finite-field-dh.html) |
| Key formats (PKCS#8, SPKI, PEM) | [cryptohives.github.io/…/key-formats](https://cryptohives.github.io/Foundation/packages/security/cryptography/key-formats.html) |
| Post-quantum KEM guide (ML-KEM) | [cryptohives.github.io/…/kem-algorithms](https://cryptohives.github.io/Foundation/packages/security/cryptography/kem-algorithms.html) |
| Post-quantum signatures guide (ML-DSA, SLH-DSA) | [cryptohives.github.io/…/signature-algorithms](https://cryptohives.github.io/Foundation/packages/security/cryptography/signature-algorithms.html) |
| Erasable memory and secret handling | [cryptohives.github.io/…/erasable-memory](https://cryptohives.github.io/Foundation/packages/security/cryptography/erasable-memory.html) |
| Random number generation | [cryptohives.github.io/…/random-numbers](https://cryptohives.github.io/Foundation/packages/security/cryptography/random-numbers.html) |
| API reference | [cryptohives.github.io/…/api/…Cryptography.Hash](https://cryptohives.github.io/Foundation/api/CryptoHives.Foundation.Security.Cryptography.Hash.html) |
| Source repository | [github.com/CryptoHives/Foundation](https://github.com/CryptoHives/Foundation) |

---

## ⏱️ Side Channels

The managed RSA, ECDSA, ECDH, Ed25519, Ed448, X25519, X448 and finite-field Diffie-Hellman private-key operations
are written to avoid branches and memory accesses that depend on secrets, and RSA also blinds its input. They are
not proven to run in constant time: the JIT compiler gives no such guarantee.

## 🚨 Security Policy

Every algorithm is implemented from its published specification and validated against official test vectors. Public APIs are designed assuming hostile input.

If you discover a vulnerability, please don't open a public issue — report it privately through [GitHub's private vulnerability reporting](https://github.com/CryptoHives/Foundation/security/advisories/new). The [CryptoHives Security Page](https://github.com/CryptoHives/.github/blob/main/SECURITY.md) has the details.

---

## ⚖️ License

MIT OR Apache-2.0 — © 2026 The Keepers of the CryptoHives

The package includes code from other open-source projects, which keeps its own license. It is listed in [THIRD-PARTY-NOTICES.txt](https://github.com/CryptoHives/Foundation/blob/main/THIRD-PARTY-NOTICES.txt), which is also part of the package.

See [Choosing a license](https://github.com/CryptoHives/Foundation#-choosing-a-license) for how to record which one you use.
