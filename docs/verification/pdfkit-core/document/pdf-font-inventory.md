### PdfFontInventory

#### Verification Approach

The `PdfFontInventory` unit is verified with unit tests in `Document/PdfFontInventoryTests.cs`. Each test writes a whole
PDF file in PDF syntax with the `FontInventoryTestFile` helper, which uses the independent `PdfTestFileBuilder`: the
catalog, the page tree, the pages (from object 100), and the objects a test numbers from 10 (font dictionaries,
descriptors, font file streams, form XObjects, patterns, and annotations), so the entry that decides each expected name,
kind, embedding, or page is visible in the test and no PdfKit writer is involved in the structure under test. The font
file streams hold placeholder bytes, because the unit only tests for the presence of the stream and never decodes it.
Expected values are hand-evaluated from the file: the names and the subset tags written, the pages that list each
resource, and the order in which the walk meets the routes to a font (page fonts first, then forms in their order, with
a nested form before the next sibling, then patterns, soft mask groups, and annotation appearances).

Damaged and hostile structures are produced directly: a resource entry that is a number and one that names a missing
object, a `/Font` category that is a number, an unknown font subtype, a descriptor that is a number, a CIDFont subtype
that does not exist, a composite font without a descendant, a form that lists itself and its parent in its own
resources, 3,000 pages that share one inherited resource dictionary, and 50 pages with 50 distinct resource dictionaries
read with a budget of 20 nodes. The one document made with PdfKit (`PdfDocument.Create` and a synthetic embedded font
from `SyntheticFontBuilder`) proves that an unsaved document reports its embedded font as embedded, and that the saved
and reopened copy agrees. A consistency test compares the inventory with `PdfDocumentFont.Load(...).Program` for every
font and with the number of `FontNotEmbedded` issues of `PdfAChecker` on a document whose fonts are all page-reachable.

The subsystem and system scenarios are in the *Document* and *PdfKitCore* verification documents.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A font is classified by its subtype (and, for a composite font, its descendant's), with its name as stored, a subset
  flag from the tag, a standard 14 flag for simple fonts with a standard name or alias, and its object identifier (none
  for a direct dictionary).
- A font is embedded exactly when its descriptor (or its descendant's) has a font file entry that is a stream; a Type 3
  font is embedded; a standard 14 font without a font file is not; `AllEmbedded` is true for no fonts.
- Fonts are found through page resources (also inherited), nested and self-referencing forms, tiling patterns (not
  shading patterns), the fonts and soft mask groups of graphics states, Type 3 resources, and the normal and state
  appearance streams of annotations, each distinct font once, in discovery order.
- The pages of a font are ascending and unique, however many names, forms, or annotations reach it and however many
  pages share the resources.
- Damaged entries are skipped or read as unknown with one font defect each, without throwing; limits report a
  limit-reached issue named after the option and set the truncated flag.
- The inventory is read again on each call; an unsaved created document reports its embedded font as embedded; a
  cancelled token and invalid arguments throw the documented exceptions.
- The inventory agrees with the loaded font's program and with `PdfAChecker` where the scopes overlap.

#### Test Scenarios

**PdfFontInventory_Read_StandardSubsetAndCompositeFonts_Classified**: a page lists Helvetica without a descriptor, a
TrueType font `ABCDEF+OpenSans` whose descriptor has `/FontFile2`, and a Type0 font `ABCDEF+Noto-Identity-H` whose
CIDFontType2 descendant embeds a font file. The inventory lists the three names in resource order, the kinds `Type1`,
`TrueType`, and `Type0CidFontType2`, the embedding `false true true`, the subset flags `false true true`, the standard
14 flags `true false false`, the object identifiers 10, 11, and 12, and the page 0 for each; it is not all embedded and
has no issues and is not truncated. This scenario is tested by
`PdfFontInventory_Read_StandardSubsetAndCompositeFonts_Classified`.

**PdfFontInventory_Read_FontFileEntries_EmbeddedOnlyWithAStream** (boundary): seven cases, each a document with one font
whose descriptor has `/FontFile` (Type1 and MMType1), `/FontFile2` (TrueType), `/FontFile3` (Type1), a `/FontFile2` that
names a missing object, a `/FontFile2` that is a number, or no font file. The first four are embedded and the other
three are not; the kind follows the subtype. This scenario is tested by
`PdfFontInventory_Read_FontFileEntries_EmbeddedOnlyWithAStream`.

**PdfFontInventory_Read_StandardFourteen_AliasesTagsAndEmbeddedStandard**: `Arial,Bold`, a tagged `ABCDEF+Times-Roman`,
and an embedded `Helvetica-Oblique` are standard 14 fonts (the alias and the tag are accepted); a Type0 font and a Type
3 font named Helvetica are not, nor is an ordinary Type 1 font. The embedded Helvetica and the Type 3 font are embedded,
the others are not, and the name of the Type 3 font is empty. This scenario is tested by
`PdfFontInventory_Read_StandardFourteen_AliasesTagsAndEmbeddedStandard`.

**PdfFontInventory_Read_Type3Font_EmbeddedWithItsResourcesFonts**: a Type 3 font whose own resources list Courier gives
two fonts: the Type 3 font (embedded, no name) and Courier (not embedded), so the inventory is not all embedded. This
scenario is tested by `PdfFontInventory_Read_Type3Font_EmbeddedWithItsResourcesFonts`.

**PdfFontInventory_Read_CompositeFonts_DescendantDecidesKindAndEmbedding**: a CIDFontType0 descendant in an array
without a font file is not embedded; a bare-dictionary descendant with `/FontFile3` is embedded and gives its name to
the composite font that has none; a composite font without a descendant and one whose descendant has the subtype
`CIDFontType9` have the kind `Unknown`. Two `FontDefect` issues are reported, one that names the missing descendant and
one that names `CIDFontType9`. This scenario is tested by
`PdfFontInventory_Read_CompositeFonts_DescendantDecidesKindAndEmbedding`.

**PdfFontInventory_Read_SharedFontAcrossPages_ListedOnceWithPageIndexes**: pages 0 and 2 use one font (page 0 under two
names and also through a free text annotation's appearance form), and page 1 uses another. Two fonts are listed, in
discovery order, with the pages `0 2` and `1`. This scenario is tested by
`PdfFontInventory_Read_SharedFontAcrossPages_ListedOnceWithPageIndexes`.

**PdfFontInventory_Read_InheritedDirectFontAndManyPages_OneFontAllPagesAscending** (boundary): 3,000 pages inherit one
resource dictionary from the page tree, which holds a direct font dictionary and a form that uses an indirect font. Two
fonts are listed, each with the pages 0 to 2999 once and ascending; the direct font has no object identifier; the
inventory is not truncated. This scenario is tested by
`PdfFontInventory_Read_InheritedDirectFontAndManyPages_OneFontAllPagesAscending`.

**PdfFontInventory_Read_FormsPatternsGraphicsStatesAndAppearances_AllReached**: a page whose resources have a form that
nests a form (which lists itself and its parent again), a tiling pattern and a shading pattern, a graphics state with a
`/Font` array, a graphics state with a soft mask group, and an annotation with a normal appearance and a state
dictionary (with a state that names a missing object) reaches seven fonts, listed as the graphics state's, the form's,
the nested form's, the pattern's, the soft mask group's, the normal appearance's, and the state appearance's, each with
the page 0, without issues. This scenario is tested by
`PdfFontInventory_Read_FormsPatternsGraphicsStatesAndAppearances_AllReached`.

**PdfFontInventory_Read_NoFontsAndListContract_EmptyAndAllEmbedded**: a page without resources gives an empty inventory
that is all embedded and not truncated; a one-font inventory has the count 1, the indexer, the generic and the
non-generic enumerators, and refuses the index 1 with `ArgumentOutOfRangeException`. This scenario is tested by
`PdfFontInventory_Read_NoFontsAndListContract_EmptyAndAllEmbedded`.

**PdfFontInventory_Read_DamagedEntries_ReportedWithoutThrowing** (error path): a number and a missing object as font
entries, a `/Font` category that is a number, an unknown subtype `Wobbly`, and a descriptor that is a number give the
three fonts that are dictionaries (kinds `Type1`, `Unknown`, `TrueType`; none embedded) and five `FontDefect` warnings
that name `/F1`, `/F2`, the `/Font` entry, `/Wobbly`, and the `/FontDescriptor`; nothing is thrown or truncated. This
scenario is tested by `PdfFontInventory_Read_DamagedEntries_ReportedWithoutThrowing`.

**PdfFontInventory_Read_MaxFonts_TruncatedWithLimitIssue** (boundary): three fonts on two pages with the limit 2 list
the first two with the pages `0 1` and `0`, set the truncated flag, and report one `LimitReached` issue named `MaxFonts`
with the value 2. This scenario is tested by `PdfFontInventory_Read_MaxFonts_TruncatedWithLimitIssue`.

**PdfFontInventory_Read_MaxNodes_TruncatedWithLimitIssue** (boundary): 50 pages with distinct resource dictionaries read
with a budget of 20 nodes list the font with fewer than 50 pages, set the truncated flag, and report one `LimitReached`
issue named `MaxNodes` with the value 20; the default budget lists all 50 pages without truncation. This scenario is
tested by `PdfFontInventory_Read_MaxNodes_TruncatedWithLimitIssue`.

**PdfFontInventory_Read_CancelledToken_ThrowsOperationCanceled** (error path): a token that is already cancelled ends
the read with `OperationCanceledException`. This scenario is tested by
`PdfFontInventory_Read_CancelledToken_ThrowsOperationCanceled`. Cancellation during the walk (every 256 nodes) shares
the poll of the same budget code and is not tested separately, because a deterministic mid-walk cancellation needs a
hook that the unit deliberately does not have.

**PdfFontInventory_Read_InvalidArguments_ThrowDocumentedExceptions** (error path): a null document gives
`ArgumentNullException`, a disposed document `ObjectDisposedException`, and an option of 0 for `MaxFonts` or `MaxNodes`
`ArgumentOutOfRangeException`; the defaults are 10,000 and 1,048,576. This scenario is tested by
`PdfFontInventory_Read_InvalidArguments_ThrowDocumentedExceptions`.

**PdfFontInventory_Read_AfterEdit_NextReadSeesTheEdit**: a font added to a page's resources after a first read is listed
by the second read, while the first snapshot is unchanged. This scenario is tested by
`PdfFontInventory_Read_AfterEdit_NextReadSeesTheEdit`.

**PdfFontInventory_Read_CreatedDocument_EmbeddedFontCompletedBeforeSave**: a created two-page document drawn with a
synthetic embedded font on page 0 and Helvetica on page 1, read before any save, lists the embedded font (a composite
font, embedded, page 0) and Helvetica (not embedded, standard 14, page 1); the saved and reopened copy lists the same
names, kinds, and flags. This scenario is tested by
`PdfFontInventory_Read_CreatedDocument_EmbeddedFontCompletedBeforeSave`.

**PdfFontInventory_Read_AgreesWithLoadedFontsAndPdfAChecker**: five page-reachable fonts (Helvetica, an embedded subset
TrueType font, an embedded and a non-embedded composite font, and a Type 1 font with a descriptor without a font file)
give for every font `IsEmbedded` equal to whether `PdfDocumentFont.Load` finds a program, and three fonts that are not
embedded, as many as the `FontNotEmbedded` issues of `PdfAChecker`. This scenario is tested by
`PdfFontInventory_Read_AgreesWithLoadedFontsAndPdfAChecker`.
