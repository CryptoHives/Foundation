# RSA, Elliptic Curve and EdDSA Test Vectors

## Sources

| Algorithm | Specification | Test vectors |
|-----------|---------------|--------------|
| RSA | [RFC 8017](https://www.rfc-editor.org/rfc/rfc8017) | NIST CAVP: `186-3rsatestvectors`, `RSADPtestvectors`; NIST ACVP: RSA-SigVer-FIPS186-5 |
| ECDSA | [FIPS 186-5](https://csrc.nist.gov/pubs/fips/186-5/final), [RFC 6979](https://www.rfc-editor.org/rfc/rfc6979) | RFC 6979; NIST CAVP: `186-4ecdsatestvectors`; NIST ACVP: DetECDSA-SigGen-FIPS186-5; CCTV: RFC6979 |
| ECDH | [NIST SP 800-56A](https://csrc.nist.gov/pubs/sp/800/56/a/r3/final) | NIST CAVP: `ecccdhtestvectors` |
| Ed25519, Ed448 | [RFC 8032](https://www.rfc-editor.org/rfc/rfc8032) | RFC 8032; NIST ACVP: EDDSA-keyGen, keyVer, sigGen, sigVer; CCTV: ed25519 |
| X25519, X448 | [RFC 7748](https://www.rfc-editor.org/rfc/rfc7748) | RFC 7748; NIST ACVP: XECDH-keyGen, keyVer, SSC |
| Finite-field Diffie-Hellman | [RFC 7919](https://www.rfc-editor.org/rfc/rfc7919) | NIST ACVP: safePrimes-keyVer, KAS-FFC-SSC |

All of them except finite-field Diffie-Hellman are also tested with the vectors of [Project Wycheproof](https://github.com/C2SP/wycheproof), which are made to find known implementation mistakes. CCTV are the [Community Cryptography Test Vectors](https://github.com/C2SP/CCTV).

The curves are specified in [NIST SP 800-186](https://csrc.nist.gov/pubs/sp/800/186/final), [RFC 5639](https://www.rfc-editor.org/rfc/rfc5639) (Brainpool) and [SEC 2](https://www.secg.org/sec2-v2.pdf) (secp256k1).

The files are not part of the repository. The tests download a file on first use, the CAVP and ACVP files from the releases `cavp-archive-1` and `acvp-archive-2` of this repository or else from NIST, and the Wycheproof and CCTV files as one archive each from the releases `wycheproof-archive-1` and `cctv-archive-1`. They check its pinned SHA-256 and keep it in the local application data of the user. Offline the tests are skipped; on a build server they fail.

---

## Coverage

### RSA

| Operation | Key sizes | Hash algorithms | What is verified |
|-----------|-----------|-----------------|------------------|
| PKCS#1 v1.5 signing | 2048, 3072 | SHA-224, SHA-256, SHA-384, SHA-512 | The exact signature |
| PSS signing | 2048, 3072 | SHA-224, SHA-256, SHA-384, SHA-512 | Verification, and the private-key operation; `Sign` draws its own salt |
| PKCS#1 v1.5 and PSS verification | 1024, 2048, 3072 | SHA-1, SHA-224, SHA-256, SHA-384, SHA-512 | Valid and invalid signatures |
| PKCS#1 v1.5 verification, ACVP | 2048, 3072, 4096 | SHA-256 | Valid and invalid signatures, with large public exponents |
| PSS verification, ACVP | 2048 | SHA3-256 | Valid and invalid signatures, with large public exponents |
| Decryption primitive | 1024, 2048 | — | The exact result, and the rejection of values out of range |

OAEP and PKCS#1 v1.5 encryption have no CAVP vectors. They are compared with the platform and BouncyCastle in both directions, and decryption is tested with Wycheproof.

### ECDSA and ECDH

For P-256, P-384 and P-521:

| Operation | What is verified |
|-----------|------------------|
| Key pairs | The public key that belongs to a private key |
| Public key validation | Valid points, and the rejection of invalid ones |
| ECDSA signing, RFC 6979 and ACVP | The exact signature |
| ECDSA signing, CCTV | The exact signature for P-256 where the first nonce is not below the order |
| ECDSA signing, CAVP | Verification only, because the CAVP signatures have random nonces |
| ECDSA verification | Valid and invalid signatures, with SHA-1, SHA-224, SHA-256, SHA-384 and SHA-512 |
| ECDH | The exact shared secret |

There are no NIST vectors for the Brainpool curves and secp256k1. They are tested with Wycheproof and compared with the platform and BouncyCastle.

### Ed25519 and Ed448

| Operation | What is verified |
|-----------|------------------|
| Key generation | The public key that belongs to a private key |
| Key verification | Valid public keys, and the rejection of invalid ones |
| Signing | The exact signature, for Ed448 also with a context |
| Verification | Valid and invalid signatures |
| Verification, CCTV | Ed25519 with points of small order, mixed order and non-canonical encoding |

RFC 8032 leaves the results of the CCTV cases open. The library uses the equation without the cofactor and accepts only canonical encodings.

The groups for Ed25519ph and Ed448ph are skipped, because the library does not have these variants. BouncyCastle is the independent implementation to compare with.

### X25519 and X448

The vectors of RFC 7748 sections 5.2 and 6, with the iterated test for one and 1,000 iterations, and the ACVP vectors for key generation, the length of public keys and the shared secret. BouncyCastle is the independent implementation to compare with, and for X25519 also .NET 11.

### Finite-field Diffie-Hellman

The ACVP files have no vectors for ffdhe3072. The tests run those for ffdhe2048, MODP-2048 and a 2048-bit group with a 224-bit subgroup through the same code, for key pairs and the shared secret. The library does not offer these groups. For ffdhe3072, BouncyCastle is the independent implementation to compare with, also for the prime.

### Wycheproof

The files of the other algorithms are described in [Wycheproof Test Vectors](Wycheproof-vectors.md).

| Algorithm | Files |
|-----------|-------|
| RSA | PKCS#1 v1.5 signing, 1024 to 4096 bits, also with primes of unequal size; PKCS#1 v1.5 verification with SHA-2 and SHA-3, PSS verification, PKCS#1 v1.5 and OAEP decryption, 2048 to 8192 bits |
| ECDSA | Verification on all seven curves with SHA-2 and SHA-3, signatures in DER and in the fixed-length format |
| ECDH | All seven curves, with encoded public keys |
| Ed25519, Ed448 | Verification |
| X25519, X448 | Raw and encoded keys |

The files with large keys run only in the weekly test run. Some results are choices of the library or of .NET:

| Case | Result |
|------|--------|
| X25519 and X448: the shared secret is zero | Rejected |
| ECDH: compressed points, explicit curve parameters | Rejected |
| RSA PKCS#1 v1.5: hash identifier without the NULL parameters | Rejected |
| Ed25519: public key of small or mixed order | Accepted |
| ECDSA in DER format: an integer without its leading zero | Accepted, because .NET converts the signature |

---

## Sample Vectors

### Ed25519 (RFC 8032, section 7.1, test 2)

```
Private key: 4ccd089b28ff96da9db6c346ec114e0f5b8a319f35aba624da8cf6ed4fb8a6fb
Public key:  3d4017c3e843895a92b70aa74d1b7ebc9c982ccf2ec4968cc0cd55f12af4660c
Message:     72
Signature:   92a009a9f0d4cab8720e820b5f642540a2b27b5416503f8fb3762223ebdb69da
             085ac1e43e15996e458f3613d0f11d8c387b2eaeb4302aeeb00d291612bb0c00
```

### X25519 (RFC 7748, section 6.1)

```
Private key of Alice: 77076d0a7318a57d3c16c17251b26645df4c2f87ebc0992ab177fba51db92c2a
Public key of Alice:  8520f0098930a754748b7ddcb43ef75a0dbf3a0d26381af4eba4a98eaa9b4e6a
Private key of Bob:   5dab087e624a8a4b79e17f8b83800ee66f3bb1292618b6fd1c2f8b27ff88e0eb
Public key of Bob:    de9edb7d7b7dc1b4d35b61c2ece435373f8343c85b78674dadfc7e146f882b4f
Shared secret:        4a5d9d5ba4ce2de1728e3bf480350f25e07e21c947d19e3376f09b3c1e161742
```

---

## Usage

The tests are in `tests/Security/Cryptography/Asymmetric/`.

---

© 2026 The Keepers of the CryptoHives
