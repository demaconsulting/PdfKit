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

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Signing;
using DemaConsulting.PdfKit.Tool.Cli;
using DemaConsulting.TestResults.IO;

namespace DemaConsulting.PdfKit.Tool.SelfTest;

/// <summary>
///     Provides self-validation functionality for the PdfKit Tool.
/// </summary>
internal static class Validation
{
    /// <summary>
    ///     Runs self-validation tests and optionally writes results to a file.
    /// </summary>
    /// <param name="context">The context containing command line arguments and program state.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <remarks>
    ///     If any self-test fails, <c>context.WriteError</c> is called for each failure, which sets
    ///     <c>context.ExitCode</c> to 1 as a side-effect. If a results file is requested and its
    ///     extension is unsupported, <c>context.WriteError</c> is also called, resulting in a
    ///     non-zero exit code.
    /// </remarks>
    public static void Run(Context context)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(context);

        // Print validation header
        PrintValidationHeader(context);

        // Create test results collection
        var testResults = new DemaConsulting.TestResults.TestResults
        {
            Name = "PdfKit Tool Self-Validation"
        };

        // Run core functionality tests
        RunVersionTest(context, testResults);
        RunHelpTest(context, testResults);

        // Run the PDF command tests on documents generated in memory
        RunCommandTests(context, testResults);

        // Calculate totals
        var totalTests = testResults.Results.Count;
        var passedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Passed);
        var failedTests = testResults.Results.Count(t => t.Outcome == DemaConsulting.TestResults.TestOutcome.Failed);

        // Print summary
        context.WriteLine("");
        context.WriteLine($"Total Tests: {totalTests}");
        context.WriteLine($"Passed: {passedTests}");
        if (failedTests > 0)
        {
            context.WriteError($"Failed: {failedTests}");
        }
        else
        {
            context.WriteLine($"Failed: {failedTests}");
        }

        // Write results file if requested
        if (context.ResultsFile != null)
        {
            WriteResultsFile(context, testResults);
        }
    }

    /// <summary>
    ///     Minimum width of the name column of the validation information table.
    /// </summary>
    private const int MinimumNameWidth = 19;

    /// <summary>
    ///     Minimum width of the value column of the validation information table.
    /// </summary>
    /// <remarks>
    ///     Typical values fit in 50 characters; a longer value widens the whole column so every line
    ///     of the table keeps the same width.
    /// </remarks>
    private const int MinimumValueWidth = 50;

    /// <summary>
    ///     Prints the validation header with system information.
    /// </summary>
    /// <param name="context">The context for output.</param>
    private static void PrintValidationHeader(Context context)
    {
        var heading = new string('#', context.HeadingDepth);
        context.WriteLine($"{heading} DEMA Consulting PdfKit Tool");
        context.WriteLine("");

        // Collect the rows first so each column can be as wide as its longest entry
        (string Name, string Value)[] rows =
        [
            ("Tool Version", Program.Version),
            ("Machine Name", Environment.MachineName),
            ("OS Version", RuntimeInformation.OSDescription),
            ("DotNet Runtime", RuntimeInformation.FrameworkDescription),
            ("Time Stamp", $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC")
        ];
        foreach (var line in FormatInformationTable(rows))
        {
            context.WriteLine(line);
        }

        context.WriteLine("");
    }

    /// <summary>
    ///     Formats the validation information table as Markdown lines of one width.
    /// </summary>
    /// <remarks>
    ///     The header, the separator, and every row are padded from the same two column widths: each
    ///     column is as wide as its minimum or its longest entry (including the header text), whichever
    ///     is larger.
    /// </remarks>
    /// <param name="rows">The name and value of each row of the table.</param>
    /// <returns>The header line, the separator line, and one line per row.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="rows"/> is null.</exception>
    internal static IReadOnlyList<string> FormatInformationTable(IReadOnlyList<(string Name, string Value)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        // Compute each column width once, from the header text and every row
        const string nameHeader = "Information";
        const string valueHeader = "Value";
        var nameWidth = Math.Max(
            MinimumNameWidth,
            Math.Max(nameHeader.Length, rows.Select(row => row.Name.Length).DefaultIfEmpty(0).Max()));
        var valueWidth = Math.Max(
            MinimumValueWidth,
            Math.Max(valueHeader.Length, rows.Select(row => row.Value.Length).DefaultIfEmpty(0).Max()));

        // Build the header, separator, and rows from the same widths
        var lines = new List<string>(rows.Count + 2)
        {
            $"| {nameHeader.PadRight(nameWidth)} | {valueHeader.PadRight(valueWidth)} |",
            $"| :{new string('-', nameWidth - 1)} | :{new string('-', valueWidth - 1)} |"
        };
        lines.AddRange(rows.Select(row => $"| {row.Name.PadRight(nameWidth)} | {row.Value.PadRight(valueWidth)} |"));
        return lines;
    }

    /// <summary>
    ///     Runs a test for version display functionality.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunVersionTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult("PdfKitTool_VersionDisplay");

        try
        {
            using var tempDir = ScratchDirectory.Create("pdfkit_validation_");
            var logFile = tempDir.PathOf("version-test.log");

            // Build command line arguments
            var args = new List<string>
            {
                "--silent",
                "--log", logFile,
                "--version"
            };

            // Run the program
            int exitCode;
            using (var testContext = Context.Create([.. args]))
            {
                Program.Run(testContext);
                exitCode = testContext.ExitCode;
            }

            // Check if execution succeeded
            if (exitCode == 0)
            {
                // Read log content
                var logContent = tempDir.Scope.ReadAllText(logFile);

                // Verify version string is in log (version contains dots like 0.0.0)
                var versionPattern = new System.Text.RegularExpressions.Regex(
                    @"\b\d+\.\d+\.\d+",
                    System.Text.RegularExpressions.RegexOptions.None,
                    TimeSpan.FromSeconds(1));
                if (!string.IsNullOrWhiteSpace(logContent) &&
                    versionPattern.IsMatch(logContent))
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
                    context.WriteLine($"✓ PdfKitTool_VersionDisplay - Passed");
                }
                else
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                    test.ErrorMessage = "Version string not found in log";
                    context.WriteError($"✗ PdfKitTool_VersionDisplay - Failed: Version string not found in log");
                }
            }
            else
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                test.ErrorMessage = $"Program exited with code {exitCode}";
                context.WriteError($"✗ PdfKitTool_VersionDisplay - Failed: Exit code {exitCode}");
            }
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            // Intentional catch-all: whatever the program under test throws is reported as this self-test's failure
            HandleTestException(test, context, "PdfKitTool_VersionDisplay", ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }

    /// <summary>
    ///     Runs a test for help display functionality.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    private static void RunHelpTest(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult("PdfKitTool_HelpDisplay");

        try
        {
            using var tempDir = ScratchDirectory.Create("pdfkit_validation_");
            var logFile = tempDir.PathOf("help-test.log");

            // Build command line arguments
            var args = new List<string>
            {
                "--silent",
                "--log", logFile,
                "--help"
            };

            // Run the program
            int exitCode;
            using (var testContext = Context.Create([.. args]))
            {
                Program.Run(testContext);
                exitCode = testContext.ExitCode;
            }

            // Check if execution succeeded
            if (exitCode == 0)
            {
                // Read log content
                var logContent = tempDir.Scope.ReadAllText(logFile);

                // Verify help text is in log
                if (logContent.Contains("Usage:") && logContent.Contains("Options:"))
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
                    context.WriteLine($"✓ PdfKitTool_HelpDisplay - Passed");
                }
                else
                {
                    test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                    test.ErrorMessage = "Help text not found in log";
                    context.WriteError($"✗ PdfKitTool_HelpDisplay - Failed: Help text not found in log");
                }
            }
            else
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
                test.ErrorMessage = $"Program exited with code {exitCode}";
                context.WriteError($"✗ PdfKitTool_HelpDisplay - Failed: Exit code {exitCode}");
            }
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            // Intentional catch-all: whatever the program under test throws is reported as this self-test's failure
            HandleTestException(test, context, "PdfKitTool_HelpDisplay", ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }

    /// <summary>
    ///     Runs one self-test for each PDF command, on small documents that PdfKit generates in a temporary folder.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    /// <remarks>
    ///     Each test runs the command through <see cref="Program.Run"/> with <c>--silent</c> and <c>--log</c>, reads
    ///     the log, and checks the exit code and a fragment of the report. No fixture files, network, or installed
    ///     certificates are needed: the signed document uses a self-signed certificate created for the test.
    /// </remarks>
    private static void RunCommandTests(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        (string Name, Func<ScratchDirectory, string?> Check)[] tests =
        [
            ("PdfKitTool_InfoCommand", Passing(CheckInfoCommand)),
            ("PdfKitTool_TextCommand", Passing(CheckTextCommand)),
            ("PdfKitTool_StructureCommand", Passing(CheckStructureCommand)),
            ("PdfKitTool_MergeCommand", Passing(CheckMergeCommand)),
            ("PdfKitTool_PagesCommand", Passing(CheckPagesCommand)),
            ("PdfKitTool_MetadataCommand", Passing(CheckMetadataCommand)),
            ("PdfKitTool_DecryptCommand", Passing(CheckDecryptCommand)),
            ("PdfKitTool_VerifyCommand", Passing(CheckVerifyCommand)),
            ("PdfKitTool_CheckUaCommand", Passing(CheckCheckUaCommand)),
            ("PdfKitTool_CheckPdfACommand", Passing(CheckCheckPdfACommand)),
            ("PdfKitTool_OutputIsInputRefusal", CheckHardLinkOutputRefusal)
        ];

        foreach (var (name, check) in tests)
        {
            RunSelfTest(context, testResults, name, check);
        }
    }

    /// <summary>
    ///     Adapts a check that has nothing to skip to the signature of a check that can skip.
    /// </summary>
    /// <param name="check">The check, which throws when the self-test fails.</param>
    /// <returns>A check that always returns <see langword="null"/> when it does not throw.</returns>
    private static Func<ScratchDirectory, string?> Passing(Action<ScratchDirectory> check) => dir =>
    {
        check(dir);
        return null;
    };

    /// <summary>
    ///     Runs one self-test in its own scratch folder and records the outcome.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results collection.</param>
    /// <param name="name">The name of the self-test.</param>
    /// <param name="check">
    ///     The check: it returns <see langword="null"/> when the self-test passed, a reason when the machine cannot
    ///     provide what the self-test needs (the self-test is then reported as skipped, neither passed nor failed), and
    ///     throws for every failure.
    /// </param>
    internal static void RunSelfTest(
        Context context,
        DemaConsulting.TestResults.TestResults testResults,
        string name,
        Func<ScratchDirectory, string?> check)
    {
        var startTime = DateTime.UtcNow;
        var test = CreateTestResult(name);
        try
        {
            using var tempDir = ScratchDirectory.Create("pdfkit_validation_");
            var skipReason = check(tempDir);
            if (skipReason == null)
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Passed;
                context.WriteLine($"✓ {name} - Passed");
            }
            else
            {
                test.Outcome = DemaConsulting.TestResults.TestOutcome.Inconclusive;
                test.ErrorMessage = skipReason;
                context.WriteLine($"- {name} - Skipped: {skipReason}");
            }
        }
        // Generic catch is justified here as this is a test framework - any exception should be
        // recorded as a test failure to ensure robust test execution and reporting.
        catch (Exception ex)
        {
            // Intentional catch-all: whatever the program under test throws is reported as this self-test's failure
            HandleTestException(test, context, name, ex);
        }

        FinalizeTestResult(test, startTime, testResults);
    }
    /// <summary>
    ///     Checks that <c>info</c> reports the pages and the title of a generated document.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckInfoCommand(ScratchDirectory dir)
    {
        var path = WriteDocument(dir, "info.pdf", 2, "Self-test");
        var (exitCode, output) = RunCommand(dir, "info", path);
        Expect(exitCode == 0 && output.Contains("Pages: 2") && output.Contains("Title: Self-test"), $"info gave exit code {exitCode}: {output}");
    }

    /// <summary>
    ///     Checks that <c>text</c> prints the text of the pages, in reading order and raw.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckTextCommand(ScratchDirectory dir)
    {
        var path = WriteDocument(dir, "text.pdf", 2);
        var (exitCode, output) = RunCommand(dir, "text", path, "--pages", "2");
        var (rawExitCode, rawOutput) = RunCommand(dir, "text", path, "--raw");
        Expect(exitCode == 0 && output.Contains("--- Page 2 ---") && output.Contains("Self-test page 2"), $"text gave exit code {exitCode}: {output}");
        Expect(rawExitCode == 0 && rawOutput.Contains("Self-test page 1"), $"text --raw gave exit code {rawExitCode}: {rawOutput}");
    }

    /// <summary>
    ///     Checks that <c>structure</c> prints the tag tree of a generated tagged document.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckStructureCommand(ScratchDirectory dir)
    {
        var path = dir.PathOf("tagged.pdf");
        dir.Scope.WriteFile(path, CreateTaggedDocument());
        var (exitCode, output) = RunCommand(dir, "structure", path);
        Expect(exitCode == 0 && output.Contains("H1") && output.Contains("Self-test heading"), $"structure gave exit code {exitCode}: {output}");
    }

    /// <summary>
    ///     Checks that <c>merge</c> combines pages of two documents.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckMergeCommand(ScratchDirectory dir)
    {
        var first = WriteDocument(dir, "first.pdf", 2);
        var second = WriteDocument(dir, "second.pdf", 2);
        var merged = dir.PathOf("merged.pdf");
        var (exitCode, output) = RunCommand(dir, "merge", "-o", merged, first, $"{second}:2");
        var (infoExitCode, info) = RunCommand(dir, "info", merged);
        Expect(exitCode == 0, $"merge gave exit code {exitCode}: {output}");
        Expect(infoExitCode == 0 && info.Contains("Pages: 3"), $"the merged file has the wrong pages: {info}");
    }

    /// <summary>
    ///     Checks that <c>pages</c> deletes and rotates pages.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckPagesCommand(ScratchDirectory dir)
    {
        var path = WriteDocument(dir, "pages.pdf", 3);
        var shorter = dir.PathOf("shorter.pdf");
        var rotated = dir.PathOf("rotated.pdf");
        var (deleteExitCode, deleteOutput) = RunCommand(dir, "pages", path, "-o", shorter, "--delete", "2");
        var (rotateExitCode, rotateOutput) = RunCommand(dir, "pages", shorter, "-o", rotated, "--rotate", "90:1");
        var (_, info) = RunCommand(dir, "info", rotated);
        Expect(deleteExitCode == 0 && rotateExitCode == 0, $"pages failed: {deleteOutput}{rotateOutput}");
        Expect(info.Contains("Pages: 2") && info.Contains("rotation 90"), $"the changed file has the wrong pages: {info}");
    }

    /// <summary>
    ///     Checks that <c>metadata</c> sets a title that it then prints.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckMetadataCommand(ScratchDirectory dir)
    {
        var path = WriteDocument(dir, "metadata.pdf", 1);
        var titled = dir.PathOf("titled.pdf");
        var (setExitCode, setOutput) = RunCommand(dir, "metadata", path, "-o", titled, "--set", "Title=Retitled");
        var (showExitCode, show) = RunCommand(dir, "metadata", titled);
        Expect(setExitCode == 0, $"metadata --set gave exit code {setExitCode}: {setOutput}");
        Expect(showExitCode == 0 && show.Contains("Title: Retitled") && show.Contains("XMP metadata: none"), $"metadata printed: {show}");
    }

    /// <summary>
    ///     Checks that <c>decrypt</c> writes a readable copy of a document.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckDecryptCommand(ScratchDirectory dir)
    {
        var path = WriteDocument(dir, "decrypt.pdf", 2);
        var copy = dir.PathOf("copy.pdf");
        var (exitCode, output) = RunCommand(dir, "decrypt", path, "-o", copy);
        var (infoExitCode, info) = RunCommand(dir, "info", copy);
        Expect(exitCode == 0, $"decrypt gave exit code {exitCode}: {output}");
        Expect(infoExitCode == 0 && info.Contains("Pages: 2") && info.Contains("Encrypted: no"), $"the copy is wrong: {info}");
    }

    /// <summary>
    ///     Checks that <c>verify</c> trusts the signature of a signed document, and rejects a tampered copy.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckVerifyCommand(ScratchDirectory dir)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=PdfKit Self-Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        var root = dir.PathOf("root.cer");
        dir.Scope.WriteFile(root, certificate.Export(X509ContentType.Cert));

        // Sign a generated document, then change a byte of the header version of a copy to break its digest
        var unsigned = dir.Scope.ReadAllBytes(WriteDocument(dir, "unsigned.pdf", 1));
        var signed = PdfDocumentSigner.SignAsync(unsigned, new PdfCertificateSigner(certificate)).GetAwaiter().GetResult();
        var signedPath = dir.PathOf("signed.pdf");
        dir.Scope.WriteFile(signedPath, signed);
        var tamperedPath = dir.PathOf("tampered.pdf");
        signed[7] = signed[7] == (byte)'3' ? (byte)'4' : (byte)'3';
        dir.Scope.WriteFile(tamperedPath, signed);

        var (exitCode, output) = RunCommand(dir, "verify", signedPath, "--trust", root);
        var (tamperedExitCode, tamperedOutput) = RunCommand(dir, "verify", tamperedPath);
        Expect(exitCode == 0 && output.Contains("Trusted: yes"), $"verify gave exit code {exitCode}: {output}");
        Expect(tamperedExitCode == 1 && tamperedOutput.Contains("Intact: no"), $"verify of the tampered copy gave exit code {tamperedExitCode}: {tamperedOutput}");
    }

    /// <summary>
    ///     Checks that <c>check-ua</c> reports the issues of an untagged document with exit code 1.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckCheckUaCommand(ScratchDirectory dir)
    {
        var path = WriteDocument(dir, "untagged.pdf", 1);
        var (exitCode, output) = RunCommand(dir, "check-ua", path);
        Expect(exitCode == 1 && output.Contains("NotTagged"), $"check-ua gave exit code {exitCode}: {output}");
    }

    /// <summary>
    ///     Checks that <c>check-pdfa</c> reports the issues of a document that is not PDF/A with exit code 1.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    private static void CheckCheckPdfACommand(ScratchDirectory dir)
    {
        var path = WriteDocument(dir, "not-pdfa.pdf", 1);
        var (exitCode, output) = RunCommand(dir, "check-pdfa", path);
        Expect(exitCode == 1 && output.Contains("MissingIdentification"), $"check-pdfa gave exit code {exitCode}: {output}");
    }

    /// <summary>
    ///     Checks that an output that is a hard link to the input is refused and the input is not changed.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    /// <returns><see langword="null"/> when the check passed; the reason when the machine cannot create a hard link.</returns>
    private static string? CheckHardLinkOutputRefusal(ScratchDirectory dir) =>
        CheckHardLinkOutputRefusal(dir, static d => d.TryCreateLink(
            LinkKind.HardLink, "alias.pdf", "input.pdf", out var alias, out var reason) ? (true, alias) : (false, reason));

    /// <summary>
    ///     Checks the refusal of a hard-linked output with a given way to create the hard link.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    /// <param name="createLink">
    ///     Creates the hard link <c>alias.pdf</c> to <c>input.pdf</c> in the folder; returns whether it worked and the
    ///     full path of the link, or the reason when it did not.
    /// </param>
    /// <returns><see langword="null"/> when the check passed; the reason when the hard link cannot be created.</returns>
    /// <remarks>
    ///     Only a link that cannot be created is a skip; every failure of the check itself throws.
    /// </remarks>
    internal static string? CheckHardLinkOutputRefusal(
        ScratchDirectory dir,
        Func<ScratchDirectory, (bool Created, string AliasOrReason)> createLink)
    {
        var input = WriteDocument(dir, "input.pdf", 1);
        var (created, aliasOrReason) = createLink(dir);
        if (!created)
        {
            return $"a hard link cannot be created here: {aliasOrReason}";
        }

        var before = dir.Scope.ReadAllBytes(input);
        var (exitCode, output) = RunCommand(dir, "decrypt", input, "-o", aliasOrReason);
        Expect(exitCode == 1 && output.Contains("is the input file"), $"decrypt to a hard link of the input gave exit code {exitCode}: {output}");
        Expect(before.AsSpan().SequenceEqual(dir.Scope.ReadAllBytes(input)), "the input file was changed");
        return null;
    }
    /// <summary>
    ///     Runs the tool with a command line, writing only to a log file, and reads the log.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    /// <param name="args">The command and its arguments.</param>
    /// <returns>The exit code and the log text.</returns>
    private static (int ExitCode, string Output) RunCommand(ScratchDirectory dir, params string[] args)
    {
        var log = dir.PathOf($"{Guid.NewGuid()}.log");
        int exitCode;
        using (var testContext = Context.Create(["--silent", "--log", log, .. args]))
        {
            Program.Run(testContext);
            exitCode = testContext.ExitCode;
        }

        return (exitCode, dir.Scope.ReadAllText(log));
    }

    /// <summary>
    ///     Fails the self-test when a condition does not hold.
    /// </summary>
    /// <param name="condition">The condition that must hold.</param>
    /// <param name="message">The failure message.</param>
    /// <exception cref="InvalidOperationException">Thrown when the condition does not hold.</exception>
    private static void Expect(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    /// <summary>
    ///     Writes a generated document whose page <c>n</c> shows <c>Self-test page n</c> at a different height on each
    ///     page, so that no page text is taken for a repeated header or footer.
    /// </summary>
    /// <param name="dir">The temporary folder of the test.</param>
    /// <param name="name">The file name.</param>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="title">The title of the document, or <see langword="null"/> for none.</param>
    /// <returns>The path of the file.</returns>
    private static string WriteDocument(ScratchDirectory dir, string name, int pageCount, string? title = null)
    {
        using var document = PdfDocument.Create();
        for (var number = 1; number <= pageCount; number++)
        {
            var content = document.AddPage(PdfPageSize.Letter).BeginContent();
            DrawLine(content, 700 - (60.0 * (number - 1)), $"Self-test page {number}");
            content.Finish();
        }

        document.Info.Title = title;
        var path = dir.PathOf(name);
        dir.Scope.WriteFile(path, document.ToArray());
        return path;
    }

    /// <summary>
    ///     Creates a one-page tagged document with a heading and a paragraph.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    private static byte[] CreateTaggedDocument()
    {
        using var document = PdfDocument.Create();
        var structure = document.StructureBuilder;
        document.Language = "en-US";
        structure.EnablePdfUa("Self-test");
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();
        using (var root = structure.BeginElement(PdfStandardStructureType.Document))
        {
            using var heading = root.BeginChild(PdfStandardStructureType.H1);
            using (content.Tag(heading))
            {
                DrawLine(content, 720, "Self-test heading");
            }

            using var paragraph = root.BeginChild(PdfStandardStructureType.P);
            using (content.Tag(paragraph))
            {
                DrawLine(content, 690, "Self-test paragraph");
            }
        }

        content.Finish();
        return document.ToArray();
    }

    /// <summary>
    ///     Draws one line of Helvetica text at the left margin.
    /// </summary>
    /// <param name="content">The content builder of the page.</param>
    /// <param name="y">The vertical position in points.</param>
    /// <param name="text">The text.</param>
    private static void DrawLine(PdfContentBuilder content, double y, string text) =>
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, y).ShowText(text).EndText();

    /// <summary>
    ///     Writes test results to a file in TRX or JUnit format.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="testResults">The test results to write.</param>
    private static void WriteResultsFile(Context context, DemaConsulting.TestResults.TestResults testResults)
    {
        if (context.ResultsFile == null)
        {
            return;
        }

        try
        {
            var extension = Path.GetExtension(context.ResultsFile).ToLowerInvariant();
            string content;

            if (extension == ".trx")
            {
                content = TrxSerializer.Serialize(testResults);
            }
            else if (extension == ".xml")
            {
                // Assume JUnit format for .xml extension
                content = JUnitSerializer.Serialize(testResults);
            }
            else
            {
                context.WriteError($"Error: Unsupported results file format '{extension}'. Use .trx or .xml extension.");
                return;
            }

            // Write the file; the scope creates the folder of the results file when it does not exist and replaces an
            // existing file atomically
            context.Files.WriteAllText(context.ResultsFile, content);
            context.WriteLine($"Results written to {context.ResultsFile}");
        }
        // Only the exceptions that FileScope and the write document are reported as an 'Error:' line with exit
        // code 1; a malformed path, such as one with a NUL character, raises PathException (an ArgumentException).
        // Anything else is a defect and must not be disguised.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            context.WriteError($"Error: Failed to write results file: {ex.Message}");
        }
    }

    /// <summary>
    ///     Creates a new test result object with common properties.
    /// </summary>
    /// <param name="testName">The name of the test.</param>
    /// <returns>A new test result object.</returns>
    private static DemaConsulting.TestResults.TestResult CreateTestResult(string testName)
    {
        return new DemaConsulting.TestResults.TestResult
        {
            Name = testName,
            ClassName = "Validation",
            CodeBase = "PdfKitTool"
        };
    }

    /// <summary>
    ///     Finalizes a test result by setting its duration and adding it to the collection.
    /// </summary>
    /// <param name="test">The test result to finalize.</param>
    /// <param name="startTime">The start time of the test.</param>
    /// <param name="testResults">The test results collection to add to.</param>
    private static void FinalizeTestResult(
        DemaConsulting.TestResults.TestResult test,
        DateTime startTime,
        DemaConsulting.TestResults.TestResults testResults)
    {
        test.Duration = DateTime.UtcNow - startTime;
        testResults.Results.Add(test);
    }

    /// <summary>
    ///     Handles test exceptions by setting failure information and logging the error.
    /// </summary>
    /// <param name="test">The test result to update.</param>
    /// <param name="context">The context for output.</param>
    /// <param name="testName">The name of the test for error messages.</param>
    /// <param name="ex">The exception that occurred.</param>
    private static void HandleTestException(
        DemaConsulting.TestResults.TestResult test,
        Context context,
        string testName,
        Exception ex)
    {
        test.Outcome = DemaConsulting.TestResults.TestOutcome.Failed;
        test.ErrorMessage = $"Exception: {ex.Message}";
        context.WriteError($"✗ {testName} - FAILED: {ex.Message}");
    }
}
