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

using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the <see cref="FileScopeGaps"/> class.
/// </summary>
public class FileScopeGapsTests
{
    /// <summary>
    ///     Test that the writer streams into a temporary file next to the destination, leaves the old content in
    ///     place until the end, and then replaces the destination and removes the temporary file.
    /// </summary>
    [Fact]
    public void FileScopeGaps_WriteAtomic_StreamsToTemporaryFileThenReplaces()
    {
        // Arrange: an existing destination
        using var workspace = TempWorkspace.Create();
        var output = workspace.Write("out.bin", "OLD");
        var seenDuringWrite = new List<string>();
        var oldContentDuringWrite = string.Empty;

        // Act: write two chunks, looking at the folder and the destination in between
        FileScopeGaps.WriteAtomic(workspace.Files, output, stream =>
        {
            stream.Write("NEW"u8);
            stream.Flush();
            seenDuringWrite.AddRange(Directory.GetFileSystemEntries(workspace.Root).Select(entry => Path.GetFileName(entry)));
            oldContentDuringWrite = File.ReadAllText(output);
            stream.Write("-CONTENT"u8);
        });

        // Assert: a temporary file existed beside the destination, which still held the old content meanwhile
        Assert.Contains(seenDuringWrite, name => name.EndsWith(".tmp", StringComparison.Ordinal));
        Assert.Equal("OLD", oldContentDuringWrite);
        Assert.Equal("NEW-CONTENT", File.ReadAllText(output));
        Assert.Equal([output], Directory.GetFileSystemEntries(workspace.Root));
    }

    /// <summary>
    ///     Test that a failing write keeps the old destination and removes the temporary file.
    /// </summary>
    [Fact]
    public void FileScopeGaps_WriteAtomic_WriteFails_KeepsDestinationAndLeavesNoTemporaryFile()
    {
        // Arrange: an existing destination
        using var workspace = TempWorkspace.Create();
        var output = workspace.Write("out.bin", "OLD");

        // Act: the write fails after it wrote some content
        Assert.Throws<InvalidOperationException>(() => FileScopeGaps.WriteAtomic(workspace.Files, output, stream =>
        {
            stream.Write("PARTIAL"u8);
            throw new InvalidOperationException("write failed");
        }));

        // Assert: the destination is intact and the folder holds only it
        Assert.Equal("OLD", File.ReadAllText(output));
        Assert.Equal([output], Directory.GetFileSystemEntries(workspace.Root));
    }

    /// <summary>
    ///     Test that the writer creates the missing folders of the destination.
    /// </summary>
    [Fact]
    public void FileScopeGaps_WriteAtomic_MissingFolders_CreatesThem()
    {
        // Arrange: a destination below folders that do not exist
        using var workspace = TempWorkspace.Create();
        var output = workspace.PathOf(Path.Join("a", "b", "out.bin"));

        // Act: write the file
        FileScopeGaps.WriteAtomic(workspace.Files, output, stream => stream.Write("X"u8));

        // Assert: the file is there
        Assert.Equal("X", File.ReadAllText(output));
    }

    /// <summary>
    ///     Test that the log opener creates the folder and truncates an existing file only when it opens.
    /// </summary>
    [Fact]
    public void FileScopeGaps_OpenLog_ExistingFileAndMissingFolder_TruncatesAndCreates()
    {
        // Arrange: an existing log and a log below a missing folder
        using var workspace = TempWorkspace.Create();
        var existing = workspace.Write("old.log", "OLD CONTENT");
        var nested = workspace.PathOf(Path.Join("logs", "new.log"));

        // Act: open both
        using (var stream = FileScopeGaps.OpenLog(workspace.Files, existing))
        {
            stream.Write("N"u8);
        }

        using (var stream = FileScopeGaps.OpenLog(workspace.Files, nested))
        {
            stream.Write("M"u8);
        }

        // Assert: the old content is gone and the nested log exists
        Assert.Equal("N", File.ReadAllText(existing));
        Assert.Equal("M", File.ReadAllText(nested));
    }

    /// <summary>
    ///     Test that a scratch folder is created and its whole tree is deleted, without entering a link.
    /// </summary>
    [Fact]
    public void FileScopeGaps_ScratchFolder_CreateAndDeleteTree_RemovesTreeButNotLinkTarget()
    {
        // Arrange: a scratch folder with a nested file and, when possible, a link to a folder outside it
        using var outside = TempWorkspace.Create();
        var kept = outside.Write("kept.txt", "KEEP");
        var scratch = FileScopeGaps.CreateScratchFolder("pdfkit_gap_test_");
        Directory.CreateDirectory(Path.Join(scratch, "sub"));
        File.WriteAllText(Path.Join(scratch, "sub", "file.txt"), "X");
        _ = TempWorkspace.TryCreateJunction(Path.Join(scratch, "link"), outside.Root);

        // Act: delete the tree
        FileScopeGaps.DeleteTree(scratch);

        // Assert: the scratch folder is gone and the target of the link is untouched
        Assert.False(Directory.Exists(scratch));
        Assert.Equal("KEEP", File.ReadAllText(kept));
    }
}
