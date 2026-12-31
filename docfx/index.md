---
_layout: landing
title: Foundation — Cryptography, Threading & Memory Libraries for .NET
_description: CryptoHives .NET Foundation is a suite of independent NuGet libraries for .NET — OS-independent System.Security.Cryptography implementations including RSA, ECDSA, ECDH, Ed25519, X25519, ffdhe3072 and the NIST post-quantum ML-KEM, ML-DSA and SLH-DSA, allocation-free ValueTask synchronization primitives, and ArrayPool-based buffer utilities. Targets net462 through net11.0.
---

# CryptoHives .NET Foundation

Welcome to the **CryptoHives .NET Foundation** documentation.

## Overview

CryptoHives .NET Foundation is a set of libraries for .NET applications, covering high-performance memory management, async threading primitives, and cryptographic algorithms.

.NET is a solid platform for building secure, high-performance applications, but two gaps keep
showing up: high-performance patterns rarely get packaged as simple, drop-in libraries, and
cryptography still leans heavily on whatever the underlying OS happens to provide — with all the
inconsistency in features and performance that brings. These libraries exist to close both gaps,
one package at a time. None of this replaces the .NET class library; it complements it.

## Ecosystem

The initiative currently includes four packages:

- [Threading](packages/threading/index.md) — pooled async synchronization primitives for .NET, built on `ObjectPool<T>` and `ValueTask<T>` to keep `Task` and `TaskCompletionSource<T>` allocations off the hot path.
- [Memory](packages/memory/index.md) — pooled buffer management for .NET, built to keep allocations and GC pressure out of high-throughput transformation pipelines and crypto workloads.
- [Cryptography](packages/security/cryptography/index.md) — fully managed, OS-independent implementations of hash, MAC, KDF, cipher, RSA, ECDSA, EdDSA, key agreement, and post-quantum KEM and signature algorithms, written from NIST, RFC and ISO specifications and validated against the official test vectors. Many are drop-in replacements for `System.Security.Cryptography`.
- [Threading.Analyzers](packages/threading.analyzers/index.md) — Roslyn analyzers and code fixes that catch common `ValueTask` misuse at compile time.

## Architecture Overview

Four independent packages, none of which depends on another. The cryptography package shares one Keccak-p[1600] sponge across every SHA-3-derived algorithm, shown below the package map.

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
                                                     │ Asymmetric                 │
                                                     │  RSA · ECDSA · ECDH        │
                                                     │  Ed25519 · Ed448           │
                                                     │  X25519 · X448 · ffdhe3072 │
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

## Available Packages

### [Memory Package](packages/memory/index.md)

Buffer management utilities that lean on `ArrayPool<T>` and modern .NET memory APIs to keep GC pressure out of transformation pipelines and cryptographic workloads.

**Key features:**
- `ArrayPoolMemoryStream` and `ArrayPoolBufferWriter<T>`, both backed by `ArrayPool<byte>.Shared`
- `SequenceLease<T>` carries a `ReadOnlySequence<T>` together with the producer that owns it, so a payload can leave the scope that built it with no copy and no allocation
- The buffer writer is itself poolable, and `ArrayPoolBufferWriterProvider<T>` keeps many settings profiles on a single shared pool
- `ISegmentOwner<T>` and `ISequenceOwner<T>` — ownership contracts for `ArraySegment<T>` and `ReadOnlySequence<T>`, with pooled, GC-managed and empty strategies behind each
- `ReadOnlySequenceMemoryStream` for streaming from an existing `ReadOnlySequence<byte>`
- `ObjectPool`-backed resource management helpers, and `PoolFactory` for pooling types this package does not reference
- Opt-in `clearArray` on every type that owns pooled memory, for callers holding key material

[Explore the Memory package →](packages/memory/index.md)

### [Threading Package](packages/threading/index.md)

Async synchronization primitives built for low allocation and high throughput.

**Key features:**
- All waiters are `ValueTask`-based synchronization primitives, designed around low memory allocation
- An optional Roslyn analyzer package that catches common `ValueTask` misuse at compile time
- Full `CancellationToken` support across every wait/lock primitive
- `IValueTaskSource<T>`-based implementations backed by `ObjectPool<T>`, so waiter objects get recycled instead of allocated
- Optional timeout on every acquisition, with a timer allocated only once a call actually has to wait
- `AsyncLock` for async mutual exclusion, with scoped locking via the `IDisposable` pattern
- `AsyncKeyedLock<TKey>` for per-key exclusion, where unrelated keys never block each other
- `AsyncAutoResetEvent` and `AsyncManualResetEvent`, complementing the existing `Task`-based equivalents
- `AsyncBarrier` as an async-aware replacement for the .NET barrier
- Pooled `AsyncReaderWriterLock`, `AsyncSemaphore`, and `AsyncCountdownEvent`, all with async wait support
- `AsyncConditionVariable` for "wait until condition" semantics paired with an `AsyncLock`
- `AsyncExchange<T>` for a two-party value rendezvous
- Synchronous non-blocking attempts — `TryLock`, `TryWait`, `TryReaderLock`, `TryWriterLock` and friends — that return `false` on a miss instead of throwing
- Fast-path optimizations for the uncontended case
- No-allocation design for hot-path code and cancellation tokens (see [Benchmarks](packages/threading/benchmarks.md))

[Explore the Threading package →](packages/threading/index.md)

### [Security.Cryptography Package](packages/security/cryptography/index.md)

Specification-based implementations of hash algorithms, MACs, ciphers, key derivation functions, RSA, elliptic curve algorithms and the NIST post-quantum KEM and signature schemes, all fully managed and OS-independent.

**Key features:**
- SHA-1, SHA-2, SHA-3 families, all validated against full test vectors
- SHAKE and cSHAKE extendable-output functions (XOF) for variable-length output
- TurboSHAKE and KangarooTwelve (KT128/KT256), the high-performance XOFs
- KMAC (Keccak Message Authentication Code) for authenticated hashing
- ParallelHash (SP 800-185), with an incremental variant for streaming input
- Ascon lightweight hashing and AEAD (NIST SP 800-232) for constrained environments
- BLAKE2b, BLAKE2s, and BLAKE3, with keyed modes
- Keccak-256/384/512 for Ethereum compatibility
- Regional standards: SM3 (China), Streebog/GOST (Russia), Kupyna/DSTU (Ukraine), LSH/KS (Korea), Whirlpool (ISO)
- Legacy algorithms MD5, SHA-1, RIPEMD-160, kept for compatibility only
- AES-CBC, AES-GCM, AES-CCM, AES-GCM-SIV, ChaCha20, ChaCha20-Poly1305, XChaCha20-Poly1305, and Ascon-AEAD128 ciphers, plus GCM/CCM over SM4, ARIA, Camellia, SEED and Kuznyechik, and Kuznyechik-MGM and Magma-MGM
- Regional block ciphers: SM4, ARIA, Camellia, Kuznyechik, Magma, Kalyna, SEED
- Key derivation: HKDF, KBKDF, Concat KDF, PBKDF2, BLAKE3 DeriveKey
- MACs: HMAC, AES-CMAC, AES-GMAC, Poly1305, KMAC, BLAKE2/3 keyed
- AES Key Wrap, with and without padding (RFC 3394/5649)
- [RSA](packages/security/cryptography/rsa.md), [ECDSA and ECDH](packages/security/cryptography/ecdsa-ecdh.md) over the NIST and Brainpool curves and secp256k1, derived from the in-box classes, so that code ports by its `using` directive
- [Ed25519 and Ed448](packages/security/cryptography/eddsa.md) signatures and [X25519 and X448](packages/security/cryptography/x25519-x448.md) key agreement on every target framework
- [Finite-field Diffie-Hellman](packages/security/cryptography/finite-field-dh.md) with ffdhe3072 (RFC 7919), for the `RSA_DH` security policies of OPC UA
- ML-KEM-512/768/1024 (FIPS 203) post-quantum key encapsulation, mirroring the .NET 10 `MLKem` API shape — and always supported, since nothing here depends on Windows CNG or OpenSSL
- ML-DSA-44/65/87 (FIPS 204) and SLH-DSA, all 12 parameter sets (FIPS 205), mirroring the .NET 10 `MLDsa` and `SlhDsa` APIs, including the pre-hash variants
- PKCS#8, SubjectPublicKeyInfo and PEM import/export for the post-quantum, Ed25519, Ed448, X25519 and X448 keys ([Key Formats](packages/security/cryptography/key-formats.md)), with PBES2-encrypted private keys — and no member that takes a password or returns a private key as a `string` ([Erasable Memory](packages/security/cryptography/erasable-memory.md))
- Cross-platform consistency with no dependency on OS crypto APIs, except for random numbers and new RSA key pairs

[Explore the Security.Cryptography package →](packages/security/cryptography/index.md)

## Usage Examples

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

## How It's Built

- **Specification-first cryptography.** Implementations are written from public
  specifications (NIST, RFC, ISO), with the few routines based on existing open-source code listed
  in [THIRD-PARTY-NOTICES.txt](https://github.com/CryptoHives/Foundation/blob/main/THIRD-PARTY-NOTICES.txt).
  Every algorithm is checked against the official test vectors from its specification, then
  cross-validated against independent reference implementations.
- **No steady-state allocations.** Every package targets high throughput with no per-operation
  heap allocations, for both transformation pipelines and cryptographic workloads.
- **SIMD with a scalar fallback.** Where it helps, algorithms use managed hardware intrinsics
  (AES-NI, PCLMULQDQ, SSE/SSSE3, AVX2, AVX-512 on x86/x64; ARM AES, SHA, PMULL, NEON on Arm64) and fall back to portable scalar code everywhere else,
  so behaviour stays identical across platforms and runtimes.
- **Orthogonal by design.** Packages stand on their own — none depends on another, and
  dependencies outside CryptoHives are kept minimal and limited to widely adopted libraries.
- **Measured, not asserted.** Performance and memory use are benchmarked against the reference
  implementations people actually use, and every recorded run is published.

## Benchmarks

Both the Threading and the Cryptography package are measured with BenchmarkDotNet against the
reference implementations people actually use — the OS-provided algorithms, BouncyCastle,
Nito.AsyncEx, ProtoPromise, Microsoft.VisualStudio.Threading, DotNext.Threading and others — and
every recorded run is published.

The results are browsable rather than pasted into a table: each page embeds an interactive
dashboard that loads the run history as a small SQLite database in your browser, with no server
involved. It offers three views — one run reproduced as a table, with a second run comparable
against it; a trend over time per commit; and a scaling curve over data size or contention level.
Every point names the commit, the .NET runtime and the reference library version it was measured
against, so a step in a line can be attributed rather than guessed at.

- [Threading benchmarks](packages/threading/benchmarks.md) — contended and uncontended acquisition
  across the async primitives, per-waiter allocation included
- [Cryptography benchmarks](packages/security/cryptography/benchmarks.md) — hash, cipher and MAC
  throughput across data sizes, including the separate SIMD paths, plus per-instance memory
  footprint tables

Runs are archived per commit and per machine, so results measured on any contributor's hardware can
appear side by side rather than only those from a fixed set of CI hosts.

## Platform Support

- .NET 11.0
- .NET 10.0
- .NET 8.0
- .NET Framework 4.7.2 (Cryptography only)
- .NET Framework 4.6.2
- .NET Standard 2.1
- .NET Standard 2.0

## Resources

- [Getting Started](getting-started.md)
- [Porting Guide](porting-to-cryptohives.md)
- [Cryptographic Specifications](packages/security/cryptography/specs/README.md)
- [Report Issues](https://github.com/CryptoHives/Foundation/issues)
- [Security Policy](https://github.com/CryptoHives/.github/blob/main/SECURITY.md)

## License

This project is licensed under either the MIT License or the Apache License, Version 2.0, at your option. See [LICENSE-MIT](https://github.com/CryptoHives/Foundation/blob/main/LICENSE-MIT) and [LICENSE-APACHE](https://github.com/CryptoHives/Foundation/blob/main/LICENSE-APACHE) for details.

---

[Impressum (Legal Notice)](impressum.md) · [Datenschutz (Privacy Policy)](datenschutz.md)

© 2026 The Keepers of the CryptoHives
