// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Signing;
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Support for the command tests: a temporary folder, PDF documents generated with PdfKit, and a runner that
///     captures the output of a command through a log file instead of the console.
/// </summary>
internal static class CommandTestSupport
{
    /// <summary>
    ///     A temporary folder that is deleted when disposed.
    /// </summary>
    internal sealed class TempFolder : IDisposable
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="TempFolder"/> class and creates the folder.
        /// </summary>
        public TempFolder()
        {
            Path = System.IO.Path.Join(System.IO.Path.GetTempPath(), $"pdfkit_command_test_{Guid.NewGuid()}");
            Directory.CreateDirectory(Path);
        }

        /// <summary>
        ///     Gets the path of the folder.
        /// </summary>
        public string Path { get; }

        /// <summary>
        ///     Gets the path of a file name in the folder.
        /// </summary>
        /// <param name="name">The file name.</param>
        /// <returns>The path.</returns>
        public string File(string name) => System.IO.Path.Join(Path, name);

        /// <summary>
        ///     Writes bytes to a file in the folder.
        /// </summary>
        /// <param name="name">The file name.</param>
        /// <param name="data">The bytes.</param>
        /// <returns>The path of the file.</returns>
        public string Write(string name, byte[] data)
        {
            var path = File(name);
            System.IO.File.WriteAllBytes(path, data);
            return path;
        }

        /// <summary>
        ///     Deletes the folder and everything in it.
        /// </summary>
        public void Dispose() => Directory.Delete(Path, true);
    }

    /// <summary>
    ///     Creates a document whose page <c>n</c> shows the text <c>Sample page n</c>.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="title">The document title, or <see langword="null"/> for none.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateDocument(int pageCount, string? title = null)
    {
        using var document = PdfDocument.Create();
        for (var number = 1; number <= pageCount; number++)
        {
            // The line sits lower on each page, so no page has a header or footer that repeats on the others
            var content = document.AddPage(PdfPageSize.Letter).BeginContent();
            DrawLine(content, 72, 700 - (60 * (number - 1)), $"Sample page {number}");
            content.Finish();
        }

        if (title != null)
        {
            document.Info.Title = title;
            document.Info.Author = "PdfKit Tests";
        }

        return document.ToArray();
    }

    /// <summary>
    ///     Creates a document with a running header, a running footer, and a page number on every page, and a different
    ///     body line on each.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateDecoratedDocument(int pageCount)
    {
        string[] bodies =
        [
            "Body line of page 1 begins the story of an old lighthouse keeper",
            "Body line of page 2 turns to harvest festivals in the northern valley",
            "Body line of page 3 describes a quiet railway station at midnight",
            "Body line of page 4 ends with fireworks above a crowded harbor town",
        ];
        using var document = PdfDocument.Create();
        for (var number = 1; number <= pageCount; number++)
        {
            var content = document.AddPage(PdfPageSize.Letter).BeginContent();
            DrawLine(content, 72, 750, "Quarterly Report");
            DrawLine(content, 72, 400, bodies[number - 1]);
            DrawLine(content, 72, 40, "Confidential draft");
            DrawLine(content, 500, 40, $"Page {number}");
            content.Finish();
        }

        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page tagged document that PDF/UA identifies and the checker accepts: it has a title, a
    ///     language, and a structure tree, and shows no text (a standard font cannot be embedded, so any text would be
    ///     reported by the checker).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateCleanPdfUaDocument()
    {
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        structure.Language = "en-US";
        structure.EnablePdfUa("Clean sample");
        document.AddPage(PdfPageSize.Letter).BeginContent().Finish();
        structure.BeginElement(PdfStandardStructureType.Document).End();

        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page tagged document with a heading and a paragraph in the standard font Helvetica.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateTaggedDocument()
    {
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        structure.Language = "en-US";
        structure.EnablePdfUa("Tagged sample");
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        using (var root = structure.BeginElement(PdfStandardStructureType.Document))
        {
            using var heading = root.BeginChild(PdfStandardStructureType.H1);
            using (content.Tag(heading))
            {
                DrawLine(content, 72, 720, "Tagged heading");
            }

            using var paragraph = root.BeginChild(PdfStandardStructureType.P);
            using (content.Tag(paragraph))
            {
                DrawLine(content, 72, 690, "Tagged paragraph text");
            }
        }

        content.Finish();
        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page document signed with a new self-signed certificate.
    /// </summary>
    /// <param name="certificate">Receives the bytes of the signer certificate (DER), for use as a trust root.</param>
    /// <returns>The bytes of the signed document.</returns>
    public static byte[] CreateSignedDocument(out byte[] certificate)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=PdfKit Test Signer", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var signerCertificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        certificate = signerCertificate.Export(X509ContentType.Cert);

        var signer = new PdfCertificateSigner(signerCertificate);
        return PdfDocumentSigner.SignAsync(
            CreateDocument(1),
            signer,
            new PdfSignatureOptions { FieldName = "Signature1", Reason = "Test" }).GetAwaiter().GetResult();
    }

    /// <summary>
    ///     Changes the header version of a PDF file, which breaks the digest of a signature that covers the file.
    /// </summary>
    /// <param name="signed">The bytes of a signed document that starts with <c>%PDF-1.x</c>.</param>
    /// <returns>A copy of the bytes with a different header version digit.</returns>
    public static byte[] Tamper(byte[] signed)
    {
        var copy = (byte[])signed.Clone();
        copy[7] = copy[7] == (byte)'3' ? (byte)'4' : (byte)'3';
        return copy;
    }

    /// <summary>
    ///     Loads an encrypted PDF fixture embedded in the test assembly (shared with the Core tests).
    /// </summary>
    /// <param name="fileName">The fixture file name, for example <c>encrypted-aes128-r4-user-password.pdf</c>.</param>
    /// <returns>The fixture bytes.</returns>
    /// <exception cref="FileNotFoundException">Thrown when no fixture has that name.</exception>
    public static byte[] LoadEncryptedFixture(string fileName)
    {
        using var resource = typeof(CommandTestSupport).Assembly.GetManifestResourceStream($"Fixtures.{fileName}")
            ?? throw new FileNotFoundException($"The fixture '{fileName}' is not embedded in the test assembly.", fileName);
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        return buffer.ToArray();
    }
    /// <summary>
    ///     Gets the text of the page numbers of a document's pages as the text extractor reads it.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The text of each page, in page order.</returns>
    public static IReadOnlyList<string> PageTexts(string path)
    {
        using var document = PdfDocument.Open(path);
        return [.. document.Pages.Select(page => PdfTextExtractor.Extract(page).Text.Trim())];
    }

    /// <summary>
    ///     Runs a command with a context that writes only to a log file, and reads back what it wrote.
    /// </summary>
    /// <param name="folder">The folder that holds the log file.</param>
    /// <param name="run">The command to run, such as <c>InfoCommand.Run</c>.</param>
    /// <param name="args">The arguments of the command.</param>
    /// <returns>The output the command wrote through the context and the exit code of the context.</returns>
    public static (string Output, int ExitCode) Run(
        TempFolder folder,
        Action<Context, IReadOnlyList<string>> run,
        params string[] args)
    {
        var log = folder.File($"{Guid.NewGuid()}.log");
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", log]))
        {
            run(context, args);
            exitCode = context.ExitCode;
        }

        return (File.ReadAllText(log), exitCode);
    }

    /// <summary>
    ///     Draws one line of Helvetica text.
    /// </summary>
    /// <param name="content">The content builder.</param>
    /// <param name="x">The horizontal position in points.</param>
    /// <param name="y">The vertical position in points.</param>
    /// <param name="text">The text.</param>
    private static void DrawLine(PdfContentBuilder content, double x, double y, string text) =>
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(x, y).ShowText(text).EndText();
}
