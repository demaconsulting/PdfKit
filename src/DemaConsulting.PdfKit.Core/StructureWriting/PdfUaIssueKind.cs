namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of problems reported by <see cref="PdfUaIssue"/>.
/// </summary>
public enum PdfUaIssueKind
{
    /// <summary>The document has no structure tree or is not marked as tagged (<c>/MarkInfo</c> <c>/Marked true</c>).</summary>
    NotTagged,

    /// <summary>Text or images of a page are neither part of the structure tree nor marked as artifacts.</summary>
    UntaggedContent,

    /// <summary>A figure or formula element has neither an alternate description nor replacement text.</summary>
    MissingAlternateDescription,

    /// <summary>The catalog has no <c>/Lang</c> entry (the natural language of the document).</summary>
    MissingLanguage,

    /// <summary>The document has neither a title in its XMP metadata nor in its information dictionary.</summary>
    MissingTitle,

    /// <summary>The viewer preferences do not ask readers to display the title (<c>/DisplayDocTitle true</c>).</summary>
    DisplayTitleNotSet,

    /// <summary>The XMP metadata does not identify the document as PDF/UA (<c>pdfuaid:part</c>).</summary>
    MissingPdfUaIdentification,

    /// <summary>A table cell is not a child of a table row, or a table row is not in a table or table section.</summary>
    TableStructure,

    /// <summary>An annotation (such as a link) is not referenced by the structure tree.</summary>
    UnreferencedAnnotation,

    /// <summary>A page with annotations does not follow structure for its tab order (<c>/Tabs /S</c>).</summary>
    TabOrderNotStructure,

    /// <summary>The structure tree could not be read completely or is marked as unreliable (<c>/Suspects</c>).</summary>
    UnreliableStructure,
}
