using System.Security.Cryptography;
using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the SignatureByteRange unit: placeholders, patching, digests, and byte range checks.
/// </summary>
/// <remarks>
///     Placeholders are saved with the PdfKitCore document and save API (a documented dependency); checks run on files
///     signed by the library and changed in place.
/// </remarks>
public class SignatureByteRangeTests
{
    /// <summary>
    ///     Proves that the placeholders are written with fixed lengths and patched in place, so the file reopens with the
    ///     byte range values and covers everything except the contents string.
    /// </summary>
    [Fact]
    public void SignatureByteRange_Patch_SavedPlaceholders_CoversAllButContents()
    {
        // Arrange: a document with a dictionary holding both placeholders
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var contents = SignatureByteRange.CreateContentsPlaceholder(1024);
        var byteRange = SignatureByteRange.CreateByteRangePlaceholder();
        document.Catalog["Sig"] = document.AddObject(new PdfDictionary { ["Contents"] = contents, ["ByteRange"] = byteRange });
        using var buffer = new MemoryStream();
        var saved = document.Save(buffer, new PdfSaveOptions { Mode = PdfSaveMode.Incremental, TrackedObjects = [contents, byteRange] });
        var file = buffer.ToArray();
        var contentsRange = Assert.Single(saved.GetPositions(contents));
        var byteRangeRange = Assert.Single(saved.GetPositions(byteRange));

        // Act: patch the byte range and write a value
        var values = SignatureByteRange.Patch(file, contentsRange, byteRangeRange);
        SignatureByteRange.WriteContents(file, contentsRange, [0xAB, 0xCD]);
        using var reopened = PdfDocument.Open(file);
        var dictionary = reopened.Resolve<PdfDictionary>(reopened.Catalog["Sig"])!;

        // Assert: fixed lengths, the values read back, the contents, and the coverage
        Assert.Equal(2050, contentsRange.Length);
        Assert.Equal(45, byteRangeRange.Length);
        Assert.Equal(1024, SignatureByteRange.Capacity(contentsRange));
        Assert.Equal(values, dictionary.Get<PdfArray>("ByteRange")!.Select(item => ((PdfInteger)item).Value));
        Assert.Equal([0L, contentsRange.Offset, contentsRange.Offset + contentsRange.Length, file.Length - (contentsRange.Offset + contentsRange.Length)], values);
        Assert.Equal(new byte[] { 0xAB, 0xCD }, dictionary.Get<PdfString>("Contents")!.Bytes.Span[..2].ToArray());
        Assert.False(reopened.IsRepaired);
        Assert.Throws<ArgumentException>(() => SignatureByteRange.WriteContents(file, contentsRange, new byte[1025]));
    }

    /// <summary>
    ///     Proves that the digest of a byte range is the digest of its two parts joined, and that the signed bytes are
    ///     those parts.
    /// </summary>
    [Fact]
    public void SignatureByteRange_Digest_TwoRanges_MatchesConcatenation()
    {
        // Arrange: ten bytes with a gap from 3 to 6
        var file = Encoding.ASCII.GetBytes("abc<00>xyz");
        long[] values = [0, 3, 7, 3];

        // Act: digest and extract
        var digest = SignatureByteRange.Digest(file, values, HashAlgorithmName.SHA256);
        var signed = SignatureByteRange.GetSignedBytes(file, values);

        // Assert: the two parts joined
        var joined = Encoding.ASCII.GetBytes("abc" + "xyz");
        Assert.Equal(joined, signed);
        Assert.Equal(SHA256.HashData(joined), digest);
    }

    /// <summary>
    ///     Proves that the byte range of a signed file is valid, ends at its revision, and yields the CMS trimmed to its
    ///     encoded length.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SignatureByteRange_Check_SignedFile_FindsRevisionAndContents()
    {
        // Arrange: a signed file and its revisions
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        using var document = PdfDocument.Open(signed);
        var signature = FindSignature(document);

        // Act: check the byte range
        var check = SignatureByteRange.Check(signed, signature.Get("ByteRange"), document.Revisions, 1_048_576);

        // Assert: valid, covering revision 1 and the whole file, with the CMS bytes only
        Assert.True(check.IsValid, check.Problem);
        Assert.Equal(1, check.CoveredRevisionIndex);
        Assert.True(check.CoversWholeFile);
        Assert.Equal(0x30, check.Contents![0]);
        Assert.True(check.Contents.Length < signature.Get<PdfString>("Contents")!.Bytes.Length);
        Assert.True(signature.Get<PdfString>("Contents")!.Bytes.Span.StartsWith(check.Contents));
    }

    /// <summary>
    ///     Proves that malformed byte ranges are reported invalid with a problem.
    /// </summary>
    /// <param name="text">The byte range as PDF text, with A and B standing for the real gap offsets and L for the length.</param>
    [Theory]
    [InlineData("5")]
    [InlineData("[0 A B]")]
    [InlineData("[0 -1 B 5]")]
    [InlineData("[1 A B 5]")]
    [InlineData("[0 B A 5]")]
    [InlineData("[0 A B L]")]
    [InlineData("[0 0 B 5]")]
    [InlineData("[0 A A 5]")]
    public void SignatureByteRange_Check_MalformedValues_Invalid(string text)
    {
        // Arrange: a small file with a hexadecimal string at offsets 4 to 10, and the byte range value
        var file = Encoding.ASCII.GetBytes("%PDF<00AB>tail%%EOF\n");
        var value = Parse(text.Replace("A", "4", StringComparison.Ordinal).Replace("B", "10", StringComparison.Ordinal)
            .Replace("L", file.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));

        // Act: check
        var check = SignatureByteRange.Check(file, value, [], 1024);

        // Assert: invalid with a description
        Assert.False(check.IsValid);
        Assert.NotNull(check.Problem);
    }

    /// <summary>
    ///     Proves that a gap that is not one hexadecimal string, or larger than the limit, is reported invalid.
    /// </summary>
    [Fact]
    public void SignatureByteRange_Check_GapNotContentsOrTooLarge_Invalid()
    {
        // Arrange: files with a non-hex gap, a gap not at the string, and a valid one
        var nonHex = Encoding.ASCII.GetBytes("%PDF<00ZB>tail");
        var valid = Encoding.ASCII.GetBytes("%PDF<00AB>tail");
        var range = Parse("[0 4 10 4]");
        var shifted = Parse("[0 3 10 4]");

        // Act: check each, the valid one with a limit of zero bytes
        var hex = SignatureByteRange.Check(nonHex, range, [], 1024);
        var notString = SignatureByteRange.Check(valid, shifted, [], 1024);
        var tooLarge = SignatureByteRange.Check(valid, range, [], 1);
        var accepted = SignatureByteRange.Check(valid, range, [], 1024);

        // Assert: the first three invalid; the last valid (no revisions, ends at the end of the file)
        Assert.False(hex.IsValid);
        Assert.False(notString.IsValid);
        Assert.False(tooLarge.IsValid);
        Assert.True(accepted.IsValid);
        Assert.Equal(new byte[] { 0x00, 0xAB }, accepted.Contents);
    }

    /// <summary>
    ///     Proves that a byte range ending before the end-of-line after <c>%%EOF</c> still finds its revision, and one
    ///     ending elsewhere does not.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SignatureByteRange_Check_RevisionBoundary_WithAndWithoutEndOfLine()
    {
        // Arrange: a signed file whose byte range is checked against shortened ends
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), TestCertificates.Signer(), cancellationToken: TestContext.Current.CancellationToken);
        using var document = PdfDocument.Open(signed);
        var values = FindSignature(document).Get<PdfArray>("ByteRange")!.Select(item => ((PdfInteger)item).Value).ToArray();
        var withoutEol = Parse($"[0 {values[1]} {values[2]} {values[3] - 1}]");
        var elsewhere = Parse($"[0 {values[1]} {values[2]} {values[3] - 3}]");

        // Act: check both
        var boundary = SignatureByteRange.Check(signed, withoutEol, document.Revisions, 1_048_576);
        var notBoundary = SignatureByteRange.Check(signed, elsewhere, document.Revisions, 1_048_576);

        // Assert: the first finds revision 1 without covering the whole file; the second is invalid
        Assert.True(boundary.IsValid);
        Assert.Equal(1, boundary.CoveredRevisionIndex);
        Assert.False(boundary.CoversWholeFile);
        Assert.False(notBoundary.IsValid);
        Assert.Null(notBoundary.CoveredRevisionIndex);
    }

    /// <summary>
    ///     Proves that a gap is found inside its own object's definition only: not for another object number or
    ///     generation, not after the object's <c>endobj</c>, and not without a closing <c>endobj</c>; other text
    ///     ending in "obj" is not taken for a keyword.
    /// </summary>
    /// <param name="text">The file text; the gap is the hexadecimal string <c>&lt;AB&gt;</c>.</param>
    /// <param name="inside">Whether the gap is inside object 5 0.</param>
    [Theory]
    [InlineData("%PDF-1.7\n5 0 obj\n<< /Type /Sig /Contents <AB> >>\nendobj\n", true)]
    [InlineData("%PDF-1.7\n15 0 obj\n<< /Type /Sig /Contents <AB> >>\nendobj\n", false)]
    [InlineData("%PDF-1.7\n5 1 obj\n<< /Type /Sig /Contents <AB> >>\nendobj\n", false)]
    [InlineData("%PDF-1.7\n5 0 obj\n<< /Type /Sig >>\nendobj\n<AB>\n6 0 obj\n1\nendobj\n", false)]
    [InlineData("%PDF-1.7\n5 0 obj\n<< /Type /Sig /Contents <AB> >>\n", false)]
    [InlineData("%PDF-1.7\n5 0 obj\n<< /Prop_obj 1 /Contents <AB> >>\nendobj\n", true)]
    public void SignatureByteRange_IsInsideObject_GapPosition_FoundInOwnObjectOnly(string text, bool inside)
    {
        // Arrange: the byte range around the hexadecimal string
        var file = Encoding.ASCII.GetBytes(text);
        var gapStart = text.IndexOf("<AB>", StringComparison.Ordinal);
        var values = new long[] { 0, gapStart, gapStart + 4, file.Length - gapStart - 4 };

        // Act: check the position
        var result = SignatureByteRange.IsInsideObject(file, values, new PdfObjectId(5, 0));

        // Assert: inside the object 5 0 definition only
        Assert.Equal(inside, result);
    }

    /// <summary>
    ///     Parses PDF array text into an object.
    /// </summary>
    /// <param name="text">The text: an integer or an array of integers.</param>
    /// <returns>The object.</returns>
    private static PdfObject Parse(string text)
    {
        if (!text.StartsWith('['))
        {
            return new PdfInteger(long.Parse(text, System.Globalization.CultureInfo.InvariantCulture));
        }

        return new PdfArray(text.Trim('[', ']').Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(item => (PdfObject)new PdfInteger(long.Parse(item, System.Globalization.CultureInfo.InvariantCulture))));
    }

    /// <summary>
    ///     Finds the signature dictionary of a document signed by the library.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The signature dictionary.</returns>
    private static PdfDictionary FindSignature(PdfDocument document)
    {
        var form = document.Resolve<PdfDictionary>(document.Catalog["AcroForm"])!;
        var field = document.Resolve<PdfDictionary>(form.Get<PdfArray>("Fields")![0])!;
        return document.Resolve<PdfDictionary>(field["V"])!;
    }
}
