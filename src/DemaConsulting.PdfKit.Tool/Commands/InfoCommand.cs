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

using System.Globalization;
using DemaConsulting.PdfKit.Signing;
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     The <c>info</c> command: prints a summary of a PDF file.
/// </summary>
/// <remarks>
///     The summary has the PDF version, the page count and page sizes (identical pages are collapsed into one line),
///     the encryption status with its details for an encrypted document, the revision count, the tagged status, the
///     optional content (layer) summary when the document has layers, the form summary when the document has an
///     interactive form, the signature summary, and the document information.
///     The command only reads the file and reports through <see cref="Context.WriteLine"/>.
/// </remarks>
internal static class InfoCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    public const string Name = "info";

    /// <summary>
    ///     The largest number of optional content groups that are listed one per line.
    /// </summary>
    private const int MaxGroupLines = 50;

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
        var password = reader.GetValue("--password");

        var bytes = PdfFile.ReadAllBytes(context.Files, path);
        using var document = PdfFile.Open(bytes, path, password);

        context.WriteLine($"File: {path}");
        context.WriteLine($"PDF version: {document.Version}");
        if (document.IsRepaired)
        {
            context.WriteLine("Repaired: yes (the file structure was damaged and was rebuilt in memory)");
        }

        WritePages(context, document);
        context.WriteLine($"Encrypted: {(document.IsEncrypted ? "yes" : "no")}");
        WriteEncryption(context, document.Encryption);
        context.WriteLine($"Revisions: {document.Revisions.Count}");
        WriteTagged(context, document);
        WriteOptionalContent(context, document);
        WriteForm(context, document);
        WriteSignatures(context, bytes, password);

        context.WriteLine("Document information:");
        foreach (var line in PdfFile.DescribeInfo(document.Info))
        {
            context.WriteLine($"  {line}");
        }
    }

    /// <summary>
    ///     Writes the page count and the page sizes, collapsing pages of the same size and rotation.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WritePages(Context context, PdfDocument document)
    {
        context.WriteLine($"Pages: {document.PageCount}");

        // Group the pages by the exact boxes (all four coordinates of each) and the rotation, in order of first
        // appearance; the sizes are rounded only for display
        var groups = document.Pages
            .GroupBy(page => (page.MediaBox, page.CropBox, page.Rotation))
            .ToList();
        foreach (var group in groups)
        {
            var pages = PageRangeParser.Format(group.Select(page => page.Index));
            var label = group.Count() == 1 ? "page" : "pages";
            var (mediaBox, cropBox, rotation) = group.Key;
            context.WriteLine($"  {label} {pages}: MediaBox {Size(mediaBox)}, CropBox {Size(cropBox)}, rotation {rotation}");
        }
    }

    /// <summary>
    ///     Writes the encryption details of an encrypted document, indented below the <c>Encrypted</c> line.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="encryption">The encryption details; <see langword="null"/> for a document that is not encrypted.</param>
    private static void WriteEncryption(Context context, PdfEncryptionInfo? encryption)
    {
        if (encryption is null)
        {
            return;
        }

        var subFilter = encryption.SubFilter is null ? string.Empty : $", sub-filter {encryption.SubFilter}";
        context.WriteLine($"  Security handler: {encryption.Filter} (V {encryption.Version}, R {encryption.Revision}{subFilter})");
        context.WriteLine($"  Algorithm: {encryption.Algorithm} ({encryption.KeyLengthBits}-bit key)");
        context.WriteLine(
            $"  Crypt filters: strings {encryption.StringMethod}, streams {encryption.StreamMethod}, " +
            $"embedded files {encryption.EmbeddedFileMethod}");
        context.WriteLine($"  Metadata encrypted: {(encryption.EncryptMetadata ? "yes" : "no")}");
        context.WriteLine($"  Permissions: {encryption.Permissions} (P = {encryption.RawPermissions})");
        context.WriteLine($"  Opened with: {DescribeCredential(encryption.Credential)}");
    }

    /// <summary>
    ///     Describes the credential that opened the document.
    /// </summary>
    /// <param name="credential">The credential.</param>
    /// <returns>The text.</returns>
    private static string DescribeCredential(PdfEncryptionCredential credential) =>
        credential switch
        {
            PdfEncryptionCredential.OwnerPassword => "owner password",
            PdfEncryptionCredential.UserPassword => "user password",
            _ => "empty user password",
        };

    /// <summary>
    ///     Writes whether the document is tagged and its structure usable.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteTagged(Context context, PdfDocument document)
    {
        var tree = PdfStructureTree.Read(document);
        var tagged = tree.IsTagged;
        var usable = tree.IsUsable ? "yes" : "no";
        context.WriteLine(tagged
            ? $"Tagged: yes (structure usable: {usable}, {tree.ElementCount} elements)"
            : "Tagged: no");
    }

    /// <summary>
    ///     Writes the optional content (layer) summary: the number of groups and how many are off by default, then
    ///     one line per group.
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a document without optional content. At most <see cref="MaxGroupLines"/> groups are
    ///     listed. The state of a group is the one of the document's default configuration, for viewing and for
    ///     printing.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteOptionalContent(Context context, PdfDocument document)
    {
        if (document.OptionalContent is not { } optionalContent)
        {
            return;
        }

        var groups = optionalContent.Groups;
        var off = groups.Count(group => !optionalContent.IsOn(group, PdfOptionalContentContext.Default));
        context.WriteLine($"Optional content: {groups.Count} {(groups.Count == 1 ? "group" : "groups")} ({off} off by default)");
        foreach (var group in groups.Take(MaxGroupLines))
        {
            var view = optionalContent.IsOn(group, PdfOptionalContentContext.Default) ? "on" : "off";
            var print = optionalContent.IsOn(group, PdfOptionalContentContext.ForPrint) ? "ON" : "OFF";
            var intent = group.Intents.Count == 0 ? "View" : string.Join(", ", group.Intents);
            context.WriteLine($"  {Printable(group.Name)} ({view} by default; intent {Printable(intent)}; print {print})");
        }

        if (groups.Count > MaxGroupLines)
        {
            context.WriteLine($"  ... and {groups.Count - MaxGroupLines} more");
        }
    }

    /// <summary>
    ///     Writes the form (AcroForm) summary: the number of fields, how many hold a value, how many signature fields
    ///     are signed, and whether the form asks a viewer to regenerate the appearances.
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a document without an interactive form. The line is
    ///     <c>Form: N fields (M filled, K signed), NeedAppearances yes|no</c>, with <c>, incomplete</c> added when a
    ///     limit cut the reading of the form short. The count is of terminal fields (the ones that hold values).
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteForm(Context context, PdfDocument document)
    {
        if (document.Form is not { } form)
        {
            return;
        }

        var count = form.TerminalFields.Count;
        var incomplete = form.IsTruncated ? ", incomplete" : string.Empty;
        context.WriteLine(
            $"Form: {count} {(count == 1 ? "field" : "fields")} ({form.FilledFieldCount} filled, {form.SignedFieldCount} signed), " +
            $"NeedAppearances {(form.NeedAppearances ? "yes" : "no")}{incomplete}");
    }

    /// <summary>
    ///     Replaces the control characters of a text read from the file, so that a name cannot move the cursor or
    ///     start another line of the summary.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text with each control character replaced by a space.</returns>
    private static string Printable(string text) =>
        string.Create(text.Length, text, static (span, source) =>
        {
            for (var index = 0; index < source.Length; index++)
            {
                span[index] = char.IsControl(source[index]) ? ' ' : source[index];
            }
        });

    /// <summary>
    ///     Writes the signature summary.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="bytes">The bytes of the file.</param>
    /// <param name="password">The password, or <see langword="null"/>.</param>
    private static void WriteSignatures(Context context, byte[] bytes, string? password)
    {
        try
        {
            var verification = PdfSignatureVerifier.Verify(bytes, new PdfVerificationOptions { Password = password });
            var count = verification.Signatures.Count;
            var intact = verification.Signatures.Count(signature => signature.IsIntact);
            context.WriteLine(count == 0
                ? "Signatures: none"
                : $"Signatures: {count} (intact: {intact}, not intact: {count - intact})");
        }
        catch (PdfException ex)
        {
            // The summary is informational; a signature structure that cannot be read does not fail the command
            context.WriteLine($"Signatures: could not be read ({ex.Message})");
        }
    }

    /// <summary>
    ///     Formats the size of a box as <c>width x height pt</c>.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <returns>The text, with at most two decimals.</returns>
    private static string Size(PdfRectangle box) =>
        string.Create(CultureInfo.InvariantCulture, $"{box.Width:0.##} x {box.Height:0.##} pt");
}
