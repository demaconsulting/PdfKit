namespace DemaConsulting.PdfKit.CJK;

/// <summary>
///     Makes the predefined CJK CMaps available to PdfKit: <see cref="Register"/> registers the package's provider
///     with <see cref="PdfPredefinedCMaps"/>.
/// </summary>
/// <remarks>
///     <para>
///         Calling <see cref="Register"/> is optional where assemblies are loaded normally: the Core package tries
///         once to load this assembly and to call <see cref="Register"/> the first time a predefined CMap or CJK
///         CID to Unicode map is needed that no registered provider has (see <see cref="PdfPredefinedCMaps"/>). An
///         application that is trimmed or compiled ahead of time can lose this assembly because nothing references it
///         statically, so it should call <see cref="Register"/> once at startup, as it can anywhere. Registering twice
///         is harmless.
///     </para>
///     <para>
///         The package carries the 59 predefined CMaps PDF lists for CID-keyed fonts of the four CJK character
///         collections (with the CMaps they use) and the CID to Unicode maps of Adobe-Japan1, Adobe-GB1, Adobe-CNS1,
///         Adobe-Korea1, and Adobe-KR, from Adobe's open source CMap resources (BSD-3-Clause); see
///         <see cref="CMapNames"/>.
///     </para>
/// </remarks>
public static class PdfKitCjk
{
    /// <summary>
    ///     Gets the provider of the package's predefined CMaps, the single instance <see cref="Register"/> registers.
    /// </summary>
    /// <value>A thread-safe provider that returns the CMap resources of <see cref="CMapNames"/>.</value>
    public static IPdfPredefinedCMapProvider Provider { get; } = new CjkCMapProvider();

    /// <summary>
    ///     Gets the names of the CMaps the package carries, in ascending order.
    /// </summary>
    /// <remarks>
    ///     The encoding CMaps (such as <c>UniJIS-UCS2-H</c> and <c>90ms-RKSJ-V</c>), which map character codes to CIDs,
    ///     and the CID to Unicode maps (<c>Adobe-Japan1-UCS2</c>, <c>Adobe-GB1-UCS2</c>, <c>Adobe-CNS1-UCS2</c>,
    ///     <c>Adobe-Korea1-UCS2</c>, and <c>Adobe-KR-UCS2</c>).
    /// </remarks>
    /// <value>The CMap names; a new list on every call.</value>
    public static IReadOnlyList<string> CMapNames => CjkCMapData.GetNames();

    /// <summary>
    ///     Registers the package's predefined CMaps with PdfKit, so that CJK fonts that name a predefined CMap, or
    ///     belong to an Adobe CJK character collection but have no ToUnicode map, are decoded.
    /// </summary>
    public static void Register() => PdfPredefinedCMaps.Register(Provider);
}
