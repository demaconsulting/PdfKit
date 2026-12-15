namespace DemaConsulting.PdfKit;

/// <summary>
///     The result of a tolerant read: the value that could be read, and the issues found while reading it.
/// </summary>
/// <remarks>
///     <para>
///         The <c>Read*</c> methods of <see cref="PdfPage"/> and <see cref="PdfAnnotation"/>
///         (<see cref="PdfPage.ReadAnnotations"/>, <see cref="PdfPage.ReadContentStreams"/>,
///         <see cref="PdfPage.ReadContentOperations"/>, <see cref="PdfAnnotation.ReadAppearance"/>) never throw for
///         damaged data: they return what could be read and record what was skipped or tolerated. A caller that does
///         not care about the defects uses the corresponding <c>Get*</c> method, which returns the value alone.
///         PdfKit has no <see langword="out"/> parameters for issues: a result carries them.
///     </para>
///     <para>
///         The result is immutable and thread-safe when the value is. <see cref="Issues"/> is a snapshot that never
///         grows, never null, and empty when the read found no defect.
///     </para>
/// </remarks>
/// <typeparam name="TValue">The type of the value that was read.</typeparam>
/// <typeparam name="TIssue">The type of issue the read reports.</typeparam>
/// <param name="Value">The value that could be read; the empty value of its type when nothing could.</param>
/// <param name="Issues">The issues found while reading, in the order they were found; never null.</param>
public sealed record PdfReadResult<TValue, TIssue>(TValue Value, IReadOnlyList<TIssue> Issues)
    where TIssue : IPdfIssue;
