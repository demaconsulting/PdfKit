namespace DemaConsulting.PdfKit;

/// <summary>
///     What an optional content evaluation is made for: which configuration, which intent, and which event.
/// </summary>
/// <remarks>
///     <para>
///         A document can show different content for different purposes (a watermark that prints but is not shown, a
///         layer that is off until the user turns it on). The context says which of those purposes an evaluation
///         answers: <see cref="Default"/> is how a viewer opens the document, <see cref="ForPrint"/> how it prints.
///         Pass a context to <see cref="PdfOptionalContent.IsVisible"/>,
///         <see cref="PdfAnnotation.IsOptionalContentVisible"/>, <see cref="PdfInterpreterOptions.OptionalContent"/>,
///         or the extraction options.
///     </para>
///     <para>
///         An immutable record; use <see langword="with"/> to change a copy. Thread-safe.
///     </para>
/// </remarks>
public sealed record PdfOptionalContentContext
{
    /// <summary>
    ///     Gets the context of viewing: the document's default configuration (<c>/D</c>), the intent <c>View</c>, the
    ///     event <see cref="PdfOptionalContentEvent.View"/>, with the automatic states applied.
    /// </summary>
    public static PdfOptionalContentContext Default { get; } = new();

    /// <summary>
    ///     Gets the context of printing: as <see cref="Default"/>, with the event
    ///     <see cref="PdfOptionalContentEvent.Print"/>, so that groups whose usage says they print (or do not) follow it.
    /// </summary>
    public static PdfOptionalContentContext ForPrint { get; } = new() { Event = PdfOptionalContentEvent.Print };

    /// <summary>
    ///     Gets the configuration whose states are used, or null for the document's default configuration
    ///     (<see cref="PdfOptionalContent.DefaultConfiguration"/>). Normally one of
    ///     <see cref="PdfOptionalContent.AlternateConfigurations"/>.
    /// </summary>
    public PdfOptionalContentConfiguration? Configuration { get; init; }

    /// <summary>
    ///     Gets the intent the evaluation is made for; <c>View</c> by default. A group whose intents contain neither
    ///     this value nor <c>All</c> is ignored (it counts as on); use <c>Design</c> to evaluate design layers. Null is
    ///     read as <c>View</c>.
    /// </summary>
    public string Intent { get; init; } = "View";

    /// <summary>
    ///     Gets the event the evaluation is made for; <see cref="PdfOptionalContentEvent.View"/> by default.
    /// </summary>
    public PdfOptionalContentEvent Event { get; init; } = PdfOptionalContentEvent.View;

    /// <summary>
    ///     Gets a value indicating whether the configuration's automatic state entries (<c>/AS</c>) for
    ///     <see cref="Event"/> are applied; true by default. Set it to false to read the configuration's plain on and
    ///     off lists only.
    /// </summary>
    public bool ApplyAutoStates { get; init; } = true;
}
