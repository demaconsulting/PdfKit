using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The signature field a signature is placed in: an existing empty signature field, or a new field with its
///     page and rectangle.
/// </summary>
internal sealed class SignatureFieldTarget
{
    /// <summary>
    ///     Gets the fully qualified field name.
    /// </summary>
    public required string FullName { get; init; }

    /// <summary>
    ///     Gets the existing field to fill, or null for a new field.
    /// </summary>
    public SignatureFieldEntry? Existing { get; init; }

    /// <summary>
    ///     Gets the widget of the existing field, or null for a new field.
    /// </summary>
    public PdfDictionary? Widget { get; init; }

    /// <summary>
    ///     Gets the page the widget is on, or null when an existing widget's page is unknown.
    /// </summary>
    public PdfPage? Page { get; init; }

    /// <summary>
    ///     Gets the widget rectangle in page space; empty for an invisible signature.
    /// </summary>
    public PdfRectangle Rectangle { get; init; }

    /// <summary>
    ///     Gets the lock of the existing field, or null.
    /// </summary>
    public PdfFieldLock? FieldLock { get; init; }

    /// <summary>
    ///     Gets the page rotation the appearance compensates for.
    /// </summary>
    public int Rotation => Page?.Rotation ?? 0;
}

/// <summary>
///     Adds the form structure of a signature to a document: the signature field and widget (new, or an existing
///     empty field filled), the interactive form and its signature flags, the page's annotation list, and the
///     certification and field lock transforms.
/// </summary>
/// <remarks>
///     <para>
///         A new field is one merged field and widget annotation (<c>/FT /Sig</c>, <c>/Subtype /Widget</c>) with the
///         print and locked flags (<c>/F 132</c>), the page reference, the rectangle (zero for an invisible
///         signature), and the appearance; it is appended to the form's <c>/Fields</c> and the page's
///         <c>/Annots</c>, wherever those are stored (directly or as indirect objects). The interactive form is created
///         when missing, and <c>/SigFlags</c> gains SignaturesExist and AppendOnly (3), telling viewers to save the
///         document incrementally.
///     </para>
///     <para>
///         Certification adds a DocMDP signature reference (<c>/TransformMethod /DocMDP</c> with <c>/P</c>) and names
///         the signature in the catalog's <c>/Perms</c>; a field lock adds a FieldMDP signature reference and the
///         field's <c>/Lock</c> dictionary (ISO 32000-2 §12.8.2). All edits are made to the document's own objects,
///         so its incremental save writes exactly them. Stateless and thread-safe; the document is not.
///     </para>
/// </remarks>
internal static class SignatureFieldBuilder
{
    /// <summary>
    ///     The annotation flags of a signature widget: Print (4) and Locked (128).
    /// </summary>
    public const int AnnotationFlags = 132;

    /// <summary>
    ///     The signature flags SignaturesExist (1) and AppendOnly (2).
    /// </summary>
    private const int SignatureFlags = 3;

    /// <summary>
    ///     The largest number tried when choosing a default field name.
    /// </summary>
    private const int MaxDefaultNames = 100_000;

    /// <summary>
    ///     The type of transform parameters dictionaries.
    /// </summary>
    private static readonly PdfName TransformParamsType = new("TransformParams");

    /// <summary>
    ///     Chooses the field a signature is placed in and checks that it can be used.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="fields">The document's terminal fields.</param>
    /// <param name="fieldName">The requested field name, or null for a new field with a default name.</param>
    /// <param name="defaultPrefix">The prefix of default names (a number is appended).</param>
    /// <param name="pageIndex">The page of a new field.</param>
    /// <param name="rectangle">The rectangle of a new visible field, or null.</param>
    /// <returns>The target.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when a new field name is empty or contains a period, or a rectangle is given for an existing field.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the page index is outside the document.</exception>
    /// <exception cref="PdfSigningException">
    ///     Thrown when the named field is not a signature field, is already signed, has no widget, or the name is used
    ///     by a field hierarchy.
    /// </exception>
    public static SignatureFieldTarget Resolve(
        PdfDocument document,
        IReadOnlyList<SignatureFieldEntry> fields,
        string? fieldName,
        string defaultPrefix,
        int pageIndex,
        PdfRectangle? rectangle)
    {
        // An existing field of that name must be an empty signature field with a widget
        var existing = fieldName is null ? null : fields.FirstOrDefault(field => field.FullName == fieldName);
        if (existing is not null)
        {
            return ResolveExisting(document, existing, rectangle);
        }

        // A new field needs a fresh top-level name
        var name = fieldName ?? DefaultName(fields, defaultPrefix);
        if (name.Length == 0 || name.Contains('.', StringComparison.Ordinal))
        {
            throw new ArgumentException("A new signature field name must be non-empty and must not contain a period.", nameof(fieldName));
        }

        if (fields.Any(field => field.FullName.StartsWith(name + ".", StringComparison.Ordinal)))
        {
            throw new PdfSigningException($"The name \"{name}\" is already used by a field hierarchy.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, document.PageCount);
        return new SignatureFieldTarget
        {
            FullName = name,
            Page = document.Pages[pageIndex],
            Rectangle = rectangle ?? new PdfRectangle(0, 0, 0, 0),
        };
    }

    /// <summary>
    ///     Adds or fills the signature field and makes the interactive form announce signatures.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="target">The resolved target.</param>
    /// <param name="value">The reference to the signature or document timestamp dictionary.</param>
    /// <param name="appearance">
    ///     The reference to the appearance form, or null for none (document timestamps, which ISO 32000-2 recommends
    ///     to have no appearance).
    /// </param>
    /// <param name="fieldLock">The lock to record on a new field, or null.</param>
    /// <exception cref="PdfSigningException">Thrown when the page of a new field is not an indirect object.</exception>
    public static void Apply(
        PdfDocument document,
        SignatureFieldTarget target,
        PdfReference value,
        PdfReference? appearance,
        PdfFieldLock? fieldLock)
    {
        // An existing field receives the value and its widget the appearance
        if (target.Existing is not null)
        {
            target.Existing.Field[SignatureNames.V] = value;
            if (appearance is not null)
            {
                target.Widget![SignatureNames.AP] = new PdfDictionary { [SignatureNames.N] = appearance };
            }

            EnsureForm(document);
            return;
        }

        AddWidget(document, target, value, appearance, fieldLock);
    }

    /// <summary>
    ///     Adds a new empty signature field, without a value and appearance, for a later signer to sign.
    /// </summary>
    /// <remarks>
    ///     The field is the same merged field and widget as a signed new field, minus <c>/V</c> and <c>/AP</c>, so that
    ///     signing it later (<see cref="Resolve"/> then <see cref="Apply"/>) only adds the value and appearance. A
    ///     field lock is recorded in the field's own <c>/Lock</c> dictionary, which every later signature of the field
    ///     must apply. The form's signature flags are set, as for a signed field.
    /// </remarks>
    /// <param name="document">The document to add the field to.</param>
    /// <param name="fields">The document's terminal fields.</param>
    /// <param name="fieldName">The name of the new field.</param>
    /// <param name="pageIndex">The page of the widget.</param>
    /// <param name="rectangle">The rectangle of the widget, or null for an invisible field (an empty rectangle).</param>
    /// <param name="fieldLock">The lock to record on the field, or null.</param>
    /// <exception cref="ArgumentException">Thrown when the name is empty or contains a period.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the page index is outside the document.</exception>
    /// <exception cref="PdfSigningException">
    ///     Thrown when a field of that name exists, the name is used by a field hierarchy, or the page is not an
    ///     indirect object.
    /// </exception>
    public static void AddEmpty(
        PdfDocument document,
        IReadOnlyList<SignatureFieldEntry> fields,
        string fieldName,
        int pageIndex,
        PdfRectangle? rectangle,
        PdfFieldLock? fieldLock)
    {
        // The name must be new; filling an existing field is signing, not adding
        if (fields.Any(field => field.FullName == fieldName))
        {
            throw new PdfSigningException($"A field named \"{fieldName}\" already exists.");
        }

        var target = Resolve(document, fields, fieldName, "Signature", pageIndex, rectangle);
        AddWidget(document, target, null, null, fieldLock);
    }

    /// <summary>
    ///     Adds a new merged field and widget on the target's page and records it in the form and the page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="target">The resolved new-field target.</param>
    /// <param name="value">The reference to the signature dictionary, or null for an empty field.</param>
    /// <param name="appearance">The reference to the appearance form, or null for none.</param>
    /// <param name="fieldLock">The lock to record on the field, or null.</param>
    /// <exception cref="PdfSigningException">Thrown when the page is not an indirect object.</exception>
    private static void AddWidget(
        PdfDocument document,
        SignatureFieldTarget target,
        PdfReference? value,
        PdfReference? appearance,
        PdfFieldLock? fieldLock)
    {
        // A new merged field and widget on the page
        var page = target.Page!;
        if (page.ObjectId is not { } pageId)
        {
            throw new PdfSigningException("The page of the signature is not an indirect object and cannot be referenced.");
        }

        var widget = new PdfDictionary
        {
            [SignatureNames.Type] = SignatureNames.Annot,
            [SignatureNames.Subtype] = SignatureNames.Widget,
            [SignatureNames.FT] = SignatureNames.Sig,
            [SignatureNames.T] = PdfString.FromText(target.FullName),
            [SignatureNames.F] = new PdfInteger(AnnotationFlags),
            [SignatureNames.P] = new PdfReference(pageId),
            [SignatureNames.Rect] = ToArray(target.Rectangle),
        };
        if (value is not null)
        {
            widget[SignatureNames.V] = value;
        }

        if (appearance is not null)
        {
            widget[SignatureNames.AP] = new PdfDictionary { [SignatureNames.N] = appearance };
        }

        if (fieldLock is not null)
        {
            widget[SignatureNames.Lock] = WriteLock(fieldLock, SignatureNames.SigFieldLock);
        }

        var reference = document.AddObject(widget);
        GetOrAddArray(document, EnsureForm(document), SignatureNames.Fields).Add(reference);
        GetOrAddArray(document, page.Dictionary, SignatureNames.Annots).Add(reference);
    }

    /// <summary>
    ///     Makes a signature the certification signature of the document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="signature">The signature dictionary.</param>
    /// <param name="signatureReference">The reference to the signature dictionary.</param>
    /// <param name="level">The permitted changes.</param>
    public static void Certify(
        PdfDocument document,
        PdfDictionary signature,
        PdfReference signatureReference,
        PdfCertificationLevel level)
    {
        // The DocMDP signature reference with the permissions
        AddReference(signature, SignatureNames.DocMDP, new PdfDictionary
        {
            [SignatureNames.Type] = TransformParamsType,
            [SignatureNames.P] = new PdfInteger((int)level),
            [SignatureNames.V] = SignatureNames.V12,
        });

        // The catalog names the certification signature in its permissions
        var catalog = document.Catalog;
        if (catalog.Get<PdfDictionary>(SignatureNames.Perms, document) is { } permissions)
        {
            permissions[SignatureNames.DocMDP] = signatureReference;
        }
        else
        {
            catalog[SignatureNames.Perms] = new PdfDictionary { [SignatureNames.DocMDP] = signatureReference };
        }
    }

    /// <summary>
    ///     Records a field lock in a signature as a FieldMDP signature reference.
    /// </summary>
    /// <param name="signature">The signature dictionary.</param>
    /// <param name="fieldLock">The lock.</param>
    public static void AddFieldLock(PdfDictionary signature, PdfFieldLock fieldLock) =>
        AddReference(signature, SignatureNames.FieldMDP, WriteLock(fieldLock, TransformParamsType, includeVersion: true));

    /// <summary>
    ///     Resolves an existing field as the target.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="existing">The field.</param>
    /// <param name="rectangle">The rectangle requested by the caller, which must be null.</param>
    /// <returns>The target.</returns>
    private static SignatureFieldTarget ResolveExisting(PdfDocument document, SignatureFieldEntry existing, PdfRectangle? rectangle)
    {
        if (!existing.IsSignature)
        {
            throw new PdfSigningException($"The field \"{existing.FullName}\" is not a signature field.");
        }

        if (existing.Value is not null and not PdfNull)
        {
            throw new PdfSigningException($"The signature field \"{existing.FullName}\" is already signed.");
        }

        if (rectangle is not null)
        {
            throw new ArgumentException(
                "An existing signature field keeps its own rectangle; the appearance rectangle must be null.", nameof(rectangle));
        }

        var widget = existing.Widgets.Count > 0
            ? existing.Widgets[0]
            : throw new PdfSigningException($"The signature field \"{existing.FullName}\" has no widget.");
        var lockDictionary = existing.Field.Get<PdfDictionary>(SignatureNames.Lock, document);
        return new SignatureFieldTarget
        {
            FullName = existing.FullName,
            Existing = existing,
            Widget = widget,
            Page = FindPage(document, widget),
            Rectangle = ReadRectangle(document, widget),
            FieldLock = lockDictionary is null ? null : SignatureFieldReader.ReadLock(document, lockDictionary),
        };
    }

    /// <summary>
    ///     Chooses the first free default name: the prefix followed by 1, 2, and so on.
    /// </summary>
    /// <param name="fields">The existing fields.</param>
    /// <param name="prefix">The prefix.</param>
    /// <returns>The name.</returns>
    private static string DefaultName(IReadOnlyList<SignatureFieldEntry> fields, string prefix)
    {
        var used = fields.Select(field => field.FullName.Split('.')[0]).ToHashSet(StringComparer.Ordinal);
        for (var number = 1; number < MaxDefaultNames; number++)
        {
            var name = prefix + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!used.Contains(name))
            {
                return name;
            }
        }

        throw new PdfSigningException("No free default signature field name is left.");
    }

    /// <summary>
    ///     Finds the page a widget is on, through its <c>/P</c> entry or the pages' annotation lists.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="widget">The widget.</param>
    /// <returns>The page, or null when not found.</returns>
    private static PdfPage? FindPage(PdfDocument document, PdfDictionary widget)
    {
        if (widget.Get(SignatureNames.P) is PdfReference pageReference &&
            document.Pages.FirstOrDefault(page => page.ObjectId == pageReference.Id) is { } byReference)
        {
            return byReference;
        }

        return document.Pages.FirstOrDefault(page =>
            page.Dictionary.Get<PdfArray>(SignatureNames.Annots, document)?.Any(item => ReferenceEquals(document.Resolve(item), widget)) == true);
    }

    /// <summary>
    ///     Reads a widget's rectangle, normalized.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="widget">The widget.</param>
    /// <returns>The rectangle, or an empty one when missing or malformed.</returns>
    private static PdfRectangle ReadRectangle(PdfDocument document, PdfDictionary widget)
    {
        var array = widget.Get<PdfArray>(SignatureNames.Rect, document);
        if (array is not { Count: 4 } || array.Any(item => document.Resolve(item) is not PdfNumber))
        {
            return new PdfRectangle(0, 0, 0, 0);
        }

        var values = array.Select(item => ((PdfNumber)document.Resolve(item)).ToDouble()).ToArray();
        if (values.Any(value => !double.IsFinite(value)))
        {
            return new PdfRectangle(0, 0, 0, 0);
        }

        return new PdfRectangle(
            Math.Min(values[0], values[2]),
            Math.Min(values[1], values[3]),
            Math.Max(values[0], values[2]),
            Math.Max(values[1], values[3]));
    }

    /// <summary>
    ///     Gets the interactive form, creating it as an indirect object when missing, and sets the signature flags.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The interactive form dictionary.</returns>
    private static PdfDictionary EnsureForm(PdfDocument document)
    {
        var form = SignatureFieldReader.GetAcroForm(document);
        if (form is null)
        {
            form = new PdfDictionary { [SignatureNames.Fields] = new PdfArray() };
            document.Catalog[SignatureNames.AcroForm] = document.AddObject(form);
        }

        // SignaturesExist and AppendOnly, keeping any other flags
        var flags = form.Get<PdfInteger>(SignatureNames.SigFlags, document)?.Value ?? 0;
        if ((flags & SignatureFlags) != SignatureFlags)
        {
            form[SignatureNames.SigFlags] = new PdfInteger(flags | SignatureFlags);
        }

        return form;
    }

    /// <summary>
    ///     Gets an array entry of a dictionary, wherever it is stored, creating a direct one when missing.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The entry name.</param>
    /// <returns>The array, which the caller extends.</returns>
    private static PdfArray GetOrAddArray(PdfDocument document, PdfDictionary dictionary, PdfName key)
    {
        if (dictionary.Get<PdfArray>(key, document) is { } array)
        {
            return array;
        }

        var created = new PdfArray();
        dictionary[key] = created;
        return created;
    }

    /// <summary>
    ///     Appends a signature reference dictionary to a signature's <c>/Reference</c> array.
    /// </summary>
    /// <param name="signature">The signature dictionary.</param>
    /// <param name="method">The transform method.</param>
    /// <param name="parameters">The transform parameters.</param>
    private static void AddReference(PdfDictionary signature, PdfName method, PdfDictionary parameters)
    {
        if (signature.Get(SignatureNames.Reference) is not PdfArray references)
        {
            references = [];
            signature[SignatureNames.Reference] = references;
        }

        references.Add(new PdfDictionary
        {
            [SignatureNames.Type] = SignatureNames.SigRef,
            [SignatureNames.TransformMethod] = method,
            [SignatureNames.TransformParams] = parameters,
        });
    }

    /// <summary>
    ///     Writes a field lock as a dictionary with <c>/Action</c> and, unless every field is locked, <c>/Fields</c>.
    /// </summary>
    /// <param name="fieldLock">The lock.</param>
    /// <param name="type">The dictionary type.</param>
    /// <param name="includeVersion">Whether to add <c>/V /1.2</c> (transform parameters).</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary WriteLock(PdfFieldLock fieldLock, PdfName type, bool includeVersion = false)
    {
        var dictionary = new PdfDictionary
        {
            [SignatureNames.Type] = type,
            [SignatureNames.Action] = fieldLock.Action switch
            {
                PdfFieldLockAction.Include => SignatureNames.Include,
                PdfFieldLockAction.Exclude => SignatureNames.Exclude,
                _ => SignatureNames.All,
            },
        };
        if (fieldLock.Action != PdfFieldLockAction.All)
        {
            dictionary[SignatureNames.Fields] = new PdfArray(fieldLock.Fields.Select(name => (PdfObject)PdfString.FromText(name)));
        }

        if (includeVersion)
        {
            dictionary[SignatureNames.V] = SignatureNames.V12;
        }

        return dictionary;
    }

    /// <summary>
    ///     Writes a rectangle as a PDF array.
    /// </summary>
    /// <param name="rectangle">The rectangle.</param>
    /// <returns>The array <c>[left bottom right top]</c>.</returns>
    private static PdfArray ToArray(PdfRectangle rectangle) =>
        [
            new PdfReal(rectangle.Left), new PdfReal(rectangle.Bottom),
            new PdfReal(rectangle.Right), new PdfReal(rectangle.Top),
        ];
}
