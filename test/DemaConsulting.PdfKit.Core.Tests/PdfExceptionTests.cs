using DemaConsulting.PdfKit.Core.Tests.TestSupport;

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
