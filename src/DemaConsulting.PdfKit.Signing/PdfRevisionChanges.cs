using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     What one incremental update after a signature changed, and how its changes are classified.
/// </summary>
/// <remarks>
///     Immutable and thread-safe.
/// </remarks>
public sealed class PdfRevisionChanges
{
    /// <summary>
    ///     Gets the index of the revision (see <see cref="PdfDocument.Revisions"/>).
    /// </summary>
    public int RevisionIndex { get; internal init; }

    /// <summary>
    ///     Gets the objects the revision added.
    /// </summary>
    public IReadOnlyList<PdfObjectId> AddedObjects { get; internal init; } = [];

    /// <summary>
    ///     Gets the existing objects the revision changed (objects rewritten without a change are not listed).
    /// </summary>
    public IReadOnlyList<PdfObjectId> ModifiedObjects { get; internal init; } = [];

    /// <summary>
    ///     Gets the object numbers of existing objects the revision deleted.
    /// </summary>
    public IReadOnlyList<int> FreedObjectNumbers { get; internal init; } = [];

    /// <summary>
    ///     Gets the classification of the revision: the highest level of its changes.
    /// </summary>
    public PdfModificationLevel Level { get; internal init; }

    /// <summary>
    ///     Gets the fully qualified names of the signature fields the revision added or signed.
    /// </summary>
    public IReadOnlyList<string> AddedSignatureFields { get; internal init; } = [];

    /// <summary>
    ///     Gets the fully qualified names of the signature fields (or the fields of widgets) the revision created, as
    ///     opposed to signing an existing empty field; document timestamp fields are not listed.
    /// </summary>
    /// <remarks>
    ///     A certification that permits form filling and signing
    ///     (<see cref="PdfCertificationLevel.FormFilling"/>) permits signing existing signature fields but not creating
    ///     new ones, unless <see cref="PdfVerificationOptions.AllowNewSignatureFieldsUnderFormFillCertification"/> is set.
    /// </remarks>
    public IReadOnlyList<string> CreatedSignatureFields { get; internal init; } = [];

    /// <summary>
    ///     Gets the fully qualified names of the other form fields whose values or appearances the revision changed.
    /// </summary>
    public IReadOnlyList<string> ChangedFields { get; internal init; } = [];

    /// <summary>
    ///     Gets a value indicating whether the analysis of the revision stopped at a limit or could not read it; the
    ///     level is then <see cref="PdfModificationLevel.Other"/>.
    /// </summary>
    public bool IsTruncated { get; internal init; }
}
