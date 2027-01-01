## veraPDF

### Purpose

veraPDF is the open-source validator for PDF/A (ISO 19005) and PDF/UA (ISO 14289) maintained by the veraPDF
Consortium and the Open Preservation Foundation. It was chosen because it is the reference validator that archives and
accessibility auditors use to certify conformance, so it is the independent check of the PDF/A and PDF/UA output of
PdfKit. `PdfAChecker` and `PdfUaChecker` in PdfKitCore report only the common violations and are not conformance
validators; veraPDF is.

### Features Used

- The Greenfield command-line application (`verapdf`), delivered as the official Docker image `verapdf/cli` (its entry
  point is `verapdf`), run with `--flavour` for the profiles `1a`, `1b`, `2a`, `2b`, `2u`, `3a`, `3b`, `3u`, `4`, `4e`,
  `4f`, and `ua1`,
  and with `--format mrr` for the machine-readable XML report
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
standard font Helvetica, whose font program is not embedded. PdfKit writes PDF/A-3 only, so the PDF/A-4, PDF/A-2 and
PDF/A-1 samples are PDF/A-3 documents that the generator saves, opens again, and gives the identification of the part in
the XMP metadata (`SamplePdfARetargeting`, with the public API only): `pdfa-2b.pdf` and `pdfa-2u.pdf` (the untagged
content without an attachment, because PDF/A-2 allows only PDF/A attachments), `pdfa-2a.pdf` (the tagged content without
the attachment), `pdfa-2b-attachment-pdfa.pdf` (a PDF/A-2b document that has `pdfa-2b.pdf` attached, which PDF/A-2
allows), `pdfa-2b-attachment-pdfa1.pdf` (a PDF/A-2b document that has `pdfa-1b.pdf` attached, which PDF/A-2 also
allows), and four negative controls of PDF/A-2b, each with one construct the part forbids: `pdfa-2b-attachment.pdf` (the
Markdown source attached, which is not PDF/A), `pdfa-2b-javascript.pdf` (an open action that runs JavaScript),
`pdfa-2b-pdf20.pdf` (a header that names PDF 2.0), and `pdfa-2b-action-unknown.pdf` (an open action of a type that ISO
32000 does not define, rule 6.5.1-1). The PDF/A-1 samples are made the same way from documents that PdfKit writes for
PDF 1.4 (version 1.4 before the first save, no review annotation and no image with a soft mask, because both need
transparency), and the retargeting adds a `/CIDSet` that lists every CID to the font descriptor of each CID font, which
PDF/A-1 requires for subset fonts (rule 6.3.5-3) and PdfKit does not write: `pdfa-1b.pdf` (untagged), `pdfa-1a.pdf`
(tagged, without the PDF/UA identification and its extension schema), and the negative controls `pdfa-1a-untagged.pdf`
(an untagged document that claims level A), `pdfa-1b-soft-mask.pdf` (an image with a soft mask), `pdfa-1b-alpha.pdf`
(the blend mode Multiply and the constant alpha 0.5), `pdfa-1b-group.pdf` (a transparency group on a page),
`pdfa-1b-ocg.pdf` (`/OCProperties`), `pdfa-1b-attachment.pdf` (the Markdown source attached), `pdfa-1b-info.pdf` (an
information title that differs from the XMP title), `pdfa-1b-cross-reference-stream.pdf` (saved with a cross-reference
stream), and `pdfa-1b-lzw.pdf` (an image that uses the LZWDecode filter, encoded by the generator with literal codes).
veraPDF 1.30.4 does not report the JPEG 2000 filter or object streams for PDF/A-1 on their own (a file with object
streams is rejected for its cross-reference stream), so those two rules of the PdfKit checker have no sample here; the
tests of the checker cover them. The PDF/A-4 samples are made the same way from documents that PdfKit writes for PDF 2.0
(version 2.0 before the first save); the retargeting adds `pdfaid:rev` 2020 (and `pdfaid:conformance` `E` or `F` for
levels E and F) and removes the information dictionary from the trailer, which PDF/A-4 allows only with `/PieceInfo`
(and then only `/ModDate`): `pdfa-4.pdf`,
`pdfa-4e.pdf`, and `pdfa-4f.pdf` (with the Markdown source attached, which levels E and F allow in any format and which
gives level F the `/EmbeddedFiles` name tree that it needs), `pdfa-4f-empty-tree.pdf` (level F with an empty name tree
and no file, which veraPDF accepts, because rule 6.9-5 asks for the entry only), `pdfa-4-javascript.pdf` (an open action
that runs JavaScript, which PDF/A-4 allows), `pdfa-4-attachment-pdfa.pdf` (a PDF/A-4 document that has `pdfa-4.pdf`
attached, which the base level allows), and the negative controls `pdfa-4-info.pdf` (the information dictionary kept,
rules 6.1.3-4 and 6.1.3-5), `pdfa-4-rev-missing.pdf` (no `pdfaid:rev`, rule 6.7.3-5), `pdfa-4-header-17.pdf` (a header
that names PDF 1.7, rule 6.1.2-1), `pdfa-4-attachment.pdf` (the Markdown source attached to the base level, rule 6.9-3),
`pdfa-4f-attachment-missing.pdf` (level F without an `/EmbeddedFiles` entry, rule 6.9-5), `pdfa-4f-associated-only.pdf`
(level F whose only file is an associated file, rule 6.9-5), `pdfa-4f-uf-null.pdf` (a file specification with `/UF`
null, rule 6.9-2), `pdfa-4-action-unknown.pdf` (an open action of the type `Bogus`, rule 6.6.1-1), and
`pdfa-4-additional-actions.pdf` (a page action with the key `O`, rule 6.6.3-1). The paint samples are the untagged
content with what only `PdfContentBuilder` paints beyond flat colors, so that veraPDF validates the structure the
builder writes: `pdfa-3b-paint.pdf` and `pdfa-2b-paint.pdf` (luminosity and alpha soft masks, one with a DeviceRGB group
over a white backdrop, and a cleared mask, and axial and radial gradients in DeviceRGB and DeviceGray as painted
shadings, as fill and stroke colors, and with stop opacity, which is a soft mask, and tiling patterns (a hatch as fill
and stroke color and dots with a gradient in the cell, in every paint sample: PDF/A-1 allows them); they need no
`/Group` on the page, because the document has the sRGB output intent), `pdfa-1b-paint.pdf` (the opaque gradients, the
patterns, and the cleared mask, the one soft mask entry that PDF/A-1 allows), and the negative control
`pdfa-1b-paint-soft-mask.pdf` (the same masks in a PDF/A-1b document, rule 6.4-1: a graphics state with a soft mask
other than `/None`). The tagged sample `pdfa-3a-ua1.pdf` (and its PDF/A-1a variant) has a gradient banner in an
artifact, a figure that is filled with a gradient, and a figure that is hatched with a tiling pattern. A gradient in
DeviceCMYK fails rule 6.2.4.3 in a document whose output intent is RGB, like any CMYK color, so it is only in the
negative control `pdfa-3b-paint-cmyk-shading.pdf` (a PDF/A-3b document with the sRGB output intent and a DeviceCMYK
axial gradient painted with `sh` and used as a fill color: rule 6.2.4.3 test 3 is the only rule that fails, and the
checker reports one `DeviceColorSpace` issue). The properties samples `pdfa-3b-properties.pdf`,
`pdfa-2b-properties.pdf`, and `pdfa-1b-properties.pdf` have a custom information entry and custom XMP properties in two
namespaces, written with `SetXmpProperty` before PDF/A is enabled, each declared in an extension schema description; the
negative control `pdfa-3b-undeclared-property.pdf` has an XMP property in a namespace that no extension schema describes
(rule 6.6.2.3.1, reported by the checker as `MissingExtensionSchema`). veraPDF validates `pdfa-3a-ua1.pdf` with the
profiles `3a` and `ua1`, `pdfa-3b.pdf` with `3b`, `pdfa-3u.pdf` with `3u`, `pdfa-3b-broken.pdf` with `3b`,
`pdfa-3b-paint.pdf` and `pdfa-3b-paint-cmyk-shading.pdf` with `3b`, `pdfa-3b-properties.pdf` and
`pdfa-3b-undeclared-property.pdf` with `3b`, `pdfa-2b-properties.pdf` with `2b`, `pdfa-1b-properties.pdf` with `1b`, the
PDF/A-2 samples that must be compliant with `2b`, `2u`, `2a`, `2b`, and `2b` and `pdfa-2b-paint.pdf` with `2b`, the
PDF/A-2b negative controls with `2b`, `pdfa-1b.pdf`, `pdfa-1b-paint.pdf`, and `pdfa-1a.pdf` with `1b`, `1b`, and `1a`,
the PDF/A-1 negative controls with `1a` (the untagged one) and `1b`, the PDF/A-4 samples with `4`, `4e`, and `4f` (the
`pdfa-4f-*` samples with `4f`, the others with `4`), and writes the XML reports `artifacts/verapdf/*.xml`. The checker
verdicts on the same samples are tested in the unit and system tests of PdfKitCore (see the verification), so the
checker and veraPDF are compared on each sample. The exit code of veraPDF for a file that is not compliant is not an
error of the step; the step fails only when veraPDF produces no validation report.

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
