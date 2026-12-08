### ToUnicodeCMapWriter

#### Verification Approach

The `ToUnicodeCMapWriter` unit is verified with unit tests in `Fonts/ToUnicodeCMapWriterTests.cs`. The CMaps are
checked as exact text and with the independent `ToUnicodeTestParser` test support class, which shares no code with the
library and reads `bfchar` and `bfrange` entries back into a code-to-text map. The unit has no dependencies, so no
mocking is used.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The CMap text matches the standard Adobe-Identity-UCS form exactly, with entries in ascending code order in blocks
  of at most 100.
- Texts are UTF-16BE, including surrogate pairs and several characters per code, and parse back to the same map.
- Codes without text are written with an empty destination, in code order with the mapped codes and within the
  100-entry blocks.
- The output is deterministic, and invalid entries are rejected before any output.

#### Test Scenarios

**ToUnicodeCMapWriter_Write_Map_WritesStandardCMap**: two mappings give exactly the standard CMap text. This scenario
is tested by `ToUnicodeCMapWriter_Write_Map_WritesStandardCMap`.

**ToUnicodeCMapWriter_Write_UnsortedCodes_SortedByCode** (boundary): codes 0, 0x0100, and 0xFFFF inserted in descending
order are written ascending. This scenario is tested by `ToUnicodeCMapWriter_Write_UnsortedCodes_SortedByCode`.

**ToUnicodeCMapWriter_Write_ManyEntries_SplitsIntoBlocksOf100** (boundary): 250 mappings give blocks of 100, 100, and
50 that parse back to the same map. This scenario is tested by
`ToUnicodeCMapWriter_Write_ManyEntries_SplitsIntoBlocksOf100`.

**ToUnicodeCMapWriter_Write_SupplementaryAndLigatureText_WritesUtf16BigEndian**: U+1F600 is written as the surrogate
pair `D83DDE00`, and the ligature `ffi` and a combining sequence as several code units, parsing back to the same map.
This scenario is tested by `ToUnicodeCMapWriter_Write_SupplementaryAndLigatureText_WritesUtf16BigEndian`.

**ToUnicodeCMapWriter_Write_EmptyMap_WritesNoMappings** (boundary): an empty map gives the frame without a `bfchar`
block. This scenario is tested by `ToUnicodeCMapWriter_Write_EmptyMap_WritesNoMappings`.

**ToUnicodeCMapWriter_Write_EmptyCodes_WritesEmptyDestinations** (boundary): 150 mapped codes and 60 interleaved codes
without text (one listed twice) are written as `<0001> <>` entries once each among the mapped codes in ascending order,
in blocks of 100, 100, and 10, and parse back to the merged map. This scenario is tested by
`ToUnicodeCMapWriter_Write_EmptyCodes_WritesEmptyDestinations`.

**ToUnicodeCMapWriter_Write_InvalidEmptyCodes_Throw** (error path): codes without text of −1 and 0x10000, and a code
that also has a text, are rejected; no codes and null give the same output as none. This scenario is tested by
`ToUnicodeCMapWriter_Write_InvalidEmptyCodes_Throw`.

**ToUnicodeCMapWriter_Write_SameMap_IdenticalOutput**: the same map inserted in two orders gives identical bytes. This
scenario is tested by `ToUnicodeCMapWriter_Write_SameMap_IdenticalOutput`.

**ToUnicodeCMapWriter_Write_InvalidEntries_Throw** (error path): a null map, codes −1 and 0x10000, and an empty, null,
or 257-unit text are rejected, while a 256-unit text is written. This scenario is tested by
`ToUnicodeCMapWriter_Write_InvalidEntries_Throw`.
