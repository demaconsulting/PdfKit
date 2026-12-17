using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The optional content (layers) of a document: its groups and configurations, read from the catalog's
///     <c>/OCProperties</c> (ISO 32000-2 §8.11), and the evaluation of whether content that names a group is visible.
/// </summary>
/// <remarks>
///     <para>
///         Optional content lets a PDF hold content that is shown only in some situations: layers of a drawing, a
///         watermark that prints but is not shown, text hidden until a person turns a layer on. Content joins an
///         optional content group (<see cref="PdfOptionalContentGroup"/>) with <c>/OC</c>, or a membership dictionary
///         (OCMD) that combines groups with a policy (<c>/P</c>) or a visibility expression (<c>/VE</c>). A person who
///         reads a document's text or draws its pages must honor this: text in a group that is off is not part of
///         what the reader sees.
///     </para>
///     <para>
///         <b>Obtaining it.</b> <see cref="PdfDocument.OptionalContent"/> returns the snapshot of a document, which is
///         not present (<see cref="IsPresent"/> is false) when the document has no optional content. The snapshot is read once (when first requested) and does not
///         follow later edits of the catalog.
///     </para>
///     <para>
///         <b>Evaluating.</b> <see cref="IsVisible"/> answers whether content with an <c>/OC</c> entry is visible in
///         a <see cref="PdfOptionalContentContext"/>; <see cref="IsOn"/> answers the state of one group. The rules
///         (the contract of this type):
///     </para>
///     <list type="bullet">
///         <item>
///             <description>
///                 <b>Group state.</b> The context's configuration (the default one, <c>/D</c>, unless it names
///                 another) gives each group a state: with the base state <c>ON</c> a group is on unless listed in
///                 <c>/OFF</c>; with <c>OFF</c> it is off unless listed in <c>/ON</c>; with <c>Unchanged</c> it keeps
///                 the state of the default configuration (on for the default configuration itself) and then both
///                 lists apply. A group that <c>/OCGs</c> does not list follows the base state. Without <c>/D</c> every
///                 group is on.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Automatic states.</b> When <see cref="PdfOptionalContentContext.ApplyAutoStates"/> is set, an
///                 <c>/AS</c> entry whose <c>/Event</c> is the context's event overrides the state of each of its
///                 groups with the group's usage state (<c>ViewState</c>, <c>PrintState</c>, <c>ExportState</c>) of
///                 each of its categories that has one; with several categories the group is on only when every
///                 stated one is on. Approximation: the <c>Zoom</c>, <c>Language</c>, and <c>User</c> categories depend
///                 on viewer state and are not applied.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Intent.</b> A group whose <c>/Intent</c> contains neither the context's intent nor <c>All</c> is
///                 ignored: it counts as on, in <see cref="IsVisible"/> and inside membership dictionaries.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Membership dictionaries.</b> <c>/VE</c>, when present, decides and <c>/OCGs</c> and <c>/P</c> are
///                 ignored. Otherwise <c>/P</c> (default <c>AnyOn</c>) combines the states of the groups of
///                 <c>/OCGs</c> (one group or an array): <c>AllOn</c>, <c>AnyOn</c>, <c>AnyOff</c>, <c>AllOff</c>. A
///                 membership dictionary without groups is visible. A group the document does not list counts as on.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Visibility expressions.</b> <c>[/And ...]</c>, <c>[/Or ...]</c>, and <c>[/Not x]</c> over groups
///                 and nested expressions, evaluated to a depth of 16 and 1,024 nodes. An expression that is
///                 malformed or exceeds the bounds is visible and is reported in <see cref="Issues"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Not enforced.</b> <c>/RBGroups</c> (radio buttons) and <c>/Locked</c> are reported by the
///                 configuration but do not change a state: a conforming file's <c>/D</c> is already consistent.
///             </description>
///         </item>
///     </list>
///     <para>
///         Reading and evaluating never throw for malformed data (damaged parts are skipped, treated as visible, and
///         reported in <see cref="Issues"/>); they throw <see cref="ObjectDisposedException"/> when the document has
///         been disposed. Group lists are bounded to 100,000 entries and the display order to a depth of 32 and
///         100,000 nodes. <b>Thread safety: snapshot-safe, not immutable.</b> Every member may be used from several threads, but
///         <see cref="Issues"/> may grow while expressions are evaluated.
///     </para>
///     <para>
///         <b>Renderer visibility.</b> A renderer sets <see cref="PdfInterpreterOptions.SkipHiddenOptionalContent"/> to stop
///         receiving the paint events of hidden content (and <see cref="PdfInterpreterOptions.OptionalContent"/> to choose the
///         <see cref="PdfOptionalContentContext"/>; without one the default configuration decides), reads
///         <c>IsOptionalContentHidden</c> on each event otherwise, and asks <see cref="PdfAnnotation.IsOptionalContentVisible"/>
///         for an annotation before it draws the annotation's appearance.
///     </para>
/// </remarks>
/// <example>
///     Make a document with a layer that is off by default, list which layers are on for viewing and printing, and see the
///     interpreter flag and skip the content of the hidden layer:
///     <code language="csharp">
///     using System.Text;
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Objects;
///
///     // A document with a layer that is off in its default configuration, and one path drawn in that layer
///     using var document = PdfDocument.Create();
///     var page = document.AddPage(PdfPageSize.A4);
///     var layer = document.AddObject(new PdfDictionary { ["Type"] = new PdfName("OCG"), ["Name"] = PdfString.FromText("Draft") });
///     document.Catalog["OCProperties"] = new PdfDictionary
///     {
///         ["OCGs"] = new PdfArray([layer]),
///         ["D"] = new PdfDictionary { ["OFF"] = new PdfArray([layer]) },
///     };
///     page.Resources["Properties"] = new PdfDictionary { ["Draft"] = layer };
///     page.AppendContent(Encoding.ASCII.GetBytes("0 0 1 rg 50 50 100 100 re f /OC /Draft BDC 1 0 0 rg 200 50 100 100 re f EMC"));
///
///     // Which layers are on, for viewing and for printing (the context also chooses another configuration)
///     foreach (var group in document.OptionalContent.Groups)
///     {
///         var view = document.OptionalContent.IsOn(group, PdfOptionalContentContext.Default);
///         var print = document.OptionalContent.IsOn(group, PdfOptionalContentContext.ForPrint);
///         Console.WriteLine($"{group.Name}: view {view}, print {print}");
///     }
///
///     // The interpreter flags content in a hidden layer on every event, and a renderer can ask it to skip that content
///     foreach (var skip in new[] { false, true })
///     {
///         var counter = new PathCounter();
///         new PdfContentInterpreter(counter, new PdfInterpreterOptions { SkipHiddenOptionalContent = skip }).Run(page);
///         Console.WriteLine($"SkipHiddenOptionalContent {skip}: {counter.Visible} visible and {counter.Hidden} hidden path(s) delivered");
///     }
///
///     // An annotation in a layer follows the same rule
///     //     annotation.IsOptionalContentVisible(PdfOptionalContentContext.Default)
///
///     sealed class PathCounter : PdfContentDevice
///     {
///         public int Visible { get; private set; }
///
///         public int Hidden { get; private set; }
///
///         public override void PaintPath(in PdfPathEvent e)
///         {
///             if (e.IsOptionalContentHidden)
///             {
///                 Hidden++;
///             }
///             else
///             {
///                 Visible++;
///             }
///         }
///     }
///     </code>
/// </example>
public sealed partial class PdfOptionalContent
{
    /// <summary>
    ///     The largest number of groups (and of entries of any group list) read.
    /// </summary>
    internal const int MaxGroups = 100_000;

    /// <summary>
    ///     The largest number of alternate configurations read.
    /// </summary>
    internal const int MaxConfigurations = 10_000;

    /// <summary>
    ///     The deepest nesting of the display order that is read.
    /// </summary>
    internal const int MaxOrderDepth = 32;

    /// <summary>
    ///     The largest number of display order entries read.
    /// </summary>
    internal const int MaxOrderNodes = 100_000;

    /// <summary>
    ///     The deepest nesting of a visibility expression that is evaluated.
    /// </summary>
    internal const int MaxExpressionDepth = 16;

    /// <summary>
    ///     The largest number of nodes of a visibility expression that is evaluated.
    /// </summary>
    internal const int MaxExpressionNodes = 1_024;

    /// <summary>
    ///     The largest number of groups of a membership dictionary's <c>/OCGs</c> array that is evaluated.
    /// </summary>
    internal const int MaxMembershipGroups = 1_024;

    /// <summary>
    ///     The largest number of issues kept; later ones are replaced by one issue that says so.
    /// </summary>
    internal const int MaxIssues = 100;

    /// <summary>
    ///     The resolver of the document's references.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The groups by the identifier of their object, for those listed by reference.
    /// </summary>
    private readonly Dictionary<PdfObjectId, PdfOptionalContentGroup> _groupsById = [];

    /// <summary>
    ///     The groups by the identity of their dictionary (one instance per object).
    /// </summary>
    private readonly Dictionary<PdfDictionary, PdfOptionalContentGroup> _groupsByDictionary = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The issues found, guarded by <see cref="_issueLock"/>.
    /// </summary>
    private readonly List<PdfIssue> _issues = [];

    /// <summary>
    ///     The messages of the issues found, so that a defect met again is reported once.
    /// </summary>
    private readonly HashSet<string> _issueMessages = new(StringComparer.Ordinal);

    /// <summary>
    ///     Guards the issue list, which evaluations append to.
    /// </summary>
    private readonly Lock _issueLock = new();

    /// <summary>
    ///     Whether the issue that says the issue budget is spent was added.
    /// </summary>
    private bool _issuesFull;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfOptionalContent"/> class by reading the <c>/OCProperties</c>
    ///     dictionary.
    /// </summary>
    /// <param name="properties">The <c>/OCProperties</c> dictionary.</param>
    /// <param name="resolver">The resolver of the document's references.</param>
    /// <param name="isPresent">Whether the dictionary is the document's own <c>/OCProperties</c> dictionary.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    private PdfOptionalContent(PdfDictionary properties, IPdfObjectResolver resolver, bool isPresent = true)
    {
        _resolver = resolver;
        IsPresent = isPresent;

        // A document without optional content has none: nothing is read, so there is no defect to report
        if (!isPresent)
        {
            Groups = [];
            DefaultConfiguration = ReadDefaultConfiguration(null);
            AlternateConfigurations = [];
            return;
        }

        // Groups first (configurations name them), then the configurations, then each group's default state
        Groups = ReadGroups(properties.Get("OCGs"));
        DefaultConfiguration = ReadDefaultConfiguration(properties.Get("D"));
        AlternateConfigurations = ReadAlternateConfigurations(properties.Get("Configs"));
        foreach (var group in Groups)
        {
            group.IsOnByDefault = ResolveState(group, DefaultConfiguration);
        }
    }

    /// <summary>
    ///     Gets whether the document has optional content: the catalog has an <c>/OCProperties</c> dictionary.
    /// </summary>
    /// <remarks>
    ///     A document without optional content has an optional content model that is not present: it has no groups and
    ///     no issues, and every content is visible (<see cref="IsVisible"/> returns true).
    ///     <see cref="PdfDocument.OptionalContent"/> is never null.
    /// </remarks>
    public bool IsPresent { get; }

    /// <summary>
    ///     Gets the optional content groups of the document (<c>/OCGs</c>) in the order listed; empty when the entry
    ///     is missing or unusable.
    /// </summary>
    public IReadOnlyList<PdfOptionalContentGroup> Groups { get; }

    /// <summary>
    ///     Gets the default configuration (<c>/D</c>): how a viewer opens the document. A configuration in which every
    ///     group is on is synthesized when the document has none.
    /// </summary>
    public PdfOptionalContentConfiguration DefaultConfiguration { get; }

    /// <summary>
    ///     Gets the alternate configurations (<c>/Configs</c>); empty when the document has none.
    /// </summary>
    public IReadOnlyList<PdfOptionalContentConfiguration> AlternateConfigurations { get; }

    /// <summary>
    ///     Gets the defects found while reading and evaluating the optional content, in the order found, each of kind
    ///     <see cref="PdfIssueKind.OptionalContent"/>; empty when there are none.
    /// </summary>
    /// <remarks>
    ///     A snapshot is returned on each call. The list grows when an evaluation meets a malformed visibility
    ///     expression (each distinct defect once) and is bounded to 100 entries.
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues
    {
        get
        {
            lock (_issueLock)
            {
                return _issues.ToArray();
            }
        }
    }

    /// <summary>
    ///     Finds the group of a reference or dictionary.
    /// </summary>
    /// <param name="value">
    ///     A reference to a group, or a group dictionary (the dictionary instance the document holds); may be null.
    /// </param>
    /// <returns>The group, or null when the value is null or is not one of the document's <c>/OCGs</c>.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfOptionalContentGroup? FindGroup(PdfObject? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is PdfReference reference && _groupsById.TryGetValue(reference.Id, out var byId))
        {
            return byId;
        }

        return NameTreeReader.TryResolve(value, _resolver) is PdfDictionary dictionary && _groupsByDictionary.TryGetValue(dictionary, out var group)
            ? group
            : null;
    }

    /// <summary>
    ///     Determines whether a group is on: the state its configuration gives it, with the automatic states of the
    ///     context applied. Intents are not considered (see <see cref="IsVisible"/>).
    /// </summary>
    /// <param name="group">The group; must not be null.</param>
    /// <param name="context">The context, or null for <see cref="PdfOptionalContentContext.Default"/>.</param>
    /// <returns><see langword="true"/> when the group is on.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="group"/> is null.</exception>
    public bool IsOn(PdfOptionalContentGroup group, PdfOptionalContentContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(group);
        context ??= PdfOptionalContentContext.Default;
        var configuration = context.Configuration ?? DefaultConfiguration;
        var state = ResolveState(group, configuration);
        return context.ApplyAutoStates ? ApplyAutoStates(group, configuration, context, state) : state;
    }

    /// <summary>
    ///     Determines whether content that carries an <c>/OC</c> entry is visible.
    /// </summary>
    /// <remarks>
    ///     Accepts what the <c>/OC</c> entry of content holds: a group (<c>/Type /OCG</c>) or a membership dictionary
    ///     (<c>/Type /OCMD</c>), as a reference or a dictionary. See the type's remarks for the rules. Anything else, a
    ///     group the document does not list, and a null value are visible: content is never hidden by a defect.
    ///     Never throws for malformed data.
    /// </remarks>
    /// <param name="oc">The <c>/OC</c> value; may be null.</param>
    /// <param name="context">The context, or null for <see cref="PdfOptionalContentContext.Default"/>.</param>
    /// <returns><see langword="true"/> when the content is visible.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public bool IsVisible(PdfObject? oc, PdfOptionalContentContext? context = null)
    {
        // Content of a document without optional content is never hidden
        if (!IsPresent)
        {
            return true;
        }

        context ??= PdfOptionalContentContext.Default;
        if (NameTreeReader.TryResolve(oc, _resolver) is not PdfDictionary dictionary)
        {
            return true;
        }

        // An OCMD is told by its type, or by its entries when it has no (or a wrong) type and is not a listed group
        var isMembership = ReadName(dictionary.Get(PdfNames.Type), _resolver) == "OCMD";
        if (!isMembership && FindGroup(oc ?? dictionary) is { } group)
        {
            return IsGroupVisible(group, context);
        }

        if (isMembership || dictionary.ContainsKey("OCGs") || dictionary.ContainsKey("VE"))
        {
            return EvaluateMembership(dictionary, context);
        }

        return true;
    }

    /// <summary>
    ///     Reads the optional content of a catalog.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="resolver">The resolver of the document's references.</param>
    /// <returns>The optional content; one that is not present (see <see cref="IsPresent"/>) when the catalog has no <c>/OCProperties</c> dictionary.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfOptionalContent Read(PdfDictionary catalog, IPdfObjectResolver resolver) =>
        NameTreeReader.TryResolve(catalog.Get("OCProperties"), resolver) is PdfDictionary properties
            ? new PdfOptionalContent(properties, resolver)
            : CreateAbsent(resolver);

    /// <summary>
    ///     Creates the optional content of a document that has none.
    /// </summary>
    /// <param name="resolver">The resolver of the document's references.</param>
    /// <returns>Optional content that is not present.</returns>
    internal static PdfOptionalContent CreateAbsent(IPdfObjectResolver resolver) => new(new PdfDictionary(), resolver, isPresent: false);

    /// <summary>
    ///     Resolves the state of a group in a configuration, before automatic states.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <param name="configuration">The configuration.</param>
    /// <returns><see langword="true"/> when the group is on.</returns>
    private bool ResolveState(PdfOptionalContentGroup group, PdfOptionalContentConfiguration configuration)
    {
        // The explicit lists decide, in the way the base state says; Unchanged starts from the default configuration
        switch (configuration.BaseState)
        {
            case PdfOptionalContentBaseState.On:
                return !configuration.OffSet.Contains(group);

            case PdfOptionalContentBaseState.Off:
                return configuration.OnSet.Contains(group);

            default:
                var state = ReferenceEquals(configuration, DefaultConfiguration) || ResolveState(group, DefaultConfiguration);
                if (configuration.OnSet.Contains(group))
                {
                    state = true;
                }

                return !configuration.OffSet.Contains(group) && state;
        }
    }

    /// <summary>
    ///     Applies the automatic state entries of a configuration for the context's event to a group's state.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="context">The context.</param>
    /// <param name="state">The state before the automatic states.</param>
    /// <returns>The state after the entries of the context's event that list the group.</returns>
    private static bool ApplyAutoStates(PdfOptionalContentGroup group, PdfOptionalContentConfiguration configuration, PdfOptionalContentContext context, bool state)
    {
        for (var index = 0; index < configuration.AutoStates.Count; index++)
        {
            var entry = configuration.AutoStates[index];
            if (entry.Event != context.Event || !configuration.AutoStateGroups[index].Contains(group))
            {
                continue;
            }

            // A group is on only when every category that states something says on; categories with no state keep it
            var known = entry.Categories
                .Select(category => category switch
                {
                    "View" => group.Usage.ViewState,
                    "Print" => group.Usage.PrintState,
                    "Export" => group.Usage.ExportState,
                    _ => null,
                })
                .OfType<bool>()
                .ToList();
            bool? stated = known.Count == 0 ? null : known.All(value => value);

            state = stated ?? state;
        }

        return state;
    }

    /// <summary>
    ///     Determines whether a group is visible: on, or ignored because its intent does not apply.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <param name="context">The context.</param>
    /// <returns><see langword="true"/> when content of the group is visible.</returns>
    private bool IsGroupVisible(PdfOptionalContentGroup group, PdfOptionalContentContext context) =>
        !group.HasIntent(context.Intent) || IsOn(group, context);

    /// <summary>
    ///     Evaluates a membership dictionary (OCMD).
    /// </summary>
    /// <param name="dictionary">The membership dictionary.</param>
    /// <param name="context">The context.</param>
    /// <returns><see langword="true"/> when the content is visible.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private bool EvaluateMembership(PdfDictionary dictionary, PdfOptionalContentContext context)
    {
        // A visibility expression decides when there is one; /OCGs and /P are then ignored
        var expression = NameTreeReader.TryResolve(dictionary.Get("VE"), _resolver);
        if (expression is not null and not PdfNull)
        {
            var walk = new ExpressionWalk();
            var result = EvaluateExpression(dictionary.Get("VE")!, 1, walk, context);
            if (result is null)
            {
                AddIssue(walk.Problem ?? "A visibility expression (/VE) is malformed; the content is treated as visible.", walk.LimitName, walk.LimitValue);
                return true;
            }

            return result.Value;
        }

        // Otherwise the policy combines the states of the listed groups; none listed means visible
        var states = ReadMembershipStates(dictionary.Get("OCGs"), context);
        if (states.Count == 0)
        {
            return true;
        }

        return ReadName(dictionary.Get("P"), _resolver) switch
        {
            "AllOn" => states.All(on => on),
            "AnyOff" => states.Any(on => !on),
            "AllOff" => states.All(on => !on),
            _ => states.Any(on => on),
        };
    }

    /// <summary>
    ///     Reads the states of the groups of a membership dictionary's <c>/OCGs</c> entry.
    /// </summary>
    /// <param name="value">The entry: a group or an array of groups.</param>
    /// <param name="context">The context.</param>
    /// <returns>The state of each listed group; empty when none is listed.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private List<bool> ReadMembershipStates(PdfObject? value, PdfOptionalContentContext context)
    {
        var states = new List<bool>();
        switch (NameTreeReader.TryResolve(value, _resolver))
        {
            case PdfDictionary single:
                states.Add(GetOperandState(value!, single, context));
                break;

            case PdfArray array:
                // A hostile array must not cost more than the bound on every evaluation: over it the content is visible
                if (array.Count > MaxMembershipGroups)
                {
                    AddIssue(
                        $"A membership dictionary's /OCGs array lists more than {MaxMembershipGroups} groups; the content is treated as visible.",
                        nameof(MaxMembershipGroups),
                        MaxMembershipGroups);
                    break;
                }

                // Elements that are not groups are skipped
                var members = array
                    .Select(element => (Element: element, Member: NameTreeReader.TryResolve(element, _resolver) as PdfDictionary))
                    .Where(pair => pair.Member is not null);
                foreach (var (element, member) in members)
                {
                    states.Add(GetOperandState(element, member!, context));
                }

                break;
        }

        return states;
    }

    /// <summary>
    ///     Gets the state of a group operand: a group the document lists is visible or not as <see cref="IsGroupVisible"/>
    ///     says; a group it does not list counts as on.
    /// </summary>
    /// <param name="original">The reference or dictionary as written.</param>
    /// <param name="dictionary">The resolved dictionary.</param>
    /// <param name="context">The context.</param>
    /// <returns>The state.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private bool GetOperandState(PdfObject original, PdfDictionary dictionary, PdfOptionalContentContext context) =>
        (FindGroup(original) ?? FindGroup(dictionary)) is not { } group || IsGroupVisible(group, context);

    /// <summary>
    ///     Evaluates one node of a visibility expression.
    /// </summary>
    /// <param name="node">The node: a group, or an array whose first element is <c>/And</c>, <c>/Or</c>, or <c>/Not</c>.</param>
    /// <param name="depth">The depth of the node (1 for the root).</param>
    /// <param name="walk">The budget and the first problem found.</param>
    /// <param name="context">The context.</param>
    /// <returns>The value, or null when the node is malformed or exceeds a bound (see <paramref name="walk"/>).</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private bool? EvaluateExpression(PdfObject node, int depth, ExpressionWalk walk, PdfOptionalContentContext context)
    {
        // Bound the work before looking at the node, so that a hostile expression cannot cost more than the budget
        if (++walk.Nodes > MaxExpressionNodes)
        {
            walk.Problem ??= $"A visibility expression (/VE) has more than {MaxExpressionNodes} nodes; the content is treated as visible.";
            walk.LimitName ??= nameof(MaxExpressionNodes);
            walk.LimitValue ??= MaxExpressionNodes;
            return null;
        }

        if (depth > MaxExpressionDepth)
        {
            walk.Problem ??= $"A visibility expression (/VE) is nested deeper than {MaxExpressionDepth} levels; the content is treated as visible.";
            walk.LimitName ??= nameof(MaxExpressionDepth);
            walk.LimitValue ??= MaxExpressionDepth;
            return null;
        }

        switch (NameTreeReader.TryResolve(node, _resolver))
        {
            case PdfDictionary group:
                // A dictionary that is not a group of the document can only be tolerated when it says it is one
                if (FindGroup(node) is null && FindGroup(group) is null && ReadName(group.Get(PdfNames.Type), _resolver) != "OCG")
                {
                    walk.Problem ??= "A visibility expression (/VE) has an operand that is not an optional content group; the content is treated as visible.";
                    return null;
                }

                return GetOperandState(node, group, context);

            case PdfArray { Count: > 1 } array when NameTreeReader.TryResolve(array[0], _resolver) is PdfName @operator:
                return EvaluateOperator(@operator.Value, array, depth, walk, context);

            default:
                walk.Problem ??= "A visibility expression (/VE) has a node that is neither a group nor an operator array; the content is treated as visible.";
                return null;
        }
    }

    /// <summary>
    ///     Evaluates an operator node of a visibility expression.
    /// </summary>
    /// <param name="name">The operator name.</param>
    /// <param name="array">The node: the operator followed by its operands.</param>
    /// <param name="depth">The depth of the node.</param>
    /// <param name="walk">The budget and the first problem found.</param>
    /// <param name="context">The context.</param>
    /// <returns>The value, or null when the node is malformed or exceeds a bound.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private bool? EvaluateOperator(string name, PdfArray array, int depth, ExpressionWalk walk, PdfOptionalContentContext context)
    {
        switch (name)
        {
            case "Not" when array.Count == 2:
                return !EvaluateExpression(array[1], depth + 1, walk, context);

            case "And" or "Or":
                // Short circuits (And on the first false, Or on the first true), which also bounds the work
                var isAnd = name == "And";
                for (var index = 1; index < array.Count; index++)
                {
                    var operand = EvaluateExpression(array[index], depth + 1, walk, context);
                    if (operand is null)
                    {
                        return null;
                    }

                    if (operand.Value != isAnd)
                    {
                        return operand.Value;
                    }
                }

                return isAnd;

            default:
                walk.Problem ??= $"A visibility expression (/VE) has the operator /{name} with an unsupported form; the content is treated as visible.";
                return null;
        }
    }

    /// <summary>
    ///     Records an issue, once per message and within the issue budget.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <param name="limitName">The name of the limit that was reached, or null.</param>
    /// <param name="limitValue">The value of the limit, or null.</param>
    private void AddIssue(string message, string? limitName = null, long? limitValue = null)
    {
        lock (_issueLock)
        {
            if (!_issueMessages.Add(message) || _issuesFull)
            {
                return;
            }

            if (_issues.Count >= MaxIssues)
            {
                _issuesFull = true;
                _issues.Add(new PdfIssue(
                    PdfIssueKind.OptionalContent,
                    PdfIssueSeverity.Warning,
                    $"More than {MaxIssues} optional content issues were found; later ones are not recorded."));
                return;
            }

            _issues.Add(new PdfIssue(PdfIssueKind.OptionalContent, PdfIssueSeverity.Warning, message)
            {
                LimitName = limitName,
                LimitValue = limitValue,
            });
        }
    }

    /// <summary>
    ///     The work budget and the first problem of one evaluation of a visibility expression.
    /// </summary>
    private sealed class ExpressionWalk
    {
        /// <summary>
        ///     Gets or sets the number of nodes visited.
        /// </summary>
        public int Nodes { get; set; }

        /// <summary>
        ///     Gets or sets the first problem found, or null.
        /// </summary>
        public string? Problem { get; set; }

        /// <summary>
        ///     Gets or sets the name of the bound that was exceeded, or null when the problem is not a bound.
        /// </summary>
        public string? LimitName { get; set; }

        /// <summary>
        ///     Gets or sets the value of the bound that was exceeded, or null.
        /// </summary>
        public long? LimitValue { get; set; }
    }
}
