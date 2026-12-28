# Release notes

One file per release, named by the **NuGet package version** — which is what you see on nuget.org
and write in a `csproj`. The git tag carries a fourth version part that NuGet drops
(`0.6.79.4022` → `0.6.79`); both are listed below.

Newest first.

| Version | Tag | Date | Headline |
|---|---|---|---|
| [0.7.129](0.7.129.md) | `0.7.129.20413` | 2026-12-28 | Managed RSA, ECDSA, ECDH, Ed25519/Ed448 and X25519/X448, `ChaCha20` counter fix |
| [0.7.93](0.7.93.md) | `0.7.93.45251` | 2026-12-17 | Threading.Analyzers loads on the .NET 10 SDK again, December servicing packages |
| [0.7.79](0.7.79.md) | `0.7.79.59799` | 2026-11-21 | .NET 11 with runtime-async, BCL key wrap API for `AesKeyWrapPad`, fixed-key AES `Create(key)` |
| [0.7.75](0.7.75.md) | `0.7.75.50202` | 2026-11-14 | BLAKE3 partial batches and AVX2-only performance, CHT severity settings honored |
| [0.7.59](0.7.59.md) | `0.7.59.31593` | 2026-10-30 | AES-GCM-SIV, regional GCM/CCM, GOST MGM and Magma, CFB/OFB/CTS, experimental `AsyncReentrantLock` |
| [0.7.37](0.7.37.md) | `0.7.37.24694` | 2026-09-30 | ML-DSA and SLH-DSA (FIPS 204/205), PQC key formats, BLAKE2/BLAKE3 kernel work |
| [0.6.101](0.6.101.md) | `0.6.101.8500` | 2026-09-01 | ML-KEM (FIPS 203), pooled buffer writers and `SequenceLease<T>`, KMAC key leak fix |
| [0.6.79](0.6.79.md) | `0.6.79.4022` | 2026-08-12 | `AsyncKeyedLock<TKey>`, ARM SHA-1, `AsyncBarrier` deadlock fix |
| [0.6.51](0.6.51.md) | `0.6.51.25133` | 2026-07-30 | BLAKE3 on AVX-512/AVX2/SSSE3/NEON, `ISegmentOwner<T>`, porting guides |
| [0.6.21](0.6.21.md) | `0.6.21.58640` | 2026-07-04 | **First stable release.** Timeout support, three concurrency fixes |
| [0.5.34-preview](0.5.34-preview.md) | `0.5.34.36706-preview` | 2026-06-02 | Static `HashData` API, ParallelHash, per-package READMEs |
| [0.5.21-preview](0.5.21-preview.md) | `0.5.21.47953-preview` | 2026-04-28 | `IIncrementalHash`, Keccak on Arm64, BLAKE3 restructure |
| [0.5.13-preview](0.5.13-preview.md) | `0.5.13.21047-preview` | 2026-04-02 | Arm64 NEON, regional ciphers, upgradeable reader lock |
| [0.4.21-preview](0.4.21-preview.md) | `0.4.21.64110-preview` | 2026-02-28 | Symmetric ciphers, HMAC/CMAC/GMAC/Poly1305, KDFs |
| [0.4.11-preview](0.4.11-preview.md) | `0.4.11.4957-preview` | 2026-02-14 | Kupyna, LSH, broad perf work, `WaiterQueue<T>` |
| [0.3.19-preview](0.3.19-preview.md) | `0.3.19.26783-preview` | 2026-01-26 | **Cryptography package debuts** — hash algorithms |
| [0.2.43-preview](0.2.43-preview.md) | `0.2.43.28223-preview` | 2026-01-09 | Semaphore, RW lock, barrier, countdown event |
| [0.2.33-preview](0.2.33-preview.md) | `0.2.33.45035-preview` | 2025-12-09 | CI improvements, analyzer polish |
| [0.2.30-preview](0.2.30-preview.md) | `0.2.30.28431-preview` | 2025-12-08 | Analyzer docs and packaging fix |
| [0.2.28-preview](0.2.28-preview.md) | `0.2.28.48077-preview` | 2025-12-07 | **Analyzers package debuts** — the `CHT0xx` rules |
| [0.2.26-preview](0.2.26-preview.md) | `0.2.26.53860-preview` | 2025-12-06 | Local value-task-source cache, alloc-free CT registration |
| [0.2.22-preview](0.2.22-preview.md) | `0.2.22.44919-preview` | 2025-12-01 | Cancellation support, pool leak detection |
| [0.2.17-preview](0.2.17-preview.md) | `0.2.17.35073-preview` | 2025-11-23 | VS 2026 / .NET 10, `net472` dropped |
| [0.2.17-preview.ga9c29ac5a0](0.2.17-preview.ga9c29ac5a0.md) | `0.2.17-preview+a9c29ac5a0` | 2025-11-22 | Interim non-public build |
| [0.2.13-preview](0.2.13-preview.md) | `0.2.13.51184-preview` | 2025-11-20 | DocFX API documentation |
| [0.2.11-preview](0.2.11-preview.md) | `0.2.11.20784-preview` | 2025-11-19 | **First release** — Memory and Threading packages |

## When each package first shipped

| Package | Since |
|---|---|
| `CryptoHives.Foundation.Memory` | 0.2.11-preview |
| `CryptoHives.Foundation.Threading` | 0.2.11-preview |
| `CryptoHives.Foundation.Threading.Analyzers` | 0.2.28-preview |
| `CryptoHives.Foundation.Security.Cryptography` | 0.3.19-preview |

## The arc, in short

The repository starts in November 2025 as two small packages: pooled `IValueTaskSource<T>`
plumbing with three async primitives on top, and a set of `ArrayPool`-backed buffer types. The
first two months are spent making that foundation correct — cancellation, pool leak detection,
allocation-free token registration — before the primitive set is completed in 0.2.43.

January 2026 changes the character of the project: a cryptography package lands with ~12,000 lines
of managed hash implementations, and over the next four releases grows ciphers, MACs, KDFs and
hardware acceleration for both x86 and Arm64. Meanwhile the threading package turns inward,
replacing allocating structures with intrusive ones and chasing races out of the timeout and
cancellation paths.

0.6.21 is the first stable release. From there the emphasis shifts again — to vectorization depth
(BLAKE3 across four instruction sets), to measurement (benchmark runs move into a trends database
with interactive dashboards), and to keeping the documentation honest about what the code actually
does.

0.6.101 opens the post-quantum chapter with ML-KEM, and turns the Memory package's attention from
pooling *buffers* to pooling the objects that own them — and to letting a payload outlive the scope
that produced it without paying for a copy.

0.7.37 completes the NIST trio with ML-DSA and SLH-DSA, together with their pre-hash variants and
the PKCS#8/SPKI/PEM key formats. All three post-quantum types can now replace the .NET 10 in-box
types with only a `using` change, down to net462. Secrets on the key-format surface pass only
through memory that can be erased.

0.7.59 turns to breadth in authenticated encryption, with AES-GCM-SIV, GCM and CCM over the
regional ciphers, and the GOST MGM mode, and it takes stack secrets the rest of the way to
erasure. A new CI run on big-endian and other Mono runtimes reaches code paths that ordinary
CI never executes. The project becomes dual-licensed under MIT OR Apache-2.0.

0.7.79 brings every package to .NET 11, compiled with runtime-async. The AES key wrap gets the
API of the in-box `Aes` type, and AES gains instances whose key is fixed at creation and cannot be
read back.

0.7.129 adds the classical public-key algorithms: RSA, ECDSA and ECDH as drop-in types, and Ed25519,
Ed448, X25519 and X448 on every target framework. The tests move to the published vector sets of
NIST and Project Wycheproof, which find bugs that the examples of the standards do not reach.
