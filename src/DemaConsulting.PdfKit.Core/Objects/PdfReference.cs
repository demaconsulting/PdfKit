namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF indirect reference (<c>12 0 R</c>): a pointer to an indirect object by its identity.
/// </summary>
/// <remarks>
///     References are kept in the object model instead of being replaced by their targets, so the structure
///     of the file is preserved (which a writer needs) and objects are loaded only when followed. Follow a
///     reference with <see cref="IPdfObjectResolver.Resolve"/>. Two references are equal when they point to
///     the same identity. Instances are immutable and thread-safe.
/// </remarks>
public sealed class PdfReference : PdfObject, IEquatable<PdfReference>
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfReference"/> class.
    /// </summary>
    /// <param name="id">The identity of the referenced object.</param>
    public PdfReference(PdfObjectId id)
    {
        Id = id;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfReference"/> class from an object number and a
    ///     generation number.
    /// </summary>
    /// <param name="number">The object number; must not be negative.</param>
    /// <param name="generation">The generation number; must be between 0 and 65535.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when either number is out of range.</exception>
    public PdfReference(int number, int generation)
        : this(new PdfObjectId(number, generation))
    {
    }

    /// <summary>
    ///     Gets the identity of the referenced object.
    /// </summary>
    public PdfObjectId Id { get; }

    /// <summary>
    ///     Determines whether two references are equal.
    /// </summary>
    /// <param name="left">The first reference; may be <see langword="null"/>.</param>
    /// <param name="right">The second reference; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when both are null or both point to the same identity.</returns>
    public static bool operator ==(PdfReference? left, PdfReference? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>
    ///     Determines whether two references differ.
    /// </summary>
    /// <param name="left">The first reference; may be <see langword="null"/>.</param>
    /// <param name="right">The second reference; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the references are not equal.</returns>
    public static bool operator !=(PdfReference? left, PdfReference? right) => !(left == right);

    /// <summary>
    ///     Determines whether this reference points to the same identity as another.
    /// </summary>
    /// <param name="other">The other reference; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when <paramref name="other"/> has the same <see cref="Id"/>.</returns>
    public bool Equals(PdfReference? other) => other is not null && Id == other.Id;

    /// <summary>
    ///     Determines whether an object is a reference to the same object number and generation as this one.
    /// </summary>
    /// <param name="obj">The object to compare with; may be <see langword="null"/>.</param>
    /// <returns>
    ///     <see langword="true"/> when <paramref name="obj"/> is a <see cref="PdfReference"/> with an equal identifier.
    /// </returns>
    public override bool Equals(object? obj) => obj is PdfReference other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => Id.GetHashCode();

    /// <summary>
    ///     Returns the reference in PDF syntax, for diagnostics.
    /// </summary>
    /// <returns>The reference, for example <c>12 0 R</c>.</returns>
    public override string ToString() => $"{Id} R";

    /// <summary>
    ///     Follows a chain of references through a resolver until a non-reference object is reached.
    /// </summary>
    /// <remarks>
    ///     This is the shared implementation of <see cref="IPdfObjectResolver.Resolve"/>, so every resolver
    ///     detects cycles the same way. A visited set bounds the walk: each identity can be visited once, so
    ///     the loop ends after at most as many steps as the file has objects, and a cycle such as
    ///     <c>1 0 obj 2 0 R</c> and <c>2 0 obj 1 0 R</c> is reported instead of hanging. The method has no side
    ///     effects of its own; it is as thread-safe as the resolver it calls.
    /// </remarks>
    /// <param name="resolver">The resolver that supplies indirect objects; must not be null.</param>
    /// <param name="value">The value to resolve; may be <see langword="null"/>.</param>
    /// <returns>
    ///     <see cref="PdfNull.Instance"/> for <see langword="null"/>; the value itself when it is not a
    ///     reference; otherwise the first non-reference object of the chain.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="PdfFormatException">Thrown when the chain revisits an identity (a reference cycle).</exception>
    internal static PdfObject ResolveChain(IPdfObjectResolver resolver, PdfObject? value)
    {
        ArgumentNullException.ThrowIfNull(resolver);

        // Treat a missing value as the PDF null object, as ISO 32000-2 does for absent entries
        var current = value ?? PdfNull.Instance;

        // Follow references, remembering every identity so a cycle is detected instead of looping forever
        HashSet<PdfObjectId>? visited = null;
        while (current is PdfReference reference)
        {
            visited ??= [];
            if (!visited.Add(reference.Id))
            {
                throw new PdfFormatException($"The reference {reference} is part of a reference cycle.");
            }

            current = resolver.GetObject(reference.Id);
        }

        return current;
    }
}
