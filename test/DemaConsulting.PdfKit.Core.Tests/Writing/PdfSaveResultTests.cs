using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Unit tests for the PdfSaveResult unit (with PdfByteRange).
/// </summary>
public class PdfSaveResultTests
{
    /// <summary>
    ///     Proves that the result reports the values it was created with, as copies the creator cannot change.
    /// </summary>
    [Fact]
    public void PdfSaveResult_Properties_ReportWrittenLayout()
    {
        // Arrange: offsets and identities of a small update
        var offsets = new Dictionary<PdfObjectId, long> { [new PdfObjectId(3, 0)] = 400 };
        var ids = new Dictionary<PdfObjectId, PdfObjectId> { [new PdfObjectId(3, 0)] = new PdfObjectId(3, 0) };

        // Act: create the result, then change the source collections
        var result = new PdfSaveResult(900, 350, 700, true, offsets, ids, new Dictionary<PdfObject, List<(long Offset, long Length)>>());
        offsets.Clear();
        ids.Clear();

        // Assert: every value as given, unaffected by the later changes
        Assert.Equal(900, result.Length);
        Assert.Equal(350, result.StartOffset);
        Assert.Equal(700, result.CrossReferenceOffset);
        Assert.True(result.HasNewRevision);
        Assert.Equal(400, result.ObjectOffsets[new PdfObjectId(3, 0)]);
        Assert.Equal(new PdfObjectId(3, 0), result.ObjectIds[new PdfObjectId(3, 0)]);
    }

    /// <summary>
    ///     Proves that positions are looked up by reference identity and that untracked values have none.
    /// </summary>
    [Fact]
    public void PdfSaveResult_GetPositions_TrackedValue_ReturnsRangesByIdentity()
    {
        // Arrange: a tracked value written twice, and an equal but distinct instance
        var tracked = new PdfInteger(0);
        var equal = new PdfInteger(0);
        var positions = new Dictionary<PdfObject, List<(long Offset, long Length)>>(ReferenceEqualityComparer.Instance)
        {
            [tracked] = [(10, 1), (20, 1)],
        };

        // Act: create the result and look up both instances
        var result = new PdfSaveResult(30, 0, 25, true, new Dictionary<PdfObjectId, long>(), new Dictionary<PdfObjectId, PdfObjectId>(), positions);
        var found = result.GetPositions(tracked);
        var missing = result.GetPositions(equal);

        // Assert: both ranges for the tracked instance, none for the other, and null is refused
        Assert.Equal([new PdfByteRange(10, 1), new PdfByteRange(20, 1)], found);
        Assert.Empty(missing);
        Assert.Throws<ArgumentNullException>(() => result.GetPositions(null!));
    }

    /// <summary>
    ///     Proves that a byte range is a value with an offset and a length.
    /// </summary>
    [Fact]
    public void PdfSaveResult_PdfByteRange_ValueSemantics()
    {
        // Arrange / Act: two equal ranges and a different one
        var first = new PdfByteRange(5, 10);
        var second = new PdfByteRange(5, 10);
        var other = new PdfByteRange(5, 11);

        // Assert: value equality and the members
        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
        Assert.Equal(5, first.Offset);
        Assert.Equal(10, first.Length);
    }
}
