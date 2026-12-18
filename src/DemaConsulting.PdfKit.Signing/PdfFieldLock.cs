namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     A field lock: the form fields whose values a signature protects against later changes (FieldMDP,
///     ISO 32000-2 §12.8.2.4).
/// </summary>
/// <remarks>
///     <para>
///         Signing with a lock records it in the signature, so that a verifier reports a later change to a locked
///         field's value as not permitted; filling a signature field that carries a <c>/Lock</c> dictionary always
///         applies that lock (requesting a different lock for such a field is refused). The lock does not stop a PDF
///         editor from changing the field; it makes such a change detectable.
///     </para>
///     <para>
///         Field names are fully qualified (parent names joined with periods). Instances are immutable once
///         initialized and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfFieldLock
{
    /// <summary>
    ///     The snapshot of the field names, taken when <see cref="Fields"/> is set.
    /// </summary>
    private IReadOnlyList<string> _fields = [];

    /// <summary>
    ///     Gets which fields are locked; <see cref="PdfFieldLockAction.All"/> by default.
    /// </summary>
    public PdfFieldLockAction Action { get; init; } = PdfFieldLockAction.All;

    /// <summary>
    ///     Gets the fully qualified field names that <see cref="PdfFieldLockAction.Include"/> locks or
    ///     <see cref="PdfFieldLockAction.Exclude"/> leaves unlocked; ignored for <see cref="PdfFieldLockAction.All"/>.
    ///     Empty by default; must not be null or hold null or empty names.
    /// </summary>
    /// <remarks>
    ///     The list given is copied when it is set, so changing the caller's list afterward (from any thread) does not
    ///     change the lock; the list returned is a read-only snapshot.
    /// </remarks>
    public IReadOnlyList<string> Fields
    {
        get => _fields;
        init => _fields = value is null ? null! : Array.AsReadOnly(value.ToArray());
    }

    /// <summary>
    ///     Determines whether the lock protects a field.
    /// </summary>
    /// <remarks>
    ///     A field is also protected when one of its ancestors is listed, since locking a field locks its kids.
    /// </remarks>
    /// <param name="fieldName">The fully qualified field name; must not be null.</param>
    /// <returns><see langword="true"/> when the lock protects the field.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="fieldName"/> is null.</exception>
    public bool Locks(string fieldName)
    {
        ArgumentNullException.ThrowIfNull(fieldName);
        var listed = Fields.Any(name =>
            fieldName == name || fieldName.StartsWith(name + ".", StringComparison.Ordinal));
        return Action switch
        {
            PdfFieldLockAction.Include => listed,
            PdfFieldLockAction.Exclude => !listed,
            _ => true,
        };
    }

    /// <summary>
    ///     Determines whether another lock protects exactly the same fields: the same action and, unless every field is
    ///     locked, the same set of listed names.
    /// </summary>
    /// <param name="other">The other lock.</param>
    /// <returns><see langword="true"/> when the locks are the same.</returns>
    internal bool IsSameAs(PdfFieldLock other) =>
        Action == other.Action &&
        (Action == PdfFieldLockAction.All || Fields.ToHashSet(StringComparer.Ordinal).SetEquals(other.Fields));

    /// <summary>
    ///     Checks that the lock can be written.
    /// </summary>
    /// <param name="parameterName">The name of the option that holds the lock.</param>
    /// <exception cref="ArgumentException">
    ///     Thrown when the action is undefined, the field list is null or holds a null or empty name, or an
    ///     <see cref="PdfFieldLockAction.Include"/> lock lists no field.
    /// </exception>
    internal void Validate(string parameterName)
    {
        if (!Enum.IsDefined(Action))
        {
            throw new ArgumentException("The field lock action is not defined.", parameterName);
        }

        if (Fields is null || Fields.Any(string.IsNullOrEmpty))
        {
            throw new ArgumentException("The locked field names must not be null or empty.", parameterName);
        }

        if (Action == PdfFieldLockAction.Include && Fields.Count == 0)
        {
            throw new ArgumentException("A field lock that includes fields must name at least one field.", parameterName);
        }
    }
}
