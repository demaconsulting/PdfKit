namespace DemaConsulting.PdfKit;

/// <summary>
///     The diagnostic identifiers of the experimental parts of the public API.
/// </summary>
/// <remarks>
///     An experimental member or type may change in any release before 1.0 (the API design standard of the
///     repository). A caller that uses one gets the compiler diagnostic with the identifier and suppresses it for the
///     project (<c>&lt;NoWarn&gt;$(NoWarn);PDFKIT0001&lt;/NoWarn&gt;</c>) or for one use (<c>#pragma warning disable
///     PDFKIT0001</c>), which says that the call depends on an API that is not stable yet.
/// </remarks>
internal static class ExperimentalIds
{
    /// <summary>
    ///     The low-level access to the objects, revisions, and saved bytes of a document: the seams that signing and other
    ///     tools that work on the file itself need, and that are expected to change.
    /// </summary>
    internal const string LowLevelAccess = "PDFKIT0001";
}
