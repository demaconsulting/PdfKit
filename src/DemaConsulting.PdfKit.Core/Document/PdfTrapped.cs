namespace DemaConsulting.PdfKit;

/// <summary>
///     Whether the document has been trapped, as the <c>/Trapped</c> entry of the document information dictionary
///     records it (ISO 32000-2 §14.3.3).
/// </summary>
/// <remarks>
///     Trapping adjusts the colors where inks meet so that a printing press does not show gaps between them. An absent entry is
///     <see langword="null"/> on <see cref="PdfDocumentInfo.Trapped"/>, not a member of this enumeration.
/// </remarks>
public enum PdfTrapped
{
    /// <summary>The document has not been trapped (<c>/False</c>).</summary>
    False,

    /// <summary>The document has been trapped (<c>/True</c>).</summary>
    True,

    /// <summary>It is unknown whether the document has been trapped (<c>/Unknown</c>).</summary>
    Unknown,
}
