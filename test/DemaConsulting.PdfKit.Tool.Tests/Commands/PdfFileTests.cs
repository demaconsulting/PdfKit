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
    ///     Test that an output that is a symbolic link to an input is refused, and that saving over a link replaces the
    ///     link and never truncates the file it points to.
    /// </summary>
    [Fact]
    public void PdfFile_OutputIsSymbolicLinkToInput_RefusedAndSaveKeepsTarget()
    {
        // Arrange: an input and a symbolic link to it; platforms or users that cannot create links skip the test
        using var folder = new TempFolder();
        var input = folder.Write("input.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(input);
        var link = folder.File("link.pdf");
        try
        {
            File.CreateSymbolicLink(link, input);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip($"This platform or user cannot create symbolic links: {ex.Message}");
            return;
        }

        // Act: the string-path check differs, but the link check refuses; saving over the link is still safe
        var exception = Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(link, [input]));
        using var document = PdfDocument.Open(CreateDocument(1));
        PdfFile.Save(document, link);

        // Assert: refused with the usual message, the input is unchanged, and the link became the new file
        Assert.Contains("is the input file", exception.Message, StringComparison.Ordinal);
        Assert.Equal(original, File.ReadAllBytes(input));
        Assert.Null(new FileInfo(link).LinkTarget);
        using var saved = PdfFile.Open(link, null);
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
        using var folder = new TempFolder();
        var input = folder.Write("input.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(input);
        var link = folder.File("hard.pdf");
        if (!TryRun(OperatingSystem.IsWindows() ? "cmd" : "ln", OperatingSystem.IsWindows() ? ["/c", WindowsLinkCommand, "/H", link, input] : [input, link]))
        {
            Assert.Skip("This platform cannot create hard links.");
            return;
        }

        // Act: save another document over the hard link
        using var document = PdfDocument.Open(CreateDocument(1));
        PdfFile.Save(document, link);

        // Assert: the input still has its data, and the link name holds the new document
        Assert.Equal(original, File.ReadAllBytes(input));
        using var saved = PdfFile.Open(link, null);
        Assert.Equal(1, saved.PageCount);
    }

    /// <summary>
    ///     Test that an output reached through a directory junction or symbolic link to the input folder is refused.
    /// </summary>
    [Fact]
    public void PdfFile_RequireOutput_FolderIsSymbolicLinkToInputFolder_ThrowsArgumentException()
    {
        // Arrange: an input folder and a link to it (a junction on Windows, which needs no privilege)
        using var folder = new TempFolder();
        Directory.CreateDirectory(folder.File("real"));
        var input = Path.Join(folder.Path, "real", "a.pdf");
        File.WriteAllBytes(input, CreateDocument(1));
        var linkFolder = folder.File("linked");
        var created = OperatingSystem.IsWindows()
            ? TryRun("cmd", ["/c", WindowsLinkCommand, "/J", linkFolder, folder.File("real")])
            : TryRun("ln", ["-s", folder.File("real"), linkFolder]);
        if (!created)
        {
            Assert.Skip("This platform or user cannot create directory links.");
            return;
        }

        // Act / Assert: the same file reached through the linked folder is the input
        try
        {
            Assert.Throws<ArgumentException>(() => PdfFile.RequireOutput(Path.Join(linkFolder, "a.pdf"), [input]));
        }
        finally
        {
            // Remove the link itself first, so that cleaning up the folder does not follow it
            Directory.Delete(linkFolder);
        }
    }

    /// <summary>
    ///     The name of the <c>cmd</c> built-in that creates hard links and junctions, which need no privilege.
    /// </summary>
    private const string WindowsLinkCommand = "mk" + "link";

    /// <summary>
    ///     Runs a helper program and reports whether it succeeded.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <returns><see langword="true"/> when the program ran and exited with 0.</returns>
    private static bool TryRun(string program, string[] arguments)
    {
        var startInfo = new System.Diagnostics.ProcessStartInfo(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = System.Diagnostics.Process.Start(startInfo)!;
            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    /// <summary>
    ///     Test that a failed write leaves the destination unchanged and no temporary file behind.
    /// </summary>
    [Fact]
    public void PdfFile_WriteFile_WriteFails_KeepsDestinationAndLeavesNoTemporaryFile()
    {
        // Arrange: an existing destination
        using var folder = new TempFolder();
        var destination = folder.Write("out.txt", "old"u8.ToArray());

        // Act: a write that creates the temporary file and then fails
        Assert.Throws<InvalidOperationException>(() => PdfFile.WriteFile(destination, temporary =>
        {
            File.WriteAllText(temporary, "partial");
            throw new InvalidOperationException("write failed");
        }));

        // Assert: the destination is as before and the folder holds only it
        Assert.Equal("old", File.ReadAllText(destination));
        Assert.Equal([destination], Directory.GetFileSystemEntries(folder.Path));
    }

    /// <summary>
    ///     Test that text is written as UTF-8 without a byte order mark, creating the folder.
    /// </summary>
    [Fact]
    public void PdfFile_WriteText_MissingFolder_WritesUtf8WithoutPreamble()
    {
        // Arrange: a destination in a folder that does not exist
        using var folder = new TempFolder();
        var destination = folder.File(Path.Join("new", "x.xml"));

        // Act: write non-ASCII text
        PdfFile.WriteText(destination, "caf\u00e9");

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
