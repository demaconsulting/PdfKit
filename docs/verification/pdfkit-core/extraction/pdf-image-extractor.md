### PdfImageExtractor

#### Verification Approach

The `PdfImageExtractor` unit is verified with unit tests in `Extraction/PdfImageExtractorTests.cs`. Each test opens a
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
