using System.Diagnostics.CodeAnalysis;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The places in a document where an embedded file was found.
/// </summary>
/// <remarks>
///     A flags enumeration, because one file specification can be reached in several places: a file in the
///     document's embedded-files name tree that is also listed in the catalog's associated files (<c>/AF</c>) array has
///     both <see cref="NameTree"/> and <see cref="Associated"/>. Later versions may add members.
/// </remarks>
[Flags]
[SuppressMessage("Major Code Smell", "S2342:Enumeration types should comply with a naming convention",
    Justification = "A published public type name; renaming it to the plural would be a breaking API change.")]
public enum PdfEmbeddedFileSource
{
    /// <summary>
    ///     No place; never the value of a listed file.
    /// </summary>
    None = 0,

    /// <summary>
    ///     The embedded-files name tree of the catalog (<c>/Names /EmbeddedFiles</c>): the attachments of the document
    ///     itself, as a PDF reader lists them.
    /// </summary>
    NameTree = 1,

    /// <summary>
    ///     The file specification of a file attachment annotation: a file attached at a place on a page.
    /// </summary>
    Annotation = 2,

    /// <summary>
    ///     The associated files (<c>/AF</c>) of the catalog or of a page: files that relate to the document or the page
    ///     (the source data of a hybrid invoice, for example), each with a relationship.
    /// </summary>
    Associated = 4,
}
