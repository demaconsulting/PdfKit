### ObjectStreamWriter

#### Verification Approach

The `ObjectStreamWriter` unit is verified with unit tests in `Writing/ObjectStreamWriterTests.cs`. Object bodies are
produced by the real `ObjectSerializer` (a documented dependency of the callers), and built streams are read back with
the Parsing subsystem's `ObjectStreamReader`, the independent read-back oracle documented in *Writing*. Nothing is
mocked.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every packed object reads back by number and index, and the header and `/First` are exact.
- Streams hold 1 to 100 objects; other counts and invalid entries are refused.
- Compression adds the Flate filter and keeps the decoded content identical.

#### Test Scenarios

**ObjectStreamWriter_Build_ThreeObjects_ReadsBackEachObject**: a dictionary, an array, and a string are packed and
read back at indexes 0 to 2 with their numbers; `/Type` and `/N` are set. This scenario is tested by
`ObjectStreamWriter_Build_ThreeObjects_ReadsBackEachObject`.

**ObjectStreamWriter_Build_Capacity_AcceptsOneToMaximum** (boundary): 100 objects are packed and read back; 101 and
none are refused. This scenario is tested by `ObjectStreamWriter_Build_Capacity_AcceptsOneToMaximum`.

**ObjectStreamWriter_Build_Compress_AddsFlateFilterWithSameContent**: twenty dictionaries packed with and without
compression differ only in the filter and size; the compressed stream decodes to the uncompressed data. This scenario
is tested by `ObjectStreamWriter_Build_Compress_AddsFlateFilterWithSameContent`.

**ObjectStreamWriter_Build_Header_ListsNumbersAndOffsets**: two four-byte bodies produce exactly
`3 0 8 5`, a line feed, the bodies each followed by a line feed, and `/First 8`. This scenario is tested by
`ObjectStreamWriter_Build_Header_ListsNumbersAndOffsets`.

**ObjectStreamWriter_Build_InvalidObjects_Throws** (error path): object number 0, a duplicate object number, a null
body, and a null list are
refused. This scenario is tested by `ObjectStreamWriter_Build_InvalidObjects_Throws`.
