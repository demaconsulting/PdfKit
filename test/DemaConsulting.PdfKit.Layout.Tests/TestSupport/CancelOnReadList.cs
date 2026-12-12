using System.Collections;

namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     A read-only list that cancels a <see cref="CancellationTokenSource"/> when its N-th element is read, so that a
///     test can cancel an analysis in the middle of its work, deterministically and without any timing.
/// </summary>
/// <remarks>
///     <para>
///         The list wraps another list and counts every element read, through the indexer or the enumerator. The unit
///         under test reads its input as part of its work, so the cancellation happens while the unit runs, at a point
///         the test chooses by the number of reads; the unit then has to notice the cancelled token at its next check.
///         <see cref="Reads"/> tells how many elements were read, which proves that a bulk loop stopped early instead
///         of running to its end.
///     </para>
///     <para>
///         Not thread-safe; for use in one test.
///     </para>
/// </remarks>
/// <typeparam name="T">The type of the elements.</typeparam>
/// <param name="inner">The wrapped list.</param>
/// <param name="source">The source cancelled at the given read.</param>
/// <param name="cancelAtRead">The one-based number of the read at which the source is cancelled.</param>
internal sealed class CancelOnReadList<T>(IReadOnlyList<T> inner, CancellationTokenSource source, int cancelAtRead) : IReadOnlyList<T>
{
    /// <summary>
    ///     The number of elements read so far.
    /// </summary>
    private int _reads;

    /// <summary>
    ///     Gets the number of elements read so far, through the indexer and the enumerator together.
    /// </summary>
    public int Reads => _reads;

    /// <summary>
    ///     Gets the number of elements of the wrapped list.
    /// </summary>
    public int Count => inner.Count;

    /// <summary>
    ///     Gets an element, counting the read.
    /// </summary>
    /// <param name="index">The index of the element.</param>
    /// <returns>The element.</returns>
    public T this[int index]
    {
        get
        {
            Read();
            return inner[index];
        }
    }

    /// <summary>
    ///     Enumerates the elements, counting every read.
    /// </summary>
    /// <returns>The enumerator.</returns>
    public IEnumerator<T> GetEnumerator()
    {
        for (var index = 0; index < inner.Count; index++)
        {
            Read();
            yield return inner[index];
        }
    }

    /// <summary>
    ///     Enumerates the elements, counting every read.
    /// </summary>
    /// <returns>The enumerator.</returns>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    ///     Counts a read and cancels the source at the chosen one.
    /// </summary>
    private void Read()
    {
        if (++_reads == cancelAtRead)
        {
            source.Cancel();
        }
    }
}
