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
    /// <param name="conformance">The conformance level.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="conformance"/> is not defined.</exception>
    /// <exception cref="PdfFormatException">Thrown when existing XMP metadata cannot be read.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for a new object.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void EnablePdfA(PdfAConformance conformance)
    {
        ThrowIfDisposed();
        if (!Enum.IsDefined(conformance))
        {
            throw new ArgumentOutOfRangeException(nameof(conformance), conformance, "The PDF/A conformance level is not defined.");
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
