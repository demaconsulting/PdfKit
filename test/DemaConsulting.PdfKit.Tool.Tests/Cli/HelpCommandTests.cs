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

using System.Text.RegularExpressions;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.PdfKit.Tool.Cli;
using DemaConsulting.PdfKit.Tool.Tests.Commands;

namespace DemaConsulting.PdfKit.Tool.Tests.Cli;

/// <summary>
///     Unit tests for the HelpCommand class.
/// </summary>
[Collection("Sequential")]
public class HelpCommandTests
{
    /// <summary>
    ///     The widest line a printed help card may have.
    /// </summary>
    private const int MaxLineWidth = 120;

    /// <summary>
    ///     The version the width test prints for the <c>{{version}}</c> token: a long prerelease version
    ///     with a commit hash, fixed so that the measured width does not depend on how the build stamps the
    ///     tool (a local build prints <c>0.0.0+hash</c>, a CI build <c>0.0.0-run.N+hash</c>).
    /// </summary>
    private const string RepresentativeVersion = "10.0.0-preview.123+0123456789abcdef0123456789abcdef01234567";

    /// <summary>
    ///     Test that the shipped catalog has a root card for every PDF command and for the page ranges.
    /// </summary>
    [Fact]
    public void HelpCommand_CreateOptions_ShippedCatalog_HasCardForEveryCommand()
    {
        // Arrange: the catalog the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());
        var ids = catalog.Cards.Select(card => card.Id).ToList();

        // Act / Assert: every command, the overview, and the page-range syntax have a card
        Assert.All(DemaConsulting.PdfKit.Tool.Commands.CommandDispatcher.CommandNames, name => Assert.Contains(name, ids));
        Assert.Contains("commands", ids);
        Assert.Contains("page-ranges", ids);
    }

    /// <summary>
    ///     Test that the help verb alone prints the topic index and exits with code 0.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_HelpVerb_PrintsTopicIndexAndReturnsZero()
    {
        // Arrange: a help command that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var command = HelpCommand.Create(output, error);

        // Act: run the help verb
        var answered = command.TryRun(["help"], out var exitCode);

        // Assert: the command answered, succeeded, and listed every root topic under the index header
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        AssertIndexListsRootTopics(output.ToString());
    }

    /// <summary>
    ///     Asserts that help output has the topic index header and lists every root topic as an
    ///     <c>id  description</c> row of the index section, the text between the header and the next blank line.
    /// </summary>
    /// <param name="output">The captured output of the help verb.</param>
    internal static void AssertIndexListsRootTopics(string output)
    {
        // Split on line feeds and drop carriage returns, so the checks do not depend on the platform
        var lines = output.Split('\n').Select(line => line.TrimEnd('\r')).ToList();

        // Find the header and take the index section up to the next blank line
        var header = $"Help topics ({HelpCommand.ToolName} help <topic>):";
        var headerIndex = lines.IndexOf(header);
        Assert.True(headerIndex >= 0, $"The help output has no '{header}' line.");
        var indexSection = string.Join(
            "\n",
            lines.Skip(headerIndex + 1).TakeWhile(line => line.Trim().Length > 0));

        // Every root topic is a row: its id, at least two blanks, then the start of its description
        foreach (var id in HelpCommand.RootCardIds)
        {
            Assert.True(
                Regex.IsMatch(indexSection, $"(?m)^[ \\t]*{Regex.Escape(id)}[ \\t]{{2,}}\\S"),
                $"The help index does not list topic '{id}'.");
        }
    }

    /// <summary>
    ///     Test that the shipped catalog passes validation with warnings treated as errors; the
    ///     validation covers the expected topics, the purpose tags, and the command examples.
    /// </summary>
    [Fact]
    public void HelpCommand_CreateOptions_ShippedCatalog_PassesValidation()
    {
        // Arrange: validate exactly the composition the tool ships, with warnings as errors
        var configuration = HelpCommand.CreateOptions().GetCatalogConfiguration();
        var options = new HelpValidationOptions { WarningsAreErrors = true };

        // Act: validate the catalog; the validator throws an exception that lists every defect
        var exception = Record.Exception(() => HelpCardValidator.AssertValid(configuration, options));

        // Assert: no defect was found
        Assert.Null(exception);
    }

    /// <summary>
    ///     Test that every command example in the shipped help cards, run in process through the tool's entry point,
    ///     gives the exit code and output its card states.
    /// </summary>
    [Fact]
    public void HelpCommand_RunExamples_ShippedCatalog_EveryCommandExampleGivesStatedResult()
    {
        // Arrange: the catalog the tool ships, and the console and folder that the examples change
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());
        var originalOut = Console.Out;
        var originalError = Console.Error;
        var originalDirectory = Environment.CurrentDirectory;
        try
        {
            // Act: run every command example through Program.Main in the runner's scratch folder, with a three-page
            // sample.pdf written there for the examples that read it; the runner compares the exit codes and the
            // 'expect' fragments
            var report = HelpExampleRunner.Run(catalog, invocation =>
            {
                var sample = Path.Join(invocation.WorkingDirectory, "sample.pdf");
                if (!File.Exists(sample))
                {
                    File.WriteAllBytes(sample, CommandTestSupport.CreateDocument(3));
                }

                using var output = new StringWriter();
                Console.SetOut(output);
                Console.SetError(output);
                Environment.CurrentDirectory = invocation.WorkingDirectory;
                var exitCode = Program.Main([.. invocation.Arguments]);
                return new HelpExampleOutcome(exitCode, output.ToString());
            });

            // Assert: the cards hold command examples, and every one gave the result its card states
            Assert.True(report.CommandsRun > 0, "The help cards contain no command examples.");
            report.AssertSucceeded();
        }
        finally
        {
            Environment.CurrentDirectory = originalDirectory;
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that every card prints in lines no wider than the maximum line width.
    /// </summary>
    [Fact]
    public void HelpCommand_TryRun_EveryCard_FitsMaximumLineWidth()
    {
        // Arrange: the cards the tool ships
        var catalog = HelpCatalog.Create(HelpCommand.CreateOptions().GetCatalogConfiguration());

        // Act: print every card with the shipped options but a fixed version, with its links and tokens
        // expanded, and measure its widest line
        var widths = catalog.Cards.Select(card =>
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            var shipped = HelpCommand.CreateOptions(output, error);
            var cli = HelpCli.Create(new HelpCliOptions
            {
                ToolName = shipped.ToolName,
                Version = RepresentativeVersion,
                ConfigureCatalog = shipped.ConfigureCatalog,
                CommandTemplate = shipped.CommandTemplate,
                DefaultWidth = shipped.DefaultWidth,
                Output = output,
                Error = error
            });
            var answered = cli.TryRun(["help", card.Id], out var exitCode);
            return (card.Id, Answered: answered, ExitCode: exitCode, Width: output.ToString().Split('\n').Max(line => line.TrimEnd('\r').Length));
        }).ToList();

        // Assert: every card was answered with exit code 0, and none has a line wider than the maximum
        Assert.NotEmpty(widths);
        Assert.All(widths, width =>
        {
            Assert.True(width.Answered, $"Card '{width.Id}' was not answered.");
            Assert.Equal(0, width.ExitCode);
            Assert.True(
                width.Width <= MaxLineWidth,
                $"Card '{width.Id}' has a line of {width.Width} characters; the maximum is {MaxLineWidth}.");
        });
    }
}
