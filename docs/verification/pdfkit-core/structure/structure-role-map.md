### StructureRoleMap

#### Verification Approach

The internal `StructureRoleMap` unit is verified with unit tests in `Structure/StructureRoleMapTests.cs`. Role maps
and namespace dictionaries are built from object-model values over the in-memory `TestObjectResolver`, and namespaces
are created directly, so the resolution is tested without a document.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The PDF 1.7 and PDF 2.0 standard sets and heading levels are recognized.
- Chains of the role map resolve to standard types; standard types resolve to themselves; unmapped types have none.
- PDF 2.0 namespace role maps are followed by name and by array.
- Cycles and chains longer than 32 mappings give no standard type and report a cycle.

#### Test Scenarios

**StructureRoleMap_IsStandardType_Pdf17AndPdf2Sets**: `P` and `H6` are standard in both sets, `H7` and `Aside` only in
PDF 2.0, `Heading1` and `H0` in neither; `H7` has level 7, `H` and `H0` none; `H2147483647` is a PDF 2.0 heading of
level `Int32.MaxValue`, while `H2147483648`, `H99999999999`, and `H01` have no level. This scenario is tested by
`StructureRoleMap_IsStandardType_Pdf17AndPdf2Sets`.

**StructureRoleMap_Resolve_CustomChain_ReturnsStandardType**: `Title` to `Heading1` to `H1` (indirect) resolves to
`H1`; `P` remapped to `Span` stays `P`; an unknown type has none and is not a cycle. This scenario is tested by
`StructureRoleMap_Resolve_CustomChain_ReturnsStandardType`.

**StructureRoleMap_Resolve_Pdf2Namespace_FollowsRoleMapNS**: a custom namespace maps `Chapter` to `[Aside pdf2]` and
`Para` to `P`; `Title` is standard only in the PDF 2.0 namespace. This scenario is tested by
`StructureRoleMap_Resolve_Pdf2Namespace_FollowsRoleMapNS`.

**StructureRoleMap_Resolve_Cycle_ReturnsNullAndReportsCycle** (error path): `A` to `B` to `A` gives none and a cycle,
also from the memo. This scenario is tested by `StructureRoleMap_Resolve_Cycle_ReturnsNullAndReportsCycle`.

**StructureRoleMap_Resolve_ChainLongerThanLimit_ReturnsNull** (boundary): a chain of 32 mappings resolves to `P`; 33 is
cut as a cycle. This scenario is tested by `StructureRoleMap_Resolve_ChainLongerThanLimit_ReturnsNull`.
