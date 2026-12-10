namespace DemaConsulting.PdfKit;

/// <summary>
///     The standard structure types of PDF 1.7 (ISO 32000-1 §14.8.4): the roles a structure element can have.
/// </summary>
/// <remarks>
///     Each member is named exactly like its structure type, so the type written to the file is the member name. The
///     PDF 2.0 types and namespaces (ISO 32000-2 §14.8.6) are not covered; a type of your own is mapped to one of
///     these through the role map (see <see cref="PdfStructureBuilder.BeginElement(string, PdfStandardStructureType, PdfStructureElementBuilder?)"/>).
/// </remarks>
public enum PdfStandardStructureType
{
    /// <summary>A complete document or a part of one (<c>/Document</c>).</summary>
    Document,

    /// <summary>A large division of a document (<c>/Part</c>).</summary>
    Part,

    /// <summary>An article: a self-contained body of text (<c>/Art</c>).</summary>
    Art,

    /// <summary>A section: a container for related content, such as a chapter (<c>/Sect</c>).</summary>
    Sect,

    /// <summary>A generic block-level division (<c>/Div</c>).</summary>
    Div,

    /// <summary>A block quotation (<c>/BlockQuote</c>).</summary>
    BlockQuote,

    /// <summary>A caption of a figure, table, or other item (<c>/Caption</c>).</summary>
    Caption,

    /// <summary>A table of contents (<c>/TOC</c>).</summary>
    TOC,

    /// <summary>An item of a table of contents (<c>/TOCI</c>).</summary>
    TOCI,

    /// <summary>An index (<c>/Index</c>).</summary>
    Index,

    /// <summary>A grouping element with no semantics of its own (<c>/NonStruct</c>).</summary>
    NonStruct,

    /// <summary>A grouping element with a producer-defined meaning (<c>/Private</c>).</summary>
    Private,

    /// <summary>A paragraph (<c>/P</c>).</summary>
    P,

    /// <summary>A heading without a level (<c>/H</c>).</summary>
    H,

    /// <summary>A first-level heading (<c>/H1</c>).</summary>
    H1,

    /// <summary>A second-level heading (<c>/H2</c>).</summary>
    H2,

    /// <summary>A third-level heading (<c>/H3</c>).</summary>
    H3,

    /// <summary>A fourth-level heading (<c>/H4</c>).</summary>
    H4,

    /// <summary>A fifth-level heading (<c>/H5</c>).</summary>
    H5,

    /// <summary>A sixth-level heading (<c>/H6</c>).</summary>
    H6,

    /// <summary>A list (<c>/L</c>).</summary>
    L,

    /// <summary>A list item (<c>/LI</c>).</summary>
    LI,

    /// <summary>The label of a list item: a bullet or number (<c>/Lbl</c>).</summary>
    Lbl,

    /// <summary>The body of a list item (<c>/LBody</c>).</summary>
    LBody,

    /// <summary>A table (<c>/Table</c>).</summary>
    Table,

    /// <summary>A table row (<c>/TR</c>).</summary>
    TR,

    /// <summary>A table header cell (<c>/TH</c>).</summary>
    TH,

    /// <summary>A table data cell (<c>/TD</c>).</summary>
    TD,

    /// <summary>The header rows of a table (<c>/THead</c>).</summary>
    THead,

    /// <summary>The body rows of a table (<c>/TBody</c>).</summary>
    TBody,

    /// <summary>The footer rows of a table (<c>/TFoot</c>).</summary>
    TFoot,

    /// <summary>An inline span of content (<c>/Span</c>).</summary>
    Span,

    /// <summary>An inline quotation (<c>/Quote</c>).</summary>
    Quote,

    /// <summary>A note such as a footnote or endnote (<c>/Note</c>).</summary>
    Note,

    /// <summary>A reference to elsewhere in the document (<c>/Reference</c>).</summary>
    Reference,

    /// <summary>An entry of a bibliography (<c>/BibEntry</c>).</summary>
    BibEntry,

    /// <summary>Computer code (<c>/Code</c>).</summary>
    Code,

    /// <summary>A hyperlink (<c>/Link</c>).</summary>
    Link,

    /// <summary>The association of an annotation with content (<c>/Annot</c>).</summary>
    Annot,

    /// <summary>Ruby text: an annotation of base text, as used in East Asian text (<c>/Ruby</c>).</summary>
    Ruby,

    /// <summary>The base text of ruby text (<c>/RB</c>).</summary>
    RB,

    /// <summary>The annotation text of ruby text (<c>/RT</c>).</summary>
    RT,

    /// <summary>The punctuation around ruby annotation text (<c>/RP</c>).</summary>
    RP,

    /// <summary>Warichu text: smaller text set in two lines (<c>/Warichu</c>).</summary>
    Warichu,

    /// <summary>The text of a warichu (<c>/WT</c>).</summary>
    WT,

    /// <summary>The punctuation around a warichu (<c>/WP</c>).</summary>
    WP,

    /// <summary>A figure: graphics or an illustration (<c>/Figure</c>).</summary>
    Figure,

    /// <summary>A mathematical formula (<c>/Formula</c>).</summary>
    Formula,

    /// <summary>A form control, such as a widget annotation (<c>/Form</c>).</summary>
    Form,
}
