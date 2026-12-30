## CryptographyPkcs

This document describes the integration and usage design for the `CryptographyPkcs` OTS software item (the
`System.Security.Cryptography.Pkcs` NuGet package from Microsoft).

### Purpose

CryptographyPkcs provides the CMS (RFC 5652) and RFC 3161 timestamp support of .NET. PdfKitSigning uses it to decode
and check the CMS signatures of PDF documents, to decode its own signatures as a self-check, and to build, process, and
verify timestamp requests and tokens. It is not part of the shared framework on any target framework, so it ships as a
package dependency of `DemaConsulting.PdfKit.Signing`; it is the only runtime package of the repository's libraries.
The `pdfkit` tool references the Signing project, so the tool package carries the package too (the `verify` command and
the self-validation reach it through `PdfSignatureVerifier` and `PdfDocumentSigner`); no tool unit references it
directly, and the tool system tests (`PdfKitTool_VerifyCommand_Signatures_ExitCodeFollowsVerdict`) show that it works in
the built tool.
The ASN.1 encoder (`System.Formats.Asn1`) is part of the shared framework.

### Features Used

- **`SignedCms`** — `Decode` of a ContentInfo, detached content through `ContentInfo`, `Certificates`, `SignerInfos`,
  and `Encode` of a decoded timestamp token.
- **`SignerInfo`** — `CheckSignature(verifySignatureOnly: true)`, which checks the signature over the signed attributes
  and the message digest against the content without building a chain; `Certificate`, `DigestAlgorithm`,
  `SignatureAlgorithm`, `GetSignature`, `SignedAttributes`, and `UnsignedAttributes`.
- **`Rfc3161TimestampRequest`** — `CreateFromHash` with a nonce, a policy, and a certificate request; `Encode`; and
  `ProcessResponse`, which checks the response status, imprint, nonce, and certificate.
- **`Rfc3161TimestampToken`** — `TryDecode` (which requires the token to bind its signer certificate),
  `TokenInfo` (time, policy, imprint, and hash algorithm), `VerifySignatureForHash`, and `AsSignedCms`.

CMS signatures are not built with `CmsSigner`: it calls the private key synchronously, while PdfKitSigning awaits
external signers. The SignedData is encoded by the CmsSignatureBuilder unit and only decoded with this package.

### Integration Pattern

The Signing library references the package with a plain (minimum) version per target framework: the package's newest
line builds only for the newest target frameworks, so the older target frameworks use the previous servicing line. NuGet
resolves a consumer to the highest version required in its dependency graph. The classes are used per call and hold no
global state; `SignedCms` and token objects need no disposal, and certificates returned from decoded structures belong
to their collections. The OTS integration tests (`test/OtsSoftwareTests/`) reference the package directly with the same
versions. Upgrading the package keeps both project files at the same version, re-runs the Signing and OTS tests, and
needs a review of this design.
