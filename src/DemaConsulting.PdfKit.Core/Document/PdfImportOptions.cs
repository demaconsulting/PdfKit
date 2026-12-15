namespace DemaConsulting.PdfKit;

/// <summary>
///     The choices that control which document-level features travel with pages imported from another document.
/// </summary>
/// <remarks>
///     <para>
///         The pages themselves, and everything they draw, are always copied (see
///         <see cref="PdfDocument.ImportPages(PdfDocument, IEnumerable{int}, PdfImportOptions?)"/>). These options
///         decide what else of the source is carried to the target for those pages: the outline items that lead to
///         them, the form fields whose widgets are on them, the logical structure of their tagged content, and the
///         document information. The defaults import outlines, form fields, and structure, and leave the target's own
///         document information alone.
///     </para>
///     <para>
///         An immutable record, safe to share between threads; use <see langword="with"/> to change a copy.
///     </para>
/// </remarks>
/// <example>
///     Merge documents so that the outline, form fields, and tagged structure of the imported pages come along (the
///     default), group a source's bookmarks and structure under one new item, and remove a page again:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var target = PdfDocument.Open("cover.pdf");
///     using var chapter = PdfDocument.Open("chapter1.pdf");
///
///     // Append every page. Without options the outline items, form fields, and structure of those pages are imported
///     // (not the document information); here the bookmarks and the structure are grouped under one new item each
///     target.AppendDocument(chapter, new PdfImportOptions
///     {
///         OutlineTitle = "Chapter 1",
///         StructureWrapper = PdfStandardStructureType.Part,
///     });
///
///     // Import chosen pages (zero-based, in the order given) before the last page, with the defaults
///     var inserted = target.ImportPages(chapter, [2, 0], new PdfImportOptions { InsertIndex = target.PageCount - 1 });
///     Console.WriteLine($"Inserted {inserted.Count} pages; the target now has {target.PageCount}");
///
///     // Import only the page content: no bookmarks, form fields, or structure
///     target.AppendDocument(chapter, new PdfImportOptions { ImportOutlines = false, ImportFormFields = false, ImportStructure = false });
///
///     // Remove a page: its bookmarks, form-field widgets, and structure content leave with it
///     target.RemovePage(1);
///
///     target.Save("merged.pdf");
///     </code>
/// </example>
public sealed record PdfImportOptions
{
    /// <summary>
    ///     The position the imported pages are inserted at.
    /// </summary>
    private int? _insertIndex;

    /// <summary>
    ///     The structure type of the wrapper element.
    /// </summary>
    private PdfStandardStructureType? _structureWrapper;

    /// <summary>
    ///     Gets the options with every default value, which is what an import without options uses.
    /// </summary>
    public static PdfImportOptions Default { get; } = new();

    /// <summary>
    ///     Gets the position of the first imported page in the target, from 0 to the targets page count, or
    ///     <see langword="null"/> (the default) to add the pages at the end.
    /// </summary>
    /// <remarks>
    ///     <see cref="PdfDocument.AppendDocument"/> always appends and ignores this value. A value beyond the page
    ///     count of the target makes the import throw <see cref="ArgumentOutOfRangeException"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a negative value.</exception>
    public int? InsertIndex
    {
        get => _insertIndex;
        init => _insertIndex = value is < 0 ? throw new ArgumentOutOfRangeException(nameof(value), value, "The insert index must not be negative.") : value;
    }

    /// <summary>
    ///     Gets a value indicating whether the outline (bookmark) items of the source that lead to imported pages are
    ///     appended to the target's outline; <see langword="true"/> by default.
    /// </summary>
    /// <remarks>
    ///     An item whose destination (a <c>/Dest</c>, a GoTo action, or a named destination of the source) is an
    ///     imported page is kept, with a destination written explicitly for the copy of the page. An item whose
    ///     destination is a page that was not imported is dropped, unless it has kept descendants: then it stays as a
    ///     plain item without a destination, so that the kept items keep their place in the hierarchy. An item with no
    ///     page destination of its own (no destination, or an action that is not GoTo) is kept as it is.
    /// </remarks>
    public bool ImportOutlines { get; init; } = true;

    /// <summary>
    ///     Gets the title of one new outline item that holds the imported items of a source, or <see langword="null"/>
    ///     (the default) to append the items directly under the target's outline root.
    /// </summary>
    /// <remarks>
    ///     The item is created only when at least one item is imported. Applies only when
    ///     <see cref="ImportOutlines"/> is set.
    /// </remarks>
    public string? OutlineTitle { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the form fields whose widgets are on imported pages are added to the
    ///     target's form; <see langword="true"/> by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The fields come with the parent fields that name them. A field whose name (the partial name of its
    ///         top-level field) is already used in the target's form is renamed by appending <c>_2</c>, <c>_3</c>, and
    ///         so on, so that no fully qualified name is shared; the widgets keep working. Fields that the source
    ///         shares between imports (a field whose widgets are imported by separate calls) are different fields in
    ///         the target.
    ///     </para>
    ///     <para>
    ///         The default resources (<c>/DR</c>) of the source's form are merged into the target's (an entry the target
    ///         already has wins), a field without its own default appearance (<c>/DA</c>) or quadding (<c>/Q</c>) takes
    ///         the source form's when it differs from the target's, and <c>/NeedAppearances</c> is set when the source
    ///         sets it. A signature field is imported empty, because a signature cannot survive a merge: its value
    ///         (<c>/V</c>) and appearance are dropped, so the target never claims a valid signature. Calculation order,
    ///         JavaScript that names other fields, and XFA data are not carried.
    ///     </para>
    ///     <para>
    ///         Widget annotations on imported pages are always copied with their pages; with this option off they stay
    ///         on the page but belong to no field of the target.
    ///     </para>
    /// </remarks>
    public bool ImportFormFields { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether the logical structure of the source's tagged content on imported pages is
    ///     added to the target's structure tree; <see langword="true"/> by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Structure elements that refer to content of imported pages (marked-content references and annotations)
    ///         are copied, in their logical order, as kids of the target's structure tree root (created when the target
    ///         has none, which also marks the target as tagged) or of <see cref="StructureWrapper"/>. Subtrees that
    ///         refer only to pages that were not imported are left out, and so are elements left without content.
    ///         The pages and annotations get new parent tree keys.
    ///     </para>
    ///     <para>
    ///         The role maps are merged: an entry the target lacks is added; when the source maps a custom type
    ///         differently from the target, the imported elements of that type are given the standard type the source
    ///         resolves it to (the target's map wins). Class maps are merged by class name: an imported class whose
    ///         name the target already defines is renamed by appending <c>_2</c>, <c>_3</c>, and so on. Element
    ///         identifiers (<c>/ID</c>) and element references (<c>/Ref</c>) are not carried. Marked content inside
    ///         form XObjects is not carried; a page imported more than once is tagged only in its first copy.
    ///     </para>
    /// </remarks>
    public bool ImportStructure { get; init; } = true;

    /// <summary>
    ///     Gets the structure type of one new element that holds the imported structure of a source, for example
    ///     <see cref="PdfStandardStructureType.Part"/> or <see cref="PdfStandardStructureType.Document"/>, or
    ///     <see langword="null"/> (the default) to add the imported elements directly under the structure tree root.
    /// </summary>
    /// <remarks>
    ///     The element is created only when at least one element is imported. Applies only when
    ///     <see cref="ImportStructure"/> is set.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value that is not defined.</exception>
    public PdfStandardStructureType? StructureWrapper
    {
        get => _structureWrapper;
        init => _structureWrapper = value is { } wrapper && !Enum.IsDefined(wrapper)
            ? throw new ArgumentOutOfRangeException(nameof(value), value, "The structure type is not defined.")
            : value;
    }

    /// <summary>
    ///     Gets a value indicating whether the target takes the document information (and the XMP metadata) of the
    ///     source when the target has none; <see langword="false"/> by default, so that the target keeps its own.
    /// </summary>
    /// <remarks>
    ///     A target has no document information when it has none of the title, author, subject, and keywords (a new
    ///     document has only a producer and dates); it then takes the source's title, author, subject, keywords, creator, and creation date, and
    ///     the XMP packet when it has none. The first source imported into a new
    ///     document supplies them and later sources do not change them.
    /// </remarks>
    public bool CopyDocumentInfo { get; init; }
}
