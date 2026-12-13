using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A free text annotation (<c>/Subtype /FreeText</c>): text displayed directly on the page, such as a typewriter
///     note or a callout.
/// </summary>
/// <remarks>
///     <para>
///         The text is <see cref="PdfAnnotation.Contents"/> (plain) and <see cref="RichText"/> (the XHTML of
///         <c>/RC</c>, when present); the author is <see cref="PdfAnnotation.Title"/>. <see cref="DefaultAppearance"/>
///         is the font and color string a viewer uses to draw the text, <see cref="Intent"/> says whether it is a
///         callout or a typewriter text, and <see cref="Justification"/> how it is aligned.
///     </para>
///     <para>
///         Thread-safe snapshot; see <see cref="PdfAnnotation"/>.
///     </para>
/// </remarks>
public sealed class PdfFreeTextAnnotation : PdfAnnotation
{
    /// <summary>
    ///     The largest decoded size of a rich text stream that is read, in bytes.
    /// </summary>
    internal const int MaxRichTextBytes = 4 * 1024 * 1024;

    /// <summary>
    ///     The name of the default appearance entry.
    /// </summary>
    private static readonly PdfName DefaultAppearanceKey = new("DA");

    /// <summary>
    ///     The name of the rich text entry.
    /// </summary>
    private static readonly PdfName RichTextKey = new("RC");

    /// <summary>
    ///     The name of the intent entry.
    /// </summary>
    private static readonly PdfName IntentKey = new("IT");

    /// <summary>
    ///     The name of the justification entry.
    /// </summary>
    private static readonly PdfName JustificationKey = new("Q");

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFreeTextAnnotation"/> class.
    /// </summary>
    /// <param name="source">The annotation dictionary with its position, rectangles, and reading context.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfFreeTextAnnotation(AnnotationSource source)
        : base(source)
    {
        DefaultAppearance = source.ReadText(DefaultAppearanceKey);
        RichText = ReadRichText(source);
        Intent = (source.Resolve(IntentKey) as PdfName)?.Value;
        Justification = source.Resolve(JustificationKey) is PdfInteger { Value: >= 0 and <= 2 } quadding
            ? (PdfTextJustification)(int)quadding.Value
            : PdfTextJustification.Left;
    }

    /// <summary>
    ///     Gets the default appearance string (<c>/DA</c>): the content stream operators that select the font, size,
    ///     and color of the text, for example <c>/Helv 12 Tf 0 g</c>; <see langword="null"/> when absent.
    /// </summary>
    public string? DefaultAppearance { get; }

    /// <summary>
    ///     Gets the rich text (<c>/RC</c>), an XHTML fragment, whether the entry is a string or a stream;
    ///     <see langword="null"/> when absent, not a string or stream, or when a stream cannot be decoded within 4 MiB.
    /// </summary>
    public string? RichText { get; }

    /// <summary>
    ///     Gets the intent (<c>/IT</c>), <c>FreeText</c>, <c>FreeTextCallout</c>, or <c>FreeTextTypeWriter</c>; or
    ///     <see langword="null"/> when absent.
    /// </summary>
    public string? Intent { get; }

    /// <summary>
    ///     Gets the justification of the text (<c>/Q</c>); <see cref="PdfTextJustification.Left"/> when absent or out
    ///     of range.
    /// </summary>
    public PdfTextJustification Justification { get; }

    /// <summary>
    ///     Reads the rich text, a text string or a stream of UTF-8 or UTF-16 text.
    /// </summary>
    /// <param name="source">The annotation.</param>
    /// <returns>The text, or <see langword="null"/> when absent or not readable.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static string? ReadRichText(AnnotationSource source)
    {
        switch (source.Resolve(RichTextKey))
        {
            case PdfString text:
                return text.ToText();

            case PdfStream stream:
                try
                {
                    return DecodeText(stream.GetDecodedData(source.Resolver, MaxRichTextBytes));
                }
                catch (PdfException)
                {
                    // A stream that cannot be decoded, or is too large, gives no rich text
                    return null;
                }

            default:
                return null;
        }
    }

    /// <summary>
    ///     Decodes text bytes: UTF-16 with a byte order mark, otherwise UTF-8 (with or without one).
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The text.</returns>
    private static string DecodeText(byte[] bytes) => bytes switch
    {
        [0xFE, 0xFF, ..] => Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2),
        [0xFF, 0xFE, ..] => Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2),
        [0xEF, 0xBB, 0xBF, ..] => Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3),
        _ => Encoding.UTF8.GetString(bytes),
    };
}
