## 🛡️ CryptoHives Open Source Initiative 🐝

An open, community-driven collection of cryptography and performance libraries for the .NET ecosystem.

.NET is a solid platform for building secure, high-performance applications across almost any target, but two gaps keep showing up: high-performance patterns rarely get packaged as simple, drop-in libraries, and cryptography still leans heavily on whatever the underlying OS happens to provide, with all the inconsistency in features and performance that brings. 

CryptoHives exist to close both gaps, one package at a time.

The **CryptoHives Open Source Initiative** is maintained by **The Keepers of the CryptoHives** and is currently addressing three areas:

- **Threading** — pooled async synchronization primitives for .NET, built on `ObjectPool<T>` and `ValueTask<T>` to keep `Task` and `TaskCompletionSource<T>` allocations off the hot path.
- **Memory** — pooled buffer management for .NET, built to keep allocations and GC pressure out of high-throughput transformation pipelines and crypto workloads.
- **Cryptography** — fully managed, OS-independent implementations of hash, MAC, KDF, cipher, RSA, ECDSA, EdDSA, key agreement, and post-quantum KEM and signature algorithms, written from NIST, RFC and ISO specifications and validated against the official test vectors. Many are drop-in replacements for `System.Security.Cryptography`.

---

## 📚 Documentation

- 📖 **[Full Documentation](https://cryptohives.github.io/Foundation/)** — guides, API reference, examples
- 🚀 [Getting Started Guide](https://cryptohives.github.io/Foundation/getting-started.html)
- 📦 [Package Documentation](https://cryptohives.github.io/Foundation/packages/index.html) — what each package gives you, with links to its guides
- 📚 [API Reference](https://cryptohives.github.io/Foundation/api/index.html) — every public namespace, generated from the source
- ⏱️ **Live benchmark dashboards** — [Cryptography](https://cryptohives.github.io/Foundation/packages/security/cryptography/benchmarks.html) · [Threading](https://cryptohives.github.io/Foundation/packages/threading/benchmarks.html)

---

## 🐝 Available CryptoHives

### 📦 Nuget Packages

| Package | Description | NuGet | Documentation |
|----------|--------------|--------|---------------|
| `Memory` | Pooled buffers and streams | [![NuGet](https://img.shields.io/nuget/v/CryptoHives.Foundation.Memory.svg)](https://www.nuget.org/packages/CryptoHives.Foundation.Memory) | [Docs](https://cryptohives.github.io/Foundation/packages/memory/index.html) |
| `Threading` | Pooled async synchronization | [![NuGet](https://img.shields.io/nuget/v/CryptoHives.Foundation.Threading.svg)](https://www.nuget.org/packages/CryptoHives.Foundation.Threading) | [Docs](https://cryptohives.github.io/Foundation/packages/threading/index.html) |
| `Threading.Analyzers` | Analyzer for pooled async synchronization | [![NuGet](https://img.shields.io/nuget/v/CryptoHives.Foundation.Threading.Analyzers.svg)](https://www.nuget.org/packages/CryptoHives.Foundation.Threading.Analyzers) | [Docs](https://cryptohives.github.io/Foundation/packages/threading.analyzers/index.html) |
| `Security.Cryptography` | Cryptographic algorithms | [![NuGet](https://img.shields.io/nuget/v/CryptoHives.Foundation.Security.Cryptography.svg)](https://www.nuget.org/packages/CryptoHives.Foundation.Security.Cryptography) | [Docs](https://cryptohives.github.io/Foundation/packages/security/cryptography/index.html) |

All packages are published under the `CryptoHives.Foundation` prefix and namespace — see [CryptoHives on NuGet](https://www.nuget.org/packages?q=CryptoHives) for the full list.

All of them target `net462`, `netstandard2.0`, `netstandard2.1`, `net8.0`, `net10.0` and `net11.0` (Cryptography adds `net472`). The `net11.0` build is compiled with runtime-async.

### 🩺 Health

[![Azure DevOps](https://dev.azure.com/cryptohives/Foundation/_apis/build/status%2FCryptoHives.Foundation?branchName=main)](https://dev.azure.com/cryptohives/Foundation/_build/latest?definitionId=6&branchName=main)
[![Tests](https://github.com/CryptoHives/Foundation/actions/workflows/buildandtest.yml/badge.svg)](https://github.com/CryptoHives/Foundation/actions/workflows/buildandtest.yml)
[![codecov](https://codecov.io/github/CryptoHives/Foundation/graph/badge.svg?token=02RZ43EVOB)](https://codecov.io/github/CryptoHives/Foundation)
[![FOSSA Status](https://app.fossa.com/api/projects/git%2Bgithub.com%2FCryptoHives%2FFoundation.svg?type=shield)](https://app.fossa.com/projects/git%2Bgithub.com%2FCryptoHives%2FFoundation?ref=badge_shield)

---

## 🏗️ Architecture Overview

```
┌─────────────────────────────────────────────────────────────────────────────────┐
│                        CryptoHives .NET Foundation                              │
│                    CryptoHives Open Source Initiative                           │
└─────────────────────────────────────────────────────────────────────────────────┘
                                     │
         ┌───────────────────────────┼────────────────────────────┐
         │                           │                            │
         ▼                           ▼                            ▼
┌────────────────────┐   ┌───────────────────────┐   ┌────────────────────────────┐
│     Memory         │   │      Threading        │   │  Security.Cryptography     │
├────────────────────┤   ├───────────────────────┤   ├────────────────────────────┤
│ ArrayPool-         │   │ AsyncLock             │   │ Hash                       │
│    MemoryStream    │   │ AsyncKeyedLock<TKey>  │   │  SHA-2 · SHA-3             │
│ ArrayPool-         │   │ AsyncSemaphore        │   │  SHAKE · cSHAKE            │
│    BufferWriter<T> │   │ AsyncAutoResetEvent   │   │  TurboSHAKE · KT128/256    │
│ ReadOnlySequence-  │   │ AsyncManualResetEvent │   │  ParallelHash (SP 800-185) │
│    MemoryStream    │   │ AsyncReaderWriterLock │   │  KMAC128 · KMAC256         │
│ ISegmentOwner<T>   │   │ AsyncBarrier          │   │  Keccak · BLAKE2 · BLAKE3  │
│  PooledSegment     │   │ AsyncCountdownEvent   │   │  Ascon · Regional · Legacy │
│  AllocatedSegment  │   │ AsyncConditionVariable│   │                            │
│  EmptySegment      │   │ AsyncExchange<T>      │   │ MAC                        │
│                    │   │                       │   │  HMAC · KMAC               │
│ SequenceLease<T>   │   │ IValueTaskSource<T>   │   │  AES-CMAC · AES-GMAC       │
│ ISequenceOwner<T>  │   │    backed by          │   │  Poly1305 · BLAKE2/3       │
│ PoolFactory        │   │   ObjectPool<T>       │   │                            │
│ ObjectOwner<T>     │   │                       │   │ Cipher                     │
│                    │   ├───────────────────────┤   │  AES-GCM/CCM (AEAD)        │
│                    │   │ Threading.Analyzers   │   │  ChaCha20-Poly1305         │
│                    │   │   ValueTask Roslyn    │   │  XChaCha20-Poly1305        │
│                    │   │   analyzers           │   │  Ascon-AEAD128             │
└────────────────────┘   └───────────────────────┘   │  AES-128/192/256           │
                                                     │  ChaCha20 (stream)         │
                                                     │  SM4 · ARIA · Camellia     │
                                                     │  Kuznyechik · Kalyna       │
                                                     │  SEED · Magma              │
                                                     │                            │
                                                     │ Key Derivation             │
                                                     │  HKDF · KBKDF              │
                                                     │  ConcatKDF · PBKDF2        │
                                                     │                            │
                                                     │ Key Agreement              │
                                                     │  X25519 · X448 · ECDH      │
                                                     │  ffdhe3072                 │
                                                     │                            │
                                                     │ RSA                        │
                                                     │  PKCS#1 v1.5 · PSS · OAEP  │
                                                     │                            │
                                                     │ ECDSA                      │
                                                     │  NIST · Brainpool curves   │
                                                     │                            │
                                                     │ EdDSA                      │
                                                     │  Ed25519 · Ed448           │
                                                     │                            │
                                                     │ Post-Quantum               │
                                                     │  ML-KEM (FIPS 203)         │
                                                     │  ML-DSA (FIPS 204)         │
                                                     │  SLH-DSA (FIPS 205)        │
                                                     │  PKCS#8 · SPKI · PEM       │
                                                     └────────────────────────────┘

Keccak class hierarchy (Security.Cryptography):

  HashAlgorithm
  ├── KeccakCore  (Keccak-p[1600] sponge, AVX-512/AVX2/scalar dispatch)
  │   ├── KeccakHashCore  (fixed-length)
  │   │   ├── SHA3_{224,256,384,512}
  │   │   └── Keccak{256,384,512}  (Ethereum-compatible, domain sep 0x01)
  │   ├── KeccakXofCore : IExtendableOutput  (variable-length)
  │   │   ├── Shake{128,256}        (domain sep 0x1F, rate 168/136 bytes)
  │   │   └── TurboShake{128,256}   (12-round Keccak, domain sep 0x1F by default)
  │   ├── KeccakKMacCore : IExtendableOutput
  │   │   └── KMac{128,256}         (keyed, domain sep 0x04)
  │   └── CShake{128,256} : IExtendableOutput  (bytepad prefix, domain sep 0x04)
  └── KT{128,256} : IExtendableOutput  (KangarooTwelve tree-hashing XOF)

  ParallelHash  (static, NIST SP 800-185)
    per-block inner hash ─── Shake{128,256}
    finalization         ─── CShake{128,256}  (N="ParallelHash", S=user)

  IncrementalParallelHash  (streaming, block by block)
```

### 🧠 Buffer Pools (Memory)
Pooled buffer management for .NET, built to keep allocations and GC pressure out of high-throughput transformation pipelines and crypto workloads.

- `ArrayPoolMemoryStream` — drop-in `MemoryStream` replacement backed by `ArrayPool<byte>`, with `ReadOnlySequence` handoff support
- `ReadOnlySequenceMemoryStream` — reads a `ReadOnlySequence<byte>` as a `MemoryStream` without copying
- `ArrayPoolBufferWriter<T>` — `IBufferWriter<T>` over pooled arrays, e.g. for `Utf8JsonWriter`; the writer itself is poolable, and `ArrayPoolBufferWriterProvider<T>` keeps many settings profiles on one shared pool
- `SequenceLease<T>` — a `readonly struct` carrying a `ReadOnlySequence<T>` plus the producer that owns it, so a payload can leave the scope that built it with no copy and no allocation
- `PoolFactory` — builds an object pool from a factory and a reset delegate, including for types this package does not reference
- `ISegmentOwner<T>` — ownership contract for `ArraySegment<T>` with three built-in strategies:
  - `PooledSegment<T>` — rents from `ArrayPool<T>.Shared`, returns on dispose
  - `AllocatedSegment<T>` — wraps a GC-managed `T[]`, no pool lifecycle
  - `EmptySegment<T>` — zero-allocation null-object sentinel
- `ISequenceOwner<T>` — the same contract for `ReadOnlySequence<T>`, with `SegmentSequence<T>` and `EmptySequence<T>`
- `ObjectOwner<T>` — returns a pooled object automatically on dispose

Every type that owns pooled memory takes a `clearArray` flag, so buffers holding key material are zeroed on their way back to the pool.

### 🧵 Concurrency Tools (Threading)
Pooled async synchronization primitives for .NET, built on `ObjectPool<T>` and `ValueTask<T>` to keep `Task` and `TaskCompletionSource<T>` allocations off the hot path.

- `AsyncLock` — mutual exclusion
- `AsyncKeyedLock<TKey>` — per-key mutual exclusion
- `AsyncSemaphore` — counting semaphore
- `AsyncAutoResetEvent` / `AsyncManualResetEvent`
- `AsyncReaderWriterLock`
- `AsyncBarrier` / `AsyncCountdownEvent`
- `AsyncConditionVariable` — pairs with `AsyncLock` for "wait until condition" semantics
- `AsyncExchange<T>` — two-party value rendezvous
- `AsyncReentrantLock` — exclusive lock that a nested call on the same flow can re-acquire (experimental, opt in with `CHTEXP001`; allocates per acquisition)

All primitives support `CancellationToken` and `ConfigureAwait(false)` without extra allocations, timeout support via `TimeProvider` (an `ITimer` is only allocated once there's actual contention). 
Synchronous non-blocking attempts — `TryLock` / `TryWait` / `TryReaderLock` / `TryUpgradeableReaderLock` / `TryWriterLock` / `Releaser.TryUpgradeToWriterLock` — return `false` on a miss instead of throwing.

A Roslyn analyzer that catches common `ValueTask` usage mistakes ships as a standalone package.

⏱️ [Async primitive benchmarks](https://cryptohives.github.io/Foundation/packages/threading/benchmarks.html) — contested and uncontested scenarios, pooled `ValueTask` vs. the BCL and the async libraries people actually use: Nito.AsyncEx, ProtoPromise, Microsoft.VisualStudio.Threading, NeoSmart.AsyncLock, DotNext.Threading, and the keyed-lock libraries.

### 🔐 Managed Code Cryptography (Security.Cryptography)
Fully managed, OS-independent implementations of hash, MAC, KDF, cipher, RSA, ECDSA, EdDSA, key agreement, and post-quantum KEM and signature algorithms, written from NIST, RFC and ISO specifications and validated against the official test vectors.

No OS crypto dependency means deterministic results on every platform. Where the hardware supports it, intrinsics are used automatically — AES-NI, PCLMULQDQ/VPCLMULQDQ, SSE2, SSSE3, AVX2 and AVX-512 on x86/x64; ARM AES, ARM SHA-1/SHA-2, PMULL and NEON on Arm64 — in some cases outperforming the OS-provided implementation.

**Algorithms:**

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

All XOF algorithms implement `IExtendableOutput` for streaming variable-length output via `Absorb` / `Squeeze` / `Reset`.

`MLKem`, `MLDsa` and `SlhDsa` deliberately mirror the names and signatures of .NET 10's in-box types, so moving from them is a `using` swap for everything but the encrypted key exports, which take a `PbeOptions` — and unlike them, `IsSupported` is always `true` on every target down to net462, because nothing here depends on Windows CNG or OpenSSL.

`X25519DiffieHellman` mirrors the type of the same name in .NET 11, and `X448DiffieHellman` has the same members. Both have the RFC 8410 key formats.

`FiniteFieldDiffieHellman` has the group ffdhe3072, which the `RSA_DH` security policies of OPC UA need. .NET has no such type. It imports and exports raw keys only.

`Ed25519` has the members that are planned for .NET, which has no such type yet, and `Ed448` has the same members with an optional context. Both have the RFC 8410 key formats.

`RSA` derives from the in-box class of the same name on every target, with `RSAParameters`, `RSASignaturePadding` and `RSAEncryptionPadding` that convert from and to their in-box counterparts. A new key pair comes from the platform.

`ECDsa` and `ECDiffieHellman` derive from the in-box classes of the same name, `ECDsa` on every target except net462, `ECDiffieHellman` on every target except net462 and netstandard2.0. `ECCurve`, `ECPoint`, `ECParameters`, `HashAlgorithmName` and `DSASignatureFormat` convert from and to their in-box counterparts, so changing the `using` ports the code. See [Asymmetric Algorithms](https://cryptohives.github.io/Foundation/packages/security/cryptography/asymmetric-algorithms.html) for the curves, examples and the differences from .NET.

`AesKeyWrapPad` has the key wrap API of the in-box `Aes` type (KWP from .NET 10, KW from .NET 11) on every target, and `Aes128/192/256.Create(key)` creates an instance whose key is fixed and cannot be read back, as with the AEAD types.

`MLKem`, `MLDsa`, `SlhDsa`, `Ed25519`, `Ed448`, `X25519DiffieHellman` and `X448DiffieHellman` import and export PKCS#8, SubjectPublicKeyInfo and PEM, including PBES2-encrypted private keys; the post-quantum formats match .NET 10 byte for byte. No member of these types takes a password or returns a plaintext private key as a `string`; secrets stay in spans the caller can wipe with `CryptographicOperations.ZeroMemory` — see [Erasable Memory](https://cryptohives.github.io/Foundation/packages/security/cryptography/erasable-memory.html).

**⏱️ Benchmarks**

Measured with BenchmarkDotNet across a range of payload sizes, comparing our managed implementations against reference libraries and the OS-provided versions. Results are published through an [interactive trends dashboard](https://cryptohives.github.io/Foundation/packages/security/cryptography/benchmarks.html) — pick platform, algorithm family, and method, and every implementation plots as its own line.

---

## 🧬 Development Policy

Development may use AI-assisted tooling; no guarantee of clean-room provenance is claimed.

### 🧱 Orthogonal by design
- Everything is built with free and open-source tooling — the .NET SDK, Visual Studio Community, VS Code, GitHub, Azure DevOps.
- Packages are meant to stand on their own; we try hard to avoid deep cross-dependencies between them.
- Dependencies on anything outside CryptoHives are kept minimal and limited to widely adopted, well-maintained libraries (e.g. `Microsoft.Extensions.*`).
- OS and hardware dependencies are avoided where possible, so behavior stays deterministic across platforms and runtimes — this matters especially for the crypto implementations.
- None of this is meant to replace or compete with the existing .NET class library. It's meant to complement it.

### ⚡ Built for performance
- Every package targets high throughput with no steady-state allocations, for both transformation pipelines and crypto workloads.
- Where it helps, algorithms use managed SIMD intrinsics with a scalar fallback for platforms that don't support them.
- Performance and memory usage are benchmarked against reference implementations, not just asserted.

### 🛡️ Secure development policy
- Implementations are written from public specifications (NIST, RFC, ISO). The few routines based on existing open-source code are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
- Every algorithm is checked against official test vectors from its specification.
- Reviews include validation against independent reference implementations.
- Public APIs and anything touching the network are treated as hostile-input surfaces by default.
- Defaults favor a minimal attack surface: explicit configuration, strict input validation, bounded resource use.
- Dependencies are kept minimal and vetted; reproducible, signed releases are on the roadmap.
- Fuzzing is planned; static analysis and defensive error handling are already in place to limit misuse and information leaks.

### 🤖 AI Usage in This Project
AI coding assistants (such as Claude and GitHub Copilot) are used in this project as productivity tools — for drafting boilerplate, tests, and documentation, and for reviewing code. 
Every AI-assisted contribution is reviewed, understood, and validated by a human maintainer before being merged; no code is accepted that the maintainers cannot fully explain and stand behind. 
Given the security-sensitive nature of this library, all cryptographic logic is verified against the relevant specifications and test vectors regardless of how it was authored. 
Contributors are welcome to use AI tools under the same principle: you are responsible for the correctness, licensing, and quality of what you submit, and purely machine-generated PRs without human understanding will be rejected.

---

## 📥 Installation

Via the NuGet CLI:

```bash
dotnet add package CryptoHives.Foundation.Threading
```

Or from the Visual Studio Package Manager:

```powershell
Install-Package CryptoHives.Foundation.Threading
```

---

## 💡 Usage Examples

### Cryptography

```csharp
using CryptoHives.Foundation.Security.Cryptography.Hash;

// Allocation-free hash
using var blake3 = Blake3.Create();
Span<byte> hash = stackalloc byte[32];
blake3.TryComputeHash(data, hash, out _);

// XOF streaming (variable-length output)
using var shake = Shake256.Create(64);
shake.Absorb(data1);
shake.Absorb(data2);
Span<byte> output = stackalloc byte[128];
shake.Squeeze(output);
```

### Threading

```csharp
using CryptoHives.Foundation.Threading.Async.Pooled;

// Allocation-free async lock, even with a cancellation token
private readonly AsyncLock _lock = new();

public async Task DoWorkAsync(CancellationToken ct)
{
    using (await _lock.LockAsync(ct).ConfigureAwait(false))
    {
        // critical section
    }
}

// Non-blocking attempt — no exception, no ValueTask on a miss
public void DoWorkIfIdle()
{
    if (_lock.TryLock(out var releaser))
    {
        using (releaser)
        {
            // critical section
        }
    }
}
```

---

## 🚨 Security Policy

Security comes first here. If you find a vulnerability, please don't open a public issue — report it privately through [GitHub's private vulnerability reporting](https://github.com/CryptoHives/Foundation/security/advisories/new). The [CryptoHives Security Page](https://github.com/CryptoHives/.github/blob/main/SECURITY.md) has the details.

---

## 🔏 NuGet Package Code Signing

Packages aren't code-signed yet. The Keepers plan to add signing once there's enough demand (and funding) to justify it.

The assemblies do have a **strong name**, with the public key token `2a57b03f5f294841`. The key pair is public on purpose, in [nuget/CryptoHives.Foundation.Key.zip](nuget/CryptoHives.Foundation.Key.zip), so that anyone can build assemblies with the same identity. A strong name only identifies an assembly for .NET. It doesn't prove who built it, so don't use it to decide whether to trust a file.

The published packages are built with the key, but a build from source isn't signed by default. Some of the third-party libraries that the tests and benchmarks compare against have no strong name, so a signed build has to leave them out. Without signing, the full tests run against all of them. To sign your own build, unpack `CryptoHives.Foundation.Key.snk` into the repository root.

---

## 📝 No-Nonsense License Matters

This project is permissively licensed because we believe in open collaboration. That said, we're aware permissively licensed code sometimes gets copied, repackaged, and resold without credit — if you use this code, we'd appreciate it if you didn't do that:

- Give visible credit to the **CryptoHives Open Source Initiative** / **The Keepers of the CryptoHives** and link back to the source.
- Send improvements back upstream and report issues rather than silently forking.

None of that is legally required under either license — it's just what makes open source worth doing.

---

## ⚖️ License

Every component is licensed under either of

- the MIT License ([LICENSE-MIT](LICENSE-MIT)), or
- the Apache License, Version 2.0 ([LICENSE-APACHE](LICENSE-APACHE)),

at your option. Apache-2.0 adds an explicit patent grant, which some organizations require for a cryptography library; MIT is the shortest. Releases up to and including 0.7.37 were published under MIT only and stay that way.

Unless you explicitly state otherwise, any contribution you submit is licensed the same way, without additional terms or conditions.

Source files carry the following SPDX header by default:

```csharp
// SPDX-FileCopyrightText: <year> The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0
```

Third-party code keeps its own license and copyright notice, as listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

### 🔀 Choosing a license

If you redistribute a CryptoHives package, include the text of the license you chose. We recommend recording that choice in your third-party notices, for example:

    CryptoHives.Foundation.<PackageName>
    Copyright (c) 2026 The Keepers of the CryptoHives
    Dual licensed under MIT OR Apache-2.0; distributed here under the MIT License.
    https://github.com/CryptoHives/Foundation

Package metadata declares the SPDX expression `MIT OR Apache-2.0`. If your tooling or SBOM needs a single concluded license, record your choice (`MIT` or `Apache-2.0`) there.

---

## 🐝 About The Keepers of the CryptoHives

The CryptoHives Open Source Initiative is maintained by **The Keepers of the CryptoHives**, a loose collective of developers working on open, verifiable, high-performance cryptography for .NET.

---

## 🤝 Contributing

Issues, questions and pull requests are all welcome — small ones just as much as big ones. Issues labelled [`good first issue`](https://github.com/CryptoHives/Foundation/labels/good%20first%20issue) or [`help wanted`](https://github.com/CryptoHives/Foundation/labels/help%20wanted) are a good place to start. Have a look at the [Contributing Guide](CONTRIBUTING.md) and our short [Code of Conduct](https://github.com/CryptoHives/.github/blob/main/CODE_OF_CONDUCT.md).

---

© 2026 The Keepers of the CryptoHives

