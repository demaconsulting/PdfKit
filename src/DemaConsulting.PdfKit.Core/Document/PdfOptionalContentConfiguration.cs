namespace DemaConsulting.PdfKit;

/// <summary>
///     An optional content configuration (ISO 32000-2 §8.11.4.3, Table 98): which groups are on and off, in what order
///     they are listed, and which change automatically for an event.
/// </summary>
/// <remarks>
///     <para>
///         A document has one default configuration (<c>/D</c>, <see cref="PdfOptionalContent.DefaultConfiguration"/>),
///         which is how viewers open it, and may list alternate configurations (<c>/Configs</c>,
///         <see cref="PdfOptionalContent.AlternateConfigurations"/>) that a user can switch to. A document without
///         <c>/D</c> has a synthesized default configuration in which every group is on.
///     </para>
///     <para>
///         <see cref="RadioButtonGroups"/> (<c>/RBGroups</c>) and <see cref="LockedGroups"/> (<c>/Locked</c>) describe
///         how a viewer's user interface lets a person change states; they are reported but never enforced, because a
///         conforming file already has a consistent state. <see cref="Order"/>, <see cref="ListMode"/>, and
///         <see cref="Intents"/> do not change what is visible.
///     </para>
///     <para>
///         An immutable snapshot, created only by <see cref="PdfOptionalContent"/>; thread-safe.
///     </para>
/// </remarks>
public sealed class PdfOptionalContentConfiguration
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfOptionalContentConfiguration"/> class.
    /// </summary>
    /// <param name="values">The values read from the configuration dictionary.</param>
    internal PdfOptionalContentConfiguration(ConfigurationValues values)
    {
        Name = values.Name;
        Creator = values.Creator;
        BaseState = values.BaseState;
        Intents = values.Intents;
        OnGroups = values.OnGroups;
        OffGroups = values.OffGroups;
        LockedGroups = values.LockedGroups;
        RadioButtonGroups = values.RadioButtonGroups;
        Order = values.Order;
        ListMode = values.ListMode;
        AutoStates = values.AutoStates;
        OnSet = new HashSet<PdfOptionalContentGroup>(values.OnGroups, ReferenceEqualityComparer.Instance);
        OffSet = new HashSet<PdfOptionalContentGroup>(values.OffGroups, ReferenceEqualityComparer.Instance);
        AutoStateGroups = values.AutoStates
            .Select(entry => new HashSet<PdfOptionalContentGroup>(entry.Groups, ReferenceEqualityComparer.Instance))
            .ToArray();
    }

    /// <summary>
    ///     Gets the name of the configuration (<c>/Name</c>), or null.
    /// </summary>
    public string? Name { get; }

    /// <summary>
    ///     Gets the application that created the configuration (<c>/Creator</c>), or null.
    /// </summary>
    public string? Creator { get; }

    /// <summary>
    ///     Gets the state the groups start in (<c>/BaseState</c>); <see cref="PdfOptionalContentBaseState.On"/> when
    ///     absent or unknown.
    /// </summary>
    public PdfOptionalContentBaseState BaseState { get; }

    /// <summary>
    ///     Gets the intents the configuration is for (<c>/Intent</c>), or null when it does not say.
    /// </summary>
    public IReadOnlyList<string>? Intents { get; }

    /// <summary>
    ///     Gets the groups the configuration turns on (<c>/ON</c>).
    /// </summary>
    public IReadOnlyList<PdfOptionalContentGroup> OnGroups { get; }

    /// <summary>
    ///     Gets the groups the configuration turns off (<c>/OFF</c>).
    /// </summary>
    public IReadOnlyList<PdfOptionalContentGroup> OffGroups { get; }

    /// <summary>
    ///     Gets the groups a user interface must not let a person change (<c>/Locked</c>); reported only.
    /// </summary>
    public IReadOnlyList<PdfOptionalContentGroup> LockedGroups { get; }

    /// <summary>
    ///     Gets the radio button groups (<c>/RBGroups</c>): sets of groups of which at most one should be on; reported
    ///     only.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<PdfOptionalContentGroup>> RadioButtonGroups { get; }

    /// <summary>
    ///     Gets the display order of the groups (<c>/Order</c>); empty when absent.
    /// </summary>
    public IReadOnlyList<PdfOptionalContentOrderItem> Order { get; }

    /// <summary>
    ///     Gets the list mode (<c>/ListMode</c>: <c>AllPages</c> or <c>VisiblePages</c>), or null.
    /// </summary>
    public string? ListMode { get; }

    /// <summary>
    ///     Gets the automatic state entries (<c>/AS</c>); empty when absent.
    /// </summary>
    public IReadOnlyList<PdfOptionalContentAutoState> AutoStates { get; }

    /// <summary>
    ///     Gets the <c>/ON</c> groups for a constant-time lookup, compared by identity.
    /// </summary>
    internal HashSet<PdfOptionalContentGroup> OnSet { get; }

    /// <summary>
    ///     Gets the <c>/OFF</c> groups for a constant-time lookup, compared by identity.
    /// </summary>
    internal HashSet<PdfOptionalContentGroup> OffSet { get; }

    /// <summary>
    ///     Gets the groups of each automatic state entry, parallel to <see cref="AutoStates"/>, for a constant-time
    ///     lookup compared by identity.
    /// </summary>
    internal IReadOnlyList<HashSet<PdfOptionalContentGroup>> AutoStateGroups { get; }

    /// <summary>
    ///     Describes the configuration, for diagnostics.
    /// </summary>
    /// <returns>The name and base state.</returns>
    public override string ToString() => $"{Name ?? "configuration"} (base state {BaseState})";

    /// <summary>
    ///     The values of a configuration dictionary, read before the configuration is created.
    /// </summary>
    /// <param name="Name">The name, or null.</param>
    /// <param name="Creator">The creator, or null.</param>
    /// <param name="BaseState">The base state.</param>
    /// <param name="Intents">The intents, or null.</param>
    /// <param name="OnGroups">The groups listed in <c>/ON</c>.</param>
    /// <param name="OffGroups">The groups listed in <c>/OFF</c>.</param>
    /// <param name="LockedGroups">The groups listed in <c>/Locked</c>.</param>
    /// <param name="RadioButtonGroups">The radio button groups.</param>
    /// <param name="Order">The display order.</param>
    /// <param name="ListMode">The list mode, or null.</param>
    /// <param name="AutoStates">The automatic state entries.</param>
    internal sealed record ConfigurationValues(
        string? Name,
        string? Creator,
        PdfOptionalContentBaseState BaseState,
        IReadOnlyList<string>? Intents,
        IReadOnlyList<PdfOptionalContentGroup> OnGroups,
        IReadOnlyList<PdfOptionalContentGroup> OffGroups,
        IReadOnlyList<PdfOptionalContentGroup> LockedGroups,
        IReadOnlyList<IReadOnlyList<PdfOptionalContentGroup>> RadioButtonGroups,
        IReadOnlyList<PdfOptionalContentOrderItem> Order,
        string? ListMode,
        IReadOnlyList<PdfOptionalContentAutoState> AutoStates);
}
