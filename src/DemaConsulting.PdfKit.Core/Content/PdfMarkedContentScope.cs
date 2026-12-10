namespace DemaConsulting.PdfKit;

/// <summary>
///     A marked-content sequence opened by <see cref="PdfContentBuilder.Tag"/> or <see cref="PdfContentBuilder.Artifact"/>;
///     disposing it ends the sequence, so it is used in a <see langword="using"/> statement around the drawing it tags.
/// </summary>
/// <remarks>
///     Disposing more than once does nothing. A scope that is disposed after its builder finished does nothing too;
///     <see cref="PdfContentBuilder.Finish"/> itself refuses sequences still open. Scopes must be disposed in the reverse
///     order they were begun. Not thread-safe, like the builder.
/// </remarks>
public sealed class PdfMarkedContentScope : IDisposable
{
    /// <summary>
    ///     The builder whose sequence the scope ends.
    /// </summary>
    private readonly PdfContentBuilder _builder;

    /// <summary>
    ///     The number of open sequences right after the scope's own was begun.
    /// </summary>
    private readonly int _depth;

    /// <summary>
    ///     A value indicating whether the scope has been disposed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfMarkedContentScope"/> class.
    /// </summary>
    /// <param name="builder">The builder.</param>
    /// <param name="depth">The number of open marked-content sequences after the scope's was begun.</param>
    internal PdfMarkedContentScope(PdfContentBuilder builder, int depth)
    {
        _builder = builder;
        _depth = depth;
    }

    /// <summary>
    ///     Ends the marked-content sequence (<c>EMC</c>).
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the sequence is not the innermost open one, or the builder is in a path or text object that does
    ///     not allow <c>EMC</c>; the scope then stays open, so that disposing it again after the cause is removed ends it.
    /// </exception>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _builder.EndScope(_depth);
        _disposed = true;
    }
}
