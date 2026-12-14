using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Compiles the program of a PostScript calculator function (ISO 32000-2 §7.10.5) once into a flat array of
///     instructions that an evaluation then runs many times.
/// </summary>
/// <remarks>
///     <para>
///         The language of the standard is a loop-free subset of PostScript: numbers, the operators of the standard,
///         <c>true</c> and <c>false</c>, and blocks in braces that only <c>if</c> and <c>ifelse</c> use. The compiler
///         turns <c>{A} if</c> into <c>JumpIfFalse (skip A) A</c> and <c>{A} {B} ifelse</c> into
///         <c>JumpIfFalse (skip A and the jump) A Jump (skip B) B</c>, so that no evaluation ever builds a procedure
///         object, and no program can loop: every jump goes forward.
///     </para>
///     <para>
///         The compiler is bounded, so that a hostile program cannot take unbounded time or memory: the source is at most
///         <see cref="MaxSourceBytes"/>, the program at most <see cref="MaxInstructions"/> instructions, and blocks nest at
///         most <see cref="MaxNesting"/> deep. Comments (<c>%</c> to the end of the line) and white space are skipped.
///         Anything the language does not have (a name that is no operator, a procedure that is not used by
///         <c>if</c> or <c>ifelse</c>, text after the closing brace, radix numbers, strings, and so on) makes the
///         program malformed. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class PostScriptCompiler
{
    /// <summary>
    ///     The largest size in bytes of a program.
    /// </summary>
    internal const int MaxSourceBytes = 256 * 1024;

    /// <summary>
    ///     The most instructions of a compiled program.
    /// </summary>
    internal const int MaxInstructions = 8192;

    /// <summary>
    ///     The deepest nesting of blocks in braces.
    /// </summary>
    internal const int MaxNesting = 16;

    /// <summary>
    ///     The operator names and their operations; <c>if</c>, <c>ifelse</c>, <c>true</c>, and <c>false</c> are not here
    ///     because the compiler treats them itself.
    /// </summary>
    private static readonly Dictionary<string, PostScriptOp> Operators = new(StringComparer.Ordinal)
    {
        ["abs"] = PostScriptOp.Abs,
        ["add"] = PostScriptOp.Add,
        ["atan"] = PostScriptOp.Atan,
        ["ceiling"] = PostScriptOp.Ceiling,
        ["cos"] = PostScriptOp.Cos,
        ["cvi"] = PostScriptOp.Cvi,
        ["cvr"] = PostScriptOp.Cvr,
        ["div"] = PostScriptOp.Div,
        ["exp"] = PostScriptOp.Exp,
        ["floor"] = PostScriptOp.Floor,
        ["idiv"] = PostScriptOp.Idiv,
        ["ln"] = PostScriptOp.Ln,
        ["log"] = PostScriptOp.Log,
        ["mod"] = PostScriptOp.Mod,
        ["mul"] = PostScriptOp.Mul,
        ["neg"] = PostScriptOp.Neg,
        ["round"] = PostScriptOp.Round,
        ["sin"] = PostScriptOp.Sin,
        ["sqrt"] = PostScriptOp.Sqrt,
        ["sub"] = PostScriptOp.Sub,
        ["truncate"] = PostScriptOp.Truncate,
        ["and"] = PostScriptOp.And,
        ["bitshift"] = PostScriptOp.Bitshift,
        ["eq"] = PostScriptOp.Eq,
        ["ge"] = PostScriptOp.Ge,
        ["gt"] = PostScriptOp.Gt,
        ["le"] = PostScriptOp.Le,
        ["lt"] = PostScriptOp.Lt,
        ["ne"] = PostScriptOp.Ne,
        ["not"] = PostScriptOp.Not,
        ["or"] = PostScriptOp.Or,
        ["xor"] = PostScriptOp.Xor,
        ["copy"] = PostScriptOp.Copy,
        ["dup"] = PostScriptOp.Dup,
        ["exch"] = PostScriptOp.Exch,
        ["index"] = PostScriptOp.Index,
        ["pop"] = PostScriptOp.Pop,
        ["roll"] = PostScriptOp.Roll,
    };

    /// <summary>
    ///     Compiles a program.
    /// </summary>
    /// <param name="source">The decoded stream data: a program in braces.</param>
    /// <param name="failure">
    ///     Receives <see cref="PdfFunctionFailure.None"/> on success; otherwise <see cref="PdfFunctionFailure.LimitExceeded"/> for a
    ///     source, nesting, or instruction count beyond a limit, <see cref="PdfFunctionFailure.Unsupported"/> for a token that is not
    ///     part of the language, and <see cref="PdfFunctionFailure.Malformed"/> for any other defect.
    /// </param>
    /// <returns>The instructions; null when the program is malformed or exceeds a limit.</returns>
    public static PostScriptInstruction[]? Compile(byte[] source, out PdfFunctionFailure failure)
    {
        failure = PdfFunctionFailure.None;
        if (source.Length > MaxSourceBytes)
        {
            failure = PdfFunctionFailure.LimitExceeded;
            return null;
        }

        try
        {
            return new Parser(source).ParseProgram();
        }
        catch (FormatException exception)
        {
            // Every defect of a program is reported as a FormatException by the parser; some say what kind
            failure = exception is ProgramException program ? program.Failure : PdfFunctionFailure.Malformed;
            return null;
        }
    }

    /// <summary>
    ///     A defect of a program that is not plain damage: a limit, or a token the language does not have.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <param name="failure">The kind of failure.</param>
    private sealed class ProgramException(string message, PdfFunctionFailure failure) : FormatException(message)
    {
        /// <summary>
        ///     Gets the kind of failure.
        /// </summary>
        public PdfFunctionFailure Failure { get; } = failure;
    }

    /// <summary>
    ///     Reads the text of a program into instructions.
    /// </summary>
    /// <param name="source">The program text.</param>
    private sealed class Parser(byte[] source)
    {
        /// <summary>
        ///     The position of the next byte to read.
        /// </summary>
        private int _position;

        /// <summary>
        ///     Parses the whole program: one block in braces and nothing after it.
        /// </summary>
        /// <returns>The instructions.</returns>
        /// <exception cref="FormatException">Thrown when the program is malformed or exceeds a limit.</exception>
        public PostScriptInstruction[] ParseProgram()
        {
            SkipTrivia();
            if (_position >= source.Length || source[_position] != (byte)'{')
            {
                throw new FormatException("A PostScript calculator program starts with '{'.");
            }

            _position++;
            var code = ParseBlock(1);
            SkipTrivia();
            if (_position < source.Length)
            {
                throw new FormatException("A PostScript calculator program ends with its closing '}'.");
            }

            return [.. code];
        }

        /// <summary>
        ///     Parses the tokens of a block up to its closing brace.
        /// </summary>
        /// <param name="depth">The nesting depth of the block; 1 for the program.</param>
        /// <returns>The instructions of the block.</returns>
        /// <exception cref="FormatException">Thrown when the block is malformed or exceeds a limit.</exception>
        private List<PostScriptInstruction> ParseBlock(int depth)
        {
            if (depth > MaxNesting)
            {
                throw new ProgramException("A PostScript calculator program nests blocks too deeply.", PdfFunctionFailure.LimitExceeded);
            }

            // The instructions so far, and the blocks waiting for their if or ifelse
            var code = new List<PostScriptInstruction>();
            var pending = new List<List<PostScriptInstruction>>();
            while (true)
            {
                SkipTrivia();
                if (_position >= source.Length)
                {
                    throw new FormatException("A PostScript calculator program lacks its closing '}'.");
                }

                var current = source[_position];
                if (current == (byte)'}')
                {
                    _position++;
                    return pending.Count == 0 ? code : throw new FormatException("A block must be followed by 'if' or 'ifelse'.");
                }

                if (current == (byte)'{')
                {
                    _position++;
                    pending.Add(pending.Count < 2 ? ParseBlock(depth + 1) : throw new FormatException("Too many blocks before 'if' or 'ifelse'."));
                }
                else
                {
                    AppendToken(ReadToken(), code, pending);
                }

                if (code.Count > MaxInstructions)
                {
                    throw new ProgramException("A PostScript calculator program has too many instructions.", PdfFunctionFailure.LimitExceeded);
                }
            }
        }

        /// <summary>
        ///     Adds a token to a block: <c>if</c> and <c>ifelse</c> consume the pending blocks, anything else must have
        ///     no block waiting.
        /// </summary>
        /// <param name="token">The token.</param>
        /// <param name="code">The instructions of the block so far.</param>
        /// <param name="pending">The blocks waiting for their <c>if</c> or <c>ifelse</c>; emptied by those.</param>
        /// <exception cref="FormatException">Thrown when the token does not fit.</exception>
        private static void AppendToken(string token, List<PostScriptInstruction> code, List<List<PostScriptInstruction>> pending)
        {
            switch (token)
            {
                case "if" when pending.Count == 1:
                    code.Add(new PostScriptInstruction(PostScriptOp.JumpIfFalse, Offset: pending[0].Count));
                    code.AddRange(pending[0]);
                    pending.Clear();
                    break;

                case "ifelse" when pending.Count == 2:
                    code.Add(new PostScriptInstruction(PostScriptOp.JumpIfFalse, Offset: pending[0].Count + 1));
                    code.AddRange(pending[0]);
                    code.Add(new PostScriptInstruction(PostScriptOp.Jump, Offset: pending[1].Count));
                    code.AddRange(pending[1]);
                    pending.Clear();
                    break;

                case "if" or "ifelse":
                    throw new FormatException($"'{token}' has the wrong number of blocks before it.");

                default:
                    if (pending.Count > 0)
                    {
                        throw new FormatException("A block must be followed by 'if' or 'ifelse'.");
                    }

                    code.Add(ParseToken(token));
                    break;
            }
        }

        /// <summary>
        ///     Turns a token that is not <c>if</c> or <c>ifelse</c> into an instruction.
        /// </summary>
        /// <param name="token">The token: <c>true</c>, <c>false</c>, an operator, or a number.</param>
        /// <returns>The instruction.</returns>
        /// <exception cref="FormatException">Thrown when the token is none of these.</exception>
        private static PostScriptInstruction ParseToken(string token)
        {
            if (token == "true")
            {
                return new PostScriptInstruction(PostScriptOp.PushTrue);
            }

            if (token == "false")
            {
                return new PostScriptInstruction(PostScriptOp.PushFalse);
            }

            if (Operators.TryGetValue(token, out var op))
            {
                return new PostScriptInstruction(op);
            }

            // A number: an integer when it has no point or exponent and fits 32 bits, else a real
            if (token.Length > 0 &&
                (char.IsAsciiDigit(token[0]) || token[0] is '+' or '-' or '.') &&
                double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
                double.IsFinite(number))
            {
                var isInteger = token.AsSpan().IndexOfAny(".eE") < 0 && PostScriptFunction.IsInt32(number);
                return new PostScriptInstruction(isInteger ? PostScriptOp.PushInt : PostScriptOp.PushReal, number);
            }

            // A word that is not an operator is a feature the language has not (a viewer might); anything else is damage
            var kind = token.Length > 0 && char.IsAsciiLetter(token[0]) ? PdfFunctionFailure.Unsupported : PdfFunctionFailure.Malformed;
            throw new ProgramException($"'{token}' is not part of the PostScript calculator language.", kind);
        }

        /// <summary>
        ///     Reads a token: the bytes up to white space, a brace, or a comment.
        /// </summary>
        /// <returns>The token as text.</returns>
        private string ReadToken()
        {
            var start = _position;
            while (_position < source.Length && !IsSpace(source[_position]) && source[_position] is not ((byte)'{' or (byte)'}' or (byte)'%'))
            {
                _position++;
            }

            return Encoding.ASCII.GetString(source, start, _position - start);
        }

        /// <summary>
        ///     Skips white space and comments.
        /// </summary>
        private void SkipTrivia()
        {
            while (_position < source.Length)
            {
                if (IsSpace(source[_position]))
                {
                    _position++;
                }
                else if (source[_position] == (byte)'%')
                {
                    while (_position < source.Length && source[_position] is not ((byte)'\n' or (byte)'\r'))
                    {
                        _position++;
                    }
                }
                else
                {
                    return;
                }
            }
        }

        /// <summary>
        ///     Determines whether a byte is PostScript white space.
        /// </summary>
        /// <param name="value">The byte.</param>
        /// <returns><see langword="true"/> for a space, tab, line feed, carriage return, form feed, or null.</returns>
        private static bool IsSpace(byte value) => value is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or (byte)'\f' or 0;
    }
}
