using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Unit tests for the PdfSaveOptions unit.
/// </summary>
public class PdfSaveOptionsTests
{
    /// <summary>
    ///     Proves that the defaults are a full save with a classic table, compressed streams, no object streams,
    ///     no encryption removal, and nothing tracked, and that they are valid.
    /// </summary>
    [Fact]
    public void PdfSaveOptions_Defaults_AreFullTableCompressedAndValid()
    {
        // Arrange / Act: default options
        var options = new PdfSaveOptions();

        // Assert: every default, and the combination is valid
        Assert.Equal(PdfSaveMode.Full, options.Mode);
        Assert.Equal(PdfCrossReferenceFormat.Table, options.CrossReferenceFormat);
        Assert.False(options.UseObjectStreams);
        Assert.True(options.CompressStreams);
        Assert.False(options.RemoveEncryption);
        Assert.Empty(options.TrackedObjects);
        options.Validate();
    }

    /// <summary>
    ///     Proves that valid combinations of options pass validation.
    /// </summary>
    [Fact]
    public void PdfSaveOptions_Validate_ValidCombinations_Pass()
    {
        // Arrange: compact full saves, an uncompressed copy, and an incremental save with tracked values
        PdfSaveOptions[] valid =
        [
            new() { CrossReferenceFormat = PdfCrossReferenceFormat.Stream, UseObjectStreams = true },
            new() { CrossReferenceFormat = PdfCrossReferenceFormat.Stream, CompressStreams = false, RemoveEncryption = true },
            new() { Mode = PdfSaveMode.Incremental, CompressStreams = false, TrackedObjects = [new PdfInteger(0)] },
        ];

        // Act / Assert: none throws
        Assert.All(valid, options => Assert.Null(Record.Exception(options.Validate)));
    }

    /// <summary>
    ///     Proves that invalid combinations of options are refused.
    /// </summary>
    [Fact]
    public void PdfSaveOptions_Validate_InvalidCombinations_ThrowsArgumentException()
    {
        // Arrange: object streams with a table, and full-save choices for an update
        PdfSaveOptions[] invalid =
        [
            new() { UseObjectStreams = true },
            new() { Mode = PdfSaveMode.Incremental, CrossReferenceFormat = PdfCrossReferenceFormat.Stream },
            new() { Mode = PdfSaveMode.Incremental, RemoveEncryption = true },
        ];

        // Act / Assert: each combination is refused when the options are used, and each single value that is undefined
        // or null is refused when it is set
        Assert.All(invalid, options => Assert.Throws<ArgumentException>(options.Validate));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfSaveOptions { Mode = (PdfSaveMode)7 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfSaveOptions { CrossReferenceFormat = (PdfCrossReferenceFormat)7 });
        Assert.Throws<ArgumentNullException>(() => new PdfSaveOptions { TrackedObjects = null! });
        Assert.Throws<ArgumentException>(() => new PdfSaveOptions { TrackedObjects = [null!] });
    }
}
