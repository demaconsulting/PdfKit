using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Xml.Linq;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The reader of <see cref="PdfXmpInfo"/>: extracts the typed properties from a parsed XMP packet.
/// </summary>
public sealed partial class PdfXmpInfo
{
    /// <summary>
    ///     The RDF namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A fixed XML namespace name defined by its standard, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed XML namespace name defined by its standard, not a configurable location.")]
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";

    /// <summary>
    ///     The Dublin Core namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A fixed XML namespace name defined by its standard, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed XML namespace name defined by its standard, not a configurable location.")]
    private static readonly XNamespace DublinCore = "http://purl.org/dc/elements/1.1/";

    /// <summary>
    ///     The XMP Basic namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A fixed XML namespace name defined by its standard, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed XML namespace name defined by its standard, not a configurable location.")]
    private static readonly XNamespace XmpBasic = "http://ns.adobe.com/xap/1.0/";

    /// <summary>
    ///     The PDF schema namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A fixed XML namespace name defined by its standard, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed XML namespace name defined by its standard, not a configurable location.")]
    private static readonly XNamespace PdfSchema = "http://ns.adobe.com/pdf/1.3/";

    /// <summary>
    ///     The PDF/A identification namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A fixed XML namespace name defined by its standard, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed XML namespace name defined by its standard, not a configurable location.")]
    private static readonly XNamespace PdfAId = "http://www.aiim.org/pdfa/ns/id/";

    /// <summary>
    ///     The PDF/UA identification namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A fixed XML namespace name defined by its standard, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed XML namespace name defined by its standard, not a configurable location.")]
    private static readonly XNamespace PdfUaId = "http://www.aiim.org/pdfua/ns/id/";

    /// <summary>
    ///     Reads the properties of a parsed XMP packet.
    /// </summary>
    /// <remarks>
    ///     Never throws for the content of the document: what cannot be read is reported in <see cref="Issues"/>.
    /// </remarks>
    /// <param name="document">The parsed packet; must not be null.</param>
    /// <returns>The information, with <see cref="IsWellFormed"/> true.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    internal static PdfXmpInfo Read(XDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var info = new PdfXmpInfo();
        new Extractor(info, document).Run();
        return info;
    }

    /// <summary>
    ///     The state of reading one packet: the descriptions found and the target.
    /// </summary>
    private sealed class Extractor
    {
        /// <summary>
        ///     The information being filled.
        /// </summary>
        private readonly PdfXmpInfo _info;

        /// <summary>
        ///     The <c>rdf:Description</c> elements of the packet, in document order.
        /// </summary>
        private readonly List<XElement> _descriptions = [];

        /// <summary>
        ///     Initializes a new instance of the <see cref="Extractor"/> class.
        /// </summary>
        /// <param name="info">The information to fill.</param>
        /// <param name="document">The packet.</param>
        public Extractor(PdfXmpInfo info, XDocument document)
        {
            _info = info;
            FindDescriptions(document);
        }

        /// <summary>
        ///     Gets the log of the information being filled.
        /// </summary>
        private ExtractionIssueLog Log => _info._log;

        /// <summary>
        ///     Reads every supported property into the information.
        /// </summary>
        public void Run()
        {
            _info.Title = ReadLanguageAlternative(DublinCore, "dc", "title");
            _info.Description = ReadLanguageAlternative(DublinCore, "dc", "description");
            _info.Rights = ReadLanguageAlternative(DublinCore, "dc", "rights");
            _info.Creators = ReadTexts(DublinCore, "dc", "creator");
            _info.Subjects = ReadTexts(DublinCore, "dc", "subject");
            _info.Languages = ReadTexts(DublinCore, "dc", "language");
            _info.Date = ReadDate(DublinCore, "dc", "date");
            _info.CreatorTool = ReadText(XmpBasic, "xmp", "CreatorTool");
            _info.CreationDate = ReadDate(XmpBasic, "xmp", "CreateDate");
            _info.ModificationDate = ReadDate(XmpBasic, "xmp", "ModifyDate");
            _info.Producer = ReadText(PdfSchema, "pdf", "Producer");
            _info.Keywords = ReadText(PdfSchema, "pdf", "Keywords");
            _info.PdfA = ReadPdfA();
            _info.PdfUaPart = ReadInteger(PdfUaId, "pdfuaid", "part");
            _info.PdfUaRevision = ReadInteger(PdfUaId, "pdfuaid", "rev");
        }

        /// <summary>
        ///     Collects the <c>rdf:Description</c> elements of every <c>rdf:RDF</c> element of the packet.
        /// </summary>
        /// <param name="document">The packet.</param>
        private void FindDescriptions(XDocument document)
        {
            foreach (var description in document.Descendants(Rdf + "RDF").SelectMany(rdf => rdf.Descendants(Rdf + "Description")))
            {
                if (_descriptions.Count >= MaxDescriptions)
                {
                    Log.AddLimit(
                        $"The XMP metadata has more than {MaxDescriptions.ToString(CultureInfo.InvariantCulture)} descriptions; later ones are not read.",
                        "XmpDescriptions",
                        MaxDescriptions);
                    return;
                }

                _descriptions.Add(description);
            }

            if (_descriptions.Count == 0)
            {
                Log.AddDefect("The XMP metadata has no rdf:Description element, so no property was read");
            }
        }

        /// <summary>
        ///     Reads a property as a list of items from the first place it occurs.
        /// </summary>
        /// <param name="ns">The namespace of the property.</param>
        /// <param name="prefix">The usual prefix of the namespace, for messages.</param>
        /// <param name="local">The local name of the property.</param>
        /// <returns>The items (a language or null, and the text); empty when the property is absent or has none.</returns>
        private List<(string? Language, string Text)> ReadItems(XNamespace ns, string prefix, string local)
        {
            List<(string? Language, string Text)>? first = null;
            var occurrences = 0;
            var what = $"A value of the XMP property {prefix}:{local}";
            foreach (var description in _descriptions)
            {
                // The attribute form is a simple value; the element form is text or a container of items
                if (description.Attribute(ns + local) is { } attribute)
                {
                    occurrences++;
                    first ??= [(null, PdfEmbeddedFiles.Truncate(attribute.Value, MaxValueLength, what, Log))];
                }

                foreach (var element in description.Elements(ns + local))
                {
                    occurrences++;
                    first ??= ReadElementItems(element, prefix, local, what);
                }
            }

            if (occurrences > 1)
            {
                Log.AddDefect($"The XMP property {prefix}:{local} occurs more than once; the first is used");
            }

            // Items without text carry no information
            return first?.Where(item => !string.IsNullOrWhiteSpace(item.Text)).ToList() ?? [];
        }

        /// <summary>
        ///     Reads the items of a property element: the <c>rdf:li</c> items of its container, or its text.
        /// </summary>
        /// <param name="element">The property element.</param>
        /// <param name="prefix">The usual prefix of the property's namespace.</param>
        /// <param name="local">The local name of the property.</param>
        /// <param name="what">The start of messages about a value of the property.</param>
        /// <returns>The items.</returns>
        private List<(string? Language, string Text)> ReadElementItems(XElement element, string prefix, string local, string what)
        {
            var items = new List<(string? Language, string Text)>();
            var container = element.Elements().FirstOrDefault(child => child.Name == Rdf + "Alt" || child.Name == Rdf + "Seq" || child.Name == Rdf + "Bag");
            if (container is null)
            {
                // Simple text; an element with other children is a structure this reader does not use
                if (!element.HasElements)
                {
                    items.Add((null, PdfEmbeddedFiles.Truncate(element.Value, MaxValueLength, what, Log)));
                }

                return items;
            }

            foreach (var item in container.Elements(Rdf + "li"))
            {
                if (items.Count >= MaxItems)
                {
                    Log.AddDefect($"The XMP property {prefix}:{local} has more than {MaxItems.ToString(CultureInfo.InvariantCulture)} items; later ones are ignored");
                    break;
                }

                items.Add((item.Attribute(XNamespace.Xml + "lang")?.Value, PdfEmbeddedFiles.Truncate(item.Value, MaxValueLength, what, Log)));
            }

            return items;
        }

        /// <summary>
        ///     Reads a language alternative: the <c>x-default</c> item, or the first item.
        /// </summary>
        /// <param name="ns">The namespace of the property.</param>
        /// <param name="prefix">The usual prefix of the namespace.</param>
        /// <param name="local">The local name of the property.</param>
        /// <returns>The text, or null.</returns>
        private string? ReadLanguageAlternative(XNamespace ns, string prefix, string local)
        {
            var items = ReadItems(ns, prefix, local);
            var preferred = items.Where(item => string.Equals(item.Language, "x-default", StringComparison.OrdinalIgnoreCase)).Select(item => item.Text).FirstOrDefault();
            return preferred ?? (items.Count > 0 ? items[0].Text : null);
        }

        /// <summary>
        ///     Reads a property as one text: its first item.
        /// </summary>
        /// <param name="ns">The namespace of the property.</param>
        /// <param name="prefix">The usual prefix of the namespace.</param>
        /// <param name="local">The local name of the property.</param>
        /// <returns>The text, or null.</returns>
        private string? ReadText(XNamespace ns, string prefix, string local)
        {
            var items = ReadItems(ns, prefix, local);
            return items.Count > 0 ? items[0].Text : null;
        }

        /// <summary>
        ///     Reads a property as a list of texts.
        /// </summary>
        /// <param name="ns">The namespace of the property.</param>
        /// <param name="prefix">The usual prefix of the namespace.</param>
        /// <param name="local">The local name of the property.</param>
        /// <returns>The texts in order; empty when there are none.</returns>
        private string[] ReadTexts(XNamespace ns, string prefix, string local) =>
            ReadItems(ns, prefix, local).Select(item => item.Text).ToArray();

        /// <summary>
        ///     Reads a property as an integer.
        /// </summary>
        /// <param name="ns">The namespace of the property.</param>
        /// <param name="prefix">The usual prefix of the namespace.</param>
        /// <param name="local">The local name of the property.</param>
        /// <returns>The value, or null when the property is absent or not an integer (reported).</returns>
        private int? ReadInteger(XNamespace ns, string prefix, string local)
        {
            if (ReadText(ns, prefix, local) is not { } text)
            {
                return null;
            }

            if (int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }

            Log.AddDefect($"The XMP property {prefix}:{local} has the value '{PdfEmbeddedFiles.Shorten(text)}', which is not an integer; it is ignored");
            return null;
        }

        /// <summary>
        ///     Reads a property as a date.
        /// </summary>
        /// <param name="ns">The namespace of the property.</param>
        /// <param name="prefix">The usual prefix of the namespace.</param>
        /// <param name="local">The local name of the property.</param>
        /// <returns>The value, or null when the property is absent or not a date (reported).</returns>
        private DateTimeOffset? ReadDate(XNamespace ns, string prefix, string local)
        {
            if (ReadText(ns, prefix, local) is not { } text)
            {
                return null;
            }

            if (XmpDate.TryParse(text, out var value))
            {
                return value;
            }

            Log.AddDefect($"The XMP property {prefix}:{local} has the value '{PdfEmbeddedFiles.Shorten(text)}', which is not a date; it is ignored");
            return null;
        }

        /// <summary>
        ///     The prefix of the PDF/A identification schema.
        /// </summary>
        private const string PdfAIdPrefix = "pdfaid";

        /// <summary>
        ///     Reads the PDF/A identification.
        /// </summary>
        /// <returns>The identification, or null when the part is absent or not a positive integer.</returns>
        private PdfAIdentification? ReadPdfA()
        {
            if (ReadInteger(PdfAId, PdfAIdPrefix, "part") is not { } part)
            {
                return null;
            }

            if (part < 1)
            {
                Log.AddDefect($"The XMP property pdfaid:part is {part.ToString(CultureInfo.InvariantCulture)}, which is not a part of PDF/A; the identification is ignored");
                return null;
            }

            var conformance = ReadText(PdfAId, PdfAIdPrefix, "conformance")?.Trim();
            var amendment = ReadText(PdfAId, PdfAIdPrefix, "amd")?.Trim();
            return new PdfAIdentification(
                part,
                string.IsNullOrEmpty(conformance) ? null : conformance,
                ReadInteger(PdfAId, PdfAIdPrefix, "rev"),
                string.IsNullOrEmpty(amendment) ? null : amendment);
        }
    }
}
