# NIST ACVP Test Vectors

## Source

The [ACVP server](https://github.com/usnistgov/ACVP-Server) of NIST is used to validate cryptographic modules. Its repository has an example file with the results for each algorithm.

The files are not part of the repository. The tests download a file of release v1.1.0.44 on first use, from the GitHub release `acvp-archive-2` of this repository (a gzipped copy) or else from NIST, check its pinned SHA-256 and keep it in the local application data of the user. Offline the tests are skipped; on a build server they fail.

The library works on bytes. Cases whose lengths are not whole bytes are skipped, which leaves few cases of Ascon, cSHAKE and ParallelHash.

---

## Coverage

| Algorithm | File | What is verified |
|-----------|------|------------------|
| Ascon-Hash256, Ascon-XOF128 | Ascon-Hash256-SP800-232, Ascon-XOF128-SP800-232 | The digests |
| Ascon-AEAD128 | Ascon-AEAD128-SP800-232 | The ciphertext, and the part of the tag that the case has |
| cSHAKE128, cSHAKE256 | cSHAKE-128-1.0, cSHAKE-256-1.0 | The output with customization, and the Monte Carlo test |
| ParallelHash128, ParallelHash256 | ParallelHash-128-1.0, ParallelHash-256-1.0 | The digests with customization |
| KMAC128, KMAC256 | KDF-KMAC-Sp800-108r1 | The output with customization |
| AES-GCM-SIV | ACVP-AES-GCM-SIV-1.0 | Encryption and decryption with a 128-bit key, valid and invalid tags |
| AES-GMAC | ACVP-AES-GMAC-1.0 | Full and truncated tags with a 96-bit nonce |
| AES-CTR | ACVP-AES-CTR-1.0 | Encryption and decryption |
| AES-CTS | ACVP-AES-CBC-CS3-1.0 | Encryption and decryption |
| HKDF | KDA-HKDF-Sp800-56Cr2 | The derived keys with SHA-256, SHA-384, SHA-512 and SHA-3, only in the weekly test run |
| Concat KDF | KDA-OneStep-Sp800-56Cr2 | The derived keys with SHA-224, SHA-512, SHA3-512 and HMAC |

The files of the asymmetric algorithms are described in [RSA, Elliptic Curves, EdDSA](Asymmetric-vectors.md), [ML-KEM](ML-KEM-vectors.md), [ML-DSA](ML-DSA-vectors.md) and [SLH-DSA](SLH-DSA-vectors.md).

## Not supported

These files or groups need a feature that the library does not have:

| File | Reason |
|------|--------|
| KMAC-128-1.0, KMAC-256-1.0 | Almost all cases have lengths that are not whole bytes, or use KMACXOF |
| ParallelHash groups with `xof` | ParallelHashXOF |
| PBKDF-1.0 | HMAC with SHA-224 |
| DetECDSA groups with SHA-3 | Nonces are derived with SHA-2 only |
| RSA PSS groups with SHAKE | RSA with SHAKE as the hash or the mask function |

---

## Usage

The tests are `SymmetricAcvpTests` and `AsymmetricAcvpTests` in `tests/Security/Cryptography/`.

---

© 2026 The Keepers of the CryptoHives
