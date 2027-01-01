using System.Collections.ObjectModel;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The document information dictionary: title, author, and the other descriptive entries.
/// </summary>
/// <remarks>
///     <para>
///         The trailer's <c>/Info</c> entry names the document information dictionary (ISO 32000-2 §14.3.3). The
///         text entries are decoded with <see cref="PdfString.ToText"/>, so UTF-16, UTF-8, and PDFDocEncoding
///         strings all read correctly, and the dates are parsed with <see cref="PdfDate.TryParse"/>. An entry that
///         is missing, not a string, or not a valid date reads as <see langword="null"/>; a document without
///         <c>/Info</c> has an empty dictionary and every property null. PDF 2.0 deprecates the dictionary in favor
///         of XMP metadata, but most documents still carry it.
///     </para>
///     <para>
///         The values are read once when the instance is created. Setting a property writes the entry into
///         <see cref="Dictionary"/> (text with <see cref="PdfString.FromText"/>, dates with
///         <see cref="PdfDate.Format"/>) and reads the property back from it, so the property always reports what
///         a save writes; setting <see langword="null"/> removes the entry. When the document had no information
///         dictionary, or held it directly in the trailer rather than as an object, the first change adds
///         <see cref="Dictionary"/> to the document as a new object and names it in the trailer, so that an
///         incremental save writes the change and merely reading the information never changes the document.
///         The first change may be made through a property or directly to <see cref="Dictionary"/> (for example
///         a custom entry); reads and changes that change nothing (such as removing an absent entry) never add
///         it. Nothing is stamped
///         automatically (for example no producer or modification date). Like the document, an instance is not
///         thread-safe; <see cref="Dictionary"/> is the document's own mutable dictionary and gives access to
///         custom entries. After the document is disposed, the setters throw
///         <see cref="ObjectDisposedException"/> and leave the dictionary unchanged.
///     </para>
/// </remarks>
public sealed class PdfDocumentInfo
{
    /// <summary>
    ///     The resolver for entries written as indirect references.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The action that throws <see cref="ObjectDisposedException"/> when the owning document has been
    ///     disposed, or <see langword="null"/> when there is no owning document to check.
    /// </summary>
    private readonly Action? _ensureOpen;

    /// <summary>
    ///     The action that adds the dictionary to the document as an object on the first change;
    ///     <see langword="null"/> once done or when the dictionary already is an object of the document.
    /// </summary>
    private Action<PdfDictionary>? _attach;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfDocumentInfo"/> class by reading a document
    ///     information dictionary.
    /// </summary>
    /// <remarks>
    ///     When <paramref name="attach"/> is given, it is installed as the dictionary's change handler, so that the
    ///     first real change, made through a property or directly to the dictionary, adds the dictionary to the
    ///     document first; the handler is removed once the dictionary has been added.
    /// </remarks>
    /// <param name="dictionary">The document information dictionary; must not be null (empty when absent).</param>
    /// <param name="resolver">The resolver for entries written as indirect references; must not be null.</param>
    /// <param name="attach">
    ///     The action that adds <paramref name="dictionary"/> to the document as an object and names it in the
    ///     trailer, called once before the first change; <see langword="null"/> when the dictionary already is an
    ///     object of the document.
    /// </param>
    /// <param name="ensureOpen">
    ///     The action that throws <see cref="ObjectDisposedException"/> when the owning document has been
    ///     disposed, called before every property set and before the dictionary is added to the document;
    ///     <see langword="null"/> when there is no document to check.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> or <paramref name="resolver"/> is null.</exception>
    /// <exception cref="PdfFormatException">Thrown when loading an indirect entry fails.</exception>
    internal PdfDocumentInfo(
        PdfDictionary dictionary,
        IPdfObjectResolver resolver,
        Action<PdfDictionary>? attach = null,
        Action? ensureOpen = null)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        ArgumentNullException.ThrowIfNull(resolver);
        Dictionary = dictionary;
        _resolver = resolver;
        _ensureOpen = ensureOpen;
        _title = ReadText(PdfNames.Title);
        _author = ReadText(PdfNames.Author);
        _subject = ReadText(PdfNames.Subject);
        _keywords = ReadText(PdfNames.Keywords);
        _creator = ReadText(PdfNames.Creator);
        _producer = ReadText(PdfNames.Producer);
        _creationDate = ReadDate(PdfNames.CreationDate);
        _modificationDate = ReadDate(PdfNames.ModDate);
        _trapped = ReadTrapped();

        // A dictionary that does not belong to the document yet is added on its first real change, however made
        if (attach is not null)
        {
            _attach = attach;
            dictionary.Changing = OnFirstChange;
        }
    }

    /// <summary>
    ///     Gets or sets the document's title (<c>/Title</c>), or <see langword="null"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown on set when the document has been disposed.</exception>
    public string? Title
    {
        get => _title;
        set => _title = WriteText(PdfNames.Title, value);
    }

    /// <summary>
    ///     Gets or sets the name of the person who created the document (<c>/Author</c>), or
    ///     <see langword="null"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown on set when the document has been disposed.</exception>
    public string? Author
    {
        get => _author;
        set => _author = WriteText(PdfNames.Author, value);
    }

    /// <summary>
    ///     Gets or sets the subject of the document (<c>/Subject</c>), or <see langword="null"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown on set when the document has been disposed.</exception>
    public string? Subject
    {
        get => _subject;
        set => _subject = WriteText(PdfNames.Subject, value);
    }

    /// <summary>
    ///     Gets or sets the keywords associated with the document (<c>/Keywords</c>), or <see langword="null"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown on set when the document has been disposed.</exception>
    public string? Keywords
    {
        get => _keywords;
        set => _keywords = WriteText(PdfNames.Keywords, value);
    }

    /// <summary>
    ///     Gets or sets the name of the application that created the original content (<c>/Creator</c>), or
    ///     <see langword="null"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown on set when the document has been disposed.</exception>
    public string? Creator
    {
        get => _creator;
        set => _creator = WriteText(PdfNames.Creator, value);
    }

    /// <summary>
    ///     Gets or sets the name of the application that wrote the PDF file (<c>/Producer</c>), or
    ///     <see langword="null"/>.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown on set when the document has been disposed.</exception>
    public string? Producer
    {
        get => _producer;
        set => _producer = WriteText(PdfNames.Producer, value);
    }

    /// <summary>
    ///     Gets or sets the date and time the document was created (<c>/CreationDate</c>), or
    ///     <see langword="null"/>; set values are stored to the whole second.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown on set when the document has been disposed.</exception>
    public DateTimeOffset? CreationDate
    {
        get => _creationDate;
        set => _creationDate = WriteDate(PdfNames.CreationDate, value);
    }

    /// <summary>
    ///     Gets or sets the date and time the document was most recently modified (<c>/ModDate</c>), or
    ///     <see langword="null"/>; set values are stored to the whole second.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown on set when the document has been disposed.</exception>
    public DateTimeOffset? ModificationDate
    {
        get => _modificationDate;
        set => _modificationDate = WriteDate(PdfNames.ModDate, value);
    }

    /// <summary>
    ///     Gets or sets whether the document has been trapped (<c>/Trapped</c>), or <see langword="null"/>.
    /// </summary>
    /// <remarks>
    ///     The entry is a name (<c>/True</c>, <c>/False</c>, or <c>/Unknown</c>) and is written as one. Reading also
    ///     accepts what older writers produced: a boolean (<c>true</c> or <c>false</c>) and a text string, in any case.
    ///     An entry of another type or with another value reads as <see langword="null"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfTrapped"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown on set when the document has been disposed.</exception>
    public PdfTrapped? Trapped
    {
        get => _trapped;
        set => _trapped = WriteTrapped(value);
    }

    /// <summary>
    ///     Gets the document information dictionary itself, for entries without a property.
    /// </summary>
    /// <remarks>
    ///     Prefer <see cref="FindText"/>, <see cref="GetCustomEntries"/>, and <see cref="SetCustomEntry"/> for text
    ///     entries; use the dictionary for entries of another type. Changes made directly to the dictionary, such as
    ///     custom entries, are saved like property changes: when
    ///     the dictionary does not belong to the document yet, the first real change adds it to the document as a
    ///     new object and names it in the trailer. Such a first change throws <see cref="ObjectDisposedException"/>
    ///     and leaves the dictionary unchanged when the document has been disposed. The properties are not
    ///     refreshed by direct changes to their entries.
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Finds the decoded text of a text string entry of the information dictionary, standard or custom.
    /// </summary>
    /// <remarks>
    ///     The text is decoded like the property values (UTF-16, UTF-8, and PDFDocEncoding strings read correctly). For
    ///     <c>CreationDate</c> and <c>ModDate</c> it is the date text as stored (for example
    ///     <c>D:20240131154500+01'00'</c>), which is useful to keep a date that <see cref="PdfDate.TryParse"/> cannot read.
    ///     The value is read from the dictionary on every call, so it reflects direct changes to
    ///     <see cref="Dictionary"/>.
    /// </remarks>
    /// <param name="key">The entry name without the slash, for example <c>Department</c>; must not be null or empty.</param>
    /// <returns>The text, or <see langword="null"/> when the entry is absent or is not a string.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is null or empty.</exception>
    /// <exception cref="PdfFormatException">Thrown when loading an indirect entry fails.</exception>
    public string? FindText(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return ReadText(new PdfName(key));
    }

    /// <summary>
    ///     Gets the custom entries of the information dictionary that hold text: every entry that is not one of the
    ///     nine entries with a property.
    /// </summary>
    /// <remarks>
    ///     A snapshot, in the order the entries have in the dictionary. Entries whose value is not a string (a name, a
    ///     number, a dictionary) are left out; read them through <see cref="Dictionary"/>.
    /// </remarks>
    /// <returns>The entry names without the slash and their decoded text; empty when there are none.</returns>
    /// <exception cref="PdfFormatException">Thrown when loading an indirect entry fails.</exception>
    public IReadOnlyDictionary<string, string> GetCustomEntries()
    {
        var entries = new OrderedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var key in Dictionary.Keys)
        {
            if (!StandardKeys.Contains(key.Value) && ReadText(key) is { } text)
            {
                entries[key.Value] = text;
            }
        }

        return new ReadOnlyDictionary<string, string>(entries);
    }

    /// <summary>
    ///     Sets or removes a custom entry of the information dictionary as a text string.
    /// </summary>
    /// <remarks>
    ///     Like the property setters, the first change adds the dictionary to the document when it did not belong to
    ///     it, and nothing is changed when the document has been disposed. The nine entries with a property
    ///     (<c>Title</c>, <c>Author</c>, <c>Subject</c>, <c>Keywords</c>, <c>Creator</c>, <c>Producer</c>,
    ///     <c>CreationDate</c>, <c>ModDate</c>, and <c>Trapped</c>, which is a name rather than a text string) are set
    ///     through their properties and refused here, so that the properties stay in step with the dictionary. A custom
    ///     entry has no counterpart in the XMP metadata, which PDF/A-1 to PDF/A-3 do not require and the PDF/A output does
    ///     not add (PDF/A-4 forbids the dictionary altogether); for facts that machines read, use
    ///     <see cref="PdfDocument.SetXmpProperty"/>. Like every property, write custom entries before signing the document.
    /// </remarks>
    /// <param name="key">The entry name without the slash; must not be null or empty, and not one of the nine entries with a property.</param>
    /// <param name="value">The text; <see langword="null"/> removes the entry.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is null, empty, or one of the nine entries with a property.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void SetCustomEntry(string key, string? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        if (StandardKeys.Contains(key))
        {
            throw new ArgumentException($"'{key}' is a standard entry; set it through its property.", nameof(key));
        }

        WriteText(new PdfName(key), value);
    }

    /// <summary>
    ///     The names of the nine entries that have a property.
    /// </summary>
    private static readonly HashSet<string> StandardKeys = new(StringComparer.Ordinal)
    {
        "Title",
        "Author",
        "Subject",
        "Keywords",
        "Creator",
        "Producer",
        "CreationDate",
        "ModDate",
        "Trapped",
    };

    /// <summary>
    ///     The title read from or written to the dictionary.
    /// </summary>
    private string? _title;

    /// <summary>
    ///     The author read from or written to the dictionary.
    /// </summary>
    private string? _author;

    /// <summary>
    ///     The subject read from or written to the dictionary.
    /// </summary>
    private string? _subject;

    /// <summary>
    ///     The keywords read from or written to the dictionary.
    /// </summary>
    private string? _keywords;

    /// <summary>
    ///     The creator read from or written to the dictionary.
    /// </summary>
    private string? _creator;

    /// <summary>
    ///     The producer read from or written to the dictionary.
    /// </summary>
    private string? _producer;

    /// <summary>
    ///     The creation date read from or written to the dictionary.
    /// </summary>
    private DateTimeOffset? _creationDate;

    /// <summary>
    ///     The modification date read from or written to the dictionary.
    /// </summary>
    private DateTimeOffset? _modificationDate;

    /// <summary>
    ///     The trapping state read from or written to the dictionary.
    /// </summary>
    private PdfTrapped? _trapped;

    /// <summary>
    ///     Reads the <c>/Trapped</c> entry: a name, or a boolean or text string that older writers produced.
    /// </summary>
    /// <returns>The state, or <see langword="null"/> when the entry is missing or not recognized.</returns>
    /// <exception cref="PdfFormatException">Thrown when loading an indirect entry fails.</exception>
    private PdfTrapped? ReadTrapped()
    {
        var text = _resolver.Resolve(Dictionary.Get(PdfNames.Trapped)) switch
        {
            PdfName name => name.Value,
            PdfBoolean boolean => boolean.Value ? "True" : "False",
            PdfString @string => @string.ToText(),
            _ => null,
        };
        return text switch
        {
            _ when string.Equals(text, "True", StringComparison.OrdinalIgnoreCase) => PdfTrapped.True,
            _ when string.Equals(text, "False", StringComparison.OrdinalIgnoreCase) => PdfTrapped.False,
            _ when string.Equals(text, "Unknown", StringComparison.OrdinalIgnoreCase) => PdfTrapped.Unknown,
            _ => null,
        };
    }

    /// <summary>
    ///     Writes or removes the <c>/Trapped</c> entry as a name and reads it back.
    /// </summary>
    /// <param name="value">The state; <see langword="null"/> removes the entry.</param>
    /// <returns>The state as it now reads from the dictionary.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not a member of <see cref="PdfTrapped"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfTrapped? WriteTrapped(PdfTrapped? value)
    {
        _ensureOpen?.Invoke();
        if (value is null)
        {
            Dictionary.Remove(PdfNames.Trapped);
            return null;
        }

        if (!Enum.IsDefined(value.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "The value is not a member of PdfTrapped.");
        }

        Dictionary[PdfNames.Trapped] = new PdfName(value.Value.ToString());
        return value;
    }

    /// <summary>
    ///     Reads a text string entry.
    /// </summary>
    /// <param name="key">The entry key.</param>
    /// <returns>The decoded text, or <see langword="null"/> when the entry is missing or not a string.</returns>
    /// <exception cref="PdfFormatException">Thrown when loading an indirect entry fails.</exception>
    private string? ReadText(PdfName key) => (_resolver.Resolve(Dictionary.Get(key)) as PdfString)?.ToText();

    /// <summary>
    ///     Reads a date entry.
    /// </summary>
    /// <param name="key">The entry key.</param>
    /// <returns>The date, or <see langword="null"/> when the entry is missing, not a string, or not a valid date.</returns>
    /// <exception cref="PdfFormatException">Thrown when loading an indirect entry fails.</exception>
    private DateTimeOffset? ReadDate(PdfName key) => PdfDate.TryParse(ReadText(key), out var value) ? value : null;

    /// <summary>
    ///     Writes or removes a text string entry and reads it back.
    /// </summary>
    /// <param name="key">The entry key.</param>
    /// <param name="text">The text; <see langword="null"/> removes the entry.</param>
    /// <returns>The text as it now reads from the dictionary.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private string? WriteText(PdfName key, string? text)
    {
        // Refuse before anything changes; the dictionary's change handler adds it to the document when needed
        _ensureOpen?.Invoke();
        if (text is null)
        {
            Dictionary.Remove(key);
            return null;
        }

        var value = PdfString.FromText(text);
        Dictionary[key] = value;
        return value.ToText();
    }

    /// <summary>
    ///     Writes or removes a date entry and reads it back.
    /// </summary>
    /// <param name="key">The entry key.</param>
    /// <param name="date">The date; <see langword="null"/> removes the entry.</param>
    /// <returns>The date as it now reads from the dictionary, to the whole second.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private DateTimeOffset? WriteDate(PdfName key, DateTimeOffset? date)
    {
        var text = WriteText(key, date is { } value ? PdfDate.Format(value) : null);
        return PdfDate.TryParse(text, out var written) ? written : null;
    }

    /// <summary>
    ///     Adds the dictionary to the document just before its first real change, when it does not belong to it
    ///     yet; installed as the dictionary's change handler.
    /// </summary>
    /// <remarks>
    ///     The handler is removed only after the dictionary has been added, so a failed attempt refuses the change
    ///     and the next change tries again.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void OnFirstChange()
    {
        _ensureOpen?.Invoke();
        if (_attach is { } attach)
        {
            attach(Dictionary);
            _attach = null;
            Dictionary.Changing = null;
        }
    }
}
