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
using DemaConsulting.PdfKit.Tool.SelfTest;

namespace DemaConsulting.PdfKit.Tool.Tests;

/// <summary>
///     Unit tests for the Validation class.
/// </summary>
[Collection("Sequential")]
public class ValidationTests
{
    /// <summary>
    ///     Test that Run throws ArgumentNullException when context is null.
    /// </summary>
    [Fact]
    public void Validation_Run_NullContext_ThrowsArgumentNullException()
    {
        // Arrange: setup test conditions
        // No setup required — null is the input under test.

        // Act & Assert: invoke Run with null context and verify ArgumentNullException is thrown
        Assert.Throws<ArgumentNullException>(() => Validation.Run(null!));
    }

    /// <summary>
    ///     Test that Run prints a summary containing total, passed, and failed counts.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_PrintsSummary()
    {
        // Arrange: setup unique log file path to capture silent context output
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.PathOf("validation_test.log");
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            // Act: run validation with silent context and log file
            Validation.Run(context);
        }

        // Assert: verify summary lines are written to log file
        var logContent = File.ReadAllText(logFile);
        Assert.Contains("Total Tests:", logContent);
        Assert.Contains("Passed:", logContent);
        Assert.Contains("Failed:", logContent);
    }

    /// <summary>
    ///     Test that every row of the validation information table has the same width.
    /// </summary>
    [Fact]
    public void Validation_Run_InformationTable_AllRowsHaveSameWidth()
    {
        // Arrange: setup unique log file path to capture silent context output
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.PathOf("validation_test.log");
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            // Act: run validation, which writes the information table
            Validation.Run(context);
        }

        // Assert: the header, separator, and all five value rows have one width
        var rows = File.ReadAllLines(logFile).Where(line => line.StartsWith('|')).ToList();
        Assert.Equal(7, rows.Count);
        Assert.All(rows, row => Assert.Equal(rows[0].Length, row.Length));
        Assert.Contains(rows, row => row.StartsWith("| Time Stamp", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that the information table keeps one width when a name or value is longer than its
    ///     column minimum.
    /// </summary>
    [Fact]
    public void Validation_FormatInformationTable_LongEntries_AllLinesHaveSameWidth()
    {
        // Arrange: one name longer than the 19-character minimum and one value longer than 50
        (string Name, string Value)[] rows =
        [
            ("Short", "value"),
            ("A Name Longer Than The Column", new string('x', 80))
        ];

        // Act: format the table
        var lines = Validation.FormatInformationTable(rows);

        // Assert: header, separator, and both rows share one width, wide enough for the long entries
        Assert.Equal(4, lines.Count);
        Assert.All(lines, line => Assert.Equal(lines[0].Length, line.Length));
        Assert.StartsWith("| Information ", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("| :", lines[1], StringComparison.Ordinal);
        Assert.Contains("| A Name Longer Than The Column |", lines[3], StringComparison.Ordinal);
        Assert.Contains(new string('x', 80), lines[3], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that Run exercises every PDF command and every self-test passes.
    /// </summary>
    [Fact]
    public void Validation_Run_PdfCommands_EveryCommandHasPassingSelfTest()
    {
        // Arrange: a log file that captures the silent output
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.PathOf("validation_test.log");
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            // Act: run validation
            Validation.Run(context);
            exitCode = context.ExitCode;
        }

        // Assert: one passing line per command, and no failure
        var logContent = File.ReadAllText(logFile);
        Assert.Equal(0, exitCode);
        foreach (var name in new[] { "Info", "Text", "Structure", "Merge", "Pages", "Metadata", "Decrypt", "Verify", "CheckUa", "CheckPdfA" })
        {
            Assert.Contains($"PdfKitTool_{name}Command - Passed", logContent, StringComparison.Ordinal);
        }

        // Assert: the hard-link refusal passed, or was skipped with a reason on a machine without hard links
        Assert.Matches("PdfKitTool_OutputIsInputRefusal - (Passed|Skipped: .+)", logContent);
    }

    /// <summary>
    ///     Test that Run exits with code zero when all self-validation tests pass.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_ExitCodeIsZero()
    {
        // Arrange: create silent context for validation run
        using var context = Context.Create(["--silent"]);

        // Act: run validation with silent context
        Validation.Run(context);

        // Assert: verify exit code is zero indicating successful validation
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that Run writes a valid TRX file when the results path ends with .trx.
    /// </summary>
    [Fact]
    public void Validation_Run_WithTrxResultsFile_WritesTrxFile()
    {
        // Arrange: setup TRX file path for test results output
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var trxFile = workspace.PathOf("validation_test.trx");
        using var context = Context.Create(["--silent", "--results", trxFile]);

        // Act: run validation with TRX results output
        Validation.Run(context);

        // Assert: verify TRX file is created with expected content
        Assert.True(File.Exists(trxFile));
        var content = File.ReadAllText(trxFile);
        Assert.Contains("<TestRun", content);
    }

    /// <summary>
    ///     Test that Run writes the results file into a folder that does not exist yet.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFileInMissingFolder_WritesFile()
    {
        // Arrange: a TRX path below a folder that does not exist
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var trxFile = workspace.PathOf(Path.Join("missing", "results", "validation.trx"));
        using var context = Context.Create(["--silent", "--results", trxFile]);

        // Act: run validation with the results file in the missing folder
        Validation.Run(context);

        // Assert: the folder and the TRX file were created, and no error was reported
        Assert.Contains("<TestRun", File.ReadAllText(trxFile));
        Assert.Equal(0, context.ExitCode);
    }

    /// <summary>
    ///     Test that Run reports an error and sets exit code 1 when the results folder cannot be created.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFolderBlockedByFile_ReportsError()
    {
        // Arrange: a file that stands where the folder of the results file must be, and a log to capture errors
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var blockingFile = workspace.WriteText("blocker.txt", "not a folder");
        var logFile = workspace.PathOf("validation_test.log");
        var trxFile = Path.Join(blockingFile, "validation.trx");
        using (var context = Context.Create(["--silent", "--log", logFile, "--results", trxFile]))
        {
            // Act: run validation with the results file below the blocking file
            Validation.Run(context);

            // Assert: the error sets exit code 1
            Assert.Equal(1, context.ExitCode);
        }

        // Assert: the error is reported in the usual form
        Assert.Contains("Error: Failed to write results file:", File.ReadAllText(logFile));
    }

    /// <summary>
    ///     Test that Run writes a valid JUnit XML file when the results path ends with .xml.
    /// </summary>
    [Fact]
    public void Validation_Run_WithXmlResultsFile_WritesXmlFile()
    {
        // Arrange: setup XML file path for JUnit results output
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var xmlFile = workspace.PathOf("validation_test.xml");
        using var context = Context.Create(["--silent", "--results", xmlFile]);

        // Act: run validation with XML results output
        Validation.Run(context);

        // Assert: verify XML file is created with JUnit format content
        Assert.True(File.Exists(xmlFile));
        var content = File.ReadAllText(xmlFile);
        Assert.Contains("<testsuites", content);
    }

    /// <summary>
    ///     Test that Run does not write a results file when the extension is unsupported.
    /// </summary>
    [Fact]
    public void Validation_Run_WithUnsupportedResultsFormat_DoesNotWriteFile()
    {
        // Arrange: setup unsupported file extension and log file to capture error output
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var jsonFile = workspace.PathOf("validation_test.json");
        var logFile = workspace.PathOf("validation_test.log");
        using (var context = Context.Create(["--silent", "--results", jsonFile, "--log", logFile]))
        {
            // Act: run validation with unsupported results file extension
            Validation.Run(context);

            // Assert context state while still valid: no results file and non-zero exit code
            Assert.False(File.Exists(jsonFile));
            Assert.Equal(1, context.ExitCode);
        }

        // Assert log content after disposal to ensure the log writer has been closed and flushed
        Assert.True(File.Exists(logFile));
        var logContent = File.ReadAllText(logFile);
        Assert.Contains("Unsupported results file format", logContent);
    }

    /// <summary>
    ///     Test that an exception of a check that is not the failed creation of a link fails the self-test, even when
    ///     it is a <see cref="NotSupportedException"/>.
    /// </summary>
    [Fact]
    public void Validation_RunSelfTest_UnrelatedNotSupportedException_FailsTheSelfTest()
    {
        // Arrange: a check that throws a NotSupportedException that has nothing to do with links
        using var context = Context.Create(["--silent"]);
        var results = new DemaConsulting.TestResults.TestResults { Name = "test" };

        // Act: run it as a self-test
        Validation.RunSelfTest(context, results, "Unrelated", _ => throw new NotSupportedException("a defect"));

        // Assert: the self-test failed, the run reports an error, and nothing was reported as skipped
        var result = Assert.Single(results.Results);
        Assert.Equal(DemaConsulting.TestResults.TestOutcome.Failed, result.Outcome);
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    ///     Test that a hard link that cannot be created makes the self-test skipped with the reason, without running
    ///     the command.
    /// </summary>
    [Fact]
    public void Validation_RunSelfTest_HardLinkUnavailable_IsSkippedWithReason()
    {
        // Arrange: a log that captures the output, and a way to create the link that always refuses
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var logFile = workspace.PathOf("skip.log");
        var results = new DemaConsulting.TestResults.TestResults { Name = "test" };
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            // Act: run the hard-link self-test with a link creator that reports a reason
            Validation.RunSelfTest(
                context,
                results,
                "PdfKitTool_OutputIsInputRefusal",
                dir => Validation.CheckHardLinkOutputRefusal(dir, _ => (false, "no privilege")));
            exitCode = context.ExitCode;
        }

        // Assert: neither passed nor failed, the reason is reported, and the run is not an error
        var result = Assert.Single(results.Results);
        Assert.Equal(DemaConsulting.TestResults.TestOutcome.Inconclusive, result.Outcome);
        Assert.Contains("no privilege", result.ErrorMessage, StringComparison.Ordinal);
        Assert.Equal(0, exitCode);
        Assert.Contains("PdfKitTool_OutputIsInputRefusal - Skipped: a hard link cannot be created here: no privilege", File.ReadAllText(logFile), StringComparison.Ordinal);
    }
}
