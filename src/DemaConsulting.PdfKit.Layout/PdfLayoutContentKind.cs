namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     What kind of content a page has, as far as layout analysis can tell without decoding any pixel: a page of text,
///     the scan of a page, or a page of nothing.
/// </summary>
/// <remarks>
///     <para>
///         See <see cref="PdfLayoutPage.ContentKind"/> for the rules. The enumeration is not exhaustive: later versions
///         may add members, so consumers handle a value they do not know. The numeric values are explicit and are never
///         renumbered or reused.
///     </para>
/// </remarks>
public enum PdfLayoutContentKind
{
    /// <summary>
    ///     The page has no letters and no image that covers a large part of the page: it is blank, or has only small
    ///     images or decorations.
    /// </summary>
    Empty = 0,

    /// <summary>
    ///     The page has letters, and most of them are visible: an ordinary page of text, possibly with images.
    /// </summary>
    Text = 1,

    /// <summary>
    ///     The page has no letters and an image that covers at least half of the page: the scan of a page that has no
    ///     text layer (text recognition has not been run), or a page that is a picture.
    /// </summary>
    ImageOnly = 2,

    /// <summary>
    ///     At least half of the page's letters are invisible (rendering mode 3): the text layer that text recognition
    ///     put under the image of a scanned page. The text is as reliable as the recognition was.
    /// </summary>
    OcrLayer = 3,
}
