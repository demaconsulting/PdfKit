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

using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Tool.Commands;
using static DemaConsulting.PdfKit.Tool.Tests.Commands.CommandTestSupport;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="DecryptCommand"/> class.
/// </summary>
public class DecryptCommandTests
{
    /// <summary>
    ///     Test that a document that is not encrypted is copied, and the command says so.
    /// </summary>
    [Fact]
    public void DecryptCommand_Run_UnencryptedDocument_WritesCopyAndSaysSo()
    {
        // Arrange: a plain two-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(2));
        var output = folder.PathOf("copy.pdf");

        // Act: decrypt it
        var (text, exitCode) = Run(folder, DecryptCommand.Run, path, "-o", output);

        // Assert: a copy with both pages, and the note that nothing was encrypted
        Assert.Equal(0, exitCode);
        Assert.Contains("not encrypted", text, StringComparison.Ordinal);
        using var copy = PdfDocument.Open(output);
        Assert.False(copy.IsEncrypted);
        Assert.Equal(2, copy.PageCount);
    }

    /// <summary>
    ///     Test that the output is required and must differ from the input.
    /// </summary>
    [Fact]
    public void DecryptCommand_Run_MissingOrSameOutput_ThrowsArgumentException()
    {
        // Arrange: an input file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act / Assert: no output, then the input as the output
        Assert.Throws<ArgumentException>(() => Run(folder, DecryptCommand.Run, path));
        Assert.Throws<ArgumentException>(() => Run(folder, DecryptCommand.Run, path, "-o", path));
    }

    /// <summary>
    ///     Test that a file that is not a PDF is reported with its name.
    /// </summary>
    [Fact]
    public void DecryptCommand_Run_NotAPdf_ThrowsInvalidDataException()
    {
        // Arrange: a text file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("text.pdf", "not a pdf"u8.ToArray());

        // Act / Assert: the file cannot be read
        var exception = Assert.Throws<InvalidDataException>(() => Run(folder, DecryptCommand.Run, path, "-o", folder.PathOf("o.pdf")));
        Assert.Contains("text.pdf", exception.Message, StringComparison.Ordinal);
    }
}
