using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfLinearization unit: <see cref="PdfLinearization"/>, through
///     <see cref="PdfDocument.Linearization"/>.
/// </summary>
/// <remarks>
///     Each test writes a whole linearized PDF file in PDF syntax with <see cref="LinearizedTestFile"/>, a real
///     two-section layout, or a file that only looks linearized with <see cref="PdfTestFileBuilder"/>, so every entry that
///     affects the result is visible in the test, and reads it through the document.
/// </remarks>
public class PdfLinearizationTests
{
    /// <summary>
    ///     Proves that a linearized file reads with every parameter of its parameter dictionary, as two revisions, and is
    ///     valid, for a classic table and for cross-reference streams.
    /// </summary>
    /// <param name="useXrefStreams">Whether the file uses cross-reference streams.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfLinearization_Parameters_LinearizedFile_ReportsEveryValueAndIsValid(bool useXrefStreams)
    {
        // Arrange: four pages, a hint stream, and the first page given as page 2
        var file = new LinearizedTestFile { PageCount = 4, FirstPageIndex = 2, UseXrefStreams = useXrefStreams };
        var bytes = file.ToBytes();
        using var document = PdfDocument.Open(bytes);

        // Act
        var linearization = document.Linearization;

        // Assert: the fixture has the two sections of a linearized file, first-page section first
        Assert.False(document.IsRepaired);
        Assert.Equal(2, document.Revisions.Count);
        Assert.True(document.Revisions[1].CrossReferenceOffset < document.Revisions[0].CrossReferenceOffset);

        // Assert: every parameter, and a valid linearization
        Assert.NotNull(linearization);
        Assert.Equal(1.0, linearization.Version);
        Assert.Equal(bytes.Length, linearization.FileLength);
        Assert.Equal(7 + (useXrefStreams ? 1 : 0), linearization.FirstPageObjectNumber);
        Assert.Equal(2, linearization.FirstPageIndex);
        Assert.Equal(4, linearization.PageCount);
        Assert.True(linearization.HasHintStream);
        Assert.True(linearization.HasMatchingFileLength);
        Assert.False(linearization.HasLaterRevisions);
        Assert.True(linearization.IsValid);
        Assert.Equal(4, document.PageCount);
    }

    /// <summary>
    ///     Proves that the first page index defaults to 0 and that a file without an <c>/H</c> entry has no hint stream,
    ///     and is still valid.
    /// </summary>
    [Fact]
    public void PdfLinearization_Parameters_NoFirstPageIndexAndNoHint_UsesDefaults()
    {
        // Arrange
        using var document = new LinearizedTestFile { HasHintStream = false }.Open();

        // Act
        var linearization = document.Linearization;

        // Assert
        Assert.NotNull(linearization);
        Assert.Equal(0, linearization.FirstPageIndex);
        Assert.False(linearization.HasHintStream);
        Assert.True(linearization.IsValid);
    }

    /// <summary>
    ///     Proves that the version is read as the number written, and that an integer version reads the same way.
    /// </summary>
    /// <param name="text">The <c>/Linearized</c> value.</param>
    /// <param name="expected">The version.</param>
    [Theory]
    [InlineData("1.0", 1.0)]
    [InlineData("1", 1.0)]
    [InlineData("2.5", 2.5)]
    public void PdfLinearization_Parameters_VersionWritten_ReadAsNumber(string text, double expected)
    {
        // Arrange
        using var document = new LinearizedTestFile { Version = text }.Open();

        // Act and assert
        Assert.Equal(expected, document.Linearization?.Version);
    }

    /// <summary>
    ///     Proves that a first object without a usable length, first page object, or page count is not a
    ///     linearization, so the file reads as not linearized.
    /// </summary>
    /// <param name="key">The key left out of the parameter dictionary.</param>
    [Theory]
    [InlineData("L")]
    [InlineData("O")]
    [InlineData("N")]
    public void PdfLinearization_Detection_RequiredParameterMissing_ReadsAsNotLinearized(string key)
    {
        // Arrange
        using var document = new LinearizedTestFile { Omit = [key] }.Open();

        // Act and assert
        Assert.Null(document.Linearization);
    }

    /// <summary>
    ///     Proves that a first object whose parameters are not integers, is not a dictionary, or has no
    ///     <c>/Linearized</c> entry is not a linearization.
    /// </summary>
    /// <param name="firstObject">The first object of the file.</param>
    [Theory]
    [InlineData("<< /Linearized 1 /L (text) /O 4 /N 1 >>")]
    [InlineData("<< /Linearized 1 /L 100 /O 4 /N 1.5 >>")]
    [InlineData("<< /Linearized 1 /L 100 /O 0 /N 1 >>")]
    [InlineData("<< /Linearized 1 /L 100 /O 7 0 R /N 1 >>")]
    [InlineData("<< /Linearized (1) /L 100 /O 4 /N 1 >>")]
    [InlineData("<< /L 100 /O 4 /N 1 >>")]
    [InlineData("[ /Linearized 1 /L 100 /O 4 /N 1 ]")]
    [InlineData("<< /Linearized 1 /L 100")]
    public void PdfLinearization_Detection_FirstObjectNotAParameterDictionary_ReadsAsNotLinearized(string firstObject)
    {
        // Arrange: a file whose first object is the given one
        var bytes = new PdfTestFileBuilder()
            .Object(1, firstObject)
            .Object(2, "<< /Type /Catalog /Pages 3 0 R >>")
            .Object(3, "<< /Type /Pages /Kids [4 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(4, "<< /Type /Page /Parent 3 0 R >>")
            .ClassicXref("/Root 2 0 R")
            .Build();

        // Act: the file may be damaged, as the last case is, and is then repaired
        using var document = PdfDocument.Open(bytes);

        // Assert
        Assert.Null(document.Linearization);
    }

    /// <summary>
    ///     Proves that a linearization dictionary that is not the first object of the file does not count, that
    ///     ordinary files are not linearized, and that a document created in memory is not linearized.
    /// </summary>
    [Fact]
    public void PdfLinearization_Detection_OrdinaryAndCreatedAndLaterObject_ReadsAsNotLinearized()
    {
        // Arrange: a classic file, a file with cross-reference streams, a file whose second object looks like a parameter
        // dictionary, and a created document
        var classic = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        var streams = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .StreamXref(4, "/Root 1 0 R")
            .Build();
        var later = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .Object(4, "<< /Linearized 1 /L 100 /O 3 /N 1 >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var created = PdfDocument.Create();
        created.AddPage(PdfPageSize.A4);

        // Act and assert
        foreach (var bytes in new[] { classic, streams, later })
        {
            using var document = PdfDocument.Open(bytes);
            Assert.Null(document.Linearization);
        }

        Assert.Null(created.Linearization);
    }

    /// <summary>
    ///     Proves that bytes before the header and comment lines after it do not hide the parameter dictionary, and that
    ///     the length includes the bytes before the header.
    /// </summary>
    [Fact]
    public void PdfLinearization_Detection_JunkBeforeHeaderAndCommentLines_StillLinearized()
    {
        // Arrange: junk before the header (which shifts every offset) and two comment lines after it
        var file = new LinearizedTestFile { LeadingBytes = "JUNK BEFORE THE HEADER\r\n", CommentLines = "% one\n% two\n" };
        var bytes = file.ToBytes();
        using var document = PdfDocument.Open(bytes);

        // Act
        var linearization = document.Linearization;

        // Assert
        Assert.NotNull(linearization);
        Assert.Equal(bytes.Length, linearization.FileLength);
        Assert.True(linearization.IsValid);
    }

    /// <summary>
    ///     Proves that a recorded length that is one byte too long or too short no longer matches the file, so the
    ///     linearization is not valid, while the file is otherwise unchanged.
    /// </summary>
    /// <param name="delta">The amount added to the recorded length.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void PdfLinearization_Validity_RecordedLengthDiffers_NotMatchingAndNotValid(int delta)
    {
        // Arrange
        var file = new LinearizedTestFile { LengthDelta = delta };
        var bytes = file.ToBytes();
        using var document = PdfDocument.Open(bytes);

        // Act
        var linearization = document.Linearization;

        // Assert
        Assert.NotNull(linearization);
        Assert.Equal(bytes.Length + delta, linearization.FileLength);
        Assert.False(linearization.HasMatchingFileLength);
        Assert.False(linearization.HasLaterRevisions);
        Assert.False(linearization.IsValid);
    }

    /// <summary>
    ///     Proves that a byte added to the end of the file, as a transfer may add, makes the length differ and the
    ///     linearization not valid.
    /// </summary>
    [Fact]
    public void PdfLinearization_Validity_TrailingByteAppended_NotMatchingAndNotValid()
    {
        // Arrange: a valid file with one more line feed after its end-of-file marker
        var bytes = new LinearizedTestFile().ToBytes();
        using var valid = PdfDocument.Open(bytes);
        using var padded = PdfDocument.Open(bytes.Append((byte)'\n').ToArray());

        // Act and assert
        Assert.True(valid.Linearization?.IsValid);
        Assert.NotNull(padded.Linearization);
        Assert.False(padded.Linearization.HasMatchingFileLength);
        Assert.False(padded.Linearization.IsValid);
    }

    /// <summary>
    ///     Proves that a file with two sections in the ordinary order, original first in the file and update last, is not
    ///     valid even when its first object looks like a parameter dictionary and its recorded length is right.
    /// </summary>
    [Fact]
    public void PdfLinearization_Validity_TwoSectionsInOrdinaryOrder_NotValid()
    {
        // Arrange: the length is learned from a first build and written, with the same width, into a second
        var length = BuildOrdinaryRevisions(0).Length;
        var bytes = BuildOrdinaryRevisions(length);
        using var document = PdfDocument.Open(bytes);

        // Act
        var linearization = document.Linearization;

        // Assert: parameters and length are fine, the sections are in the wrong order
        Assert.Equal(2, document.Revisions.Count);
        Assert.NotNull(linearization);
        Assert.True(linearization.HasMatchingFileLength);
        Assert.False(linearization.HasLaterRevisions);
        Assert.False(linearization.IsValid);
    }

    /// <summary>
    ///     Proves that a damaged file that is repaired is not valid even when its recorded length matches, because its
    ///     cross-reference data cannot be trusted, and that a truncated file has the wrong length too.
    /// </summary>
    [Fact]
    public void PdfLinearization_Validity_RepairedFile_NotValid()
    {
        // Arrange: both startxref keywords are damaged without changing the length, and another file is cut short
        var bytes = new LinearizedTestFile().ToBytes();
        var damaged = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(bytes).Replace("startxref", new string('x', "startxref".Length), StringComparison.Ordinal));
        using var repaired = PdfDocument.Open(damaged);
        using var truncated = PdfDocument.Open(bytes.AsMemory(0, bytes.Length - 120));

        // Act and assert: the length matches the damaged file, but the file was repaired
        Assert.True(repaired.IsRepaired);
        Assert.NotNull(repaired.Linearization);
        Assert.True(repaired.Linearization.HasMatchingFileLength);
        Assert.False(repaired.Linearization.IsValid);

        // Assert: the truncated file has lost its end, so the length differs too
        Assert.True(truncated.IsRepaired);
        Assert.NotNull(truncated.Linearization);
        Assert.False(truncated.Linearization.HasMatchingFileLength);
        Assert.False(truncated.Linearization.IsValid);
    }

    /// <summary>
    ///     Proves that an encrypted linearized file reads the same as a plain one: the parameter dictionary has no strings,
    ///     so encryption does not matter.
    /// </summary>
    [Fact]
    public void PdfLinearization_Detection_EncryptedFile_ReadsWithoutDecryption()
    {
        // Arrange
        var bytes = new LinearizedTestFile { Encrypted = true }.ToBytes();
        using var document = PdfDocument.Open(bytes);

        // Act
        var linearization = document.Linearization;

        // Assert
        Assert.True(document.IsEncrypted);
        Assert.NotNull(linearization);
        Assert.Equal(bytes.Length, linearization.FileLength);
        Assert.True(linearization.IsValid);
    }

    /// <summary>
    ///     Proves that an incremental save of a linearized document, which appends a third section and changes the
    ///     length, gives a file whose linearization is not valid, while the document in memory still describes the file it
    ///     was opened from.
    /// </summary>
    /// <param name="useXrefStreams">Whether the file uses cross-reference streams.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfLinearization_Updates_IncrementalSave_NotValidAfterwards(bool useXrefStreams)
    {
        // Arrange: a valid linearized document with an edit
        var bytes = new LinearizedTestFile { UseXrefStreams = useXrefStreams }.ToBytes();
        using var document = PdfDocument.Open(bytes);
        Assert.True(document.Linearization?.IsValid);
        document.Info.Title = "Updated after linearization";

        // Act: save an incremental update and open the result
        var updated = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(updated);

        // Assert: the update follows the original bytes and adds a third section
        Assert.True(updated.AsSpan().StartsWith(bytes));
        Assert.Equal(3, reopened.Revisions.Count);

        // Assert: the recorded length is the old one, the update is reported, and the linearization is not valid
        var linearization = reopened.Linearization;
        Assert.NotNull(linearization);
        Assert.Equal(bytes.Length, linearization.FileLength);
        Assert.False(linearization.HasMatchingFileLength);
        Assert.True(linearization.HasLaterRevisions);
        Assert.False(linearization.IsValid);

        // Assert: the document that was saved still describes the file it was opened from
        Assert.True(document.Linearization?.IsValid);
    }

    /// <summary>
    ///     Proves that a full save rewrites the file without a linearization dictionary, so the saved file is not
    ///     linearized.
    /// </summary>
    [Fact]
    public void PdfLinearization_Updates_FullSave_SavedFileNotLinearized()
    {
        // Arrange
        using var document = new LinearizedTestFile().Open();
        Assert.NotNull(document.Linearization);

        // Act
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert
        Assert.Null(saved.Linearization);
        Assert.Equal(3, saved.PageCount);
    }

    /// <summary>
    ///     Proves that the linearization is read once and returned again, and that reading a disposed document throws.
    /// </summary>
    [Fact]
    public void PdfLinearization_Property_CachedAndDisposed_SameInstanceThenThrows()
    {
        // Arrange
        using var document = new LinearizedTestFile().Open();

        // Act and assert: the same instance twice
        var first = document.Linearization;
        Assert.NotNull(first);
        Assert.Same(first, document.Linearization);

        // Assert: a disposed document refuses the property
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => document.Linearization);
    }

    /// <summary>
    ///     Writes a file with two revisions in the ordinary order whose first object is a parameter dictionary.
    /// </summary>
    /// <param name="length">The length to record, with ten digits.</param>
    /// <returns>The bytes.</returns>
    private static byte[] BuildOrdinaryRevisions(int length) =>
        new PdfTestFileBuilder()
            .Object(1, $"<< /Linearized 1 /L {length.ToString("D10", CultureInfo.InvariantCulture)} /O 4 /N 1 >>")
            .Object(2, "<< /Type /Catalog /Pages 3 0 R >>")
            .Object(3, "<< /Type /Pages /Kids [4 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(4, "<< /Type /Page /Parent 3 0 R >>")
            .ClassicXref("/Root 2 0 R")
            .Object(5, "<< /Note (an update) >>")
            .ClassicXref("/Root 2 0 R")
            .Build();
}
