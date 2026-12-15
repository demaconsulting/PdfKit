### VerifyCommand

#### Purpose

`VerifyCommand` implements the `verify` command. Its responsibility is to verify the signatures and
document timestamps of a PDF file with `PdfSignatureVerifier`, print a report, and give a verdict
through the exit code. When trust certificates are given, it also checks that every signer chains
to one of them.

#### Data Model

`VerifyCommand` holds no instance state. The class is `internal static` with two members: the
constant `Name` (`"verify"`), which is the command name as the user types it, and the private
read-only array `ValueOptions` (`--trust`, `--password`), which lists the options that take a
value. `--trust` may be repeated. The command has no flags.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the
  arguments that follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null; `args` holds one input file and optionally `--trust`
  certificate files and `--password`.
- *Postconditions*: The report and the verdict were written through the context; the error
  recorded by a failed verdict gives exit code 1.

Steps: (1) reject a null context; (2) parse the arguments with `ArgumentReader.Parse`; (3) read
the input path and the `--trust` values; (4) read the file with `PdfFile.ReadAllBytes`; (5) build
the chain policy with `CreatePolicy` when there is at least one trust file, else use no policy;
(6) call `PdfSignatureVerifier.Verify` with `PdfVerificationOptions { Password, ChainPolicy }`,
converting a `PdfException` into the read failure of `PdfFile.ReadFailure`; (7) write the file
name, the revision count, and the signature count; (8) write one block per signature with
`WriteSignature`; (9) write the completeness line and one line per document-level issue as `Issue: {Message} ({Code})`; (10) call
`ReportVerdict`.

**ReportVerdict**: Writes the verdict.

- *Parameters*: `Context context`; `PdfSignatureVerification verification` — the result;
  `bool trustEvaluated` — whether trust roots were given.
- *Returns*: `void`.
- *Postconditions*: One verdict line was written.

The first failing check decides: no signatures; the verification was not complete; a signature is
not intact; or, only when `trustEvaluated`, a signature is not trusted. A failure is written with
`Context.WriteError` as `Verification failed: {reason}.`, which sets exit code 1. Otherwise a
`Verification passed` line states whether trust was evaluated.

**CreatePolicy**: Creates the chain policy that trusts exactly the given certificates.

- *Parameters*: `IReadOnlyList<string> trustFiles` — the certificate file paths.
- *Returns*: `X509ChainPolicy` with `TrustMode = CustomRootTrust` and
  `RevocationMode = NoCheck`; every certificate of every trust file is added to `CustomTrustStore`.

**LoadCertificates**: Loads the certificates of a trust file, which is either PEM or DER: reads the bytes with
`PdfFile.ReadAllBytes` through the file scope of the context. A file whose text contains a
`-----BEGIN CERTIFICATE-----` line is PEM, and every certificate block of it is imported with
`X509Certificate2Collection.ImportFromPem`, so a bundle contributes all its certificates as trust roots; any other
file is loaded as one DER certificate with `X509CertificateLoader.LoadCertificate`. It throws
`FileNotFoundException` when the file is missing and `InvalidDataException` when the file is not a certificate or a
PEM file holds no decodable certificate.

**WriteSignature**: Writes the block of one signature or timestamp: the one-based number, the field name, and the kind;
the signer (the certificate subject, else the signature name, else `(unknown)`); the time (signing time, CMS signing
time, or timestamp time, else `(not recorded)`); the SubFilter; whether it is intact; whether it is trusted
(`not evaluated` without trust roots); the coverage; the later changes with their permission; the timestamp time and
validity when present; and one line per signature issue as `  Issue: {Message} ({Code})`. `DescribeCoverage` returns
`the whole file`, `revision {n} of {count}`, or `a byte range that does not end at a revision`.

#### Error Handling

`Run` throws `ArgumentNullException` for a null context and propagates `ArgumentException` for
invalid arguments. `PdfFile.ReadAllBytes` and `PdfFile.ReadFailure` produce `InvalidDataException`
when the file cannot be read as a PDF document. `LoadCertificates` throws `FileNotFoundException`
for a missing trust file and `InvalidDataException` for one that is not a certificate or a PEM file without a
decodable certificate. A failed
verdict is not an exception: it is written with `Context.WriteError`, so the report is still
printed. The caller turns exceptions into an `Error:` message and exit code 1.

#### Dependencies

- **ArgumentReader** — parses the options and returns the input path and the trust files.
- **PdfFile** — reads the file, builds the read failure, and formats dates.
- **Context** — receives the report and the verdict.
- **PdfKitSigning** — `PdfSignatureVerifier.Verify`, `PdfVerificationOptions.ChainPolicy`, and the
  result types.
- **System.Security.Cryptography.X509Certificates** — `X509ChainPolicy` with custom root trust,
  `X509Certificate2Collection.ImportFromPem`, and `X509CertificateLoader`.

#### Callers

- **CommandDispatcher** — dispatches the `verify` command to `VerifyCommand.Run`.
