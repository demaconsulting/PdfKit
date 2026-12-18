namespace DemaConsulting.PdfKit;

/// <summary>
///     The linearization ("fast web view") parameters of a document, and whether the linearization still holds:
///     the result of <see cref="PdfDocument.Linearization"/>.
/// </summary>
/// <remarks>
///     <para>
///         A linearized file is organized so that a viewer can show its first page while the rest of the file is still
///         downloading (ISO 32000-2 Annex F). It starts with a linearization parameter dictionary, the first indirect
///         object of the file, and has two cross-reference sections: one near the start for the first page and one at
///         the end for everything else. The dictionary records, among others, the length of the file
///         (<see cref="FileLength"/>), the first page (<see cref="FirstPageObjectNumber"/>), and the page count
///         (<see cref="PageCount"/>) as the producer wrote them.
///     </para>
///     <para>
///         <strong>Detection.</strong> A document is linearized when the first indirect object after the
///         <c>%PDF-</c> header line (comments and white space are skipped, and bytes before the header are tolerated, as
///         everywhere else in the library) is a dictionary with a numeric <c>/Linearized</c> entry and integer
///         <c>/L</c>, <c>/O</c>, and <c>/N</c> entries. A <c>/Linearized</c> entry in any other object does not count,
///         and a first object that lacks a usable <c>/L</c>, <c>/O</c>, or <c>/N</c> is read as not linearized, because
///         such a file cannot give fast web view. <see cref="PdfDocument.Linearization"/> is null for such a document
///         and for a document created with <see cref="PdfDocument.Create"/>. The dictionary holds no strings, so it is
///         read from the file data directly and the result does not depend on encryption.
///     </para>
///     <para>
///         <strong>Validity.</strong> A linearization stops being true when the file changes, so <see cref="IsValid"/>
///         is the structural test the library can make, and it is true only when all of these hold: the document was
///         not repaired, <see cref="HasMatchingFileLength"/> is true (<see cref="FileLength"/> equals the length of
///         the whole file as opened, so even one trailing byte added by a transfer breaks it, as it does in viewers),
///         the file has exactly two cross-reference sections (<see cref="HasLaterRevisions"/> is false, which means no
///         incremental update follows the linearized revision), and the newest section, the one for the first page,
///         starts before the oldest one in the file. It does not verify the hint tables or the offsets
///         <c>/E</c> and <c>/T</c>, and it does not check the page count against the page tree, so a producer that wrote
///         wrong hints is not detected. Use the properties to report why a document is not valid.
///     </para>
///     <para>
///         <strong>Saving.</strong> The library never writes a linearized file. An incremental save of a linearized
///         document appends a third cross-reference section and changes the length, so the saved file reads as not valid
///         (<see cref="HasLaterRevisions"/> true, <see cref="HasMatchingFileLength"/> false). A full save rewrites the
///         file without a linearization dictionary, so the saved file reads as not linearized. The values describe the
///         file as it was opened and do not change when the document is edited in memory. Instances are immutable and
///         thread-safe, and are created only by the library.
///     </para>
/// </remarks>
/// <example>
///     <code language="csharp">
///     using var document = PdfDocument.Open(stream);
///     var isFastWebView = document.Linearization is { IsValid: true };
///
///     if (document.Linearization is { IsValid: false } stale)
///     {
///         Console.WriteLine(stale.HasLaterRevisions ? "updated after linearization" : "length changed");
///     }
///     </code>
/// </example>
public sealed partial record PdfLinearization
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLinearization"/> class.
    /// </summary>
    internal PdfLinearization()
    {
    }

    /// <summary>
    ///     Gets the linearization version, the value of the <c>/Linearized</c> entry: 1.0 for every file the
    ///     specifications describe.
    /// </summary>
    public double Version { get; internal init; }

    /// <summary>
    ///     Gets the length of the whole file in bytes as the producer recorded it (<c>/L</c>).
    /// </summary>
    public long FileLength { get; internal init; }

    /// <summary>
    ///     Gets the object number of the first page's page object (<c>/O</c>).
    /// </summary>
    public int FirstPageObjectNumber { get; internal init; }

    /// <summary>
    ///     Gets the zero-based index of the page that is shown first (<c>/P</c>, the "page number of the first page" of
    ///     the specification); 0 when the entry is absent or unusable.
    /// </summary>
    public int FirstPageIndex { get; internal init; }

    /// <summary>
    ///     Gets the number of pages as the producer recorded it (<c>/N</c>).
    /// </summary>
    public int PageCount { get; internal init; }

    /// <summary>
    ///     Gets whether the primary hint stream is recorded (<c>/H</c> is an array of two or four integers).
    /// </summary>
    /// <remarks>
    ///     The hint stream itself is not read or checked.
    /// </remarks>
    public bool HasHintStream { get; internal init; }

    /// <summary>
    ///     Gets whether <see cref="FileLength"/> equals the length of the whole file as it was opened.
    /// </summary>
    public bool HasMatchingFileLength { get; internal init; }

    /// <summary>
    ///     Gets whether the file has more than the two cross-reference sections of a linearized file, which means an
    ///     incremental update was appended after the linearized revision.
    /// </summary>
    public bool HasLaterRevisions { get; internal init; }

    /// <summary>
    ///     Gets whether the linearization still holds, by the structural test described in the remarks of the type:
    ///     the document was not repaired, the file length matches, the file has exactly the two cross-reference sections
    ///     of a linearized file in the order of a linearized file.
    /// </summary>
    public bool IsValid { get; internal init; }
}
