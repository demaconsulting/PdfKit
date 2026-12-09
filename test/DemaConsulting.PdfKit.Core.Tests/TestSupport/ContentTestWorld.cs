using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     An in-memory setting for content interpretation tests: an object table, a resource dictionary, and helpers that
///     build resources from PDF syntax and run content into a <see cref="RecordingContentDevice"/>.
/// </summary>
/// <remarks>
///     Interpreter and Interpretation subsystem tests describe fonts, forms, images, and graphics states in PDF syntax
///     so the expected effect of every entry is visible in the test. Objects are parsed with the library's object
///     parser and stored in a <see cref="TestObjectResolver"/>. Not thread-safe; each test creates its own instance.
/// </remarks>
internal sealed class ContentTestWorld
{
    /// <summary>
    ///     The next free object number.
    /// </summary>
    private int _nextNumber = 100;

    /// <summary>
    ///     Gets the object table that resolves references.
    /// </summary>
    public TestObjectResolver Resolver { get; } = new();

    /// <summary>
    ///     Gets the resource dictionary the content runs with.
    /// </summary>
    public PdfDictionary Resources { get; } = [];

    /// <summary>
    ///     Parses one object written in PDF syntax.
    /// </summary>
    /// <param name="syntax">The object, for example <c>&lt;&lt; /Type /Font &gt;&gt;</c>; references such as <c>5 0 R</c> are allowed.</param>
    /// <returns>The object.</returns>
    public static PdfObject Parse(string syntax) => new ObjectParser(new Lexer(Encoding.Latin1.GetBytes(syntax))).ParseObject();

    /// <summary>
    ///     Parses a dictionary written in PDF syntax.
    /// </summary>
    /// <param name="syntax">The dictionary.</param>
    /// <returns>The dictionary.</returns>
    public static PdfDictionary Dictionary(string syntax) => Assert.IsType<PdfDictionary>(Parse(syntax));

    /// <summary>
    ///     Creates an unfiltered stream.
    /// </summary>
    /// <param name="dictionary">The stream dictionary in PDF syntax.</param>
    /// <param name="data">The data; each character one byte.</param>
    /// <returns>The stream.</returns>
    public static PdfStream Stream(string dictionary, string data) => new(Dictionary(dictionary), Encoding.Latin1.GetBytes(data));

    /// <summary>
    ///     Adds an indirect object to the table.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <returns>A reference to it.</returns>
    public PdfReference Add(PdfObject value) => Resolver.Add(_nextNumber++, value);

    /// <summary>
    ///     Adds a named resource, stored as an indirect object.
    /// </summary>
    /// <param name="category">The resource category, such as <c>Font</c>.</param>
    /// <param name="name">The resource name without the slash.</param>
    /// <param name="value">The resource.</param>
    /// <returns>The reference stored in the resources.</returns>
    public PdfReference AddResource(string category, string name, PdfObject value) => AddResource(Resources, category, name, value);

    /// <summary>
    ///     Adds a named resource to a given resource dictionary, stored as an indirect object.
    /// </summary>
    /// <param name="resources">The resource dictionary.</param>
    /// <param name="category">The resource category.</param>
    /// <param name="name">The resource name without the slash.</param>
    /// <param name="value">The resource.</param>
    /// <returns>The reference stored in the resources.</returns>
    public PdfReference AddResource(PdfDictionary resources, string category, string name, PdfObject value)
    {
        if (resources.Get(category) is not PdfDictionary entries)
        {
            entries = [];
            resources[category] = entries;
        }

        var reference = Add(value);
        entries[name] = reference;
        return reference;
    }

    /// <summary>
    ///     Creates a simple test font: a Type 1 font named <c>TestFont</c> with WinAnsiEncoding, every code the same
    ///     width, and a descriptor with ascent 800 and descent −200.
    /// </summary>
    /// <param name="width">The width of every code in glyph space units.</param>
    /// <returns>The font dictionary.</returns>
    public static PdfDictionary TestFont(int width = 500)
    {
        var widths = string.Join(' ', Enumerable.Repeat(width, 256));
        return Dictionary(
            $"<< /Type /Font /Subtype /Type1 /BaseFont /TestFont /Encoding /WinAnsiEncoding /FirstChar 0 /LastChar 255 " +
            $"/Widths [{widths}] /FontDescriptor << /Type /FontDescriptor /FontName /TestFont /Flags 32 /Ascent 800 /Descent -200 >> >>");
    }

    /// <summary>
    ///     Runs content written as text into a new recording device.
    /// </summary>
    /// <param name="content">The content-stream text; each character one byte.</param>
    /// <param name="options">The interpreter options, or null for the defaults.</param>
    /// <param name="transform">The initial transformation, or null for the identity.</param>
    /// <returns>The device with the recorded events.</returns>
    public RecordingContentDevice Run(string content, PdfInterpreterOptions? options = null, PdfMatrix? transform = null) =>
        Run(PdfContentParser.Parse(Encoding.Latin1.GetBytes(content)), options, transform);

    /// <summary>
    ///     Runs a list of operations into a new recording device.
    /// </summary>
    /// <param name="operations">The operations.</param>
    /// <param name="options">The interpreter options, or null for the defaults.</param>
    /// <param name="transform">The initial transformation, or null for the identity.</param>
    /// <returns>The device with the recorded events.</returns>
    public RecordingContentDevice Run(IReadOnlyList<PdfContentOperation> operations, PdfInterpreterOptions? options = null, PdfMatrix? transform = null)
    {
        var device = new RecordingContentDevice();
        new PdfContentInterpreter(device, options).Run(operations, Resources, Resolver, transform ?? PdfMatrix.Identity);
        return device;
    }
}
