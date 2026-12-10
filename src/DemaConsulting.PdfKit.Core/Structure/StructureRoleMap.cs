using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Structure;

/// <summary>
///     Resolves structure types to standard structure types through the role maps of a tagged document.
/// </summary>
/// <remarks>
///     <para>
///         Producers name structure types as they like (<c>/Heading1</c>, <c>/Normal</c>) and map them to the standard
///         types (<c>/H1</c>, <c>/P</c>) through the structure tree root's <c>/RoleMap</c> (ISO 32000-2 §14.7.3) or, in
///         PDF 2.0, through the <c>/RoleMapNS</c> of the type's namespace (§14.7.4.3). Consumers need the standard type
///         to know what an element is.
///     </para>
///     <para>
///         Resolution follows the chain of mappings until it reaches a standard type in a standard namespace:
///     </para>
///     <list type="number">
///         <item>
///             A type without a namespace, or in the PDF 1.7 namespace, is standard when it is one of the PDF 1.7
///             standard types; otherwise it maps through <c>/RoleMap</c> (name values).
///         </item>
///         <item>
///             A type in the PDF 2.0 namespace is standard when it is one of the PDF 2.0 standard types (the PDF 1.7
///             types, the PDF 2.0 additions, and <c>H</c><i>n</i> for any n of at least 1); otherwise it maps through
///             <c>/RoleMap</c> like a PDF 1.7 type.
///         </item>
///         <item>
///             A type in another namespace maps through that namespace's <c>/RoleMapNS</c>: a name value is a type of
///             the PDF 1.7 namespace, and a <c>[type namespace]</c> array names both.
///         </item>
///         <item>
///             A (type, namespace) pair seen twice in one chain, or a chain longer than <see cref="MaxChain"/>
///             mappings, is a cycle: the type has no standard type.
///         </item>
///     </list>
///     <para>
///         Results are memoized per (type, namespace), so a hostile role map costs at most <see cref="MaxChain"/>
///         steps per distinct type used. Not thread-safe (the memo is updated); used by one structure tree read.
///     </para>
/// </remarks>
internal sealed class StructureRoleMap
{
    /// <summary>
    ///     The longest chain of mappings followed for one type.
    /// </summary>
    internal const int MaxChain = 32;

    /// <summary>
    ///     The standard structure types of PDF 1.7 (ISO 32000-1 §14.8.4).
    /// </summary>
    private static readonly HashSet<string> Pdf17Types = new(StringComparer.Ordinal)
    {
        "Document", "Part", "Art", "Sect", "Div", "BlockQuote", "Caption", "TOC", "TOCI", "Index", "NonStruct",
        "Private", "P", "H", "H1", "H2", "H3", "H4", "H5", "H6", "L", "LI", "Lbl", "LBody", "Table", "TR", "TH", "TD",
        "THead", "TBody", "TFoot", "Span", "Quote", "Note", "Reference", "BibEntry", "Code", "Link", "Annot", "Ruby",
        "RB", "RT", "RP", "Warichu", "WT", "WP", "Figure", "Formula", "Form",
    };

    /// <summary>
    ///     The standard structure types PDF 2.0 adds (ISO 32000-2 §14.8.4), besides <c>H</c><i>n</i>.
    /// </summary>
    private static readonly HashSet<string> Pdf2Additions = new(StringComparer.Ordinal)
    {
        "DocumentFragment", "Aside", "Title", "FENote", "Sub", "Em", "Strong", "Artifact",
    };

    /// <summary>
    ///     The root's <c>/RoleMap</c>, or null.
    /// </summary>
    private readonly PdfDictionary? _roleMap;

    /// <summary>
    ///     The namespaces by dictionary, used to find the namespace a <c>/RoleMapNS</c> array names.
    /// </summary>
    private readonly Func<PdfObject?, PdfStructureNamespace?> _namespaceOf;

    /// <summary>
    ///     The resolver for role map values.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The memoized results: the standard type (or null) and whether the chain was a cycle.
    /// </summary>
    private readonly Dictionary<(PdfName Type, PdfStructureNamespace? Namespace), (PdfName? Standard, bool Cycle)> _memo = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="StructureRoleMap"/> class.
    /// </summary>
    /// <param name="roleMap">The resolved <c>/RoleMap</c> of the structure tree root, or null.</param>
    /// <param name="namespaceOf">
    ///     Gives the namespace of a <c>/RoleMapNS</c> array's namespace entry (a reference or dictionary), or null when it
    ///     is not a namespace dictionary.
    /// </param>
    /// <param name="resolver">The resolver for role map values.</param>
    internal StructureRoleMap(PdfDictionary? roleMap, Func<PdfObject?, PdfStructureNamespace?> namespaceOf, IPdfObjectResolver resolver)
    {
        _roleMap = roleMap;
        _namespaceOf = namespaceOf;
        _resolver = resolver;
    }

    /// <summary>
    ///     Determines whether a type is a standard structure type.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="pdf2">
    ///     Whether the PDF 2.0 set applies (the PDF 1.7 types, the PDF 2.0 additions, and <c>H</c><i>n</i> for any n of
    ///     at least 1) instead of the PDF 1.7 set.
    /// </param>
    /// <returns><see langword="true"/> when the type is standard in that set.</returns>
    internal static bool IsStandardType(PdfName type, bool pdf2)
    {
        ArgumentNullException.ThrowIfNull(type);
        var value = type.Value;
        if (Pdf17Types.Contains(value))
        {
            return true;
        }

        return pdf2 && (Pdf2Additions.Contains(value) || GetHeadingLevel(type) is not null);
    }

    /// <summary>
    ///     Gets the level of a numbered heading type: n for <c>H</c><i>n</i> with n of at least 1 and no leading zero.
    /// </summary>
    /// <param name="type">The type, usually a standard type.</param>
    /// <returns>The level, or null for any other type (including plain <c>H</c>).</returns>
    internal static int? GetHeadingLevel(PdfName? type)
    {
        var value = type?.Value;
        if (value is null || value.Length < 2 || value.Length > 11 || value[0] != 'H' || value[1] == '0')
        {
            return null;
        }

        return int.TryParse(value.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var level) && level >= 1
            ? level
            : null;
    }

    /// <summary>
    ///     Resolves a type to its standard type.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="ns">The type's namespace, or null for the PDF 1.7 namespace.</param>
    /// <param name="cycle">Set when the chain of mappings is a cycle or too long.</param>
    /// <returns>The standard type, or null when the type cannot be mapped to one.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfName? Resolve(PdfName type, PdfStructureNamespace? ns, out bool cycle)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_memo.TryGetValue((type, ns), out var known))
        {
            cycle = known.Cycle;
            return known.Standard;
        }

        // Follow the chain, remembering every pair seen so a cycle ends it
        var seen = new HashSet<(PdfName, PdfStructureNamespace?)>();
        var (current, currentNs) = (type, ns);
        PdfName? standard = null;
        cycle = false;
        while (true)
        {
            if (IsStandardIn(current, currentNs))
            {
                standard = current;
                break;
            }

            if (_memo.TryGetValue((current, currentNs), out var cached))
            {
                (standard, cycle) = cached;
                break;
            }

            if (!seen.Add((current, currentNs)) || seen.Count > MaxChain)
            {
                cycle = true;
                break;
            }

            if (Next(current, currentNs) is not { } next)
            {
                break;
            }

            (current, currentNs) = next;
        }

        _memo[(type, ns)] = (standard, cycle);
        return standard;
    }

    /// <summary>
    ///     Determines whether a type is standard in its namespace.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="ns">The namespace, or null for the PDF 1.7 namespace.</param>
    /// <returns><see langword="true"/> when no mapping is needed.</returns>
    private static bool IsStandardIn(PdfName type, PdfStructureNamespace? ns) =>
        (ns is null || ns.IsStandard) && IsStandardType(type, ns?.IsPdf2 == true);

    /// <summary>
    ///     Gets the next step of a chain: where the type's role map sends it.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="ns">The type's namespace.</param>
    /// <returns>The mapped type and namespace, or null when the type is not mapped.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private (PdfName Type, PdfStructureNamespace? Namespace)? Next(PdfName type, PdfStructureNamespace? ns)
    {
        // Standard namespaces (and no namespace) use the root's role map with name values
        if (ns is null || ns.IsStandard)
        {
            return NameTreeReader.TryResolve(_roleMap?.Get(type), _resolver) is PdfName mapped ? (mapped, null) : null;
        }

        // Other namespaces use their own role map: a name in the PDF 1.7 namespace, or [type namespace]
        switch (NameTreeReader.TryResolve(ns.RoleMap?.Get(type), _resolver))
        {
            case PdfName name:
                return (name, null);

            case PdfArray { Count: >= 1 } array when NameTreeReader.TryResolve(array[0], _resolver) is PdfName name:
                return (name, array.Count >= 2 ? _namespaceOf(array[1]) : null);

            default:
                return null;
        }
    }
}
