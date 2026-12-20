namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds minimal files for the decoding and encryption variations that other readers support and PdfKit reads:
///     the <c>BrotliDecode</c> filter, and the encryption layouts of the pdf.js regression files.
/// </summary>
/// <remarks>
///     Each file reproduces the structure of a public regression file of another reader, in a few lines of PDF text
///     and independently encoded data written for these tests (the originals are not part of the repository).
/// </remarks>
internal static class DecodingTestFiles
{
    /// <summary>
    ///     The text of the content stream of the documents this class builds.
    /// </summary>
    public const string ContentText = "0 0 m 100 50 l S";

    /// <summary>
    ///     Builds a file shaped like the pdf.js files <c>issue19484_1.pdf</c> and <c>issue19484_2.pdf</c>: the catalog,
    ///     the page tree, and the page are in an encrypted object stream, the page content is an encrypted stream, and the
    ///     cross-reference stream is in the clear.
    /// </summary>
    /// <param name="encryptor">The independent test encryptor that encrypts the objects and describes the encryption.</param>
    /// <returns>The file bytes.</returns>
    public static byte[] EncryptedObjectStreamDocument(PdfTestEncryptor encryptor) =>
        new PdfTestFileBuilder()
            .Stream(4, string.Empty, encryptor.EncryptStream(4, 0, PdfTestFileBuilder.Latin1(ContentText)))
            .Object(6, encryptor.EncryptDictionaryText)
            .ObjectStream(
                5,
                data => encryptor.EncryptStream(5, 0, data),
                (1, "<< /Type /Catalog /Pages 2 0 R >>"),
                (2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>"),
                (3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>"))
            .StreamXref(7, "/Root 1 0 R /Encrypt 6 0 R " + PdfTestEncryptor.TrailerId)
            .Build();

    /// <summary>
    ///     Builds a file shaped like the pdf.js file <c>Brotli-Prototype-FileA.pdf</c>: the catalog, page tree, and page
    ///     are in a Brotli object stream, the page content is a Brotli stream, and the cross-reference stream is a
    ///     Brotli stream, all without <c>/DecodeParms</c>.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] BrotliDocument() =>
        new PdfTestFileBuilder("%PDF-2.0\n%\u00E2\u00E3\u00CF\u00D3\n")
            .Stream(4, "/Filter /BrotliDecode", TestEncoders.BrotliCompress(PdfTestFileBuilder.Latin1(ContentText)))
            .BrotliObjectStream(
                5,
                (1, "<< /Type /Catalog /Pages 2 0 R >>"),
                (2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>"),
                (3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>"))
            .StreamXref(6, "/Root 1 0 R", new PdfTestXrefOptions { Brotli = true })
            .Build();

    /// <summary>
    ///     Builds the same document as <see cref="BrotliDocument"/> with no cross-reference data at all, so that opening
    ///     it needs the repair scan to find and decode the Brotli object stream.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] BrotliDocumentWithoutXref() =>
        new PdfTestFileBuilder("%PDF-2.0\n%\u00E2\u00E3\u00CF\u00D3\n")
            .Stream(4, "/Filter /BrotliDecode", TestEncoders.BrotliCompress(PdfTestFileBuilder.Latin1(ContentText)))
            .BrotliObjectStream(
                5,
                (1, "<< /Type /Catalog /Pages 2 0 R >>"),
                (2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>"),
                (3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>"))
            .Raw("trailer\n<< /Root 1 0 R >>\n%%EOF\n")
            .Build();

    /// <summary>
    ///     Builds a file with a classic cross-reference table whose single page has a content stream with
    ///     <c>/Filter /BrotliDecode</c> and the given data, and whose catalog and page tree are plain objects.
    /// </summary>
    /// <param name="contentData">The bytes written as the content stream's data.</param>
    /// <returns>The file bytes.</returns>
    public static byte[] BrotliContentPage(byte[] contentData) =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>")
            .Stream(4, "/Filter /BrotliDecode", contentData)
            .ClassicXref("/Root 1 0 R")
            .Build();
}
