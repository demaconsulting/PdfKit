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
