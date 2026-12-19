### ChangeTracker

#### Verification Approach

The `ChangeTracker` unit is verified with unit tests in `Document/ChangeTrackerTests.cs`. The tracker works on
object-model values only, so the tests build dictionaries, arrays, and streams in memory and use the real `Objects`
units, whose containers carry the flags the tracker reads and clears; nothing is mocked. Loaded objects are simulated
by values marked unmodified and passed to `CollectChanges` as identity-value pairs.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- New objects receive consecutive numbers from the first free number with generation 0 and are found by lookup.
- Set objects hide every generation of their number, move the allocation past it, and leave other numbers to the
  loaded file; object 0, the largest number, null values, and a first number below 1 are refused.
- A closed tracker refuses additions with `ObjectDisposedException`.
- A discarded object is no longer found or saved, the next number is not reused, and an unknown identity, an entry of
  another generation, and a closed tracker do not make `Discard` throw.
- Marking clears every nested container including stream dictionaries; later nested edits are detected; references
  are not followed and cyclic values end the walk.
- The changes are the overlay and the edited loaded objects that are not replaced, in number order.

#### Test Scenarios

**ChangeTracker_Add_NewObjects_AllocatesConsecutiveNumbers**: two objects added to a tracker starting at 10 get
numbers 10 and 11 with generation 0, are found by lookup, and leave 12 as the next number. This scenario is tested by
`ChangeTracker_Add_NewObjects_AllocatesConsecutiveNumbers`.

**ChangeTracker_Set_ReplacedObject_HidesOtherGenerations** (boundary): object 50 generation 2 is found for its own
generation, is the null object for generation 0, does not decide object 4, and moves the next number to 51. This
scenario is tested by `ChangeTracker_Set_ReplacedObject_HidesOtherGenerations`.

**ChangeTracker_Set_InvalidArguments_Throw** (error path): object 0, `int.MaxValue`, null values, and a first number
of 0 are refused. This scenario is tested by `ChangeTracker_Set_InvalidArguments_Throw`.

**ChangeTracker_Constructor_NumberPastMaximum_AddThrowsInvalidOperationException** (boundary): trackers whose first free
number is one past `int.MaxValue` and is `int.MaxValue` both refuse an addition with `InvalidOperationException`, add
nothing, and keep `NextNumber` at the reserved `int.MaxValue`. This scenario is tested by
`ChangeTracker_Constructor_NumberPastMaximum_AddThrowsInvalidOperationException`.

**ChangeTracker_Close_LaterAdditions_ThrowObjectDisposedException** (error path): after `Close`, `Add` and `Set`
throw. This scenario is tested by `ChangeTracker_Close_LaterAdditions_ThrowObjectDisposedException`.

**ChangeTracker_Discard_AddedObject_RemovedWithoutRewindingNumbers**: of three objects added from number 5, discarding
the middle one removes it from the lookup and from the changes, the others stay, the next object gets number 8, and
the count and the next number show that nothing was rewound. This scenario is tested by
`ChangeTracker_Discard_AddedObject_RemovedWithoutRewindingNumbers`.

**ChangeTracker_Discard_UnknownReplacedAndClosed_IgnoredWithoutThrowing** (boundary): discarding an unknown number and
an entry that `Set` stored with another generation changes nothing, and discarding after `Close` removes the object
without throwing. This scenario is tested by `ChangeTracker_Discard_UnknownReplacedAndClosed_IgnoredWithoutThrowing`.

**ChangeTracker_IsModified_NestedEdit_DetectedAfterMarking**: a dictionary holding an array holding a dictionary is
clean after marking and modified after an entry is added to the innermost dictionary. This scenario is tested by
`ChangeTracker_IsModified_NestedEdit_DetectedAfterMarking`.

**ChangeTracker_IsModified_StreamDictionaryEdit_Detected**: a stream is clean after marking and modified after its
dictionary gains an entry. This scenario is tested by `ChangeTracker_IsModified_StreamDictionaryEdit_Detected`.

**ChangeTracker_IsModified_CyclicValue_Terminates** (boundary): an array that contains itself and a reference is
reported unmodified after marking, and a scalar is never modified. This scenario is tested by
`ChangeTracker_IsModified_CyclicValue_Terminates`.

**ChangeTracker_CollectChanges_OverlayAndEditedObjects_SortedByNumber**: of three loaded objects, the edited one and
the replacement of the third are reported with the new object, in number order, while the clean one and the edited
but replaced loaded value are not. This scenario is tested by
`ChangeTracker_CollectChanges_OverlayAndEditedObjects_SortedByNumber`.
