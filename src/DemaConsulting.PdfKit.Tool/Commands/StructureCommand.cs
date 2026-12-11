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

using System.Text;
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     The <c>structure</c> command: prints the tag tree of a tagged PDF file.
/// </summary>
/// <remarks>
///     Each element of the tag tree is one line, indented by its depth: its structure type, the standard type it
///     maps to when that differs (<c>Type -> Standard</c>), the language, alternate description, and actual text
///     where present, and a snippet of the text it contains directly. After the tree come the artifacts (decorative
///     content such as headers and footers) summarized by type. A document without a tag tree gets a message instead.
/// </remarks>
internal static class StructureCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    public const string Name = "structure";

    /// <summary>
    ///     The longest text snippet printed for an element, in characters.
    /// </summary>
    private const int SnippetLength = 60;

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
        var structure = PdfLogicalStructure.Read(document);
        if (!structure.IsTagged)
        {
            context.WriteLine("The document is not tagged: it has no structure tree.");
            return;
        }

        context.WriteLine(
            $"Tagged: yes (structure usable: {(structure.IsUsable ? "yes" : "no")}, {structure.Tree.ElementCount} elements)");
        context.WriteLine("Structure:");
        foreach (var element in structure.Elements)
        {
            WriteElement(context, element);
        }

        WriteArtifacts(context, structure);
    }

    /// <summary>
    ///     Writes an element and, indented below it, its child elements.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="element">The element.</param>
    private static void WriteElement(Context context, PdfLogicalElement element)
    {
        var line = new StringBuilder();
        line.Append(' ', 2 * (element.Depth + 1)).Append(element.Type.Value);
        if (element.StandardType != null && element.StandardType != element.Type)
        {
            line.Append(" -> ").Append(element.StandardType.Value);
        }

        AppendAttribute(line, "Lang", element.Element.Language);
        AppendAttribute(line, "Alt", element.AlternateDescription);
        AppendAttribute(line, "ActualText", element.ActualText);

        // A snippet of the text the element holds directly; text of child elements is shown on their own lines
        var text = string.Join(
            " ",
            element.Content.Where(content => content.Kind == PdfLogicalContentKind.Text).Select(content => content.Text));
        var snippet = Snippet(text);
        if (snippet.Length > 0)
        {
            line.Append("  \"").Append(snippet).Append('"');
        }

        context.WriteLine(line.ToString());
        foreach (var child in element.Children)
        {
            WriteElement(context, child);
        }
    }

    /// <summary>
    ///     Appends a <c> [Name="value"]</c> attribute when the value is present.
    /// </summary>
    /// <param name="line">The line being built.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The value, or <see langword="null"/> or empty when absent.</param>
    private static void AppendAttribute(StringBuilder line, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            line.Append(" [").Append(name).Append("=\"").Append(Snippet(value)).Append("\"]");
        }
    }

    /// <summary>
    ///     Collapses white space and shortens a text to <see cref="SnippetLength"/> characters.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The snippet, ending in <c>...</c> when it was shortened.</returns>
    private static string Snippet(string text)
    {
        var collapsed = string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length <= SnippetLength ? collapsed : string.Concat(collapsed.AsSpan(0, SnippetLength), "...");
    }

    /// <summary>
    ///     Writes the artifacts of the document, counted by type, and the content the structure does not cover.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="structure">The logical structure.</param>
    private static void WriteArtifacts(Context context, PdfLogicalStructure structure)
    {
        var artifacts = structure.Pages.SelectMany(page => page.Artifacts).ToList();
        if (artifacts.Count == 0)
        {
            context.WriteLine("Artifacts: none");
        }
        else
        {
            context.WriteLine($"Artifacts: {artifacts.Count}");
            foreach (var group in artifacts
                         .GroupBy(artifact => artifact.Subtype is null
                             ? artifact.Type?.Value ?? "Artifact"
                             : $"{artifact.Type?.Value ?? "Artifact"}/{artifact.Subtype.Value}")
                         .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                context.WriteLine($"  {group.Key}: {group.Count()}");
            }
        }

        var letters = structure.Pages.Sum(page => page.UnreferencedLetters.Count);
        var images = structure.Pages.Sum(page => page.UnreferencedImages.Count);
        if (letters > 0 || images > 0)
        {
            context.WriteLine($"Content outside the structure: {letters} letters, {images} images");
        }
    }
}
