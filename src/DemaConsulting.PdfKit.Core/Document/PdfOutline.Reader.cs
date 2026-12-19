using System.Collections.ObjectModel;
using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The reader of <see cref="PdfOutline"/>: reads the outline tree, which is a linked structure of
///     <c>/First</c> and <c>/Next</c> references, into items.
/// </summary>
public sealed partial class PdfOutline
{
    /// <summary>
    ///     The name of the catalog's outline root entry.
    /// </summary>
    private const string OutlinesKey = "Outlines";

    /// <summary>
    ///     The name of the next sibling entry.
    /// </summary>
    private static readonly PdfName NextKey = new("Next");

    /// <summary>
    ///     The name of the title color entry.
    /// </summary>
    private static readonly PdfName ColorKey = new("C");

    /// <summary>
    ///     The number of components of the title color.
    /// </summary>
    private const int ColorComponents = 3;

    /// <summary>
    ///     The bits of the text style that the standard defines.
    /// </summary>
    private const long DefinedStyleBits = 3;

    /// <summary>
    ///     Reads the outline of a catalog.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="document">The document the catalog belongs to.</param>
    /// <returns>The snapshot; without items when the catalog has no <c>/Outlines</c> dictionary.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfOutline Read(PdfDictionary catalog, PdfDocument document)
    {
        var outline = new PdfOutline();
        var entry = PdfForm.ReadEntry(catalog, OutlinesKey, document);
        if (entry is null)
        {
            return outline;
        }

        if (entry is not PdfDictionary root)
        {
            outline._log.AddDefect("The catalog's /Outlines entry is not a dictionary; the document has no outline.");
            return outline;
        }

        var reader = new ItemReader(outline._log, document);
        reader.Visit(root);
        outline._items = reader.ReadList(root.Get(PdfNames.First), 0);
        outline.TotalCount = reader.Count;
        return outline;
    }

    /// <summary>
    ///     Reads outline items, owning the state of one reading: the items already met and the number kept.
    /// </summary>
    /// <param name="log">The log that receives the defects and limits.</param>
    /// <param name="document">The document that resolves references, destinations, and actions.</param>
    private sealed class ItemReader(IssueLog log, PdfDocument document)
    {
        /// <summary>
        ///     The dictionaries met, by identity (the document caches its objects), so that an item is read once.
        /// </summary>
        private readonly HashSet<PdfDictionary> _visited = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        ///     Whether the item limit was reached, which ends the whole reading.
        /// </summary>
        private bool _stopped;

        /// <summary>
        ///     Gets the number of items kept.
        /// </summary>
        public int Count { get; private set; }

        /// <summary>
        ///     Marks a dictionary as met.
        /// </summary>
        /// <param name="dictionary">The dictionary.</param>
        public void Visit(PdfDictionary dictionary) => _visited.Add(dictionary);

        /// <summary>
        ///     Reads a list of siblings, following <c>/Next</c> from the first item.
        /// </summary>
        /// <param name="first">The <c>/First</c> value of the parent.</param>
        /// <param name="level">The depth of the siblings.</param>
        /// <returns>The items read; a damaged link, a repeated item, or a limit ends the list.</returns>
        /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
        public List<PdfOutlineItem> ReadList(PdfObject? first, int level)
        {
            var items = new List<PdfOutlineItem>();
            var current = first;
            while (current is not null and not PdfNull && !_stopped)
            {
                if (NameTreeReader.TryResolve(current, document) is not PdfDictionary dictionary)
                {
                    log.AddDefect("An outline link (/First or /Next) does not lead to a dictionary; the list ends there.");
                    break;
                }

                if (!_visited.Add(dictionary))
                {
                    log.AddDefect("An outline item is listed more than once (a cycle or a shared item); it is read once and the list ends there.");
                    break;
                }

                if (Count >= MaxItems)
                {
                    log.AddLimit(
                        $"The outline has more than {MaxItems.ToString(CultureInfo.InvariantCulture)} items; later items are not read.",
                        "OutlineItems",
                        MaxItems);
                    _stopped = true;
                    break;
                }

                Count++;
                items.Add(ReadItem(dictionary, level));
                current = dictionary.Get(NextKey);
            }

            return items;
        }

        /// <summary>
        ///     Reads one item and the items nested under it.
        /// </summary>
        /// <param name="dictionary">The item dictionary.</param>
        /// <param name="level">The depth of the item.</param>
        /// <returns>The item.</returns>
        /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
        private PdfOutlineItem ReadItem(PdfDictionary dictionary, int level)
        {
            // The children first, so the items are numbered in document order, an item before its children
            IReadOnlyList<PdfOutlineItem> children = [];
            if (dictionary.Get(PdfNames.First) is { } first)
            {
                if (level + 1 < MaxDepth)
                {
                    children = ReadList(first, level + 1);
                }
                else
                {
                    log.AddLimit(
                        $"The outline is nested deeper than {MaxDepth.ToString(CultureInfo.InvariantCulture)} levels; deeper items are not read.",
                        "OutlineDepth",
                        MaxDepth);
                }
            }

            var action = PdfAction.Read(dictionary.Get(PdfNames.A), document, document);
            var destination = PdfDestination.Read(dictionary.Get(PdfNames.Dest), document, document) ?? (action as PdfGoToAction)?.Destination;
            var values = new PdfOutlineItem.Values(
                ReadTitle(dictionary),
                destination,
                action,
                PdfForm.ReadEntry(dictionary, "Count", document) is PdfInteger { Value: > 0 },
                ReadColor(dictionary),
                PdfForm.ReadEntry(dictionary, "F", document) is PdfInteger style ? (PdfOutlineItemStyles)(int)(style.Value & DefinedStyleBits) : PdfOutlineItemStyles.None);
            return new PdfOutlineItem(dictionary, level, values, children);
        }

        /// <summary>
        ///     Reads the title of an item.
        /// </summary>
        /// <param name="dictionary">The item dictionary.</param>
        /// <returns>The decoded title, cut at <see cref="MaxTitleLength"/> characters; empty when it has none.</returns>
        /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
        private string ReadTitle(PdfDictionary dictionary)
        {
            if (PdfForm.ReadEntry(dictionary, "Title", document) is not PdfString text)
            {
                log.AddDefect("An outline item has no title (/Title is missing or not a text string); its title is empty.");
                return string.Empty;
            }

            return PdfEmbeddedFiles.Truncate(text.ToText(), MaxTitleLength, "An outline item title", log);
        }

        /// <summary>
        ///     Reads the title color of an item.
        /// </summary>
        /// <param name="dictionary">The item dictionary.</param>
        /// <returns>The three components, read-only, or <see langword="null"/> when the entry is absent or not three numbers.</returns>
        /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
        private ReadOnlyCollection<double>? ReadColor(PdfDictionary dictionary)
        {
            if (NameTreeReader.TryResolve(dictionary.Get(ColorKey), document) is not PdfArray { Count: ColorComponents } array)
            {
                return null;
            }

            var components = new double[ColorComponents];
            for (var index = 0; index < ColorComponents; index++)
            {
                if (NameTreeReader.TryResolve(array[index], document) is not PdfNumber number)
                {
                    return null;
                }

                components[index] = number.ToDouble();
            }

            return Array.AsReadOnly(components);
        }
    }
}
