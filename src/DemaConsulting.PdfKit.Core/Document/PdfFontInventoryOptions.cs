namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of reading the font inventory of a document with
///     <see cref="PdfFontInventory.Read(PdfDocument, PdfFontInventoryOptions, CancellationToken)"/>: the limits that keep
///     a hostile document from exhausting the reader.
/// </summary>
/// <remarks>
///     An immutable record; <see cref="Default"/> holds the default values, and <see langword="with"/> changes a copy.
///     Thread-safe.
/// </remarks>
/// <example>
///     Read the inventory of a document that may be hostile with a smaller budget than the default:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("upload.pdf");
///     var options = PdfFontInventoryOptions.Default with { MaxFonts = 500, MaxNodes = 100_000 };
///     var fonts = PdfFontInventory.Read(document, options);
///     Console.WriteLine(fonts.IsTruncated ? "Too many fonts to list." : $"{fonts.Count} fonts.");
///     </code>
/// </example>
public sealed record PdfFontInventoryOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfFontInventoryOptions Default { get; } = new();

    /// <summary>
    ///     The value of <see cref="MaxFonts"/>.
    /// </summary>
    private int _maxFonts = 10_000;

    /// <summary>
    ///     The value of <see cref="MaxNodes"/>.
    /// </summary>
    private int _maxNodes = 1_048_576;

    /// <summary>
    ///     Gets the largest number of distinct fonts listed; 10,000 by default. Must be at least 1.
    /// </summary>
    /// <remarks>
    ///     A font beyond the limit is not listed: the read reports a <see cref="PdfIssueKind.LimitReached"/> issue named
    ///     <c>MaxFonts</c> once and marks the inventory truncated. The fonts listed keep their page indexes. Real
    ///     documents use a few dozen fonts at most.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxFonts
    {
        get => _maxFonts;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxFonts = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of nodes the walk may spend; 1,048,576 by default. Must be at least 1.
    /// </summary>
    /// <remarks>
    ///     Each of these costs one node: a resource dictionary entered while collecting the fonts of a page (a dictionary
    ///     that many pages share is collected once, not once per page), a font, form XObject, pattern, or graphics state
    ///     entry read from a resource dictionary (once per dictionary), an annotation or an appearance stream examined,
    ///     and a page that uses a font (one for each page and font, which is the size of the page indexes the inventory
    ///     holds). When the budget runs out the read stops, keeps what it has, reports a
    ///     <see cref="PdfIssueKind.LimitReached"/> issue named <c>MaxNodes</c> once, and marks the inventory truncated.
    ///     The limit bounds the time and memory a hostile document can cost; real documents spend far fewer nodes.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxNodes
    {
        get => _maxNodes;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxNodes = value;
        }
    }
}
