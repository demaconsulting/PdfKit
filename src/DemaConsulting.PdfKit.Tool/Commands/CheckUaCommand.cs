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
///     The <c>check-ua</c> command: checks a PDF file for PDF/UA accessibility issues.
/// </summary>
/// <remarks>
///     The command runs <see cref="PdfUaChecker"/> and prints one line per issue, with its kind, its page when it has
///     one, and its message. When there are issues the summary is reported through <see cref="Context.WriteError"/>,
///     which sets exit code 1.
/// </remarks>
internal static class CheckUaCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    public const string Name = "check-ua";

    /// <summary>
    ///     The options of the command that take a value.
    /// </summary>
    private static readonly string[] ValueOptions = ["--password"];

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

        using var document = PdfFile.Open(context.Files, path, reader.GetValue("--password"));
        var issues = PdfUaChecker.Check(document);
        foreach (var issue in issues)
        {
            var page = issue.PageIndex is { } index ? $" (page {index + 1})" : string.Empty;
            context.WriteLine($"{issue.Kind}{page}: {issue.Message} ({issue.Code})");
        }

        if (issues.Count == 0)
        {
            context.WriteLine("No PDF/UA issues found.");
        }
        else
        {
            context.WriteError($"PDF/UA check failed: {issues.Count} issue{(issues.Count == 1 ? string.Empty : "s")} found.");
        }
    }
}
