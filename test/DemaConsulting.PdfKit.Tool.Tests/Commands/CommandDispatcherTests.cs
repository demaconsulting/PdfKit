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
using DemaConsulting.PdfKit.Tool.Cli;
using DemaConsulting.PdfKit.Tool.Commands;
using static DemaConsulting.PdfKit.Tool.Tests.Commands.CommandTestSupport;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="CommandDispatcher"/> class.
/// </summary>
[Collection("Sequential")]
public class CommandDispatcherTests
{
    /// <summary>
    ///     Runs the dispatcher for a command line and returns the log output and the exit code.
    /// </summary>
    /// <param name="folder">The folder for the log file.</param>
    /// <param name="args">The command line after the log options.</param>
    /// <returns>The output and the exit code.</returns>
    private static (string Output, int ExitCode) Dispatch(ScratchDirectory folder, params string[] args)
    {
        // A log file that exists already is replaced, so every dispatch starts with an empty log
        var log = folder.PathOf("dispatch.log");
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", log, .. args]))
        {
            CommandDispatcher.Run(context);
            exitCode = context.ExitCode;
        }

        return (File.ReadAllText(log), exitCode);
    }

    /// <summary>
    ///     Test that the dispatcher runs the command the context names.
    /// </summary>
    [Fact]
    public void CommandDispatcher_Run_KnownCommand_RunsIt()
    {
        // Arrange: a two-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(2));

        // Act: dispatch the info command
        var (output, exitCode) = Dispatch(folder, "info", path);

        // Assert: the summary was printed
        Assert.Equal(0, exitCode);
        Assert.Contains("Pages: 2", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an unknown command is an error that lists the commands.
    /// </summary>
    [Fact]
    public void CommandDispatcher_Run_UnknownCommand_WritesErrorWithCommandList()
    {
        // Arrange: a temporary folder for the log
        using var folder = ScratchDirectory.Create("pdfkit_test_");

        // Act: dispatch a command that does not exist
        var (output, exitCode) = Dispatch(folder, "bogus");

        // Assert: exit code 1 and a message that names the command and the valid ones
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Unknown command 'bogus'", output, StringComparison.Ordinal);
        Assert.Contains("check-ua", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an expected failure of a command is written as an error with exit code 1.
    /// </summary>
    [Fact]
    public void CommandDispatcher_Run_ExpectedFailure_WritesErrorLine()
    {
        // Arrange: a path that does not exist
        using var folder = ScratchDirectory.Create("pdfkit_test_");

        // Act: dispatch info for it
        var (output, exitCode) = Dispatch(folder, "info", folder.PathOf("missing.pdf"));

        // Assert: the error line is in the log and the exit code is 1
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: File not found", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an unsupported option of a command is an error that names the command.
    /// </summary>
    [Fact]
    public void CommandDispatcher_Run_UnsupportedCommandOption_WritesErrorLine()
    {
        // Arrange: a temporary folder for the log
        using var folder = ScratchDirectory.Create("pdfkit_test_");

        // Act: dispatch info with an option it does not have
        var (output, exitCode) = Dispatch(folder, "info", "--bogus", "a.pdf");

        // Assert: the error names the option and the command
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Unsupported option '--bogus' for command 'info'", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that running without a command is an error of the caller.
    /// </summary>
    [Fact]
    public void CommandDispatcher_Run_NoCommand_ThrowsInvalidOperationException()
    {
        // Arrange: a context without a command
        using var context = Context.Create(["--silent"]);

        // Act / Assert: the dispatcher needs a command
        Assert.Throws<InvalidOperationException>(() => CommandDispatcher.Run(context));
    }

    /// <summary>
    ///     Test that running a command makes the console encoding UTF-8 without a byte order mark.
    /// </summary>
    [Fact]
    public void CommandDispatcher_Run_Command_SetsConsoleOutputEncodingToUtf8()
    {
        // Arrange: a document and the console encoding to restore afterwards
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));
        var original = Console.OutputEncoding;
        try
        {
            // Act: dispatch a command
            Dispatch(folder, "info", path);

            // Assert: the console writes UTF-8 and emits no byte order mark
            Assert.Equal("utf-8", Console.OutputEncoding.WebName);
            Assert.Empty(Console.OutputEncoding.GetPreamble());
        }
        finally
        {
            Console.OutputEncoding = original;
        }
    }

    /// <summary>
    ///     Test that the command names are listed in the documented order.
    /// </summary>
    [Fact]
    public void CommandDispatcher_CommandNames_Listed_AreTheTenCommands()
    {
        // Act / Assert: the list is the documented set, in the documented order
        Assert.Equal(
            ["info", "text", "structure", "merge", "pages", "metadata", "decrypt", "verify", "check-ua", "check-pdfa"],
            CommandDispatcher.CommandNames);
    }
}
