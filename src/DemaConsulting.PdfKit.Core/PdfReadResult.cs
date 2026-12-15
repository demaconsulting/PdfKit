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
public sealed record PdfReadResult<TValue, TIssue>
    where TIssue : IPdfIssue
{
    /// <summary>
    ///     The shared snapshot of a read that found no defect.
    /// </summary>
    private static readonly IReadOnlyList<TIssue> NoIssues = Array.AsReadOnly(Array.Empty<TIssue>());

    /// <summary>
    ///     The issues, copied when the result is created.
    /// </summary>
    private readonly IReadOnlyList<TIssue> _issues;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfReadResult{TValue, TIssue}"/> class.
    /// </summary>
    /// <param name="value">The value that could be read; the empty value of its type when nothing could.</param>
    /// <param name="issues">
    ///     The issues found while reading, in the order they were found. They are copied, so later changes to the
    ///     caller's list do not affect the result; null is treated as no issues.
    /// </param>
    public PdfReadResult(TValue value, IReadOnlyList<TIssue> issues)
    {
        Value = value;
        _issues = Snapshot(issues);
    }

    /// <summary>
    ///     Gets the value that could be read; the empty value of its type when nothing could.
    /// </summary>
    public TValue Value { get; init; }

    /// <summary>
    ///     Gets the issues found while reading, in the order they were found: an immutable snapshot, never null.
    /// </summary>
    public IReadOnlyList<TIssue> Issues
    {
        get => _issues;
        init => _issues = Snapshot(value);
    }

    /// <summary>
    ///     Deconstructs the result into its value and issues.
    /// </summary>
    /// <param name="value">The value that could be read.</param>
    /// <param name="issues">The issues found while reading.</param>
    public void Deconstruct(out TValue value, out IReadOnlyList<TIssue> issues)
    {
        value = Value;
        issues = _issues;
    }

    /// <summary>
    ///     Copies an issue list so that the caller cannot change it afterwards.
    /// </summary>
    /// <param name="issues">The issues, or null.</param>
    /// <returns>A read-only copy; the shared empty list when there are no issues.</returns>
    private static IReadOnlyList<TIssue> Snapshot(IReadOnlyList<TIssue>? issues) =>
        issues is null || issues.Count == 0 ? NoIssues : Array.AsReadOnly(issues.ToArray());
}
