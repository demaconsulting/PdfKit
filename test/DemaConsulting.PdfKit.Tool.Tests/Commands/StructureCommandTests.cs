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
///     Unit tests for the <see cref="StructureCommand"/> class.
/// </summary>
public class StructureCommandTests
{
    /// <summary>
    ///     Test that the tag tree is printed with indentation, types, and text snippets.
    /// </summary>
    [Fact]
    public void StructureCommand_Run_TaggedDocument_PrintsIndentedTree()
    {
        // Arrange: a tagged document with a heading and a paragraph under a Document element
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("tagged.pdf", CreateTaggedDocument());

        // Act: run the command
        var (output, exitCode) = Run(folder, StructureCommand.Run, path);

        // Assert: the elements are nested one level below the document and carry their text
        Assert.Equal(0, exitCode);
        var lines = output.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        var document = lines.FindIndex(line => line.TrimStart() == "Document");
        Assert.True(document >= 0, output);
        var indent = lines[document].Length - lines[document].TrimStart().Length;
        Assert.Equal(new string(' ', indent + 2) + "H1  \"Tagged heading\"", lines[document + 1]);
        Assert.Equal(new string(' ', indent + 2) + "P  \"Tagged paragraph text\"", lines[document + 2]);
        Assert.Contains("Artifacts: none", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an untagged document gets a message.
    /// </summary>
    [Fact]
    public void StructureCommand_Run_UntaggedDocument_ReportsNotTagged()
    {
        // Arrange: a plain document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the command
        var (output, exitCode) = Run(folder, StructureCommand.Run, path);

        // Assert: a message, not an error
        Assert.Equal(0, exitCode);
        Assert.Contains("not tagged", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that invalid arguments are rejected.
    /// </summary>
    [Fact]
    public void StructureCommand_Run_NoFile_ThrowsArgumentException()
    {
        // Arrange: a context that writes to a log
        using var folder = ScratchDirectory.Create("pdfkit_test_");

        // Act / Assert: the file is required
        Assert.Throws<ArgumentException>(() => Run(folder, StructureCommand.Run));
    }
}
