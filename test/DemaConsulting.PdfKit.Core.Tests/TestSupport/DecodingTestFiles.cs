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
    ///     Builds a file shaped like the pdf.js file <c>auth-event-ef-open.pdf</c>: the strings and the streams are in the
    ///     clear (<c>/StmF /Identity</c> and <c>/StrF /Identity</c>), only the embedded file is encrypted, with the crypt
    ///     filter that <c>/EFF</c> names, whose <c>/AuthEvent</c> the encryptor sets; the embedded file stream names that
    ///     filter in a <c>/Crypt</c> filter.
    /// </summary>
    /// <param name="encryptor">The independent test encryptor, created with the filters and event to test.</param>
    /// <param name="fileData">The plain contents of the embedded file <c>note.txt</c>.</param>
    /// <returns>The file bytes.</returns>
    public static byte[] EmbeddedFileEncryptedDocument(PdfTestEncryptor encryptor, byte[] fileData) =>
        new PdfTestFileBuilder("%PDF-2.0\n%\u00E2\u00E3\u00CF\u00D3\n")
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles << /Names [(note.txt) 7 0 R] >> >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>")
            .Stream(4, string.Empty, PdfTestFileBuilder.Latin1(ContentText))
            .Object(7, "<< /Type /Filespec /F (note.txt) /UF (note.txt) /EF << /F 8 0 R /UF 8 0 R >> >>")
            .Stream(
                8,
                "/Type /EmbeddedFile /Filter [/Crypt] /DecodeParms [<< /Type /CryptFilterDecodeParms /Name /StdCF >>]",
                encryptor.EncryptStream(8, 0, fileData, "StdCF"))
            .Object(9, encryptor.EncryptDictionaryText)
            .ClassicXref("/Root 1 0 R /Encrypt 9 0 R " + PdfTestEncryptor.TrailerId)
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

    /// <summary>
    ///     Builds a file with a correct classic cross-reference table whose trailer names an encryption dictionary that
    ///     cannot be read: the catalog, page tree, and page (objects 1 to 3) and the content stream (object 4, a plain
    ///     stream that a reader would have to decrypt) are readable, and the information dictionary (object 5) holds a
    ///     string. Object 6, which <c>/Encrypt</c> may name, is the given body.
    /// </summary>
    /// <param name="encrypt">The value of the trailer's <c>/Encrypt</c> entry, such as <c>6 0 R</c> or <c>42</c>.</param>
    /// <param name="encryptObject">The body of object 6 (for example a string or an incomplete dictionary).</param>
    /// <returns>The file bytes.</returns>
    public static byte[] UnreadableEncryptDocument(string encrypt, string encryptObject = "(not a dictionary)") =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>")
            .Stream(4, string.Empty, PdfTestFileBuilder.Latin1(ContentText))
            .Object(5, "<< /Title (Secret Title) >>")
            .Object(6, encryptObject)
            .ClassicXref("/Root 1 0 R /Info 5 0 R /Encrypt " + encrypt)
            .Build();

    /// <summary>
    ///     Builds a file shaped like the pdf.js file <c>PDFBOX-4352-0.pdf</c>: no cross-reference data, so that the file is
    ///     repaired by a scan, and an object 6 that the scan cannot parse (it starts <c>E&lt;</c>), which the trailer names
    ///     as the encryption dictionary.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] DamagedEncryptDictionaryWithoutXref() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>")
            .Stream(4, string.Empty, PdfTestFileBuilder.Latin1(ContentText))
            .Raw("6 0 obj\nE< /CF << /StdCF << /CFM /AESV2 >> >> /Filter /Standard >>\nendobj\n")
            .Raw("trailer\n<< /Root 1 0 R /Encrypt 6 0 R >>\n%%EOF\n")
            .Build();

    /// <summary>
    ///     Builds a file with a cross-reference stream whose dictionary names an <c>/Encrypt</c> entry that does not lead
    ///     to a dictionary, so that the cross-reference stream (which is never encrypted) is the only stream a reader may
    ///     return as it is.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] UnreadableEncryptWithXrefStream() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>")
            .StreamXref(7, "/Root 1 0 R /Encrypt 99 0 R")
            .Build();
}
