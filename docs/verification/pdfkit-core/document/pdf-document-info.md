### PdfDocumentInfo

#### Verification Approach

The `PdfDocumentInfo` unit is verified with unit tests in `Document/PdfDocumentInfoTests.cs`. Information dictionaries
are built in memory and indirect entries supplied by the `TestObjectResolver` double, so the unit is tested without
the document or the parser. `PdfString` decoding and encoding and `PdfDate` parsing and formatting are real. The
attach action is a list that records its calls.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Text entries in PDFDocEncoding, UTF-16BE, UTF-8, and hexadecimal form are decoded, and the dictionary is exposed.
- Both dates are parsed, including the apostrophe form; indirect entries are resolved.
- `Trapped` reads from a name, a boolean, or a text string, and an unrecognized value reads as null; setting it writes
  a name and null removes it.
- Missing entries, entries of the wrong type, invalid dates, and dangling references read as null.
- Null arguments are refused.
- Setting properties writes text strings and PDF dates that read back as set (dates to the whole second); null
  removes entries; non-Latin text is written as UTF-16; a detached dictionary, empty or with entries, is attached
  once, on the first change, with its entries kept.

#### Test Scenarios

**PdfDocumentInfo_Constructor_TextEntries_DecodesEveryEntry**: the six text entries in four encodings and forms. This
scenario is tested by `PdfDocumentInfo_Constructor_TextEntries_DecodesEveryEntry`.

**PdfDocumentInfo_Constructor_Dates_ParsesDates**: a full date with a `+01'00'` offset and a partial date with `Z`.
This scenario is tested by `PdfDocumentInfo_Constructor_Dates_ParsesDates`.

**PdfDocumentInfo_Constructor_IndirectEntries_ResolvesReferences**: a title and a date stored as separate objects.
This scenario is tested by `PdfDocumentInfo_Constructor_IndirectEntries_ResolvesReferences`.

**PdfDocumentInfo_Constructor_MissingOrInvalidEntries_ReadAsNull** (error path): a name, a number, an invalid date,
and a dangling reference, with the other entries missing, all read as null. This scenario is tested by
`PdfDocumentInfo_Constructor_MissingOrInvalidEntries_ReadAsNull`.

**PdfDocumentInfo_Constructor_NullArgument_ThrowsArgumentNullException** (error path): both arguments are required.
This scenario is tested by `PdfDocumentInfo_Constructor_NullArgument_ThrowsArgumentNullException`.

**PdfDocumentInfo_Setters_NewValues_WriteEntries**: every property is set; the entries are strings with the expected
date texts, and the properties read the stored values, the creation date without its milliseconds. This scenario is
tested by `PdfDocumentInfo_Setters_NewValues_WriteEntries`.

**PdfDocumentInfo_Setters_NullValues_RemoveEntries**: setting a title and a date to null removes both entries. This
scenario is tested by `PdfDocumentInfo_Setters_NullValues_RemoveEntries`.

**PdfDocumentInfo_Setters_NonLatinText_WritesUnicodeString** (boundary): a title with an accented letter is written in
PDFDocEncoding and a Greek author as UTF-16 with a byte order mark. This scenario is tested by
`PdfDocumentInfo_Setters_NonLatinText_WritesUnicodeString`.

**PdfDocumentInfo_Setters_DetachedDictionary_AttachesOnFirstChange**: reading does not attach the dictionary; two
changes attach it exactly once. This scenario is tested by
`PdfDocumentInfo_Setters_DetachedDictionary_AttachesOnFirstChange`.

**PdfDocumentInfo_Setters_ExistingDetachedDictionary_AttachesWithExistingEntries** (boundary): a detached dictionary
with a title, as held directly in a trailer, reads its title without attaching; setting the author attaches the same
dictionary once, holding both entries. This scenario is tested by
`PdfDocumentInfo_Setters_ExistingDetachedDictionary_AttachesWithExistingEntries`.

**PdfDocumentInfo_Dictionary_DirectChange_AttachesOnFirstChange** (boundary): reading an absent custom entry, removing
it, clearing the empty dictionary, and setting an absent title to null do not attach the detached dictionary; the first
custom entry set directly attaches it once, and a second entry does not attach it again. This scenario is tested by
`PdfDocumentInfo_Dictionary_DirectChange_AttachesOnFirstChange`.

**PdfDocumentInfo_Setters_ClosedOwner_ThrowObjectDisposedException** (error path): with an owner that reports itself
disposed, setting the title, clearing it, and setting the creation date all throw `ObjectDisposedException`, and the
dictionary and the properties are unchanged. This scenario is tested by
`PdfDocumentInfo_Setters_ClosedOwner_ThrowObjectDisposedException`.

**PdfDocumentInfo_FindText_StandardAndCustomEntries_ReturnsTextOrNull**: a standard entry, an unparsable date read as
the text it is stored as, a custom entry stored indirectly, a number entry, and an absent entry; empty and null names
are refused. This scenario is tested by `PdfDocumentInfo_FindText_StandardAndCustomEntries_ReturnsTextOrNull`.

**PdfDocumentInfo_GetCustomEntries_MixedEntries_ListsCustomTextInOrder**: custom entries around standard ones, with a
name and a dictionary entry between, give only the custom text entries in file order (a text-valued `Trapped`
entry is left out); an empty dictionary gives none.
This scenario is tested by `PdfDocumentInfo_GetCustomEntries_MixedEntries_ListsCustomTextInOrder`.

**PdfDocumentInfo_SetCustomEntry_SetRemoveAndRefusals_WritesTextEntry**: a custom entry is set, replaced, and removed
with null, the dictionary is attached once, and a standard entry, the `Trapped` entry, or an empty name is
refused. This scenario is tested by
`PdfDocumentInfo_SetCustomEntry_SetRemoveAndRefusals_WritesTextEntry`.

**PdfDocumentInfo_Constructor_TrappedNames_ReadsState**: the names `True`, `False`, and `Unknown` read as their
states, and an absent entry as null. This scenario is tested by `PdfDocumentInfo_Constructor_TrappedNames_ReadsState`.

**PdfDocumentInfo_Constructor_TrappedLegacyValues_ReadsState** (boundary): the booleans, text strings in any case, a
name in another case, and an indirect name read as their states. This scenario is tested by
`PdfDocumentInfo_Constructor_TrappedLegacyValues_ReadsState`.

**PdfDocumentInfo_Constructor_TrappedUnrecognized_ReadsNull** (error path): an unknown name, an unknown text, and a
number read as null without failing, and the entry is not a custom entry. This scenario is tested by
`PdfDocumentInfo_Constructor_TrappedUnrecognized_ReadsNull`.

**PdfDocumentInfo_Trapped_SetAndRemove_WritesName**: setting a state writes a name and attaches the dictionary once;
a second state replaces it; null removes the entry. This scenario is tested by
`PdfDocumentInfo_Trapped_SetAndRemove_WritesName`.

**PdfDocumentInfo_Trapped_UndefinedValueOrClosedOwner_Throws** (error path): a value outside the enumeration throws
`ArgumentOutOfRangeException` and a closed owner throws `ObjectDisposedException`, both leaving the entry unchanged.
This scenario is tested by `PdfDocumentInfo_Trapped_UndefinedValueOrClosedOwner_Throws`.

**PdfDocumentInfo_SetCustomEntry_ClosedOwner_ThrowsObjectDisposedException** (error path): with an owner that reports
itself disposed, setting a custom entry throws and leaves the dictionary empty. This scenario is tested by
`PdfDocumentInfo_SetCustomEntry_ClosedOwner_ThrowsObjectDisposedException`.
