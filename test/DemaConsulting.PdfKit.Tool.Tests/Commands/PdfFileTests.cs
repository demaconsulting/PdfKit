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

using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Tool.Commands;
using static DemaConsulting.PdfKit.Tool.Tests.Commands.CommandTestSupport;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="PdfFile"/> class.
/// </summary>
public class PdfFileTests
{
    /// <summary>
    ///     Test that opening a file that does not exist reports the file name.
    /// </summary>
    [Fact]
    public void PdfFile_Open_MissingFile_ThrowsFileNotFoundException()
    {
        // Arrange: a path that does not exist
        using var folder = new TempFolder();
        var path = folder.File("missing.pdf");

        // Act: open it
        var exception = Assert.Throws<FileNotFoundException>(() => PdfFile.Open(path, null));

        // Assert: the message names the file
        Assert.Contains("File not found", exception.Message, StringComparison.Ordinal);
        Assert.Contains("missing.pdf", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that opening a file that is not a PDF reports the file name and the problem.
    /// </summary>
    [Fact]
    public void PdfFile_Open_NotAPdf_ThrowsInvalidDataException()
    {
        // Arrange: a text file
        using var folder = new TempFolder();
        var path = folder.Write("text.pdf", "this is not a PDF file"u8.ToArray());

        // Act: open it
        var exception = Assert.Throws<InvalidDataException>(() => PdfFile.Open(path, null));

        // Assert: the message starts with the file that could not be read
        Assert.StartsWith($"Cannot read '{path}':", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that opening a valid file returns the document.
    /// </summary>
    [Fact]
    public void PdfFile_Open_ValidFile_ReturnsDocument()
    {
        // Arrange: a two-page file
        using var folder = new TempFolder();
        var path = folder.Write("two.pdf", CreateDocument(2));

        // Act: open it
        using var document = PdfFile.Open(path, null);

        // Assert: both pages are there
        Assert.Equal(2, document.PageCount);
    }

    /// <summary>
    ///     Test that a library password failure is translated into a message that points to --password.
    /// </summary>
    [Fact]
    public void PdfFile_ReadFailure_PasswordException_PointsToPasswordOption()
    {
        // Act: translate a password failure and another failure
        var password = PdfFile.ReadFailure(new PdfPasswordException(), "a.pdf");
        var other = PdfFile.ReadFailure(new PdfFormatException("bad xref"), "b.pdf");

        // Assert: the first names the option, the second keeps the library message
        Assert.Contains("--password", password.Message, StringComparison.Ordinal);
        Assert.Equal("Cannot read 'b.pdf': bad xref", other.Message);
    }

    /// <summary>
    ///     Test that an output equal to an input, in another spelling of the same path, is refused.
    /// </summary>
    [Fact]
    public void PdfFile_RequireOutput_SameAsInput_ThrowsArgumentException()
    {
        // Arrange: an input and an output that names the same file through a parent segment
        using var folder = new TempFolder();
        var input = folder.File("a.pdf");
        var output = Path.Join(folder.Path, "sub", "..", "a.pdf");

        // Act: require the output
        var exception = Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(output, [input]));

        // Assert: the message says the output is the input
        Assert.Contains("is the input file", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a missing output is refused and a different output is returned.
    /// </summary>
    [Fact]
    public void PdfFile_RequireOutput_MissingOrDifferent_RefusesOrReturns()
    {
        // Act / Assert: no output is an error; another file is accepted
        Assert.Contains("output file is required", Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(null, ["a.pdf"])).Message, StringComparison.Ordinal);
        Assert.Equal("b.pdf", PdfFile.RequireOutput("b.pdf", ["a.pdf"]));
    }

    /// <summary>
    ///     Test that saving creates a missing folder and replaces an existing file.
    /// </summary>
    [Fact]
    public void PdfFile_Save_MissingFolderAndExistingFile_CreatesFolderAndReplacesFile()
    {
        // Arrange: a document, an output in a folder that does not exist, and a stale file at the output
        using var folder = new TempFolder();
        using var document = PdfDocument.Open(CreateDocument(1));
        var output = folder.File(Path.Join("new", "out.pdf"));

        // Act: save twice
        PdfFile.Save(document, output);
        File.WriteAllText(output, "stale");
        PdfFile.Save(document, output);

        // Assert: the file is a PDF again
        using var saved = PdfFile.Open(output, null);
        Assert.Equal(1, saved.PageCount);
    }

    /// <summary>
    ///     Test that the document information is described in a fixed order, then custom entries.
    /// </summary>
    [Fact]
    public void PdfFile_DescribeInfo_StandardAndCustomEntries_ListsThemInOrder()
    {
        // Arrange: a document with a title, an author, a creation date, and a custom entry
        using var document = PdfDocument.Create();
        document.Info.Author = "Ada";
        document.Info.Title = "Report";
        document.Info.CreationDate = new DateTimeOffset(2026, 12, 10, 10, 46, 49, TimeSpan.Zero);
        document.Info.Dictionary[new PdfName("Project")] = PdfString.FromText("Apollo");

        // Act: describe it
        var lines = PdfFile.DescribeInfo(document.Info);

        // Assert: standard entries first in the fixed order, dates in ISO 8601, then the custom entry
        Assert.Equal(["Title: Report", "Author: Ada", "CreationDate: 2026-12-10T10:46:49+00:00", "Project: Apollo"], lines);
    }

    /// <summary>
    ///     Test that a document without information is described by one line.
    /// </summary>
    [Fact]
    public void PdfFile_DescribeInfo_NoEntries_ReportsNone()
    {
        // Arrange: a new document
        using var document = PdfDocument.Create();

        // Act / Assert: one line says there is nothing
        Assert.Equal(["(no document information)"], PdfFile.DescribeInfo(document.Info));
    }
}
