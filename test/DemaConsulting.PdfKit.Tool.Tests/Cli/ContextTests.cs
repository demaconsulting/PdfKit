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

namespace DemaConsulting.PdfKit.Tool.Tests;

/// <summary>
///     Unit tests for the Context class.
/// </summary>
[Collection("Sequential")]
public class ContextTests
{
    /// <summary>
    ///     Test creating a context with no arguments.
    /// </summary>
    [Fact]
    public void Context_Create_NoArguments_ReturnsDefaultContext()
    {
        // Act: execute the operation being tested
        using var context = Context.Create([]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.False(context.Help);
        Assert.False(context.Silent);
        Assert.False(context.Validate);
        Assert.Null(context.ResultsFile);
        Assert.Equal(1, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the version flag.
    /// </summary>
    [Fact]
    public void Context_Create_VersionFlag_SetsVersionTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--version"]);

        // Assert: verify expected behavior
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short version flag.
    /// </summary>
    [Fact]
    public void Context_Create_ShortVersionFlag_SetsVersionTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-v"]);

        // Assert: verify expected behavior
        Assert.True(context.Version);
        Assert.False(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the help flag.
    /// </summary>
    [Fact]
    public void Context_Create_HelpFlag_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--help"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -h.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_H_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-h"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the short help flag -?.
    /// </summary>
    [Fact]
    public void Context_Create_ShortHelpFlag_Question_SetsHelpTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["-?"]);

        // Assert: verify expected behavior
        Assert.False(context.Version);
        Assert.True(context.Help);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the silent flag.
    /// </summary>
    [Fact]
    public void Context_Create_SilentFlag_SetsSilentTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--silent"]);

        // Assert: verify expected behavior
        Assert.True(context.Silent);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the validate flag.
    /// </summary>
    [Fact]
    public void Context_Create_ValidateFlag_SetsValidateTrue()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--validate"]);

        // Assert: verify expected behavior
        Assert.True(context.Validate);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the results flag.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_SetsResultsFile()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--results", "test.trx"]);

        // Assert: verify expected behavior
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with the log flag.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OpensLogFile()
    {
        // Arrange: setup test conditions
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.PathOf("test.log");

        // Act: execute the operation being tested
        using (var context = Context.Create(["--log", logFile]))
        {
            context.WriteLine("Test message");
            Assert.Equal(0, context.ExitCode);
        }

        // Assert: verify expected behavior
        // Verify log file was written
        Assert.True(File.Exists(logFile));
        var logContent = File.ReadAllText(logFile);
        Assert.Contains("Test message", logContent);
    }

    /// <summary>
    ///     Test creating a context with an unknown argument throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));
        Assert.Contains("Unsupported argument", exception.Message);
    }

    /// <summary>
    ///     Test that an argument error message is exactly the intended text, with no parameter-name suffix.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownArgument_MessageHasNoParameterName()
    {
        // Act: parse an unknown argument
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--unknown"]));

        // Assert: the message is the intended text only, as Program prints it to the user
        Assert.Equal("Unsupported argument '--unknown'", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --log value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the log file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log", "--silent"]));

        // Assert: the usual missing-value error is reported instead of taking '--silent' as the file name
        Assert.Equal("--log requires a filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that an option of the tool given in place of the --results value is reported as a missing value.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_FollowedByOption_ThrowsArgumentException()
    {
        // Act: give another option of the tool where the results file name belongs
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results", "--validate"]));

        // Assert: the usual missing-value error is reported
        Assert.Equal("--results requires a results filename argument", exception.Message);
    }

    /// <summary>
    ///     Test that a value starting with '-' that is not an option of the tool is still accepted.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_DashPrefixedValue_SetsResultsFile()
    {
        // Act: give a file name that starts with '-' but is not an option name
        using var context = Context.Create(["--results", "-results.trx"]);

        // Assert: the value is taken as the file name
        Assert.Equal("-results.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --log flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--log"]));
        Assert.Contains("--log", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --results flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultsFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--results"]));
        Assert.Contains("--results", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the --result alias flag (legacy alias for --results).
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_SetsResultsFile()
    {
        // Act: execute the operation using the legacy --result alias
        using var context = Context.Create(["--result", "test.trx"]);

        // Assert: verify --result sets ResultsFile identically to --results
        Assert.Equal("test.trx", context.ResultsFile);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --result flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_ResultAliasFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--result"]));
        Assert.Contains("--result", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with the depth flag.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_SetsHeadingDepth()
    {
        // Act: execute the operation being tested
        using var context = Context.Create(["--depth", "3"]);

        // Assert: verify expected behavior
        Assert.Equal(3, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with no depth flag returns default heading depth of 1.
    /// </summary>
    [Fact]
    public void Context_Create_NoDepthFlag_ReturnsDefaultHeadingDepth()
    {
        // Act: execute the operation being tested
        using var context = Context.Create([]);

        // Assert: verify default depth is 1
        Assert.Equal(1, context.HeadingDepth);
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test creating a context with --depth flag but no value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_WithoutValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and non-integer value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_NonIntegerValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "abc"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and zero value throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_ZeroValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "0"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test creating a context with --depth flag and value exceeding maximum throws exception.
    /// </summary>
    [Fact]
    public void Context_Create_DepthFlag_ExceedsMaxValue_ThrowsArgumentException()
    {
        // Act & Assert
        var exception = Assert.Throws<ArgumentException>(() => Context.Create(["--depth", "7"]));
        Assert.Contains("--depth", exception.Message);
    }

    /// <summary>
    ///     Test WriteLine writes to console output when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteLine("Test message");

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.Contains("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteLine does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteLine_Silent_DoesNotWriteToConsole()
    {
        // Arrange: setup test conditions
        var originalOut = Console.Out;
        try
        {
            using var outWriter = new StringWriter();
            Console.SetOut(outWriter);
            using var context = Context.Create(["--silent"]);

            // Act: execute the operation being tested
            context.WriteLine("Test message");

            // Assert: verify expected behavior
            var output = outWriter.ToString();
            Assert.DoesNotContain("Test message", output);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    ///     Test WriteError does not write to console when silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_Silent_DoesNotWriteToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create(["--silent"]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert - error output should be suppressed in silent mode
            var output = errWriter.ToString();
            Assert.DoesNotContain("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError sets exit code to 1.
    /// </summary>
    [Fact]
    public void Context_WriteError_SetsErrorExitCode()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            Assert.Equal(1, context.ExitCode);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to console when not silent.
    /// </summary>
    [Fact]
    public void Context_WriteError_NotSilent_WritesToConsole()
    {
        // Arrange: setup test conditions
        var originalError = Console.Error;
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using var context = Context.Create([]);

            // Act: execute the operation being tested
            context.WriteError("Test error message");

            // Assert: verify expected behavior
            var output = errWriter.ToString();
            Assert.Contains("Test error message", output);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test WriteError writes message to log file when logging is enabled.
    /// </summary>
    [Fact]
    public void Context_WriteError_WritesToLogFile()
    {
        // Arrange: setup test conditions
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.PathOf("test.log");

        // Act - use silent to avoid console output; verify the error still goes to the log
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            context.WriteError("Test error in log");
            Assert.Equal(1, context.ExitCode);
        }

        // Assert - log file should contain the error message
        Assert.True(File.Exists(logFile));
        var logContent = File.ReadAllText(logFile);
        Assert.Contains("Test error in log", logContent);
    }

    /// <summary>
    ///     Test creating a context with --log flag pointing to an invalid path throws InvalidOperationException.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_InvalidPath_ThrowsInvalidOperationException()
    {
        // Arrange: a path that cannot be opened as a file (directory or invalid characters)
        // Use a directory path so it cannot be opened as a file
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var invalidLogPath = workspace.Path; // the folder itself, not a file

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", invalidLogPath]));
    }

    /// <summary>
    ///     Test that --log creates the folder of the log file when it does not exist.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_MissingFolder_CreatesLogFile()
    {
        // Arrange: a log file path below a folder that does not exist
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.PathOf(Path.Join("missing", "deeper", "output.log"));

        // Act: open the log and write to it
        using (var context = Context.Create(["--log", logFile]))
        {
            context.WriteLine("Test message");
        }

        // Assert: the folder and the log file were created
        Assert.Contains("Test message", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that --log replaces an existing log file instead of appending to it or writing through it.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_ExistingLogFile_ReplacesOldContent()
    {
        // Arrange: a log file with old content
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.WriteText("old.log", "OLD CONTENT THAT IS LONGER THAN THE NEW LOG");

        // Act: open the log and write to it
        using (var context = Context.Create(["--log", logFile]))
        {
            context.WriteLine("New message");
        }

        // Assert: only the new message is there, and the folder holds only the log
        var content = File.ReadAllText(logFile);
        Assert.Contains("New message", content);
        Assert.DoesNotContain("OLD CONTENT", content);
        Assert.Equal([logFile], Directory.GetFileSystemEntries(workspace.Path));
    }

    /// <summary>
    ///     Test that --log refuses a path that names a file the command uses (an input, an output, an input with a page
    ///     range, a hard link to an input, or the results file) and leaves that file untouched.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_NamesFileOfCommand_ThrowsArgumentExceptionAndKeepsFile()
    {
        // Arrange: an input file and a hard link to it
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var input = workspace.WriteText("in.pdf", "INPUT");
        var link = LinkGate.Create(workspace, LinkKind.HardLink, "link.pdf", "in.pdf");
        var spelled = Path.Join(workspace.Path, "sub", "..", "in.pdf");

        // Act / Assert: each way of naming the file as the log is refused, and the file keeps its content
        var errors = new[]
        {
            Assert.Throws<ArgumentException>(() => Context.Create(["merge", "-o", workspace.PathOf("out.pdf"), input, "--log", input])),
            Assert.Throws<ArgumentException>(() => Context.Create(["--log", input, "merge", "-o", workspace.PathOf("out.pdf"), input + ":1-2"])),
            Assert.Throws<ArgumentException>(() => Context.Create(["pages", input, "-o", workspace.PathOf("out.pdf"), "--log", spelled])),
            Assert.Throws<ArgumentException>(() => Context.Create(["info", input, "--log", link])),
            Assert.Throws<ArgumentException>(() => Context.Create(["decrypt", "x.pdf", "-o", input, "--log", input])),
            Assert.Throws<ArgumentException>(() => Context.Create(["--validate", "--results", input, "--log", input]))
        };
        Assert.All(errors, error =>
        {
            Assert.Contains("The log file", error.Message, StringComparison.Ordinal);
            Assert.Contains("choose a different log file", error.Message, StringComparison.Ordinal);
        });
        Assert.Equal("INPUT", File.ReadAllText(input));
        Assert.Equal("INPUT", File.ReadAllText(link));
        Assert.Equal(new[] { input, link }.Order(), Directory.GetFileSystemEntries(workspace.Path).Order());
    }

    /// <summary>
    ///     Test that --log accepts a path that differs from every file of the command.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_DifferentFromFilesOfCommand_OpensLog()
    {
        // Arrange: an input file and a log path
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var input = workspace.WriteText("in.pdf", "INPUT");
        var logFile = workspace.PathOf("run.log");

        // Act: create a context for a command whose arguments include text that is not a path
        using (var context = Context.Create(["metadata", input, "-o", workspace.PathOf("out.pdf"), "--set", "Title=a:b", "--log", logFile]))
        {
            context.WriteLine("Logged");
        }

        // Assert: the log holds the message and the input is unchanged
        Assert.Contains("Logged", File.ReadAllText(logFile), StringComparison.Ordinal);
        Assert.Equal("INPUT", File.ReadAllText(input));
    }

    /// <summary>
    ///     Test that a log file that is a hard link to another file is replaced as a name and never written through.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_LogIsHardLinkToOtherFile_ReplacesLinkAndKeepsOtherFile()
    {
        // Arrange: a file and a hard link to its data, which hard links need no privilege to create
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var other = workspace.WriteText("other.txt", "OTHER FILE");
        var logFile = LinkGate.Create(workspace, LinkKind.HardLink, "linked.log", "other.txt");

        // Act: open the log through the hard link and write to it
        using (var context = Context.Create(["--log", logFile]))
        {
            context.WriteLine("New message");
        }

        // Assert: the other file keeps its content and the log name holds the new message
        Assert.Equal("OTHER FILE", File.ReadAllText(other));
        Assert.Contains("New message", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that a log file that cannot be opened keeps the previous log intact.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_OpenFails_KeepsPreviousLog()
    {
        // Arrange: a log file with old content that cannot be replaced: on Windows another handle holds it, so the
        // new file cannot be renamed over it; elsewhere the folder is read-only, so the new file cannot be created
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.WriteText("logs/old.log", "PREVIOUS LOG");
        var folder = workspace.PathOf("logs");
        var original = OperatingSystem.IsWindows() ? default : File.GetUnixFileMode(folder);
        try
        {
            // On Windows another handle holds the log until the end of the block
            using (OperatingSystem.IsWindows() ? new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.None) : null)
            {
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                    if (CanCreateFile(workspace, "logs/probe.tmp"))
                    {
                        Assert.Skip("The process ignores folder permissions (for example it runs as root).");
                    }
                }

                // Act: opening the log fails
                var exception = Assert.Throws<InvalidOperationException>(() => Context.Create(["--log", logFile]));

                // Assert: the error names the log file
                Assert.Contains("Failed to open log file", exception.Message, StringComparison.Ordinal);
            }
        }
        finally
        {
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(folder, original);
            }
        }

        // Assert: the previous content is untouched
        Assert.Equal("PREVIOUS LOG", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Tells whether a file can be created in the scratch folder, and removes it again.
    /// </summary>
    /// <param name="workspace">The scratch folder.</param>
    /// <param name="relative">The relative path of the probe file.</param>
    /// <returns><see langword="true"/> when the file could be created.</returns>
    private static bool CanCreateFile(ScratchDirectory workspace, string relative)
    {
        try
        {
            workspace.WriteText(relative, "probe");
            workspace.Scope.Delete(relative);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
    /// <summary>
    ///     Test that the first argument that is not an option is the command, and the rest are its arguments.
    /// </summary>
    [Fact]
    public void Context_Create_Command_ParsesCommandAndArguments()
    {
        // Act: parse a command with a positional argument and options of its own
        using var context = Context.Create(["merge", "-o", "out.pdf", "a.pdf:1-2", "--password", "p"]);

        // Assert: the command is named, and everything after it is left to the command
        Assert.Equal("merge", context.Command);
        Assert.Equal(["-o", "out.pdf", "a.pdf:1-2", "--password", "p"], context.CommandArguments);
    }

    /// <summary>
    ///     Test that the global options are accepted before and after the command and are not command arguments.
    /// </summary>
    [Fact]
    public void Context_Create_GlobalOptionsAroundCommand_AreNotCommandArguments()
    {
        // Act: give --silent before the command and --depth after it
        using var context = Context.Create(["--silent", "info", "a.pdf", "--depth", "2"]);

        // Assert: both global options took effect and only the file is a command argument
        Assert.True(context.Silent);
        Assert.Equal(2, context.HeadingDepth);
        Assert.Equal("info", context.Command);
        Assert.Equal(["a.pdf"], context.CommandArguments);
    }

    /// <summary>
    ///     Test that a run without a command has no command and no command arguments.
    /// </summary>
    [Fact]
    public void Context_Create_NoCommand_CommandIsNull()
    {
        // Act: parse only a global option
        using var context = Context.Create(["--validate"]);

        // Assert: there is no command
        Assert.Null(context.Command);
        Assert.Empty(context.CommandArguments);
    }

    /// <summary>
    ///     Test that an unknown option before the command is still an error, while one after it is left to the command.
    /// </summary>
    [Fact]
    public void Context_Create_UnknownOptionBeforeCommand_ThrowsButAfterCommandIsKept()
    {
        // Act / Assert: before the command it is rejected; after it, it is the command's argument
        Assert.Throws<ArgumentException>(() => Context.Create(["--bogus", "info"]));
        using var context = Context.Create(["info", "--bogus"]);
        Assert.Equal(["--bogus"], context.CommandArguments);
    }

    /// <summary>
    ///     Test that --log reports an InvalidOperationException when the folder of the log file cannot be created.
    /// </summary>
    [Fact]
    public void Context_Create_LogFlag_FolderCannotBeCreated_ThrowsInvalidOperationException()
    {
        // Arrange: a file that stands where the folder of the log file must be
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var blockingFile = workspace.WriteText("blocker.txt", "not a folder");

        // Act & Assert: the usual log-open error is reported
        var exception = Assert.Throws<InvalidOperationException>(() =>
            Context.Create(["--log", Path.Join(blockingFile, "output.log")]));
        Assert.StartsWith("Failed to open log file", exception.Message);
    }

    /// <summary>
    ///     Test that WriteWarning writes to stderr and not to stdout, does not mark the context as failed, and is
    ///     recorded in the log file.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_StderrWithoutErrorExitCode()
    {
        // Arrange: the console captured, a context that logs
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.PathOf("warning.log");
        try
        {
            using var outWriter = new StringWriter();
            using var errWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errWriter);
            using (var context = Context.Create(["--log", logFile]))
            {
                // Act: write a warning, and then an error for contrast
                context.WriteWarning("Test warning message");
                var exitAfterWarning = context.ExitCode;
                context.WriteError("Test error message");

                // Assert: the warning went to stderr only and did not fail the run; the error does
                Assert.Equal(0, exitAfterWarning);
                Assert.Equal(1, context.ExitCode);
            }

            Assert.Contains("Test warning message", errWriter.ToString(), StringComparison.Ordinal);
            Assert.DoesNotContain("Test warning message", outWriter.ToString(), StringComparison.Ordinal);
            Assert.Contains("Test warning message", File.ReadAllText(logFile), StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that WriteWarning does not write to the console when silent, but is still recorded in the log file and
    ///     leaves the exit code unchanged.
    /// </summary>
    [Fact]
    public void Context_WriteWarning_Silent_LogOnly()
    {
        // Arrange: the console captured, a silent context that logs
        var originalError = Console.Error;
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.PathOf("silent-warning.log");
        try
        {
            using var errWriter = new StringWriter();
            Console.SetError(errWriter);
            using (var context = Context.Create(["--silent", "--log", logFile]))
            {
                // Act: write a warning
                context.WriteWarning("Silent warning message");

                // Assert: no failure
                Assert.Equal(0, context.ExitCode);
            }

            // Assert: nothing on the console, but the log has it
            Assert.DoesNotContain("Silent warning message", errWriter.ToString(), StringComparison.Ordinal);
            Assert.Contains("Silent warning message", File.ReadAllText(logFile), StringComparison.Ordinal);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }
}


