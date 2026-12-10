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
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Testing;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests of the DemaConsulting.HelpCards OTS package: they prove the built-in help functionality
///     that PdfKitTool uses, with sample cards that the package build targets embed in this test assembly the same
///     way they embed the cards of the tool in the tool assembly.
/// </summary>
public partial class HelpCardsTests
{
    /// <summary>
    ///     The name of the sample tool, as its usage lines and the <c>{{tool}}</c> token give it.
    /// </summary>
    private const string ToolName = "sample";

    /// <summary>
    ///     The version the sample tool reports.
    /// </summary>
    private const string ToolVersion = "1.2.3";

    /// <summary>
    ///     The ids of the root cards of the sample tool.
    /// </summary>
    private static readonly string[] RootCardIds = ["getting-started", "command-line"];

    /// <summary>
    ///     The closed tag vocabulary of the sample cards, the same purpose tags the tool uses.
    /// </summary>
    private static readonly string[] PurposeTags = ["tutorial", "reference", "troubleshooting"];

    /// <summary>
    ///     Creates the options of the command-line helper the way PdfKitTool does, over the cards embedded in
    ///     this test assembly.
    /// </summary>
    /// <param name="output">The writer for output, or <see langword="null"/> for the console output.</param>
    /// <param name="error">The writer for errors, or <see langword="null"/> for the console error.</param>
    /// <returns>The options.</returns>
    private static HelpCliOptions CreateOptions(TextWriter? output = null, TextWriter? error = null) =>
        new()
        {
            ToolName = ToolName,
            Version = ToolVersion,
            ConfigureCatalog = (builder, _) => builder
                .AddSource(HelpSource.FromAssembly(typeof(HelpCardsTests).Assembly))
                .TagVocabulary(PurposeTags, PurposeTags)
                .ExpectedRoots(RootCardIds),
            UsageLines = [$"{ToolName} help [topic]", $"{ToolName} help --search <words>"],
            IndexPreamble = $"Start with '{ToolName} help getting-started'.",
            Output = output,
            Error = error
        };

    /// <summary>
    ///     Answers one command example the way the sample tool would: the version, or an error for anything else.
    /// </summary>
    /// <param name="invocation">The command example to run.</param>
    /// <returns>The exit code and output of the sample tool.</returns>
    private static HelpExampleOutcome RunSampleTool(HelpExampleInvocation invocation) =>
        invocation.Arguments is ["--version"]
            ? new HelpExampleOutcome(0, ToolVersion)
            : new HelpExampleOutcome(1, $"Error: Unsupported argument '{string.Join(' ', invocation.Arguments)}'");

    /// <summary>
    ///     Validates that the help verb is answered from the embedded cards with the topic index and exit code 0.
    /// </summary>
    [Fact]
    public void HelpCards_HelpCli_HelpVerb_PrintsTopicIndexFromEmbeddedCards()
    {
        // Arrange: a command-line helper over the embedded cards that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var cli = HelpCli.Create(CreateOptions(output, error));

        // Act: run the help verb
        var answered = cli.TryRun(["help"], out var exitCode);

        // Assert: answered with exit code 0, and every root card is an 'id  description' row under the header
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        var text = output.ToString().Replace("\r", string.Empty, StringComparison.Ordinal);
        Assert.Contains($"Help topics ({ToolName} help <topic>):", text, StringComparison.Ordinal);
        Assert.All(RootCardIds, id => Assert.Matches(new Regex($"(?m)^[ \\t]*{Regex.Escape(id)}[ \\t]{{2,}}\\S"), text));
        Assert.Empty(error.ToString());
    }

    /// <summary>
    ///     Validates that the help verb with a topic prints that embedded card with its tokens expanded.
    /// </summary>
    [Fact]
    public void HelpCards_HelpCli_HelpVerbWithTopic_PrintsEmbeddedCard()
    {
        // Arrange: a command-line helper over the embedded cards that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var cli = HelpCli.Create(CreateOptions(output, error));

        // Act: ask for the getting-started topic
        var answered = cli.TryRun(["help", "getting-started"], out var exitCode);

        // Assert: answered with exit code 0, and the card is printed (word-wrapped, so compared with its white space
        // collapsed) with its title and the tool name in place of the token
        Assert.True(answered);
        Assert.Equal(0, exitCode);
        var text = WhiteSpaceRun().Replace(output.ToString(), " ");
        Assert.Contains("# Getting started", text, StringComparison.Ordinal);
        Assert.Contains($"shows the version of {ToolName}.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{{tool}}", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that the help verb with an unknown topic is answered with the usage-error exit code 2.
    /// </summary>
    [Fact]
    public void HelpCards_HelpCli_UnknownTopic_ReturnsUsageError()
    {
        // Arrange: a command-line helper over the embedded cards that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var cli = HelpCli.Create(CreateOptions(output, error));

        // Act: ask for a topic that does not exist
        var answered = cli.TryRun(["help", "no-such-topic"], out var exitCode);

        // Assert: answered with exit code 2 and a message that names the topic
        Assert.True(answered);
        Assert.Equal(2, exitCode);
        Assert.Contains("no-such-topic", output.ToString() + error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that arguments without the help verb are left to the option parser of the tool, and that the
    ///     usage footer points to the help command.
    /// </summary>
    [Fact]
    public void HelpCards_HelpCli_NonHelpArguments_LeavesThemToTheTool()
    {
        // Arrange: a command-line helper over the embedded cards that writes to memory
        using var output = new StringWriter();
        using var error = new StringWriter();
        var cli = HelpCli.Create(CreateOptions(output, error));

        // Act: run an option of the tool, which is not a help command
        var answered = cli.TryRun(["--version"], out var exitCode);

        // Assert: not answered, nothing written, and the footer names the help command
        Assert.False(answered);
        Assert.Equal(0, exitCode);
        Assert.Empty(output.ToString());
        Assert.Equal($"Run '{ToolName} help' for topics and examples.", cli.Footer);
    }

    /// <summary>
    ///     Validates that the validator accepts the embedded cards in the composition the helper ships, with
    ///     warnings treated as errors.
    /// </summary>
    [Fact]
    public void HelpCards_HelpCardValidator_EmbeddedCards_PassesValidation()
    {
        // Arrange: the composition of the helper, with warnings as errors
        var configuration = CreateOptions().GetCatalogConfiguration();
        var options = new HelpValidationOptions { WarningsAreErrors = true };

        // Act: validate the catalog; the validator throws an exception that lists every defect
        var exception = Record.Exception(() => HelpCardValidator.AssertValid(configuration, options));

        // Assert: no defect was found
        Assert.Null(exception);
    }

    /// <summary>
    ///     Validates that the validator reports a card with a link to a card that does not exist.
    /// </summary>
    [Fact]
    public void HelpCards_HelpCardValidator_DefectiveCard_ReportsProblem()
    {
        // Arrange: a source whose only card links to a card that does not exist
        var source = HelpSource.FromFiles(new Dictionary<string, string>
        {
            ["_source.md"] = "---\nname: sample\nschema: 2\n---\n",
            ["broken.md"] = "---\ntitle: Broken\nsummary: A card with a broken link.\n---\nSee [[nowhere]].\n"
        });

        // Act: validate the source, both as a list of problems and as an assertion
        var problems = HelpCardValidator.Validate(source);
        var exception = Record.Exception(() => HelpCardValidator.AssertValid(source));

        // Assert: the broken link is reported as an error and fails the assertion
        Assert.Contains(problems, problem => problem.Severity == HelpSeverity.Error);
        Assert.IsType<HelpCatalogException>(exception);
    }

    /// <summary>
    ///     Validates that the example runner runs every command example of the embedded cards and reports success
    ///     when each one gives the exit code and output its card states.
    /// </summary>
    [Fact]
    public void HelpCards_HelpExampleRunner_StatedResults_Succeeds()
    {
        // Arrange: the catalog of the embedded cards in the composition the helper ships
        var catalog = HelpCatalog.Create(CreateOptions().GetCatalogConfiguration());

        // Act: run every command example against the sample tool
        var report = HelpExampleRunner.Run(catalog, RunSampleTool);

        // Assert: both command examples ran and gave the results their cards state
        Assert.Equal(2, report.CommandsRun);
        Assert.True(report.Succeeded);
        Assert.Empty(report.Problems);
    }

    /// <summary>
    ///     Validates that the example runner reports every command example whose exit code or output differs from
    ///     what its card states.
    /// </summary>
    [Fact]
    public void HelpCards_HelpExampleRunner_DifferentResults_ReportsProblems()
    {
        // Arrange: the catalog of the embedded cards in the composition the helper ships
        var catalog = HelpCatalog.Create(CreateOptions().GetCatalogConfiguration());

        // Act: run every command example against a tool that always succeeds silently
        var report = HelpExampleRunner.Run(catalog, _ => new HelpExampleOutcome(0, string.Empty));
        var exception = Record.Exception(report.AssertSucceeded);

        // Assert: the wrong exit code and the missing output are reported, and the assertion fails
        Assert.Equal(2, report.CommandsRun);
        Assert.False(report.Succeeded);
        Assert.Contains(report.Problems, problem => problem.RuleId == "example-exit-code");
        Assert.Contains(report.Problems, problem => problem.RuleId == "example-output");
        Assert.NotNull(exception);
    }

    /// <summary>
    ///     Matches a run of white space, which the word wrapping of a printed card turns into any mix of blanks and
    ///     line breaks.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpaceRun();
}
