namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds hand-written one-page documents with optional content (layers) for the tests of optional content,
///     interpretation, and extraction.
/// </summary>
/// <remarks>
///     The document is <see cref="ExtractionTestFile"/> with the test font as object 5, the extra objects from number
///     10 on, and an <c>/OCProperties</c> entry in the catalog. <see cref="StandardProperties"/> and
///     <see cref="StandardObjects"/> give two groups: object 10 is on and object 11 is off in the default configuration;
///     <see cref="StandardResources"/> names them <c>/On</c> and <c>/Off</c> in the page's <c>/Properties</c>. Everything
///     is written in PDF syntax so the expected effect of each entry is visible in the test. Stateless and thread-safe.
/// </remarks>
internal static class OptionalContentTestFile
{
    /// <summary>
    ///     The <c>/OCProperties</c> value with the groups of <see cref="StandardObjects"/>, the second one off.
    /// </summary>
    public const string StandardProperties = "<< /OCGs [10 0 R 11 0 R] /D << /OFF [11 0 R] >> >>";

    /// <summary>
    ///     The page resources: the test font as <c>/F1</c> and the standard groups as <c>/On</c> and <c>/Off</c> properties.
    /// </summary>
    public const string StandardResources = "/Font << /F1 5 0 R >> /Properties << /On 10 0 R /Off 11 0 R >>";

    /// <summary>
    ///     Gets the objects numbered 10 and 11: a group that is on and a group that is off by default.
    /// </summary>
    public static string[] StandardObjects { get; } =
    [
        "<< /Type /OCG /Name (On) >>",
        "<< /Type /OCG /Name (Off) >>",
    ];

    /// <summary>
    ///     Builds and opens a one-page document with optional content.
    /// </summary>
    /// <param name="content">The page's content stream text; each character one byte.</param>
    /// <param name="ocProperties">The <c>/OCProperties</c> value in PDF syntax, or null for a catalog without it.</param>
    /// <param name="objects">The objects numbered from 10 in PDF syntax, or null for none.</param>
    /// <param name="resources">The entries of the page's resource dictionary.</param>
    /// <param name="pageEntries">Further entries of the page dictionary.</param>
    /// <param name="more">Adds further objects (streams, for example), or null.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(
        string content,
        string? ocProperties = StandardProperties,
        string[]? objects = null,
        string resources = StandardResources,
        string pageEntries = "",
        Action<PdfTestFileBuilder>? more = null)
    {
        objects ??= StandardObjects;
        return ExtractionTestFile.Open(
            content,
            resources,
            pageEntries,
            builder =>
            {
                builder.Object(5, ExtractionTestFile.TestFont());
                for (var index = 0; index < objects.Length; index++)
                {
                    builder.Object(10 + index, objects[index]);
                }

                more?.Invoke(builder);
            },
            ocProperties is null ? string.Empty : $"/OCProperties {ocProperties}");
    }

    /// <summary>
    ///     Builds and opens a document that has optional content and no content stream text, for tests of the optional
    ///     content model alone.
    /// </summary>
    /// <param name="ocProperties">The <c>/OCProperties</c> value in PDF syntax.</param>
    /// <param name="objects">The objects numbered from 10 in PDF syntax.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument OpenModel(string ocProperties, params string[] objects) =>
        Open(string.Empty, ocProperties, objects);
}
