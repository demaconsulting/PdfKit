namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     How the analyzer chooses between the tagged structure and the page geometry.
/// </summary>
public enum PdfLayoutMode
{
    /// <summary>
    ///     Each page is laid out from the tagged structure when PdfKitCore reports the structure usable for it
    ///     (<see cref="PdfLogicalPage.IsUsable"/>), and by geometry otherwise. The default.
    /// </summary>
    Automatic,

    /// <summary>
    ///     Every page is laid out by geometry, even when the document is tagged.
    /// </summary>
    Geometry,
}
