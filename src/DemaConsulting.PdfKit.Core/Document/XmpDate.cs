namespace DemaConsulting.PdfKit;

/// <summary>
///     Parses the date and time values of XMP metadata (ISO 8601 profile, XMP specification part 1 §8.2.2.3).
/// </summary>
/// <remarks>
///     <para>
///         The accepted forms are <c>YYYY</c>, <c>YYYY-MM</c>, <c>YYYY-MM-DD</c>, <c>YYYY-MM-DDThh:mm</c>,
///         <c>YYYY-MM-DDThh:mm:ss</c>, and <c>YYYY-MM-DDThh:mm:ss.s</c> (any number of fraction digits; digits beyond
///         the seventh, 100 nanoseconds, are ignored), each time form optionally followed by <c>Z</c> or a
///         <c>+hh:mm</c> or <c>-hh:mm</c> offset. As <see cref="PdfDate"/> does for PDF dates, a field that is absent
///         is the earliest value it can have (January 1, day 1, midnight) and a value without an offset is UTC.
///     </para>
///     <para>
///         The parser is stateless and thread-safe; it never throws.
///     </para>
/// </remarks>
internal static class XmpDate
{
    /// <summary>
    ///     Parses an XMP date.
    /// </summary>
    /// <param name="text">The text; surrounding white space is ignored.</param>
    /// <param name="value">Receives the date and time, or the default value.</param>
    /// <returns><see langword="true"/> when the text is a valid XMP date.</returns>
    internal static bool TryParse(string? text, out DateTimeOffset value)
    {
        value = default;
        if (text is null)
        {
            return false;
        }

        var span = text.AsSpan().Trim();
        var position = 0;
        if (!ReadNumber(span, ref position, 4, out var year))
        {
            return false;
        }

        int month = 1, day = 1, hour = 0, minute = 0, second = 0;
        long fraction = 0;
        var offset = TimeSpan.Zero;

        // The date part: -MM and -DD; the time part needs a date to the day: Thh:mm, :ss, .fraction, then the zone
        if (!ReadDatePart(span, ref position, ref month, ref day) ||
            (Consume(span, ref position, 'T') && !ReadTimePart(span, ref position, out hour, out minute, out second, out fraction, out offset)))
        {
            return false;
        }

        if (position != span.Length)
        {
            return false;
        }

        try
        {
            value = new DateTimeOffset(year, month, day, hour, minute, second, offset).AddTicks(fraction);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            // A field out of range, such as month 13 or an offset beyond 14 hours
            value = default;
            return false;
        }
    }

    /// <summary>
    ///     Reads the optional month and day of the date part.
    /// </summary>
    /// <param name="span">The text.</param>
    /// <param name="position">The position after the year; moved past the fields that are read.</param>
    /// <param name="month">Receives the month when it is present.</param>
    /// <param name="day">Receives the day when it is present.</param>
    /// <returns><see langword="false"/> when a field that starts is malformed.</returns>
    private static bool ReadDatePart(ReadOnlySpan<char> span, ref int position, ref int month, ref int day)
    {
        if (!Consume(span, ref position, '-'))
        {
            return true;
        }

        if (!ReadNumber(span, ref position, 2, out month))
        {
            return false;
        }

        return !Consume(span, ref position, '-') || ReadNumber(span, ref position, 2, out day);
    }

    /// <summary>
    ///     Reads the time part: the hour and minute, the optional second and fraction, and the optional zone.
    /// </summary>
    /// <param name="span">The text.</param>
    /// <param name="position">The position after the <c>T</c>; moved past the time part.</param>
    /// <param name="hour">Receives the hour.</param>
    /// <param name="minute">Receives the minute.</param>
    /// <param name="second">Receives the second; zero when absent.</param>
    /// <param name="fraction">Receives the fraction of the second in ticks; zero when absent.</param>
    /// <param name="offset">Receives the offset from UTC; zero when there is no zone designator.</param>
    /// <returns><see langword="false"/> when the time part is malformed.</returns>
    private static bool ReadTimePart(
        ReadOnlySpan<char> span,
        ref int position,
        out int hour,
        out int minute,
        out int second,
        out long fraction,
        out TimeSpan offset)
    {
        second = 0;
        fraction = 0;
        minute = 0;
        offset = TimeSpan.Zero;
        if (!ReadNumber(span, ref position, 2, out hour) || !Consume(span, ref position, ':') || !ReadNumber(span, ref position, 2, out minute))
        {
            return false;
        }

        if (Consume(span, ref position, ':'))
        {
            if (!ReadNumber(span, ref position, 2, out second))
            {
                return false;
            }

            if (position < span.Length && span[position] == '.' && !ReadFraction(span, ref position, out fraction))
            {
                return false;
            }
        }

        return ReadZone(span, ref position, out offset);
    }

    /// <summary>
    ///     Reads exactly a number of decimal digits.
    /// </summary>
    /// <param name="span">The text.</param>
    /// <param name="position">The position; moved past the digits when they are read.</param>
    /// <param name="digits">The number of digits.</param>
    /// <param name="number">Receives the number.</param>
    /// <returns><see langword="true"/> when that many digits were there.</returns>
    private static bool ReadNumber(ReadOnlySpan<char> span, ref int position, int digits, out int number)
    {
        number = 0;
        if (position + digits > span.Length)
        {
            return false;
        }

        for (var index = 0; index < digits; index++)
        {
            var character = span[position + index];
            if (character is < '0' or > '9')
            {
                return false;
            }

            number = (number * 10) + (character - '0');
        }

        position += digits;
        return true;
    }

    /// <summary>
    ///     Consumes a character when it is next.
    /// </summary>
    /// <param name="span">The text.</param>
    /// <param name="position">The position; moved past the character when it is read.</param>
    /// <param name="expected">The character.</param>
    /// <returns><see langword="true"/> when the character was there.</returns>
    private static bool Consume(ReadOnlySpan<char> span, ref int position, char expected)
    {
        if (position < span.Length && span[position] == expected)
        {
            position++;
            return true;
        }

        return false;
    }

    /// <summary>
    ///     Reads a decimal fraction of a second.
    /// </summary>
    /// <param name="span">The text.</param>
    /// <param name="position">The position of the decimal point; moved past the digits.</param>
    /// <param name="ticks">Receives the fraction in ticks (100 nanoseconds).</param>
    /// <returns><see langword="true"/> when at least one digit follows the point.</returns>
    private static bool ReadFraction(ReadOnlySpan<char> span, ref int position, out long ticks)
    {
        ticks = 0;
        position++;
        var start = position;
        var scale = TimeSpan.TicksPerSecond / 10;
        while (position < span.Length && span[position] is >= '0' and <= '9')
        {
            ticks += (span[position] - '0') * scale;
            scale /= 10;
            position++;
        }

        return position > start;
    }

    /// <summary>
    ///     Reads the optional time zone designator.
    /// </summary>
    /// <param name="span">The text.</param>
    /// <param name="position">The position; moved past the designator.</param>
    /// <param name="offset">Receives the offset from UTC; zero when there is no designator.</param>
    /// <returns><see langword="false"/> when a designator is malformed.</returns>
    private static bool ReadZone(ReadOnlySpan<char> span, ref int position, out TimeSpan offset)
    {
        offset = TimeSpan.Zero;
        if (position >= span.Length)
        {
            return true;
        }

        if (span[position] == 'Z')
        {
            position++;
            return true;
        }

        if (span[position] is not ('+' or '-'))
        {
            return false;
        }

        var sign = span[position] == '-' ? -1 : 1;
        position++;
        if (!ReadNumber(span, ref position, 2, out var hours) || !Consume(span, ref position, ':') || !ReadNumber(span, ref position, 2, out var minutes) || minutes > 59)
        {
            return false;
        }

        offset = new TimeSpan(sign * hours, sign * minutes, 0);
        return true;
    }
}
