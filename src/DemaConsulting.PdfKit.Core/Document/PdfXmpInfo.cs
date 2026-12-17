namespace DemaConsulting.PdfKit;

/// <summary>
///     The typed view of a document's XMP metadata: the Dublin Core, XMP Basic, and PDF properties that PDF files
///     carry, and the PDF/A and PDF/UA identification.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="PdfDocument.GetXmpInfo"/> reads the metadata stream of the catalog once and extracts the
///         properties that consumers ask for; it is the read-only counterpart of
///         <see cref="PdfDocument.GetXmpMetadataDocument"/>, which returns the whole XML for a caller that needs other
///         properties. Every property is null (or an empty list) when the metadata does not have it.
///     </para>
///     <para>
///         <b>Where properties are read from.</b> Each property is accepted in either of the two RDF forms writers
///         produce: as an attribute of an <c>rdf:Description</c> element, or as a child element, either simple text or
///         an <c>rdf:Alt</c>, <c>rdf:Seq</c>, or <c>rdf:Bag</c> of <c>rdf:li</c> items. Every <c>rdf:Description</c>
///         of the packet is searched, wherever the <c>rdf:RDF</c> element is (the <c>x:xmpmeta</c> wrapper is not
///         required). A language alternative (<see cref="Title"/>, <see cref="Description"/>, <see cref="Rights"/>) is
///         the <c>x-default</c> item, or the first item when there is none. Items with no text are skipped. When a
///         property occurs more than once, the first occurrence is used and one issue is reported.
///     </para>
///     <para>
///         <b>Values.</b> Integers are read in invariant culture; dates are XMP dates (<c>YYYY</c>, <c>YYYY-MM</c>,
///         <c>YYYY-MM-DD</c>, or with a time, with seconds, a fraction, and a <c>Z</c> or <c>+hh:mm</c> offset), where an
///         absent field is the earliest value and an absent offset is UTC, as for <see cref="PdfDate"/>. A value that
///         cannot be read is reported in <see cref="Issues"/> and the property is null.
///     </para>
///     <para>
///         <b>Tolerance.</b> Unreadable or malformed metadata never throws: a stream that cannot be decoded, text that
///         is not XML, or a document type definition (which is refused, as in
///         <see cref="PdfDocument.GetXmpMetadataDocument"/>) gives an object without properties, with
///         <see cref="IsWellFormed"/> false and one issue. Hostile packets are bounded: at most 1,000 descriptions are
///         read, at most 1,000 items of a property, a value is cut at 65,536 characters, and at most 100 issues are
///         kept.
///     </para>
///     <para>
///         The object is a snapshot of the metadata at the time of the call and is immutable. Instances are created
///         only by the library.
///     </para>
/// </remarks>
/// <example>
///     Write XMP metadata (here through PDF/A, which keeps it equal to the information dictionary) and read it back as
///     typed properties:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     // XMP metadata written by EnablePdfA (which keeps it equal to the information dictionary), read back as typed properties
///     using var document = PdfDocument.Create();
///     document.AddPage(PdfPageSize.A4);
///     document.Info.Title = "Annual Report";
///     document.Info.Author = "Jane Doe";
///     document.Info.Keywords = "finance; 2026";
///     document.EnablePdfA(PdfAConformance.A3b);
///
///     using var reopened = PdfDocument.Open(document.ToArray());
///     var xmp = reopened.GetXmpInfo(); // null when the catalog has no metadata stream
///     if (xmp is null)
///     {
///         Console.WriteLine("No XMP metadata");
///         return;
///     }
///
///     if (!xmp.IsWellFormed)
///     {
///         // Damaged metadata is reported, not thrown: the typed properties are then empty
///         Console.WriteLine($"XMP is damaged: {string.Join("; ", xmp.Issues.Select(issue =&gt; issue.Message))}");
///         return;
///     }
///
///     Console.WriteLine($"{xmp.Title} by {string.Join(", ", xmp.Creators)}; keywords {xmp.Keywords}; producer {xmp.Producer}");
///     Console.WriteLine($"created {xmp.CreationDate:u}, modified {xmp.ModificationDate:u}");
///     Console.WriteLine($"PDF/A part {xmp.PdfA?.Part}, conformance {xmp.PdfA?.Conformance}; PDF/UA part {xmp.PdfUaPart}");
///     </code>
/// </example>
public sealed partial class PdfXmpInfo
{
    /// <summary>
    ///     The largest number of <c>rdf:Description</c> elements read.
    /// </summary>
    internal const int MaxDescriptions = 1_000;

    /// <summary>
    ///     The largest number of items read from one property.
    /// </summary>
    internal const int MaxItems = 1_000;

    /// <summary>
    ///     The longest value kept, in characters.
    /// </summary>
    internal const int MaxValueLength = 65_536;

    /// <summary>
    ///     The issues found while reading.
    /// </summary>
    private readonly IssueLog _log = new(IssueFactory.CreateMetadataDefect, "XMP");

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfXmpInfo"/> class without properties.
    /// </summary>
    private PdfXmpInfo()
    {
    }

    /// <summary>
    ///     Gets whether the metadata stream could be decoded and parsed as XML. When false, no property is set and
    ///     <see cref="Issues"/> says why.
    /// </summary>
    public bool IsWellFormed { get; private set; } = true;

    /// <summary>
    ///     Gets whether a limit cut the reading short, so that properties may be missing. Whenever it is set,
    ///     <see cref="Issues"/> has an issue of kind <see cref="PdfIssueKind.LimitReached"/> that says which
    ///     limit.
    /// </summary>
    public bool IsTruncated => _log.IsTruncated;

    /// <summary>
    ///     Gets the defects found while reading, in the order found: those of kind
    ///     <see cref="PdfIssueKind.MetadataDefect"/> (undecodable or malformed metadata, a value that is not
    ///     a number or date, a property that occurs twice, a cut value), and <see cref="PdfIssueKind.LimitReached"/>
    ///     for a limit with <see cref="PdfIssue.LimitName"/> <c>XmpDescriptions</c>; empty when there are none.
    /// </summary>
    /// <remarks>
    ///     A snapshot is returned on each call. Each distinct message is reported once. At most 100 defects are kept,
    ///     followed by one issue that says so; issues that report a limit are always kept.
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues => _log.Snapshot();

    /// <summary>
    ///     Gets the title (<c>dc:title</c>), or null.
    /// </summary>
    public string? Title { get; private set; }

    /// <summary>
    ///     Gets the description (<c>dc:description</c>), or null.
    /// </summary>
    public string? Description { get; private set; }

    /// <summary>
    ///     Gets the copyright statement (<c>dc:rights</c>), or null.
    /// </summary>
    public string? Rights { get; private set; }

    /// <summary>
    ///     Gets the creators or authors (<c>dc:creator</c>), in the order of the sequence; empty when there are none.
    /// </summary>
    public IReadOnlyList<string> Creators { get; private set; } = [];

    /// <summary>
    ///     Gets the subjects or keywords (<c>dc:subject</c>); empty when there are none.
    /// </summary>
    public IReadOnlyList<string> Subjects { get; private set; } = [];

    /// <summary>
    ///     Gets the languages of the content (<c>dc:language</c>); empty when there are none.
    /// </summary>
    public IReadOnlyList<string> Languages { get; private set; } = [];

    /// <summary>
    ///     Gets the first date of <c>dc:date</c>, or null.
    /// </summary>
    public DateTimeOffset? Date { get; private set; }

    /// <summary>
    ///     Gets the name of the tool that created the document (<c>xmp:CreatorTool</c>), or null.
    /// </summary>
    public string? CreatorTool { get; private set; }

    /// <summary>
    ///     Gets the creation date (<c>xmp:CreateDate</c>), or null.
    /// </summary>
    public DateTimeOffset? CreationDate { get; private set; }

    /// <summary>
    ///     Gets the date of the last modification (<c>xmp:ModifyDate</c>), or null.
    /// </summary>
    public DateTimeOffset? ModificationDate { get; private set; }

    /// <summary>
    ///     Gets the name of the product that produced the PDF file (<c>pdf:Producer</c>), or null.
    /// </summary>
    public string? Producer { get; private set; }

    /// <summary>
    ///     Gets the keywords of the PDF schema (<c>pdf:Keywords</c>), a single text as the schema defines it, or null.
    /// </summary>
    public string? Keywords { get; private set; }

    /// <summary>
    ///     Gets the PDF/A conformance the metadata claims, or null when <c>pdfaid:part</c> is absent or not a positive
    ///     integer.
    /// </summary>
    public PdfAIdentification? PdfA { get; private set; }

    /// <summary>
    ///     Gets the PDF/UA part the metadata claims (<c>pdfuaid:part</c>), or null.
    /// </summary>
    public int? PdfUaPart { get; private set; }

    /// <summary>
    ///     Gets the PDF/UA revision the metadata claims (<c>pdfuaid:rev</c>), or null.
    /// </summary>
    public int? PdfUaRevision { get; private set; }

    /// <summary>
    ///     Creates the information of metadata that could not be decoded or parsed: no properties and one issue.
    /// </summary>
    /// <param name="message">The description of why the metadata could not be read.</param>
    /// <returns>The information, with <see cref="IsWellFormed"/> false.</returns>
    internal static PdfXmpInfo CreateUnreadable(string message)
    {
        var info = new PdfXmpInfo { IsWellFormed = false };
        info._log.AddDefect($"The XMP metadata could not be read: {message}");
        return info;
    }
}
