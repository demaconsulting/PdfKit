### Rc4

#### Verification Approach

The `Rc4` unit is verified with unit tests in `Security/Rc4Tests.cs`. The unit has no dependencies, so no mocking is
used. The expected values are external known answers: the key stream vectors of RFC 6229 for the 40-bit and 128-bit
keys (including offsets beyond 4 KiB) and the widely published plaintext examples ("Key"/"Plaintext" and
"Secret"/"Attack at dawn").

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The key stream matches RFC 6229 at every tested offset, and the published examples produce their ciphertexts.
- Applying the transform twice restores the data, and empty data yields empty output.
- A 256-byte key is accepted; empty and 257-byte keys are rejected with `ArgumentException`.

#### Test Scenarios

**Rc4_Transform_Rfc6229Key40Bits_MatchesKeyStream**: the key stream of key `0102030405` matches RFC 6229 at offsets
0, 16, 240, 256, 4080, and 4096. This scenario is tested by `Rc4_Transform_Rfc6229Key40Bits_MatchesKeyStream`.

**Rc4_Transform_Rfc6229Key128Bits_MatchesKeyStream**: the key stream of key `0102…10` matches RFC 6229 at offsets 0,
16, 240, and 256. This scenario is tested by `Rc4_Transform_Rfc6229Key128Bits_MatchesKeyStream`.

**Rc4_Transform_PublishedExamples_ProduceCiphertext**: two published key and plaintext pairs produce their
ciphertexts. This scenario is tested by `Rc4_Transform_PublishedExamples_ProduceCiphertext`.

**Rc4_Transform_AppliedTwice_RestoresData**: 1,000 bytes encrypted and decrypted with the same key are restored, and
the input is not modified. This scenario is tested by `Rc4_Transform_AppliedTwice_RestoresData`.

**Rc4_Transform_EmptyData_ReturnsEmpty** (boundary): no data yields no output. This scenario is tested by
`Rc4_Transform_EmptyData_ReturnsEmpty`.

**Rc4_Transform_KeyOf256Bytes_IsAccepted** (boundary): the longest key works. This scenario is tested by
`Rc4_Transform_KeyOf256Bytes_IsAccepted`.

**Rc4_Transform_InvalidKeyLength_ThrowsArgumentException** (error path): keys of 0 and 257 bytes are rejected. This
scenario is tested by `Rc4_Transform_InvalidKeyLength_ThrowsArgumentException`.
