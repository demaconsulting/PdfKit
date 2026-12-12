## RevisionChangeAnalyzer

### Verification Approach

`RevisionChangeAnalyzer` is verified with unit tests in `RevisionChangeAnalyzerTests.cs`. The revisions are incremental
updates made with the PdfKitCore API (a documented dependency) by the test support, laid out like the updates of
signers, timestamp services, form fillers, annotators, and editors, without any cryptography. Fields are read with the
SignatureFieldReader unit. Nothing is mocked.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every kind of update is classified as specified, with its objects and fields listed.
- Identical rewrites are ignored; limits truncate as other changes; comparisons are structural.

### Test Scenarios

**RevisionChangeAnalyzer_AnalyzeRevision_UpdateKinds_Classified**: on the form document, a signature field and a second
one are signatures, a document timestamp is document security, a field value is form filling, a sticky note is
annotations, and page content, document information, an unreferenced object, a new text field, and a new signature
field whose value copies an earlier signature's byte range and contents or points at its dictionary are other changes.
This scenario is tested by `RevisionChangeAnalyzer_AnalyzeRevision_UpdateKinds_Classified`.

**RevisionChangeAnalyzer_AnalyzeRevision_SignatureAndFill_ListsObjectsAndFields**: a field value change lists one
modified object and the field name; a signature field lists two added objects, the modified containers, and the field.
This scenario is tested by `RevisionChangeAnalyzer_AnalyzeRevision_SignatureAndFill_ListsObjectsAndFields`.

**RevisionChangeAnalyzer_AnalyzeRevision_IdenticalRewrite_Ignored** (boundary): rewriting the catalog unchanged gives no
change. This scenario is tested by `RevisionChangeAnalyzer_AnalyzeRevision_IdenticalRewrite_Ignored`.

**RevisionChangeAnalyzer_Analyze_Limits_TruncatedAndCached** (boundary): with three later revisions and a limit of two,
two are analyzed and cached and the third is a truncated other change; a limit of one object truncates a revision. This
scenario is tested by `RevisionChangeAnalyzer_Analyze_Limits_TruncatedAndCached`.

**RevisionChangeAnalyzer_DeepEquals_Values_ComparedStructurally**: separate but equal dictionaries and streams match;
a different string, integer, number type, or stream byte does not; nesting past the limit is different. This scenario
is tested by `RevisionChangeAnalyzer_DeepEquals_Values_ComparedStructurally`.

**RevisionChangeAnalyzer_AnalyzeRevision_PermissionUpdates_Classified** (error path): a first certification that adds
its permissions with its own signature is signatures. These are other changes: permissions added by a later update
naming an earlier approval signature, a certification after another signature, permissions whose signature declares no
DocMDP transform, and a later update that removes a certification's permissions or redirects them to a later
signature. This scenario is tested by `RevisionChangeAnalyzer_AnalyzeRevision_PermissionUpdates_Classified`.

**RevisionChangeAnalyzer_AnalyzeRevision_DocMdpAddedToExistingPermissions_FirstCertification**: a first certification
whose update adds `/DocMDP` to permissions that already exist (an empty direct dictionary, an indirect one, and a direct
one with another entry) is signatures. This scenario is tested by
`RevisionChangeAnalyzer_AnalyzeRevision_DocMdpAddedToExistingPermissions_FirstCertification`.

**RevisionChangeAnalyzer_AnalyzeRevision_ObjectRedefinedAsNull_ModifiedAsOther** (error path): an update that redefines
a text field, a signature field, the value of a signed field, or a certification's signature as null reports one
modified object and classifies the update as other changes, rather than ignoring the null object. This scenario is
tested by `RevisionChangeAnalyzer_AnalyzeRevision_ObjectRedefinedAsNull_ModifiedAsOther`.

**RevisionChangeAnalyzer_AnalyzeRevision_ListReordered_Other** (error path): an update that reverses the form's field
list, or a page's annotation list, is other changes. This scenario is tested by
`RevisionChangeAnalyzer_AnalyzeRevision_ListReordered_Other`.

**RevisionChangeAnalyzer_AnalyzeRevision_ObjectLargerThanBudget_Truncated** (boundary): an update that changes one value
of a 500-value array is truncated, as other changes, under a budget of 50 values and complete under the default budget.
This scenario is tested by `RevisionChangeAnalyzer_AnalyzeRevision_ObjectLargerThanBudget_Truncated`.

**RevisionChangeAnalyzer_AnalyzeRevision_PageTreeCycle_Truncated** (error path): an update that lists the page tree
root among its own kids is truncated, as other changes, because the document reports a page tree cycle, while the same
update with an intact page tree is analyzed completely. This scenario is tested by
`RevisionChangeAnalyzer_AnalyzeRevision_PageTreeCycle_Truncated`.

**RevisionChangeAnalyzer_AnalyzeRevision_FreedGenerationOneObject_DetectedAsOther** (error path): a hand-written file
whose update frees an object of generation 1 reports the freed number and classifies the update as other changes. This
scenario is tested by `RevisionChangeAnalyzer_AnalyzeRevision_FreedGenerationOneObject_DetectedAsOther`. The update
kinds scenario also covers an appearance-only rewrite, which is other changes for an already-signed field and form
filling for an empty one.
