### DecodeOutput

#### Verification Approach

The `DecodeOutput` unit is verified with unit tests in `Filters/DecodeOutputTests.cs`. The unit has no dependencies
beyond the exception types and its own array pool, so nothing is mocked. The tests write known bytes, and compare
output that spans several chunks with a plain list computed in parallel.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Bytes written singly, as spans, in place, and by back-reference come back in order, including output that spans more
  than two chunks with back-references at the largest distance.
- Output of exactly the limit is accepted and one byte more is refused with `PdfFormatException`.
- With a sink, every output byte reaches the sink in order, including across chunk boundaries.
- Disposing twice does not throw.
- After a 64 MiB decode the pool has kept at most about 16 MiB: a repeat allocates the rest anew.

#### Test Scenarios

**DecodeOutput_ToArray_WrittenBytesSpansAndReservedSpans_ReturnsAllInOrder**: a byte, a span, and a reserved span are
returned in order. This scenario is tested by
`DecodeOutput_ToArray_WrittenBytesSpansAndReservedSpans_ReturnsAllInOrder`.

**DecodeOutput_Copy_OverlappingAndNonOverlapping_RepeatsEarlierOutput** (boundary): a copy at distance 2 of five bytes
repeats the most recent bytes, and a non-overlapping copy repeats earlier output. This scenario is tested by
`DecodeOutput_Copy_OverlappingAndNonOverlapping_RepeatsEarlierOutput`.

**DecodeOutput_Copy_AcrossChunkBoundaries_MatchesReference** (boundary): 45 blocks of 60,000 bytes, each followed by
twenty 258-byte copies at distance 32,768 (2.6 MiB in all), equal a plain list built in parallel. This scenario is
tested by `DecodeOutput_Copy_AcrossChunkBoundaries_MatchesReference`.

**DecodeOutput_Write_AtAndBeyondLimit_AcceptsLimitAndRefusesMore** (error path): four bytes with a limit of four are
kept, one more byte and a reservation of one byte are refused, and the error names the filter and the limit. This
scenario is tested by `DecodeOutput_Write_AtAndBeyondLimit_AcceptsLimitAndRefusesMore`.

**DecodeOutput_Flush_WithSink_DeliversAllBytesInOrderWithoutRetention** (boundary): the 45 blocks and long-distance
copies of the chunk-boundary scenario go to a sink: it receives exactly the reference bytes in order, in pieces of at
most one chunk with a delivery before the final flush, and `ToArray` is refused. This scenario is tested by
`DecodeOutput_Flush_WithSink_DeliversAllBytesInOrderWithoutRetention`.

**DecodeOutput_Flush_WithoutSink_KeepsOutput**: flushing an output without a sink changes nothing. This scenario is
tested by `DecodeOutput_Flush_WithoutSink_KeepsOutput`.

**DecodeOutput_Dispose_CalledTwice_DoesNotThrow** (boundary): an output holding 60,000 bytes is disposed twice. This
scenario is tested by `DecodeOutput_Dispose_CalledTwice_DoesNotThrow`.

**DecodeOutput_GetSpan_FillToLimit_KeepsAllBytesAndRefusesNext** (regression, not linked to a requirement): an output
filled to an 8 MiB limit in 4 KiB steps keeps every byte in order across chunks, reports the limit error code on one
more byte, and returns exactly the limit. This scenario is tested by
`DecodeOutput_GetSpan_FillToLimit_KeepsAllBytesAndRefusesNext`.

**DecodeOutput_Dispose_LargeDecode_RetainsOnlyBoundedChunks** (boundary): an output of marked bytes is filled to a
64 MiB limit and disposed; renting 1 MiB chunks from the pool afterwards finds at most `MaxPooledPerBucket` chunks that
still hold the marker, because the private pool returned only its bounded share of the chunks (an unbounded pool would
serve nearly all of them). The test asserts the observable contents of the pool's arrays, not allocation counts. This
scenario is tested by `DecodeOutput_Dispose_LargeDecode_RetainsOnlyBoundedChunks`.
