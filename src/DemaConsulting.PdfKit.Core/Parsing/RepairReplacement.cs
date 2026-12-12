using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     The structured form of one repair note about an object that a file defines more than once: which object, and
///     where its earlier and later definitions are.
/// </summary>
/// <remarks>
///     Recorded by <see cref="CrossReferenceRepair"/> next to the human-readable repair note so that the document can
///     report a replaced object as a <see cref="PdfExtractionIssue"/> with its identity and offsets, without parsing
///     the note text. The later definition replaces the earlier one.
/// </remarks>
/// <param name="Id">The identity of the replacing (later) definition.</param>
/// <param name="EarlierOffset">The file offset of the replaced definition.</param>
/// <param name="LaterOffset">The file offset of the replacing definition.</param>
internal sealed record RepairReplacement(PdfObjectId Id, long EarlierOffset, long LaterOffset);
