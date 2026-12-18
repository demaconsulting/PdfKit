### MetadataCommand

#### Verification Approach

`MetadataCommand` is verified with unit tests defined in `MetadataCommandTests.cs`. The tests call
`MetadataCommand.Run` through the shared test support helpers, which run the command with a `Context`
that logs to a file and return the output text and exit code. The input PDF files are generated with
PdfKit by `CommandTestSupport` and written to a unique temporary folder that each test deletes
afterward; no fixture files are used. XMP packets are written to XML files in that folder. Tests
assert on the printed text, the document information of the written output, the XMP file written by
`--xmp-out`, and the thrown exception. `ParseAssignment` is tested directly.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Without a modification the command prints the document information and whether XMP metadata
  exists.
- `--remove` and `--set` change standard entries (case-insensitively), ISO 8601 dates, the `Trapped` state, and custom
  entries in a new file and leave the input unchanged.
- A modification without `--output`, `--output` without a modification, an invalid assignment, an
  invalid date, and an invalid `Trapped` value each cause `ArgumentException`, and no output is written.
- XMP metadata from an XML file is stored with `--xmp` and read back with `--xmp-out`; writing the XMP
  of a document without XMP causes `InvalidOperationException`.

#### Test Scenarios

**MetadataCommand_Run_NoModifications_PrintsInformationAndXmpStatus**: A document with a title and
no XMP metadata is inspected. The command exits with 0 and prints the indented title line and
`XMP metadata: none`. This scenario is tested by
`MetadataCommand_Run_NoModifications_PrintsInformationAndXmpStatus`.

**MetadataCommand_Run_SetAndRemove_WritesChangedFile**: The title is set with a lower-case key and a
value that contains an equals sign, the author is removed, a creation date is set in ISO 8601, and a
custom entry is added. The command reports `Wrote {output}`; the output has the new title, no author,
the given date, and the custom entry, and the input still has its old title. This scenario is tested
by `MetadataCommand_Run_SetAndRemove_WritesChangedFile`.

**MetadataCommand_Run_Trapped_SetShownRemovedAndInvalidRejected**: `Trapped=unKNOWN` is set with a lower-case key and
a mixed-case value; the output holds the name `/Unknown` and a plain run prints `  Trapped: Unknown`. `--remove
TRAPPED` then leaves the entry absent. `Trapped=maybe` causes an `ArgumentException` naming `True, False, or Unknown`
and no output file. This scenario is tested by `MetadataCommand_Run_Trapped_SetShownRemovedAndInvalidRejected`.

**MetadataCommand_Run_ModificationWithoutOutput_ThrowsArgumentException**: `--set` is given without
`--output`. An `ArgumentException` stating that an output file is required is thrown. This scenario
is tested by `MetadataCommand_Run_ModificationWithoutOutput_ThrowsArgumentException`.

**MetadataCommand_Run_OutputWithoutModification_ThrowsArgumentException**: `--output` is given with
no `--set`, `--remove`, or `--xmp`. An `ArgumentException` stating that `--output` requires a
modification is thrown. This scenario is tested by
`MetadataCommand_Run_OutputWithoutModification_ThrowsArgumentException`.

**MetadataCommand_Run_InvalidAssignmentOrDate_ThrowsArgumentException**: Assignments without an
equals sign and without a key, and a modification date of `yesterday`, are given. An
`ArgumentException` naming `Key=Value` is thrown for the first two, one naming ISO 8601 for the
date, and the output file does not exist. This scenario is tested by
`MetadataCommand_Run_InvalidAssignmentOrDate_ThrowsArgumentException`.

**MetadataCommand_Run_XmpInAndOut_RoundTripsXmp**: An XMP packet is stored in a document with
`--xmp`; the result is then run with `--xmp-out` into a folder that does not exist yet. The command
prints `XMP metadata: present` and the written XML file contains the title of the packet. This
scenario is tested by `MetadataCommand_Run_XmpInAndOut_RoundTripsXmp`.

**MetadataCommand_Run_XmpOutWithoutXmp_ThrowsInvalidOperationException**: `--xmp-out` is given for a
document without XMP metadata. An `InvalidOperationException` is thrown. This scenario is tested by
`MetadataCommand_Run_XmpOutWithoutXmp_ThrowsInvalidOperationException`.

**MetadataCommand_Run_XmpOutIsAnInput_ThrowsArgumentException**: `--xmp-out` names the input PDF (plainly and with a
`sub/..` spelling), the `--xmp` input file, or the PDF output; each is refused with "is the input file", no output file
is written, and the input is unchanged. This scenario is tested by
`MetadataCommand_Run_XmpOutIsAnInput_ThrowsArgumentException`.

**MetadataCommand_Run_OutputIsXmpInput_ThrowsArgumentException**: The PDF output (`-o`) names the `--xmp` input file,
plainly or with a `sub/..` spelling. Each is refused with "is the input file" before any file is written, and the XMP
file is unchanged. This scenario is tested by `MetadataCommand_Run_OutputIsXmpInput_ThrowsArgumentException`.

**MetadataCommand_Run_IsoDate_IsAccepted**: Dates in each documented ISO 8601 format (date only; minutes, seconds, or
fraction, with no zone, `Z`, or an offset) are set as `CreationDate` and print in ISO 8601 with their offset. This
scenario is tested by `MetadataCommand_Run_IsoDate_IsAccepted`.

**MetadataCommand_Run_NonIsoDate_ThrowsArgumentException**: Dates such as `yesterday`, `12/10/2026`, `10 Dec 2026`, a
space instead of `T`, a basic date, an hour only, and an hour of 25 are rejected with a message that names ISO 8601.
This scenario is tested by `MetadataCommand_Run_NonIsoDate_ThrowsArgumentException`.

**MetadataCommand_ParseAssignment_ValueWithEquals_SplitsAtFirst**: `Subject=a=b` is split. The key is
`Subject` and the value is `a=b`, so the split is at the first equals sign. This scenario is tested
by `MetadataCommand_ParseAssignment_ValueWithEquals_SplitsAtFirst`.
