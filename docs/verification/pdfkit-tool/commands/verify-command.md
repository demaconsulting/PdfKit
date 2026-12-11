### VerifyCommand

#### Verification Approach

`VerifyCommand` is verified with unit tests defined in `VerifyCommandTests.cs`. The tests call
`VerifyCommand.Run` through the `CommandTestSupport` helper, which supplies a `Context` that
writes to a log file in a temporary folder and returns the captured output with the exit code.
The documents are generated with PdfKit and signed with PdfKitSigning using a self-signed
certificate created for each test, so no fixture files are needed. The tests assert on the printed
report lines and the exit code. No test doubles are used.

#### Test Environment

N/A - standard test environment. Each test creates a unique temporary folder and deletes it
afterward.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- An intact signature is reported with its field, kind, signer, SubFilter, coverage, and later
  changes, and passes with exit code 0.
- Without `--trust` the report says that trust was not evaluated; with the signer certificate as
  the trust root the signature is trusted; with another certificate it is not trusted and the exit
  code is 1.
- A trust file may be one DER certificate or a PEM file; every certificate of a PEM bundle is a trust root.
- A tampered document and a document without signatures give exit code 1.
- A missing or invalid trust certificate, including a PEM file without a decodable certificate, causes an exception, and
  a file that is not a PDF causes `InvalidDataException`.

#### Test Scenarios

**VerifyCommand_Run_IntactSignature_PassesWithoutTrustEvaluation**: A signed document is
verified without trust roots; the exit code is 0, and the output contains the signature block
(`Signature 1: field 'Signature1' (Approval)`, the signer, the SubFilter
`ETSI.CAdES.detached`, `Intact: yes`, `Trusted: not evaluated`, `Coverage: the whole file`, and
`Later changes: none`), `Verification complete: yes`, and `Verification passed`. This scenario is
tested by `VerifyCommand_Run_IntactSignature_PassesWithoutTrustEvaluation`.

**VerifyCommand_Run_TrustRootIsSigner_ReportsTrusted**: A signed document is verified with its
self-signed certificate as the `--trust` root; the exit code is 0 and the output contains
`Trusted: yes` and the passed verdict for intact and trusted signatures. This scenario is tested
by `VerifyCommand_Run_TrustRootIsSigner_ReportsTrusted`.

**VerifyCommand_Run_TrustRootIsPemFile_ReportsTrusted**: A signed document is verified with its certificate written
as a PEM file as the `--trust` root; the exit code is 0 and the output contains `Trusted: yes`. This scenario is
tested by `VerifyCommand_Run_TrustRootIsPemFile_ReportsTrusted`.

**VerifyCommand_Run_TrustRootIsPemBundle_UsesEveryCertificate**: A signed document is verified with a PEM bundle that
holds the certificate of another document first and the signer certificate second; the exit code is 0 and the output
contains `Trusted: yes`, so every certificate of the bundle is a trust root. This scenario is tested by
`VerifyCommand_Run_TrustRootIsPemBundle_UsesEveryCertificate`.

**VerifyCommand_Run_PemFileWithoutCertificate_ThrowsInvalidDataException**: A document is verified with a `--trust`
file that has a `BEGIN CERTIFICATE` line but no decodable certificate; an `InvalidDataException` is thrown. This
scenario is tested by `VerifyCommand_Run_PemFileWithoutCertificate_ThrowsInvalidDataException`.

**VerifyCommand_Run_TrustRootIsOtherCertificate_FailsNotTrusted**: A signed document is verified
with the certificate of another signed document as the trust root; the exit code is 1 and the
output contains `Intact: yes` and `Trusted: no`. This scenario is tested by
`VerifyCommand_Run_TrustRootIsOtherCertificate_FailsNotTrusted`.

**VerifyCommand_Run_TamperedDocument_FailsNotIntact**: A signed document with a changed header
byte is verified; the exit code is 1 and the output contains `Intact: no`. This scenario is tested
by `VerifyCommand_Run_TamperedDocument_FailsNotIntact`.

**VerifyCommand_Run_UnsignedDocument_FailsNoSignatures**: A plain document is verified; the exit
code is 1 and the output contains `Signatures: 0`. This scenario is tested by
`VerifyCommand_Run_UnsignedDocument_FailsNoSignatures`.

**VerifyCommand_Run_BadTrustFile_ThrowsException**: A document is verified with a `--trust` file
that does not exist, then with one that is not a certificate; a `FileNotFoundException` and an
`InvalidDataException` are thrown. This scenario is tested by
`VerifyCommand_Run_BadTrustFile_ThrowsException`.

**VerifyCommand_Run_NotAPdf_ThrowsInvalidDataException**: A text file named `text.pdf` is
verified; an `InvalidDataException` is thrown. This scenario is tested by
`VerifyCommand_Run_NotAPdf_ThrowsInvalidDataException`.
