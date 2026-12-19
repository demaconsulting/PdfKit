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

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     The <c>check-pdfa</c> command: checks a PDF file for common violations of the PDF/A level it claims or of a level
///     named with <c>--level</c>.
/// </summary>
/// <remarks>
///     The command runs <see cref="PdfAChecker"/> and prints which level it checked, then one line per issue, with its
///     kind, its message, and its code. A claim of a part that the checker does not check is reported by the checker as
///     an issue, so the output never looks clean for a file that was not checked. The checker looks for common
///     violations only, so the output states that it is not a conformance validator and recommends veraPDF. When there
///     are issues the summary is reported through <see cref="Context.WriteError"/>, which sets exit code 1.
/// </remarks>
internal static class CheckPdfACommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    public const string Name = "check-pdfa";

    /// <summary>
    ///     The options of the command that take a value.
    /// </summary>
    private static readonly string[] ValueOptions = ["--level", "--password"];

    /// <summary>
    ///     The values of <c>--level</c>, as the part and the letter of the level in upper case.
    /// </summary>
    private static readonly string[] Levels = ["1A", "1B", "2A", "2B", "2U", "3A", "3B", "3U", "4", "4E", "4F"];

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="args">The arguments that follow the command name.</param>
    /// <exception cref="ArgumentException">Thrown when the arguments are invalid.</exception>
    /// <exception cref="InvalidDataException">Thrown when the file cannot be read as a PDF document.</exception>
    public static void Run(Context context, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(context);
        var reader = ArgumentReader.Parse(Name, args, ValueOptions, []);
        var path = reader.RequireSingleInput(Name);
        var requested = ParseLevel(reader.GetValue("--level"));

        using var document = PdfFile.Open(context.Files, path, reader.GetValue("--password"));
        var issues = PdfAChecker.Check(document, requested);
        var (level, source) = DescribeCheckedLevel(document, requested, issues);
        if (level is { } checkedLevel)
        {
            context.WriteLine($"Checked as {Describe(checkedLevel)} ({source})");
        }

        foreach (var issue in issues)
        {
            context.WriteLine($"{issue.Kind}: {issue.Message} ({issue.Code})");
        }

        if (issues.Count == 0)
        {
            context.WriteLine($"No common {(level is { } passed ? Describe(passed) : "PDF/A")} violations found.");
        }
        else
        {
            context.WriteError($"PDF/A check failed: {issues.Count} issue{(issues.Count == 1 ? string.Empty : "s")} found.");
        }

        context.WriteLine("Note: this checks common violations of the checked PDF/A level only and is not a conformance validator; use veraPDF to certify PDF/A conformance.");
    }

    /// <summary>
    ///     Reads the value of <c>--level</c>.
    /// </summary>
    /// <param name="value">The value, or null when the option was not given.</param>
    /// <returns>The level; <see langword="null"/> when the option was not given.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not a level.</exception>
    private static PdfAConformance? ParseLevel(string? value)
    {
        if (value is null)
        {
            return null;
        }

        // 2b, A2b, PDF/A-2b, and PDF/A2B are the same level, in any case
        var text = value.Trim().ToUpperInvariant();
        var prefix = new[] { "PDF/A-", "PDF/A", "A" }.FirstOrDefault(candidate => text.StartsWith(candidate, StringComparison.Ordinal));
        if (prefix is not null)
        {
            text = text[prefix.Length..];
        }

        if (Array.IndexOf(Levels, text) < 0 || !Enum.TryParse("A" + text, ignoreCase: true, out PdfAConformance level))
        {
            throw new ArgumentException($"Invalid --level value '{value}'; use 1a, 1b, 2a, 2b, 2u, 3a, 3b, 3u, 4, 4e, or 4f");
        }

        return level;
    }

    /// <summary>
    ///     Finds the level that was checked and why, for the first line of the output.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="requested">The level that was asked for, or null.</param>
    /// <param name="issues">The issues the checker reported.</param>
    /// <returns>
    ///     The level and the reason; the level is null when no level was checked (the checker reported that the claim or the
    ///     level is not checked, or the claim is not a valid level), so that the output does not name one.
    /// </returns>
    private static (PdfAConformance? Level, string Source) DescribeCheckedLevel(PdfDocument document, PdfAConformance? requested, IReadOnlyList<PdfAIssue> issues)
    {
        if (issues.Any(issue => issue.Kind == PdfAIssueKind.UnsupportedConformance))
        {
            return (null, string.Empty);
        }

        if (requested is { } explicitLevel)
        {
            return (explicitLevel, "requested with --level");
        }

        var claim = document.GetXmpInfo()?.PdfA;
        if (claim is null)
        {
            return (document.PdfA ?? PdfAConformance.A3b, "the file claims no PDF/A level");
        }

        return claim.TryGetConformance(out var claimed)
            ? (claimed, "claimed by the XMP metadata")
            : (null, string.Empty);
    }

    /// <summary>
    ///     Gets the name of a level as it is printed, such as <c>PDF/A-2b</c>.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>The name.</returns>
    private static string Describe(PdfAConformance level)
    {
        // The members are named A, the part, and the lower-case letter: A2b is PDF/A-2b and A4 is PDF/A-4
        var name = level.ToString();
        return $"PDF/A-{name[1]}{name[2..].ToLowerInvariant()}";
    }
}
