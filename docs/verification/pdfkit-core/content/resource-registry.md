### ResourceRegistry

#### Verification Approach

The `ResourceRegistry` unit is verified with unit tests in `Content/ResourceRegistryTests.cs`. `ResourceRegistry` works
on in-memory dictionaries with the `TestObjectResolver` double for indirect category dictionaries;
`DocumentResourceCache` adds its objects through a `TestImageCollector` (or a failing callback) standing in for a
document. The standard fonts, images, and `PdfExtGState` are documented dependencies used as they are; font completion
is observed through a test double font whose resource logs each completion and replaces its object.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- New names are numbered per prefix from 1, skip names already used, and reuse the name of a known reference, also
  across registries over the same dictionary.
- Indirect category dictionaries are edited in place, missing ones created, and damaged ones replaced.
- The cache adds each font and image instance and each distinct state once; equal-valued images are separate
  instances; a failed add propagates and is not cached.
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
