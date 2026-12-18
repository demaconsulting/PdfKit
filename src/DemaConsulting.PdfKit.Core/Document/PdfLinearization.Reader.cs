using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The reader of <see cref="PdfLinearization"/>: finds the linearization parameter dictionary and applies the
///     validity test.
/// </summary>
public sealed partial record PdfLinearization
{
    /// <summary>
    ///     The number of cross-reference sections a linearized file has: the first-page section and the main section.
    /// </summary>
    private const int LinearizedSectionCount = 2;

    /// <summary>
    ///     The number of integers of the <c>/H</c> array when the file has a primary hint stream only.
    /// </summary>
    private const int PrimaryHintEntries = 2;

    /// <summary>
    ///     The number of integers of the <c>/H</c> array when the file also has an overflow hint stream.
    /// </summary>
    private const int OverflowHintEntries = 4;

    /// <summary>The entry <c>/Linearized</c>, the version of the linearization.</summary>
    private static readonly PdfName LinearizedKey = new("Linearized");

    /// <summary>The entry <c>/L</c>, the length of the file.</summary>
    private static readonly PdfName LengthKey = new("L");

    /// <summary>The entry <c>/O</c>, the object number of the first page.</summary>
    private static readonly PdfName FirstPageObjectKey = new("O");

    /// <summary>The entry <c>/N</c>, the number of pages.</summary>
    private static readonly PdfName PageCountKey = new("N");

    /// <summary>The entry <c>/P</c>, the index of the first page.</summary>
    private static readonly PdfName FirstPageIndexKey = new("P");

    /// <summary>The entry <c>/H</c>, the location of the hint streams.</summary>
    private static readonly PdfName HintKey = new("H");

    /// <summary>
    ///     Reads the linearization of an opened file.
    /// </summary>
    /// <remarks>
    ///     Never throws for malformed data: a first object that cannot be parsed, or that lacks a usable parameter, reads
    ///     as not linearized.
    /// </remarks>
    /// <param name="store">The object store of the opened file; must not be null.</param>
    /// <param name="revisions">The revisions of the file, oldest first; must not be null.</param>
    /// <returns>The linearization, or <see langword="null"/> when the file is not linearized.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="store"/> or <paramref name="revisions"/> is null.</exception>
    internal static PdfLinearization? Read(ObjectStore store, IReadOnlyList<PdfRevision> revisions)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(revisions);
        var data = store.Data;
        var header = CrossReferenceReader.FindHeaderOffset(data.Span);
        if (header < 0)
        {
            return null;
        }

        var parameters = ReadFirstObject(data, header);
        if (parameters is null ||
            !parameters.TryGetValue(LinearizedKey, out var marker) ||
            marker is not PdfNumber version ||
            ReadInteger(parameters, LengthKey) is not { } length || length < 0 ||
            ReadInteger(parameters, FirstPageObjectKey) is not { } firstPageObject || firstPageObject is < 1 or > int.MaxValue ||
            ReadInteger(parameters, PageCountKey) is not { } pageCount || pageCount is < 0 or > int.MaxValue)
        {
            return null;
        }

        // The first page index defaults to 0 and is not worth rejecting the file for
        var firstPage = ReadInteger(parameters, FirstPageIndexKey) is { } page and >= 0 and <= int.MaxValue ? (int)page : 0;
        var matchingLength = length == data.Length;
        var laterRevisions = revisions.Count > LinearizedSectionCount;

        // The first-page section is the newest and comes first in the file; the main section is the oldest and comes last
        var shape = revisions.Count == LinearizedSectionCount &&
                    revisions[1].CrossReferenceOffset < revisions[0].CrossReferenceOffset;
        return new PdfLinearization
        {
            Version = version.ToDouble(),
            FileLength = length,
            FirstPageObjectNumber = (int)firstPageObject,
            FirstPageIndex = firstPage,
            PageCount = (int)pageCount,
            HasHintStream = IsHintArray(parameters),
            HasMatchingFileLength = matchingLength,
            HasLaterRevisions = laterRevisions,
            IsValid = !store.IsRepaired && matchingLength && shape,
        };
    }

    /// <summary>
    ///     Parses the first indirect object after the header line, when it is a dictionary.
    /// </summary>
    /// <param name="data">The file data.</param>
    /// <param name="header">The offset of the <c>%PDF-</c> header.</param>
    /// <returns>The dictionary, or <see langword="null"/> when the first object is missing or not a dictionary.</returns>
    private static PdfDictionary? ReadFirstObject(ReadOnlyMemory<byte> data, int header)
    {
        try
        {
            // The lexer skips the header line and any comment lines after it, so the next tokens are "n g obj"
            var lexer = new Lexer(data, header);
            var number = lexer.NextToken();
            var generation = lexer.NextToken();
            var keyword = lexer.NextToken();
            if (number.Kind != TokenKind.Integer || generation.Kind != TokenKind.Integer || !keyword.IsKeyword("obj"))
            {
                return null;
            }

            return new ObjectParser(lexer).ParseObject() as PdfDictionary;
        }
        catch (PdfException)
        {
            // A first object that cannot be read is not a parameter dictionary
            return null;
        }
    }

    /// <summary>
    ///     Reads an entry that must be a direct integer.
    /// </summary>
    /// <param name="parameters">The parameter dictionary.</param>
    /// <param name="key">The entry key.</param>
    /// <returns>The integer, or <see langword="null"/> when the entry is missing or not an integer.</returns>
    private static long? ReadInteger(PdfDictionary parameters, PdfName key) =>
        parameters.TryGetValue(key, out var value) && value is PdfInteger integer ? integer.Value : null;

    /// <summary>
    ///     Determines whether the <c>/H</c> entry is a hint stream location: an array of two or four integers.
    /// </summary>
    /// <param name="parameters">The parameter dictionary.</param>
    /// <returns><see langword="true"/> when the entry has that shape.</returns>
    private static bool IsHintArray(PdfDictionary parameters) =>
        parameters.TryGetValue(HintKey, out var value) &&
        value is PdfArray { Count: PrimaryHintEntries or OverflowHintEntries } array &&
        array.All(item => item is PdfInteger);
}
