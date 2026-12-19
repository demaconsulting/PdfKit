### PdfAProfile

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfAProfile` unit describes each PDF/A conformance level as data, so that `PdfAChecker` has one rule set and a part
of PDF/A is a row of values, not a copy of the checker. A profile says what the level requires (tags, Unicode, a
language), which limits the shared rules apply (the header version range, the highest ICC major version of the output
intent), which constructs it forbids or allows (actions, annotation types, additional actions of the catalog and of
pages), and what it asks of embedded files (the file names, a media type, a relationship, an association, and whether an
attachment must be a PDF/A file of certain parts). The unit also maps the identification that the XMP metadata claims to
a profile. It is internal to the Core library; the only public trace is `PdfAIdentification.TryGetConformance`, which
reports whether a claim is a valid level and which one. Every member of `PdfAConformance` has a profile; a part with no
profile (a claim of PDF/A-5 or more) is reported as not checked instead of applying rules that were never defined.
Adding the rules of another part means adding its profile data and, where the part brings a new kind of rule, one
member and its check.

Source file (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfAProfile.cs` (the profile record, the table, and the claim
resolution).

#### Data Model

- **PdfAProfile** (internal sealed record, immutable): `Level`, `Part`, `Letter` (`A`, `B`, `U`, `E`, `F`, or null for
  the base level of PDF/A-4), `PartName` (`PDF/A-2`) and `Name` (`PDF/A-2b`) for messages,
  `RequiresTags`, `RequiresUnicode`, `RequiresLanguage`, `MinHeaderVersion`, `MaxHeaderVersion`, `HeaderVersionText`,
  `MaxIccMajorVersion`, `RequiresExtensionSchemas`, `RequiresInfoXmpEquivalence`, `ForbidsCatalogAdditionalActions`,
  `ForbidsPageAdditionalActions`, `AllowedAdditionalActionKeys` (null: no limit on the keys),
  `RestrictsInformationDictionary`, `RequiresEmbeddedFile`, `ForbidsFormFieldActions`, `ForbidsTransparency`,
  `ForbidsCrossReferenceStreams`,
  `ForbidsObjectStreams`, `ForbidsJpx`, `ForbidsOptionalContent`, `ForbidsEmbeddedFiles`, `AllowedActions` (the
  allow-list of action types, as in veraPDF), `ActionClause` (the clause of that list, such as `ISO 19005-2, 6.5.1`, for
  messages), `KnownActions` (static: the action types ISO 32000 defines, to tell a forbidden type from an unknown one),
  `AllowedAnnotations`, `RequiresFileSpecificationNames`,
  `RequiresMediaType`, `RequiresRelationship`, `RequiresAssociation`, `AttachmentParts` (null: an attachment may be
  of any format), `DeviceColorClause` (the clause of the device color rule, such as `ISO 19005-2, 6.2.4.3`; PDF/A-1 has
  6.2.3.3, for messages), and `DeviceColorsUsePageContext` (PDF/A-4: the output intent and the blending space of the
  page take part in the device color rule).
- **PdfAClaimResolution** (internal record struct): the profile of a claim (the base level of the part for an invalid
  claim, null for a part outside 1 to 4) and the problem with the claim.
- The table: one profile per `PdfAConformance` member, built once at type initialization. The supported parts share the
  values that `Supported` sets (extension schemas, additional actions of the catalog and pages, the allowed actions, the
  annotation allow-list, `/F` and `/UF`, header 1.0 to 1.7, ICC version 4) and differ in what a part changes: PDF/A-2
  needs no language, no media type, relationship, or association, and allows PDF/A-1 and PDF/A-2 attachments only;
  PDF/A-3 needs a language for level A and associated files of any format; PDF/A-1 (the `Part1` factory) needs no
  language, Unicode for level A only, ICC version 2, the Info and XMP equivalence, no additional actions of the catalog
  and of form fields but allows them for pages, forbids the content that PDF 1.4 does not have (transparency,
  cross-reference streams, object streams, JPEG 2000, optional content, and embedded files, so it needs no file
  specification rules), and has its own action and annotation lists (the six allowed action types `GoTo`, `GoToR`,
  `Thread`, `URI`, `Named`, and `SubmitForm`, which are those of the other parts without `GoToE`; the annotation types
  of PDF 1.4 without `FileAttachment`, sound, and movie). Its header range stays 1.0 to 1.7: "based on PDF 1.4" states
  which features the part allows (the rules above) and is not a rule about the header, because ISO 19005-1, 6.1.2 asks
  for the form `%PDF-1.n` and veraPDF 6.1.2-1 only for `%PDF-n.m` (veraPDF accepts PDF/A-1b files with `%PDF-1.0`,
  `%PDF-1.3`, `%PDF-1.5`, and `%PDF-1.7`). PDF/A-4 (the `Part4` factory, with the base level, E, and F) has the header
  `%PDF-2.n` (2.0 to 2.9), no extension schemas, no language, tags, or Unicode, the restricted information dictionary
  (`/Info` only with `/PieceInfo`, only `/ModDate`), additional actions of the catalog, pages, and annotations with the
  keys E, X, D, U, Fo, and Bl only, the allowed actions of PDF/A-2 and PDF/A-3 with `JavaScript`, `RichMediaExecute`,
  and `GoToDp` (level E also with `SetOCGState` and `GoTo3DView`; clause `ISO 19005-4, 6.6.1`), the annotation list of
  PDF/A-2 and PDF/A-3 without `FileAttachment` and with `Projection` (level E adds `3D` and `RichMedia`, level F adds
  `FileAttachment`), file specification names, a media type, and a relationship but no association for attachments,
  attachments of PDF/A-1, PDF/A-2, and PDF/A-4 only in the base level (any format in levels E and F), and, in level F,
  an `/EmbeddedFiles` entry in the name dictionary (`RequiresEmbeddedFile`, veraPDF 6.9-5; the name tree may be empty).

#### Key Methods

**For(level)**: gets the profile of a level; `ArgumentOutOfRangeException` for an undefined value. **All()**: the
profiles in the order of the enumeration.

**Resolve(claim)**: finds the profiles of the claimed part; none means a part outside 1 to 4 (null profile, no problem).
Otherwise the profile whose letter equals the claimed conformance (compared as written, in upper case) is the level;
when none does, the result is the base level of the part (letter B, or none for part 4) and the problem "The XMP
metadata states the conformance 'x'; PDF/A-3 allows A, B, U."; part 4 also needs `pdfaid:rev` 2020 and gives the problem
"The XMP metadata states pdfaid:rev 2017; PDF/A-4 needs pdfaid:rev 2020." otherwise.

**IsSatisfiedBy(claim)**: the claim must resolve without a problem and be of the same part; in parts 1 to 3 the claimed
letter must be at least as strong as the level's (A satisfies U satisfies B), and in part 4 the level must be the same.

**PdfAIdentification.TryGetConformance** (unit `PdfXmpInfo`): `true` and the level when `Resolve` gives a profile
without a problem.

#### Error Handling

`For` throws `ArgumentOutOfRangeException` for an undefined level, and `Resolve` and `IsSatisfiedBy` throw
`ArgumentNullException` for a null claim. A claim never throws: it resolves to a profile, to a profile with a problem,
or to nothing. The unit is immutable and thread-safe.

#### Dependencies

- **Document subsystem** — `PdfAConformance` (the level enumeration of the `PdfAOutput` unit) and `PdfAIdentification`
  (the claim, of the `PdfXmpInfo` unit). It is used by `PdfAChecker`, `PdfAObjectScan`, and `PdfADeviceColors`.
