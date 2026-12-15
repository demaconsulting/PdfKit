using System.Globalization;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Where an event of content interpretation comes from: the content being run and the index of the operation in
///     it.
/// </summary>
/// <remarks>
///     <para>
///         The location lets a caller go from what the interpreter reported (a glyph, a path, an image) back to the
///         operation that produced it, for example to remove or recolor it: for a page scope,
///         <see cref="OperationIndex"/> is an index into the list <see cref="PdfPage.GetContentOperations(long?)"/> returns,
///         so the operation can be edited and stored with
///         <see cref="PdfPage.SetContent(IEnumerable{PdfContentOperation})"/>. Inside a form or a Type 3 glyph the
///         index is into that stream's operations, and <see cref="Scope"/> says which operation drew the form.
///     </para>
///     <para>
///         An immutable value, safe to keep. The default value has no scope and index 0; the interpreter never reports
///         it.
///     </para>
/// </remarks>
/// <param name="Scope">The content being run.</param>
/// <param name="OperationIndex">
///     The zero-based index of the operation in the scope's operations, or -1 for events that belong to the scope as
///     a whole (its beginning and end, and issues found before its first operation).
/// </param>
public readonly record struct PdfContentLocation(PdfContentScope Scope, int OperationIndex)
{
    /// <summary>
    ///     Gets the operation indexes from the root content down to this operation.
    /// </summary>
    /// <remarks>
    ///     The scope's path (<see cref="PdfContentScope.GetPath"/>) followed by <see cref="OperationIndex"/>: [12, 3]
    ///     is operation 3 of the form drawn by operation 12 of the page. A location with index -1 gives the scope's
    ///     path alone.
    /// </remarks>
    /// <returns>A new array of indexes.</returns>
    public int[] GetPath()
    {
        var scopePath = Scope?.GetPath() ?? [];
        return OperationIndex < 0 ? scopePath : [.. scopePath, OperationIndex];
    }

    /// <summary>
    ///     Describes the location, for diagnostics.
    /// </summary>
    /// <returns>The scope chain and the operation index, for example <c>Page > Form /Fm1 @12 #3</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Scope} #{OperationIndex}");
}
