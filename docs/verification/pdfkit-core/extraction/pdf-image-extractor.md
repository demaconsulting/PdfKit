### PdfImageExtractor

#### Verification Approach

The `PdfImageExtractor` unit is verified with unit tests in `Extraction/PdfImageExtractorTests.cs`, and the typed color
space and mask model with unit tests in `Extraction/PdfColorSpaceTests.cs`. Each test opens a
hand-written one-page document from the `ExtractionTestFile` helper with the images, forms, and resources of its case;
image data is compressed with the independent test encoders and JPEG data comes from the `TestJpegBuilder` helper. The
extractor runs with its documented dependencies, the content interpreter, the page, and `PdfStream.Decode`; nothing is
mocked. The extractor's issues are verified by running a page into an extractor with an interpreter whose limits are
set to the case, and cancellation by a token that is cancelled before the call, so no timing is involved.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Drawn image XObjects have their names, object, parameters, placement, bounds in both spaces, location, and data,
  Flate-compressed samples decoding to the samples.
- JPEG data decodes to the JPEG bytes with `DCTDecode` remaining, also behind Flate.
- Inline images have expanded parameters and decoded data; every abbreviated key, color space name, and filter name of
  ISO 32000-2 Tables 91 and 92 reads as its full form; their color space names resolve through the drawing content's
  resources.
- Every image carries the resources of the content stream it came from (the page's, a form's own, or the dictionary an
  undrawn image was listed from).
- Soft masks, color-key and stencil masks, and stencil mask images are reported.
- Images are listed per draw, in forms too, with marked content; undrawn images are listed only when asked.
- The parameters of an image drawn many times, the filter list and an inline image's dictionary included, are read
  once and shared by its draws.
- The /Decode array is returned as stored when it has the right number of finite numbers, the number of color
  components is told for each color space family, and the rendering intent is returned; an unusable /Decode array is
  not returned and is reported once per image dictionary with the page and the object.
- A null page is refused.
- Every image has a typed color space: the device spaces and a pattern with their components, an indexed space with its
  base, highest index, and palette (string, compressed stream, and ICC base), an ICC based space with `/N`, alternate,
  range, and profile bytes, separation and DeviceN spaces with colorants, alternate, and tint function, and the CIE
  spaces with their parameters and defaults; inline abbreviations and resource names are resolved, also nested; a
  damaged, self-referencing, or too deeply nested space is unknown and never throws.
- The soft mask and a stencil mask stream are images of their own (with size, depth, decode array, filters, data, and
  matte), without masks of their own and shared by the draws of an image; color-key ranges are integers, and an unusable
  array is not returned and is reported.
- An image limit of the interpreter is reported as one limit issue that names the option and its value, with the page
  index and the operation; a page within its limits has no issues.
- A content defect found while listing, such as a missing resource, is an issue with the page index and its operation.
- A cancelled token stops listing with `OperationCanceledException`; the same page still lists with a token that is not
  cancelled.

#### Test Scenarios

**PdfImageExtractor_Extract_ImageXObject_PlacementParametersAndData**: a Flate-compressed 2 by 2 RGB image drawn 60 by
40 at (10, 20) is listed with `/Im0`, object 5, size 2 by 2 by 8 bits, `/DeviceRGB`, `FlateDecode`, interpolation, its
placement, bounds (10, 20)–(70, 60), display bounds (10, 732, 60, 40), operation 2, its stored data, and decoded
samples. This scenario is tested by `PdfImageExtractor_Extract_ImageXObject_PlacementParametersAndData`.

**PdfImageExtractor_Decode_JpegImages_JpegBytesLeftEncoded**: a `DCTDecode` image and a `[FlateDecode DCTDecode]` image
both decode to the JPEG bytes with `DCTDecode` remaining. This scenario is tested by
`PdfImageExtractor_Decode_JpegImages_JpegBytesLeftEncoded`.

**PdfImageExtractor_Extract_InlineImage_ExpandedParametersAndData**: an ASCII hex inline image of 2 by 1 RGB samples
drawn 20 by 10 is listed as inline with full keys, `/DeviceRGB`, `ASCIIHexDecode`, bounds (0, 0)–(20, 10), operation 2,
and its six samples. This scenario is tested by `PdfImageExtractor_Extract_InlineImage_ExpandedParametersAndData`.

**PdfImageExtractor_Extract_InlineColorSpaceNames_ResolvedThroughDrawingResources**: `/CS0` resolves to the page's
`Indexed` space on the page and to the form's `CalGray` space inside the form; an undefined `/CS9` has no color space
and keeps its name. This scenario is tested by
`PdfImageExtractor_Extract_InlineColorSpaceNames_ResolvedThroughDrawingResources`.

**PdfImageExtractor_Extract_InlineImage_AllAbbreviationsExpanded**: an inline image written with every Table 91 key, an
Indexed color space whose base is the abbreviated `/CMYK`, and the filter array `[/AHx /Fl]` is listed with exactly the
eleven full keys, size 2 by 1 by 8 bits, family `Indexed` over `DeviceCMYK`, filters `ASCIIHexDecode` and
`FlateDecode`, two decode parameters, no image mask, interpolation, and the untouched `/Intent`. This scenario is
tested by `PdfImageExtractor_Extract_InlineImage_AllAbbreviationsExpanded`.

**PdfImageExtractor_Extract_InlineImageNames_AbbreviationsExpanded**: each color space abbreviation (`G`, `RGB`, `CMYK`)
and each filter abbreviation (`AHx`, `A85`, `LZW`, `Fl`, `RL`, `CCF`, `DCT`) is listed as its full name, in the color
space and in the filter list. This scenario is tested by
`PdfImageExtractor_Extract_InlineImageNames_AbbreviationsExpanded`, one theory case per abbreviation.

**PdfImageExtractor_Extract_Images_ResourcesOfSourceContent**: an inline image and an image XObject drawn by the page,
an inline image drawn by a form with its own resources, an image drawn by a form without resources, and an undrawn image
listed from a drawn form's resources carry, in turn, the page's resources (three images), the form's own resources
(which define the color space name its inline image uses), and the resource dictionary of the form that lists the
undrawn image. This scenario is tested by `PdfImageExtractor_Extract_Images_ResourcesOfSourceContent`.

**PdfImageExtractor_Extract_Masks_Reported**: an image with a soft mask stream and a color-key array, an image with a
stencil mask stream, and a stencil mask image without bits or color space (1 bit, no color space) are reported. This
scenario is tested by `PdfImageExtractor_Extract_Masks_Reported`.

**PdfImageExtractor_Extract_RepeatedAndFormImages_ListedPerDraw**: an image drawn twice on the page (once in `/Figure`
with MCID 3) and once by a form is listed three times, the second with MCID 3 and its translation, the third at path
[5, 1]. This scenario is tested by `PdfImageExtractor_Extract_RepeatedAndFormImages_ListedPerDraw`.

**PdfImageExtractor_Extract_ImageFanOut_ParametersShared** (boundary): a form drawn ten times that draws an XObject
whose `/Filter` names 20 filters and an inline image of 103 parameters ten times each lists 100 XObject draws sharing
one filter list of 20 names (decoding refused) and 100 inline draws sharing ten parameter dictionaries, each 1 by 1 by
1 bit. This scenario is tested by `PdfImageExtractor_Extract_ImageFanOut_ParametersShared`.

**PdfImageExtractor_Extract_UndrawnImages_ListedOnlyWhenAsked** (boundary): with `/Im0` drawn, `/Im1` undrawn, a drawn
form defining `/Im0` and an undrawn `/Im2`, and an undrawn form defining `/Im3`, only `/Im0` is listed by default and
`/Im0`, `/Im1`, `/Im2` when asked, the undrawn ones without placement, bounds, location, or MCID, still decodable. This
scenario is tested by `PdfImageExtractor_Extract_UndrawnImages_ListedOnlyWhenAsked`.

**PdfImageExtractor_Constructor_NullPage_ThrowsArgumentNullException** (error path): a null page is refused by the
constructor and by `Extract`. This scenario is tested by
`PdfImageExtractor_Constructor_NullPage_ThrowsArgumentNullException`.

**PdfImageExtractor_Issues_ImageLimit_ReportedAsLimitReached** (boundary): one image drawn three times and run with an
image limit of 2 lists two images and has one error `LimitReached` issue that names `MaxImages`, the value 2, page 0,
and operation 2; the same page run without the limit lists three images and has no issues. This scenario is tested by
`PdfImageExtractor_Issues_ImageLimit_ReportedAsLimitReached`.

**PdfImageExtractor_Issues_MissingResource_ReportedWithLocation** (error path): an image drawn from a resource the page
does not define lists no image and has one `MissingResource` warning for page 0 at operation 0. This scenario is tested
by `PdfImageExtractor_Issues_MissingResource_ReportedWithLocation`.

**PdfImageExtractor_Issues_FontError_NotReported** (error path): a page that selects a font whose dictionary is damaged
and shows text gives a font error to a recording device but no issue to the image extractor, which reports no font
issues. This scenario is tested by `PdfImageExtractor_Issues_FontError_NotReported`.

**PdfImageExtractor_Extract_PreCancelledToken_Throws** (error path): with a token that is already cancelled, `Extract`
throws `OperationCanceledException`, and with a token that is not cancelled it lists the one image. This scenario is
tested by `PdfImageExtractor_Extract_PreCancelledToken_Throws`.

Hidden image tests are in `Extraction/PdfImageExtractorHiddenTests.cs`, with hand-written pages from the
`OptionalContentTestFile` helper and a one-sample image drawn in the unit square of the current transformation.

**PdfImageExtractor_Extract_VisibleAndUndrawnImages_NotHidden**: a visible image and an undrawn one (listed on request)
have no reasons. This scenario is tested by `PdfImageExtractor_Extract_VisibleAndUndrawnImages_NotHidden`.

**PdfImageExtractor_Extract_OptionalContent_HiddenByEntrySequenceAndForm**: an image whose own `/OC` is the off layer
and an image in an off sequence are hidden by optional content; an image in an on sequence is not. This scenario is
tested by `PdfImageExtractor_Extract_OptionalContent_HiddenByEntrySequenceAndForm`.

**PdfImageExtractor_Extract_PrintContext_LayerThatPrintsIsVisible**: an image in an off layer that prints is hidden for
viewing and visible with the print context in the options. This scenario is tested by
`PdfImageExtractor_Extract_PrintContext_LayerThatPrintsIsVisible`.

**PdfImageExtractor_Extract_ClippedImage_EntirelyOutsideOnly**: an image beyond a clip is clipped out and one that
overlaps it is not. This scenario is tested by `PdfImageExtractor_Extract_ClippedImage_EntirelyOutsideOnly`.

**PdfImageExtractor_Extract_OffCropBoxImage_OutsideOnly**: with a crop box of [0 0 200 200], an image inside and one
straddling the edge are not outside and one beyond is. This scenario is tested by
`PdfImageExtractor_Extract_OffCropBoxImage_OutsideOnly`.

**PdfImageExtractor_Extract_ZeroAlphaAndDegeneratePlacement_Flagged**: an image drawn with fill alpha 0 is transparent,
one flattened to a line is zero-sized, and an opaque one is visible. This scenario is tested by
`PdfImageExtractor_Extract_ZeroAlphaAndDegeneratePlacement_Flagged`.

**PdfImageExtractor_Extract_PartlyClippedAndOffPage_VisibleFraction**: with a crop box of [0 0 200 200], an image fully
inside has a visible fraction of 1, one reaching past two edges 0.25, one half inside a clip 0.5, and one beyond the
crop box 0 (and only that one is hidden). This scenario is tested by
`PdfImageExtractor_Extract_PartlyClippedAndOffPage_VisibleFraction`.

**PdfImageExtractor_Extract_UndrawnImage_VisibleFractionIsOne**: an image the content does not draw has no geometry and
a visible fraction of 1. This scenario is tested by `PdfImageExtractor_Extract_UndrawnImage_VisibleFractionIsOne`.

**PdfImageExtractor_Extract_LaterOpaquePaint_OccludesImage**: of eight images, the one under a later opaque rectangle
and the one under a later opaque image are occluded; those under half a rectangle, under an image with a soft mask,
under a half transparent rectangle, drawn over a rectangle, and the covering images themselves are not; reading the
result a second time gives the same reasons. This scenario is tested by
`PdfImageExtractor_Extract_LaterOpaquePaint_OccludesImage`.

**PdfImageExtractor_Extract_BlendModeArrayCover_OccludesOnlyWhenNormal**: of three images, each under a rectangle
painted with a `/BM` array, the ones under `[/Normal]` and `[/Foo /Normal]` are occluded and the one under
`[/Foo /Multiply]` is not (an array counts as Normal when its first recognized name is). This scenario is tested by
`PdfImageExtractor_Extract_BlendModeArrayCover_OccludesOnlyWhenNormal`.

**PdfImageExtractor_Extract_MoreThanTheTrackedPaints_LaterCoverMissed** (boundary): an image under a rectangle painted
within the first 4,096 paints is occluded; a second image followed by 4,100 small fills and then a covering rectangle
is not, because the cover is past the cap and is missed rather than guessed. This scenario is tested by
`PdfImageExtractor_Extract_MoreThanTheTrackedPaints_LaterCoverMissed`.

**PdfImageExtractor_Extract_PartlyCoveredImage_VisibleFractionTakesOffTheCover**: of seven images, the one with a
rectangle over its left half has the visible fraction 0.5; the one under two overlapping rectangles (100 to 150 and 120
to 170 over 100 to 200) 0.3, the overlap counted once; the one under a later image over its left half 0.5; the covering
image itself, the one under a half transparent rectangle, and the one under a stroked rectangle and an oval 1; and the
one under a rectangle that contains it 0 with the reason `Occluded`; reading the result twice gives the same fractions.
This scenario is tested by `PdfImageExtractor_Extract_PartlyCoveredImage_VisibleFractionTakesOffTheCover`.

**PdfImageExtractor_Extract_CoverOfClippedAndRotatedImages_UsesVisiblePartAndOutline**: an image clipped to its left
half keeps 0.5 under a cover over the clipped away half and has 0.25 under a cover over the left quarter of the image
(half of the visible part); a rotated image keeps 1 under a cover over part of its bounds and has 0 with `Occluded`
under a cover that contains its bounds. This scenario is tested by
`PdfImageExtractor_Extract_CoverOfClippedAndRotatedImages_UsesVisiblePartAndOutline`.

**PdfImageExtractor_Extract_ImageUnderThousandsOfCovers_WorkStaysBounded** (boundary): a large image under 3,000 small
covers is read with at most the constant bound of probes, and its fraction is that of the covers combined (at least one,
at most 64). This scenario is tested by `PdfImageExtractor_Extract_ImageUnderThousandsOfCovers_WorkStaysBounded`.

**PdfImageExtractor_Extract_DecodeIntentAndComponents_TypedValues**: eight images give their decode arrays as stored
(an inverted RGB array, the CMYK array `[1 0 1 0 1 0 1 0]`, a stencil mask's `[1 0]`, real numbers, a DeviceN array, and
the array of an image whose component count is unknown), no array for an indexed image and for JPEG 2000 data without a
color space, the component counts 3, 4, 1, 3, 2, 1 for RGB, CMYK, a stencil mask, an ICC profile with `/N 3`, DeviceN
with two colorants, and an indexed space, null for the JPEG 2000 image and for an ICC profile with `/N 2`, the intent
`Perceptual` for the one image that has it and none for the others, and no issues. This scenario is tested by
`PdfImageExtractor_Extract_DecodeIntentAndComponents_TypedValues`.

**PdfImageExtractor_Issues_InvalidDecode_NullWithImageDefectPerImage** (error path): an RGB image with two decode
values (drawn twice), a gray image whose `/Decode` is a number, an RGB image with a name among its decode values, JPEG
2000 data with three values, and an inline image with four values for one component are all listed with no decode
array, and five `ImageDefect` warnings are recorded, one for each image dictionary (the one drawn twice once), each
with page index 0, the image object (none for the inline image), and a message that names the image and the problem.
This scenario is tested by `PdfImageExtractor_Issues_InvalidDecode_NullWithImageDefectPerImage`.

The typed color space and mask scenarios are in `Extraction/PdfColorSpaceTests.cs`, with hand-written one-page
documents from the `ExtractionTestFile` helper.

**PdfPageImage_ColorSpace_DeviceSpacesAndPattern_FamilyAndComponents**: gray, RGB, and CMYK images give the families
`DeviceGray`, `DeviceRgb`, and `DeviceCmyk` with 1, 3, and 4 components; `/Pattern` and an array of an unknown family
have none (the unknown family keeps its array as the definition); a stencil mask has no color space information; the
information is read once. This scenario is tested by
`PdfPageImage_ColorSpace_DeviceSpacesAndPattern_FamilyAndComponents`.

**PdfPageImage_ColorSpace_Indexed_BaseHighValueAndLookup**: an indexed space over RGB with a string palette, one
with a Flate-compressed palette stream, and one over an ICC based space give their base family, highest index, and
palette bytes. This scenario is tested by `PdfPageImage_ColorSpace_Indexed_BaseHighValueAndLookup`.

**PdfPageImage_ColorSpace_IccBased_ComponentsAlternateRangeAndProfile**: an ICC based space with `/N 3`, an
alternate, a range, and a compressed profile gives those and the decoded profile bytes (a new array for each call); a
profile with only `/N 1` has no alternate and no range. This scenario is tested by
`PdfPageImage_ColorSpace_IccBased_ComponentsAlternateRangeAndProfile`.

**PdfPageImage_ColorSpace_SeparationAndDeviceN_ColorantsAlternateAndTint**: a separation space gives its one
colorant (a name with escaped spaces), `DeviceCMYK` as alternate, and its function dictionary; a DeviceN space gives two
colorants, a calibrated gray alternate, and its function stream. This scenario is tested by
`PdfPageImage_ColorSpace_SeparationAndDeviceN_ColorantsAlternateAndTint`.

**PdfPageImage_ColorSpace_CieBased_ParametersAndDefaults**: a CalGray space with white point, black point, and
gamma, a CalRGB space with only a white point (default black point, gamma, and identity matrix), and a Lab space with a
range give those values, and no members that do not exist for their family. This scenario is tested by
`PdfPageImage_ColorSpace_CieBased_ParametersAndDefaults`.

**PdfPageImage_ColorSpace_InlineImages_AbbreviationsAndResourceNames**: an inline image with `[/I /RGB 1 <…>]` is an
indexed space over RGB, a resource name is resolved to the page's separation space, the same name nested as the base of
an abbreviated indexed space is resolved too, and an undefined name has no information. This scenario is tested by
`PdfPageImage_ColorSpace_InlineImages_AbbreviationsAndResourceNames`.

**PdfPageImage_ColorSpace_DamagedAndCyclicSpaces_UnknownWithoutThrowing** (error path): an indexed space without a
palette and a CalRGB space without a white point are unknown with their definition kept; an indexed space whose base is
itself, one whose base is a resource name that names itself, a chain of 12 indexed spaces, and an ICC based space whose
alternate is the space itself end in an unknown space (the chain after at most 9 levels) without throwing. This
scenario is tested by `PdfPageImage_ColorSpace_DamagedAndCyclicSpaces_UnknownWithoutThrowing`.

**PdfPageImage_SoftMaskImage_OwnParametersAndMatte**: a 4 by 4 RGB image with a soft mask of 2 by 2 samples of 4 bits,
an inverted decode array, a matte, a Flate filter, and a soft mask of its own lists a soft mask image with those
parameters, the mask stream and object, no drawing, decoded samples, no masks of its own, and no matte on the parent;
an image without masks has none. This scenario is tested by `PdfPageImage_SoftMaskImage_OwnParametersAndMatte`.

**PdfPageImage_StencilMaskImageAndColorKeyMask_TypedMasks**: an explicit mask stream is a stencil mask image (1 bit, one
component, its decode array, no color space), also when the stream lacks `/ImageMask`; a color-key array with a damaged
element is not returned, and a usable one is returned as six integers. This scenario is tested by
`PdfPageImage_StencilMaskImageAndColorKeyMask_TypedMasks`.

**PdfPageImage_ColorKeyMask_Unusable_NullWithImageDefect** (error path): color-key arrays with too few ranges, a real
number, and no elements are not returned, and each image has one `ImageDefect` warning that names it, the first with
its object. This scenario is tested by `PdfPageImage_ColorKeyMask_Unusable_NullWithImageDefect`.

**PdfPageImage_Matte_WrongCardinalityOrType_NullWithImageDefect** (error path): a soft mask whose matte has too few
numbers and one whose matte is not an array are not given a matte, each with one `ImageDefect` warning; a matte of the
right size is returned, and an image that is not a soft mask has none. This scenario is tested by
`PdfPageImage_Matte_WrongCardinalityOrType_NullWithImageDefect`.

**PdfPageImage_ColorSpace_ConcurrentFirstReads_ShareOneInstance**: reading the typed color space from many threads
at once returns one instance. This scenario is tested by
`PdfPageImage_ColorSpace_ConcurrentFirstReads_ShareOneInstance`.

**PdfPageImage_SMaskInData_ValuesAndDamage_TypedWithDefaultZero** (error path): images with `/SMaskInData` 1, 2, a
reference to 1.0, no entry, 5, and a string give 1, 2, 1, 0, 0, and 0. This scenario is tested by
`PdfPageImage_SMaskInData_ValuesAndDamage_TypedWithDefaultZero`.

**PdfPageImage_JBIG2Globals_FilterShapes_ResolvedStreamAndDecodedBytes**: a single `JBIG2Decode` filter, a filter array
with a parameter array that has null for the first filter, and a one-item parameter array reached through a reference
all give the globals stream; an image with no parameters, one whose parameters belong to another filter, and one whose
globals entry is not a stream give null and no bytes; the Flate-compressed globals decode to their three bytes, a limit
of two bytes throws `PdfFormatException`, and a negative limit throws `ArgumentOutOfRangeException`. This scenario is
tested by `PdfPageImage_JBIG2Globals_FilterShapes_ResolvedStreamAndDecodedBytes`.

**PdfPageImage_JBIG2GlobalsAndSMaskInData_ConcurrentReads_SameResults**: reading both members and the decoded globals
from 16 parallel calls gives the same values each time. This scenario is tested by
`PdfPageImage_JBIG2GlobalsAndSMaskInData_ConcurrentReads_SameResults`.

**PdfPageImage_TypedMembers_ImageDrawnTwice_SharedMasks**: an image with a soft mask drawn twice lists the same soft
mask image for both draws. This scenario is tested by `PdfPageImage_TypedMembers_ImageDrawnTwice_SharedMasks`.

**PdfPageImage_TintTransform_SeparationDeviceNAndUnloadable_TypedAndShared**: a separation space with an
exponential tint transform and a DeviceN space with a PostScript calculator one give typed functions with the expected
types and input and output counts; concurrent first reads return one instance; both evaluate to the hand-computed
alternate components; a separation space whose function type is unknown gives null. This scenario is tested by
`PdfPageImage_TintTransform_SeparationDeviceNAndUnloadable_TypedAndShared`.

**PdfColorSpace_TryToAlternate_SeparationAndDeviceN_TintTransform**: a 75 % tint of a separation space and a
two-colorant DeviceN sample convert to the expected CMYK and RGB components; a tint beyond the domain clips and a NaN
counts as 0; a short alternate span, an empty sample, a function with two inputs for one colorant, a function with three
outputs for a four-component alternate space, and an unloadable function are all `false` and none throws. This scenario
is tested by `PdfColorSpace_TryToAlternate_SeparationAndDeviceN_TintTransform`.

**PdfColorSpace_TryToAlternate_IndexedIccBasedAndOthers_LookupCopyOrFalse**: an indexed RGB space converts indexes
(rounded, clipped to both ends of the palette) to their entries scaled to 0 to 1, a Lab base scales `L` to 0 to 100 and
`a` and `b` to their range, an index that is NaN, an index whose entry the palette does not hold, and short spans are
`false`; an ICC-based space copies its three components and is `false` for short spans; a device space and a pattern
have no alternate (`AlternateComponentCount` is null, the conversion `false`). This scenario is tested by
`PdfColorSpace_TryToAlternate_IndexedIccBasedAndOthers_LookupCopyOrFalse`.
