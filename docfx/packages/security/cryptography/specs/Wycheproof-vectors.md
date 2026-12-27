# Wycheproof Test Vectors

## Source

[Project Wycheproof](https://github.com/C2SP/wycheproof) collects vectors that are made to find known implementation mistakes, such as a tag that is only partly compared, a counter that wraps, or a malformed key that is accepted.

The files are not part of the repository. The tests download all files of a fixed commit as one archive from the release `wycheproof-archive-1` of this repository on first use, check its pinned SHA-256 and keep it in the local application data of the user. Offline the tests are skipped; on a build server they fail.

A `valid` case must give the exact result, and an `invalid` one must be rejected. RSA and the elliptic curve algorithms are described in [Asymmetric Test Vectors](Asymmetric-vectors.md#wycheproof).

---

## Coverage

| Algorithm | What is verified |
|-----------|------------------|
| AES-GCM, AES-CCM, AES-GCM-SIV | Encryption and decryption, with every SIMD implementation that the machine supports |
| ChaCha20-Poly1305, XChaCha20-Poly1305, Ascon-AEAD128 | The same |
| ARIA-GCM, ARIA-CCM, Camellia-CCM, SEED-GCM, SM4-GCM, SM4-CCM | The same |
| AES-CBC, ARIA-CBC, Camellia-CBC | Encryption and decryption with PKCS#7 padding |
| ChaCha20 | The last blocks before the counter ends |
| AES key wrap (RFC 3394), with padding (RFC 5649) | Wrapping and unwrapping |
| HMAC | SHA-1, SHA-256, SHA-384, SHA-512, SHA3-256, SHA3-384 and SHA3-512, with full and truncated tags |
| AES-CMAC, AES-GMAC, KMAC128, KMAC256 | The tags; KMAC without customization |
| HKDF, PBKDF2 | The derived keys, with SHA-1, SHA-256, SHA-384 and SHA-512 |
| PBES2 | Decryption with AES-128, AES-192 and AES-256 |
| ML-KEM | Key generation, encapsulation, and decapsulation with a seed and with an expanded key |
| ML-DSA | Signing with a seed and with an expanded key, and verification |

For ML-DSA the cases with an external μ are skipped, because the library does not sign it. For PBKDF2 the RFC 6070 case with 16,777,216 iterations is skipped, because it takes too long.

## Results that differ or are a choice

| Case | Result |
|------|--------|
| AES key wrap: a key of 8 bytes | Rejected; RFC 3394 needs at least 16 bytes |
| CBC with PKCS#7 padding: an empty ciphertext | Accepted as an empty plaintext, like the transforms of .NET |
| ChaCha20: more data than the 32-bit counter allows | Accepted; the counter continues at zero |
| ML-DSA: an expanded private key with s1 or s2 out of range | Accepted, if the hash of the public key matches |
