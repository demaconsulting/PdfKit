namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfDate unit: <see cref="PdfDate"/>.
/// </summary>
/// <remarks>
///     The unit is a pure function over text, so the tests feed it date strings and compare the result with
///     <see cref="DateTimeOffset"/> values built independently.
/// </remarks>
public class PdfDateTests
{
    /// <summary>
    ///     Proves that a complete date with an offset is parsed with all of its fields.
    /// </summary>
    [Fact]
    public void PdfDate_TryParse_CompleteDate_ParsesAllFields()
    {
        // Arrange: a complete date in the ISO 32000-2 form
        const string text = "D:20240131154530+05'30";

        // Act: parse it
        var parsed = PdfDate.TryParse(text, out var value);

        // Assert: every field and the offset
        Assert.True(parsed);
        Assert.Equal(new DateTimeOffset(2024, 1, 31, 15, 45, 30, new TimeSpan(5, 30, 0)), value);
    }

    /// <summary>
    ///     Proves that the PDF 1.7 form with a trailing apostrophe, a negative offset, and Z are all accepted.
    /// </summary>
    /// <param name="text">The date text.</param>
    /// <param name="offsetMinutes">The expected offset from universal time in minutes.</param>
    [Theory]
    [InlineData("D:19991231235959-08'00'", -480)]
    [InlineData("D:19991231235959-0800", -480)]
    [InlineData("D:19991231235959Z", 0)]
    [InlineData("D:19991231235959Z00'00'", 0)]
    [InlineData("D:19991231235959", 0)]
    public void PdfDate_TryParse_OffsetForms_ParsesOffset(string text, int offsetMinutes)
    {
        // Act: parse the date
        var parsed = PdfDate.TryParse(text, out var value);

        // Assert: the same local time with the expected offset
        Assert.True(parsed);
        Assert.Equal(new DateTime(1999, 12, 31, 23, 59, 59, DateTimeKind.Unspecified), value.DateTime);
        Assert.Equal(TimeSpan.FromMinutes(offsetMinutes), value.Offset);
    }

    /// <summary>
    ///     Proves that a partial date fills the missing fields with their earliest values.
    /// </summary>
    /// <param name="text">The partial date text.</param>
    /// <param name="month">The expected month.</param>
    /// <param name="day">The expected day.</param>
    /// <param name="hour">The expected hour.</param>
    [Theory]
    [InlineData("D:2023", 1, 1, 0)]
    [InlineData("D:202306", 6, 1, 0)]
    [InlineData("D:20230615", 6, 15, 0)]
    [InlineData("D:2023061514", 6, 15, 14)]
    [InlineData("2023061514", 6, 15, 14)]
    [InlineData("  D:2023061514  ", 6, 15, 14)]
    public void PdfDate_TryParse_PartialDate_DefaultsMissingFields(string text, int month, int day, int hour)
    {
        // Act: parse the partial date
        var parsed = PdfDate.TryParse(text, out var value);

        // Assert: the given fields and the defaults, in universal time
        Assert.True(parsed);
        Assert.Equal(new DateTimeOffset(2023, month, day, hour, 0, 0, TimeSpan.Zero), value);
    }

    /// <summary>
    ///     Proves that text that is not a valid date is rejected.
    /// </summary>
    /// <param name="text">The invalid text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("D:")]
    [InlineData("D:20")]
    [InlineData("yesterday")]
    [InlineData("D:20231301")]
    [InlineData("D:20230230")]
    [InlineData("D:2023010125")]
    [InlineData("D:202301011260")]
    [InlineData("D:20230101120")]
    [InlineData("D:20230101120000+25'00'")]
    [InlineData("D:20230101120000Z05'00'")]
    [InlineData("D:20230101120000 extra")]
    [InlineData("D:0000")]
    public void PdfDate_TryParse_InvalidText_ReturnsFalse(string? text)
    {
        // Act: parse the text
        var parsed = PdfDate.TryParse(text, out var value);

        // Assert: rejected with the default value
        Assert.False(parsed);
        Assert.Equal(default, value);
    }

    /// <summary>
    ///     Proves that dates at the limits of the representable range are accepted or rejected, never thrown.
    /// </summary>
    [Fact]
    public void PdfDate_TryParse_ExtremeDates_DoesNotThrow()
    {
        // Act: parse the last representable instant and one whose universal time is beyond the range
        var last = PdfDate.TryParse("D:99991231235959Z", out var lastValue);
        var beyond = PdfDate.TryParse("D:99991231235959-01'00'", out _);
        var before = PdfDate.TryParse("D:00010101000000+01'00'", out _);

        // Assert: the representable date parses and the others are rejected
        Assert.True(last);
        Assert.Equal(9999, lastValue.Year);
        Assert.False(beyond);
        Assert.False(before);
    }
}
