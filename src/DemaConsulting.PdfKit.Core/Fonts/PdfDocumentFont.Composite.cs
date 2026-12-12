using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The composite-font part of <see cref="PdfDocumentFont"/>: the descendant CIDFont, the encoding CMap, and the
///     CID to glyph ID map of Type 0 fonts.
/// </summary>
public sealed partial class PdfDocumentFont
{
    /// <summary>
    ///     The largest number of entries read from a <c>/CIDToGIDMap</c> stream: one per two-byte CID.
    /// </summary>
    private const int MaxCidToGidEntries = 65_536;

    /// <summary>
    ///     The encoding CMap of a composite font, or null for simple fonts.
    /// </summary>
    private CMap? _encoding;

    /// <summary>
    ///     The glyph ID of each CID from a <c>/CIDToGIDMap</c> stream, or null when CIDs are glyph IDs (Identity).
    /// </summary>
    private ushort[]? _cidToGid;

    /// <summary>
    ///     Reads the entries of a composite font: encoding CMap, descendant CIDFont, descriptor, glyph map, widths.
    /// </summary>
    private void LoadComposite()
    {
        Guard("encoding CMap", LoadEncodingCMap);
        _encoding ??= CMap.CreateIdentity(vertical: false);
        IsVertical = _encoding.IsVertical;

        // The descendant CIDFont holds the font type, descriptor, glyph map, and widths
        var descendant = GuardResult("descendant CIDFont", FindDescendant);
        if (descendant is null)
        {
            return;
        }

        Guard("font descriptor", () => LoadDescriptor(descendant));
        IsSymbolic = Descriptor?.IsSymbolic ?? false;
        Guard("font program", LoadProgram);
        if (Kind == PdfDocumentFontKind.Type0CidFontType2)
        {
            Guard("CIDToGIDMap", () => LoadCidToGidMap(descendant));
        }

        Guard("widths", () => LoadCidWidths(descendant));
    }

    /// <summary>
    ///     Reads the <c>/Encoding</c> entry: a predefined CMap name or an embedded CMap stream.
    /// </summary>
    private void LoadEncodingCMap()
    {
        switch (_resolver.Resolve(Dictionary.Get("Encoding")))
        {
            case PdfName name:
                var warnings = new List<string>();
                _encoding = CreatePredefinedCMap(name.Value, warnings);
                AddWarnings(warnings);
                break;

            case PdfStream stream:
                var cmap = LoadCMap(stream);
                if (cmap.CodespaceRanges.Count == 0 && !cmap.HasCidMappings)
                {
                    AddWarning("The encoding CMap has no codespace ranges or CID mappings; Identity-H is used.");
                    return;
                }

                _encoding = cmap;
                break;

            default:
                AddWarning("The composite font has no usable /Encoding; Identity-H is used.");
                break;
        }
    }

    /// <summary>
    ///     Finds the descendant CIDFont and sets the font kind from its subtype.
    /// </summary>
    /// <returns>The CIDFont dictionary, or null when there is none.</returns>
    private PdfDictionary? FindDescendant()
    {
        var descendant = ResolveDescendant();
        if (descendant is null)
        {
            AddWarning("The composite font has no descendant CIDFont; CIDs are not mapped to glyphs or widths.");
            return null;
        }

        Kind = descendant.Get<PdfName>(PdfName.Subtype, _resolver)?.Value switch
        {
            "CIDFontType0" => PdfDocumentFontKind.Type0CidFontType0,
            "CIDFontType2" => PdfDocumentFontKind.Type0CidFontType2,
            var other => WarnUnknownCidFont(other),
        };
        if (BaseFontName.Length == 0)
        {
            BaseFontName = descendant.Get<PdfName>("BaseFont", _resolver)?.Value ?? string.Empty;
        }

        return descendant;
    }

    /// <summary>
    ///     Resolves the descendant CIDFont dictionary without recording anything, so that it can be read again after
    ///     loading (for the description of why codes are unmapped).
    /// </summary>
    /// <returns>The CIDFont dictionary, or null when there is none.</returns>
    private PdfDictionary? ResolveDescendant()
    {
        // /DescendantFonts is a one-element array; a bare dictionary is accepted too
        var entry = _resolver.Resolve(Dictionary.Get("DescendantFonts"));
        return entry switch
        {
            PdfArray { Count: > 0 } array => _resolver.Resolve(array[0]) as PdfDictionary,
            PdfDictionary dictionary => dictionary,
            _ => null,
        };
    }

    /// <summary>
    ///     Describes the character collection of the descendant CIDFont (<c>/CIDSystemInfo</c>) for diagnostics.
    /// </summary>
    /// <returns>For example <c>Adobe-Japan1</c>; null when the font states no readable collection.</returns>
    private string? DescribeCharacterCollection()
    {
        try
        {
            if (ResolveDescendant()?.Get<PdfDictionary>("CIDSystemInfo", _resolver) is not { } info)
            {
                return null;
            }

            var registry = info.Get<PdfString>("Registry", _resolver)?.ToText();
            var ordering = info.Get<PdfString>("Ordering", _resolver)?.ToText();
            return string.IsNullOrEmpty(registry) || string.IsNullOrEmpty(ordering) ? null : $"{registry}-{ordering}";
        }
        catch (PdfException)
        {
            // A damaged CIDSystemInfo only costs the detail of the description
            return null;
        }
    }

    /// <summary>
    ///     Records an unknown CIDFont subtype.
    /// </summary>
    /// <param name="subtype">The subtype, or null when missing.</param>
    /// <returns><see cref="PdfDocumentFontKind.Unknown"/>.</returns>
    private PdfDocumentFontKind WarnUnknownCidFont(string? subtype)
    {
        AddWarning($"The CIDFont subtype /{subtype ?? "(missing)"} is not known.");
        return PdfDocumentFontKind.Unknown;
    }

    /// <summary>
    ///     Reads the <c>/CIDToGIDMap</c> of a CIDFontType2 CIDFont.
    /// </summary>
    /// <remarks>
    ///     Identity (the default) maps each CID to the glyph ID of the same value; a stream holds a two-byte
    ///     big-endian glyph ID per CID, from CID 0. At most <see cref="MaxCidToGidEntries"/> entries are read and a
    ///     trailing odd byte is ignored. A stream is decoded within <see cref="MaxCidToGidMapBytes"/>, and read once
    ///     per stream cache.
    /// </remarks>
    /// <param name="descendant">The CIDFont dictionary.</param>
    private void LoadCidToGidMap(PdfDictionary descendant)
    {
        switch (_resolver.Resolve(descendant.Get("CIDToGIDMap")))
        {
            case PdfNull:
                break;

            case PdfName { Value: "Identity" }:
                break;

            case PdfStream stream:
                _cidToGid = _streams.Read(stream, StreamCache.CidToGidMapUse, () => ReadCidToGidMap(stream));
                break;

            default:
                AddWarning("The /CIDToGIDMap is neither Identity nor a stream; Identity is used.");
                break;
        }
    }

    /// <summary>
    ///     Decodes a <c>/CIDToGIDMap</c> stream into the glyph ID of each CID.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <returns>The glyph IDs, at most <see cref="MaxCidToGidEntries"/>.</returns>
    /// <exception cref="PdfException">Thrown when the stream cannot be decoded within its limit or the budget.</exception>
    private ushort[] ReadCidToGidMap(PdfStream stream)
    {
        var data = _streams.Decode(stream, _resolver, MaxCidToGidMapBytes).Span;
        var count = Math.Min(data.Length / 2, MaxCidToGidEntries);
        var map = new ushort[count];
        for (var cid = 0; cid < count; cid++)
        {
            map[cid] = (ushort)((data[2 * cid] << 8) | data[(2 * cid) + 1]);
        }

        return map;
    }
}
