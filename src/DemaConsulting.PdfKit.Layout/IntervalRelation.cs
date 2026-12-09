namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The thirteen relations of two intervals defined by Allen (1983), used by reading order detection to compare
///     the extents of two items along one axis.
/// </summary>
/// <remarks>
///     Each relation reads "the first interval ... the second interval"; every relation has an inverse obtained by
///     swapping the intervals (<see cref="Precedes"/> and <see cref="PrecededBy"/>, and so on), and
///     <see cref="EqualTo"/> is its own inverse. See <see cref="IntervalRelations.Of"/> for the tolerance used.
/// </remarks>
internal enum IntervalRelation
{
    /// <summary>The first interval ends before the second starts, with a gap.</summary>
    Precedes,

    /// <summary>The first interval ends where the second starts.</summary>
    Meets,

    /// <summary>The first interval starts first and ends inside the second.</summary>
    Overlaps,

    /// <summary>Both start together and the first ends first.</summary>
    Starts,

    /// <summary>The first interval lies strictly inside the second.</summary>
    During,

    /// <summary>Both end together and the first starts later.</summary>
    Finishes,

    /// <summary>Both intervals start and end together.</summary>
    EqualTo,

    /// <summary>Both end together and the first starts first (inverse of <see cref="Finishes"/>).</summary>
    FinishedBy,

    /// <summary>The second interval lies strictly inside the first (inverse of <see cref="During"/>).</summary>
    Contains,

    /// <summary>Both start together and the first ends later (inverse of <see cref="Starts"/>).</summary>
    StartedBy,

    /// <summary>The second interval starts first and ends inside the first (inverse of <see cref="Overlaps"/>).</summary>
    OverlappedBy,

    /// <summary>The first interval starts where the second ends (inverse of <see cref="Meets"/>).</summary>
    MetBy,

    /// <summary>The first interval starts after the second ends, with a gap (inverse of <see cref="Precedes"/>).</summary>
    PrecededBy,
}
