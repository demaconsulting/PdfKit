namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of reading the JavaScript inventory of a document with
///     <see cref="PdfJavaScriptInventory.Read(PdfDocument, PdfJavaScriptInventoryOptions, CancellationToken)"/>: the
///     limits that keep a hostile document from exhausting the reader.
/// </summary>
/// <remarks>
///     An immutable record; <see cref="Default"/> holds the default values, and <see langword="with"/> changes a copy.
///     Thread-safe.
/// </remarks>
/// <example>
///     Only detect whether a document has JavaScript, without keeping any source text:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("upload.pdf");
///     var options = PdfJavaScriptInventoryOptions.Default with { MaxScripts = 1, MaxSourceLength = 0 };
///     var scripts = PdfJavaScriptInventory.Read(document, options);
///     Console.WriteLine(scripts.IsEmpty ? "No JavaScript found." : "The document contains JavaScript.");
///     </code>
/// </example>
public sealed record PdfJavaScriptInventoryOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfJavaScriptInventoryOptions Default { get; } = new();

    /// <summary>
    ///     The value of <see cref="MaxScripts"/>.
    /// </summary>
    private int _maxScripts = 1_000;

    /// <summary>
    ///     The value of <see cref="MaxSourceLength"/>.
    /// </summary>
    private int _maxSourceLength = 32_768;

    /// <summary>
    ///     The value of <see cref="MaxNodes"/>.
    /// </summary>
    private int _maxNodes = 1_048_576;

    /// <summary>
    ///     Gets the largest number of scripts listed; 1,000 by default. Must be at least 1.
    /// </summary>
    /// <remarks>
    ///     When a script beyond the limit is found the read stops, reports a <see cref="PdfIssueKind.LimitReached"/> issue
    ///     named <c>MaxScripts</c> once, and marks the inventory truncated. The scripts listed are complete, so a caller
    ///     that only asks whether the document has JavaScript can use 1.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxScripts
    {
        get => _maxScripts;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxScripts = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of characters of source text kept for each script; 32,768 by default. Must not be
    ///     negative; 0 keeps no source text.
    /// </summary>
    /// <remarks>
    ///     A script with more source is cut at the limit (never inside a surrogate pair), and its
    ///     <see cref="PdfJavaScript.IsSourceTruncated"/> is true. A script stored in a stream that decodes to more than
    ///     four bytes for each character of the limit (and three for a byte order mark) is not decoded at all: its source
    ///     is empty and also reported as truncated. Each such script reports a <see cref="PdfIssueKind.LimitReached"/>
    ///     issue named <c>MaxSourceLength</c> (once for all scripts) and marks the inventory truncated. With 0 every
    ///     script that has source is truncated in this sense, and only the locations are of use.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 0.</exception>
    public int MaxSourceLength
    {
        get => _maxSourceLength;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _maxSourceLength = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of nodes the read may spend; 1,048,576 by default. Must be at least 1.
    /// </summary>
    /// <remarks>
    ///     Each of these costs one node: an annotation entry of a page, an action dictionary examined (each step of a
    ///     <c>/Next</c> chain, and each entry of an additional-actions dictionary), and a form field. When the budget
    ///     runs out the read stops, keeps what it has, reports a <see cref="PdfIssueKind.LimitReached"/> issue named
    ///     <c>MaxNodes</c> once, and marks the inventory truncated. The limit bounds the time a hostile document can
    ///     cost; real documents spend far fewer nodes than they have annotations and actions.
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
