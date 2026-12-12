namespace DemaConsulting.PdfKit;

/// <summary>
///     Options for opening a document with the <c>Open</c> overloads that take them.
/// </summary>
/// <remarks>
///     <para>
///         The options only add work that the plain <c>Open</c> overloads leave to the caller. They never change which
///         files open or how objects are read, so a document opened with options is the same document, and a caller
///         can still call <see cref="PdfDocument.ValidatePages"/> later instead of setting
///         <see cref="ValidatePages"/>.
///     </para>
///     <para>
///         The type is an immutable record; later versions add members with defaults that keep the earlier behavior.
///     </para>
/// </remarks>
/// <example>
///     Open a file and read every document-level problem at once:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("scan.pdf", password: null, new PdfOpenOptions { ValidatePages = true });
///     foreach (var issue in document.Issues)
///     {
///         Console.WriteLine($"{issue.Kind}: {issue.Message}");
///     }
///     </code>
/// </example>
public sealed record PdfOpenOptions
{
    /// <summary>
    ///     Gets a value indicating whether to build the page list and check the <c>/Contents</c> of every page right
    ///     after opening, as <see cref="PdfDocument.ValidatePages"/> does, so that <see cref="PdfDocument.Issues"/>
    ///     is complete as soon as the document is opened. The default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    ///     Validation visits every page object and its content entries (not the content data), so it costs time
    ///     proportional to the page count; it never throws for damage.
    /// </remarks>
    public bool ValidatePages { get; init; }

    /// <summary>
    ///     Gets a value indicating whether opening a <see cref="MemoryStream"/> reads its buffer in place instead of
    ///     copying it. The default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    ///     Only the <c>Open</c> overload that takes a <see cref="Stream"/> uses this option; the other overloads
    ///     already read their data without a further copy. With <see langword="true"/> the caller must not modify
    ///     the stream's buffer for as long as the document is in use (see
    ///     <see cref="PdfDocument.Open(Stream, string?, PdfOpenOptions)"/>).
    /// </remarks>
    public bool ShareMemoryStreamBuffer { get; init; }
}
