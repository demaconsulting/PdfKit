namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     Which form fields a field lock (FieldMDP, ISO 32000-2 §12.8.2.4) protects.
/// </summary>
public enum PdfFieldLockAction
{
    /// <summary>
    ///     Every field of the document is locked.
    /// </summary>
    All,

    /// <summary>
    ///     Only the listed fields are locked.
    /// </summary>
    Include,

    /// <summary>
    ///     Every field except the listed ones is locked.
    /// </summary>
    Exclude,
}
