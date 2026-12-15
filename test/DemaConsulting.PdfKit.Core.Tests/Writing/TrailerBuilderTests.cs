using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Unit tests for the TrailerBuilder unit.
/// </summary>
public class TrailerBuilderTests
{
    /// <summary>
    ///     A 32-byte digest whose bytes are 0, 1, 2, ..., 31.
    /// </summary>
    private static readonly byte[] Digest = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

    /// <summary>
    ///     Proves that a full-save trailer holds exactly /Size, /Root, /Info, and /ID, in that order.
    /// </summary>
    [Fact]
    public void TrailerBuilder_BuildFull_RootAndInfo_WritesOnlyDocumentEntries()
    {
        // Arrange: catalog and information references
        var root = new PdfReference(1, 0);
        var info = new PdfReference(5, 0);

        // Act: build with and without information
        var trailer = TrailerBuilder.BuildFull(root, info, 6, null, Digest);
        var withoutInfo = TrailerBuilder.BuildFull(root, null, 6, null, Digest);

        // Assert: the entries and their order
        Assert.Equal([PdfNames.Size, PdfNames.Root, PdfNames.Info, PdfNames.ID], trailer.Keys);
        Assert.Equal(6L, ((PdfInteger)trailer[PdfNames.Size]).Value);
        Assert.Same(root, trailer[PdfNames.Root]);
        Assert.Same(info, trailer[PdfNames.Info]);
        Assert.Equal([PdfNames.Size, PdfNames.Root, PdfNames.ID], withoutInfo.Keys);
    }

    /// <summary>
    ///     Proves that without a usable source identifier both parts are the first 16 digest bytes, in
    ///     hexadecimal form.
    /// </summary>
    [Fact]
    public void TrailerBuilder_BuildFull_NoExistingId_GeneratesBothPartsFromDigest()
    {
        // Arrange: no identifier, a one-string identifier, and an identifier of non-strings
        PdfArray[] invalid = [[new PdfString(new byte[16])], [new PdfInteger(1), new PdfInteger(2)]];

        // Act: build the trailers
        var generated = TrailerBuilder.BuildFull(new PdfReference(1, 0), null, 2, null, Digest);
        var fromInvalid = invalid.Select(id => TrailerBuilder.BuildFull(new PdfReference(1, 0), null, 2, id, Digest)).ToList();

        // Assert: both parts are the digest prefix, hexadecimal, for every case
        foreach (var id in fromInvalid.Prepend(generated).Select(trailer => Assert.IsType<PdfArray>(trailer[PdfNames.ID])))
        {
            Assert.Equal(2, id.Count);
            Assert.All(id, part =>
            {
                var text = Assert.IsType<PdfString>(part);
                Assert.Equal(Digest[..16], text.Bytes.ToArray());
                Assert.Equal(PdfStringFormat.Hexadecimal, text.Format);
            });
        }
    }

    /// <summary>
    ///     Proves that the permanent part of an existing two-string identifier is kept and the changing part is
    ///     new.
    /// </summary>
    [Fact]
    public void TrailerBuilder_BuildFull_ExistingId_KeepsPermanentPart()
    {
        // Arrange: an existing literal identifier
        var permanent = Enumerable.Repeat((byte)0xAA, 16).ToArray();
        PdfArray existing = [new PdfString(permanent), new PdfString(Enumerable.Repeat((byte)0xBB, 16).ToArray())];

        // Act: build the trailer
        var id = Assert.IsType<PdfArray>(TrailerBuilder.BuildFull(new PdfReference(1, 0), null, 2, existing, Digest)[PdfNames.ID]);

        // Assert: first part kept (written as hexadecimal), second part from the digest
        Assert.Equal(permanent, ((PdfString)id[0]).Bytes.ToArray());
        Assert.Equal(PdfStringFormat.Hexadecimal, ((PdfString)id[0]).Format);
        Assert.Equal(Digest[..16], ((PdfString)id[1]).Bytes.ToArray());
    }

    /// <summary>
    ///     Proves that an update trailer carries the document entries of the newest trailer, drops the
    ///     structural ones, and sets /Size, /Prev, and /ID, without changing the newest trailer.
    /// </summary>
    [Fact]
    public void TrailerBuilder_BuildIncremental_NewestTrailer_CarriesDocumentEntries()
    {
        // Arrange: a cross-reference stream dictionary used as the newest trailer
        var permanent = Enumerable.Repeat((byte)0x11, 16).ToArray();
        var newest = new PdfDictionary
        {
            { PdfNames.Type, PdfNames.XRef }, { PdfNames.Size, new PdfInteger(10) }, { PdfNames.Root, new PdfReference(1, 0) },
            { PdfNames.Info, new PdfReference(2, 0) }, { "Custom", new PdfInteger(7) }, { PdfNames.Prev, new PdfInteger(5) },
            { PdfNames.XRefStm, new PdfInteger(6) }, { PdfNames.W, new PdfArray() }, { PdfNames.Index, new PdfArray() },
            { PdfNames.Length, new PdfInteger(3) }, { PdfNames.Filter, PdfNames.FlateDecode },
            { PdfNames.DecodeParms, new PdfDictionary() }, { "DL", new PdfInteger(9) },
            { PdfNames.ID, new PdfArray { new PdfString(permanent), new PdfString(new byte[16]) } },
        };
        var before = newest.Count;

        // Act: build the update trailer
        var trailer = TrailerBuilder.BuildIncremental(newest, 12, 900, Digest);

        // Assert: the new section entries, the carried document entries, and the identifier
        Assert.Equal([PdfNames.Size, PdfNames.Prev, PdfNames.Root, PdfNames.Info, new PdfName("Custom"), PdfNames.ID], trailer.Keys);
        Assert.Equal(12L, ((PdfInteger)trailer[PdfNames.Size]).Value);
        Assert.Equal(900L, ((PdfInteger)trailer[PdfNames.Prev]).Value);
        var id = Assert.IsType<PdfArray>(trailer[PdfNames.ID]);
        Assert.Equal(permanent, ((PdfString)id[0]).Bytes.ToArray());
        Assert.Equal(Digest[..16], ((PdfString)id[1]).Bytes.ToArray());
        Assert.Equal(before, newest.Count);
    }

    /// <summary>
    ///     Proves that invalid arguments are refused.
    /// </summary>
    [Fact]
    public void TrailerBuilder_Build_InvalidArguments_Throws()
    {
        // Arrange: a catalog reference and a short digest
        var root = new PdfReference(1, 0);
        var shortDigest = new byte[15];

        // Act / Assert: each invalid argument is refused
        Assert.Throws<ArgumentException>(() => TrailerBuilder.BuildFull(root, null, 2, null, shortDigest));
        Assert.Throws<ArgumentOutOfRangeException>(() => TrailerBuilder.BuildFull(root, null, 0, null, Digest));
        Assert.Throws<ArgumentNullException>(() => TrailerBuilder.BuildFull(null!, null, 2, null, Digest));
        Assert.Throws<ArgumentOutOfRangeException>(() => TrailerBuilder.BuildIncremental([], 2, -1, Digest));
        Assert.Throws<ArgumentException>(() => TrailerBuilder.BuildIncremental([], 2, 0, shortDigest));
        Assert.Throws<ArgumentNullException>(() => TrailerBuilder.BuildIncremental(null!, 2, 0, Digest));
    }
}
