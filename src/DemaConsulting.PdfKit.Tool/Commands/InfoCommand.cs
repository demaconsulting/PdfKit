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
///     interactive form, the document language, page label examples, the outline summary, the embedded file summary, how
///     a viewer opens the document, whether it is linearized, the fonts it uses and whether they are embedded, the
///     JavaScript it carries, the PDF/A and PDF/UA
///     identification declared in the XMP metadata, the signature summary, and the document information.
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
    ///     The largest number of page label examples on the <c>Page labels</c> line.
    /// </summary>
    private const int MaxLabelExamples = 4;

    /// <summary>
    ///     The largest number of fonts that are named on the <c>Fonts</c> line when some are not embedded.
    /// </summary>
    private const int MaxFontNames = 5;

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
        WriteLanguage(context, document);
        WritePageLabels(context, document);
        WriteOutline(context, document);
        WriteEmbeddedFiles(context, document);
        WriteDisplay(context, document);
        WriteLinearization(context, document);
        WriteFonts(context, document);
        WriteJavaScript(context, document);
        WriteConformance(context, document);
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
            PdfEncryptionCredential.NotAuthenticated => "none (only the embedded files are encrypted; their contents need the password)",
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
        if (document.OptionalContent is not { IsPresent: true } optionalContent)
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
        if (document.Form is not { IsPresent: true } form)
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
    ///     Writes the natural language of the document (the catalog's <c>/Lang</c> entry).
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a document without a language. The line is <c>Language: en-US</c>.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteLanguage(Context context, PdfDocument document)
    {
        if (document.Language is { } language)
        {
            context.WriteLine($"Language: {Printable(language)}");
        }
    }

    /// <summary>
    ///     Writes examples of the page labels: the first page, the first page of each later label range, and the last
    ///     page, at most <see cref="MaxLabelExamples"/> of them.
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a document without page labels. The line is
    ///     <c>Page labels: page 1 = "i", page 4 = "1", page 10 = "7"</c>, where the page numbers are one-based page
    ///     positions and the quoted text is the label a viewer shows. When there are more examples than the limit, the
    ///     last example is the last page and the others are the first ones. A label list that cannot be read is
    ///     skipped.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WritePageLabels(Context context, PdfDocument document)
    {
        try
        {
            if (document.PageLabels is not { IsPresent: true } labels || document.PageCount == 0)
            {
                return;
            }

            // The first page, the start of every later range, and the last page, in page order without repeats
            var last = document.PageCount - 1;
            var indexes = new List<int> { 0 };
            indexes.AddRange(labels.Select(range => range.StartPageIndex).Where(index => index > 0 && index <= last));
            indexes.Add(last);
            var examples = indexes.Distinct().Order().ToList();
            if (examples.Count > MaxLabelExamples)
            {
                examples = [.. examples.Take(MaxLabelExamples - 1), last];
            }

            var text = string.Join(
                ", ",
                examples.Select(index => string.Create(CultureInfo.InvariantCulture, $"page {index + 1} = \"{Printable(labels.GetLabel(index))}\"")));
            context.WriteLine($"Page labels: {text}");
        }
        catch (PdfException)
        {
            // The summary is informational; labels that cannot be read do not fail the command
        }
    }

    /// <summary>
    ///     Writes the outline (bookmark) summary: the number of items and how many are at the top level.
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a document without an outline. The line is
    ///     <c>Outline: N items (M top-level)</c> (<c>1 item</c> for a single item), with <c>, incomplete</c> added when
    ///     a limit cut the reading of the outline short.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteOutline(Context context, PdfDocument document)
    {
        var outline = document.Outline;
        if (outline.Count == 0)
        {
            return;
        }

        var total = outline.TotalCount;
        var incomplete = outline.IsTruncated ? ", incomplete" : string.Empty;
        context.WriteLine($"Outline: {total} {(total == 1 ? "item" : "items")} ({outline.Count} top-level){incomplete}");
    }

    /// <summary>
    ///     Writes the embedded file (attachment) summary: how many files, where they come from, and whether the
    ///     document is a portfolio.
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a document with no embedded file and no portfolio description. The line is
    ///     <c>Embedded files: N (A attachment annotations, B in the name tree, C associated), portfolio yes|no</c>,
    ///     where a place with no file is left out (a file reached from several places counts in each), with
    ///     <c>, incomplete</c> added when a limit cut the reading short.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteEmbeddedFiles(Context context, PdfDocument document)
    {
        try
        {
            var files = document.EmbeddedFiles;
            if (files.Count == 0 && files.Portfolio is null)
            {
                return;
            }

            var places = new List<string>();
            AddPlace(places, files.Count(file => file.Source.HasFlag(PdfEmbeddedFileSources.Annotation)), "attachment annotation", "attachment annotations");
            AddPlace(places, files.Count(file => file.Source.HasFlag(PdfEmbeddedFileSources.NameTree)), "in the name tree", "in the name tree");
            AddPlace(places, files.Count(file => file.Source.HasFlag(PdfEmbeddedFileSources.Associated)), "associated", "associated");
            var detail = places.Count == 0 ? string.Empty : $" ({string.Join(", ", places)})";
            var incomplete = files.IsTruncated ? ", incomplete" : string.Empty;
            context.WriteLine($"Embedded files: {files.Count}{detail}, portfolio {(files.Portfolio is null ? "no" : "yes")}{incomplete}");
        }
        catch (PdfException)
        {
            // The summary is informational; attachments that cannot be read do not fail the command
        }
    }

    /// <summary>
    ///     Adds the count of one place to the list of places when it is not zero.
    /// </summary>
    /// <param name="places">The list of places.</param>
    /// <param name="count">The number of files in the place.</param>
    /// <param name="singular">The text for one file.</param>
    /// <param name="plural">The text for another number of files.</param>
    private static void AddPlace(List<string> places, int count, string singular, string plural)
    {
        if (count > 0)
        {
            places.Add(string.Create(CultureInfo.InvariantCulture, $"{count} {(count == 1 ? singular : plural)}"));
        }
    }

    /// <summary>
    ///     Writes how a viewer opens the document: the page layout, the page mode, and whether the title is shown
    ///     instead of the file name.
    /// </summary>
    /// <remarks>
    ///     Nothing is written when all three are the defaults (a single page, no panel, and no title display), so the
    ///     output for an ordinary document is unchanged. The line is
    ///     <c>Display: page layout OneColumn, page mode UseOutlines, display title yes</c>; the layout and the mode are
    ///     the names of <see cref="PdfPageLayout"/> and <see cref="PdfPageMode"/>, and <c>display title</c> is
    ///     <c>yes</c> only when the viewer preferences say <c>/DisplayDocTitle true</c>.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteDisplay(Context context, PdfDocument document)
    {
        var layout = document.PageLayout;
        var mode = document.PageMode;
        var title = document.ViewerPreferences.DisplayDocTitle == true;
        if (layout == PdfPageLayout.SinglePage && mode == PdfPageMode.UseNone && !title)
        {
            return;
        }

        context.WriteLine($"Display: page layout {layout}, page mode {mode}, display title {(title ? "yes" : "no")}");
    }

    /// <summary>
    ///     Writes whether the file is linearized (fast web view) and whether the linearization still holds.
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a file that is not linearized. The line is <c>Linearized: yes (valid)</c> or
    ///     <c>Linearized: yes (not valid)</c>; a document changed after it was linearized is not valid.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteLinearization(Context context, PdfDocument document)
    {
        if (document.Linearization is { } linearization)
        {
            context.WriteLine($"Linearized: yes ({(linearization.IsValid ? "valid" : "not valid")})");
        }
    }

    /// <summary>
    ///     Writes the fonts the pages use and whether each is embedded, naming the ones that are not.
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a document with no font. The line is <c>Fonts: N (all embedded)</c> or
    ///     <c>Fonts: N (M not embedded: Helvetica, Courier)</c> with at most <see cref="MaxFontNames"/> names followed
    ///     by <c>and K more</c>, with <c>, incomplete</c> added when a limit cut the reading short. A standard 14 font
    ///     without a font file is not embedded. Names are read from the file and shown without control characters.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteFonts(Context context, PdfDocument document)
    {
        try
        {
            var fonts = PdfFontInventory.Read(document);
            if (fonts.Count == 0 && !fonts.IsTruncated)
            {
                return;
            }

            var missing = fonts.Where(font => !font.IsEmbedded).ToList();
            var names = missing.Take(MaxFontNames).Select(font => font.Name.Length == 0 ? "(unnamed)" : Printable(font.Name)).ToList();
            var more = missing.Count > MaxFontNames ? string.Create(CultureInfo.InvariantCulture, $", and {missing.Count - MaxFontNames} more") : string.Empty;
            var detail = missing.Count == 0
                ? "all embedded"
                : string.Create(CultureInfo.InvariantCulture, $"{missing.Count} not embedded: {string.Join(", ", names)}{more}");
            var incomplete = fonts.IsTruncated ? ", incomplete" : string.Empty;
            context.WriteLine($"Fonts: {fonts.Count} ({detail}){incomplete}");
        }
        catch (PdfException)
        {
            // The summary is informational; fonts that cannot be read do not fail the command
        }
    }

    /// <summary>
    ///     Writes how many scripts the document carries, which a viewer could run.
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a document without JavaScript. The line is <c>JavaScript: N scripts</c>
    ///     (<c>1 script</c> for a single script), with <c>, incomplete</c> added when a limit cut the reading short, so
    ///     that a script count of zero is never claimed for a document that was not read to the end. The scripts are
    ///     counted, never run, and not printed.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteJavaScript(Context context, PdfDocument document)
    {
        try
        {
            var scripts = PdfJavaScriptInventory.Read(document);
            if (scripts.IsEmpty && !scripts.IsTruncated)
            {
                return;
            }

            var incomplete = scripts.IsTruncated ? ", incomplete" : string.Empty;
            context.WriteLine($"JavaScript: {scripts.Count} {(scripts.Count == 1 ? "script" : "scripts")}{incomplete}");
        }
        catch (PdfException)
        {
            // The summary is informational; scripts that cannot be read do not fail the command
        }
    }

    /// <summary>
    ///     Writes the PDF/A and PDF/UA identification declared in the document's XMP metadata.
    /// </summary>
    /// <remarks>
    ///     Nothing is written for a part that is not declared. The lines are <c>PDF/A: PDF/A-2b</c> and
    ///     <c>PDF/UA: PDF/UA-1</c>. The command reports what the file claims; it does not validate the claim (use the
    ///     <c>check-ua</c> command for accessibility checks).
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    private static void WriteConformance(Context context, PdfDocument document)
    {
        var xmp = document.GetXmpInfo();
        if (xmp?.PdfA is { } pdfA)
        {
            context.WriteLine($"PDF/A: {Printable(pdfA.ToString())}");
        }

        if (xmp?.PdfUaPart is { } part)
        {
            context.WriteLine(string.Create(CultureInfo.InvariantCulture, $"PDF/UA: PDF/UA-{part}"));
        }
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
