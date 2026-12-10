# Signing Test Fixtures

The files in this folder are cross-implementation evidence for the PdfKitSigning verifier: documents signed by an
independent implementation, which the tests verify with the library. The test project embeds them as resources, so the
tests do not depend on the working directory.

## Provenance and License

The files were generated for PdfKit with Python pikepdf 10.16.0 (libqpdf 12.4.2) and pyHanko 0.38.0, independently of
the PdfKit code, and contain no third-party content:

- **Keys.** A throwaway self-signed RSA 2048 root (`CN=PyHanko Fixture Root`) and an ECDSA P-256 signer certificate
  (`CN=PyHanko Fixture Signer`) issued by it were created in memory with the Python `cryptography` package, valid from
  2025-01-01 to 2035-01-01. The private keys existed only for the generation run and were never committed.
- **`pyhanko-signed.pdf`.** A one-page document made with pikepdf (a blank US Letter page showing
  "Cross-implementation fixture" in Helvetica), signed by pyHanko (`signers.sign_pdf` with an incremental writer) with
  the field name `PyHankoSignature`, the reason "Fixture", SHA-256, and the PAdES encoding (`ETSI.CAdES.detached`).
- **`pyhanko-encrypted-signed.pdf`.** The same page saved by pikepdf with AES-256 encryption (`/R 6`, an empty user
  password and the owner password `owner`), then signed in the same way by pyHanko after authenticating with the owner
  password, so the signature dictionary and its contents are written inside the encrypted file.
- **`pyhanko-root.cer`.** The DER-encoded public certificate of the fixture root, the trust anchor for chain tests.

The files are licensed like the rest of the repository (MIT).

## Regeneration

Regenerating the files changes their keys and bytes; the tests only rely on the properties listed above (one PAdES
signature in the field `PyHankoSignature` with reason "Fixture" by `CN=PyHanko Fixture Signer`, chaining to
`pyhanko-root.cer`). The generation steps are those described above; no generation script is kept in the repository.
