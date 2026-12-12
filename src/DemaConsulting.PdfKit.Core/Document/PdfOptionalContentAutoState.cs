namespace DemaConsulting.PdfKit;

/// <summary>
///     One automatic state entry of an optional content configuration (<c>/AS</c>, ISO 32000-2 Table 98): groups whose
///     state follows their usage information when an event happens.
/// </summary>
/// <remarks>
///     For example <c>/Event /Print /Category [/Print] /OCGs [...]</c> makes each listed group on or off when the
///     document is printed, as its <see cref="PdfOptionalContentUsage.PrintState"/> says. Only the categories
///     <c>View</c>, <c>Print</c>, and <c>Export</c> are applied; <c>Zoom</c>, <c>Language</c>, and <c>User</c> depend on
///     viewer state and are exposed only.
/// </remarks>
/// <param name="Event">The event the entry applies to, or null when the entry names an event that is not View, Print, or Export.</param>
/// <param name="Groups">The groups whose state the entry sets; groups that are not in the document's <c>/OCGs</c> are left out.</param>
/// <param name="Categories">The usage categories (<c>View</c>, <c>Print</c>, <c>Export</c>, <c>Zoom</c>, <c>Language</c>, <c>User</c>) the state is read from.</param>
public sealed record PdfOptionalContentAutoState(
    PdfOptionalContentEvent? Event,
    IReadOnlyList<PdfOptionalContentGroup> Groups,
    IReadOnlyList<string> Categories);
