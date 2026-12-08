### ObjectStore

#### Verification Approach

The `ObjectStore` unit is verified with unit tests in `Document/ObjectStoreTests.cs`. The store integrates the parsing
and security units, so it is tested over real file bytes from the independent `PdfTestFileBuilder`, encrypted where
needed with the independent `PdfTestEncryptor`; the parsing and security units are real and nothing is mocked. Files
whose cross-reference entries must be crafted (a compressed object in the wrong stream, a stream inside itself) end
with an uncompressed cross-reference stream written by a helper in the test class.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Objects are found through the cross-reference data, cached as single instances, and null when free, missing, or
  stale.
- Compressed objects are loaded, including through `/Extends`.
- Wrong offsets fall back to the scan and mark the repair; objects that cannot be parsed are reported.
- Self-referencing lengths are read by searching for `endstream`; self-containing object streams are reported.
- A chain of 5000 streams whose lengths refer to the next stream is read completely without exhausting the stack.
- Failed objects and object streams fail again at once with the first error as the cause.
- Object streams are cached only within the cache budget, and objects beyond it are still loaded.
- Missing or misleading cross-reference data is rebuilt, including compressed objects; files without a catalog are
  refused.
- Encrypted objects are decrypted once, the encryption dictionary stays clear, and a wrong password is refused.
- Unexpected exception types are classified for wrapping.

#### Test Scenarios

**ObjectStore_Open_ClassicFile_FindsCatalogAndLoadsObjects**: a well-formed file opens with its catalog, one section,
and no repair or encryption. This scenario is tested by `ObjectStore_Open_ClassicFile_FindsCatalogAndLoadsObjects`.

**ObjectStore_GetObject_RepeatedCalls_ReturnsCachedInstance**: a changed dictionary is returned again with the change.
This scenario is tested by `ObjectStore_GetObject_RepeatedCalls_ReturnsCachedInstance`.

**ObjectStore_GetObject_FreeMissingOrStaleGeneration_ReturnsNull** (boundary): the free head, a number beyond the
table, and a wrong generation are null. This scenario is tested by
`ObjectStore_GetObject_FreeMissingOrStaleGeneration_ReturnsNull`.

**ObjectStore_GetObject_CompressedObjects_LoadsFromObjectStream**: a dictionary and a string are read from an object
stream. This scenario is tested by `ObjectStore_GetObject_CompressedObjects_LoadsFromObjectStream`.

**ObjectStore_GetObject_ObjectInExtendedStream_FollowsExtends**: an entry naming a stream that only extends the one
holding the object finds it. This scenario is tested by `ObjectStore_GetObject_ObjectInExtendedStream_FollowsExtends`.

**ObjectStore_GetObject_WrongOffset_FallsBackToScan** (error path): an entry pointing into the header still loads the
object, and the store then reports a repair. This scenario is tested by
`ObjectStore_GetObject_WrongOffset_FallsBackToScan`.

**ObjectStore_GetObject_DamagedObject_ThrowsPdfFormatException** (error path): an unterminated dictionary at its
correct offset is reported. This scenario is tested by `ObjectStore_GetObject_DamagedObject_ThrowsPdfFormatException`.

**ObjectStore_GetObject_FailedLoads_FailAgainWithFirstError** (error path): a damaged object requested twice, and two
objects inside an object stream whose header is invalid, are reported each time; the repeated requests carry the
first errors as their causes. This scenario is tested by `ObjectStore_GetObject_FailedLoads_FailAgainWithFirstError`.

**ObjectStore_GetObject_IndirectLengthChainBeyondLimit_FallsBackWithoutStackOverflow** (boundary): in a chain of 5000
streams, each with `/Length` referring to the next stream, the head is loaded on a worker within the timeout and every
stream reads its own data; the loads beyond the depth limit are refused and those streams are read up to `endstream`.
This scenario is tested by `ObjectStore_GetObject_IndirectLengthChainBeyondLimit_FallsBackWithoutStackOverflow`.

**ObjectStore_GetObject_ObjectStreamsBeyondCacheBudget_LoadsWithoutCaching** (boundary): the objects of two object
streams load identically with the default budget and with a zero budget; only the default budget keeps decoded
streams, and a negative budget is refused. This scenario is tested by
`ObjectStore_GetObject_ObjectStreamsBeyondCacheBudget_LoadsWithoutCaching`.

**ObjectStore_GetObject_LengthReferringToStream_FindsEndOfStream** (boundary): a stream whose `/Length` names itself
is read up to `endstream`. This scenario is tested by `ObjectStore_GetObject_LengthReferringToStream_FindsEndOfStream`.

**ObjectStore_GetObject_ObjectStreamContainingItself_ThrowsPdfFormatException** (error path): an object stream whose
entry says it is inside itself is reported within the timeout. This scenario is tested by
`ObjectStore_GetObject_ObjectStreamContainingItself_ThrowsPdfFormatException`.

**ObjectStore_Open_MissingCrossReference_RebuildsTable** (error path): a file without `startxref` opens as repaired,
without sections. This scenario is tested by `ObjectStore_Open_MissingCrossReference_RebuildsTable`.

**ObjectStore_Open_RootWithoutCatalog_RebuildsTable** (error path): a readable table whose root is missing is replaced
by the scan, which finds the catalog. This scenario is tested by `ObjectStore_Open_RootWithoutCatalog_RebuildsTable`.

**ObjectStore_Open_RepairedFileWithObjectStream_FindsCompressedObjects**: the fixture with a compressed page and no
cross-reference data finds the page. This scenario is tested by
`ObjectStore_Open_RepairedFileWithObjectStream_FindsCompressedObjects`.

**ObjectStore_Open_NoCatalog_ThrowsPdfFormatException** (error path): a file without objects and a file whose root is
not a dictionary are refused. This scenario is tested by `ObjectStore_Open_NoCatalog_ThrowsPdfFormatException`.

**ObjectStore_GetObject_EncryptedFile_DecryptsEachObjectOnce**: in an RC4-128 file a stream, a string, and a string
inside an encrypted object stream decrypt to their plain text, and the encryption dictionary is unchanged. This
scenario is tested by `ObjectStore_GetObject_EncryptedFile_DecryptsEachObjectOnce`.

**ObjectStore_Open_WrongPassword_ThrowsPdfPasswordException** (error path): a wrong password is refused. This scenario
is tested by `ObjectStore_Open_WrongPassword_ThrowsPdfPasswordException`.

**ObjectStore_IsUnexpectedFailure_ExceptionKinds_ClassifiesFailures**: argument, index, cast, overflow, and
invalid-operation exceptions are unexpected; PDF exceptions, disposal, and out-of-memory are not. This scenario is
tested by `ObjectStore_IsUnexpectedFailure_ExceptionKinds_ClassifiesFailures`.
