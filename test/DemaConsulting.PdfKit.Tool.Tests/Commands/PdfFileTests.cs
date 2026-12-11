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
    ///     Test that only a regular file is reported as an input file, never a folder, a missing entry, or a refused path.
    /// </summary>
    [Fact]
    public void PdfFile_IsFile_FileFolderMissingAndInvalid_OnlyFileIsTrue()
    {
        // Arrange: a file, a folder, and a scope over their folder
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var file = workspace.Write("a.pdf", CreateDocument(1));
        var folder = workspace.PathOf("folder");
        Directory.CreateDirectory(folder);

        // Act / Assert: only the file counts
        Assert.True(PdfFile.IsFile(workspace.Scope, file));
        Assert.False(PdfFile.IsFile(workspace.Scope, folder));
        Assert.False(PdfFile.IsFile(workspace.Scope, workspace.PathOf("missing.pdf")));
        Assert.False(PdfFile.IsFile(workspace.Scope, "bad\0name.pdf"));
    }
    /// <summary>
    ///     Test that opening a file that does not exist reports the file name.
    /// </summary>
    [Fact]
    public void PdfFile_Open_MissingFile_ThrowsFileNotFoundException()
    {
        // Arrange: a path that does not exist
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var path = workspace.PathOf("missing.pdf");

        // Act: open it
        var exception = Assert.Throws<FileNotFoundException>(() => PdfFile.Open(workspace.Scope, path, null));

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
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var path = workspace.Write("text.pdf", "this is not a PDF file"u8.ToArray());

        // Act: open it
        var exception = Assert.Throws<InvalidDataException>(() => PdfFile.Open(workspace.Scope, path, null));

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
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var path = workspace.Write("two.pdf", CreateDocument(2));

        // Act: open it
        using var document = PdfFile.Open(workspace.Scope, path, null);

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
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var input = workspace.PathOf("a.pdf");
        var output = Path.Join(workspace.Path, "sub", "..", "a.pdf");

        // Act: require the output
        var exception = Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(workspace.Scope, output, [input]));

        // Assert: the message says the output is the input
        Assert.Contains("is the input file", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an output written with a relative <c>.\sub\..\a.pdf</c> spelling is the input file, resolved
    ///     against the base folder of the scope rather than the working directory.
    /// </summary>
    [Fact]
    public void PdfFile_RequireOutput_RelativeDotSegmentSpelling_ThrowsArgumentException()
    {
        // Arrange: an existing input and a relative output that goes down into a folder and back up
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        workspace.Write("a.pdf", CreateDocument(1));
        var output = Path.Join(".", "sub", "..", "a.pdf");

        // Act: require the output against the scope whose base folder holds the input
        var exception = Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(workspace.Scope, output, ["a.pdf"]));

        // Assert: refused as the input file
        Assert.Contains("is the input file", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an output that differs from an existing input only in letter case is refused on the platforms
    ///     whose file systems ignore case.
    /// </summary>
    [Fact]
    public void PdfFile_RequireOutput_CaseVariantOfInput_ThrowsArgumentExceptionOnCaseInsensitivePlatforms()
    {
        // Arrange: an existing input and an output spelled in upper case
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS())
        {
            Assert.Skip("The file system of this platform distinguishes letter case.");
            return;
        }

        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var input = workspace.Write("a.pdf", CreateDocument(1));
        var output = workspace.PathOf("A.PDF");

        // Act: require the output
        var exception = Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(workspace.Scope, output, [input]));

        // Assert: the message says the output is the input
        Assert.Contains("is the input file", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a missing output is refused and a different output is returned.
    /// </summary>
    [Fact]
    public void PdfFile_RequireOutput_MissingOrDifferent_RefusesOrReturns()
    {
        // Arrange: a scope over a folder
        using var workspace = ScratchDirectory.Create("pdfkit_test_");

        // Act / Assert: no output is an error; another file is accepted
        Assert.Contains("output file is required", Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(workspace.Scope, null, ["a.pdf"])).Message, StringComparison.Ordinal);
        Assert.Equal("b.pdf", PdfFile.RequireOutput(workspace.Scope, "b.pdf", ["a.pdf"]));
    }

    /// <summary>
    ///     Test that saving creates a missing folder and replaces an existing file.
    /// </summary>
    [Fact]
    public void PdfFile_Save_MissingFolderAndExistingFile_CreatesFolderAndReplacesFile()
    {
        // Arrange: a document, an output in a folder that does not exist, and a stale file at the output
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        using var document = PdfDocument.Open(CreateDocument(1));
        var output = workspace.PathOf(Path.Join("new", "out.pdf"));

        // Act: save twice
        PdfFile.Save(workspace.Scope, document, output);
        workspace.Write(Path.Join("new", "out.pdf"), "stale");
        PdfFile.Save(workspace.Scope, document, output);

        // Assert: the file is a PDF again
        using var saved = PdfFile.Open(workspace.Scope, output, null);
        Assert.Equal(1, saved.PageCount);
    }

    /// <summary>
    ///     Test that saving over an existing file replaces it in one step and leaves no temporary file in the folder.
    /// </summary>
    [Fact]
    public void PdfFile_Save_ExistingOutput_ReplacesAtomicallyAndLeavesNoTemporaryFile()
    {
        // Arrange: an existing output with other content
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var output = workspace.Write("out.pdf", CreateDocument(3));
        using var document = PdfDocument.Open(CreateDocument(1));

        // Act: save over it
        PdfFile.Save(workspace.Scope, document, output);

        // Assert: the folder holds only the output, which is the new document
        Assert.Equal([output], Directory.GetFileSystemEntries(workspace.Path));
        using var saved = PdfFile.Open(workspace.Scope, output, null);
        Assert.Equal(1, saved.PageCount);
    }

    /// <summary>
    ///     Test that saving over an output that is a hard link to another file replaces the link and leaves the other
    ///     file unchanged.
    /// </summary>
    [Fact]
    public void PdfFile_Save_OutputIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile()
    {
        // Arrange: a file and a hard link to its data; platforms that cannot create one skip the test
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var other = workspace.Write("other.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(other);
        var link = workspace.PathOf("hard.pdf");
        if (!LinkHelper.TryCreateHardLink(link, other))
        {
            Assert.Skip("This platform cannot create hard links.");
            return;
        }

        // Act: save another document over the hard link
        using var document = PdfDocument.Open(CreateDocument(1));
        PdfFile.Save(workspace.Scope, document, link);

        // Assert: the other file still has its data and the link name holds the new document
        Assert.Equal(original, File.ReadAllBytes(other));
        using var saved = PdfFile.Open(workspace.Scope, link, null);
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
    ///     Test that an output that is a symbolic link to an input is refused, and that saving over a link replaces the
    ///     link and never truncates the file it points to.
    /// </summary>
    [Fact]
    public void PdfFile_OutputIsSymbolicLinkToInput_RefusedAndSaveKeepsTarget()
    {
        // Arrange: an input and a symbolic link to it; platforms or users that cannot create links skip the test
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var input = workspace.Write("input.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(input);
        var link = workspace.PathOf("link.pdf");
        if (!LinkHelper.TryCreateSymbolicLink(link, input))
        {
            Assert.Skip("This platform or user cannot create symbolic links.");
            return;
        }

        // Act: the string-path check differs, but the link check refuses; saving over the link is still safe
        var exception = Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(workspace.Scope, link, [input]));
        using var document = PdfDocument.Open(CreateDocument(1));
        PdfFile.Save(workspace.Scope, document, link);

        // Assert: refused with the usual message, the input is unchanged, and the link became the new file
        Assert.Contains("is the input file", exception.Message, StringComparison.Ordinal);
        Assert.Equal(original, File.ReadAllBytes(input));
        Assert.Null(new FileInfo(link).LinkTarget);
        using var saved = PdfFile.Open(workspace.Scope, link, null);
        Assert.Equal(1, saved.PageCount);
    }

    /// <summary>
    ///     Test that an output that is a hard link to an input is replaced, not written through, so the input is
    ///     unchanged.
    /// </summary>
    [Fact]
    public void PdfFile_Save_OutputIsHardLinkToInput_KeepsInputUnchanged()
    {
        // Arrange: an input and a hard link to the same data; platforms that cannot create one skip the test
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var input = workspace.Write("input.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(input);
        var link = workspace.PathOf("hard.pdf");
        if (!LinkHelper.TryCreateHardLink(link, input))
        {
            Assert.Skip("This platform cannot create hard links.");
            return;
        }

        // Act: save another document over the hard link
        using var document = PdfDocument.Open(CreateDocument(1));
        PdfFile.Save(workspace.Scope, document, link);

        // Assert: the input still has its data, and the link name holds the new document
        Assert.Equal(original, File.ReadAllBytes(input));
        using var saved = PdfFile.Open(workspace.Scope, link, null);
        Assert.Equal(1, saved.PageCount);
    }

    /// <summary>
    ///     Test that an output that is a hard link to an input is refused, because the two names are one file.
    /// </summary>
    [Fact]
    public void PdfFile_RequireOutput_OutputIsHardLinkToInput_ThrowsArgumentException()
    {
        // Arrange: an input and a hard link to the same data (no privilege is needed on any platform)
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var input = workspace.Write("input.pdf", CreateDocument(2));
        var link = workspace.PathOf("hard.pdf");
        Assert.True(LinkHelper.TryCreateHardLink(link, input), "A hard link should be creatable on every platform.");

        // Act: require the hard link as the output for that input; the real paths differ, the file identities do not
        var exception = Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(workspace.Scope, link, [input]));

        // Assert: refused with the usual message
        Assert.Contains("is the input file", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an output reached through a directory junction or symbolic link to the input folder is refused.
    /// </summary>
    [Fact]
    public void PdfFile_RequireOutput_FolderIsSymbolicLinkToInputFolder_ThrowsArgumentException()
    {
        // Arrange: an input folder and a link to it (a junction on Windows, which needs no privilege)
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var input = workspace.Write(Path.Join("real", "a.pdf"), CreateDocument(1));
        var linkFolder = workspace.PathOf("linked");
        if (!LinkHelper.TryCreateJunction(linkFolder, workspace.PathOf("real")))
        {
            Assert.Skip("This platform or user cannot create directory links.");
            return;
        }

        // Act: require an output in the linked folder, which is the input file seen through the link
        var exception = Assert.Throws<ArgumentException>(() =>
            PdfFile.RequireOutput(workspace.Scope, Path.Join(linkFolder, "a.pdf"), [input]));

        // Assert: the message says the output is the input
        Assert.Contains("is the input file", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that reading a file that does not exist reports the path the caller gave.
    /// </summary>
    [Fact]
    public void PdfFile_ReadAllBytes_MissingFile_ThrowsFileNotFoundExceptionWithPath()
    {
        // Arrange: a path that does not exist
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var path = workspace.PathOf("missing.pdf");

        // Act: read it
        var exception = Assert.Throws<FileNotFoundException>(() => PdfFile.ReadAllBytes(workspace.Scope, path));

        // Assert: the message is the one the commands print for a missing input
        Assert.Equal($"File not found: '{path}'", exception.Message);
    }

    /// <summary>
    ///     Test that writing to an output that cannot be a file leaves the existing entry and the folder untouched.
    /// </summary>
    [Fact]
    public void PdfFile_WriteText_OutputIsFolder_ThrowsAndLeavesNoTemporaryFile()
    {
        // Arrange: a folder where the output file should go
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var folder = workspace.PathOf("out.txt");
        Directory.CreateDirectory(folder);

        // Act: write text to it
        Assert.ThrowsAny<Exception>(() => PdfFile.WriteText(workspace.Scope, folder, "text"));

        // Assert: the folder holds only the original entry
        Assert.Equal([folder], Directory.GetFileSystemEntries(workspace.Path));
    }

    /// <summary>
    ///     Test that writing into a folder whose name is taken by a file fails and leaves the file as it was.
    /// </summary>
    [Fact]
    public void PdfFile_Save_FolderOfOutputIsFile_ThrowsAndKeepsFile()
    {
        // Arrange: a file where the folder of the output should be
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var blocker = workspace.Write("blocker", "keep");
        using var document = PdfDocument.Open(CreateDocument(1));

        // Act: save below the file
        Assert.ThrowsAny<Exception>(() => PdfFile.Save(workspace.Scope, document, Path.Join(blocker, "out.pdf")));

        // Assert: the file is unchanged and nothing else was created
        Assert.Equal("keep", File.ReadAllText(blocker));
        Assert.Equal([blocker], Directory.GetFileSystemEntries(workspace.Path));
    }

    /// <summary>
    ///     Test that text is written as UTF-8 without a byte order mark, creating the folder.
    /// </summary>
    [Fact]
    public void PdfFile_WriteText_MissingFolder_WritesUtf8WithoutPreamble()
    {
        // Arrange: a destination in a folder that does not exist
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var destination = workspace.PathOf(Path.Join("new", "deeper", "x.xml"));

        // Act: write non-ASCII text
        PdfFile.WriteText(workspace.Scope, destination, "caf\u00e9");

        // Assert: the bytes are UTF-8 with no byte order mark
        Assert.Equal([99, 97, 102, 0xC3, 0xA9], File.ReadAllBytes(destination));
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

    /// <summary>
    ///     Test that the import flags name the three feature switches, so that a command accepts exactly those.
    /// </summary>
    [Fact]
    public void PdfFile_ImportFlags_Names_AreTheThreeFeatureSwitches()
    {
        // Act / Assert: outlines, forms, and structure each have a flag, and document information has none
        Assert.Equal(["--no-outlines", "--no-forms", "--no-structure"], PdfFile.ImportFlags);
    }

    /// <summary>
    ///     Test that without flags every feature is imported and the document information follows the caller's choice.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfFile_ReadImportOptions_NoFlags_ImportsEveryFeature(bool copyDocumentInfo)
    {
        // Arrange: arguments without a feature flag
        var reader = ArgumentReader.Parse("test", ["in.pdf"], [], PdfFile.ImportFlags);

        // Act
        var options = PdfFile.ReadImportOptions(reader, copyDocumentInfo);

        // Assert
        Assert.True(options.ImportOutlines);
        Assert.True(options.ImportFormFields);
        Assert.True(options.ImportStructure);
        Assert.Equal(copyDocumentInfo, options.CopyDocumentInfo);
    }

    /// <summary>
    ///     Test that each flag leaves out exactly its own feature.
    /// </summary>
    [Theory]
    [InlineData("--no-outlines", false, true, true)]
    [InlineData("--no-forms", true, false, true)]
    [InlineData("--no-structure", true, true, false)]
    public void PdfFile_ReadImportOptions_Flag_LeavesOutOnlyThatFeature(
        string flag,
        bool outlines,
        bool forms,
        bool structure)
    {
        // Arrange: arguments with one flag
        var reader = ArgumentReader.Parse("test", ["in.pdf", flag], [], PdfFile.ImportFlags);

        // Act
        var options = PdfFile.ReadImportOptions(reader, copyDocumentInfo: false);

        // Assert
        Assert.Equal(outlines, options.ImportOutlines);
        Assert.Equal(forms, options.ImportFormFields);
        Assert.Equal(structure, options.ImportStructure);
        Assert.False(options.CopyDocumentInfo);
    }
}
