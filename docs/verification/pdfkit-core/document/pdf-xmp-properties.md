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

Every requirement of the unit states one criterion and is linked to the tests named in the scenarios below.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- A property set on a document is read back exactly after a save, for every text in the test list, and a property
  written by another tool is read in the attribute form, as simple text, and from the default or first item of an
  `rdf:Alt`, `rdf:Seq`, and `rdf:Bag`, the first occurrence winning and a structure being left out; the properties of a
  namespace are listed in packet order, kept apart from the same name in another namespace, and read in the standard
  namespaces too.
- A property is written as an element of the first description (in a new packet when there is none), replaces its other
  forms, keeps its place, uses the prefix the packet already binds to the namespace on any description or around them
  (the element then goes to a description that has the binding, and no second prefix is bound) and refuses a prefix
  bound to another namespace anywhere in the packet, replaces a property that sits on a later description in place,
  is not written again for an equal value, and is saved incrementally as one new revision.
- A null value removes the property in every form and description, its declaration, and the empty schema description
  and list, keeps the other declarations, and changes nothing when the property is absent.
- Every argument that is refused (namespace, managed namespace, prefix, name, value, description, null, and a closed
  document) is refused with the documented exception before anything changes.
- Every written property is declared with the value type `Text`, the category `external`, and a description, in one
  schema description per namespace in one `pdfaExtension:schemas` bag, including next to the PDF/UA schema description,
  and incomplete or mismatched descriptions are repaired rather than duplicated.
- A damaged packet gives null or empty results and makes a write throw `PdfFormatException` without changing it.
- The PDF/A checker finds nothing in a PDF/A-3b document with properties in either order, and a custom information entry
  stays out of the XMP metadata.
- Reading is bounded at 1,000 descriptions and a value of 200,000 characters is kept whole.

#### Test Scenarios

**PdfXmpProperties_FindXmpProperty_SetThenSaveReopen_ReturnsExactText**: seven texts (plain, CJK and an emoji with an
accent, `& < > " '` and `]]>`, leading and trailing spaces, a tab and a line feed, white space only, and the empty
string) are set, saved, and read back equal from the document and from the reopened bytes. This scenario is tested by
`PdfXmpProperties_FindXmpProperty_SetThenSaveReopen_ReturnsExactText`.

**PdfXmpProperties_FindXmpProperty_ForeignPacket_AttributeAndSimpleElementRead**,
**PdfXmpProperties_FindXmpProperty_LaterDescriptions_BothFormsRead**: a property as an attribute in the first
description and one as a simple element in the second are read, and a missing name gives null; an attribute in the
second description and an element in the third, each description binding the namespace to its own prefix, are read and
listed in packet order. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_FindXmpProperty_ForeignPacket_ContainersReadFromDefaultOrFirstItem**: an `rdf:Alt` with a default
item gives the default, an `rdf:Alt` without one gives its first item, and an `rdf:Seq` and an `rdf:Bag` give their
first item. This scenario is tested by
`PdfXmpProperties_FindXmpProperty_ForeignPacket_ContainersReadFromDefaultOrFirstItem`.

**PdfXmpProperties_FindXmpProperty_ForeignPacket_FirstOccurrenceWins**: a name repeated in one description and in a
second gives the first text and is listed once. This scenario is tested by
`PdfXmpProperties_FindXmpProperty_ForeignPacket_FirstOccurrenceWins`.

**PdfXmpProperties_FindXmpProperty_ForeignPacket_StructuresLeftOut**: a structure and an empty sequence give null and
are not listed. This scenario is tested by `PdfXmpProperties_FindXmpProperty_ForeignPacket_StructuresLeftOut`.

**PdfXmpProperties_GetXmpProperties_TwoProperties_ListedInPacketOrder**: two properties written in the order `Zeta`,
`Alpha` are listed in that order, and a namespace that the packet does not use gives an empty result. This scenario is
tested by `PdfXmpProperties_GetXmpProperties_TwoProperties_ListedInPacketOrder`.

**PdfXmpProperties_FindXmpProperty_SameLocalNameInTwoNamespaces_KeptApart**: one local name in two namespaces gives
each namespace its own value and list. This scenario is tested by
`PdfXmpProperties_FindXmpProperty_SameLocalNameInTwoNamespaces_KeptApart`.

**PdfXmpProperties_FindXmpProperty_StandardNamespace_Read**: a Dublin Core title and a PDF schema producer are read.
This scenario is tested by `PdfXmpProperties_FindXmpProperty_StandardNamespace_Read`.

**PdfXmpProperties_SetXmpProperty_SeveralDescriptions_ElementInFirstDescription**: a property set on a packet with two
descriptions is one simple element of the first and is not in the second. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_SeveralDescriptions_ElementInFirstDescription`.

**PdfXmpProperties_SetXmpProperty_NoMetadata_CreatesPacket**: a document without metadata gets a packet that holds the
property after a save. This scenario is tested by `PdfXmpProperties_SetXmpProperty_NoMetadata_CreatesPacket`.

**PdfXmpProperties_SetXmpProperty_Overwrite_ReplacesSingleElementAndSingleDeclaration**,
**PdfXmpProperties_SetXmpProperty_OtherForms_ReplacedByOneElement**: a property set twice has one element with the
second text, one schema description, and one declared name; a property written as an attribute, as an element with a
language attribute, and as repeated elements in two descriptions is replaced by one element, and the other properties
are untouched. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_SetXmpProperty_ExistingElement_KeepsItsPlace**: a property between two others keeps its place when it
is set again. This scenario is tested by `PdfXmpProperties_SetXmpProperty_ExistingElement_KeepsItsPlace`.

**PdfXmpProperties_SetXmpProperty_PrefixAlreadyBound_ExistingPrefixReused**: a namespace the packet binds to `r` is
written and declared with `r`, and `rep` is never declared. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_PrefixAlreadyBound_ExistingPrefixReused`.

**PdfXmpProperties_SetXmpProperty_PrefixBoundToOtherNamespace_ThrowsAndChangesNothing**,
**PdfXmpProperties_SetXmpProperty_PrefixBoundToOtherNamespaceLater_ThrowsAndChangesNothing** (error path): a packet that
binds `ex` to another namespace, on the first description, on a later description, or on the `x:xmpmeta` wrapper,
refuses that prefix for a new namespace, and the packet text is unchanged. These scenarios are tested by the tests of
the same names.

**PdfXmpProperties_SetXmpProperty_NamespaceBoundOnSecondDescription_ExistingPrefixWins**,
**PdfXmpProperties_SetXmpProperty_NamespaceBoundOnWrapper_ExistingPrefixWins**,
**PdfXmpProperties_SetXmpProperty_NamespaceBoundOnSecondDescription_RequestedPrefixBoundElsewhereIgnored**: a namespace
that only the second description (with an attribute, or with an element, of the namespace) or the wrapper binds to `r`
is written with a request for `rep`: the element is in the description that has the binding, the packet has one binding
of the namespace and no `xmlns:rep`, the declaration names `r`, and the existing and the new property read back; a
request for a prefix that another description binds to another namespace is ignored, because the namespace already has a
prefix. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_SetXmpProperty_PropertyOnSecondDescription_ReplacedInPlace**: a property that only the second
description holds, as an attribute or as an element with a language attribute, is replaced there by one plain element
(at the end of the description for the attribute, in its place for the element); the first description gets nothing, the
namespace keeps its one binding, and the other properties keep their order. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_PropertyOnSecondDescription_ReplacedInPlace`.

**PdfXmpProperties_SetXmpProperty_SameValueTwice_DoesNotRewriteMetadata**: in a PDF/A-3b document whose packet has its
own properties after the custom ones, setting the same values again leaves the catalog's metadata reference and the
packet text as they were. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_SameValueTwice_DoesNotRewriteMetadata`.

**PdfXmpProperties_SetXmpProperty_OpenedDocumentIncrementalSave_OneNewRevisionAndOriginalBytesKept**: a property set on
an opened document and saved incrementally leaves the original bytes as a prefix, adds one revision, and is readable.
This scenario is tested by
`PdfXmpProperties_SetXmpProperty_OpenedDocumentIncrementalSave_OneNewRevisionAndOriginalBytesKept`.

**PdfXmpProperties_SetXmpProperty_NullValue_RemovesEveryFormInEveryDescription**,
**PdfXmpProperties_SetXmpProperty_NullValue_RemovesDeclarationAndKeepsOthers**,
**PdfXmpProperties_SetXmpProperty_NullValue_RemovesEmptySchemaDescriptionAndList**,
**PdfXmpProperties_SetXmpProperty_RemoveAbsent_NoMetadataAndNoChange** (boundary): a null value removes an attribute and
repeated elements in two descriptions and leaves another property; removing one of two properties keeps the other and
its declaration; removing the last property of a namespace drops its schema description and, for the last description,
the `pdfaExtension:schemas` element; removing an absent property creates no metadata and leaves the packet and the
catalog's metadata reference as they were. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_SetXmpProperty_InvalidNamespace_ThrowsAndChangesNothing**,
**PdfXmpProperties_SetXmpProperty_ManagedNamespace_ThrowsAndChangesNothing**,
**PdfXmpProperties_SetXmpProperty_InvalidPrefix_ThrowsAndChangesNothing**,
**PdfXmpProperties_SetXmpProperty_InvalidName_ThrowsAndChangesNothing**,
**PdfXmpProperties_SetXmpProperty_InvalidValue_ThrowsAndChangesNothing**,
**PdfXmpProperties_SetXmpProperty_InvalidDescription_ThrowsAndChangesNothing**,
**PdfXmpProperties_SetXmpProperty_LoneSurrogate_Throws** (boundary, error path): an empty, relative, white-space, or
control-character namespace; every kind of managed namespace; reserved, invalid, and `xml`-prefixed prefixes; invalid
names; a carriage return, a control character, and U+FFFF in a value; empty, white-space, carriage-return, and control
descriptions; and lone surrogates in a namespace, a value, and a description are refused with `ArgumentException` and no
metadata is created. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_Members_NullAndEmptyArguments_Throw**,
**PdfXmpProperties_Members_ClosedDocument_ThrowsObjectDisposed** (error path): null arguments are refused with
`ArgumentNullException`, an empty namespace or name of a read with `ArgumentException`, and every member of a closed
document with `ObjectDisposedException`. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_SetXmpProperty_NonPdfADocument_CreatesBagAndDeclaresProperty**: a property set on a document that is
not PDF/A has one `pdfaExtension:schemas` bag with one schema description that declares it. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_NonPdfADocument_CreatesBagAndDeclaresProperty`.

**PdfXmpProperties_SetXmpProperty_Declaration_HasRequiredFields**: a declaration has the schema name
`Custom properties (rep)`, the namespace, the prefix, and for each property the name, the type `Text`, and the category
`external`. This scenario is tested by `PdfXmpProperties_SetXmpProperty_Declaration_HasRequiredFields`.

**PdfXmpProperties_SetXmpProperty_DeclarationDescription_GeneratedGivenKeptAndReplaced**: the description is generated
or given and trimmed; setting again without a description keeps it, and a given one replaces it. This scenario is
tested by `PdfXmpProperties_SetXmpProperty_DeclarationDescription_GeneratedGivenKeptAndReplaced`.

**PdfXmpProperties_SetXmpProperty_TwoNamespaces_OneSchemaDescriptionEach**: two namespaces have one schema description
each, naming their own properties in order. This scenario is tested by
`PdfXmpProperties_SetXmpProperty_TwoNamespaces_OneSchemaDescriptionEach`.

**PdfXmpProperties_SetXmpProperty_CompleteSchemaDescription_PropertyAddedToIt**,
**PdfXmpProperties_SetXmpProperty_SchemaDescriptionOnSecondDescription_ReusedAndRemovedFrom**,
**PdfXmpProperties_SetXmpProperty_SchemaDescriptionWithOtherPrefix_PrefixRepaired**,
**PdfXmpProperties_SetXmpProperty_IncompleteSchemaDescription_ReplacedNotDuplicated**,
**PdfXmpProperties_SetXmpProperty_DeclarationWithOtherValueType_ReplacedNotDuplicated**: a complete description keeps
its name and its other property and gets the new one; a description with another prefix is corrected to the prefix of
the packet; an incomplete description of another namespace is completed in place; a declaration of the type `Integer`
is replaced by `Text` with the generated description, and there is one description per namespace and one declaration
per property in each case; a schema list and description that the second description holds are reused, extended, and
reduced again when the property is removed. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_SetXmpProperty_BeforeAndAfterEnablePdfA_PropertiesAndSchemaSurviveAndCheckerClean**,
**PdfXmpProperties_SetXmpProperty_WithPdfUaSchema_BothSchemasInOneBag**,
**PdfXmpProperties_SetXmpProperty_CustomInfoEntryInPdfA3b_NotMirroredAndCheckerClean**: a PDF/A-3b document with
properties set before and after `EnablePdfA` keeps both values and both schema descriptions and the checker finds
nothing; a tagged PDF/A-3a and PDF/UA-1 document in each of the four orders of the three calls has one bag with three
schema descriptions (PDF/UA and two custom) and a clean check; a custom information entry is in the dictionary, not in
the XMP text, and the check is clean. These scenarios are tested by the tests of the same names.

**PdfXmpProperties_FindXmpProperty_UnreadableOrMissingMetadata_ReturnsNullAndEmpty**,
**PdfXmpProperties_SetXmpProperty_UnreadablePacket_ThrowsPdfFormatExceptionAndLeavesPacket** (error path): no metadata,
text that is not XML, a document type definition, and a stream that claims Flate compression give null and an empty
result; a write or a removal on the second and third throws `PdfFormatException` and the packet text is unchanged. These
scenarios are tested by the tests of the same names.

**PdfXmpProperties_FindXmpProperty_HostilePacket_ReadStopsAtDescriptionLimit**,
**PdfXmpProperties_FindXmpProperty_LongValue_ExactValue** (boundary): 1,001 descriptions give the properties of the
first 1,000 only (the one in the last description is not read), and a value of 200,000 characters is read back whole.
These scenarios are tested by the tests of the same names.

**Checker scenario** (`PdfAChecker_Check_UndeclaredProperty_ReportedPerPropertyUntilDeclared`, verified with the
`PdfAChecker` unit): see the verification of that unit.
