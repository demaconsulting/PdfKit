### ObjectStore

#### Verification Approach

The `ObjectStore` unit is verified with unit tests in `Document/ObjectStoreTests.cs`. The store integrates the parsing
and security units, so it is tested over real file bytes from the independent `PdfTestFileBuilder`, encrypted where
needed with the independent `PdfTestEncryptor`; the parsing and security units are real and nothing is mocked. Files
whose cross-reference entries must be crafted (a compressed object in the wrong stream, a stream inside itself) end
with an uncompressed cross-reference stream written by a helper in the test class. Hostile chains are run on a thread
with a 256 KB stack, and the stack check with the stack nearly exhausted, both through the `StackTestRunner` test
helper; a stack overflow would terminate the test process and so fail the run. The resource limits (the object
stream cache budget, the object stream decode limit, and the value budget) are exercised with small files through
the internal `Open` overload that takes the limits, sized from the decoded stream sizes the store itself reports.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Objects are found through the cross-reference data, cached as single instances, and null when free, missing, or
  stale.
- Compressed objects are loaded, including through `/Extends`.
- An encryption dictionary that cannot be read does not stop the document from opening: the store reports it as
  encrypted without details and with a reason, returns strings as stored, and refuses every stream except a
  cross-reference stream with the code `encryption.unreadable`; a wrong password and an unsupported security handler
  still throw.
- Wrong offsets fall back to the scan and mark the repair; objects that cannot be parsed are reported.
- Before any object is decrypted, an encrypted table with a wrong offset is checked against a scan: when the scan's
  trailer for the same root names another `/Encrypt` setting (none, or another dictionary), the store is built from the
  scan, whichever object has the wrong offset; the disagreement is recorded also when the file's table stays in use,
  and a sound encrypted table is opened as it is without a scan.
- Self-referencing lengths are read by searching for `endstream`; self-containing object streams are reported.
- A chain of 5000 streams whose lengths refer to the next stream is read completely without exhausting the stack,
  also on a 256 KB thread with every cross-reference offset wrong.
- Chains of object streams through indirect `/N`, with and without `/Extends`, end only in PDF exceptions on a 256 KB
  thread.
- A load is refused when the stack is nearly exhausted, and the refusal is not remembered.
- Failed objects and object streams fail again at once with the first error as the cause; loads that failed only
  because of a refusal are not remembered.
- Object streams are cached only within the cache budget, and objects beyond it are still loaded.
- The cache keeps the most recently used object stream, evicting the least recently used one and returning its header
  entries to the value budget, so the objects of one stream read in sequence decode it once; a well-formed document
  with more object streams than the cache holds loads every object with one decode of each stream.
- Once the object stream decodes of a document reach the decode limit, a load that needs a further decode is refused
  with `PdfFormatException` naming the resource limit, permanently, while the cached stream still serves its objects.
- A set of limits chosen by the caller applies to the document: the limit on one object stream, and the limit on the
  entries of a cross-reference section (a table beyond it is rebuilt by repair); negative limits are refused.
- The values parsed for a document stay within the value budget; an object beyond it is refused with a message naming
  the resource limit, and its units are returned.
- Missing or misleading cross-reference data is rebuilt, including compressed objects; files without a catalog are
  refused.
- Encrypted objects are decrypted once, the encryption dictionary stays clear, and a wrong password is refused.
- Unexpected exception types are classified for wrapping.
- Loaded objects are reported with their identities and without modification, also after decryption, and an edit
  made afterwards is visible; the original data, the highest object number, and the offset base are reported.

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

**ObjectStore_Open_WrongOffsetsAndLaterTrailerWithoutEncrypt_UsesScanWithoutEncryption** (error path): a readable table
with wrong offsets whose trailer names `/Encrypt`, followed by a bare trailer for the same root, opens as repaired and
not encrypted, records the disagreement, and its trailer has no `/Encrypt`. This scenario is tested by
`ObjectStore_Open_WrongOffsetsAndLaterTrailerWithoutEncrypt_UsesScanWithoutEncryption`.

**ObjectStore_Open_WrongOffsetsAndLaterTrailerWithOtherEncrypt_UsesScanEncryption** (error path): a readable table with
wrong offsets whose trailer names encryption dictionary 5, followed by a trailer for the same root naming dictionary
6, opens as repaired and encrypted with dictionary 6, and records the disagreement. This scenario is tested by
`ObjectStore_Open_WrongOffsetsAndLaterTrailerWithOtherEncrypt_UsesScanEncryption`.

**ObjectStore_Open_WrongOffsetOfLaterObjectAndLaterTrailerWithoutEncrypt_ReadsRecoveredObjectPlain** (error path): only
a page object has a wrong offset, so the catalog and the encryption dictionary load at their offsets; a later bare
trailer still makes the store plain, the page is loaded plain by the scan, and the disagreement is recorded. This
scenario is tested by
`ObjectStore_Open_WrongOffsetOfLaterObjectAndLaterTrailerWithoutEncrypt_ReadsRecoveredObjectPlain`.

**ObjectStore_Open_WrongOffsetsAndOlderTrailerWithoutEncrypt_KeepsTableAndRecordsConflict** (boundary): when the scan
decides the same encryption as the table (an older bare trailer disagrees), the store stays encrypted with the
table's dictionary and the disagreement is recorded. This scenario is tested by
`ObjectStore_Open_WrongOffsetsAndOlderTrailerWithoutEncrypt_KeepsTableAndRecordsConflict`.

**ObjectStore_Open_EncryptedFileWithCorrectOffsets_KeepsTableWithoutConflict** (boundary): a sound encrypted table with
a bare trailer after it opens as it is, not repaired and with no disagreement recorded. This scenario is tested by
`ObjectStore_Open_EncryptedFileWithCorrectOffsets_KeepsTableWithoutConflict`.

**ObjectStore_GetObject_DamagedObject_ThrowsPdfFormatException** (error path): an unterminated dictionary at its
correct offset is reported. This scenario is tested by `ObjectStore_GetObject_DamagedObject_ThrowsPdfFormatException`.

**ObjectStore_GetObject_FailedLoads_FailAgainWithFirstError** (error path): a damaged object requested twice, and two
objects inside an object stream whose header is invalid, are reported each time; the repeated requests carry the
first errors as their causes. This scenario is tested by `ObjectStore_GetObject_FailedLoads_FailAgainWithFirstError`.

**ObjectStore_GetObject_ObjectStreamIsNotAStream_FailsAgainWithFirstError** (error path): two objects whose
object stream entry names a plain string object are each reported as malformed, and the second request carries the
first error as its cause. This scenario is tested by
`ObjectStore_GetObject_ObjectStreamIsNotAStream_FailsAgainWithFirstError`.

**ObjectStore_GetObject_IndirectLengthChainBeyondLimit_FallsBackWithoutStackOverflow** (boundary): in a chain of 5000
streams, each with `/Length` referring to the next stream, the head is loaded on a worker within the timeout and every
stream reads its own data; the loads beyond the depth limit are refused and those streams are read up to `endstream`.
This scenario is tested by `ObjectStore_GetObject_IndirectLengthChainBeyondLimit_FallsBackWithoutStackOverflow`.

**ObjectStore_GetObject_LengthChainWithWrongOffsetsOnSmallStack_ReadsEveryStream** (boundary): a chain of 5000
streams, each with `/Length` referring to the next and every cross-reference offset 3 bytes too far, is opened and read
on a 256 KB thread; no exception escapes and every stream reads its own data. This scenario is tested by
`ObjectStore_GetObject_LengthChainWithWrongOffsetsOnSmallStack_ReadsEveryStream`.

**ObjectStore_GetObject_CountChainOnSmallStack_ReportsOnlyPdfExceptions** (error path): in a chain of 1000 object
streams, each counting its objects (`/N`) with an object of the next stream, every object is requested on a 256 KB
thread; only PDF exceptions occur, the head is refused, and the tail loads. This scenario is tested by
`ObjectStore_GetObject_CountChainOnSmallStack_ReportsOnlyPdfExceptions`.

**ObjectStore_GetObject_ExtendsAndCountChainOnSmallStack_ReportsOnlyPdfExceptions** (error path): as before, but each
object is found only by following `/Extends` into the next stream; only PDF exceptions occur on a 256 KB thread. This
scenario is tested by `ObjectStore_GetObject_ExtendsAndCountChainOnSmallStack_ReportsOnlyPdfExceptions`.

**ObjectStore_GetObject_StackNearlyExhausted_RefusesWithoutRemembering** (boundary): a load made with the stack nearly
exhausted is refused with `PdfFormatException`, and the same object then loads on a normal stack. This scenario is
tested by `ObjectStore_GetObject_StackNearlyExhausted_RefusesWithoutRemembering`.

**ObjectStore_GetObject_ObjectInsideRefusedChain_LoadsWhenRequestedLessDeeply** (error path): in a chain of 40 object
streams through indirect `/N`, the head fails because a load deeper than the limit is refused; an object in the middle
of the chain then loads, and so does the head. This scenario is tested by
`ObjectStore_GetObject_ObjectInsideRefusedChain_LoadsWhenRequestedLessDeeply`.

**ObjectStore_GetObject_ParsedValuesBeyondBudget_ThrowsPdfFormatException** (boundary): with a budget of 1000 units, a
compressed 2000-element array is refused while a small compressed array still loads, two direct 400-element arrays
load and a third is refused, the refusal names the resource limit, the charged units stay within the budget, and a
negative budget is refused. This scenario is tested by
`ObjectStore_GetObject_ParsedValuesBeyondBudget_ThrowsPdfFormatException`.

**ObjectStore_GetObject_ObjectStreamsBeyondCacheBudget_LoadsWithoutCaching** (boundary): the objects of two object
streams load identically with the default budget and with a zero budget; only the default budget keeps decoded
streams, decoding each once, while the zero budget decodes a stream again for each object, which counts against the
decode limit; a negative budget is refused. This scenario is tested by
`ObjectStore_GetObject_ObjectStreamsBeyondCacheBudget_LoadsWithoutCaching`.

**ObjectStore_Open_LimitsSet_StreamSizeAndSectionEntriesApply** (boundary): the default set of limits is the documented
one (512 MiB, 4 GiB, 16 Mi units, 512 MiB, 8,388,608 entries); with the limit on one object stream one byte below the
stream's decoded size its objects are refused and with the limit equal to the size they load; with an entry limit
below the entries of the cross-reference stream the table is rebuilt (the store reports repair) and still loads the
compressed object; negative limits are refused. This scenario is tested by
`ObjectStore_Open_LimitsSet_StreamSizeAndSectionEntriesApply`.

**ObjectStore_GetObject_ObjectStreamsBeyondCacheBudget_KeepsMostRecentlyUsedStream** (boundary): with a cache that
holds only one of two object streams and a decode limit of exactly one decode of each, an object of the first stream
and then every object of the second load; the second stream replaced the first in the cache, each was decoded once,
and the value budget holds 6 units (the first stream's header entries) less than a store with the default limits.
This scenario is tested by `ObjectStore_GetObject_ObjectStreamsBeyondCacheBudget_KeepsMostRecentlyUsedStream`.

**ObjectStore_GetObject_AlternatingObjectStreamsBeyondDecodeLimit_ThrowsPdfFormatException** (error path): with a
cache that holds only one of two object streams and a decode limit of two decodes of each, objects alternating
between the streams load four times; the fifth load, which needs a further decode, is refused with a message naming
the resource limit, a repeated request fails at once with the first refusal as its cause, an object of the stream
cached last still loads, the decoded total equals the limit, and a negative limit is refused. This scenario is tested
by `ObjectStore_GetObject_AlternatingObjectStreamsBeyondDecodeLimit_ThrowsPdfFormatException`.

**ObjectStore_GetObject_ManyObjectStreamsWithSmallCache_LoadsEveryObject**: nine object streams of seven objects are
read in file order through a cache that holds about two streams, with a decode limit of exactly one decode of each
stream; every object has its value, the decoded total is the sum of the stream sizes, and the cache stays within its
budget. This scenario is tested by `ObjectStore_GetObject_ManyObjectStreamsWithSmallCache_LoadsEveryObject`.

**ObjectStore_GetObject_LengthReferringToStream_FindsEndOfStream** (boundary): a stream whose `/Length` names itself
is read up to `endstream`. This scenario is tested by `ObjectStore_GetObject_LengthReferringToStream_FindsEndOfStream`.

**ObjectStore_GetObject_ObjectStreamContainingItself_ThrowsPdfFormatException** (error path): an object stream whose
entry says it is inside itself is reported within the timeout. This scenario is tested by
`ObjectStore_GetObject_ObjectStreamContainingItself_ThrowsPdfFormatException`.

**ObjectStore_Open_MissingCrossReference_RebuildsTable** (error path): a file without `startxref` opens as repaired,
without sections. This scenario is tested by `ObjectStore_Open_MissingCrossReference_RebuildsTable`.

**ObjectStore_Open_RepairedFileWithReplacedObject_ReportsRepairNote**: a file without cross-reference data that
defines an object twice opens as repaired with the later definition, and the store's internal `RepairNotes` holds one
note for the object. This scenario is tested by `ObjectStore_Open_RepairedFileWithReplacedObject_ReportsRepairNote`.

**ObjectStore_Open_RepairedFileWithReplacedObject_ExposesStructuredReplacement**: the same file also exposes one
structured replacement through the store's internal `RepairReplacements` with the object and the offsets of both
definitions, and no unrecorded replacements. This scenario is tested by
`ObjectStore_Open_RepairedFileWithReplacedObject_ExposesStructuredReplacement`.

**ObjectStore_Open_OverflowingGenerationWithBadCount_ResolvesKidAndReportsClamp**: the file of the pdf.js
`poppler-85140-0.pdf` shape opens as repaired, `3 0 R` resolves to the page that is written
`3 18446744073709551616 obj`, and the store lists the two clamps with the generations as written. This scenario is
tested by `ObjectStore_Open_OverflowingGenerationWithBadCount_ResolvesKidAndReportsClamp`.

**ObjectStore_GetObject_ClampedGenerationInSoundTable_NotesClampLazily**: with a sound classic table, the clamp of an
object written `4 70000 obj` is noted only when the object is loaded, once however often it is loaded again, the table
is not repaired, and the stamp that tells the document to refresh its issues increases by one. This scenario is tested
by `ObjectStore_GetObject_ClampedGenerationInSoundTable_NotesClampLazily`.

**ObjectStore_Open_RootWithoutPages_UsesCatalogWithPagesFromScan**: a sound table whose root, object 1, is an
information-like dictionary and whose catalog with a page tree is object 2 (the shape of the pdf.js file
`issue9418.pdf`) opens as repaired with object 2 as the catalog and as the trailer's root, no made catalog, and a
recorded fallback `catalog` that names the declared root `1 0 R` and the chosen object 2. This scenario is tested by
`ObjectStore_Open_RootWithoutPages_UsesCatalogWithPagesFromScan`.

**ObjectStore_Open_RootWithoutPages_UsesTopLevelPagesNode**: with no catalog at all, only a `/Type /Pages` node without
a `/Parent` (object 3), the store makes a catalog that names it, flags it as made, and records the fallback
`page-tree-root`. This scenario is tested by `ObjectStore_Open_RootWithoutPages_UsesTopLevelPagesNode`.

**ObjectStore_Open_RootNamesOtherGenerationOfCatalog_RecordsFallback** (boundary): a file with no cross-reference data
whose trailer names `1 1 R`, while the catalog is `1 0 obj`, uses the catalog `1 0` and records the fallback `catalog`
with the declared root `1 1 R`: the declared root is compared with the chosen object by number and generation, so the
repair is not hidden when only the generation differs. This scenario is tested by
`ObjectStore_Open_RootNamesOtherGenerationOfCatalog_RecordsFallback`.

**ObjectStore_Open_RootWithoutPagesAndNoAlternative_KeepsRoot** (boundary): a classic file whose only catalog has no
`/Pages` is opened with the table of the file (not repaired, one section), with its root kept and no fallback, so the
second scan changes nothing. This scenario is tested by `ObjectStore_Open_RootWithoutPagesAndNoAlternative_KeepsRoot`.

**ObjectStore_Open_RepairedRootWithoutPagesAndNoAlternative_KeepsRoot** (boundary): the same file without
cross-reference data keeps its root as the catalog, with no fallback and no made catalog. This scenario is tested by
`ObjectStore_Open_RepairedRootWithoutPagesAndNoAlternative_KeepsRoot`.

**ObjectStore_Open_RootInObjectStream_FallsBackToCompressedCatalog**: a catalog with a page tree stored in an object
stream replaces the information-like root and is recorded as a `catalog` fallback. This scenario is tested by
`ObjectStore_Open_RootInObjectStream_FallsBackToCompressedCatalog`.

**ObjectStore_Open_RootInObjectStream_FallsBackToCompressedPageTreeTop**: a page tree top stored in an object stream,
with no catalog, gets a made catalog and a `page-tree-root` fallback. This scenario is tested by
`ObjectStore_Open_RootInObjectStream_FallsBackToCompressedPageTreeTop`.

**ObjectStore_Open_DirectRootDictionaryWithPages_IsKeptWithoutFallback** (boundary): a trailer whose `/Root` is a direct
dictionary that names a page tree (the shape of `issue9105_other.pdf`) is the catalog as it is, with no fallback and no
made catalog. This scenario is tested by `ObjectStore_Open_DirectRootDictionaryWithPages_IsKeptWithoutFallback`.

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

**ObjectStore_Encryption_EncryptedAndPlainFiles_ReportsDetailsOrNull**: an RC4-128 file opened with the user and the
owner password reports RC4, 128 bits, and the credential used; a plain file reports null. This scenario is tested by
`ObjectStore_Encryption_EncryptedAndPlainFiles_ReportsDetailsOrNull`.

**ObjectStore_Open_WrongPassword_ThrowsPdfPasswordException** (error path): a wrong password is refused. This scenario
is tested by `ObjectStore_Open_WrongPassword_ThrowsPdfPasswordException`.

**ObjectStore_IsUnexpectedFailure_ExceptionKinds_ClassifiesFailures**: argument, index, cast, overflow, and
invalid-operation exceptions are unexpected; PDF exceptions, disposal, and out-of-memory are not. This scenario is
tested by `ObjectStore_IsUnexpectedFailure_ExceptionKinds_ClassifiesFailures`.

**ObjectStore_LoadedObjects_DecryptedObjects_ReportedUnmodified**: in an RC4-128 file, the decrypted dictionary 5 is
reported among the loaded objects as the instance returned, every loaded object is unmodified, and an entry added
afterwards marks it modified. The *ChangeTracker* unit, a documented dependency, reads the flags. This scenario is
tested by `ObjectStore_LoadedObjects_DecryptedObjects_ReportedUnmodified`.

**ObjectStore_Data_OpenedFile_ReportsOriginalBytesAndNumbering**: a file with objects 1, 2, and 7 reports its bytes,
7 as the highest number, and an offset base of 0. This scenario is tested by
`ObjectStore_Data_OpenedFile_ReportsOriginalBytesAndNumbering`.

**ObjectStore_Open_BrotliObjectStream_RepairedFile_OpensOnePage**: a file with no cross-reference data whose catalog,
page tree, and page are in an object stream compressed with `/BrotliDecode` is rebuilt by the repair scan
(`IsRepaired`), and the catalog and the page tree of the Brotli object stream are readable. This scenario is tested by
`ObjectStore_Open_BrotliObjectStream_RepairedFile_OpensOnePage`.

**ObjectStore_Open_EncryptNotReadable_OpensWithUnreadableEncryption** (error path): five files whose `/Encrypt` does not
lead to a readable dictionary (a dangling reference, a number, a string object, a dictionary without its password
entries, and a file with no cross-reference data whose dictionary object cannot be parsed, the shape of the pdf.js file
`PDFBOX-4352-0.pdf`) open; each store is encrypted, has a reason, has no encryption details, and finds its catalog and
page tree. This scenario is tested by `ObjectStore_Open_EncryptNotReadable_OpensWithUnreadableEncryption`.

**ObjectStore_GetObject_EncryptUnreadable_StreamThrowsAndStringsStayRaw** (error path): the plain content stream of such
a file is refused with the code `encryption.unreadable` every time it is requested, a string is returned as stored, and
a cross-reference stream loads. This scenario is tested by
`ObjectStore_GetObject_EncryptUnreadable_StreamThrowsAndStringsStayRaw`.

**ObjectStore_Open_ReadableEncryptionProblems_StillThrow** (error path): a wrong password for a readable RC4 dictionary
throws `PdfPasswordException`, and a dictionary that names the public-key handler throws
`PdfUnsupportedFeatureException`, so the leniency is not too broad. This scenario is tested by
`ObjectStore_Open_ReadableEncryptionProblems_StillThrow`.
