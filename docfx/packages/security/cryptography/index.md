---
title: Security.Cryptography Package
_description: CryptoHives.Foundation.Security.Cryptography — fully managed, OS-independent implementations of hashes, MACs, ciphers, AEAD, KDFs, X25519, X448 and ffdhe3072 key agreement, RSA, ECDSA, ECDH, Ed25519, Ed448, ML-KEM (FIPS 203), ML-DSA (FIPS 204) and SLH-DSA (FIPS 205), with hash and cipher types that drop in for the System.Security.Cryptography base types, with optional hardware acceleration. Targets net462 through net11.0.
---

# CryptoHives.Foundation.Security.Cryptography Package

## Overview

Fully managed, OS-independent implementations of hash, MAC, KDF, cipher, RSA, ECDSA, EdDSA, key agreement, and post-quantum KEM and signature algorithms, written from NIST, RFC and ISO specifications and validated against the official test vectors. No OS crypto dependency means deterministic results on every platform. Where the hardware supports it, intrinsics are used automatically — AES-NI, PCLMULQDQ/VPCLMULQDQ, SSE2, SSSE3, AVX2 and AVX-512 on x86/x64; ARM AES, ARM SHA-1/SHA-2, PMULL and NEON on Arm64 — in some cases outperforming the OS-provided implementation.

## Key Features

- **Specification-based** — implemented from official NIST, RFC, and ISO specifications
- **No OS dependencies** — behaves identically on every platform without calling OS crypto APIs
- **Hardware acceleration** — optional x86/x64 (AES-NI, PCLMULQDQ, VPCLMULQDQ, SSE2, SSSE3, AVX2, AVX-512) and Arm64 (ARM AES, ARM SHA, PMULL, NEON) intrinsics, with automatic scalar fallback
- **Broad coverage** — SHA-1/2/3, BLAKE2/3, KMAC, AES-GCM/CCM, ChaCha20-Poly1305, Ascon-AEAD128, and more
- **AEAD support** — AES-GCM, AES-CCM, AES-GCM-SIV, ChaCha20-Poly1305, XChaCha20-Poly1305, Ascon-AEAD128, GCM/CCM over the regional block ciphers (SM4, ARIA, Camellia, SEED, Kuznyechik), and Kuznyechik-MGM and Magma-MGM
- **Key management** — AES Key Wrap (RFC 3394) and AES Key Wrap with Padding (RFC 5649), with the key wrap API of the in-box `Aes` type
- **Key agreement** — X25519 and X448 (RFC 7748) on every target framework, mirroring the .NET 11 `X25519DiffieHellman` API, and finite-field Diffie-Hellman with ffdhe3072 (RFC 7919) for OPC UA
- **EdDSA** — Ed25519 and Ed448 signatures (RFC 8032) on every target framework; .NET has no in-box type
- **RSA** — PKCS#1 v1.5 and PSS signatures, PKCS#1 v1.5 and OAEP encryption (RFC 8017) on every target framework, as a drop-in replacement of the in-box `RSA`; new key pairs come from the platform
- **ECDSA and ECDH** — NIST P-256/384/521, Brainpool and secp256k1 curves with managed key generation, as drop-in replacements of the in-box `ECDsa` (not on net462) and `ECDiffieHellman` (not on net462 and netstandard2.0)
- **Post-quantum KEM** — ML-KEM-512/768/1024 (FIPS 203) on every target framework, mirroring the .NET 10 `MLKem` API
- **Post-quantum signatures** — ML-DSA-44/65/87 (FIPS 204) and SLH-DSA (FIPS 205, all 12 parameter sets) on every target framework, mirroring the .NET 10 `MLDsa`/`SlhDsa` APIs — the complete NIST PQC trio
- **Key formats** — PKCS#8, SubjectPublicKeyInfo and PEM import/export for ML-KEM, ML-DSA, SLH-DSA, X25519, X448, Ed25519 and Ed448 keys, including PBES2-encrypted PKCS#8; the post-quantum formats match .NET 10 byte for byte
- **Erasable memory** — apart from the members that `RSA`, `ECDsa` and `ECDiffieHellman` inherit from .NET, no member takes a password or returns a plaintext private key as a `string`; secrets stay in spans the caller can wipe with the public `CryptographicOperations.ZeroMemory` (see [Erasable Memory](erasable-memory.md))
- **Variable-length output** — XOF support for SHAKE, cSHAKE, TurboSHAKE, KT128/256, KMAC, BLAKE3 and Ascon-XOF128
- **Keyed hashing** — built-in MAC modes for BLAKE2, BLAKE3, and KMAC
- **Standards compliant** — verified against NIST, RFC, and ISO test vectors

## Installation

```bash
dotnet add package CryptoHives.Foundation.Security.Cryptography
```

> The hardware-accelerated paths need .NET 8 or later, and VPCLMULQDQ needs .NET 10 or later. The
> other target frameworks use the scalar code.

## Namespaces

### Hash Algorithms

```csharp
using CryptoHives.Foundation.Security.Cryptography.Hash;
```

### Message Authentication Codes

```csharp
using CryptoHives.Foundation.Security.Cryptography.Mac;
```

### Cipher Algorithms

```csharp
using CryptoHives.Foundation.Security.Cryptography.Cipher;
```

### Key Derivation Functions

```csharp
using CryptoHives.Foundation.Security.Cryptography.Kdf;
```

### Asymmetric Algorithms

`RSA`, `ECDsa`, `ECDiffieHellman`, `Ed25519`, `Ed448`, `X25519DiffieHellman`, `X448DiffieHellman` and `FiniteFieldDiffieHellman`, with the parameter types that ported code names.

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
```

### Key Encapsulation Mechanisms

```csharp
using CryptoHives.Foundation.Security.Cryptography.Kem;
```

### Digital Signature Algorithms

```csharp
using CryptoHives.Foundation.Security.Cryptography.Dsa;
```

### Key Formats, Password-Based Encryption and Helpers

`PbeOptions`, `PbeEncryptionAlgorithm`, `Pbkdf2Prf` and `CryptographicOperations` (`ZeroMemory`, `FixedTimeEquals`) live in the root namespace. The key-format members themselves are on the key types; see [Key Formats](key-formats.md).

```csharp
using CryptoHives.Foundation.Security.Cryptography;
```

### Random Number Generation

`RandomNumberGenerator` with a span-based `Fill` on every target framework, drawing from the platform generator. See [Random Number Generation](random-numbers.md).

```csharp
using CryptoHives.Foundation.Security.Cryptography.Rng;
```

## Implemented Algorithms

### Hash Algorithms

| Family | Algorithms | Documentation |
|--------|------------|---------------|
| SHA-2 | SHA-224, SHA-256, SHA-384, SHA-512, SHA-512/224, SHA-512/256 | [Details](hash-algorithms.md#sha-2-family) |
| SHA-3 | SHA3-224, SHA3-256, SHA3-384, SHA3-512 | [Details](hash-algorithms.md#sha-3-family) |
| SHAKE | SHAKE128, SHAKE256 (XOF) | [Details](hash-algorithms.md#shake-xof) |
| cSHAKE | cSHAKE128, cSHAKE256 (Customizable XOF) | [Details](hash-algorithms.md#cshake) |
| ParallelHash | ParallelHash128, ParallelHash256 (SP 800-185) | [Details](hash-algorithms.md#parallelhash) |
| TurboSHAKE | TurboSHAKE128, TurboSHAKE256 (High-performance XOF) | [Details](hash-algorithms.md#turboshake) |
| KangarooTwelve | KT128, KT256 (Parallelizable XOF) | [Details](hash-algorithms.md#kangarootwelve-kt) |
| Keccak | Keccak-256, Keccak-384, Keccak-512 (Ethereum compatible) | [Details](hash-algorithms.md#keccak) |
| Ascon | Ascon-Hash256, Ascon-XOF128 (Lightweight) | [Details](hash-algorithms.md#ascon) |
| BLAKE2 | BLAKE2b (1-64 bytes), BLAKE2s (1-32 bytes) | [Details](hash-algorithms.md#blake2) |
| BLAKE3 | BLAKE3 (variable output, keyed, derive key) | [Details](hash-algorithms.md#blake3) |
| RIPEMD | RIPEMD-160 | [Details](hash-algorithms.md#ripemd) |
| SM3 | SM3 (Chinese standard) | [Details](hash-algorithms.md#sm3) |
| Whirlpool | Whirlpool (ISO standard) | [Details](hash-algorithms.md#whirlpool) |
| Streebog | Streebog-256, Streebog-512 (Russian standard) | [Details](hash-algorithms.md#streebog) |
| Kupyna | Kupyna-256, Kupyna-384, Kupyna-512 (Ukrainian standard) | [Details](hash-algorithms.md#kupyna) |
| LSH | LSH-256, LSH-512 (Korean standard) | [Details](hash-algorithms.md#lsh-ks-x-3262) |
| Legacy | SHA-1, MD5 (deprecated) | [Details](hash-algorithms.md#legacy) |

### Message Authentication Codes (MAC)

| Algorithm | Security | Documentation |
|-----------|----------|---------------|
| HMAC-SHA-256 | 256 bits | [Details](mac-algorithms.md#hmac-hash-based-message-authentication-code) |
| HMAC-SHA-384 | 384 bits | [Details](mac-algorithms.md#hmac-hash-based-message-authentication-code) |
| HMAC-SHA-512 | 512 bits | [Details](mac-algorithms.md#hmac-hash-based-message-authentication-code) |
| HMAC-SHA3-256 | 256 bits | [Details](mac-algorithms.md#hmac-sha3-256-cross-platform) |
| HMAC-SHA3-384 | 384 bits | [Details](mac-algorithms.md#hmac-sha3-384-cross-platform) |
| HMAC-SHA3-512 | 512 bits | [Details](mac-algorithms.md#hmac-sha3-512-cross-platform) |
| HMAC-SHA-1, HMAC-MD5 | Legacy | [Details](mac-algorithms.md#hmac-hash-based-message-authentication-code) |
| AES-CMAC | 128 bits | [Details](mac-algorithms.md#aes-cmac-cipher-based-mac) |
| AES-GMAC | 128 bits | [Details](mac-algorithms.md#aes-gmac-galois-mac) |
| Poly1305 | 128 bits | [Details](mac-algorithms.md#poly1305) |
| KMAC128 | 128 bits | [Details](mac-algorithms.md#kmac128) |
| KMAC256 | 256 bits | [Details](mac-algorithms.md#kmac256) |
| BLAKE2b (keyed) | Up to 256 bits | [Details](mac-algorithms.md#blake2-mac) |
| BLAKE2s (keyed) | Up to 128 bits | [Details](mac-algorithms.md#blake2-mac) |
| BLAKE3 (keyed) | 128 bits | [Details](mac-algorithms.md#blake3-mac) |

### Key Derivation Functions (KDF)

| Algorithm | Standard | Documentation |
|-----------|----------|---------------|
| HKDF | RFC 5869 | [Details](kdf-algorithms.md#hkdf-hmac-based-extract-and-expand-kdf) |
| KBKDF Counter Mode | NIST SP 800-108r1 | [Details](kdf-algorithms.md#kbkdf--counter-mode-sp-800-108r1) |
| Concat KDF | NIST SP 800-56A/56C | [Details](kdf-algorithms.md#concat-kdf--one-step-sp-800-56a--sp-800-56c) |
| PBKDF2 | RFC 8018 | [Details](kdf-algorithms.md#pbkdf2-password-based-kdf) |
| BLAKE3 DeriveKey | BLAKE3 Spec | [Details](hash-algorithms.md#blake3) |

### Asymmetric Algorithms

`RSA`, `ECDsa` and `ECDiffieHellman` derive from the in-box classes of the same name, so code ports by changing its
`using` directive. See [Porting from .NET](asymmetric-algorithms.md#porting-from-net).

| Algorithm | Standard | Documentation |
|-----------|----------|---------------|
| RSA signatures (PSS, PKCS#1 v1.5) | RFC 8017 | [Details](rsa.md#signatures) |
| RSA encryption (OAEP, PKCS#1 v1.5) | RFC 8017 | [Details](rsa.md#encryption) |
| ECDSA | FIPS 186-5, RFC 6979 | [Details](ecdsa-ecdh.md#ecdsa) |
| ECDH | NIST SP 800-56A | [Details](ecdsa-ecdh.md#ecdh) |
| Ed25519, Ed448 | RFC 8032 | [Details](eddsa.md) |
| X25519, X448 | RFC 7748 | [Details](x25519-x448.md) |
| Finite-field Diffie-Hellman (ffdhe3072) | RFC 7919 | [Details](finite-field-dh.md) |

### Key Encapsulation Mechanisms (KEM)

| Algorithm | Standard | Security Category | Documentation |
|-----------|----------|-------------------|---------------|
| ML-KEM-512 | FIPS 203 | 1 (~AES-128) | [Details](kem-algorithms.md#ml-kem-fips-203) |
| ML-KEM-768 | FIPS 203 | 3 (~AES-192) | [Details](kem-algorithms.md#ml-kem-fips-203) |
| ML-KEM-1024 | FIPS 203 | 5 (~AES-256) | [Details](kem-algorithms.md#ml-kem-fips-203) |

### Digital Signatures (Post-Quantum)

| Algorithm | Standard | Security Category | Documentation |
|-----------|----------|-------------------|---------------|
| ML-DSA-44 | FIPS 204 | 2 | [Details](signature-algorithms.md#ml-dsa-fips-204) |
| ML-DSA-65 | FIPS 204 | 3 | [Details](signature-algorithms.md#ml-dsa-fips-204) |
| ML-DSA-87 | FIPS 204 | 5 | [Details](signature-algorithms.md#ml-dsa-fips-204) |
| SLH-DSA-{SHA2,SHAKE}-{128,192,256}{s,f} | FIPS 205 | 1/3/5 | [Details](signature-algorithms.md#slh-dsa-fips-205) |

### Cipher Algorithms (Block/Stream)

| Algorithm | Key Sizes | Modes | Documentation |
|-----------|-----------|-------|---------------|
| AES-128 | 128 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#aes-advanced-encryption-standard) |
| AES-192 | 192 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#aes-advanced-encryption-standard) |
| AES-256 | 256 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#aes-advanced-encryption-standard) |
| ChaCha20 | 256 bits | Stream cipher | [Details](cipher-algorithms.md#chacha20) |

### Cipher Algorithms (Regional)

| Algorithm | Origin | Key Sizes | Modes | Documentation |
|-----------|--------|-----------|-------|---------------|
| SM4 | China | 128 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#sm4-china) |
| ARIA | Korea | 128/192/256 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#aria-korea) |
| Camellia | Japan | 128/192/256 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#camellia-japan) |
| Kuznyechik | Russia | 256 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#kuznyechik-russia) |
| Magma | Russia | 256 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#magma-russia) |
| Kalyna | Ukraine | 128/256/512 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#kalyna-ukraine) |
| SEED | Korea | 128 bits | ECB, CBC, CTR, OFB, CFB, CTS | [Details](cipher-algorithms.md#seed-korea) |

### Cipher Algorithms (AEAD)

| Algorithm | Key Sizes | Nonce Size | Tag Size | Documentation |
|-----------|-----------|------------|----------|---------------|
| AES-GCM | 128/192/256 bits | 12 bytes | 16 bytes | [Details](cipher-algorithms.md#aes-gcm-galoiscounter-mode) |
| AES-CCM | 128/192/256 bits | 7-13 bytes | 4-16 bytes | [Details](cipher-algorithms.md#aes-ccm-counter-with-cbc-mac) |
| AES-GCM-SIV | 128/256 bits | 12 bytes | 16 bytes | [Details](cipher-algorithms.md#aes-gcm-siv-nonce-misuse-resistant) |
| SM4/ARIA/Camellia/SEED/Kuznyechik-GCM | per cipher | 12 bytes | 16 bytes | [Details](cipher-algorithms.md#gcm-and-ccm-over-regional-block-ciphers) |
| SM4/ARIA/Camellia-CCM | per cipher | 7-13 bytes | 4-16 bytes | [Details](cipher-algorithms.md#gcm-and-ccm-over-regional-block-ciphers) |
| Kuznyechik-MGM | 256 bits | 16 bytes, top bit clear | 4-16 bytes | [Details](cipher-algorithms.md#kuznyechik-mgm-and-magma-mgm-multilinear-galois-mode) |
| Magma-MGM | 256 bits | 8 bytes, top bit clear | 4-8 bytes | [Details](cipher-algorithms.md#kuznyechik-mgm-and-magma-mgm-multilinear-galois-mode) |
| ChaCha20-Poly1305 | 256 bits | 12 bytes | 16 bytes | [Details](cipher-algorithms.md#chacha20-poly1305) |
| XChaCha20-Poly1305 | 256 bits | 24 bytes | 16 bytes | [Details](cipher-algorithms.md#xchacha20-poly1305) |
| Ascon-AEAD128 | 128 bits | 16 bytes | 16 bytes | [Details](cipher-algorithms.md#ascon-aead128) |

### Cipher Utilities (Key Management)

| Algorithm | Standard | Purpose | Documentation |
|-----------|----------|---------|---------------|
| AES Key Wrap / KWP (`AesKeyWrapPad`) | RFC 3394, RFC 5649, NIST SP 800-38F | KEK-based key material wrapping and integrity validation | [Details](cipher-algorithms.md#aes-key-wrap--key-wrap-with-padding) |

## Getting Started

Every hash algorithm except ParallelHash inherits from `System.Security.Cryptography.HashAlgorithm` and supports two ways of computing a hash.

### Zero-allocation approach (recommended)

Use `TryComputeHash` with a stack-allocated or reusable buffer to skip heap allocation entirely — the right choice for tight loops, packet processing, or anything on a hot path. CryptoHives ships a polyfill so this API works on every target framework, including .NET Framework 4.x.

```csharp
using CryptoHives.Foundation.Security.Cryptography.Hash;
using CryptoHives.Foundation.Security.Cryptography.Mac;

// SHA-256 — zero allocations
using var sha256 = SHA256.Create();
Span<byte> hash = stackalloc byte[32];
sha256.TryComputeHash(data, hash, out _);

// SHA3-256 — zero allocations
using var sha3 = SHA3_256.Create();
Span<byte> sha3Hash = stackalloc byte[32];
sha3.TryComputeHash(data, sha3Hash, out _);

// BLAKE3 with variable output — zero allocations
using var blake3 = Blake3.Create(outputBytes: 64);
Span<byte> longHash = stackalloc byte[64];
blake3.TryComputeHash(data, longHash, out _);

// KMAC256 authentication — zero allocations
byte[] key = new byte[32];
using var kmac = KMac256.Create(key, outputBytes: 64, customization: "MyApp");
Span<byte> mac = stackalloc byte[64];
kmac.TryComputeHash(message, mac, out _);
```

> **Note:** `ComputeHash(byte[])` is also available for convenience, but it allocates a new `byte[]` on every call. Prefer `TryComputeHash` on any hot path.

## More Examples

### Variable-Length Output (XOF)

```csharp
// SHAKE256 with 64-byte output
using var shake = Shake256.Create(outputBytes: 64);
Span<byte> output = stackalloc byte[64];
shake.TryComputeHash(data, output, out _);

// BLAKE3 with 128-byte output
using var blake3 = Blake3.Create(outputBytes: 128);
Span<byte> longHash = stackalloc byte[128];
blake3.TryComputeHash(data, longHash, out _);
```

For allocation-free streaming XOF using `Absorb` / `Squeeze`, see [XOF Mode](xof-mode.md).

### Customizable Hash (cSHAKE)

```csharp
// cSHAKE256 with customization string
using var cshake = new CShake256(
    outputBytes: 64,
    functionName: "",
    customization: "My Application");
Span<byte> customHash = stackalloc byte[64];
cshake.TryComputeHash(data, customHash, out _);
```

### Message Authentication Code (KMAC)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Mac;

byte[] key = new byte[32]; // Your secret key

// KMAC256
using var kmac = KMac256.Create(key, outputBytes: 64, customization: "MyApp");
Span<byte> mac = stackalloc byte[64];
kmac.TryComputeHash(message, mac, out _);
```

### Authenticated Encryption (AEAD)

```csharp
using CryptoHives.Foundation.Security.Cryptography.Cipher;

// AES-256-GCM
byte[] key = new byte[32];
byte[] nonce = new byte[12];
using var aesGcm = AesGcm256.Create(key);

byte[] ciphertext = aesGcm.Encrypt(nonce, plaintext, associatedData);
byte[] decrypted = aesGcm.Decrypt(nonce, ciphertext, associatedData);

// ChaCha20-Poly1305
using var chacha = ChaCha20Poly1305.Create(key);
byte[] encrypted = chacha.Encrypt(nonce, plaintext);
byte[] opened = chacha.Decrypt(nonce, encrypted);
```

### Keyed Hashing with BLAKE3

```csharp
byte[] key = new byte[32]; // Must be exactly 32 bytes

// BLAKE3 keyed mode
using var blake3 = Blake3.CreateKeyed(key);
Span<byte> mac = stackalloc byte[32];
blake3.TryComputeHash(message, mac, out _);
```

### Key Derivation with BLAKE3

```csharp
string context = "MyApp 2026-01-01 session key";

// BLAKE3 derive key mode
using var blake3 = Blake3.CreateDeriveKey(context);
Span<byte> derivedKey = stackalloc byte[32];
blake3.TryComputeHash(inputKeyMaterial, derivedKey, out _);
```

### Key Derivation with HKDF

```csharp
using CryptoHives.Foundation.Security.Cryptography.Kdf;
using CryptoHives.Foundation.Security.Cryptography.Mac;
using CryptoHives.Foundation.Security.Cryptography.Rng;

byte[] sharedSecret = ...; // e.g., from ECDH key agreement
byte[] salt = new byte[32];
RandomNumberGenerator.Fill(salt);
byte[] info = Encoding.UTF8.GetBytes("MyApp session key");

// Derive a 32-byte key using HMAC-SHA-256
byte[] derivedKey = Hkdf.DeriveKey(
    key => new HmacSha256(key),
    sharedSecret, outputLength: 32, salt, info);
```

See [KDF Algorithms](kdf-algorithms.md) for full HKDF documentation and protocol examples.

### Signatures and Key Agreement

```csharp
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;

// ECDSA, with the API of the in-box ECDsa
using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
byte[] ecdsaSignature = ecdsa.SignData(data, HashAlgorithmName.SHA256);

// Ed25519
using var ed25519 = Ed25519.GenerateKey();
byte[] ed25519Signature = ed25519.SignData(data);

// X25519; derive keys from the secret with a KDF
using var x25519 = X25519DiffieHellman.GenerateKey();
byte[] secret = x25519.DeriveRawSecretAgreement(otherPartyPublicKey);
```

See [Asymmetric Algorithms](asymmetric-algorithms.md) for the choice of an algorithm and for what is not supported.

### Incremental Hashing

```csharp
using var sha256 = SHA256.Create();

// Process data in chunks — zero allocations
sha256.AppendData(chunk1);
sha256.AppendData(chunk2);
sha256.AppendData(chunk3);

Span<byte> hash = stackalloc byte[32];
sha256.TryGetHashAndReset(hash, out _);
```

## Algorithm Selection Guide

### For General Purpose Hashing

| Use Case | Recommended | Alternative |
|----------|-------------|-------------|
| Modern applications | SHA3-256 or BLAKE3 | SHA-256 |
| High performance needed | BLAKE3 | BLAKE2b |
| Memory constrained | BLAKE2s | SHA-256 |
| Variable output needed | SHAKE256 or BLAKE3 | - |
| NIST compliance required | SHA-256 or SHA3-256 | SHA-384, SHA-512 |

### For Message Authentication

| Use Case | Recommended | Alternative |
|----------|-------------|-------------|
| Modern applications | KMAC256 | BLAKE3 keyed |
| Protocol compatibility (TLS, SSH) | HMAC-SHA-256 | HMAC-SHA-384 |
| High performance | BLAKE3 keyed | Poly1305 (one-time) |
| NIST compliance | KMAC128/256 | HMAC-SHA-256 |
| Cipher-based (EAP, 802.11i) | AES-CMAC | AES-GMAC |
| Cross-platform SHA-3 | HMAC-SHA3-256 | KMAC256 |
| Short tags (≤16 bytes) | BLAKE2s keyed | AES-CMAC |

### For Key Derivation

| Use Case | Recommended | Alternative |
|----------|-------------|-------------|
| TLS 1.3 / HPKE / Signal | HKDF (SHA-256) | HKDF (SHA-384) |
| ECDH key agreement | Concat KDF (hash-based) | HKDF |
| JOSE/JWE (RFC 7518) | Concat KDF (SHA-256) | — |
| Session key from master key | KBKDF (SP 800-108r1) | HKDF |
| Multiple keys from one secret | HKDF (Extract + Expand) | KBKDF (vary label) |
| CMAC-based PRF | KBKDF with AES-CMAC | — |
| Password-based key derivation | PBKDF2 | — |
| High performance | BLAKE3 DeriveKey | HKDF |
| NIST compliance | HKDF, KBKDF, or Concat KDF | PBKDF2 |

### For Authenticated Encryption

| Use Case | Recommended | Alternative |
|----------|-------------|-------------|
| Modern applications | AES-256-GCM or ChaCha20-Poly1305 | XChaCha20-Poly1305 |
| Hardware acceleration | AES-256-GCM | AES-128-GCM |
| Software-only | ChaCha20-Poly1305 | XChaCha20-Poly1305 |
| IoT/constrained | AES-128-CCM | ChaCha20-Poly1305 |
| Random nonces | XChaCha20-Poly1305 | AES-256-GCM |

### For Block/Stream Ciphers

| Use Case | Recommended | Alternative |
|----------|-------------|-------------|
| Stream encryption | ChaCha20 | AES-256-CTR |
| Legacy compatibility | AES-128-CBC | AES-256-CBC |
| Hardware acceleration | AES-256-CTR (AES-NI) | AES-128-CTR |

These ciphers do not detect changes of the ciphertext; prefer authenticated encryption. AES-XTS for disks and sectors is not supported.

### For Signatures and Key Establishment

| Use Case | Recommended | Alternative |
|----------|-------------|-------------|
| Signatures in a new protocol | Ed25519 | ECDSA with P-256 |
| X.509, TLS, JOSE | ECDSA with P-256 | RSA with PSS |
| Key agreement | X25519 with a KDF | ECDH with P-256 |
| Quantum-safe key establishment | ML-KEM-768 | ML-KEM-1024 |
| Quantum-safe signatures | ML-DSA-65 | SLH-DSA |

### For Specific Domains

| Domain | Algorithm | Notes |
|--------|-----------|-------|
| Ethereum/Blockchain | Keccak-256 | Uses original Keccak padding |
| Bitcoin addresses | RIPEMD-160 | Combined with SHA-256 |
| Bitcoin (ECDSA) and Ethereum signatures | ECDSA with secp256k1 | See [what to add](ecdsa-ecdh.md#bitcoin-and-ethereum) |
| OPC UA with RSA certificates | [ffdhe3072](finite-field-dh.md) | Key agreement of the `RSA_DH` security policies |
| Chinese systems | SM3 | GB/T 32905-2016 |
| Russian systems | Streebog | GOST R 34.11-2012 |
| Ukrainian systems | Kupyna | DSTU 7564:2014 |
| Korean systems | LSH | KS X 3262 |

## Standards Compliance

Every implementation is verified against test vectors:

- **NIST FIPS 180-4**: SHA-1, SHA-2 family
- **NIST FIPS 197**: AES (128/192/256)
- **NIST FIPS 202**: SHA-3, SHAKE
- **NIST FIPS 203**: ML-KEM-512/768/1024 (NIST ACVP vectors, BouncyCastle and .NET 10 interop)
- **NIST FIPS 204**: ML-DSA-44/65/87 (NIST ACVP vectors, BouncyCastle and .NET 10 interop)
- **NIST FIPS 205**: SLH-DSA, all 12 parameter sets (NIST ACVP vectors, BouncyCastle and .NET 10 interop)
- **NIST SP 800-38B**: AES-CMAC
- **NIST SP 800-38C / RFC 3610**: AES-CCM
- **NIST SP 800-38D**: AES-GCM, AES-GMAC
- **NIST SP 800-38F / RFC 3394 / RFC 5649**: AES Key Wrap, with and without padding
- **NIST SP 800-108r1**: KBKDF Counter Mode
- **NIST SP 800-56A/56C**: Concat KDF (One-Step), ECDH (NIST CAVP vectors, platform and BouncyCastle interop)
- **NIST SP 800-185**: cSHAKE, KMAC, ParallelHash
- **NIST SP 800-232**: Ascon-Hash256, Ascon-XOF128, Ascon-AEAD128
- **RFC 2104**: HMAC
- **RFC 7748**: X25519, X448 (BouncyCastle interop)
- **RFC 7919**: Finite-field Diffie-Hellman with ffdhe3072 (BouncyCastle interop)
- **RFC 8032**: Ed25519, Ed448 (RFC and NIST ACVP vectors, BouncyCastle interop)
- **RFC 8017**: RSA PKCS#1 v1.5, PSS and OAEP (NIST CAVP vectors for the signatures and the private-key operation, BouncyCastle interop)
- **FIPS 186-5 / RFC 6979**: ECDSA (RFC and NIST CAVP vectors, platform and BouncyCastle interop)
- **RFC 4231**: HMAC-SHA-2 test vectors
- **RFC 5869**: HKDF (HMAC-based Key Derivation)
- **RFC 8018**: PBKDF2 (Password-Based Key Derivation)
- **RFC 7693**: BLAKE2
- **RFC 8439**: ChaCha20, Poly1305, ChaCha20-Poly1305
- **RFC 8452**: AES-GCM-SIV
- **RFC 9861**: TurboSHAKE, KT128, KT256
- **draft-irtf-cfrg-xchacha**: XChaCha20-Poly1305
- **BLAKE3 Specification**: BLAKE3
- **GB/T 32905-2016**: SM3
- **GOST R 34.11-2012 / RFC 6986**: Streebog
- **DSTU 7564:2014**: Kupyna
- **KS X 3262**: LSH
- **ISO/IEC 10118-3**: Whirlpool
- **GB/T 32907-2016**: SM4
- **RFC 5794 / RFC 3713 / RFC 4269**: ARIA, Camellia, SEED
- **GOST R 34.12-2015 / RFC 8891 / RFC 9058**: Kuznyechik, Magma, MGM
- **DSTU 7624:2014**: Kalyna
- **RFC 5958 / RFC 5280 / RFC 7468 / RFC 8410**: PKCS#8, SubjectPublicKeyInfo, PEM, and the keys of X25519, X448, Ed25519 and Ed448

See the [Cryptographic Specifications](specs/README.md) for detailed test vectors and implementation status.

## Performance Considerations

### Allocation-Free Operations

Every hash algorithm supports `Span<T>`-based APIs for zero-allocation hashing:

```csharp
Span<byte> destination = stackalloc byte[32];
using var sha256 = SHA256.Create();
sha256.TryComputeHash(data, destination, out int bytesWritten);
```

### Recommended for High Throughput

- **BLAKE3**: designed for parallel processing, fastest on modern CPUs
- **BLAKE2b**: faster than SHA-256 on 64-bit systems
- **BLAKE2s**: faster than SHA-256 on 32-bit systems

### Memory Usage

Every implementation uses fixed-size internal buffers sized to its block size — no dynamic allocation happens during hashing.

## Comparison with System.Security.Cryptography

| Feature | CryptoHives | System.Security.Cryptography |
|---------|-------------|------------------------------|
| OS dependency | Random numbers and new RSA key pairs only | Uses CNG/OpenSSL |
| Cross-platform consistency | Guaranteed | May vary |
| Hardware acceleration | Managed SIMD (AES-NI/PCLMULQDQ/VPCLMULQDQ/SSE2/SSSE3/AVX2/AVX-512/ARM NEON) | OS-level (CNG/OpenSSL/SymCrypt) |
| SHA-3 support | Full | .NET 8+ only |
| BLAKE2/3 support | Yes | No |
| Keccak-256 (Ethereum) | Yes | No |
| KMAC support | Yes | .NET 9+ only |
| HMAC (SHA-2/SHA-3) | Yes (all TFMs, cross-platform) | Yes (OS-dependent) |
| AES-CMAC | Yes (managed + AES-NI/ARM AES) | No |
| Poly1305 (standalone) | Yes | No |
| AES-GCM/CCM | Yes (managed + AES-NI/ARM AES) | Yes (OS-dependent) |
| ChaCha20-Poly1305 | Yes (managed + SSSE3/AVX2/NEON) | .NET 5+ only (OS-dependent) |
| XChaCha20-Poly1305 | Yes | No |
| AES block modes (ECB/CBC/CTR/OFB/CFB/CTS) | Yes (managed + AES-NI/ARM AES) | Yes (OS-dependent) |
| AES Key Wrap (KW/KWP) | Yes (all TFMs, managed + AES-NI/ARM AES) | KWP .NET 10+, KW .NET 11+ (OS-dependent) |
| ChaCha20 stream cipher | Yes (managed + SSSE3/AVX2/NEON) | No |
| HKDF | Yes (all TFMs, pluggable HMAC) | .NET 5+ only |
| X25519 (RFC 7748) | Yes (all TFMs, fully managed) | .NET 11+ only (OS-dependent) |
| X448 (RFC 7748) | Yes (all TFMs, fully managed) | No |
| Finite-field Diffie-Hellman (RFC 7919) | Yes (all TFMs, fully managed) | No |
| Ed25519, Ed448 (RFC 8032) | Yes (all TFMs, fully managed) | No |
| RSA (RFC 8017) | Yes (all TFMs, managed; new keys from the platform) | Yes (OS-dependent) |
| ECDSA, ECDH | Yes (fully managed; not on net462, ECDH not on netstandard2.0) | Yes (OS-dependent, also for the curves) |
| ML-KEM (FIPS 203) | Yes (all TFMs, fully managed) | .NET 10+ only (OS-dependent) |
| ML-DSA (FIPS 204) | Yes (all TFMs, fully managed) | .NET 10+ only (OS-dependent) |
| SLH-DSA (FIPS 205) | Yes (all TFMs, fully managed) | .NET 10+ only (OS-dependent) |
| PKCS#8 / SPKI / PEM for PQC, EdDSA and X25519/X448 keys | Yes (all TFMs, `Span<char>` PEM exports, no `string` secrets) | PQC .NET 10+, X25519 .NET 11+ |
| `ZeroMemory` / `FixedTimeEquals` | Yes (all TFMs, incl. `char` overloads) | .NET Core 2.1+ / netstandard2.1+, no `char` overloads |
| XOF (SHAKE/cSHAKE/TurboSHAKE/BLAKE3) | Yes (Absorb/Squeeze API) | SHAKE only (.NET 8+, streaming from .NET 9) |
| SM3/Streebog/Kupyna/LSH/Whirlpool | Yes | No |

## Side Channels

The managed RSA, ECDSA, ECDH, Ed25519, Ed448, X25519, X448 and finite-field Diffie-Hellman private-key operations are
written to avoid branches and memory accesses that depend on secrets, and RSA also blinds its input. They are not
proven to run in constant time: the JIT compiler gives no such guarantee.

## Thread Safety

Hash algorithm instances are **not thread-safe**. Create a separate instance per concurrent operation rather than sharing one across threads.

```csharp
// Thread-safe pattern
public bool ComputeHashThreadSafe(ReadOnlySpan<byte> data, Span<byte> destination)
{
    using var sha256 = SHA256.Create(); // New instance per call
    return sha256.TryComputeHash(data, destination, out _);
}
```

## See Also

- [Hash Algorithms Reference](hash-algorithms.md)
- [Cipher Algorithms Reference](cipher-algorithms.md)
- [MAC Algorithms Reference](mac-algorithms.md)
- [KDF Algorithms Reference](kdf-algorithms.md)
- [Asymmetric Algorithms Reference](asymmetric-algorithms.md) — [RSA](rsa.md), [ECDSA and ECDH](ecdsa-ecdh.md), [Ed25519 and Ed448](eddsa.md), [X25519 and X448](x25519-x448.md), [Finite-Field Diffie-Hellman](finite-field-dh.md)
- [KEM Algorithms Reference](kem-algorithms.md)
- [Signature Algorithms Reference](signature-algorithms.md)
- [Key Formats](key-formats.md)
- [Erasable Memory](erasable-memory.md)
- [Random Number Generation](random-numbers.md)
- [XOF Mode (Extendable-Output)](xof-mode.md)
- [Pooled Hash API](pooled-hash-api.md)
- [Benchmarks](benchmarks.md)
- [Porting Guide](../../../porting-to-cryptohives.md)
- [Cryptographic Specifications](specs/README.md)
- [Security Package Overview](../index.md)

---

© 2026 The Keepers of the CryptoHives
