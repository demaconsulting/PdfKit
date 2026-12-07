using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     An in-memory <see cref="IPdfObjectResolver"/> test double backed by a table of indirect objects.
/// </summary>
/// <remarks>
///     Unit and subsystem tests of the object model use this double instead of a real document so they
///     exercise only the item under test. It follows reference chains with its own simple loop (bounded by
///     the table size), deliberately independent of the production chain-following code, so a defect there
///     cannot hide behind the double. Not thread-safe; each test creates its own instance.
/// </remarks>
internal sealed class TestObjectResolver : IPdfObjectResolver
{
    /// <summary>
    ///     The indirect objects, keyed by identity.
    /// </summary>
    private readonly Dictionary<PdfObjectId, PdfObject> _objects = [];

    /// <summary>
    ///     Gets the number of <see cref="GetObject"/> calls made, so tests can prove a lookup happened or not.
    /// </summary>
    public int GetObjectCalls { get; private set; }

    /// <summary>
    ///     Adds an indirect object to the table.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="value">The object.</param>
    /// <returns>A reference to the added object (generation 0).</returns>
    public PdfReference Add(int number, PdfObject value)
    {
        var id = new PdfObjectId(number, 0);
        _objects[id] = value;
        return new PdfReference(id);
    }

    /// <inheritdoc />
    public PdfObject GetObject(PdfObjectId id)
    {
        GetObjectCalls++;
        return _objects.TryGetValue(id, out var value) ? value : PdfNull.Instance;
    }

    /// <inheritdoc />
    public PdfObject Resolve(PdfObject? value)
    {
        // Follow at most as many references as the table holds; a longer chain must be a cycle
        var current = value ?? PdfNull.Instance;
        var steps = 0;
        while (current is PdfReference reference)
        {
            if (++steps > _objects.Count + 1)
            {
                throw new PdfFormatException("Reference cycle in the test object table.");
            }

            current = GetObject(reference.Id);
        }

        return current;
    }
}
