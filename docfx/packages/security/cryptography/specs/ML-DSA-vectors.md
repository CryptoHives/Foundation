# ML-DSA Test Vectors

## Source

NIST ACVP (Automated Cryptographic Validation Protocol) validation vector sets for FIPS 204:

- [**ML-DSA-keyGen-FIPS204**](https://github.com/usnistgov/ACVP-Server/tree/v1.1.0.44/gen-val/json-files/ML-DSA-keyGen-FIPS204)
- [**ML-DSA-sigGen-FIPS204**](https://github.com/usnistgov/ACVP-Server/tree/v1.1.0.44/gen-val/json-files/ML-DSA-sigGen-FIPS204)
- [**ML-DSA-sigVer-FIPS204**](https://github.com/usnistgov/ACVP-Server/tree/v1.1.0.44/gen-val/json-files/ML-DSA-sigVer-FIPS204)

The tests read NIST's `internalProjection.json` files of ACVP-Server release **v1.1.0.44**, which
hold both the prompts and the expected results. `AcvpFile` downloads a file when a test first needs
it, from the GitHub release `acvp-archive-2` of this repository (a gzipped copy) or else from NIST,
checks its pinned SHA-256 and keeps it in the local application data of the user. Offline the tests
are skipped; on a build server they fail. A new ACVP release changes nothing until the pins are
moved to it.

`MLDsaAcvpVectors` reads them with `System.Text.Json`, and keeps the groups that the library
implements: the **external interface** with pure ML-DSA and the groups with an external μ for
`MLDsaAcvpTests`, and HashML-DSA for `MLDsaPreHashAcvpTests`. The groups of the internal interface
that have a message are skipped. All selected
cases run; a test runs once per parameter set and loops over its cases, and a failure names the
`tcId` of the ACVP case.

---

## Coverage

For **each** of ML-DSA-44, ML-DSA-65, and ML-DSA-87 (pure ML-DSA, no pre-hash):

| Operation | ACVP group | Cases | What is verified |
|-----------|-----------|-------|------------------|
| Key generation (AFT) | keyGen | 25 | Seed ξ → byte-exact pk and sk |
| Deterministic signing (AFT) | sigGen, deterministic = true | 15 | (sk, message, context) → byte-exact signature |
| Hedged signing (AFT) | sigGen, deterministic = false | 15 | (sk, message, context, ACVP-provided rnd) → byte-exact signature, exercised through the internal interface |
| Verification (AFT) | sigVer | 15 | Valid signatures accepted; *modified signature — commitment*, *modified signature — z*, *modified signature — hint*, and *modified message* cases rejected |
| Signing with an external μ (AFT) | sigGen, externalMu = true | 30 | (sk, μ, rnd) → byte-exact signature, deterministic and hedged |
| Verification with an external μ (AFT) | sigVer, externalMu = true | 15 | Valid signatures accepted, modified ones rejected |

The sigVer *modified hint* cases exercise the strict HintBitPack validation required for strong unforgeability.

### Both API levels

Each operation is exercised twice where the API allows it: once through the stateless `IDsa`
interface and once through the key-holding `MLDsa` API that mirrors
`System.Security.Cryptography.MLDsa`.

One asymmetry is deliberate. Reproducing a sigGen vector byte for byte needs either
deterministic signing (rnd = 0³²) or an injected `rnd`, and `MLDsa` signs hedged-only —
matching the in-box type, which exposes no deterministic mode either. Byte-exact sigGen
therefore lives on the `IDsa` path; what the `MLDsa` pass adds is that the key-holding API
agrees with NIST about which signatures are *valid*, over a key imported from an expanded
private key.

## Cross-Validation (Interop)

`MLDsaInteropTests` cross-validates against independent implementations on every target framework:

| Peer | Tests |
|------|-------|
| **BouncyCastle 2.6+** | Same-seed key generation produces byte-identical pk and expanded sk (`MLDsaPrivateKeyParameters.FromSeed`); deterministic signatures match byte-for-byte (`MLDsaSigner(…, deterministic: true)`); hedged sign ↔ verify round-trips in both directions |
| **.NET 10 `System.Security.Cryptography.MLDsa`** (where OS-supported) | Same-seed keys match the CNG/OpenSSL implementation byte-for-byte (`ImportMLDsaPrivateSeed`); cross sign/verify in both directions including context binding |

---

## Sample Vectors

Complete vectors are thousands of hex characters; the samples below show short values in full and truncate keys/signatures (lengths noted). Full data: the ACVP repository.

### Key Generation (ML-DSA-44, ACVP keyGen tcId 1)

```
seed = D71361C000F9A7BC99DFB425BCB6BB27C32C36AB444FF3708B2D93B4E66D5B5B
pk   = B845FA2881407A59183071629B08223128116014FB58FF6BB4C8C9FE19CF5B0B... (1312 bytes)
sk   = B845FA2881407A59183071629B08223128116014FB58FF6BB4C8C9FE19CF5B0B... (2560 bytes)
```

(pk and sk share the same 32-byte prefix because both encodings begin with ρ.)

### Deterministic Signing (ML-DSA-65, ACVP sigGen tcId 36)

```
message   = 8F (1 byte)
context   = E9E7AA56C7975DC9B4DDBA302B0045BB7A6DEA96E798C6911143 (26 bytes)
signature = FA681CF3153374D98C9F82ABC8691E5E8CE65CF2E8189732A5DE99B8B9159FCE... (3309 bytes)
```

The context string participates via the FIPS 204 message prefix 0x00 ‖ |ctx| ‖ ctx ‖ M, so these vectors also validate the external-interface domain separation.

---

## HashML-DSA (Pre-Hash) Vectors

The pre-hash groups (FIPS 204 §5.4), external interface, are exercised by `MLDsaPreHashAcvpTests`:
all 135 cases, covering the twelve approved pre-hash functions and the three parameter sets, with
signatures that are deterministic or carry the ACVP randomness, and every failure reason of
verification.

The digest PH(M) is **recomputed from the vector's message** by the tests rather than read from the
file, so they also cross-check the OID-to-hash binding end to end — a wrong OID table entry or a
wrong SHAKE output length fails there rather than silently signing the wrong prefix.

## Usage

These test vectors are used by the unit tests in `tests/Security/Cryptography/Dsa/` to verify FIPS 204 conformance of the ML-DSA implementation against known good values from official sources.

## License

The test vectors are derived from the public NIST ACVP-Server repository. See the ACVP-Server license (NIST software is public domain) for terms.
