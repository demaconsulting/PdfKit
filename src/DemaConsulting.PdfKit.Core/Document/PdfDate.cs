namespace DemaConsulting.PdfKit;

/// <summary>
///     Parses and formats PDF date strings such as <c>D:20240131154500+01'00'</c>.
/// </summary>
/// <remarks>
///     <para>
///         ISO 32000-2 §7.9.4 writes a date as <c>D:</c> followed by the year, month, day, hour, minute, and second as
///         digits and an offset such as <c>+01'00</c>, where every field after the year is optional and the offset
///         starts with <c>+</c>, <c>-</c>, or <c>Z</c> for the relationship to universal time.
///         Writers vary, so parsing is tolerant: the <c>D:</c> prefix may be missing, missing fields take their
///         earliest value (month and day 1, time 00:00:00), the apostrophe of the offset may be missing or
///         followed by a trailing apostrophe (the PDF 1.7 form <c>+01'00'</c>), <c>Z</c> may be followed by a
///         zero offset, and surrounding white space is ignored. A date without an offset is taken as universal
///         time, because the standard leaves its relationship to universal time unknown.
///     </para>
///     <para>
///         A string that is not a date, or whose fields are out of range (for example month 13 or 31 February),
///         is rejected rather than guessed. The class is stateless and thread-safe.
///     </para>
/// </remarks>
public static class PdfDate
{
    /// <summary>
    ///     The largest offset from universal time that <see cref="DateTimeOffset"/> can represent, in minutes.
    /// </summary>
    private const int MaxOffsetMinutes = 14 * 60;

    /// <summary>
    ///     Parses a PDF date string.
    /// </summary>
    /// <param name="text">The date text, for example the text of the <c>/CreationDate</c> string; may be null.</param>
    /// <param name="value">The parsed date and time with its offset; the default value when parsing fails.</param>
    /// <returns><see langword="true"/> when <paramref name="text"/> is a valid PDF date.</returns>
    public static bool TryParse(string? text, out DateTimeOffset value)
    {
        value = default;
        if (text is null)
        {
            return false;
        }

        // Drop surrounding white space and the optional D: prefix
        var span = text.AsSpan().Trim();
        if (span.StartsWith("D:", StringComparison.Ordinal))
        {
            span = span[2..];
        }

        // The year is required; every later field is optional but must be complete when present
        var reader = new FieldReader(span);
        if (!reader.TryReadNumber(4, out var year) || year < 1)
        {
            return false;
        }

        var month = reader.ReadOptional(2, 1);
        var day = reader.ReadOptional(2, 1);
        var hour = reader.ReadOptional(2, 0);
        var minute = reader.ReadOptional(2, 0);
        var second = reader.ReadOptional(2, 0);
        if (month is < 1 or > 12 || hour > 23 || minute > 59 || second > 59 ||
            day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        // Read the offset from universal time, then require that nothing but apostrophes and white space follows
        if (!TryReadOffset(ref reader, out var offsetMinutes) || !reader.IsAtEndIgnoring('\''))
        {
            return false;
        }

        // The universal time must also be representable, which fails only at the extremes of years 1 and 9999
        var local = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);
        var offset = TimeSpan.FromMinutes(offsetMinutes);
        var utcTicks = local.Ticks - offset.Ticks;
        if (utcTicks < DateTime.MinValue.Ticks || utcTicks > DateTime.MaxValue.Ticks)
        {
            return false;
        }

        value = new DateTimeOffset(local, offset);
        return true;
    }

    /// <summary>
    ///     Formats a date and time as a PDF date string, for example <c>D:20240131154500+01'00'</c>.
    /// </summary>
    /// <remarks>
    ///     Every field is written, with the offset from universal time in the PDF 1.7 form <c>+HH'mm'</c> (or
    ///     <c>-HH'mm'</c>), or <c>Z</c> when the offset is zero, so that the string is readable by PDF 1.x and 2.0
    ///     readers alike and <see cref="TryParse"/> returns the same instant. PDF dates have whole seconds:
    ///     fractions of a second are dropped. Stateless and thread-safe.
    /// </remarks>
    /// <param name="value">The date and time with its offset from universal time.</param>
    /// <returns>The PDF date string, always 23 characters with an offset or 17 with <c>Z</c>.</returns>
    public static string Format(DateTimeOffset value)
    {
        // The local date and time fields, then the relationship to universal time
        var text = value.ToString("'D:'yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var offset = value.Offset;
        if (offset == TimeSpan.Zero)
        {
            return text + "Z";
        }

        var sign = offset < TimeSpan.Zero ? '-' : '+';
        var magnitude = offset.Duration();
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{text}{sign}{magnitude.Hours:00}'{magnitude.Minutes:00}'");
    }

    /// <summary>
    ///     Reads the optional offset from universal time: <c>Z</c>, or a sign with hours and optional minutes.
    /// </summary>
    /// <param name="reader">The field reader, positioned after the time fields.</param>
    /// <param name="offsetMinutes">The offset in minutes east of universal time; 0 when there is none.</param>
    /// <returns><see langword="true"/> when the offset is absent or valid.</returns>
    private static bool TryReadOffset(ref FieldReader reader, out int offsetMinutes)
    {
        offsetMinutes = 0;
        var sign = reader.Peek();
        if (sign is not ('+' or '-' or 'Z'))
        {
            return true;
        }

        reader.Skip();

        // Hours and minutes are optional after Z (which some writers follow with 00'00) and after a sign
        var hours = reader.ReadOptional(2, 0);
        reader.SkipApostrophe();
        var minutes = reader.ReadOptional(2, 0);
        if (hours > 23 || minutes > 59)
        {
            return false;
        }

        var magnitude = (hours * 60) + minutes;
        if (sign == 'Z')
        {
            return magnitude == 0;
        }

        offsetMinutes = sign == '-' ? -magnitude : magnitude;
        return magnitude <= MaxOffsetMinutes;
    }

    /// <summary>
    ///     Reads the fixed-width decimal fields of a date string from left to right.
    /// </summary>
    /// <remarks>
    ///     A ref struct over the text, so reading allocates nothing. Not thread-safe; it is used by one call.
    /// </remarks>
    /// <param name="text">The text after the optional <c>D:</c> prefix.</param>
    private ref struct FieldReader(ReadOnlySpan<char> text)
    {
        /// <summary>
        ///     The text being read.
        /// </summary>
        private readonly ReadOnlySpan<char> _text = text;

        /// <summary>
        ///     The index of the next character to read.
        /// </summary>
        private int _position;

        /// <summary>
        ///     Returns the next character without consuming it.
        /// </summary>
        /// <returns>The next character, or the null character at the end of the text.</returns>
        public readonly char Peek() => _position < _text.Length ? _text[_position] : '\0';

        /// <summary>
        ///     Consumes one character.
        /// </summary>
        public void Skip() => _position++;

        /// <summary>
        ///     Consumes an apostrophe when one is next.
        /// </summary>
        public void SkipApostrophe()
        {
            if (Peek() == '\'')
            {
                _position++;
            }
        }

        /// <summary>
        ///     Reads a field of exactly <paramref name="width"/> decimal digits.
        /// </summary>
        /// <param name="width">The number of digits.</param>
        /// <param name="value">The field value; 0 when the field is not complete.</param>
        /// <returns><see langword="true"/> when the field was read; the position is unchanged otherwise.</returns>
        public bool TryReadNumber(int width, out int value)
        {
            value = 0;
            if (_position + width > _text.Length)
            {
                return false;
            }

            for (var index = 0; index < width; index++)
            {
                var digit = _text[_position + index];
                if (!char.IsAsciiDigit(digit))
                {
                    value = 0;
                    return false;
                }

                value = (value * 10) + (digit - '0');
            }

            _position += width;
            return true;
        }

        /// <summary>
        ///     Reads an optional field, or returns a default when it is absent.
        /// </summary>
        /// <remarks>
        ///     A field is absent when the text ends or does not continue with a complete field; the position
        ///     then does not move, so every later field is absent as well.
        /// </remarks>
        /// <param name="width">The number of digits.</param>
        /// <param name="defaultValue">The value of an absent field.</param>
        /// <returns>The field value or <paramref name="defaultValue"/>.</returns>
        public int ReadOptional(int width, int defaultValue) =>
            TryReadNumber(width, out var value) ? value : defaultValue;

        /// <summary>
        ///     Determines whether only the given character and white space remain.
        /// </summary>
        /// <param name="ignored">The character that may remain, such as a trailing apostrophe.</param>
        /// <returns><see langword="true"/> when nothing else follows the position.</returns>
        public readonly bool IsAtEndIgnoring(char ignored)
        {
            foreach (var character in _text[_position..])
            {
                if (character != ignored && !char.IsWhiteSpace(character))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
