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

    /// <summary>A list holds elements other than lists, list items, and captions, or a list item holds elements other than labels and bodies.</summary>
    ListStructure,

    /// <summary>The headings do not start at <c>H1</c>, skip a level in a descending sequence, or mix plain <c>H</c> with <c>H1</c> to <c>H6</c>.</summary>
    HeadingStructure,

    /// <summary>The text of a page uses a font whose font program is not embedded, such as one of the standard fonts.</summary>
    FontNotEmbedded,

    /// <summary>The text of a page shows the <c>.notdef</c> glyph of a font, which a font does when it lacks a character.</summary>
    NotdefGlyph,

    /// <summary>A visible annotation, such as a link, has no description (<c>/Contents</c>) and its structure element has no alternate description.</summary>
    MissingAnnotationDescription,
}
