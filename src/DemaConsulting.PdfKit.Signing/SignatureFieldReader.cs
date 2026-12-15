using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The PDF names of interactive forms and digital signatures (ISO 32000-2 §12.7 and §12.8) shared by the
///     signing units.
/// </summary>
/// <remarks>
///     Instances are created once and never changed, so they are thread-safe; compare by value.
/// </remarks>
internal static class SignatureNames
{
    /// <summary>The page annotations entry.</summary>
    public static readonly PdfName Annots = PdfName.Of("Annots");

    /// <summary>The page content streams entry.</summary>
    public static readonly PdfName Contents = PdfName.Of("Contents");

    /// <summary>The page tree children entry.</summary>
    public static readonly PdfName Kids = PdfName.Of("Kids");

    /// <summary>The stream length entry.</summary>
    public static readonly PdfName Length = PdfName.Of("Length");

    /// <summary>The object stream object count entry.</summary>
    public static readonly PdfName N = PdfName.Of("N");

    /// <summary>The annotation page entry.</summary>
    public static readonly PdfName P = PdfName.Of("P");

    /// <summary>The trailer's document catalog entry.</summary>
    public static readonly PdfName Root = PdfName.Of("Root");

    /// <summary>The object subtype entry.</summary>
    public static readonly PdfName Subtype = PdfName.Of("Subtype");

    /// <summary>The object type entry.</summary>
    public static readonly PdfName Type = PdfName.Of("Type");

    /// <summary>The catalog's version override entry.</summary>
    public static readonly PdfName Version = PdfName.Of("Version");

    /// <summary>The cross-reference stream type.</summary>
    public static readonly PdfName XRef = PdfName.Of("XRef");

    /// <summary>The object stream type.</summary>
    public static readonly PdfName ObjStm = PdfName.Of("ObjStm");

    /// <summary>The catalog's interactive form entry.</summary>
    public static readonly PdfName AcroForm = new("AcroForm");

    /// <summary>The interactive form's field list.</summary>
    public static readonly PdfName Fields = new("Fields");

    /// <summary>The interactive form's signature flags.</summary>
    public static readonly PdfName SigFlags = new("SigFlags");

    /// <summary>The field type entry.</summary>
    public static readonly PdfName FT = new("FT");

    /// <summary>The partial field name entry.</summary>
    public static readonly PdfName T = new("T");

    /// <summary>The field value entry.</summary>
    public static readonly PdfName V = new("V");

    /// <summary>The field type of signature fields, and the type of signature dictionaries.</summary>
    public static readonly PdfName Sig = new("Sig");

    /// <summary>The type of document timestamp dictionaries.</summary>
    public static readonly PdfName DocTimeStamp = new("DocTimeStamp");

    /// <summary>The signature field lock entry.</summary>
    public static readonly PdfName Lock = new("Lock");

    /// <summary>The type of signature field lock dictionaries.</summary>
    public static readonly PdfName SigFieldLock = new("SigFieldLock");

    /// <summary>The annotation subtype of widgets.</summary>
    public static readonly PdfName Widget = new("Widget");

    /// <summary>The type of annotations.</summary>
    public static readonly PdfName Annot = new("Annot");

    /// <summary>The annotation rectangle.</summary>
    public static readonly PdfName Rect = new("Rect");

    /// <summary>The annotation flags.</summary>
    public static readonly PdfName F = new("F");

    /// <summary>The appearance dictionary.</summary>
    public static readonly PdfName AP = new("AP");

    /// <summary>The appearance state.</summary>
    public static readonly PdfName AS = new("AS");

    /// <summary>The catalog's permissions dictionary.</summary>
    public static readonly PdfName Perms = new("Perms");

    /// <summary>The DocMDP transform method and permissions entry.</summary>
    public static readonly PdfName DocMDP = new("DocMDP");

    /// <summary>The FieldMDP transform method.</summary>
    public static readonly PdfName FieldMDP = new("FieldMDP");

    /// <summary>The signature references entry.</summary>
    public static readonly PdfName Reference = new("Reference");

    /// <summary>The type of signature reference dictionaries.</summary>
    public static readonly PdfName SigRef = new("SigRef");

    /// <summary>The transform method entry.</summary>
    public static readonly PdfName TransformMethod = new("TransformMethod");

    /// <summary>The transform parameters entry.</summary>
    public static readonly PdfName TransformParams = new("TransformParams");

    /// <summary>The field lock or FieldMDP action entry.</summary>
    public static readonly PdfName Action = new("Action");

    /// <summary>The field lock action that locks every field.</summary>
    public static readonly PdfName All = new("All");

    /// <summary>The field lock action that locks the listed fields.</summary>
    public static readonly PdfName Include = new("Include");

    /// <summary>The field lock action that locks every field except the listed ones.</summary>
    public static readonly PdfName Exclude = new("Exclude");

    /// <summary>The transform parameters version entry.</summary>
    public static readonly PdfName V12 = new("1.2");

    /// <summary>The signature handler entry.</summary>
    public static readonly PdfName Filter = new("Filter");

    /// <summary>The default signature handler.</summary>
    public static readonly PdfName AdobePpkLite = new("Adobe.PPKLite");

    /// <summary>The signature encoding entry.</summary>
    public static readonly PdfName SubFilter = new("SubFilter");

    /// <summary>The PAdES CMS signature encoding.</summary>
    public static readonly PdfName CadesDetached = new("ETSI.CAdES.detached");

    /// <summary>The PKCS #7 detached signature encoding.</summary>
    public static readonly PdfName Pkcs7Detached = new("adbe.pkcs7.detached");

    /// <summary>The document timestamp encoding.</summary>
    public static readonly PdfName Rfc3161 = new("ETSI.RFC3161");

    /// <summary>The signed byte range entry.</summary>
    public static readonly PdfName ByteRange = new("ByteRange");

    /// <summary>The signing time entry.</summary>
    public static readonly PdfName M = new("M");

    /// <summary>The signer name entry.</summary>
    public static readonly PdfName Name = new("Name");

    /// <summary>The signing reason entry.</summary>
    public static readonly PdfName Reason = new("Reason");

    /// <summary>The signing location entry.</summary>
    public static readonly PdfName Location = new("Location");

    /// <summary>The signer contact information entry.</summary>
    public static readonly PdfName ContactInfo = new("ContactInfo");

    /// <summary>The document security store of long-term validation data.</summary>
    public static readonly PdfName Dss = new("DSS");

    /// <summary>The developer extensions entry.</summary>
    public static readonly PdfName Extensions = new("Extensions");

    /// <summary>The default resources of an interactive form.</summary>
    public static readonly PdfName DR = new("DR");

    /// <summary>The need-appearances flag of an interactive form.</summary>
    public static readonly PdfName NeedAppearances = new("NeedAppearances");
}

/// <summary>
///     One terminal form field found by <see cref="SignatureFieldReader"/>, with its inherited type and value.
/// </summary>
internal sealed class SignatureFieldEntry
{
    /// <summary>
    ///     Gets the fully qualified name: the partial names of the field and its ancestors joined with periods.
    /// </summary>
    public required string FullName { get; init; }

    /// <summary>
    ///     Gets the field dictionary.
    /// </summary>
    public required PdfDictionary Field { get; init; }

    /// <summary>
    ///     Gets the identity of the field dictionary when it is an indirect object.
    /// </summary>
    public PdfObjectId? FieldId { get; init; }

    /// <summary>
    ///     Gets the field type, inherited from an ancestor when the field has none.
    /// </summary>
    public PdfName? FieldType { get; init; }

    /// <summary>
    ///     Gets the resolved value dictionary (for signature fields, the signature dictionary), or null.
    /// </summary>
    public PdfDictionary? ValueDictionary { get; init; }

    /// <summary>
    ///     Gets the raw value entry, inherited when absent, or null when the field has no value.
    /// </summary>
    public PdfObject? Value { get; init; }

    /// <summary>
    ///     Gets the identity of the value object when the value is a reference.
    /// </summary>
    public PdfObjectId? ValueId { get; init; }

    /// <summary>
    ///     Gets the field's widget annotations: the field itself when merged, otherwise its kids without names.
    /// </summary>
    public IReadOnlyList<PdfDictionary> Widgets { get; init; } = [];

    /// <summary>
    ///     Gets the identities of the widgets that are indirect objects.
    /// </summary>
    public IReadOnlyList<PdfObjectId> WidgetIds { get; init; } = [];

    /// <summary>
    ///     Gets a value indicating whether the field is a signature field.
    /// </summary>
    public bool IsSignature => FieldType == SignatureNames.Sig;
}

/// <summary>
///     Reads the form fields of a document and the signature-related entries of its catalog and signatures.
/// </summary>
/// <remarks>
///     <para>
///         The field tree comes from an untrusted file, so the walk is bounded (nesting depth, number of fields) and
///         cycle-safe (a dictionary reached twice is visited once); damaged entries are skipped rather than thrown.
///         Terminal fields are reported with their fully qualified names and their inherited field type and value
///         (ISO 32000-2 §12.7.4). The catalog's DocMDP signature, the certification level and field lock recorded in
///         a signature's <c>/Reference</c> transforms, and field lock dictionaries are decoded here so that the
///         signer, the verifier, and the change analyzer read them the same way. Stateless and thread-safe; the
///         document is not (see <see cref="PdfDocument"/>).
///     </para>
/// </remarks>
internal static class SignatureFieldReader
{
    /// <summary>
    ///     The deepest field nesting walked.
    /// </summary>
    public const int MaxDepth = 64;

    /// <summary>
    ///     The largest number of field dictionaries walked.
    /// </summary>
    public const int MaxFields = 10_000;

    /// <summary>
    ///     Gets the document's interactive form dictionary.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The dictionary, or null when the document has none.</returns>
    public static PdfDictionary? GetAcroForm(PdfDocument document) =>
        document.Catalog.Get<PdfDictionary>(SignatureNames.AcroForm, document);

    /// <summary>
    ///     Reads every terminal field of the document's interactive form.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="isTruncated">Set when the walk stopped at a limit.</param>
    /// <returns>The fields in tree order.</returns>
    /// <exception cref="PdfException">Thrown by the document when a referenced object cannot be read.</exception>
    public static IReadOnlyList<SignatureFieldEntry> ReadFields(PdfDocument document, out bool isTruncated)
    {
        isTruncated = false;
        var result = new List<SignatureFieldEntry>();
        var roots = GetAcroForm(document)?.Get<PdfArray>(SignatureNames.Fields, document);
        if (roots is null)
        {
            return result;
        }

        // Depth-first walk in tree order with an explicit stack; the visited set ends cycles. Every queued node counts
        // against MaxFields as it is queued, so a huge array is never queued whole
        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<(PdfObject Node, string Parent, PdfName? Type, PdfObject? Value, int Depth)>();
        var queued = 0;
        var rootItems = TakeRoots(roots, ref queued, ref isTruncated);
        PushInReverse(stack, rootItems, string.Empty, null, null, 0);

        while (stack.TryPop(out var item))
        {
            if (item.Depth > MaxDepth || visited.Count >= MaxFields)
            {
                isTruncated = true;
                continue;
            }

            if (document.Resolve(item.Node) is not PdfDictionary field || !visited.Add(field))
            {
                continue;
            }

            // Name, inherited type and value
            var partial = field.Get<PdfString>(SignatureNames.T, document)?.ToText();
            var name = QualifiedName(item.Parent, partial);
            var type = field.Get<PdfName>(SignatureNames.FT, document) ?? item.Type;
            var value = field.Get(SignatureNames.V) ?? item.Value;

            // Kids with names are child fields; kids without names are the field's widgets
            var kids = field.Get<PdfArray>(SignatureNames.Kids, document);
            var childFields = TakeChildFields(document, kids, ref queued, ref isTruncated);
            if (childFields.Count > 0)
            {
                PushInReverse(stack, childFields, name, type, value, item.Depth + 1);
                continue;
            }

            result.Add(CreateEntry(document, item.Node, field, name, type, value, kids));
        }

        return result;
    }

    /// <summary>
    ///     Takes the root fields of the form, up to the field limit.
    /// </summary>
    /// <remarks>
    ///     Every node counts against <see cref="MaxFields"/> as it is queued, so a huge array is never queued whole.
    /// </remarks>
    /// <param name="roots">The form's field array.</param>
    /// <param name="queued">The number of nodes queued so far; advanced.</param>
    /// <param name="isTruncated">Set when the limit stopped the walk.</param>
    /// <returns>The root nodes in array order.</returns>
    private static List<PdfObject> TakeRoots(PdfArray roots, ref int queued, ref bool isTruncated)
    {
        var rootItems = new List<PdfObject>();
        foreach (var root in roots)
        {
            if (queued >= MaxFields)
            {
                isTruncated = true;
                break;
            }

            rootItems.Add(root);
            queued++;
        }

        return rootItems;
    }

    /// <summary>
    ///     Takes the kids of a field that are child fields (those with a partial name), up to the remaining capacity.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="kids">The kids array, or null.</param>
    /// <param name="queued">The number of nodes queued so far; advanced.</param>
    /// <param name="isTruncated">Set when the limit stopped the walk.</param>
    /// <returns>The child field nodes in array order; empty when the kids are widgets.</returns>
    private static List<PdfObject> TakeChildFields(PdfDocument document, PdfArray? kids, ref int queued, ref bool isTruncated)
    {
        var childFields = new List<PdfObject>();
        if (kids is null)
        {
            return childFields;
        }

        foreach (var kid in kids)
        {
            if (document.Resolve(kid) is not PdfDictionary child || !child.ContainsKey(SignatureNames.T))
            {
                continue;
            }

            if (queued >= MaxFields)
            {
                isTruncated = true;
                break;
            }

            childFields.Add(kid);
            queued++;
        }

        return childFields;
    }

    /// <summary>
    ///     Pushes nodes so that they are popped in their original order, keeping the walk in tree order.
    /// </summary>
    /// <param name="stack">The walk stack.</param>
    /// <param name="nodes">The nodes in tree order.</param>
    /// <param name="parent">The qualified name of their parent.</param>
    /// <param name="type">The inherited field type.</param>
    /// <param name="value">The inherited raw value.</param>
    /// <param name="depth">The nesting depth of the nodes.</param>
    private static void PushInReverse(
        Stack<(PdfObject Node, string Parent, PdfName? Type, PdfObject? Value, int Depth)> stack,
        List<PdfObject> nodes,
        string parent,
        PdfName? type,
        PdfObject? value,
        int depth)
    {
        for (var index = nodes.Count - 1; index >= 0; index--)
        {
            stack.Push((nodes[index], parent, type, value, depth));
        }
    }

    /// <summary>
    ///     Gets the signature dictionary the catalog names as the document's certification (DocMDP) signature.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="id">The identity of the signature dictionary when it is referenced.</param>
    /// <returns>The signature dictionary, or null when the document is not certified.</returns>
    public static PdfDictionary? GetDocMdpSignature(PdfDocument document, out PdfObjectId? id)
    {
        var entry = document.Catalog.Get<PdfDictionary>(SignatureNames.Perms, document)?.Get(SignatureNames.DocMDP);
        id = entry is PdfReference reference ? reference.Id : null;
        return document.Resolve(entry) as PdfDictionary;
    }

    /// <summary>
    ///     Gets the identity of the signature dictionary the catalog names as the document's certification (DocMDP)
    ///     signature.
    /// </summary>
    /// <remarks>
    ///     Only the reference is read; the dictionary it names is neither resolved nor checked, so the catalog's claim
    ///     can be compared with a signature's identity without trusting it.
    /// </remarks>
    /// <param name="document">The document.</param>
    /// <returns>The identity, or null when the catalog names no certification signature or names it directly.</returns>
    public static PdfObjectId? GetDocMdpId(PdfDocument document) =>
        document.Catalog.Get<PdfDictionary>(SignatureNames.Perms, document)?.Get(SignatureNames.DocMDP) is PdfReference reference
            ? reference.Id
            : null;

    /// <summary>
    ///     Reads the certification level a signature's DocMDP transform declares.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="signature">The signature dictionary.</param>
    /// <returns>The level (2 when <c>/P</c> is absent or invalid), or null when the signature has no DocMDP transform.</returns>
    public static PdfCertificationLevel? GetCertificationLevel(PdfDocument document, PdfDictionary signature)
    {
        var parameters = FindTransform(document, signature, SignatureNames.DocMDP);
        if (parameters is null)
        {
            return null;
        }

        return parameters.Get<PdfInteger>(SignatureNames.P, document)?.Value switch
        {
            1 => PdfCertificationLevel.NoChanges,
            3 => PdfCertificationLevel.FormFillingAndAnnotations,
            _ => PdfCertificationLevel.FormFilling,
        };
    }

    /// <summary>
    ///     Reads the certification level a signature's DocMDP transform declares, accepting only a consistent
    ///     declaration.
    /// </summary>
    /// <remarks>
    ///     A verifier uses this stricter reading to decide whether a signature is a certification signature at all: a
    ///     DocMDP transform whose <c>/P</c> is present but is not the integer 1, 2, or 3 does not declare a permission
    ///     level (ISO 32000-2 §12.8.2.2, Table 257), so it is not treated as one.
    /// </remarks>
    /// <param name="document">The document.</param>
    /// <param name="signature">The signature dictionary.</param>
    /// <returns>
    ///     The level (2 when <c>/P</c> is absent), or null when the signature has no DocMDP transform or its <c>/P</c>
    ///     is not 1, 2, or 3.
    /// </returns>
    public static PdfCertificationLevel? GetDeclaredCertificationLevel(PdfDocument document, PdfDictionary signature)
    {
        var parameters = FindTransform(document, signature, SignatureNames.DocMDP);
        if (parameters is null)
        {
            return null;
        }

        var permissions = parameters.Get(SignatureNames.P);
        if (permissions is null)
        {
            return PdfCertificationLevel.FormFilling;
        }

        return document.Resolve(permissions) is PdfInteger { Value: >= 1 and <= 3 } level
            ? (PdfCertificationLevel)level.Value
            : null;
    }

    /// <summary>
    ///     Reads the field lock a signature's FieldMDP transform declares.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="signature">The signature dictionary.</param>
    /// <returns>The lock, or null when the signature has no FieldMDP transform.</returns>
    public static PdfFieldLock? GetFieldLock(PdfDocument document, PdfDictionary signature)
    {
        var parameters = FindTransform(document, signature, SignatureNames.FieldMDP);
        return parameters is null ? null : ReadLock(document, parameters);
    }

    /// <summary>
    ///     Decodes a field lock dictionary or FieldMDP transform parameters (<c>/Action</c> and <c>/Fields</c>).
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="dictionary">The dictionary.</param>
    /// <returns>The lock; an unknown action locks every field.</returns>
    public static PdfFieldLock ReadLock(PdfDocument document, PdfDictionary dictionary)
    {
        var action = dictionary.Get<PdfName>(SignatureNames.Action, document);
        var fields = dictionary.Get<PdfArray>(SignatureNames.Fields, document)?
            .Select(item => document.Resolve(item))
            .OfType<PdfString>()
            .Select(text => text.ToText())
            .Where(text => text.Length > 0)
            .ToList() ?? [];
        var lockAction = PdfFieldLockAction.All;
        if (action == SignatureNames.Include)
        {
            lockAction = PdfFieldLockAction.Include;
        }
        else if (action == SignatureNames.Exclude)
        {
            lockAction = PdfFieldLockAction.Exclude;
        }

        return new PdfFieldLock { Action = lockAction, Fields = fields.AsReadOnly() };
    }

    /// <summary>
    ///     Joins a parent's fully qualified name and a partial name.
    /// </summary>
    /// <param name="parent">The parent's name; empty for a root field.</param>
    /// <param name="partial">The partial name, or null for a widget without a name.</param>
    /// <returns>The fully qualified name.</returns>
    private static string QualifiedName(string parent, string? partial)
    {
        if (partial is null)
        {
            return parent;
        }

        return parent.Length == 0 ? partial : parent + "." + partial;
    }

    /// <summary>
    ///     Finds the transform parameters of a signature reference with a transform method.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="signature">The signature dictionary.</param>
    /// <param name="method">The transform method.</param>
    /// <returns>The transform parameters (an empty dictionary when absent), or null when no reference uses the method.</returns>
    private static PdfDictionary? FindTransform(PdfDocument document, PdfDictionary signature, PdfName method)
    {
        var references = signature.Get<PdfArray>(SignatureNames.Reference, document);
        if (references is null)
        {
            return null;
        }

        foreach (var item in references.Take(MaxDepth))
        {
            if (document.Resolve(item) is PdfDictionary reference &&
                reference.Get<PdfName>(SignatureNames.TransformMethod, document) == method)
            {
                return reference.Get<PdfDictionary>(SignatureNames.TransformParams, document) ?? [];
            }
        }

        return null;
    }

    /// <summary>
    ///     Resolves a field value to a dictionary, tolerating a value object that cannot be read.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="value">The raw value, or null.</param>
    /// <returns>The dictionary, or null when absent, of another type, or unreadable.</returns>
    private static PdfDictionary? ResolveValue(PdfDocument document, PdfObject? value)
    {
        try
        {
            return document.Resolve(value) as PdfDictionary;
        }
        catch (PdfException)
        {
            // A damaged value is reported by the verifier as a malformed signature rather than hiding the field
            return null;
        }
    }

    /// <summary>
    ///     Creates the entry of a terminal field.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="node">The node as stored (a reference when indirect).</param>
    /// <param name="field">The field dictionary.</param>
    /// <param name="name">The fully qualified name.</param>
    /// <param name="type">The inherited field type.</param>
    /// <param name="value">The inherited raw value.</param>
    /// <param name="kids">The kids array, or null.</param>
    /// <returns>The entry.</returns>
    private static SignatureFieldEntry CreateEntry(
        PdfDocument document,
        PdfObject node,
        PdfDictionary field,
        string name,
        PdfName? type,
        PdfObject? value,
        PdfArray? kids)
    {
        // A field without kids is merged with its widget; otherwise its unnamed kids are the widgets
        var widgets = new List<PdfDictionary>();
        var widgetIds = new List<PdfObjectId>();
        if (kids is null || kids.Count == 0)
        {
            widgets.Add(field);
            if (node is PdfReference reference)
            {
                widgetIds.Add(reference.Id);
            }
        }
        else
        {
            CollectKidWidgets(document, kids, widgets, widgetIds);
        }

        return new SignatureFieldEntry
        {
            FullName = name,
            Field = field,
            FieldId = node is PdfReference fieldReference ? fieldReference.Id : null,
            FieldType = type,
            Value = value,
            ValueDictionary = ResolveValue(document, value),
            ValueId = value is PdfReference valueReference ? valueReference.Id : null,
            Widgets = widgets.AsReadOnly(),
            WidgetIds = widgetIds.AsReadOnly(),
        };
    }

    /// <summary>
    ///     Collects the widgets among the kids of a field, up to the field limit, skipping kids that are not dictionaries.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="kids">The kids array.</param>
    /// <param name="widgets">Receives the widget dictionaries.</param>
    /// <param name="widgetIds">Receives the identities of the widgets that are indirect objects.</param>
    private static void CollectKidWidgets(
        PdfDocument document,
        PdfArray kids,
        List<PdfDictionary> widgets,
        List<PdfObjectId> widgetIds)
    {
        foreach (var kid in kids.Take(MaxFields))
        {
            if (document.Resolve(kid) is not PdfDictionary widget)
            {
                continue;
            }

            widgets.Add(widget);
            if (kid is PdfReference kidReference)
            {
                widgetIds.Add(kidReference.Id);
            }
        }
    }
}
