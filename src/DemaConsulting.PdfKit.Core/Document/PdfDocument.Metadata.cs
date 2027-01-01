using System.Text;
using System.Xml;
using System.Xml.Linq;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The XMP metadata members of <see cref="PdfDocument"/>: reading, writing, and removing the document's metadata
///     stream, the typed view of it, and the catalog's language.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The <c>/Type</c> of a metadata stream.
    /// </summary>
    private static readonly PdfName MetadataType = new("Metadata");

    /// <summary>
    ///     The <c>/Subtype</c> of an XML metadata stream.
    /// </summary>
    private static readonly PdfName XmlSubtype = new("XML");

    /// <summary>
    ///     The encoding written: UTF-8 without a byte order mark, as XMP packets in PDF files normally are.
    /// </summary>
    private static readonly UTF8Encoding XmpEncoding = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    ///     Gets the document's XMP metadata as XML text.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The metadata is the stream named by the catalog's <c>/Metadata</c> entry (ISO 32000-2 §14.3.2), decoded
    ///         through all of its filters. The bytes are read as UTF-8, or as UTF-16 or UTF-32 when they start with that
    ///         encoding's byte order mark (the encodings XMP allows); the byte order mark is not part of the text and
    ///         invalid UTF-8 sequences become U+FFFD. The text is returned as stored, including the
    ///         <c>&lt;?xpacket?&gt;</c> wrapper and padding, without checking that it is XML; use
    ///         <see cref="GetXmpMetadataDocument"/> to parse it. No XMP schema is interpreted.
    ///     </para>
    ///     <para>
    ///         Each call decodes afresh. Reading never changes the document.
    ///     </para>
    /// </remarks>
    /// <returns>
    ///     The XML text, or <see langword="null"/> when the catalog has no <c>/Metadata</c> entry or it is not a stream.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the stream cannot be loaded, its filters or data are malformed, or the decoded data exceeds the
    ///     stream size limit.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the stream uses an unknown or image filter.</exception>
    public string? GetXmpMetadata()
    {
        ThrowIfDisposed();
        if (Resolve(Catalog.Get(PdfNames.Metadata)) is not PdfStream stream)
        {
            return null;
        }

        return DecodeXmpText(stream.GetDecodedData(this));
    }

    /// <summary>
    ///     Gets the document's XMP metadata parsed as an XML document.
    /// </summary>
    /// <remarks>
    ///     The text of <see cref="GetXmpMetadata"/> is parsed with whitespace preserved, so the packet wrapper and
    ///     padding survive. Document type definitions are refused and no external resource is ever resolved, so
    ///     hostile metadata cannot expand entities or reach the network or file system. The returned document is a
    ///     new object owned by the caller; changing it does not change the PDF document (use
    ///     <see cref="SetXmpMetadata(XDocument)"/> to write it back).
    /// </remarks>
    /// <returns>The XML document, or <see langword="null"/> when the document has no XMP metadata stream.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the metadata is not well-formed XML or contains a document type definition, or for the reasons
    ///     <see cref="GetXmpMetadata"/> throws.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the stream uses an unknown or image filter.</exception>
    public XDocument? GetXmpMetadataDocument()
    {
        var text = GetXmpMetadata();
        if (text is null)
        {
            return null;
        }

        try
        {
            return ParseXml(text);
        }
        catch (XmlException exception)
        {
            throw new PdfFormatException($"The XMP metadata is not well-formed XML: {exception.Message}", exception);
        }
    }

    /// <summary>
    ///     Gets or sets the document's language, the catalog's <c>/Lang</c> entry (ISO 32000-2 §14.9.2.2): a language
    ///     tag such as <c>en-US</c> that applies to the document's text where no more specific language is given;
    ///     <see langword="null"/> removes it.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The value is the text string as stored, not checked to be a valid language tag. It is read each time;
    ///         setting it writes the entry (a tagged PDF/UA document needs one, see <see cref="PdfStructureBuilder.EnablePdfUa"/>).
    ///     </para>
    ///     <para>
    ///         Reading never throws for a damaged value: an entry that is absent, not a string, or empty, and a catalog
    ///         that cannot be loaded, read as <see langword="null"/>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public string? Language
    {
        set
        {
            ThrowIfDisposed();
            if (value is null)
            {
                Catalog.Remove("Lang");
            }
            else
            {
                Catalog["Lang"] = PdfString.FromText(value);
            }
        }

        get
        {
            ThrowIfDisposed();
            try
            {
                return Resolve(Catalog.Get("Lang")) is PdfString language && language.ToText() is { Length: > 0 } text ? text : null;
            }
            catch (PdfException)
            {
                // A catalog or entry that cannot be loaded has no language
                return null;
            }
        }
    }

    /// <summary>
    ///     Gets the typed view of the document's XMP metadata: the Dublin Core, XMP Basic, and PDF properties, and the
    ///     PDF/A and PDF/UA identification.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Reads and parses the stream named by the catalog's <c>/Metadata</c> entry as
    ///         <see cref="GetXmpMetadataDocument"/> does, and returns the properties it extracts (see
    ///         <see cref="PdfXmpInfo"/>). Each call reads afresh and never changes the document.
    ///     </para>
    ///     <para>
    ///         Unlike <see cref="GetXmpMetadata"/> and <see cref="GetXmpMetadataDocument"/>, this method does not throw
    ///         for metadata that cannot be read: a stream that cannot be decoded, text that is not well-formed XML, or a
    ///         document type definition gives an object with <see cref="PdfXmpInfo.IsWellFormed"/> false and the reason
    ///         in <see cref="PdfXmpInfo.Issues"/>.
    ///     </para>
    /// </remarks>
    /// <returns>
    ///     The information, or <see langword="null"/> when the catalog has no <c>/Metadata</c> entry or it is not a
    ///     stream.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfXmpInfo? GetXmpInfo()
    {
        ThrowIfDisposed();
        try
        {
            if (Resolve(Catalog.Get(PdfNames.Metadata)) is not PdfStream stream)
            {
                return null;
            }

            return PdfXmpInfo.Read(ParseXml(DecodeXmpText(stream.GetDecodedData(this))));
        }
        catch (PdfException exception)
        {
            // A catalog, stream, or filter that cannot be read
            return PdfXmpInfo.CreateUnreadable(exception.Message);
        }
        catch (XmlException exception)
        {
            return PdfXmpInfo.CreateUnreadable($"the metadata is not well-formed XML or has a document type definition: {exception.Message}");
        }
    }

    /// <summary>
    ///     Sets the document's XMP metadata, replacing any existing metadata stream.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The text must be well-formed XML (normally an XMP packet, optionally wrapped in <c>&lt;?xpacket?&gt;</c>
    ///         processing instructions); it is checked, then written exactly as given, as UTF-8 without a byte order
    ///         mark, into a new stream <c>/Type /Metadata /Subtype /XML</c> without filters, which is added to the
    ///         document and named by the catalog's <c>/Metadata</c> entry. Saving never compresses metadata streams, so
    ///         the metadata stays readable by tools that scan files for XMP packets. The previous metadata stream is no
    ///         longer referenced by the catalog: a full save drops it unless something else refers to it, and an
    ///         incremental save leaves it in the original revision and writes the new stream and the changed catalog.
    ///     </para>
    ///     <para>
    ///         The method does not create or check the XMP schema content, and does not synchronize the document
    ///         information dictionary (<see cref="Info"/>) with it. It replaces the whole packet, the custom properties of
    ///         <see cref="SetXmpProperty"/> and their extension schema descriptions included: set the raw XMP first, then
    ///         the properties.
    ///     </para>
    /// </remarks>
    /// <param name="xml">The XML text; must not be null and must be well-formed XML without a document type definition.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="xml"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="xml"/> is not well-formed XML or contains a document type definition.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for the new stream.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public void SetXmpMetadata(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        ThrowIfDisposed();

        // Refuse text that no XMP reader could parse before anything changes
        try
        {
            ParseXml(xml);
        }
        catch (XmlException exception)
        {
            throw new ArgumentException($"The XMP metadata is not well-formed XML: {exception.Message}", nameof(xml), exception);
        }

        WriteXmpMetadata(XmpEncoding.GetBytes(xml));
    }

    /// <summary>
    ///     Sets the document's XMP metadata from an XML document, replacing any existing metadata stream.
    /// </summary>
    /// <remarks>
    ///     The document is written without indentation changes (whitespace as it holds it) and without an XML
    ///     declaration, then stored as <see cref="SetXmpMetadata(string)"/> describes. Processing instructions such
    ///     as the <c>&lt;?xpacket?&gt;</c> wrapper are kept when the document contains them.
    /// </remarks>
    /// <param name="document">The XML document; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the document cannot be written as well-formed XML, or has a document type definition (which
    ///     <see cref="SetXmpMetadata(string)"/> refuses too).
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for the new stream.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public void SetXmpMetadata(XDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        ThrowIfDisposed();

        // The same safety rule as the text overload: no XMP reader accepts a document type definition
        if (document.DocumentType is not null)
        {
            throw new ArgumentException("The XMP metadata must not have a document type definition.", nameof(document));
        }

        // Serialize without a declaration (XMP packets have none) and without reformatting
        var settings = new XmlWriterSettings
        {
            OmitXmlDeclaration = true,
            Encoding = XmpEncoding,
            Indent = false,
            NewLineHandling = NewLineHandling.None,
        };
        using var output = new MemoryStream();
        try
        {
            using var writer = XmlWriter.Create(output, settings);
            document.Save(writer);
        }
        catch (Exception exception) when (exception is XmlException or InvalidOperationException or ArgumentException)
        {
            throw new ArgumentException($"The XML document cannot be written as XMP metadata: {exception.Message}", nameof(document), exception);
        }

        WriteXmpMetadata(output.ToArray());
    }

    /// <summary>
    ///     Removes the document's XMP metadata by removing the catalog's <c>/Metadata</c> entry.
    /// </summary>
    /// <remarks>
    ///     Does nothing when the catalog has no such entry. The stream object itself is not deleted: a full save drops
    ///     it unless something else refers to it, and an incremental save writes the changed catalog.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public void RemoveXmpMetadata()
    {
        ThrowIfDisposed();
        var catalog = Catalog;
        if (catalog.ContainsKey(PdfNames.Metadata))
        {
            catalog.Remove(PdfNames.Metadata);
        }
    }

    /// <summary>
    ///     Adds a new, unfiltered metadata stream holding the given bytes and names it in the catalog.
    /// </summary>
    /// <param name="data">The UTF-8 XML bytes.</param>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for the new stream.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    private void WriteXmpMetadata(byte[] data)
    {
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = MetadataType,
            [PdfNames.Subtype] = XmlSubtype,
        };
        var stream = PdfStream.Create(data, null, dictionary);
        Catalog[PdfNames.Metadata] = AddObject(stream);
    }

    /// <summary>
    ///     Decodes the bytes of a metadata stream as text.
    /// </summary>
    /// <remarks>
    ///     UTF-32 byte order marks are checked before UTF-16 ones, because the little-endian UTF-32 mark starts with
    ///     the little-endian UTF-16 mark.
    /// </remarks>
    /// <param name="data">The decoded stream data.</param>
    /// <returns>The text without the byte order mark.</returns>
    private static string DecodeXmpText(ReadOnlySpan<byte> data) => data switch
    {
        [0x00, 0x00, 0xFE, 0xFF, ..] => new UTF32Encoding(bigEndian: true, byteOrderMark: false).GetString(data[4..]),
        [0xFF, 0xFE, 0x00, 0x00, ..] => new UTF32Encoding(bigEndian: false, byteOrderMark: false).GetString(data[4..]),
        [0xFE, 0xFF, ..] => Encoding.BigEndianUnicode.GetString(data[2..]),
        [0xFF, 0xFE, ..] => Encoding.Unicode.GetString(data[2..]),
        [0xEF, 0xBB, 0xBF, ..] => Encoding.UTF8.GetString(data[3..]),
        _ => Encoding.UTF8.GetString(data),
    };

    /// <summary>
    ///     Parses XML text safely: document type definitions are refused and no resolver is used.
    /// </summary>
    /// <param name="text">The XML text.</param>
    /// <returns>The parsed document, with whitespace preserved.</returns>
    /// <exception cref="XmlException">Thrown when the text is not well-formed XML or has a document type definition.</exception>
    private static XDocument ParseXml(string text)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
        using var reader = XmlReader.Create(new StringReader(text), settings);
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }
}
