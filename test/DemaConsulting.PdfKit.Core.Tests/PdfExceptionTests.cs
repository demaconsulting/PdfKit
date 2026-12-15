using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Images;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     Unit tests for the PdfException unit: <see cref="PdfException"/> and its derived exception types.
/// </summary>
public class PdfExceptionTests
{
    /// <summary>
    ///     Proves that every PDF-specific exception type can be caught as <see cref="PdfException"/>.
    /// </summary>
    [Fact]
    public void PdfException_DerivedTypes_CaughtAsBase_AllAreCaught()
    {
        // Arrange: one instance of each derived exception type
        Exception[] exceptions =
        [
            new PdfFormatException("format"),
            new PdfPasswordException("password"),
            new PdfUnsupportedFeatureException("unsupported"),
            new PdfFontLicenseException("license", 0x0002),
        ];

        // Act: throw each one and catch it through the common base type
        var caught = exceptions.Select(exception =>
        {
            try
            {
                throw exception;
            }
            catch (PdfException pdfException)
            {
                return pdfException;
            }
        }).ToList();

        // Assert: every exception was caught by the base type, unchanged
        Assert.Equal(exceptions, caught);
    }

    /// <summary>
    ///     Proves that the base exception keeps the message and the inner exception it was given.
    /// </summary>
    [Fact]
    public void PdfException_Constructor_MessageAndInner_PreservesBoth()
    {
        // Arrange: a cause and a message
        var inner = new InvalidOperationException("cause");

        // Act: construct the exception
        var exception = new PdfException("failure", inner);

        // Assert: both values are preserved
        Assert.Equal("failure", exception.Message);
        Assert.Same(inner, exception.InnerException);
    }

    /// <summary>
    ///     Proves that every exception type provides a non-empty default message.
    /// </summary>
    [Fact]
    public void PdfException_DefaultConstructors_Called_ProvideMessages()
    {
        // Arrange / Act: construct each type with its parameterless constructor
        Exception[] exceptions =
        [
            new PdfException(),
            new PdfFormatException(),
            new PdfPasswordException(),
            new PdfUnsupportedFeatureException(),
            new PdfFontLicenseException(),
        ];

        // Assert: every message is meaningful text
        Assert.All(exceptions, exception => Assert.False(string.IsNullOrWhiteSpace(exception.Message)));
    }

    /// <summary>
    ///     Proves that every exception type has the general code of its failure until a more specific one is given, that
    ///     a code can be set when the exception is created, and that an empty code is refused.
    /// </summary>
    [Fact]
    public void PdfException_Code_DefaultPerTypeAndOverridable_ReportsCode()
    {
        // Arrange / Act: each type without a code, and with the same code set at creation
        var defaults = new PdfException[]
        {
            new PdfException("base"),
            new PdfFormatException("format"),
            new PdfPasswordException("password"),
            new PdfUnsupportedFeatureException("unsupported"),
            new PdfFontLicenseException("license"),
        }.Select(exception => exception.Code).ToArray();
        var specific = new PdfFormatException("xref") { Code = PdfErrorCodes.FormatXrefInvalid };
        var repeated = new PdfFormatException("again", specific);

        // Assert: the general codes, the one set, and the default for a wrapper
        Assert.Equal(
            [PdfErrorCodes.PdfFailure, PdfErrorCodes.FormatMalformed, PdfErrorCodes.EncryptionPasswordRequired, PdfErrorCodes.FeatureUnsupported, PdfErrorCodes.FontLicenseRestricted],
            defaults);
        Assert.Equal(PdfErrorCodes.FormatXrefInvalid, specific.Code);
        Assert.Equal(PdfErrorCodes.FormatMalformed, repeated.Code);
        Assert.Throws<ArgumentException>(() => new PdfException("bad") { Code = string.Empty });
        Assert.Throws<ArgumentNullException>(() => new PdfException("bad") { Code = null! });
    }

    /// <summary>
    ///     Proves that the optional members that tell more about a failure are absent unless given: the encryption scheme
    ///     of a password failure and the feature of an unsupported-feature failure.
    /// </summary>
    [Fact]
    public void PdfException_SchemeAndFeature_Given_Reported()
    {
        // Arrange / Act: exceptions without and with the members
        var bare = new PdfPasswordException("password");
        var password = new PdfPasswordException("password") { Filter = "Standard", SubFilter = "sub", Version = 4, Revision = 4 };
        var feature = new PdfUnsupportedFeatureException("unsupported") { Feature = "JBIG2Decode" };

        // Assert: absent by default, as given otherwise
        Assert.Equal((null, null, null, null), (bare.Filter, bare.SubFilter, bare.Version, bare.Revision));
        Assert.Equal(("Standard", "sub", 4, 4), (password.Filter, password.SubFilter, password.Version, password.Revision));
        Assert.Null(new PdfUnsupportedFeatureException("unsupported").Feature);
        Assert.Equal("JBIG2Decode", feature.Feature);
    }

    /// <summary>
    ///     Proves that every code constant is a unique, lowercase, dot-separated token of a family and a reason.
    /// </summary>
    [Fact]
    public void PdfErrorCodes_Constants_UniqueAndWellFormed()
    {
        // Arrange: every public constant of the catalog
        var fields = typeof(PdfErrorCodes).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .ToArray();
        var values = fields.Select(field => (string)field.GetRawConstantValue()!).ToArray();

        // Assert: the catalog is not empty, every value has the form family.reason, and no value is used twice
        Assert.True(fields.Length > 50);
        Assert.All(values, value => Assert.Matches(@"^[a-z][a-z0-9]*(-[a-z0-9]+)*(\.[a-z][a-z0-9]*(-[a-z0-9]+)*)+$", value));
        Assert.Equal(values.Length, values.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(fields.Length, fields.Select(field => field.Name).Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>
    ///     Proves that <c>limit.*</c> only ever means that a budget was exhausted: the family has exactly the budget
    ///     codes, and the bounds on the shape of one input (the predictor row size) are <c>format.*</c> codes
    ///     (GitHub issue 45, item 2). A new <c>limit.*</c> code must be added here deliberately.
    /// </summary>
    [Fact]
    public void PdfErrorCodes_LimitFamily_OnlyBudgetCodes()
    {
        // Arrange: the codes of the limit family
        var limits = GetCodes().Where(code => code.StartsWith("limit.", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray();

        // Assert: the budget codes, and the predictor row size outside the family
        Assert.Equal(["limit.decoded-size", "limit.exceeded", "limit.issues-exceeded", "limit.nesting-depth"], limits);
        Assert.Equal("format.predictor-row-size", PdfErrorCodes.FormatPredictorRowSize);
        Assert.Equal("limit.decoded-size", PdfErrorCodes.LimitDecodedSize);
    }

    /// <summary>
    ///     Proves that the error code catalog of the user guide lists every constant of <see cref="PdfErrorCodes"/> and
    ///     nothing else.
    /// </summary>
    [Fact]
    public void PdfErrorCodes_Constants_ListedInUserGuideCatalog()
    {
        // Arrange: the codes in the table of the "Error Codes" section of the user guide
        var guide = File.ReadAllLines(Path.Combine(FindRepositoryRoot(), "docs", "user_guide", "introduction.md"));
        var start = Array.FindIndex(guide, line => line.StartsWith("### Error Codes", StringComparison.Ordinal));
        Assert.True(start >= 0);
        var documented = new List<string>();
        for (var index = start + 1; index < guide.Length && !guide[index].StartsWith("#", StringComparison.Ordinal); index++)
        {
            if (guide[index].StartsWith("| `", StringComparison.Ordinal))
            {
                documented.Add(guide[index].Split('`')[1]);
            }
        }

        // Assert: the same set, each code once
        Assert.Equal(documented.Count, documented.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(GetCodes().Order(StringComparer.Ordinal), documented.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that the constants table of the user guide names every constant of <see cref="PdfErrorCodes"/> with its
    ///     code, and nothing else.
    /// </summary>
    [Fact]
    public void PdfErrorCodes_Constants_NamedInUserGuideConstantsTable()
    {
        // Arrange: the rows (constant and code) of the table under "Constants of PdfErrorCodes"
        var guide = File.ReadAllLines(Path.Combine(FindRepositoryRoot(), "docs", "user_guide", "introduction.md"));
        var start = Array.FindIndex(guide, line => line.StartsWith("#### Constants of PdfErrorCodes", StringComparison.Ordinal));
        Assert.True(start >= 0);
        var documented = new List<string>();
        for (var index = start + 1; index < guide.Length && !guide[index].StartsWith("#", StringComparison.Ordinal); index++)
        {
            if (guide[index].StartsWith("| `", StringComparison.Ordinal))
            {
                var parts = guide[index].Split('`');
                documented.Add($"{parts[1]} = {parts[3]}");
            }
        }

        var actual = typeof(PdfErrorCodes).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => $"{field.Name} = {(string)field.GetRawConstantValue()!}");

        // Assert: the same constants with the same codes, each once
        Assert.Equal(documented.Count, documented.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(actual.Order(StringComparer.Ordinal), documented.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that every kind of every issue family maps to one defined code of the catalog, and that no defined kind
    ///     falls to <see cref="PdfErrorCodes.IssueOther"/> (which is the code of a kind a version does not know).
    /// </summary>
    [Fact]
    public void PdfIssue_KindsOfEveryFamily_MapToOneDefinedCode()
    {
        // Arrange: the catalog, and the code of every defined kind of each family
        var catalog = GetCodes().ToHashSet(StringComparer.Ordinal);
        var extraction = Enum.GetValues<PdfIssueKind>().Where(kind => kind != PdfIssueKind.Other)
            .Select(kind => new PdfIssue(kind, PdfIssueSeverity.Warning, "m").Code).ToList();
        var content = Enum.GetValues<PdfContentIssueKind>().Select(kind => new PdfContentIssue(kind, "m", 0, 0).Code).ToList();
        var ua = Enum.GetValues<PdfUaIssueKind>().Select(kind => new PdfUaIssue(kind, "m").Code).ToList();
        var pdfA = Enum.GetValues<PdfAIssueKind>().Select(kind => new PdfAIssue(kind, "m").Code).ToList();

        // Assert: every code is in the catalog and is not the catch-all; the kinds of the extraction, UA, and PDF/A
        // families have codes of their own
        foreach (var code in extraction.Concat(content).Concat(ua).Concat(pdfA))
        {
            Assert.Contains(code, catalog);
            Assert.NotEqual(PdfErrorCodes.IssueOther, code);
        }

        Assert.Equal(extraction.Count, extraction.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(ua.Count, ua.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(pdfA.Count, pdfA.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(PdfErrorCodes.IssueOther, new PdfIssue(PdfIssueKind.Other, PdfIssueSeverity.Warning, "m").Code);
        Assert.Equal(PdfErrorCodes.IssueOther, new PdfIssue((PdfIssueKind)9999, PdfIssueSeverity.Warning, "m").Code);
    }

    /// <summary>
    ///     Proves that every issue family implements <see cref="IPdfIssue"/> with a code, a severity, and a message,
    ///     and reports the location it has.
    /// </summary>
    [Fact]
    public void IPdfIssue_EveryFamily_ReportsCodeSeverityMessageAndLocation()
    {
        // Arrange: one issue of each family in the core library
        var id = new PdfObjectId(7, 0);
        IPdfIssue[] issues =
        [
            new PdfIssue(PdfIssueKind.FontDefect, PdfIssueSeverity.Warning, "font") { PageIndex = 2, ObjectId = id },
            new PdfContentIssue(PdfContentIssueKind.UnreadableContent, "content", -1, -1),
            new PdfUaIssue(PdfUaIssueKind.MissingTitle, "ua", 3),
            new PdfAIssue(PdfAIssueKind.Encrypted, "pdfa"),
        ];

        // Assert: the contract of the interface
        Assert.All(issues, issue =>
        {
            Assert.False(string.IsNullOrEmpty(issue.Code));
            Assert.False(string.IsNullOrEmpty(issue.Message));
            Assert.True(Enum.IsDefined(issue.Severity));
        });
        Assert.Equal((2, id), (issues[0].PageIndex, issues[0].ObjectId));
        Assert.Equal(PdfIssueSeverity.Error, issues[1].Severity);
        Assert.Null(issues[1].PageIndex);
        Assert.Equal(3, issues[2].PageIndex);
        Assert.Equal((PdfErrorCodes.PdfAEncrypted, PdfIssueSeverity.Error, (int?)null), (issues[3].Code, issues[3].Severity, issues[3].PageIndex));
    }

    /// <summary>
    ///     Gets every constant of <see cref="PdfErrorCodes"/>.
    /// </summary>
    /// <returns>The code strings.</returns>
    private static IEnumerable<string> GetCodes() =>
        typeof(PdfErrorCodes).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!);

    /// <summary>
    ///     Finds the root of the repository by looking for the user guide directory above the test assembly.
    /// </summary>
    /// <returns>The path of the root directory.</returns>
    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "docs", "user_guide", "introduction.md")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("The repository root was not found above the test assembly.");
    }

    /// <summary>
    ///     Proves that representative throw sites of the library report the specific code of their failure and, for an
    ///     unsupported feature, the feature.
    /// </summary>
    [Fact]
    public void PdfException_Code_RepresentativeThrowSites_ReportSpecificCodes()
    {
        // Arrange: a stream with a filter PdfKit does not know and one with bad hexadecimal data
        var unknownFilter = new PdfDictionary { { "Filter", new PdfName("Bogus") } };
        var badHex = new PdfDictionary { { "Filter", new PdfName("ASCIIHexDecode") } };

        // Act: reach the throw sites of filters, the object parser, images, fonts, and a document without structure
        var filter = Assert.Throws<PdfUnsupportedFeatureException>(() => FilterPipeline.Decode(unknownFilter, new byte[] { 1 }, null));
        var hex = Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(badHex, "0Z>"u8.ToArray(), null));
        var syntax = Assert.Throws<PdfFormatException>(() => ContentTestWorld.Parse("[1 2"));
        var jpeg = Assert.Throws<PdfFormatException>(() => JpegReader.Read(new byte[] { 1, 2, 3 }));
        var png = Assert.Throws<PdfFormatException>(() => PngReader.Read(new byte[16]));
        var font = Assert.Throws<PdfFormatException>(() => SfntReader.ReadFace(new byte[64], 0));
        var license = Assert.Throws<PdfFontLicenseException>(() => PdfEmbeddedFont.Load(SyntheticFontBuilder.Font(fsType: 0x0200).Build()));
        var restricted = Assert.Throws<PdfFontLicenseException>(() => PdfEmbeddedFont.Load(SyntheticFontBuilder.Font(fsType: 0x0002).Build()));
        var structure = Assert.Throws<PdfFormatException>(() => PdfDocument.Open("%PDF-1.4\nnothing to read here\n"u8.ToArray()));

        // Assert: the codes
        Assert.Equal((PdfErrorCodes.FilterUnsupported, "Bogus"), (filter.Code, filter.Feature));
        Assert.Equal(PdfErrorCodes.FormatStreamInvalid, hex.Code);
        Assert.Equal(PdfErrorCodes.FormatSyntax, syntax.Code);
        Assert.Equal(PdfErrorCodes.FormatImageInvalid, jpeg.Code);
        Assert.Equal(PdfErrorCodes.FormatImageInvalid, png.Code);
        Assert.Equal(PdfErrorCodes.FontProgramInvalid, font.Code);
        Assert.Equal(PdfErrorCodes.FontLicenseBitmapOnly, license.Code);
        Assert.Equal(PdfErrorCodes.FontLicenseRestricted, restricted.Code);
        Assert.Equal(PdfErrorCodes.FormatXrefInvalid, structure.Code);
    }

    /// <summary>
    ///     Proves that a format exception reports the byte offset of the defect.
    /// </summary>
    [Fact]
    public void PdfException_FormatException_OffsetGiven_ReportsOffset()
    {
        // Arrange: a defect position in a file
        const long offset = 1234;

        // Act: construct the exception with and without an inner exception
        var plain = new PdfFormatException("bad token", offset);
        var wrapped = new PdfFormatException("bad token", offset, new InvalidDataException("cause"));

        // Assert: both report the offset and the message
        Assert.Equal(offset, plain.Offset);
        Assert.Equal(offset, wrapped.Offset);
        Assert.Equal("bad token", plain.Message);
        Assert.IsType<InvalidDataException>(wrapped.InnerException);
    }

    /// <summary>
    ///     Proves that a format exception without a position reports no offset.
    /// </summary>
    [Fact]
    public void PdfException_FormatException_NoOffset_OffsetIsNull()
    {
        // Arrange / Act: construct the exception without an offset
        var exception = new PdfFormatException("cycle", new InvalidOperationException("cause"));

        // Assert: the offset is absent
        Assert.Null(exception.Offset);
    }

    /// <summary>
    ///     Proves that a negative offset is rejected because it cannot identify a file position.
    /// </summary>
    [Fact]
    public void PdfException_FormatException_NegativeOffset_ThrowsArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert: both offset constructors reject a negative offset
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfFormatException("bad", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfFormatException("bad", -1, null));
    }

    /// <summary>
    ///     Proves that password and unsupported-feature exceptions keep their message and cause, so they can
    ///     be told apart from malformed input.
    /// </summary>
    [Fact]
    public void PdfException_PasswordAndUnsupported_MessageAndInner_PreservesBoth()
    {
        // Arrange: a shared cause
        var inner = new InvalidOperationException("cause");

        // Act: construct both specific exception types
        var password = new PdfPasswordException("wrong password", inner);
        var unsupported = new PdfUnsupportedFeatureException("handler", inner);

        // Assert: each keeps its message and cause, and neither is a format exception
        Assert.Equal("wrong password", password.Message);
        Assert.Same(inner, password.InnerException);
        Assert.Equal("handler", unsupported.Message);
        Assert.Same(inner, unsupported.InnerException);
        Assert.IsNotType<PdfFormatException>(password, exactMatch: false);
        Assert.IsNotType<PdfFormatException>(unsupported, exactMatch: false);
    }

    /// <summary>
    ///     Proves that a refusal is a malformed-input exception marked as a refusal, that ordinary malformed-input
    ///     exceptions are not, and that the stack check refuses only when the stack is nearly exhausted.
    /// </summary>
    [Fact]
    public void PdfException_FormatException_StackCheckAndRefusal_MarksRefusals()
    {
        // Arrange: a refusal and an ordinary malformed-input exception
        var refusal = PdfFormatException.Refusal("refused");
        var damage = new PdfFormatException("damaged", 12);

        // Act: run the stack check normally and with the stack nearly exhausted
        var normal = Record.Exception(PdfFormatException.EnsureSufficientStack);
        var exhausted = StackTestRunner.RunWithStackExhausted(PdfFormatException.EnsureSufficientStack);

        // Assert: only refusals are marked; the check passes normally and refuses near exhaustion
        Assert.True(refusal.IsRefusal);
        Assert.Equal("refused", refusal.Message);
        Assert.Null(refusal.Offset);
        Assert.False(damage.IsRefusal);
        Assert.Null(normal);
        Assert.True(Assert.IsType<PdfFormatException>(exhausted).IsRefusal);
    }

    /// <summary>
    ///     Proves that a font license exception keeps its message, cause, and the font's embedding permissions, and
    ///     reports 0 permissions when none are given.
    /// </summary>
    [Fact]
    public void PdfException_FontLicenseException_Constructors_PreserveMessageAndPermissions()
    {
        // Arrange: a cause
        var inner = new InvalidOperationException("cause");

        // Act: construct the exception with each constructor
        var withPermissions = new PdfFontLicenseException("restricted", 0x0202);
        var withInner = new PdfFontLicenseException("refused", inner);
        var withMessage = new PdfFontLicenseException("refused");
        var withDefaults = new PdfFontLicenseException();

        // Assert: the values given are kept, permissions default to 0, and it is not a format exception
        Assert.Equal(("restricted", 0x0202), (withPermissions.Message, withPermissions.EmbeddingPermissions));
        Assert.Same(inner, withInner.InnerException);
        Assert.Equal(("refused", 0), (withMessage.Message, withMessage.EmbeddingPermissions));
        Assert.Equal(0, withDefaults.EmbeddingPermissions);
        Assert.IsNotType<PdfFormatException>(withPermissions, exactMatch: false);
    }
}
