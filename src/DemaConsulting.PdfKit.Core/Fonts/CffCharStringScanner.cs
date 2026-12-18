using System.Globalization;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Finds the subroutines and the accent-composition operands a set of Type 2 charstrings reaches, by walking their
///     operators without drawing anything.
/// </summary>
/// <remarks>
///     <para>
///         <b>Structural only.</b> The scanner never builds an outline. It runs the operand stack only as far as the
///         structure of the charstring needs: the numbers that select a subroutine (<c>callsubr</c> and
///         <c>callgsubr</c>, with the subroutine bias of the INDEX size), the number of stem hints (which decides how
///         many mask bytes follow <c>hintmask</c> and <c>cntrmask</c>), and the <c>bchar</c> and <c>achar</c> operands
///         of the deprecated four-argument <c>endchar</c> that composes an accented glyph from two standard-encoding
///         glyphs. Stack values are tracked as integers or as unknown, so arithmetic that feeds a subroutine number is
///         followed for <c>add</c>, <c>sub</c>, <c>neg</c>, <c>dup</c>, and <c>exch</c>.
///     </para>
///     <para>
///         <b>Hostile input.</b> Subroutine calls nest at most 10 levels (the format's limit), the stack holds at most
///         96 values, every operand and mask is bounds-checked, and the walk spends at most 4,000,000 steps in total
///         (calls can fan out exponentially). Anything the scanner cannot follow safely (an operator that is reserved or
///         not supported, such as <c>index</c> and <c>roll</c>; a subroutine number that is unknown or out of range; a
///         truncated operand; an exhausted budget; a charstring that returns or runs out of data without
///         <c>endchar</c>, directly or inside a subroutine; an <c>endchar</c> with other than 0, 1, 4, or 5 operands)
///         throws a <see cref="PdfFormatException"/>, so the caller can embed
///         the font whole instead of risking a subset with a missing subroutine. Not thread-safe; one instance scans
///         the charstrings of one font.
///     </para>
/// </remarks>
internal sealed class CffCharStringScanner
{
    /// <summary>
    ///     The deepest level subroutine calls may nest (the format's limit).
    /// </summary>
    private const int MaxCallDepth = 10;

    /// <summary>
    ///     The most values the operand stack may hold; more than the format's limit of 48, for tolerance.
    /// </summary>
    private const int MaxStackDepth = 96;

    /// <summary>
    ///     The most operators the walk executes over all charstrings.
    /// </summary>
    private const int StepBudget = 4_000_000;

    /// <summary>
    ///     The operator <c>return</c>.
    /// </summary>
    private const int ReturnOperator = 11;

    /// <summary>
    ///     The operator <c>endchar</c>.
    /// </summary>
    private const int EndCharOperator = 14;

    /// <summary>
    ///     The operator <c>callsubr</c>.
    /// </summary>
    private const int CallSubrOperator = 10;

    /// <summary>
    ///     The operator <c>callgsubr</c>.
    /// </summary>
    private const int CallGlobalSubrOperator = 29;

    /// <summary>
    ///     The operator <c>hintmask</c>.
    /// </summary>
    private const int HintMaskOperator = 19;

    /// <summary>
    ///     The operator <c>cntrmask</c>.
    /// </summary>
    private const int CounterMaskOperator = 20;

    /// <summary>
    ///     The escape byte that starts a two-byte operator.
    /// </summary>
    private const int EscapeOperator = 12;

    /// <summary>
    ///     The stack effect (values popped and pushed) of the escaped operators whose results the scanner does not
    ///     track, keyed by their second byte: <c>and</c>, <c>or</c>, <c>not</c>, <c>abs</c>, <c>div</c>, <c>eq</c>,
    ///     <c>drop</c>, <c>put</c>, <c>get</c>, <c>ifelse</c>, <c>random</c>, <c>mul</c>, and <c>sqrt</c>.
    /// </summary>
    private static readonly Dictionary<int, (int Pops, int Pushes)> UntrackedEffects = new()
    {
        [3] = (2, 1),
        [4] = (2, 1),
        [5] = (1, 1),
        [9] = (1, 1),
        [12] = (2, 1),
        [15] = (2, 1),
        [18] = (1, 0),
        [20] = (2, 0),
        [21] = (1, 1),
        [22] = (4, 1),
        [23] = (0, 1),
        [24] = (2, 1),
        [26] = (1, 1),
    };

    /// <summary>
    ///     The font program bytes the entries refer to.
    /// </summary>
    private readonly ReadOnlyMemory<byte> _data;

    /// <summary>
    ///     The position and length of each global subroutine.
    /// </summary>
    private readonly (int Offset, int Length)[] _globalSubrs;

    /// <summary>
    ///     The position and length of each local subroutine.
    /// </summary>
    private readonly (int Offset, int Length)[] _localSubrs;

    /// <summary>
    ///     The operand stack: the value of each entry, or null when it is not a tracked integer.
    /// </summary>
    private readonly List<long?> _stack = [];

    /// <summary>
    ///     The number of stem hints declared so far in the charstring being scanned.
    /// </summary>
    private int _stems;

    /// <summary>
    ///     The operators that may still be executed.
    /// </summary>
    private int _budget = StepBudget;

    /// <summary>
    ///     The accent composition of the charstring being scanned, when it ends with the four-argument endchar.
    /// </summary>
    private (int Base, int Accent)? Composition { get; set; }

    /// <summary>
    ///     Initializes a new instance of the <see cref="CffCharStringScanner"/> class.
    /// </summary>
    /// <param name="data">The font program bytes the entries refer to.</param>
    /// <param name="globalSubrs">The position and length of each global subroutine.</param>
    /// <param name="localSubrs">The position and length of each local subroutine; empty for none.</param>
    public CffCharStringScanner(
        ReadOnlyMemory<byte> data,
        (int Offset, int Length)[] globalSubrs,
        (int Offset, int Length)[] localSubrs)
    {
        _data = data;
        _globalSubrs = globalSubrs;
        _localSubrs = localSubrs;
    }

    /// <summary>
    ///     Gets the indices of the global subroutines reached so far.
    /// </summary>
    public HashSet<int> UsedGlobalSubrs { get; } = [];

    /// <summary>
    ///     Gets the indices of the local subroutines reached so far.
    /// </summary>
    public HashSet<int> UsedLocalSubrs { get; } = [];

    /// <summary>
    ///     Scans one charstring, recording the subroutines it reaches.
    /// </summary>
    /// <param name="charString">The position and length of the charstring.</param>
    /// <returns>
    ///     The standard-encoding codes of the base and accent glyphs when the charstring ends with the four-argument
    ///     <c>endchar</c>; otherwise <see langword="null"/>.
    /// </returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the charstring cannot be followed (see the class remarks) or does not end with <c>endchar</c>.
    /// </exception>
    public (int Base, int Accent)? Scan((int Offset, int Length) charString)
    {
        _stack.Clear();
        _stems = 0;
        Composition = null;

        // A glyph must finish with endchar, directly or from inside a (nested) subroutine; a top-level return or
        // running out of data is malformed. Only a subroutine's end of data acts as an implicit return.
        if (!Run(charString.Offset, charString.Length, 0))
        {
            throw Unsupported("A CFF charstring ends without an endchar.");
        }

        return Composition;
    }

    /// <summary>
    ///     Gets the subroutine bias of an INDEX with the given number of entries.
    /// </summary>
    /// <param name="count">The number of subroutines.</param>
    /// <returns>107, 1131, or 32768.</returns>
    public static int GetBias(int count)
    {
        if (count < 1240)
        {
            return 107;
        }

        return count < 33900 ? 1131 : 32768;
    }

    /// <summary>
    ///     Creates the exception for a charstring the scanner cannot follow.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The exception.</returns>
    private static PdfFormatException Unsupported(string message) =>
        new(message, 0) { Code = PdfErrorCodes.FontProgramInvalid };

    /// <summary>
    ///     Determines whether an operator draws or moves the pen, which clears the operand stack.
    /// </summary>
    /// <param name="op">The operator byte.</param>
    /// <returns><see langword="true"/> for the path construction operators.</returns>
    private static bool IsPathOperator(int op) => op is 4 or 5 or 6 or 7 or 8 or 21 or 22 or 24 or 25 or 26 or 27 or 30 or 31;

    /// <summary>
    ///     Determines whether an operator declares stem hints.
    /// </summary>
    /// <param name="op">The operator byte.</param>
    /// <returns><see langword="true"/> for <c>hstem</c>, <c>vstem</c>, <c>hstemhm</c>, and <c>vstemhm</c>.</returns>
    private static bool IsStemOperator(int op) => op is 1 or 3 or 18 or 23;

    /// <summary>
    ///     Reads a number operand.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="first">The first byte, 28 or 32 to 255.</param>
    /// <param name="position">The position after the first byte; advanced past the operand.</param>
    /// <param name="end">The end of the charstring.</param>
    /// <returns>The integer value, or null for a number with a fractional part.</returns>
    /// <exception cref="PdfFormatException">Thrown when the operand is truncated.</exception>
    private static long? ReadNumber(ReadOnlySpan<byte> data, byte first, ref int position, int end)
    {
        var extra = first switch
        {
            28 => 2,
            255 => 4,
            >= 247 => 1,
            _ => 0,
        };
        if (position + extra > end)
        {
            throw Unsupported("A CFF charstring operand is truncated.");
        }

        var next = extra > 0 ? data[position] : 0;
        long? value = first switch
        {
            28 => (short)((data[position] << 8) | data[position + 1]),
            255 => ReadFixed(data, position),
            >= 251 => -((first - 251) * 256) - data[position] - 108,
            >= 247 => ((first - 247) * 256) + next + 108,
            _ => first - 139,
        };
        position += extra;
        return value;
    }

    /// <summary>
    ///     Reads a 16.16 fixed-point operand.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="position">The position of the four bytes.</param>
    /// <returns>The integer value, or null when it has a fractional part.</returns>
    private static long? ReadFixed(ReadOnlySpan<byte> data, int position)
    {
        var raw = (data[position] << 24) | (data[position + 1] << 16) | (data[position + 2] << 8) | data[position + 3];
        return (raw & 0xFFFF) == 0 ? raw >> 16 : null;
    }

    /// <summary>
    ///     Runs a charstring or subroutine.
    /// </summary>
    /// <param name="offset">The position of the code.</param>
    /// <param name="length">The length of the code.</param>
    /// <param name="depth">The call nesting depth.</param>
    /// <returns><see langword="true"/> when the charstring ended (<c>endchar</c>); <see langword="false"/> on return.</returns>
    /// <exception cref="PdfFormatException">Thrown when the code cannot be followed.</exception>
    private bool Run(int offset, int length, int depth)
    {
        if (depth > MaxCallDepth)
        {
            throw Unsupported("CFF subroutines nest more than 10 levels deep.");
        }

        var position = offset;
        var end = offset + length;
        while (position < end)
        {
            if (--_budget < 0)
            {
                throw Unsupported("A CFF charstring needs too many steps to scan.");
            }

            var op = _data.Span[position++];
            if (op is 28 or >= 32)
            {
                Push(ReadNumber(_data.Span, op, ref position, end));
                continue;
            }

            var flow = Execute(op, ref position, end, depth);
            if (flow != Flow.Continue)
            {
                return flow == Flow.End;
            }
        }

        // Code that ends without return acts as if it returned
        return false;
    }

    /// <summary>
    ///     Executes one operator.
    /// </summary>
    /// <param name="op">The operator byte, 0 to 31 except 28.</param>
    /// <param name="position">The position after the operator; advanced past any operand bytes it owns.</param>
    /// <param name="end">The end of the code.</param>
    /// <param name="depth">The call nesting depth.</param>
    /// <returns>How the code goes on.</returns>
    /// <exception cref="PdfFormatException">Thrown when the operator is reserved or cannot be followed.</exception>
    private Flow Execute(int op, ref int position, int end, int depth)
    {
        switch (op)
        {
            case CallSubrOperator:
                return CallSubroutine(_localSubrs, UsedLocalSubrs, depth);

            case CallGlobalSubrOperator:
                return CallSubroutine(_globalSubrs, UsedGlobalSubrs, depth);

            case ReturnOperator:
                return Flow.Return;

            case EndCharOperator:
                RecordComposition();
                return Flow.End;

            case HintMaskOperator:
            case CounterMaskOperator:
                // The mask has one bit per stem, including the stems the operator itself declares
                DeclareStems();
                position += (_stems + 7) / 8;
                return position <= end ? Flow.Continue : throw Unsupported("A CFF hint mask is truncated.");

            case EscapeOperator:
                ExecuteEscaped(ref position, end);
                return Flow.Continue;

            default:
                if (IsStemOperator(op))
                {
                    DeclareStems();
                }
                else if (IsPathOperator(op))
                {
                    _stack.Clear();
                }
                else
                {
                    throw Unsupported(string.Create(CultureInfo.InvariantCulture, $"A CFF charstring holds the unsupported operator {op}."));
                }

                return Flow.Continue;
        }
    }

    /// <summary>
    ///     Executes an escaped (two-byte) operator.
    /// </summary>
    /// <param name="position">The position of the second byte; advanced past it.</param>
    /// <param name="end">The end of the code.</param>
    /// <exception cref="PdfFormatException">Thrown for an operator the scanner cannot follow.</exception>
    private void ExecuteEscaped(ref int position, int end)
    {
        if (position >= end)
        {
            throw Unsupported("A CFF charstring ends inside an escaped operator.");
        }

        var op = _data.Span[position++];
        switch (op)
        {
            case 10:
                PushBinary((first, second) => first + second);
                break;

            case 11:
                PushBinary((first, second) => first - second);
                break;

            case 14:
                Push(-PopValue());
                break;

            case 27:
                var top = PopValue();
                Push(top);
                Push(top);
                break;

            case 28:
                var upper = PopValue();
                var lower = PopValue();
                Push(upper);
                Push(lower);
                break;

            case >= 34 and <= 37:
                // The flex operators draw, so they clear the stack
                _stack.Clear();
                break;

            default:
                if (!UntrackedEffects.TryGetValue(op, out var effect))
                {
                    throw Unsupported(string.Create(CultureInfo.InvariantCulture, $"A CFF charstring holds the unsupported operator 12 {op}."));
                }

                Discard(effect.Pops);
                for (var index = 0; index < effect.Pushes; index++)
                {
                    Push(null);
                }

                break;
        }
    }

    /// <summary>
    ///     Calls a subroutine: pops its number, records it, and runs it.
    /// </summary>
    /// <param name="subrs">The subroutines of the kind called.</param>
    /// <param name="used">Receives the index of the subroutine.</param>
    /// <param name="depth">The call nesting depth of the caller.</param>
    /// <returns>How the caller goes on.</returns>
    /// <exception cref="PdfFormatException">Thrown when the number is unknown or out of range.</exception>
    private Flow CallSubroutine((int Offset, int Length)[] subrs, HashSet<int> used, int depth)
    {
        var index = PopValue() + GetBias(subrs.Length);
        if (index < 0 || index >= subrs.Length)
        {
            throw Unsupported("A CFF charstring calls a subroutine that does not exist.");
        }

        used.Add((int)index);
        var subr = subrs[(int)index];
        return Run(subr.Offset, subr.Length, depth + 1) ? Flow.End : Flow.Continue;
    }

    /// <summary>
    ///     Counts the stems the stack holds as declared, and clears the stack.
    /// </summary>
    private void DeclareStems()
    {
        // Each stem takes two numbers; an odd leading number is the glyph width
        _stems += _stack.Count / 2;
        _stack.Clear();
    }

    /// <summary>
    ///     Records the base and accent of the four-argument endchar, if the stack holds one.
    /// </summary>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the operand count is not 0, 1, 4, or 5, or the codes are not tracked integers.
    /// </exception>
    private void RecordComposition()
    {
        // endchar takes [width] and optionally adx ady bchar achar, so 0, 1, 4, or 5 operands; other counts are
        // malformed, and the caller embeds the font whole rather than subsetting a program it cannot trust
        if (_stack.Count is 0 or 1)
        {
            return;
        }

        if (_stack.Count is not (4 or 5))
        {
            throw Unsupported(string.Create(CultureInfo.InvariantCulture, $"A CFF endchar has {_stack.Count} operands; it takes 0, 1, 4, or 5."));
        }

        // Only the codes matter
        if (_stack[^2] is { } baseCode && _stack[^1] is { } accentCode)
        {
            Composition = ((int)baseCode, (int)accentCode);
            return;
        }

        throw Unsupported("A CFF accented glyph names its components with a computed value.");
    }

    /// <summary>
    ///     Pushes a value, checking the stack depth.
    /// </summary>
    /// <param name="value">The value, or null when it is not a tracked integer.</param>
    /// <exception cref="PdfFormatException">Thrown when the stack is too deep.</exception>
    private void Push(long? value)
    {
        if (_stack.Count >= MaxStackDepth)
        {
            throw Unsupported("A CFF charstring's operand stack is too deep.");
        }

        _stack.Add(value);
    }

    /// <summary>
    ///     Pops a value that must be a tracked integer.
    /// </summary>
    /// <returns>The value.</returns>
    /// <exception cref="PdfFormatException">Thrown when the stack is empty or the value is not a tracked integer.</exception>
    private long PopValue()
    {
        if (_stack.Count == 0)
        {
            throw Unsupported("A CFF charstring takes a value from an empty stack.");
        }

        var value = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        return value ?? throw Unsupported("A CFF charstring selects a subroutine with a computed value.");
    }

    /// <summary>
    ///     Pops two values and pushes the result of an operation, which is unknown when either value is.
    /// </summary>
    /// <param name="operation">The operation on the lower and upper value.</param>
    /// <exception cref="PdfFormatException">Thrown when the stack holds fewer than two values.</exception>
    private void PushBinary(Func<long, long, long> operation)
    {
        if (_stack.Count < 2)
        {
            throw Unsupported("A CFF charstring takes a value from an empty stack.");
        }

        var second = _stack[^1];
        var first = _stack[^2];
        _stack.RemoveRange(_stack.Count - 2, 2);
        Push(first is { } left && second is { } right ? operation(left, right) : null);
    }

    /// <summary>
    ///     Removes values from the top of the stack.
    /// </summary>
    /// <param name="count">The number of values.</param>
    /// <exception cref="PdfFormatException">Thrown when the stack holds fewer values.</exception>
    private void Discard(int count)
    {
        if (_stack.Count < count)
        {
            throw Unsupported("A CFF charstring takes a value from an empty stack.");
        }

        _stack.RemoveRange(_stack.Count - count, count);
    }

    /// <summary>
    ///     How code goes on after an operator.
    /// </summary>
    private enum Flow
    {
        /// <summary>The next operator runs.</summary>
        Continue,

        /// <summary>The subroutine returns to its caller.</summary>
        Return,

        /// <summary>The charstring ends.</summary>
        End,
    }
}
