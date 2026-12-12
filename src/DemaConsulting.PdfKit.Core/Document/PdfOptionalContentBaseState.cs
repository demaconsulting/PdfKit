namespace DemaConsulting.PdfKit;

/// <summary>
///     The state the groups of an optional content configuration start in (<c>/BaseState</c>, ISO 32000-2 Table 98),
///     before its <c>/ON</c> and <c>/OFF</c> lists are applied.
/// </summary>
public enum PdfOptionalContentBaseState
{
    /// <summary>
    ///     Every group is on except those in the configuration's <c>/OFF</c> list; the default.
    /// </summary>
    On = 0,

    /// <summary>
    ///     Every group is off except those in the configuration's <c>/ON</c> list.
    /// </summary>
    Off = 1,

    /// <summary>
    ///     The groups keep the state they have without the configuration (in the default configuration: on), then the
    ///     <c>/ON</c> and <c>/OFF</c> lists are applied.
    /// </summary>
    Unchanged = 2,
}
