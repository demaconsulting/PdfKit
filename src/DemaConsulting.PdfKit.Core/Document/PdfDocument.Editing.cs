using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The editing members of <see cref="PdfDocument"/>: adding and replacing indirect objects.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     Adds a new indirect object to the document.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The object receives the next free object number, past every number the original file uses, and
    ///         generation 0, so it never collides with an object of an earlier revision. Store the returned
    ///         reference in the document (for example in a dictionary entry) to make the object part of it: a full
    ///         save writes only objects reachable from the catalog and the document information, while an
    ///         incremental save writes every added object.
    ///     </para>
    ///     <para>
    ///         Streams must be indirect objects: create one with <see cref="PdfStream.Create"/>, add it here, and
    ///         refer to it, because a stream written as a direct value cannot be saved.
    ///     </para>
    /// </remarks>
    /// <param name="value">The object; must not be null.</param>
    /// <returns>A reference to the new object.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when every object number is in use.</exception>
    public PdfReference AddObject(PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ThrowIfDisposed();
        return _tracker.Add(value);
    }

    /// <summary>
    ///     Defines or replaces the indirect object with a given identity.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The new value takes the place of the object with the same number, whatever its generation, for
    ///         <see cref="GetObject"/> and for every save; references with another generation then resolve to the
    ///         null object. Use it to replace a stream (stream data is immutable), to give a new object a chosen
    ///         identity, or as an explicit way to have an object written by an incremental save. Setting
    ///         <see cref="PdfNull.Instance"/> effectively deletes the object.
    ///     </para>
    ///     <para>
    ///         Edits made in place to a loaded object need no call: they are found when the document is saved. The
    ///         page list and document information are built again on their next access, so that they reflect the
    ///         replacement.
    ///     </para>
    /// </remarks>
    /// <param name="id">The identity; its object number must be at least 1 and below <see cref="int.MaxValue"/>.</param>
    /// <param name="value">The object; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the object number is 0 or <see cref="int.MaxValue"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void SetObject(PdfObjectId id, PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ThrowIfDisposed();
        _tracker.Set(id, value);

        // The replaced object may be part of the page tree or the information dictionary
        _pages = null;
        _info = null;
    }
}
