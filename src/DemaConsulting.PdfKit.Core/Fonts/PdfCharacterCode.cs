namespace DemaConsulting.PdfKit;

/// <summary>
///     One character code read from a string shown with a font, and the number of bytes it took.
/// </summary>
/// <remarks>
///     Simple fonts use one byte per code; composite fonts use one to four, as their CMap's codespace ranges decide.
///     The length matters for the word spacing, which ISO 32000-2 §9.3.3 applies to the single-byte code 32 only.
/// </remarks>
/// <param name="CharacterCode">The code value, big-endian; four-byte codes above 0x7FFFFFFF are negative.</param>
/// <param name="Length">The number of bytes of the code, from 1 to 4.</param>
public readonly record struct PdfCharacterCode(int CharacterCode, int Length);
