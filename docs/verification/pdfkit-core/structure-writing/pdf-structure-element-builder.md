### PdfStructureElementBuilder

#### Verification Approach

The `PdfStructureElementBuilder` unit is verified with unit tests in
`StructureWriting/PdfStructureElementBuilderTests.cs`. Elements are created by the structure builder of a real in-memory
document, their documented origin, and the tests look at the dictionaries the elements write; links come from the page's
link annotation support. No file is saved.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The text properties are written as text strings, read back by their getters, and removed by null.
- An ended element accepts no kids, ending twice is harmless, disposing ends, and the builder's count of open elements
  follows.
- Attributes are kept per owner as a dictionary or an array, the owner entry is protected, and a set value is replaced;
  the typed helpers write the standard owners, names, and values and leave out spans of 1.
- An annotation becomes an object reference kid and gets a parent tree key; invalid annotations, pages, and elements
  are refused.
- Invalid arguments are refused without changing the element.

#### Test Scenarios

**PdfStructureElementBuilder_TextProperties_WrittenAndRemoved**: the title, language, alternate description, actual
text, and expansion of a figure are written as `/T`, `/Lang`, `/Alt`, `/ActualText`, and `/E` text strings, including a
non-ASCII description, the getters return them, and null removes every entry. This scenario is tested by
`PdfStructureElementBuilder_TextProperties_WrittenAndRemoved`.

**PdfStructureElementBuilder_End_EndedElement_RefusesKidsAndEndsOnDispose** (error path): disposing an element and
ending it again leave it ended with no open elements counted in the builder, a child of either kind is then refused,
and the element has no parent. This scenario is tested by
`PdfStructureElementBuilder_End_EndedElement_RefusesKidsAndEndsOnDispose`.

**PdfStructureElementBuilder_SetAttribute_PerOwner_DictionaryOrArray** (error path): one owner gives an `/A`
dictionary, a second owner turns it into an array of the two in the order set, a value set again replaces the old one,
the owner entry `/O` as a key is refused, and a null owner, key, or value is refused. This scenario is tested by
`PdfStructureElementBuilder_SetAttribute_PerOwner_DictionaryOrArray`.

**PdfStructureElementBuilder_TypedAttributes_WriteStandardValues** (error path): the bounding box, placement, table
scope, cell span, header identifiers, table summary, and list numbering are written under the `Layout`, `Table`, and
`List` owners with the standard names and values, a span of 1 is not written and a span of 2 is, and spans below 1,
enumeration values that are not defined, and null headers, header identifiers, or summary are refused. This scenario is
tested by `PdfStructureElementBuilder_TypedAttributes_WriteStandardValues`.

**PdfStructureElementBuilder_AddAnnotation_ObjectReferenceAndStructParent** (error path): two link annotations of a
page, one given as a reference and one read from the page, become two `/OBJR` kids with the page and the annotation,
and the annotations get `/StructParent` keys 0 and 1. Adding an annotation again, a reference that does not lead to a
dictionary, a page of another document, null arguments, and an annotation added after the element ended are refused.
This scenario is tested by `PdfStructureElementBuilder_AddAnnotation_ObjectReferenceAndStructParent`.
