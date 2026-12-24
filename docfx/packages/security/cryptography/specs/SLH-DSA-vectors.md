# SLH-DSA Test Vectors

## Source

NIST ACVP (Automated Cryptographic Validation Protocol) validation vector sets for FIPS 205:

- [**SLH-DSA-keyGen-FIPS205**](https://github.com/usnistgov/ACVP-Server/tree/v1.1.0.44/gen-val/json-files/SLH-DSA-keyGen-FIPS205)
- [**SLH-DSA-sigGen-FIPS205**](https://github.com/usnistgov/ACVP-Server/tree/v1.1.0.44/gen-val/json-files/SLH-DSA-sigGen-FIPS205)
- [**SLH-DSA-sigVer-FIPS205**](https://github.com/usnistgov/ACVP-Server/tree/v1.1.0.44/gen-val/json-files/SLH-DSA-sigVer-FIPS205)

The tests read NIST's `internalProjection.json` files of ACVP-Server release **v1.1.0.44**, which
hold both the prompts and the expected results. `AcvpFile` downloads a file when a test first needs
it, from the GitHub release `acvp-archive-1` of this repository (a gzipped copy) or else from NIST,
checks its pinned SHA-256 and keeps it in the local application data of the user. Offline the tests
are skipped; on a build server they fail. A new ACVP release changes nothing until the pins are
moved to it.

`SlhDsaAcvpVectors` reads them with `System.Text.Json` — the same arrangement as
[ML-DSA](ML-DSA-vectors.md) and [ML-KEM](ML-KEM-vectors.md) — and keeps the **external-interface**
groups: pure SLH-DSA for `SlhDsaAcvpTests` and HashSLH-DSA for `SlhDsaPreHashAcvpTests`. The
internal-interface groups are skipped. A test runs once per parameter set and loops over its cases;
a failure names the `tcId` of the ACVP case.

### A sample by default, everything weekly

SLH-DSA signs slowly, the `s` parameter sets by far the slowest. By default a test therefore runs a
**sample** of the cases of an `f` set, chosen by rule:

| Mode | Sample | Rationale |
|------|--------|-----------|
| keyGen | all cases | Keys are seeds, not signatures |
| sigGen | 1 case per group | Every set byte-exact in both the deterministic and the hedged variant |
| sigVer | 1 valid case, and every failure reason on representative sets | `SLH-DSA-SHA2-128f`, `SLH-DSA-SHAKE-128f`, `SLH-DSA-SHA2-192s` and `SLH-DSA-SHAKE-256f` span both hash instantiations, both speed variants, all three security categories and the SHA-512 split for categories 3 and 5 |

For the pre-hash groups, signing rotates the pre-hash function by parameter set, so the twelve sets
cover all twelve functions, and the failure reasons are checked on `SLH-DSA-SHA2-128f` and
`SLH-DSA-SHAKE-256f`.

The test cases that run all cases of a parameter set, and those of the `s` sets, are `[Explicit]`
and categorized `Slow`. The weekly `.github/workflows/acvp-full-vectors.yml` runs them with
`--filter "TestCategory=Slow"`, and so can a local run:

```bash
dotnet test tests/Security/Cryptography/Cryptography.Tests.csproj --framework net10.0 --filter "TestCategory=Slow&FullyQualifiedName~SlhDsa"
```

---

## Coverage

External interface, pure SLH-DSA (no pre-hash), for all 12 parameter sets:

| Operation | Cases (all) | What is verified |
|-----------|-------------|------------------|
| Key generation (AFT) | 120 | (SK.seed, SK.prf, PK.seed) → byte-exact pk and sk |
| Deterministic signing (AFT) | 84 | (sk, message, context, opt_rand = PK.seed) → byte-exact signature |
| Hedged signing (AFT) | 84 | (sk, message, context, ACVP `additionalRandomness`) → byte-exact signature |
| Verification (AFT) | 168 | Valid signatures accepted; *modified signature — R / SIGFORS / SIGHT*, *modified message*, and *signature too large / too small* cases rejected |

Each operation runs through **both** paths, as ML-DSA does: the internal `SlhDsaCore` for
byte-exactness, and the key-holding `SlhDsa` API that mirrors the in-box type.

The keyGen vectors for all 12 sets exercise both hash instantiations end-to-end — including the SHA-2 compressed-ADRS addressing, MGF1-based H_msg, HMAC-based PRF_msg, and the SHA-256/SHA-512 split for categories 3 and 5 — because PK.root is the root of a full XMSS treehash.

## Cross-Validation (Interop)

`SlhDsaInteropTests` cross-validates against independent implementations on every target framework (fast sets):

| Peer | Tests |
|------|-------|
| **BouncyCastle 2.6+** | Hedged sign ↔ verify round-trips in both directions; a BouncyCastle-generated secret key imported into our `SlhDsa` produces signatures BouncyCastle verifies |
| **.NET 10 `System.Security.Cryptography.SlhDsa`** (where OS-supported) | Cross sign/verify in both directions including context binding |

---

## Sample Vector

### Key Generation (SLH-DSA-SHAKE-128f, ACVP keyGen tcId 31)

```
skSeed = 3956AB391B4D22FC907AF0740326D061
skPrf  = AB0EB206436F2B86EBE086D77739B3E4
pkSeed = 56505C229F4E7FA6B201714C7DCC9DA3
pk     = 56505C229F4E7FA6B201714C7DCC9DA366578F1F24C3FE371C97C14CE0E79CDC
sk     = 3956AB391B4D22FC907AF0740326D061AB0EB206436F2B86EBE086D77739B3E4
         56505C229F4E7FA6B201714C7DCC9DA366578F1F24C3FE371C97C14CE0E79CDC
```

The key layout is visible directly: pk = PK.seed ‖ PK.root and sk = SK.seed ‖ SK.prf ‖ PK.seed ‖ PK.root, where PK.root (66578F…) is the recomputed hypertree root. Signatures run to 7.8–49.9 KB; see the ACVP repository for complete sigGen/sigVer vectors.

---

## HashSLH-DSA (Pre-Hash) Vectors

The pre-hash groups (FIPS 205 §10.2), external interface, are exercised by
`SlhDsaPreHashAcvpTests`: 456 cases over the twelve parameter sets and the twelve approved pre-hash
functions, sampled by default as described above.

The digest PH(M) is **recomputed from the vector's message** by the tests rather than read from the
file, so they also cross-check the OID-to-hash binding end to end.

## Usage

These test vectors are used by the unit tests in `tests/Security/Cryptography/Dsa/SlhDsa/` to verify FIPS 205 conformance of the SLH-DSA implementation against known good values from official sources.

## License

The test vectors are derived from the public NIST ACVP-Server repository. See the ACVP-Server license (NIST software is public domain) for terms.
