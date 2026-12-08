### TrailerBuilder

#### Verification Approach

The `TrailerBuilder` unit is verified with unit tests in `Writing/TrailerBuilderTests.cs`. The unit has no
dependencies beyond the object model, so no mocking is used. A fixed 32-byte digest (bytes 0 to 31) makes every
identifier predictable.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Full-save trailers hold exactly `/Size`, `/Root`, optional `/Info`, and `/ID`.
- Update trailers carry the document entries, drop the structural entries, and set `/Size`, `/Prev`, and `/ID`
  without changing the newest trailer.
- Identifiers are hexadecimal, generated from the digest prefix, and keep a valid permanent part.
- Invalid arguments are refused.

#### Test Scenarios

**TrailerBuilder_BuildFull_RootAndInfo_WritesOnlyDocumentEntries**: trailers built with and without information hold
exactly the expected keys in order. This scenario is tested by
`TrailerBuilder_BuildFull_RootAndInfo_WritesOnlyDocumentEntries`.

**TrailerBuilder_BuildFull_NoExistingId_GeneratesBothPartsFromDigest** (boundary): with no identifier, a one-string
identifier, and an identifier of integers, both parts are the first 16 digest bytes in hexadecimal form. This scenario
is tested by `TrailerBuilder_BuildFull_NoExistingId_GeneratesBothPartsFromDigest`.

**TrailerBuilder_BuildFull_ExistingId_KeepsPermanentPart**: a literal two-string identifier keeps its first part,
rewritten in hexadecimal form, and gets a new second part. This scenario is tested by
`TrailerBuilder_BuildFull_ExistingId_KeepsPermanentPart`.

**TrailerBuilder_BuildIncremental_NewestTrailer_CarriesDocumentEntries**: a cross-reference stream dictionary with
every structural key, document entries, a private key, and an identifier gives an update trailer with `/Size`,
`/Prev`, the document and private entries, and an identifier keeping the permanent part; the newest trailer is
unchanged. This scenario is tested by `TrailerBuilder_BuildIncremental_NewestTrailer_CarriesDocumentEntries`.

**TrailerBuilder_Build_InvalidArguments_Throws** (error path): a short digest, a zero size, a null root, a negative
previous offset, and a null newest trailer are refused. This scenario is tested by
`TrailerBuilder_Build_InvalidArguments_Throws`.
