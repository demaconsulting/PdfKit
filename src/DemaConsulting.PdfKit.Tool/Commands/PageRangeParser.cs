// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     Parses and formats the page-range syntax shared by the commands.
/// </summary>
/// <remarks>
///     Pages are numbered from 1. A range list is a comma-separated list of items, each <c>N</c> (one page),
///     <c>N-M</c> (the pages N to M), or <c>N-</c> (page N to the last page). The pages keep the order given and
///     may repeat. A rotation list is a comma-separated list of <c>angle:item</c> entries, where the angle is 90, 180,
///     or 270 degrees clockwise. The parser holds no state and performs no I/O.
/// </remarks>
internal static class PageRangeParser
{
    /// <summary>
    ///     The rotation angles a rotation list accepts, in degrees clockwise.
    /// </summary>
    private static readonly int[] RotationAngles = [90, 180, 270];

    /// <summary>
    ///     Parses a page-range list into zero-based page indexes.
    /// </summary>
    /// <param name="spec">The range list, such as <c>1-3,5,8-</c>.</param>
    /// <param name="pageCount">The number of pages of the document.</param>
    /// <returns>The zero-based page indexes, in the order given; pages may repeat.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="spec"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the list is empty, an item is malformed, a page number is 0, a range runs backwards, or a page
    ///     is past the last page of the document.
    /// </exception>
    public static IReadOnlyList<int> Parse(string spec, int pageCount)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (string.IsNullOrWhiteSpace(spec))
        {
            throw new ArgumentException("A page range must not be empty");
        }

        var result = new List<int>();
        foreach (var item in spec.Split(','))
        {
            result.AddRange(ParseItem(item.Trim(), spec, pageCount));
        }

        return result;
    }

    /// <summary>
    ///     Parses a rotation list into zero-based page indexes with their rotation angles.
    /// </summary>
    /// <param name="spec">The rotation list, such as <c>90:2-5,180:7</c>.</param>
    /// <param name="pageCount">The number of pages of the document.</param>
    /// <returns>One entry per page and rotation entry, in the order given.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="spec"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the list is empty, an entry has no angle, the angle is not 90, 180, or 270, or the page range
    ///     is invalid (see <see cref="Parse"/>).
    /// </exception>
    public static IReadOnlyList<(int PageIndex, int Degrees)> ParseRotations(string spec, int pageCount)
    {
        ArgumentNullException.ThrowIfNull(spec);
        if (string.IsNullOrWhiteSpace(spec))
        {
            throw new ArgumentException("A rotation list must not be empty");
        }

        var result = new List<(int PageIndex, int Degrees)>();
        foreach (var entry in spec.Split(','))
        {
            var parts = entry.Trim().Split(':');
            if (parts.Length != 2 ||
                !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var degrees))
            {
                throw new ArgumentException($"Invalid rotation '{entry.Trim()}' in '{spec}'; use angle:pages, such as 90:2-5");
            }

            if (!RotationAngles.Contains(degrees))
            {
                throw new ArgumentException($"Invalid rotation angle {degrees}; use 90, 180, or 270");
            }

            result.AddRange(ParseItem(parts[1].Trim(), spec, pageCount).Select(index => (index, degrees)));
        }

        return result;
    }

    /// <summary>
    ///     Determines whether a text consists only of the characters of a page-range list (digits, commas, and hyphens).
    /// </summary>
    /// <param name="text">The text to test.</param>
    /// <returns><see langword="true"/> when the text is not empty and has only those characters.</returns>
    public static bool LooksLikeRange(string text) =>
        !string.IsNullOrEmpty(text) && text.All(c => char.IsAsciiDigit(c) || c is ',' or '-');

    /// <summary>
    ///     Formats zero-based page indexes as a page-range list of one-based pages, collapsing consecutive pages.
    /// </summary>
    /// <param name="pageIndexes">The zero-based page indexes.</param>
    /// <returns>The sorted list without duplicates, such as <c>1-3,5</c>; empty for no pages.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pageIndexes"/> is null.</exception>
    public static string Format(IEnumerable<int> pageIndexes)
    {
        ArgumentNullException.ThrowIfNull(pageIndexes);

        var pages = pageIndexes.Distinct().Order().ToList();
        var builder = new StringBuilder();
        var position = 0;
        while (position < pages.Count)
        {
            // Extend the run while the next page follows directly
            var end = position;
            while (end + 1 < pages.Count && pages[end + 1] == pages[end] + 1)
            {
                end++;
            }

            if (builder.Length > 0)
            {
                builder.Append(',');
            }

            builder.Append(pages[position] + 1);
            if (end > position)
            {
                builder.Append('-').Append(pages[end] + 1);
            }

            position = end + 1;
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Parses one item (<c>N</c>, <c>N-M</c>, or <c>N-</c>) into zero-based page indexes.
    /// </summary>
    /// <param name="item">The trimmed item.</param>
    /// <param name="spec">The whole list, for error messages.</param>
    /// <param name="pageCount">The number of pages of the document.</param>
    /// <returns>The zero-based page indexes of the item.</returns>
    private static IEnumerable<int> ParseItem(string item, string spec, int pageCount)
    {
        var parts = item.Split('-');
        if (parts.Length > 2 || !TryParsePage(parts[0], out var first) ||
            (parts.Length == 2 && parts[1].Length > 0 && !TryParsePage(parts[1], out _)))
        {
            throw new ArgumentException($"Invalid page range '{item}' in '{spec}'; use N, N-M, or N-");
        }

        // A single page has no hyphen; an open range ends with the last page
        var isOpen = parts.Length == 2 && parts[1].Length == 0;
        var last = first;
        if (parts.Length == 2)
        {
            last = isOpen ? pageCount : int.Parse(parts[1], CultureInfo.InvariantCulture);
        }

        if (first < 1)
        {
            throw new ArgumentException($"Invalid page range '{item}': pages are numbered from 1");
        }

        if (last < first && !isOpen)
        {
            throw new ArgumentException($"Invalid page range '{item}': the range runs backwards");
        }

        if (first > pageCount || last > pageCount)
        {
            throw new ArgumentException(
                $"Page range '{item}' is out of range: the document has {pageCount} page{(pageCount == 1 ? string.Empty : "s")}");
        }

        return Enumerable.Range(first - 1, last - first + 1);
    }

    /// <summary>
    ///     Parses a page number made only of digits.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="page">Receives the page number.</param>
    /// <returns><see langword="true"/> when the text is a non-negative integer; otherwise <see langword="false"/>.</returns>
    private static bool TryParsePage(string text, out int page) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out page);
}
