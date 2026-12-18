namespace DemaConsulting.PdfKit;

/// <summary>
///     How a viewer lays out the pages when the document is opened, as the catalog's <c>/PageLayout</c> entry records it
///     (ISO 32000-2 §7.7.2).
/// </summary>
/// <remarks>
///     <see cref="PdfDocument.PageLayout"/> is never absent: a document without the entry reads as
///     <see cref="SinglePage"/>, the default the specification gives.
/// </remarks>
public enum PdfPageLayout
{
    /// <summary>One page at a time (<c>/SinglePage</c>); the default.</summary>
    SinglePage,

    /// <summary>The pages in one continuously scrolling column (<c>/OneColumn</c>).</summary>
    OneColumn,

    /// <summary>The pages in two continuously scrolling columns, odd-numbered pages on the left (<c>/TwoColumnLeft</c>).</summary>
    TwoColumnLeft,

    /// <summary>The pages in two continuously scrolling columns, odd-numbered pages on the right (<c>/TwoColumnRight</c>).</summary>
    TwoColumnRight,

    /// <summary>Two pages at a time, odd-numbered pages on the left (<c>/TwoPageLeft</c>, PDF 1.5).</summary>
    TwoPageLeft,

    /// <summary>Two pages at a time, odd-numbered pages on the right (<c>/TwoPageRight</c>, PDF 1.5).</summary>
    TwoPageRight,
}
