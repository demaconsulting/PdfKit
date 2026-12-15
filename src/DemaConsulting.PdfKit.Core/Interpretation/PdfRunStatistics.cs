// Copyright (c) DEMA Consulting
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace DemaConsulting.PdfKit;

/// <summary>
///     What an interpreter run consumed of each counted limit: the bytes and values it decoded and parsed, and the
///     operations, glyphs, images, shadings, and path segments it executed or reported.
/// </summary>
/// <remarks>
///     <para>
///         Every field is the exact amount charged to the limit of the same name in <see cref="PdfInterpreterOptions"/>
///         (<c>MaxContentBytes</c>, <c>MaxContentValues</c>, <c>MaxFontBytes</c>, <c>MaxOperations</c>,
///         <c>MaxGlyphs</c>, <c>MaxImages</c>, <c>MaxShadings</c>, and <c>MaxPathSegments</c>), so a caller that must
///         bound a whole render, however many interpreters it runs, adds the statistics up instead of decoding and
///         parsing the content again to count it; <see cref="PdfInterpreterBudget"/> does that for interpreters that
///         share it.
///     </para>
///     <para>
///         The statistics count work that was done: the event that would have exceeded a run limit is not counted, a
///         font that an earlier run of the same cache loaded costs nothing again, and a font stream the font limit
///         refused is charged only the bytes its decode produced before it stopped (a failed Flate, LZW, or run-length
///         decode is charged what was left of the limit, since it fails only when its output does not fit), never the
///         size the stream would have had.
///     </para>
///     <para>
///         The same type describes the totals and what is left of a <see cref="PdfInterpreterBudget"/>.
///     </para>
/// </remarks>
/// <param name="ContentBytes">The bytes decoded from content streams.</param>
/// <param name="ContentValues">The value units of parsed content (see <see cref="PdfInterpreterOptions.MaxContentValues"/>).</param>
/// <param name="FontBytes">The bytes decoded from font streams.</param>
/// <param name="Operations">The operations and operand elements executed (see <see cref="PdfInterpreterOptions.MaxOperations"/>).</param>
/// <param name="Glyphs">The glyphs shown.</param>
/// <param name="Images">The images painted.</param>
/// <param name="Shadings">The shadings painted.</param>
/// <param name="PathSegments">The path segments reported.</param>
public readonly record struct PdfRunStatistics(
    long ContentBytes,
    long ContentValues,
    long FontBytes,
    long Operations,
    long Glyphs,
    long Images,
    long Shadings,
    long PathSegments);
