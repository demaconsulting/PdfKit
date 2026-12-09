namespace DemaConsulting.PdfKit;

/// <summary>
///     The way a destination shows its page: the view type named in an explicit destination array (ISO 32000-2
///     §12.3.2.2, Table 149).
/// </summary>
public enum PdfDestinationKind
{
    /// <summary>
    ///     The view type is missing or not one the standard defines, or the destination could not be read.
    /// </summary>
    Unknown = 0,

    /// <summary>
    ///     <c>/XYZ left top zoom</c>: the point (left, top) at the upper-left corner of the window, magnified by zoom;
    ///     a missing (null) value keeps the current one.
    /// </summary>
    XYZ,

    /// <summary>
    ///     <c>/Fit</c>: the whole page fits the window.
    /// </summary>
    Fit,

    /// <summary>
    ///     <c>/FitH top</c>: the page width fits the window, with <c>top</c> at the top edge.
    /// </summary>
    FitH,

    /// <summary>
    ///     <c>/FitV left</c>: the page height fits the window, with <c>left</c> at the left edge.
    /// </summary>
    FitV,

    /// <summary>
    ///     <c>/FitR left bottom right top</c>: the given rectangle fits the window.
    /// </summary>
    FitR,

    /// <summary>
    ///     <c>/FitB</c>: the page's bounding box fits the window.
    /// </summary>
    FitB,

    /// <summary>
    ///     <c>/FitBH top</c>: the width of the page's bounding box fits the window, with <c>top</c> at the top edge.
    /// </summary>
    FitBH,

    /// <summary>
    ///     <c>/FitBV left</c>: the height of the page's bounding box fits the window, with <c>left</c> at the left edge.
    /// </summary>
    FitBV,
}
