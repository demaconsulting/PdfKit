using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An action: what happens when a link or another interactive element is activated.
/// </summary>
/// <remarks>
///     <para>
///         An action is a dictionary whose <c>/S</c> entry names its type (ISO 32000-2 §12.6). The types that links
///         use most are read into subclasses: <see cref="PdfUriAction"/> (<c>/URI</c>), <see cref="PdfGoToAction"/>
///         (<c>/GoTo</c>, with its destination resolved in the document), <see cref="PdfRemoteGoToAction"/>
///         (<c>/GoToR</c>), <see cref="PdfLaunchAction"/> (<c>/Launch</c>), and <see cref="PdfNamedAction"/>
///         (<c>/Named</c>). Every other type, and an action without a type, is a <see cref="PdfAction"/> that exposes
///         its type and dictionary for the caller to interpret. Remote and launch actions are reported as written:
///         the file they name is not opened or checked. Chained actions (<c>/Next</c>) are not followed; they remain
///         in <see cref="Dictionary"/>.
///     </para>
///     <para>
///         Actions are read with their annotation and never throw for malformed data: entries that are missing,
///         of the wrong type, or cannot be loaded read as <see langword="null"/>. An instance is an immutable snapshot
///         and thread-safe; <see cref="Dictionary"/> is the document's own mutable dictionary. Instances are created
///         only by the library.
///     </para>
/// </remarks>
public class PdfAction
{
    /// <summary>
    ///     The name of the action type entry.
    /// </summary>
    private static readonly PdfName TypeKey = new("S");

    /// <summary>
    ///     The name of the file specification entry of remote and launch actions.
    /// </summary>
    private static readonly PdfName FileKey = new("F");

    /// <summary>
    ///     The name of the Unicode file name entry of a file specification dictionary.
    /// </summary>
    private static readonly PdfName UnicodeFileKey = new("UF");

    /// <summary>
    ///     The name of the Windows-specific launch parameters entry.
    /// </summary>
    private static readonly PdfName WindowsKey = new("Win");

    /// <summary>
    ///     The name of the new-window flag of remote and launch actions.
    /// </summary>
    private static readonly PdfName NewWindowKey = new("NewWindow");

    /// <summary>
    ///     A UTF-8 decoder that refuses invalid sequences, used to recognize UTF-8 URIs.
    /// </summary>
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfAction"/> class.
    /// </summary>
    /// <param name="dictionary">The action dictionary; must not be null.</param>
    /// <param name="objectId">The identifier of the action object, or <see langword="null"/> when it is direct.</param>
    /// <param name="resolver">The resolver for the type entry; must not be null.</param>
    internal PdfAction(PdfDictionary dictionary, PdfObjectId? objectId, IPdfObjectResolver resolver)
    {
        Dictionary = dictionary;
        ObjectId = objectId;
        Type = NameTreeReader.TryResolve(dictionary.Get(TypeKey), resolver) as PdfName;
    }

    /// <summary>
    ///     Gets the action type (<c>/S</c>), for example <c>/URI</c> or <c>/JavaScript</c>; <see langword="null"/> when
    ///     it is missing or not a name.
    /// </summary>
    public PdfName? Type { get; }

    /// <summary>
    ///     Gets the action dictionary as stored in the document.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and the properties of this read model, which was
    ///     read once, do not change with it.
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the identifier of the action object, or <see langword="null"/> when the action is written directly.
    /// </summary>
    public PdfObjectId? ObjectId { get; }

    /// <summary>
    ///     Describes the action, for diagnostics.
    /// </summary>
    /// <returns>The action type, for example <c>/URI action</c>.</returns>
    public override string ToString() => $"{Type?.ToString() ?? "untyped"} action";

    /// <summary>
    ///     Reads an action into the subclass for its type.
    /// </summary>
    /// <param name="value">The action value (for example a link's <c>/A</c>); may be null.</param>
    /// <param name="resolver">The resolver for references; must not be null.</param>
    /// <param name="document">The document that resolves GoTo destinations, or <see langword="null"/>.</param>
    /// <returns>The action, or <see langword="null"/> when the value is not a dictionary.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfAction? Read(PdfObject? value, IPdfObjectResolver resolver, PdfDocument? document)
    {
        if (NameTreeReader.TryResolve(value, resolver) is not PdfDictionary dictionary)
        {
            return null;
        }

        var objectId = (value as PdfReference)?.Id;
        var type = NameTreeReader.TryResolve(dictionary.Get(TypeKey), resolver) as PdfName;
        return type?.Value switch
        {
            "URI" => new PdfUriAction(dictionary, objectId, resolver),
            "GoTo" => new PdfGoToAction(dictionary, objectId, resolver, document),
            "GoToR" => new PdfRemoteGoToAction(dictionary, objectId, resolver),
            "Launch" => new PdfLaunchAction(dictionary, objectId, resolver),
            "Named" => new PdfNamedAction(dictionary, objectId, resolver),
            _ => new PdfAction(dictionary, objectId, resolver),
        };
    }

    /// <summary>
    ///     Reads the file specification of a remote or launch action: <c>/F</c>, or for launch actions only the
    ///     <c>/F</c> of the Windows parameters when <c>/F</c> is absent.
    /// </summary>
    /// <param name="dictionary">The action dictionary.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="allowWindowsFallback">
    ///     Whether the <c>/Win</c> dictionary may supply the file; true only for launch actions, as <c>/Win</c> is
    ///     defined for them alone.
    /// </param>
    /// <returns>The resolved file specification (a string or a dictionary), or <see langword="null"/>.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private protected static PdfObject? ReadFileSpecification(
        PdfDictionary dictionary,
        IPdfObjectResolver resolver,
        bool allowWindowsFallback)
    {
        var file = NameTreeReader.TryResolve(dictionary.Get(FileKey), resolver);
        if (allowWindowsFallback &&
            file is null or PdfNull &&
            NameTreeReader.TryResolve(dictionary.Get(WindowsKey), resolver) is PdfDictionary windows)
        {
            file = NameTreeReader.TryResolve(windows.Get(FileKey), resolver);
        }

        return file is PdfString or PdfDictionary ? file : null;
    }

    /// <summary>
    ///     Gets the file name of a file specification: the string itself, or a dictionary's <c>/UF</c> or <c>/F</c>.
    /// </summary>
    /// <param name="specification">The resolved file specification, or <see langword="null"/>.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The file name decoded as text, or <see langword="null"/>.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private protected static string? ReadFileName(PdfObject? specification, IPdfObjectResolver resolver) => specification switch
    {
        PdfString text => text.ToText(),
        PdfDictionary dictionary =>
            (NameTreeReader.TryResolve(dictionary.Get(UnicodeFileKey), resolver) as PdfString ??
             NameTreeReader.TryResolve(dictionary.Get(FileKey), resolver) as PdfString)?.ToText(),
        _ => null,
    };

    /// <summary>
    ///     Reads the <c>/NewWindow</c> flag of a remote or launch action.
    /// </summary>
    /// <param name="dictionary">The action dictionary.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The flag, or <see langword="null"/> when it is absent or not a boolean (the viewer decides).</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private protected static bool? ReadNewWindow(PdfDictionary dictionary, IPdfObjectResolver resolver) =>
        (NameTreeReader.TryResolve(dictionary.Get(NewWindowKey), resolver) as PdfBoolean)?.Value;

    /// <summary>
    ///     Decodes a URI string: text with a byte order mark as a text string, otherwise valid UTF-8 as UTF-8 and
    ///     anything else as PDFDocEncoding.
    /// </summary>
    /// <remarks>
    ///     The standard writes URIs as 7-bit ASCII, but producers often write UTF-8 bytes for international
    ///     addresses; decoding those as PDFDocEncoding would garble them.
    /// </remarks>
    /// <param name="value">The URI string.</param>
    /// <returns>The decoded URI.</returns>
    private protected static string DecodeUri(PdfString value)
    {
        var bytes = value.Bytes.Span;
        var hasByteOrderMark = bytes is [0xFE, 0xFF, ..] or [0xEF, 0xBB, 0xBF, ..];
        if (!hasByteOrderMark)
        {
            try
            {
                return StrictUtf8.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                // Not UTF-8: fall back to the text string decoding below
            }
        }

        return value.ToText();
    }
}

/// <summary>
///     A URI action (<c>/S /URI</c>): opens a uniform resource identifier, typically a web address.
/// </summary>
/// <remarks>
///     Thread-safe snapshot; see <see cref="PdfAction"/>.
/// </remarks>
public sealed class PdfUriAction : PdfAction
{
    /// <summary>
    ///     The name of the URI entry.
    /// </summary>
    private static readonly PdfName UriKey = new("URI");

    /// <summary>
    ///     The name of the map flag entry.
    /// </summary>
    private static readonly PdfName IsMapKey = new("IsMap");

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfUriAction"/> class.
    /// </summary>
    /// <param name="dictionary">The action dictionary; must not be null.</param>
    /// <param name="objectId">The identifier of the action object, or <see langword="null"/>.</param>
    /// <param name="resolver">The resolver; must not be null.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfUriAction(PdfDictionary dictionary, PdfObjectId? objectId, IPdfObjectResolver resolver)
        : base(dictionary, objectId, resolver)
    {
        Uri = NameTreeReader.TryResolve(dictionary.Get(UriKey), resolver) is PdfString uri ? DecodeUri(uri) : null;
        IsMap = (NameTreeReader.TryResolve(dictionary.Get(IsMapKey), resolver) as PdfBoolean)?.Value ?? false;
    }

    /// <summary>
    ///     Gets the URI as written (<c>/URI</c>): ASCII or UTF-8 bytes decoded, a byte-order-marked text string decoded
    ///     as text; <see langword="null"/> when missing or not a string. It is not validated or made absolute (a
    ///     relative URI is resolved against the catalog's <c>/URI /Base</c> by viewers).
    /// </summary>
    public string? Uri { get; }

    /// <summary>
    ///     Gets a value indicating whether the click position is appended to the URI (<c>/IsMap</c>, for server-side
    ///     image maps).
    /// </summary>
    public bool IsMap { get; }
}

/// <summary>
///     A go-to action (<c>/S /GoTo</c>): shows a destination in the same document.
/// </summary>
/// <remarks>
///     Thread-safe snapshot; see <see cref="PdfAction"/>.
/// </remarks>
public sealed class PdfGoToAction : PdfAction
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfGoToAction"/> class.
    /// </summary>
    /// <param name="dictionary">The action dictionary; must not be null.</param>
    /// <param name="objectId">The identifier of the action object, or <see langword="null"/>.</param>
    /// <param name="resolver">The resolver; must not be null.</param>
    /// <param name="document">The document that resolves the destination, or <see langword="null"/>.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfGoToAction(PdfDictionary dictionary, PdfObjectId? objectId, IPdfObjectResolver resolver, PdfDocument? document)
        : base(dictionary, objectId, resolver) =>
        Destination = PdfDestination.Read(dictionary.Get(PdfNames.D), resolver, document);

    /// <summary>
    ///     Gets the destination (<c>/D</c>), resolved in the document; <see langword="null"/> when missing.
    /// </summary>
    public PdfDestination? Destination { get; }
}

/// <summary>
///     A remote go-to action (<c>/S /GoToR</c>): shows a destination in another PDF file. Reported as written.
/// </summary>
/// <remarks>
///     The destination belongs to the other file, so it is not resolved: <see cref="Destination"/> is the raw value
///     (an explicit array whose page is a zero-based page number, or a name or string). Thread-safe snapshot; see
///     <see cref="PdfAction"/>.
/// </remarks>
public sealed class PdfRemoteGoToAction : PdfAction
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfRemoteGoToAction"/> class.
    /// </summary>
    /// <param name="dictionary">The action dictionary; must not be null.</param>
    /// <param name="objectId">The identifier of the action object, or <see langword="null"/>.</param>
    /// <param name="resolver">The resolver; must not be null.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfRemoteGoToAction(PdfDictionary dictionary, PdfObjectId? objectId, IPdfObjectResolver resolver)
        : base(dictionary, objectId, resolver)
    {
        FileSpecification = ReadFileSpecification(dictionary, resolver, allowWindowsFallback: false);
        FileName = ReadFileName(FileSpecification, resolver);
        Destination = NameTreeReader.TryResolve(dictionary.Get(PdfNames.D), resolver) is { } destination and not PdfNull ? destination : null;
        NewWindow = ReadNewWindow(dictionary, resolver);
    }

    /// <summary>
    ///     Gets the file specification (<c>/F</c>) as written: a string or a file specification dictionary;
    ///     <see langword="null"/> when missing.
    /// </summary>
    public PdfObject? FileSpecification { get; }

    /// <summary>
    ///     Gets the file name of <see cref="FileSpecification"/> (the string, or the dictionary's <c>/UF</c> or
    ///     <c>/F</c>), decoded as text; <see langword="null"/> when there is none.
    /// </summary>
    public string? FileName { get; }

    /// <summary>
    ///     Gets the destination in the other file (<c>/D</c>) as written, resolved from references; <see langword="null"/>
    ///     when missing.
    /// </summary>
    public PdfObject? Destination { get; }

    /// <summary>
    ///     Gets the <c>/NewWindow</c> flag, or <see langword="null"/> when the viewer decides.
    /// </summary>
    public bool? NewWindow { get; }
}

/// <summary>
///     A launch action (<c>/S /Launch</c>): opens or runs a file. Reported as written; nothing is launched or checked.
/// </summary>
/// <remarks>
///     Thread-safe snapshot; see <see cref="PdfAction"/>.
/// </remarks>
public sealed class PdfLaunchAction : PdfAction
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfLaunchAction"/> class.
    /// </summary>
    /// <param name="dictionary">The action dictionary; must not be null.</param>
    /// <param name="objectId">The identifier of the action object, or <see langword="null"/>.</param>
    /// <param name="resolver">The resolver; must not be null.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfLaunchAction(PdfDictionary dictionary, PdfObjectId? objectId, IPdfObjectResolver resolver)
        : base(dictionary, objectId, resolver)
    {
        FileSpecification = ReadFileSpecification(dictionary, resolver, allowWindowsFallback: true);
        FileName = ReadFileName(FileSpecification, resolver);
        NewWindow = ReadNewWindow(dictionary, resolver);
    }

    /// <summary>
    ///     Gets the file specification (<c>/F</c>, or the <c>/F</c> of the <c>/Win</c> parameters) as written: a string
    ///     or a file specification dictionary; <see langword="null"/> when missing.
    /// </summary>
    public PdfObject? FileSpecification { get; }

    /// <summary>
    ///     Gets the file name of <see cref="FileSpecification"/>, decoded as text; <see langword="null"/> when there is
    ///     none.
    /// </summary>
    public string? FileName { get; }

    /// <summary>
    ///     Gets the <c>/NewWindow</c> flag, or <see langword="null"/> when the viewer decides.
    /// </summary>
    public bool? NewWindow { get; }
}

/// <summary>
///     A named action (<c>/S /Named</c>): a viewer command such as <c>/NextPage</c> or <c>/PrevPage</c>.
/// </summary>
/// <remarks>
///     Thread-safe snapshot; see <see cref="PdfAction"/>.
/// </remarks>
public sealed class PdfNamedAction : PdfAction
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfNamedAction"/> class.
    /// </summary>
    /// <param name="dictionary">The action dictionary; must not be null.</param>
    /// <param name="objectId">The identifier of the action object, or <see langword="null"/>.</param>
    /// <param name="resolver">The resolver; must not be null.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfNamedAction(PdfDictionary dictionary, PdfObjectId? objectId, IPdfObjectResolver resolver)
        : base(dictionary, objectId, resolver) =>
        Name = NameTreeReader.TryResolve(dictionary.Get(PdfNames.N), resolver) as PdfName;

    /// <summary>
    ///     Gets the command (<c>/N</c>), for example <c>/NextPage</c>, <c>/PrevPage</c>, <c>/FirstPage</c>, or
    ///     <c>/LastPage</c>; <see langword="null"/> when missing or not a name.
    /// </summary>
    public PdfName? Name { get; }
}
