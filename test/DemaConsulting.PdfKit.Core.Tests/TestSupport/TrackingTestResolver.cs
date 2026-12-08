using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     An in-memory <see cref="IPdfObjectResolver"/> test double that sees the objects of a
///     <see cref="ChangeTracker"/> in front of a <see cref="TestObjectResolver"/> table, the way a document sees its
///     added and replaced objects in front of its file.
/// </summary>
/// <remarks>
///     Unit tests of the page editing and import units use it in place of a real document, so that the objects
///     those units add through the tracker resolve at once. Not thread-safe; each test creates its own instance.
/// </remarks>
internal sealed class TrackingTestResolver : IPdfObjectResolver
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="TrackingTestResolver"/> class.
    /// </summary>
    /// <param name="nextNumber">The first object number the tracker allocates.</param>
    public TrackingTestResolver(int nextNumber = 1000)
    {
        Tracker = new ChangeTracker(nextNumber);
    }

    /// <summary>
    ///     Gets the table of the objects that exist before the test acts, like the objects of a file.
    /// </summary>
    public TestObjectResolver Objects { get; } = new();

    /// <summary>
    ///     Gets the tracker of the objects added during the test.
    /// </summary>
    public ChangeTracker Tracker { get; }

    /// <summary>
    ///     Adds an indirect object to the table.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="value">The object.</param>
    /// <returns>A reference to the added object (generation 0).</returns>
    public PdfReference Add(int number, PdfObject value) => Objects.Add(number, value);

    /// <inheritdoc />
    public PdfObject GetObject(PdfObjectId id) =>
        Tracker.TryGet(id, out var value) ? value : Objects.GetObject(id);

    /// <inheritdoc />
    public PdfObject Resolve(PdfObject? value)
    {
        // Follow a short chain of references; the tests never build long chains
        var current = value ?? PdfNull.Instance;
        var steps = 0;
        while (current is PdfReference reference)
        {
            if (++steps > 64)
            {
                throw new PdfFormatException("Reference cycle in the test objects.");
            }

            current = GetObject(reference.Id);
        }

        return current;
    }
}
