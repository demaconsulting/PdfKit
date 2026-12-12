## CjkCMapData

### Verification Approach

`CjkCMapData` is verified with unit tests in `CjkCMapDataTests.cs`. The tests read the unit's embedded data through its
public methods and compare it with the imported Adobe files and the recorded SHA-256 checksums in the repository, so the
tests prove the data served is the data imported; the parse test hands every CMap to the PdfKitCore registry and CMap
parser, documented dependencies used for real. Nothing is mocked.

### Test Environment

N/A - standard test environment; the tests read `src/DemaConsulting.PdfKit.CJK/thirdparty` from the repository.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The names are the 59 predefined CMaps and the five CID to Unicode maps, sorted, and nothing else.
- Every file served equals its imported file and its recorded checksum; the checksum list covers exactly the imported
  files and licenses.
- Unknown, empty, path-like, and differently cased names give nothing; a null name is refused.
- Every CMap parses without a warning with the mappings of its kind, the vertical ones in the vertical writing mode.

### Test Scenarios

**CjkCMapData_GetNames_ListsEveryCMapAndNothingElse**: the names equal the sorted union of the PDF-listed predefined
CMaps (including the ones they use) and the five collection maps, each is contained, and `LICENSE` and `Identity-H` are
not. This scenario is tested by `CjkCMapData_GetNames_ListsEveryCMapAndNothingElse`.

**CjkCMapData_ReadBytes_EveryCMap_RoundTripsSourceFileAndChecksum**: for each of the 64 names the bytes read equal the
file of that name below `thirdparty` and their SHA-256 equals the checksum recorded for the file. This scenario is
tested by `CjkCMapData_ReadBytes_EveryCMap_RoundTripsSourceFileAndChecksum`.

**CjkCMapData_Checksums_CoverImportedFiles**: the files of the folder except the README and the checksum list are
exactly the files listed in `SHA256SUMS` (the 64 CMaps and the two license files), and each recorded checksum matches
the file. This scenario is tested by `CjkCMapData_Checksums_CoverImportedFiles`.

**CjkCMapData_ReadBytes_UnknownOrNullName_ReturnsNullOrThrows** (boundary, error path): `UniJIS2004-UTF16-H`, an empty
name, `../thirdparty/H`, and a lower-case spelling of a carried name give null, and a null name is refused. This
scenario is tested by `CjkCMapData_ReadBytes_UnknownOrNullName_ReturnsNullOrThrows`.

**CjkCMapData_ReadBytes_EveryCMap_ParsesWithoutWarnings**: after registering the package, every name is available from
the registry with no warning, the collection maps have Unicode mappings, and each encoding CMap has codespace ranges and
CID mappings and is vertical exactly when its name ends in `-V` (or is `V`). This scenario is tested by
`CjkCMapData_ReadBytes_EveryCMap_ParsesWithoutWarnings`.
