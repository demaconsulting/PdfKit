using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The font-stream part of <see cref="PdfDocumentFont"/>: the size limits of the streams a font decodes (embedded
///     programs, CMaps, and CIDToGIDMaps), and the cache that lets fonts sharing a stream decode and read it once,
///     charging what they decode to a budget.
/// </summary>
public sealed partial class PdfDocumentFont
{
    /// <summary>
    ///     The largest decoded size of an embedded font program: 64 MiB.
    /// </summary>
    /// <remarks>
    ///     The largest fonts in use (complete CJK and pan-Unicode fonts) are 15 to 30 MB, and embedded fonts are
    ///     usually subsets of tens or hundreds of kilobytes; twice the largest leaves ample room.
    /// </remarks>
    internal const long MaxProgramBytes = 64L * 1024 * 1024;

    /// <summary>
    ///     The largest decoded size of a CMap stream (a ToUnicode or encoding CMap, or one either uses): 16 MiB.
    /// </summary>
    /// <remarks>
    ///     A CMap that maps every glyph of a 65,536-glyph font one code at a time takes about 1.5 MB, and the largest
    ///     predefined CJK CMaps less than 1 MB; 16 MiB holds about as many single mappings as a CMap keeps
    ///     (<see cref="Fonts.CMap.MaxMappings"/>).
    /// </remarks>
    internal const long MaxCMapBytes = 16L * 1024 * 1024;

    /// <summary>
    ///     The largest decoded size of a <c>/CIDToGIDMap</c> stream: 1 MiB.
    /// </summary>
    /// <remarks>
    ///     Only the first 65,536 two-byte entries (128 KiB) are read; eight times that leaves room for padding.
    /// </remarks>
    internal const long MaxCidToGidMapBytes = 1L * 1024 * 1024;

    /// <summary>
    ///     The font streams loaded for a set of fonts, decoded and read once per stream, and the budget their decoding
    ///     is charged to.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Many font dictionaries can share one stream (an embedded program, a ToUnicode CMap, or a CIDToGIDMap),
    ///         so the cost of loading fonts would grow with the number of fonts rather than the size of the file. The
    ///         cache keeps what each stream gave, keyed by stream instance and use: the result read from it, or the
    ///         reason it could not be read. Every decode is limited to the stream's size limit and to what the budget
    ///         has left, and charged to the budget, the outputs of the intermediate filters of a chain included.
    ///     </para>
    ///     <para>
    ///         A stream that cannot be decoded within what the budget has left is refused without being kept, so a
    ///         later budget may read it; every other failure is kept and repeated without decoding again. The cache
    ///         is used by one thread at a time.
    ///     </para>
    /// </remarks>
    internal sealed class StreamCache
    {
        /// <summary>
        ///     The use of a stream as a CMap.
        /// </summary>
        public const int CMapUse = 0;

        /// <summary>
        ///     The use of a stream as a CIDToGIDMap.
        /// </summary>
        public const int CidToGidMapUse = 1;

        /// <summary>
        ///     What each stream gave for each use: the result, or a <see cref="Failure"/>.
        /// </summary>
        private readonly Dictionary<(PdfStream Stream, int Use), object> _entries = new(KeyComparer.Instance);

        /// <summary>
        ///     Initializes a new instance of the <see cref="StreamCache"/> class.
        /// </summary>
        /// <param name="budget">The budget decoding is charged to, or null for the size limits only.</param>
        public StreamCache(FilterPipeline.DecodeBudget? budget) => Budget = budget;

        /// <summary>
        ///     Gets or sets the budget decoding is charged to, or null when only the size limit of each stream applies.
        /// </summary>
        public FilterPipeline.DecodeBudget? Budget { get; set; }

        /// <summary>
        ///     Gets the number of decodes refused because the budget had too little left.
        /// </summary>
        public int BudgetRefusals { get; private set; }

        /// <summary>
        ///     Gets the use of a stream as an embedded font program of a format.
        /// </summary>
        /// <param name="kind">The program's format, which decides how it is read.</param>
        /// <returns>The use.</returns>
        public static int ProgramUse(PdfFontProgramKind kind) => 2 + (int)kind;

        /// <summary>
        ///     Gets what a stream gives for a use, reading it on first use.
        /// </summary>
        /// <typeparam name="T">The type of the result.</typeparam>
        /// <param name="stream">The stream.</param>
        /// <param name="use">The use, which with the stream identifies the result.</param>
        /// <param name="read">Reads the stream for the use, decoding through <see cref="Decode"/>.</param>
        /// <returns>The result, the same instance for every call with the same stream and use.</returns>
        /// <exception cref="PdfException">
        ///     Thrown when the stream cannot be read: on first use as <paramref name="read"/> throws it, later as a
        ///     <see cref="PdfFormatException"/> with the same message.
        /// </exception>
        public T Read<T>(PdfStream stream, int use, Func<T> read)
            where T : class
        {
            var key = (stream, use);
            if (_entries.TryGetValue(key, out var entry))
            {
                return entry as T ?? throw new PdfFormatException(((Failure)entry).Message) { Code = ((Failure)entry).Code };
            }

            // A result, or a failure, is kept unless the budget refused a decode: a later budget may still read it
            var refusals = BudgetRefusals;
            try
            {
                var result = read();
                if (BudgetRefusals == refusals)
                {
                    _entries[key] = result;
                }

                return result;
            }
            catch (PdfException exception)
            {
                if (BudgetRefusals == refusals)
                {
                    _entries[key] = new Failure(exception.Message, exception.Code);
                }

                throw;
            }
        }

        /// <summary>
        ///     Decodes a font stream within its size limit and what the budget has left, charging the budget.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="resolver">The resolver for indirect filter entries.</param>
        /// <param name="maxBytes">The stream's size limit, which bounds every filter's output.</param>
        /// <returns>The decoded data; not copied when no filter applies.</returns>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the filters or data are malformed, or the stream cannot be decoded within its size limit or
        ///     what the budget has left.
        /// </exception>
        /// <exception cref="PdfUnsupportedFeatureException">Thrown when a filter is not one PdfKit decodes.</exception>
        /// <exception cref="PdfException">Thrown by the resolver when an object cannot be read.</exception>
        public ReadOnlyMemory<byte> Decode(PdfStream stream, IPdfObjectResolver resolver, long maxBytes)
        {
            // The stream's own budget is the smaller of its size limit and what is left, and is charged to the budget
            // whatever the outcome, since a failed decode did the work its output limit allowed
            var budget = Budget;
            var limit = budget is null ? maxBytes : Math.Min(maxBytes, budget.Remaining);
            var own = new FilterPipeline.DecodeBudget(limit);
            ReadOnlyMemory<byte> data = default;
            bool charged;
            try
            {
                data = stream.DecodeCompletely(resolver, own);
            }
            catch (PdfException exception) when (own.Remaining == 0 && limit < maxBytes)
            {
                BudgetRefusals++;
                throw new PdfFormatException(
                    $"The stream cannot be decoded within the {limit} bytes left of the font data limit: {exception.Message}",
                    exception)
                {
                    Code = PdfErrorCodes.LimitExceeded,
                };
            }
            finally
            {
                charged = budget?.Charge(own.Used) ?? true;
            }

            // Another thread sharing the budget may have taken what the decode needed since the limit was read
            if (!charged)
            {
                BudgetRefusals++;
                throw new PdfFormatException("The stream cannot be decoded within what is left of the font data limit.")
                {
                    Code = PdfErrorCodes.LimitExceeded,
                };
            }

            return data;
        }

        /// <summary>
        ///     Gets the decoded data as an array, without copying when it fills an array of its own.
        /// </summary>
        /// <remarks>
        ///     The array is only read, so data that is the stream's own encoded data may be returned without copying too.
        /// </remarks>
        /// <param name="data">The decoded data.</param>
        /// <returns>The array.</returns>
        public static byte[] AsArray(ReadOnlyMemory<byte> data) =>
            MemoryMarshal.TryGetArray(data, out var segment) && segment.Array is { } array && segment.Offset == 0 &&
            segment.Count == array.Length
                ? array
                : data.ToArray();

        /// <summary>
        ///     The reason a stream could not be read.
        /// </summary>
        /// <param name="Message">The message of the failure.</param>
        /// <param name="Code">The code of the failure.</param>
        private sealed record Failure(string Message, string Code);

        /// <summary>
        ///     Compares cache keys by stream instance and use.
        /// </summary>
        private sealed class KeyComparer : IEqualityComparer<(PdfStream Stream, int Use)>
        {
            /// <summary>
            ///     The shared instance.
            /// </summary>
            public static readonly KeyComparer Instance = new();

            /// <summary>
            ///     Determines whether two keys name the same stream instance and use.
            /// </summary>
            /// <param name="x">The first key.</param>
            /// <param name="y">The second key.</param>
            /// <returns><see langword="true"/> when they are equal.</returns>
            public bool Equals((PdfStream Stream, int Use) x, (PdfStream Stream, int Use) y) =>
                ReferenceEquals(x.Stream, y.Stream) && x.Use == y.Use;

            /// <summary>
            ///     Gets the hash code of a key from its stream instance and use.
            /// </summary>
            /// <param name="obj">The key.</param>
            /// <returns>The hash code.</returns>
            public int GetHashCode((PdfStream Stream, int Use) obj) =>
                HashCode.Combine(RuntimeHelpers.GetHashCode(obj.Stream), obj.Use);
        }
    }
}
