namespace DemaConsulting.PdfKit;

/// <summary>
///     A source of predefined CMap resources, which <see cref="PdfPredefinedCMaps"/> consults when a font names a
///     predefined CMap that PdfKit does not build in.
/// </summary>
/// <remarks>
///     <para>
///         The predefined CMaps of ISO 32000-2 §9.7.5.2 (for example <c>UniJIS-UCS2-H</c> or <c>GBK-EUC-V</c>) and
///         the CID to Unicode maps of the Adobe character collections (for example <c>Adobe-Japan1-UCS2</c>) are
///         resources of tens or hundreds of kilobytes each, so the Core package carries none of them (except the
///         Identity CMaps). A provider supplies them: the optional <c>DemaConsulting.PdfKit.CJK</c> package carries
///         the Adobe CMaps of the four CJK character collections, and an application can supply its own.
///     </para>
///     <para>
///         A provider returns the bytes of the resource in the CMap syntax Adobe publishes (the same PostScript
///         syntax as a CMap stream embedded in a PDF, including <c>usecmap</c>); PdfKit parses it with the same
///         limits as any CMap read from a document, follows <c>usecmap</c> by asking the registered providers for
///         the used CMap, and keeps the parsed result for the lifetime of the process. The name comes from a PDF
///         document and is therefore untrusted: a provider must treat it only as a key.
///     </para>
/// </remarks>
public interface IPdfPredefinedCMapProvider
{
    /// <summary>
    ///     Gets the bytes of a predefined CMap resource.
    /// </summary>
    /// <remarks>
    ///     The call must be thread-safe, never throw for an unknown name, and return the same content for the same
    ///     name every time, because PdfKit parses each name once and shares the result between documents.
    /// </remarks>
    /// <param name="name">The CMap's name, such as <c>UniJIS-UCS2-H</c>; never null.</param>
    /// <param name="data">The resource bytes when found; empty otherwise.</param>
    /// <returns><see langword="true"/> when the provider has the CMap; otherwise <see langword="false"/>.</returns>
    bool TryGetCMap(string name, out ReadOnlyMemory<byte> data);
}
