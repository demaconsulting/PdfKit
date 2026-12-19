### ResourceRegistry

#### Verification Approach

The `ResourceRegistry` unit is verified with unit tests in `Content/ResourceRegistryTests.cs`. `ResourceRegistry` works
on in-memory dictionaries with the `TestObjectResolver` double for indirect category dictionaries;
`DocumentResourceCache` adds its objects through a `TestImageCollector` (or a failing callback) standing in for a
document. The standard fonts, images, `PdfExtGState`, `PdfSoftMaskDefinition`, `PdfShading`, `PdfTilingPattern`, and
`PdfContentBuilder` (which draws a mask group and a pattern cell) are documented dependencies used as they are; font
completion is observed through a test
double font whose resource logs each completion and replaces its object.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- New names are numbered per prefix from 1, skip names already used, and reuse the name of a known reference, also
  across registries over the same dictionary.
- Indirect category dictionaries are edited in place, missing ones created, and damaged ones replaced.
- The cache adds each font and image instance and each distinct state once; equal-valued images are separate
  instances; a failed add propagates and is not cached.
- The cache draws the group of a soft mask once per document and mask instance, before the graphics state that refers
  to it, on a stream target with resources of its own; a failed callback leaves nothing behind: every object and cache
  entry the callback added is discarded (nested callbacks included), a retry draws again, and what was added before
  the call stays.
- Pattern and shading names use the prefixes `P` and `Sh` in their own categories.
- The cache adds a shading once per instance and a shading pattern once per shading instance and matrix, patterns of
  different matrices sharing the shading object.
- The cache draws the cell of a tiling pattern once per document and pattern instance, adds one stream per instance and
  matrix that shares the drawn cell, and refuses a cell that uses its own pattern.
- Completing the fonts completes each cached font resource once, in first-use order, through the given callback.
- Invalid arguments are refused.

#### Test Scenarios

**ResourceRegistry_GetName_NewAndRepeatedReferences_NumbersAndReuses**: two fonts (one twice), an image, and a form get
`/F1`, `/F2`, `/F1`, `/Im1`, and `/Fm1` in new direct category dictionaries. This scenario is tested by
`ResourceRegistry_GetName_NewAndRepeatedReferences_NumbersAndReuses`.

**ResourceRegistry_GetName_ExistingNames_AvoidsCollisionsAndReusesNames** (boundary): with an indirect `/Font` holding
`/F1` (object 9) and `/F3`, object 9 keeps `/F1` and two new fonts get `/F2` and `/F4` in the same indirect dictionary.
This scenario is tested by `ResourceRegistry_GetName_ExistingNames_AvoidsCollisionsAndReusesNames`.

**ResourceRegistry_GetName_DamagedCategory_Replaced**: an `/ExtGState` entry that is a number is replaced by a
dictionary holding `/GS1`. This scenario is tested by `ResourceRegistry_GetName_DamagedCategory_Replaced`.

**ResourceRegistry_GetName_SecondRegistrySameDictionary_ReusesNames**: a second registry over the same dictionary
returns `/F1` for the font the first registered and `/F2` for a new one. This scenario is tested by
`ResourceRegistry_GetName_SecondRegistrySameDictionary_ReusesNames`.

**ResourceRegistry_InvalidArguments_Throw** (error path): null dictionaries, resolvers, categories, and references,
and an empty prefix are refused. This scenario is tested by `ResourceRegistry_InvalidArguments_Throw`.

**DocumentResourceCache_Get_RepeatedResources_AddedOnce**: asking twice for Times-Bold, an image, and an equal state
adds three objects, the font dictionary naming `/Times-Bold`. This scenario is tested by
`DocumentResourceCache_Get_RepeatedResources_AddedOnce`.

**DocumentResourceCache_Get_DistinctImagesAndNulls_SeparateObjectsOrThrow**: two image instances with equal pixels get
separate objects, and null arguments are refused. This scenario is tested by
`DocumentResourceCache_Get_DistinctImagesAndNulls_SeparateObjectsOrThrow`.

**DocumentResourceCache_GetFont_AddFails_PropagatesAndRetries** (error path): an `ObjectDisposedException` from the
callback propagates, and a later call adds the font once. This scenario is tested by
`DocumentResourceCache_GetFont_AddFails_PropagatesAndRetries`.

**DocumentResourceCache_CompleteFonts_CachedFonts_EachCompletedOnceInOrder**: two completing fonts (one used twice) and
Helvetica are cached; completing logs the two completing fonts once each in first-use order, their objects are
replaced through the callback, Helvetica's dictionary is untouched, and a null callback is rejected. This scenario is
tested by `DocumentResourceCache_CompleteFonts_CachedFonts_EachCompletedOnceInOrder`.

**ResourceRegistry_GetName_PatternAndShadingCategories_UsePAndShPrefixes**: resources that already hold `/P1` in
`/Pattern` and `/Sh2` in `/Shading` keep those names for their references, new references get `/P2` and `/Sh1`, and the
two categories are separate dictionaries. This scenario is tested by
`ResourceRegistry_GetName_PatternAndShadingCategories_UsePAndShPrefixes`.

**DocumentResourceCache_GetSoftMaskGroup_RepeatedMask_DrawnOnce**: asking twice for the group of one mask instance
draws it once and returns the same reference, another instance gets its own form, and the clearing mask and null are
refused. This scenario is tested by `DocumentResourceCache_GetSoftMaskGroup_RepeatedMask_DrawnOnce`.

**DocumentResourceCache_GetGraphicsState_SoftMask_GroupAddedFirstAndStateShared** (error path): a state with a mask
adds the group form before the state, equal states share one object, and a callback that fails leaves no object and no
cache entry, so that a later call with the callback working adds the group and the state. This scenario is tested by
`DocumentResourceCache_GetGraphicsState_SoftMask_GroupAddedFirstAndStateShared`.

**DocumentResourceCache_GetTilingPattern_CallbackDrawsThenThrows_RollsBackObjectsAndEntries** (error path): a cell that
draws a font, an image, a shading, a shading pattern, a nested tiling pattern, and a nested soft mask and then throws
leaves no live object (every added object is discarded, numbers stay used), the font is not completed, and a retry with
a callback that works adds everything again with new numbers. This scenario is tested by
`DocumentResourceCache_GetTilingPattern_CallbackDrawsThenThrows_RollsBackObjectsAndEntries`.

**DocumentResourceCache_GetSoftMaskGroup_CallbackDrawsThenThrows_RollsBackObjectsAndEntries** (error path): the same for
the group of a soft mask, whose callback is called again by the retry. This scenario is tested by
`DocumentResourceCache_GetSoftMaskGroup_CallbackDrawsThenThrows_RollsBackObjectsAndEntries`.

**DocumentResourceCache_GetTilingPattern_InnerFailureCaughtByOuterCallback_OnlyInnerRolledBack** (error path): an inner
pattern that fails after it drew an image, caught by the outer callback, loses its image only; the outer images and
stream stay. This scenario is tested by
`DocumentResourceCache_GetTilingPattern_InnerFailureCaughtByOuterCallback_OnlyInnerRolledBack`.

**DocumentResourceCache_GetTilingPattern_OuterFailureAfterInnerSuccess_RollsBackInner** (error path): an outer callback
that fails after an inner pattern succeeded rolls back the inner image and stream too, and the inner pattern is drawn
again by a later use. This scenario is tested by
`DocumentResourceCache_GetTilingPattern_OuterFailureAfterInnerSuccess_RollsBackInner`.

**DocumentResourceCache_GetTilingPattern_ObjectsAddedBeforeTheCall_AreKept** (boundary): an image and a font that were
cached before a failed callback stay live and cached; only the image the callback added is discarded. This scenario is
tested by `DocumentResourceCache_GetTilingPattern_ObjectsAddedBeforeTheCall_AreKept`.

**DocumentResourceCache_GetTilingPattern_CycleRefusal_LeavesNothing** (error path): a cell that draws an image and then
uses its own pattern is refused with `InvalidOperationException` and leaves no live object. This scenario is tested by
`DocumentResourceCache_GetTilingPattern_CycleRefusal_LeavesNothing`.

**DocumentResourceCache_GetTilingPattern_DiscardMissing_RollsBackEntriesOnly** (boundary): a cache without a discard
callback rolls back the cache entries only: the failed attempt's image stays in the collector and the retry adds it
again. This scenario is tested by `DocumentResourceCache_GetTilingPattern_DiscardMissing_RollsBackEntriesOnly`.

**DocumentResourceCache_GetTilingPattern_DocumentDisposedInCallback_OriginalExceptionPropagates** (error path): an
`ObjectDisposedException` from the add callback in the middle of a cell propagates unchanged after the two objects that
were added are discarded. This scenario is tested by
`DocumentResourceCache_GetTilingPattern_DocumentDisposedInCallback_OriginalExceptionPropagates`.

**ResourceRegistry_StreamContentTarget_FinishedContent_HandedToStoreWithOwnResources**: two stream targets, one that
registers a font and one that registers nothing, each hand their content and their own resource dictionary (the second
empty) to the delegate once; the owner is the target itself; null arguments are refused. This scenario is tested by
`ResourceRegistry_StreamContentTarget_FinishedContent_HandedToStoreWithOwnResources`.

**DocumentResourceCache_GetShadingAndPattern_RepeatedUse_ReferencesShared**: asking twice for one shading returns one
reference and an equal shading created separately gets another; a pattern of the identity matrix (also written as an
equal matrix) is one object, a pattern of another matrix and one of the other shading are others, and five objects are
added in all (two shadings and three patterns); null shadings are refused. This scenario is tested by
`DocumentResourceCache_GetShadingAndPattern_RepeatedUse_ReferencesShared`.

**DocumentResourceCache_GetTilingPattern_RepeatedUse_ReferencesShared**: asking for one pattern with the identity matrix
(also written as an equal matrix) returns one reference, another matrix and an equal pattern created separately return
others, the cell of each pattern instance is drawn once (two calls in all), three streams are added, and a null pattern
is refused. This scenario is tested by `DocumentResourceCache_GetTilingPattern_RepeatedUse_ReferencesShared`.
