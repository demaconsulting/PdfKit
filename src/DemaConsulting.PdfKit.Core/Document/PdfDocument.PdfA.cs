using System.Diagnostics.CodeAnalysis;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The PDF/A members of <see cref="PdfDocument"/>: enabling PDF/A-3 output and writing its document-level entries.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The output intent subtype of PDF/A: <c>GTS_PDFA1</c>.
    /// </summary>
    private static readonly PdfName PdfAOutputIntentSubtype = new("GTS_PDFA1");

    /// <summary>
    ///     The <c>/S</c> key of an output intent.
    /// </summary>
    private static readonly PdfName OutputIntentSubtypeKey = new("S");

    /// <summary>
    ///     The <c>/OutputIntents</c> key of the catalog.
    /// </summary>
    private static readonly PdfName OutputIntentsKey = new("OutputIntents");

    /// <summary>
    ///     The conformance level chosen with <see cref="EnablePdfA(PdfAConformance)"/>, or null.
    /// </summary>
    private PdfAConformance? _pdfA;

    /// <summary>
    ///     Gets the PDF/A-3 conformance level the document is written for, or <see langword="null"/> when
    ///     <see cref="EnablePdfA(PdfAConformance)"/> was not called.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfAConformance? PdfA
    {
        get
        {
            ThrowIfDisposed();
            return _pdfA;
        }
    }

    /// <summary>
    ///     Marks the document as PDF/A-3 (ISO 19005-3): writes the identification and the document-level entries that
    ///     PDF/A requires now, and again whenever the document is saved.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Writes <c>pdfaid:part</c> 3 and <c>pdfaid:conformance</c> (A, B, or U) into the XMP metadata, which is
    ///         created when absent and otherwise extended; keeps the XMP properties synchronized with the information
    ///         dictionary (title, author, subject, keywords, creator, producer, and the creation and modification
    ///         dates), setting the producer to <c>DemaConsulting.PdfKit</c> and both dates to the current time when they
    ///         are missing; adds the extension schema description PDF/A requires when the metadata uses the PDF/UA
    ///         identification (<see cref="PdfStructureBuilder.EnablePdfUa(string)"/>), so that PDF/A-3a and PDF/UA-1 can
    ///         be combined, in either order; adds a <c>GTS_PDFA1</c> output intent with the generated sRGB profile
    ///         (<see cref="PdfIccProfiles.SRgb"/>) when the catalog has none; and makes the files embedded through
    ///         <see cref="EmbeddedFileBuilder"/> associated files: a file added without a relationship gets
    ///         <c>/AFRelationship /Unspecified</c> and is listed in the catalog's <c>/AF</c> array, and its embedded file
    ///         stream gets a <c>/Subtype</c> (<c>application/octet-stream</c> when none was given) and a
    ///         <c>/ModDate</c>. The trailer identifier and the binary comment of the header are written by every full
    ///         save. Calling the method again changes the level.
    ///     </para>
    ///     <para>
    ///         This writes the identification and the document-level entries only; it does not make the document
    ///         conform. Fonts must be embedded (<see cref="PdfEmbeddedFont"/>, not a standard font), and level A needs
    ///         a tagged structure (<see cref="StructureBuilder"/>). Use <see cref="PdfAChecker"/> to look for common
    ///         problems and a PDF/A validator for conformance. An encrypted document cannot be saved without removing
    ///         the encryption, which PDF/A forbids anyway (<see cref="PdfSaveOptions.RemoveEncryption"/>).
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Write a tagged Markdown-to-PDF document as PDF/A-3a and PDF/UA-1, with embedded fonts, a link to a named
    ///     destination, an outline, page labels, and the Markdown source as an associated file, then check the saved file:
    ///     <code language="csharp">
    ///     using System.Text;
    ///     using DemaConsulting.PdfKit;
    ///
    ///     // PDF/A forbids the 14 standard fonts: embed the font that draws every piece of text
    ///     var font = PdfEmbeddedFont.Load(File.ReadAllBytes("OpenSans-Regular.ttf"));
    ///     var markdown = "# Annual Report\n\nSee the [results](#results).\n";
    ///
    ///     using var document = PdfDocument.Create();
    ///     document.Info.Title = "Annual Report";
    ///     document.Info.Author = "Jane Doe";
    ///     document.Language = "en-US"; // level A and PDF/UA need a language
    ///     var cover = document.AddPage(PdfPageSize.A4);
    ///     var results = document.AddPage(PdfPageSize.A4);
    ///
    ///     // Tagged content: everything painted is tagged as part of an element or marked as an artifact
    ///     var structure = document.StructureBuilder;
    ///     var content = cover.BeginContent();
    ///     using (var root = structure.BeginElement(PdfStandardStructureType.Document))
    ///     {
    ///         using (var heading = root.BeginChild(PdfStandardStructureType.H1))
    ///         using (content.Tag(heading))
    ///         {
    ///             content.BeginText().SetFont(font, 20).MoveText(72, 760).ShowText("Annual Report").EndText();
    ///         }
    ///
    ///         // A link to a named destination goes into a Link element, with a description PDF/UA requires
    ///         using var paragraph = root.BeginChild(PdfStandardStructureType.P);
    ///         using var link = paragraph.BeginChild(PdfStandardStructureType.Link);
    ///         var annotation = cover.AddLinkAnnotation(
    ///             new PdfRectangle(72, 722, 140, 738), PdfDestinationTarget.Named("results"), "Go to the results");
    ///         using (content.Tag(link))
    ///         {
    ///             content.BeginText().SetFont(font, 12).MoveText(72, 726).ShowText("Results").EndText();
    ///         }
    ///
    ///         link.AddAnnotation(cover, annotation);
    ///     }
    ///
    ///     content.Finish();
    ///
    ///     // Navigation: the named destination, the outline, and the page labels
    ///     document.NamedDestinationBuilder.Add("results", PdfDestinationTarget.Fit(results));
    ///     document.OutlineBuilder.Add("Annual Report", PdfDestinationTarget.Fit(cover));
    ///     document.OutlineBuilder.Add("Results", PdfDestinationTarget.Named("results"));
    ///     document.SetPageLabels([new PdfPageLabelRange(0, PdfPageLabelStyle.DecimalArabic, null, 1)]);
    ///
    ///     // The Markdown source as an associated file (PDF/A-3), then the PDF/UA-1 and PDF/A-3a identification
    ///     document.EmbeddedFileBuilder.Add("report.md", Encoding.UTF8.GetBytes(markdown), new PdfEmbeddedFileOptions
    ///     {
    ///         MediaType = "text/markdown",
    ///         Relationship = PdfAssociatedFileRelationship.Source,
    ///     });
    ///     structure.EnablePdfUa("Annual Report");
    ///     document.EnablePdfA(PdfAConformance.A3a);
    ///     document.Save("report-pdfa.pdf");
    ///
    ///     // Check the saved file (saving writes entries such as the file identifier). The checkers find common problems only:
    ///     // validate with veraPDF for conformance
    ///     using var saved = PdfDocument.Open("report-pdfa.pdf");
    ///     foreach (var issue in PdfAChecker.Check(saved).Cast&lt;IPdfIssue&gt;().Concat(PdfUaChecker.Check(saved)))
    ///     {
    ///         Console.WriteLine($"{issue.Code}: {issue.Message}");
    ///     }
    ///
    ///     // Read it back: the XMP identification (PdfAConformance.A3a is part 3, conformance "A") and the source attachment
    ///     var xmp = saved.GetXmpInfo(); // null when the document has no XMP metadata
    ///     Console.WriteLine($"PDF/A part {xmp?.PdfA?.Part}, conformance {xmp?.PdfA?.Conformance}; PDF/UA part {xmp?.PdfUaPart}");
    ///     Console.WriteLine(Encoding.UTF8.GetString(saved.EmbeddedFiles.Find("report.md")!.GetBytes()));
    ///     </code>
    /// </example>
    /// <param name="conformance">The conformance level: <see cref="PdfAConformance.A3a"/>, <see cref="PdfAConformance.A3b"/>, or <see cref="PdfAConformance.A3u"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="conformance"/> is not one of the PDF/A-3 levels: the levels of the other parts can
    ///     be checked with <see cref="PdfAChecker.Check(PdfDocument, PdfAConformance?)"/> but not written.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when existing XMP metadata cannot be read.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for a new object.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void EnablePdfA(PdfAConformance conformance)
    {
        ThrowIfDisposed();
        if (conformance is not (PdfAConformance.A3a or PdfAConformance.A3b or PdfAConformance.A3u))
        {
            throw new ArgumentOutOfRangeException(
                nameof(conformance),
                conformance,
                "Only the PDF/A-3 levels (A3a, A3b, and A3u) can be written; the levels of the other parts can be checked with PdfAChecker.Check.");
        }

        _pdfA = conformance;
        CompletePdfA();
    }

    /// <summary>
    ///     Writes the PDF/A entries when PDF/A output is enabled: the information defaults, the synchronized XMP
    ///     metadata, the output intent, and the associated files. Called before every save.
    /// </summary>
    /// <exception cref="PdfFormatException">Thrown when existing XMP metadata cannot be read.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for a new object.</exception>
    private void CompletePdfA()
    {
        if (_pdfA is not { } conformance)
        {
            return;
        }

        var info = Info;
        if (string.IsNullOrEmpty(info.Producer))
        {
            info.Producer = "DemaConsulting.PdfKit";
        }

        if (info.CreationDate is null)
        {
            info.CreationDate = DateTimeOffset.UtcNow;
        }

        if (info.ModificationDate is null)
        {
            info.ModificationDate = info.CreationDate;
        }

        PdfAMetadata.Write(this, conformance);
        EnsurePdfAOutputIntent();
        _embeddedFileBuilder?.EnsureAssociated(info.ModificationDate ?? DateTimeOffset.UtcNow);
    }

    /// <summary>
    ///     Adds the <c>GTS_PDFA1</c> output intent with the sRGB profile to the catalog when it has none.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for a new object.</exception>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "The registry name of an output intent is the fixed text of the ICC registry, written as text and never fetched.")]
    private void EnsurePdfAOutputIntent()
    {
        var catalog = Catalog;
        var intents = Resolve(catalog.Get(OutputIntentsKey)) as PdfArray;
        if (intents is not null && intents.Any(item => Resolve(item) is PdfDictionary intent && Resolve(intent.Get(OutputIntentSubtypeKey)) is PdfName name && name == PdfAOutputIntentSubtype))
        {
            return;
        }

        var profile = PdfStream.Create(
            PdfIccProfiles.SRgb.Span,
            [PdfNames.FlateDecode],
            new PdfDictionary { ["N"] = new PdfInteger(3) });
        var intentDictionary = new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("OutputIntent"),
            [OutputIntentSubtypeKey] = PdfAOutputIntentSubtype,
            ["OutputConditionIdentifier"] = AsciiString(PdfIccProfiles.SRgbName),
            ["OutputCondition"] = AsciiString(PdfIccProfiles.SRgbName),
            ["RegistryName"] = AsciiString("http://www.color.org"),
            [PdfNames.Info] = AsciiString(PdfIccProfiles.SRgbName),
            ["DestOutputProfile"] = AddObject(profile),
        };
        if (intents is null)
        {
            catalog[OutputIntentsKey] = new PdfArray { intentDictionary };
        }
        else
        {
            intents.Add(intentDictionary);
        }
    }

    /// <summary>
    ///     Creates a string object from ASCII text.
    /// </summary>
    /// <param name="text">The ASCII text.</param>
    /// <returns>The string.</returns>
    private static PdfString AsciiString(string text) => new(Encoding.ASCII.GetBytes(text));
}
