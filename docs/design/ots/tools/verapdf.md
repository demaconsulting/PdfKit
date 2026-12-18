## veraPDF

### Purpose

veraPDF is the open-source validator for PDF/A (ISO 19005) and PDF/UA (ISO 14289) maintained by the veraPDF
Consortium and the Open Preservation Foundation. It was chosen because it is the reference validator that archives and
accessibility auditors use to certify conformance, so it is the independent check of the PDF/A and PDF/UA output of
PdfKit. `PdfAChecker` and `PdfUaChecker` in PdfKitCore report only the common violations and are not conformance
validators; veraPDF is.

### Features Used

- The Greenfield command-line application (`verapdf`), delivered as the official Docker image `verapdf/cli` (its entry
  point is `verapdf`), run with `--flavour` for the profiles `2a`, `2b`, `2u`, `3a`, `3b`, `3u`, and `ua1`, and with
  `--format mrr` for the machine-readable XML report
- The report attributes `profileName`, `isCompliant`, `failedRules`, `failedChecks`, and `failedToParse`, and the
  `clause` of a failed rule

### Integration Pattern

veraPDF runs as a Docker image, so it is limited to the Ubuntu leg of the Build job in
`.github/workflows/build.yaml`. The image is the official `verapdf/cli` image that the veraPDF organization publishes
from <https://github.com/veraPDF/veraPDF-apps> and builds from the same release installer as the native application.
It is pinned by version and digest in `.github/verapdf/Dockerfile`, which contains only
`FROM verapdf/cli:v1.30.4@sha256:...`. The digest is the integrity check of the image content, in place of a checksum
of an installer download. The leg runs `docker build --tag pdfkit-verapdf .github/verapdf`, which only resolves the
pinned digest and tags the image, and then runs `docker run --rm pdfkit-verapdf` with the arguments of the
command-line application. Dependabot (`docker` ecosystem for `/.github/verapdf` in `.github/dependabot.yml`) proposes
updates to the version and also refreshes the digest of the same version when veraPDF rebuilds the image; a pull
request runs the validation before it is merged. Do not extend the Dockerfile.

After the build and the tests, the leg runs the sample generator `tools/DemaConsulting.PdfKit.Samples`, which uses the
public API of PdfKitCore only, the way a consumer such as PrintMark does. It writes these documents: `pdfa-3a-ua1.pdf`
(tagged, with headings, paragraphs, a table with header cells, figures with an alternate description, a list, a link to
a named destination, review annotations, an outline, page labels, a TrueType and a CFF font subset, JPEG, PNG, and pixel
images, and the Markdown source as an associated file), `pdfa-3b.pdf` and `pdfa-3u.pdf` (untagged, with the same kinds
of fonts, images, annotations, and attachment), and `pdfa-3b-broken.pdf`, a negative control that shows text in the
standard font Helvetica, whose font program is not embedded. PdfKit writes PDF/A-3 only, so the PDF/A-2 samples are
PDF/A-3 documents that the generator saves, opens again, and gives the identification of PDF/A-2 in the XMP metadata
(`SamplePdfARetargeting`, with the public API only): `pdfa-2b.pdf` and `pdfa-2u.pdf` (the untagged content without an
attachment, because PDF/A-2 allows only PDF/A attachments), `pdfa-2a.pdf` (the tagged content without the attachment),
`pdfa-2b-attachment-pdfa.pdf` (a PDF/A-2b document that has `pdfa-2b.pdf` attached, which PDF/A-2 allows), and three
negative controls of PDF/A-2b, each with one construct the part forbids: `pdfa-2b-attachment.pdf` (the Markdown source
attached, which is not PDF/A), `pdfa-2b-javascript.pdf` (an open action that runs JavaScript), and `pdfa-2b-pdf20.pdf`
(a header that names PDF 2.0). veraPDF validates `pdfa-3a-ua1.pdf` with the profiles `3a` and `ua1`, `pdfa-3b.pdf` with
`3b`, `pdfa-3u.pdf` with `3u`, `pdfa-3b-broken.pdf` with `3b`, the four PDF/A-2 samples that must be compliant with
`2b`, `2u`, `2a`, and `2b`, the three PDF/A-2b negative controls with `2b`, and writes the XML reports
`artifacts/verapdf/*.xml`. The checker verdicts on the same samples are tested in the unit and system tests of
PdfKitCore (see the verification), so the checker and veraPDF are compared on each sample. The exit code of veraPDF for
a file that is not compliant is not an error of the step; the step fails only when veraPDF produces no validation
report.

veraPDF has no self-validation. The build then runs
`dotnet fileassert --results artifacts/fileassert-verapdf-{os}.trx verapdf`, which applies the tests tagged `verapdf`
of `.fileassert.yaml` to the reports and stores the results as OTS evidence. The version of veraPDF is captured with
VersionMark (`verapdf` in `.versionmark.yaml`, from `docker run --rm pdfkit-verapdf --version`) and appears in the
build notes.

To run the validation on a development machine, write the samples with
`dotnet run --project tools/DemaConsulting.PdfKit.Samples --configuration Release -- artifacts/verapdf-samples`,
then either build the pinned image with `docker build --tag pdfkit-verapdf .github/verapdf` and run each profile as
`docker run --rm --volume "$PWD/artifacts/verapdf-samples:/data:ro" pdfkit-verapdf --flavour 3a --format mrr /data/pdfa-3a-ua1.pdf > artifacts/verapdf/verapdf-3a.xml`,
or install veraPDF natively (<https://docs.verapdf.org/install/>) and pass the host paths instead, as in
`verapdf --flavour 3a --format mrr artifacts/verapdf-samples/pdfa-3a-ua1.pdf > artifacts/verapdf/verapdf-3a.xml`.
Run the other reports the same way (see the workflow or CONTRIBUTING.md for the names), then
`dotnet fileassert verapdf`.
