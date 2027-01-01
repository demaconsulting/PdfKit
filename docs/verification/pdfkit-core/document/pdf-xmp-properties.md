### PdfXmpProperties

#### Verification Approach

The `PdfXmpProperties` unit is verified with unit tests in `Document/PdfXmpPropertiesTests.cs`. Documents are created,
saved, and reopened through the public API, so the tests read what a consumer reads. Foreign packets (the attribute
form, simple elements, and `rdf:Alt`, `rdf:Seq`, and `rdf:Bag` containers, several descriptions, a prefix bound to
another namespace, and existing schema descriptions with a wrong prefix, an incomplete description, or a declaration of
the wrong value type) are written as XML text in the tests and stored by the independent `PdfTestFileBuilder` through
the `XmpTestPackets` helper, so the expected structure is visible and no PdfKit writer is involved in the packet under
test. Expected values are hand-written: the texts (Unicode with a surrogate pair, XML special characters, surrounding
white space, tabs, line feeds, the empty string), the order of properties in a packet, the declaration fields (the value
type `Text`, the category `external`, the generated description `Custom property {name}`), and the list of refused
arguments. Lone surrogates are built in code, because the data of a theory cannot carry them. The PDF/A interplay is
verified with the repository's own `PdfAChecker` (it must find nothing in the saved PDF/A-3b and PDF/A-3a with PDF/UA-1
documents, in every order of `SetXmpProperty`, `EnablePdfA`, and `EnablePdfUa`); veraPDF validates the same structure on
the samples of the Samples tool in CI (see the verification of the veraPDF OTS item). The subsystem, system, and signing
tests cover saves, incremental saves, and signing (see the verification of the Document subsystem and of the
`PdfDocumentSigner` unit).

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A property set on a document is read back exactly after a save, for every text in the test list, and a property
  written by another tool is read in the attribute form, as simple text, and from the default or first item of an
  `rdf:Alt`, `rdf:Seq`, and `rdf:Bag`, the first occurrence winning and a structure being left out.
- Setting a property again leaves one element and one declaration, an equal value is not written again, a property in
  another form is replaced by one element, and the prefix the packet already binds to the namespace is used while a
  prefix bound to another namespace is refused.
- Every written property is declared with the value type `Text`, the category `external`, and a description, in one
  schema description per namespace in one `pdfaExtension:schemas` bag, including next to the PDF/UA schema description,
  and incomplete or mismatched descriptions are repaired rather than duplicated.
- A null value removes the property, its declaration, and the empty schema description and list, keeps the other
  declarations, and changes nothing when the property is absent.
- Every invalid argument is refused with an argument exception before anything changes; a damaged packet gives null or
  empty results and makes a write throw `PdfFormatException` without changing it.
- The PDF/A checker finds nothing in a PDF/A-3b document with properties in either order, and a custom information entry
  stays out of the XMP metadata.
- Reading is bounded at 1,000 descriptions and a value of 200,000 characters is kept whole.

#### Test Scenarios

**PdfXmpProperties_FindXmpProperty_SetThenSaveReopen_ReturnsExactText**: seven texts (plain, CJK and an emoji with an
accent, `& < > " '` and `]]>`, leading and trailing spaces, a tab and a line feed, white space only, and the empty
string) are set, saved, and read back equal from the document and from the reopened bytes. This scenario is tested by
`PdfXmpProperties_FindXmpProperty_SetThenSaveReopen_ReturnsExactText`.

**PdfXmpProperties_SetXmpProperty_Overwrite_ReplacesSingleElementAndSingleDeclaration**: a property set twice has one
element with the second text, one schema description, and one declared name. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_Overwrite_ReplacesSingleElementAndSingleDeclaration`.

**PdfXmpProperties_GetXmpProperties_TwoNamespacesAndTwoProperties_AllDeclaredInPacketOrder**: two properties in one
namespace and one of the same local name in another are listed in packet order per namespace, a namespace without
properties gives an empty result, and two schema descriptions name their own properties. This scenario is tested by
`PdfXmpProperties_GetXmpProperties_TwoNamespacesAndTwoProperties_AllDeclaredInPacketOrder`.

**PdfXmpProperties_SetXmpProperty_Declaration_HasRequiredFieldsAndDescriptionRules**: a declaration has the schema
name `Custom properties (rep)`, the namespace, the prefix, and for each property the type `Text`, the category
`external`, and the description (generated or given and trimmed); setting again without a description keeps it, and a
given one replaces it. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_Declaration_HasRequiredFieldsAndDescriptionRules`.

**PdfXmpProperties_SetXmpProperty_NullValue_RemovesPropertyDeclarationAndEmptySchema**,
**PdfXmpProperties_SetXmpProperty_RemoveAbsent_NoMetadataAndNoChange** (boundary): removing one of two properties keeps
the other and its declaration; removing the last property of a namespace drops its schema description and, for the last
description, the `pdfaExtension:schemas` element; removing an absent property creates no metadata and leaves the packet
and the catalog's metadata reference as they were. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_SetXmpProperty_SameValueTwice_DoesNotRewriteMetadata**: in a PDF/A-3b document whose packet has its
own properties after the custom ones, setting the same values again leaves the catalog's metadata reference and the
packet text as they were. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_SameValueTwice_DoesNotRewriteMetadata`.

**PdfXmpProperties_FindXmpProperty_ForeignPacket_AttributeFormAndContainersRead**: a packet with the attribute form,
simple text, an `rdf:Alt` with a default item, an `rdf:Seq`, an `rdf:Bag`, a structure, an empty sequence, a repeated
property across two descriptions, and a Dublin Core title is read as hand-evaluated. This scenario is tested by
`PdfXmpProperties_FindXmpProperty_ForeignPacket_AttributeFormAndContainersRead`.

**PdfXmpProperties_FindXmpProperty_UnreadableOrMissingMetadata_ReturnsNullAndEmpty**,
**PdfXmpProperties_SetXmpProperty_UnreadablePacket_ThrowsPdfFormatExceptionAndLeavesPacket** (error path): no metadata,
text that is not XML, a document type definition, and a stream that claims Flate compression give null and an empty
result; a write or a removal on the second and third throws `PdfFormatException` and the packet text is unchanged. These
scenarios are tested by the tests of the same names.

**PdfXmpProperties_SetXmpProperty_InvalidArguments_ThrowsAndChangesNothing**,
**PdfXmpProperties_SetXmpProperty_LoneSurrogate_Throws**,
**PdfXmpProperties_Members_NullArgumentsAndClosedDocument_Throw** (boundary, error path): thirty argument rows (an
empty, relative, white-space, or control-character namespace; every kind of managed namespace; reserved, invalid, and
`xml`-prefixed prefixes; invalid names; a carriage return, a control character, and U+FFFF in a value; empty and
carriage-return descriptions), lone surrogates in a namespace, a value, and a description, null arguments, and a closed
document are refused with the documented exception and no metadata is created. These scenarios are tested by the tests
of the same names.

**PdfXmpProperties_SetXmpProperty_PrefixBindings_ConflictRefusedAndExistingPrefixReused**: a packet that binds `ex` to
another namespace refuses that prefix for a new namespace without changing; a namespace the packet binds to `r` is
written and declared with `r`, and `rep` is never declared. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_PrefixBindings_ConflictRefusedAndExistingPrefixReused`.

**PdfXmpProperties_SetXmpProperty_ExistingSchemaDescription_RepairedNotDuplicated**: a complete description with another
prefix and a declaration of the type `Integer` is corrected (prefix, type, description) and keeps its other property;
an incomplete description of another namespace is replaced; there is one description per namespace. This scenario is
tested by `PdfXmpProperties_SetXmpProperty_ExistingSchemaDescription_RepairedNotDuplicated`.

**PdfXmpProperties_SetXmpProperty_OtherForms_ReplacedByOneElement**: a property written as an attribute, as an element
with a language attribute, and as repeated elements in two descriptions is replaced by one element that keeps the place
of the first plain element, and the other properties are untouched. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_OtherForms_ReplacedByOneElement`.

**PdfXmpProperties_SetXmpProperty_BeforeAndAfterEnablePdfA_PropertiesAndSchemaSurviveAndCheckerClean**,
**PdfXmpProperties_SetXmpProperty_WithPdfUaSchema_BothSchemasInOneBag**,
**PdfXmpProperties_SetXmpProperty_CustomInfoEntryInPdfA3b_NotMirroredAndCheckerClean**: a PDF/A-3b document with
properties set before and after `EnablePdfA` keeps both values and both schema descriptions and the checker finds
nothing; a tagged PDF/A-3a and PDF/UA-1 document in each of the four orders of the three calls has one bag with three
schema descriptions (PDF/UA and two custom) and a clean check; a custom information entry is in the dictionary, not in
the XMP text, and the check is clean. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_FindXmpProperty_HostilePacketAndLongValue_BoundedReadAndExactValue** (boundary): 1,001 descriptions
give the properties of the first 1,000 only (the one in the last description is not read), and a value of 200,000
characters is read back whole. This scenario is tested by
`PdfXmpProperties_FindXmpProperty_HostilePacketAndLongValue_BoundedReadAndExactValue`.

**PdfXmpProperties_SetXmpProperty_OpenedDocumentIncrementalSave_OneNewRevisionAndOriginalBytesKept**: a property set on
an opened document and saved incrementally leaves the original bytes as a prefix, adds one revision, and is readable.
This scenario is tested by
`PdfXmpProperties_SetXmpProperty_OpenedDocumentIncrementalSave_OneNewRevisionAndOriginalBytesKept`.

**Checker scenario** (`PdfAChecker_Check_UndeclaredProperty_ReportedPerPropertyUntilDeclared`, verified with the
`PdfAChecker` unit): see the verification of that unit.
