using System.Text;
using System.Xml.Linq;
using DemaConsulting.PdfKit.Core.Tests.Document;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds saved, reopened PDF/A documents for the checker tests: PdfKit writes PDF/A-3, so a document of another
///     part is the PDF/A-3 document with its XMP identification changed after it was saved and reopened (a reopened
///     document does not rewrite the identification).
/// </summary>
internal static class PdfATestDocuments
{
    /// <summary>
    ///     The XMP namespace of the PDF/A identification.
    /// </summary>
    private static readonly XNamespace PdfAId = "http://www.aiim.org/pdfa/ns/id/";

    /// <summary>
    ///     The embedded font the documents are drawn with.
    /// </summary>
    private static readonly PdfEmbeddedFont Font = PdfEmbeddedFont.Load(FontFixtures.OpenSans());

    /// <summary>
    ///     Builds a created one-page document that is drawn with an embedded font and enabled for PDF/A-3.
    /// </summary>
    /// <param name="conformance">The PDF/A-3 level to enable.</param>
    /// <param name="configure">Changes the document before it is saved, or null.</param>
    /// <returns>The created document, which the caller disposes.</returns>
    public static PdfDocument Create(PdfAConformance conformance = PdfAConformance.A3b, Action<PdfDocument>? configure = null)
    {
        var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        page.BeginContent().BeginText().SetFont(Font, 12).MoveText(72, 700).ShowText("Text").EndText().Finish();
        document.Info.Title = "Report";
        document.Language = "en-US";
        document.EnablePdfA(conformance);
        configure?.Invoke(document);
        return document;
    }

    /// <summary>
    ///     Builds, saves, and reopens a one-page document that claims the given PDF/A identification.
    /// </summary>
    /// <param name="part">The part to claim; 0 leaves the claim out.</param>
    /// <param name="conformance">The conformance letter to claim, or null for none.</param>
    /// <param name="revision">The <c>pdfaid:rev</c> to claim, or null for none.</param>
    /// <param name="configure">Changes the created document before it is saved, or null.</param>
    /// <param name="tagged">Whether the document is tagged, as level A needs.</param>
    /// <param name="reopened">Changes the reopened document after its identification was changed, or null; PDF/A output rewrites some entries at every save, so a defect that it would repair is introduced here.</param>
    /// <param name="options">The options of the save that makes the file the document is opened from, or null for the defaults (a classic cross-reference table).</param>
    /// <returns>The reopened document.</returns>
    public static PdfDocument Claiming(int part, string? conformance, int? revision = null, Action<PdfDocument>? configure = null, bool tagged = false, Action<PdfDocument>? reopened = null, PdfSaveOptions? options = null)
    {
        var document = PdfDocument.Open(Bytes(part, conformance, revision, configure, tagged, null, options));
        reopened?.Invoke(document);
        return document;
    }

    /// <summary>
    ///     Builds a one-page document that claims the given PDF/A identification and returns the saved bytes, for use as an
    ///     attachment.
    /// </summary>
    /// <param name="part">The part to claim; 0 leaves the claim out.</param>
    /// <param name="conformance">The conformance letter to claim, or null for none.</param>
    /// <param name="revision">The <c>pdfaid:rev</c> to claim, or null for none.</param>
    /// <param name="configure">Changes the created document before it is saved, or null.</param>
    /// <param name="tagged">Whether the document is tagged, as level A needs.</param>
    /// <param name="reopened">Changes the reopened document after its identification was changed, or null.</param>
    /// <param name="options">The options of the final save, or null for the defaults (a classic cross-reference table).</param>
    /// <returns>The saved bytes.</returns>
    public static byte[] Bytes(int part, string? conformance, int? revision = null, Action<PdfDocument>? configure = null, bool tagged = false, Action<PdfDocument>? reopened = null, PdfSaveOptions? options = null)
    {
        using var built = tagged ? Tagged(configure) : Create(PdfAConformance.A3b, configure);
        using var saved = PdfDocument.Open(built.ToArray());
        Claim(saved, part, conformance, revision);
        reopened?.Invoke(saved);
        return saved.ToArray(options);
    }

    /// <summary>
    ///     Builds, saves, and reopens a one-page document that claims PDF/A-4 (or 4e or 4f) the way the writer of a PDF/A-4
    ///     document would have to make it: the header names PDF 2.0, <c>pdfaid:rev</c> is 2020, and the trailer has no
    ///     information dictionary.
    /// </summary>
    /// <param name="letter">The conformance letter to claim: <c>E</c> or <c>F</c>, or null for the base level.</param>
    /// <param name="configure">Changes the created document before it is saved (after the header version was set), or null.</param>
    /// <param name="reopened">Changes the reopened document after the information dictionary was removed, or null; a test that needs the dictionary puts it back here.</param>
    /// <param name="revision">The <c>pdfaid:rev</c> to claim; 2020 unless a test needs another one.</param>
    /// <returns>The reopened document.</returns>
    public static PdfDocument ClaimingPart4(string? letter = null, Action<PdfDocument>? configure = null, Action<PdfDocument>? reopened = null, int? revision = 2020) =>
        PdfDocument.Open(Part4Bytes(letter, configure, reopened, revision));

    /// <summary>
    ///     Builds a PDF/A-4 document as <see cref="ClaimingPart4"/> does and returns the saved bytes, for use as an
    ///     attachment.
    /// </summary>
    /// <param name="letter">The conformance letter to claim: <c>E</c> or <c>F</c>, or null for the base level.</param>
    /// <param name="configure">Changes the created document before it is saved (after the header version was set), or null.</param>
    /// <param name="reopened">Changes the reopened document after the information dictionary was removed, or null.</param>
    /// <param name="revision">The <c>pdfaid:rev</c> to claim.</param>
    /// <returns>The saved bytes.</returns>
    public static byte[] Part4Bytes(string? letter = null, Action<PdfDocument>? configure = null, Action<PdfDocument>? reopened = null, int? revision = 2020) =>
        Bytes(
            4,
            letter,
            revision,
            configure: built =>
            {
                built.Version = new Version(2, 0);
                configure?.Invoke(built);
            },
            reopened: saved =>
            {
                saved.Trailer.Remove("Info");
                reopened?.Invoke(saved);
            });

    /// <summary>
    ///     Builds a created tagged one-page document with a language, enabled for PDF/A-3a.
    /// </summary>
    /// <param name="configure">Changes the document before it is saved, or null.</param>
    /// <returns>The created document.</returns>
    public static PdfDocument Tagged(Action<PdfDocument>? configure = null)
    {
        var document = PdfAOutputTests.BuildTagged();
        configure?.Invoke(document);
        return document;
    }

    /// <summary>
    ///     Replaces the <c>GTS_PDFA1</c> output intent of a document (or of a page) with one whose profile has another color
    ///     space: a synthetic profile that is the sRGB profile with the color space signature of its header changed, which
    ///     the checker accepts (the header says <c>RGB </c>, <c>CMYK</c>, or <c>GRAY</c> and the stream says <c>/N</c> 3, 4, or
    ///     1) and veraPDF reads for the rule about device colors.
    /// </summary>
    /// <param name="document">The document, created or reopened.</param>
    /// <param name="signature">The color space signature of the profile header: <c>RGB </c>, <c>CMYK</c>, or <c>GRAY</c>.</param>
    /// <param name="holder">The dictionary that gets the <c>/OutputIntents</c>: a page for a page-level output intent (PDF/A-4), or null for the catalog.</param>
    public static void SetOutputIntent(PdfDocument document, string signature, PdfDictionary? holder = null)
    {
        var components = signature switch
        {
            "RGB " => 3,
            "CMYK" => 4,
            "GRAY" => 1,
            _ => throw new ArgumentOutOfRangeException(nameof(signature), signature, "The signature must be RGB, CMYK, or GRAY."),
        };
        var bytes = PdfIccProfiles.SRgb.ToArray();
        Encoding.ASCII.GetBytes(signature).CopyTo(bytes, 16);
        var profile = document.AddObject(new PdfStream(new PdfDictionary { ["N"] = new PdfInteger(components) }, bytes));
        var intent = new PdfDictionary
        {
            ["Type"] = new PdfName("OutputIntent"),
            ["S"] = new PdfName("GTS_PDFA1"),
            ["OutputConditionIdentifier"] = PdfString.FromText("Test " + signature.Trim()),
            ["DestOutputProfile"] = profile,
        };
        (holder ?? document.Catalog)["OutputIntents"] = new PdfArray { intent };
    }

    /// <summary>
    ///     Changes the PDF/A identification in the XMP metadata of a document, in memory.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="part">The part; 0 removes the part (and with it the claim).</param>
    /// <param name="conformance">The conformance letter, or null to remove it.</param>
    /// <param name="revision">The revision, or null to remove it.</param>
    public static void Claim(PdfDocument document, int part, string? conformance, int? revision = null)
    {
        var xmp = document.GetXmpMetadataDocument() ?? throw new InvalidOperationException("The document has no XMP metadata.");
        var description = xmp.Descendants(PdfAId + "part").First().Parent!;
        description.Elements(PdfAId + "part").Remove();
        description.Elements(PdfAId + "conformance").Remove();
        description.Elements(PdfAId + "rev").Remove();
        if (part != 0)
        {
            description.Add(new XElement(PdfAId + "part", part));
        }

        if (conformance is not null)
        {
            description.Add(new XElement(PdfAId + "conformance", conformance));
        }

        if (revision is not null)
        {
            description.Add(new XElement(PdfAId + "rev", revision.Value));
        }

        document.SetXmpMetadata(xmp);
    }
}
