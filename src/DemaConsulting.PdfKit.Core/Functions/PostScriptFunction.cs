namespace DemaConsulting.PdfKit;

/// <summary>
///     A function of type 4, a PostScript calculator (ISO 32000-2 §7.10.5): the inputs are pushed on an operand stack,
///     a program of arithmetic, relational, boolean, bitwise, conditional, and stack operators runs, and the top of the
///     stack is the outputs.
/// </summary>
/// <remarks>
///     <para>
///         The program is compiled once (<see cref="PostScriptCompiler"/>) and evaluated many times; an evaluation
///         allocates nothing: the operand stack is a fixed array of <see cref="MaxStackDepth"/> values on the stack of
///         the caller. The values are integers, reals, and booleans, as in the standard: <c>add</c>, <c>sub</c>,
///         <c>mul</c>, <c>abs</c>, and <c>neg</c> of two integers stay integers unless they overflow 32 bits, <c>div</c>
///         and the functions of analysis give reals, the inputs are reals, and a boolean can be left on the stack as
///         a result only to make the evaluation fail. The operators that want an integer (<c>idiv</c>, <c>mod</c>,
///         <c>bitshift</c>, <c>copy</c>, <c>index</c>, <c>roll</c>, and the bitwise logic) also take a real with no
///         fraction, as other viewers do, because producers write <c>2 mod</c> over a real input.
///     </para>
///     <para>
///         The evaluation is bounded: at most <see cref="MaxExecutedInstructions"/> instructions are run. Every defect
///         that only shows at run time (a stack underflow or overflow, an operand of the wrong type, a division by
///         zero, the square root or logarithm of a number outside their domain, a result that is NaN or infinite, an
///         <c>index</c>, <c>copy</c>, or <c>roll</c> out of range, fewer values on the stack than outputs) is a failure
///         of <see cref="PdfFunction.Evaluate"/>, which returns <see langword="false"/> without an exception. Immutable and
///         thread-safe.
///     </para>
/// </remarks>
internal sealed class PostScriptFunction : PdfFunction
{
    /// <summary>
    ///     The operand stack depth: the limit of the standard.
    /// </summary>
    internal const int MaxStackDepth = 100;

    /// <summary>
    ///     The most instructions one evaluation runs.
    /// </summary>
    internal const int MaxExecutedInstructions = 65536;

    /// <summary>
    ///     The compiled program.
    /// </summary>
    private readonly PostScriptInstruction[] _code;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PostScriptFunction"/> class.
    /// </summary>
    /// <param name="domain">The domain, one pair for each input.</param>
    /// <param name="range">The range, one pair for each output.</param>
    /// <param name="code">The compiled program.</param>
    internal PostScriptFunction(double[] domain, double[] range, PostScriptInstruction[] code)
        : base(4, domain, range, range.Length / 2, Math.Max(1, code.Length))
    {
        _code = code;
    }

    /// <summary>
    ///     Determines whether a number is within the range of a signed 32-bit integer, which is the range of the
    ///     integers of the calculator language.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns><see langword="true"/> from −2,147,483,648 to 2,147,483,647.</returns>
    internal static bool IsInt32(double value) => value >= int.MinValue && value <= int.MaxValue;

    /// <inheritdoc/>
    internal override PdfFunctionFailure EvaluateCore(ReadOnlySpan<double> input, Span<double> output)
    {
        // Push the inputs, run the program, and take the top of the stack as the outputs
        Span<PsValue> stack = stackalloc PsValue[MaxStackDepth];
        var machine = new Machine(stack);
        foreach (var value in input)
        {
            machine.Push(new PsValue(value, PsType.Real));
        }

        machine.Run(_code);
        if (machine.TakeOutputs(output))
        {
            return PdfFunctionFailure.None;
        }

        // Running out of instructions or stack is a limit; every other defect is in the program
        return machine.LimitReached ? PdfFunctionFailure.LimitExceeded : PdfFunctionFailure.Malformed;
    }

    /// <summary>
    ///     The kind of a value on the operand stack.
    /// </summary>
    private enum PsType : byte
    {
        /// <summary>An integer.</summary>
        Int,

        /// <summary>A real number.</summary>
        Real,

        /// <summary>A boolean, stored as 0 or 1.</summary>
        Bool,
    }

    /// <summary>
    ///     A value on the operand stack.
    /// </summary>
    /// <param name="Value">The number; 0 or 1 for a boolean.</param>
    /// <param name="Type">The kind.</param>
    private readonly record struct PsValue(double Value, PsType Type)
    {
        /// <summary>
        ///     Gets a value indicating whether the value is a number (an integer or a real).
        /// </summary>
        public bool IsNumber => Type != PsType.Bool;
    }

    /// <summary>
    ///     The operand stack and the interpreter of the instructions. A defect never throws: it sets
    ///     <see cref="Failed"/>, the run stops after the instruction, and the operations that follow a failed pop work
    ///     on harmless defaults.
    /// </summary>
    private ref struct Machine
    {
        /// <summary>
        ///     The operand stack.
        /// </summary>
        private readonly Span<PsValue> _stack;

        /// <summary>
        ///     The number of values on the stack.
        /// </summary>
        private int _count;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Machine"/> struct with an empty stack.
        /// </summary>
        /// <param name="stack">The storage of the stack; its length is the depth limit.</param>
        public Machine(Span<PsValue> stack)
        {
            _stack = stack;
            _count = 0;
            Failed = false;
            LimitReached = false;
        }

        /// <summary>
        ///     Gets a value indicating whether the program has failed.
        /// </summary>
        public bool Failed { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the failure was a limit: the instruction budget or the operand stack was
        ///     exhausted.
        /// </summary>
        public bool LimitReached { get; private set; }

        /// <summary>
        ///     Runs a program: instructions one after another, the jumps skipping forward.
        /// </summary>
        /// <param name="code">The compiled program.</param>
        public void Run(ReadOnlySpan<PostScriptInstruction> code)
        {
            var counter = 0;
            var budget = MaxExecutedInstructions;
            while (counter < code.Length && !Failed)
            {
                // Every instruction counts, jumps included, so that no program runs without bound
                if (--budget < 0)
                {
                    Failed = true;
                    LimitReached = true;
                    return;
                }

                var instruction = code[counter++];
                switch (instruction.Op)
                {
                    case PostScriptOp.PushInt:
                        Push(new PsValue(instruction.Value, PsType.Int));
                        break;
                    case PostScriptOp.PushReal:
                        Push(new PsValue(instruction.Value, PsType.Real));
                        break;
                    case PostScriptOp.PushTrue:
                        Push(new PsValue(1, PsType.Bool));
                        break;
                    case PostScriptOp.PushFalse:
                        Push(new PsValue(0, PsType.Bool));
                        break;
                    case PostScriptOp.JumpIfFalse:
                        counter += PopBool() ? 0 : instruction.Offset;
                        break;
                    case PostScriptOp.Jump:
                        counter += instruction.Offset;
                        break;
                    default:
                        Execute(instruction.Op);
                        break;
                }
            }
        }

        /// <summary>
        ///     Takes the outputs from the top of the stack.
        /// </summary>
        /// <param name="output">Receives the outputs: the bottom one of the top values first.</param>
        /// <returns><see langword="true"/> when the program did not fail and left a number for every output.</returns>
        public readonly bool TakeOutputs(Span<double> output)
        {
            if (Failed || _count < output.Length)
            {
                return false;
            }

            for (var index = 0; index < output.Length; index++)
            {
                var top = _stack[_count - output.Length + index];
                if (!top.IsNumber)
                {
                    return false;
                }

                output[index] = top.Value;
            }

            return true;
        }

        /// <summary>
        ///     Pushes a value; a stack that is full, and a number that is NaN or infinite, make the program fail.
        /// </summary>
        /// <param name="value">The value.</param>
        public void Push(PsValue value)
        {
            // The single place every numeric result goes through, so that no NaN or infinity travels on
            if (_count >= _stack.Length)
            {
                Failed = true;
                LimitReached = true;
                return;
            }

            if (value.IsNumber && !double.IsFinite(value.Value))
            {
                Failed = true;
                return;
            }

            _stack[_count++] = value;
        }

        /// <summary>
        ///     Runs one operator.
        /// </summary>
        /// <param name="op">The operator.</param>
        private void Execute(PostScriptOp op)
        {
            switch (op)
            {
                case PostScriptOp.Add:
                case PostScriptOp.Sub:
                case PostScriptOp.Mul:
                    Arithmetic(op);
                    break;
                case PostScriptOp.Div:
                    Divide();
                    break;
                case PostScriptOp.Idiv:
                case PostScriptOp.Mod:
                    IntegerDivide(op);
                    break;
                case PostScriptOp.Neg:
                case PostScriptOp.Abs:
                    NegateOrAbsolute(op);
                    break;
                case PostScriptOp.Ceiling:
                case PostScriptOp.Floor:
                case PostScriptOp.Round:
                case PostScriptOp.Truncate:
                    RoundNumber(op);
                    break;
                case PostScriptOp.Cvi:
                    ConvertToInteger();
                    break;
                case PostScriptOp.Cvr:
                    Push(new PsValue(PopNumber().Value, PsType.Real));
                    break;
                case PostScriptOp.Sqrt:
                case PostScriptOp.Ln:
                case PostScriptOp.Log:
                    SquareRootOrLogarithm(op);
                    break;
                case PostScriptOp.Sin:
                case PostScriptOp.Cos:
                    SineOrCosine(op);
                    break;
                case PostScriptOp.Atan:
                    ArcTangent();
                    break;
                case PostScriptOp.Exp:
                    Exponent();
                    break;
                case PostScriptOp.Eq:
                case PostScriptOp.Ne:
                    EqualOrNotEqual(op);
                    break;
                case PostScriptOp.Ge:
                case PostScriptOp.Gt:
                case PostScriptOp.Le:
                case PostScriptOp.Lt:
                    Compare(op);
                    break;
                case PostScriptOp.And:
                case PostScriptOp.Or:
                case PostScriptOp.Xor:
                    Logical(op);
                    break;
                case PostScriptOp.Not:
                    Not();
                    break;
                case PostScriptOp.Bitshift:
                    Bitshift();
                    break;
                default:
                    ExecuteStackOperator(op);
                    break;
            }
        }

        /// <summary>
        ///     Runs one of the stack operators (<c>copy dup exch index pop roll</c>).
        /// </summary>
        /// <param name="op">The operator.</param>
        private void ExecuteStackOperator(PostScriptOp op)
        {
            switch (op)
            {
                case PostScriptOp.Copy:
                    Copy();
                    break;
                case PostScriptOp.Dup:
                    Duplicate();
                    break;
                case PostScriptOp.Exch:
                    Exchange();
                    break;
                case PostScriptOp.Index:
                    Index();
                    break;
                case PostScriptOp.Pop:
                    Pop();
                    break;
                case PostScriptOp.Roll:
                    Roll();
                    break;
                default:
                    // A jump or push never reaches here; anything else is a corrupt program
                    Failed = true;
                    break;
            }
        }

        /// <summary>
        ///     Pops a value; an empty stack makes the program fail.
        /// </summary>
        /// <returns>The value; a zero real after a failure.</returns>
        private PsValue Pop()
        {
            if (_count <= 0)
            {
                Failed = true;
                return default;
            }

            return _stack[--_count];
        }

        /// <summary>
        ///     Pops a number (an integer or a real); a boolean makes the program fail.
        /// </summary>
        /// <returns>The number; a zero after a failure.</returns>
        private PsValue PopNumber()
        {
            var value = Pop();
            if (value.IsNumber)
            {
                return value;
            }

            Failed = true;
            return default;
        }

        /// <summary>
        ///     Pops an integer: an integer, or a real that has no fraction and fits 32 bits; anything else makes the
        ///     program fail.
        /// </summary>
        /// <returns>The integer; 0 after a failure.</returns>
        private int PopInteger()
        {
            if (TryGetInteger(Pop(), out var integer))
            {
                return integer;
            }

            Failed = true;
            return 0;
        }

        /// <summary>
        ///     Reads a value as an integer: an integer, or a real that has no fraction and fits 32 bits.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <param name="integer">The integer; 0 when the value is not one.</param>
        /// <returns><see langword="true"/> when the value is such a number.</returns>
        private static bool TryGetInteger(PsValue value, out int integer)
        {
            var isInteger = value.IsNumber && IsInt32(value.Value) && double.IsInteger(value.Value);
            integer = isInteger ? (int)value.Value : 0;
            return isInteger;
        }

        /// <summary>
        ///     Pushes the result of an integer operation: an integer when it fits 32 bits, a real otherwise (so a result
        ///     such as 2,147,483,648 never carries the integer type).
        /// </summary>
        /// <param name="result">The result.</param>
        private void PushInteger(double result) => Push(new PsValue(result, IsInt32(result) ? PsType.Int : PsType.Real));

        /// <summary>
        ///     Pops a boolean; anything else makes the program fail.
        /// </summary>
        /// <returns>The boolean; <see langword="false"/> after a failure.</returns>
        private bool PopBool()
        {
            var value = Pop();
            if (value.Type == PsType.Bool)
            {
                return !value.Value.Equals(0d);
            }

            Failed = true;
            return false;
        }

        /// <summary>
        ///     Pushes a boolean.
        /// </summary>
        /// <param name="value">The boolean.</param>
        private void PushBool(bool value) => Push(new PsValue(value ? 1 : 0, PsType.Bool));

        /// <summary>
        ///     <c>add</c>, <c>sub</c>, and <c>mul</c>: an integer when both operands are integers and the result fits 32
        ///     bits, a real otherwise.
        /// </summary>
        /// <param name="op">The operator.</param>
        private void Arithmetic(PostScriptOp op)
        {
            var b = PopNumber();
            var a = PopNumber();
            var result = op switch
            {
                PostScriptOp.Add => a.Value + b.Value,
                PostScriptOp.Sub => a.Value - b.Value,
                _ => a.Value * b.Value,
            };
            if (a.Type == PsType.Int && b.Type == PsType.Int)
            {
                PushInteger(result);
            }
            else
            {
                Push(new PsValue(result, PsType.Real));
            }
        }

        /// <summary>
        ///     <c>div</c>: a real quotient; a divisor of zero makes the program fail.
        /// </summary>
        private void Divide()
        {
            var b = PopNumber();
            var a = PopNumber();
            if (b.Value.Equals(0d))
            {
                Failed = true;
                return;
            }

            Push(new PsValue(a.Value / b.Value, PsType.Real));
        }

        /// <summary>
        ///     <c>idiv</c> and <c>mod</c>: the integer quotient truncated toward zero, and the remainder with the sign of
        ///     the dividend; a divisor of zero makes the program fail. The one quotient beyond 32 bits
        ///     (−2,147,483,648 <c>idiv</c> −1) becomes a real, as for <c>neg</c> and <c>abs</c>.
        /// </summary>
        /// <param name="op">The operator.</param>
        private void IntegerDivide(PostScriptOp op)
        {
            var b = PopInteger();
            var a = PopInteger();
            if (b == 0)
            {
                Failed = true;
                return;
            }

            PushInteger(op == PostScriptOp.Idiv ? (long)a / b : (long)a % b);
        }

        /// <summary>
        ///     <c>neg</c> and <c>abs</c>: the type of the operand is kept, except that an integer whose result is beyond
        ///     32 bits (the negation or absolute value of −2,147,483,648) becomes a real.
        /// </summary>
        /// <param name="op">The operator.</param>
        private void NegateOrAbsolute(PostScriptOp op)
        {
            var a = PopNumber();
            var result = op == PostScriptOp.Neg ? -a.Value : Math.Abs(a.Value);
            Push(new PsValue(result, a.Type == PsType.Int && !IsInt32(result) ? PsType.Real : a.Type));
        }

        /// <summary>
        ///     <c>ceiling</c>, <c>floor</c>, <c>round</c>, and <c>truncate</c>: the type of the operand is kept.
        /// </summary>
        /// <remarks>
        ///     <c>round</c> gives the integer nearest to the operand, and the greater of two when it is halfway (so −2.5
        ///     gives −2 and 2.5 gives 3), which is <c>floor(x + 0.5)</c>.
        /// </remarks>
        /// <param name="op">The operator.</param>
        private void RoundNumber(PostScriptOp op)
        {
            var a = PopNumber();
            var result = op switch
            {
                PostScriptOp.Ceiling => Math.Ceiling(a.Value),
                PostScriptOp.Floor => Math.Floor(a.Value),
                PostScriptOp.Round => Math.Floor(a.Value + 0.5),
                _ => Math.Truncate(a.Value),
            };
            Push(new PsValue(result, a.Type));
        }

        /// <summary>
        ///     <c>cvi</c>: the integer part of a number; a number beyond 32 bits makes the program fail.
        /// </summary>
        private void ConvertToInteger()
        {
            var truncated = Math.Truncate(PopNumber().Value);
            if (!IsInt32(truncated))
            {
                Failed = true;
                return;
            }

            Push(new PsValue(truncated, PsType.Int));
        }

        /// <summary>
        ///     <c>sqrt</c>, <c>ln</c>, and <c>log</c>: a real; a negative operand of <c>sqrt</c> and a non-positive operand
        ///     of the logarithms make the program fail.
        /// </summary>
        /// <param name="op">The operator.</param>
        private void SquareRootOrLogarithm(PostScriptOp op)
        {
            var a = PopNumber().Value;
            if (op == PostScriptOp.Sqrt ? a < 0 : a <= 0)
            {
                Failed = true;
                return;
            }

            var result = op switch
            {
                PostScriptOp.Sqrt => Math.Sqrt(a),
                PostScriptOp.Ln => Math.Log(a),
                _ => Math.Log10(a),
            };
            Push(new PsValue(result, PsType.Real));
        }

        /// <summary>
        ///     <c>sin</c> and <c>cos</c> of an angle in degrees.
        /// </summary>
        /// <param name="op">The operator.</param>
        private void SineOrCosine(PostScriptOp op)
        {
            var radians = PopNumber().Value * Math.PI / 180.0;
            Push(new PsValue(op == PostScriptOp.Sin ? Math.Sin(radians) : Math.Cos(radians), PsType.Real));
        }

        /// <summary>
        ///     <c>atan</c>: the angle in degrees, from 0 to 360, whose tangent is the numerator over the denominator; both
        ///     being zero makes the program fail.
        /// </summary>
        private void ArcTangent()
        {
            var denominator = PopNumber().Value;
            var numerator = PopNumber().Value;
            if (numerator.Equals(0d) && denominator.Equals(0d))
            {
                Failed = true;
                return;
            }

            var degrees = Math.Atan2(numerator, denominator) * 180.0 / Math.PI;
            Push(new PsValue(degrees < 0 ? degrees + 360.0 : degrees, PsType.Real));
        }

        /// <summary>
        ///     <c>exp</c>: the base raised to the exponent, a real; a result that is not a number makes the program fail
        ///     (through <see cref="Push"/>).
        /// </summary>
        private void Exponent()
        {
            var exponent = PopNumber().Value;
            var @base = PopNumber().Value;
            Push(new PsValue(Math.Pow(@base, exponent), PsType.Real));
        }

        /// <summary>
        ///     <c>eq</c> and <c>ne</c>: numbers are equal when their values are, booleans when they are the same; a
        ///     number and a boolean are never equal.
        /// </summary>
        /// <param name="op">The operator.</param>
        private void EqualOrNotEqual(PostScriptOp op)
        {
            var b = Pop();
            var a = Pop();
            var equal = a.IsNumber == b.IsNumber && a.Value.CompareTo(b.Value) == 0;
            PushBool((op == PostScriptOp.Eq) == equal);
        }

        /// <summary>
        ///     <c>ge</c>, <c>gt</c>, <c>le</c>, and <c>lt</c> of two numbers.
        /// </summary>
        /// <param name="op">The operator.</param>
        private void Compare(PostScriptOp op)
        {
            var b = PopNumber().Value;
            var a = PopNumber().Value;
            PushBool(op switch
            {
                PostScriptOp.Ge => a >= b,
                PostScriptOp.Gt => a > b,
                PostScriptOp.Le => a <= b,
                _ => a < b,
            });
        }

        /// <summary>
        ///     <c>and</c>, <c>or</c>, and <c>xor</c>: logical for two booleans, bitwise for two integers (a real without a
        ///     fraction that fits 32 bits counts as one, as every function input is a real), a failure for anything
        ///     else.
        /// </summary>
        /// <param name="op">The operator.</param>
        private void Logical(PostScriptOp op)
        {
            var b = Pop();
            var a = Pop();
            if (a.Type == PsType.Bool && b.Type == PsType.Bool)
            {
                var (x, y) = (!a.Value.Equals(0d), !b.Value.Equals(0d));
                PushBool(op switch { PostScriptOp.And => x && y, PostScriptOp.Or => x || y, _ => x ^ y });
            }
            else if (TryGetInteger(a, out var x) && TryGetInteger(b, out var y))
            {
                Push(new PsValue(op switch { PostScriptOp.And => x & y, PostScriptOp.Or => x | y, _ => x ^ y }, PsType.Int));
            }
            else
            {
                Failed = true;
            }
        }

        /// <summary>
        ///     <c>not</c>: logical for a boolean, the bitwise complement for an integer (or a real without a fraction that
        ///     fits 32 bits), a failure for any other real.
        /// </summary>
        private void Not()
        {
            var a = Pop();
            if (a.Type == PsType.Bool)
            {
                PushBool(a.Value.Equals(0d));
            }
            else if (TryGetInteger(a, out var integer))
            {
                Push(new PsValue(~integer, PsType.Int));
            }
            else
            {
                Failed = true;
            }
        }

        /// <summary>
        ///     <c>bitshift</c>: the bits of an integer shifted left by a positive count and right by a negative one, zero
        ///     bits coming in; a count of 32 or more either way gives 0.
        /// </summary>
        private void Bitshift()
        {
            var shift = PopInteger();
            var value = (uint)PopInteger();
            var result = shift switch
            {
                >= 32 or <= -32 => 0u,
                >= 0 => value << shift,
                _ => value >> -shift,
            };
            Push(new PsValue((int)result, PsType.Int));
        }

        /// <summary>
        ///     <c>copy</c>: duplicates the top <c>n</c> values; a count that is negative, larger than the stack, or
        ///     would overflow it makes the program fail.
        /// </summary>
        private void Copy()
        {
            var count = PopInteger();
            if (Failed)
            {
                return;
            }

            if (count < 0 || count > _count || _count + count > _stack.Length)
            {
                Failed = true;
                return;
            }

            _stack.Slice(_count - count, count).CopyTo(_stack[_count..]);
            _count += count;
        }

        /// <summary>
        ///     <c>dup</c>: duplicates the top value.
        /// </summary>
        private void Duplicate()
        {
            var a = Pop();
            Push(a);
            Push(a);
        }

        /// <summary>
        ///     <c>exch</c>: swaps the top two values.
        /// </summary>
        private void Exchange()
        {
            var b = Pop();
            var a = Pop();
            Push(b);
            Push(a);
        }

        /// <summary>
        ///     <c>index</c>: pushes a copy of the value <c>n</c> places below the top (0 is the top); a count outside the
        ///     stack makes the program fail.
        /// </summary>
        private void Index()
        {
            var depth = PopInteger();
            if (Failed)
            {
                return;
            }

            if (depth < 0 || depth >= _count)
            {
                Failed = true;
                return;
            }

            Push(_stack[_count - 1 - depth]);
        }

        /// <summary>
        ///     <c>roll</c>: rotates the top <c>n</c> values by <c>j</c> places toward the top (a negative <c>j</c> rolls
        ///     the other way); a count that is negative or larger than the stack makes the program fail.
        /// </summary>
        private void Roll()
        {
            var places = PopInteger();
            var count = PopInteger();
            if (Failed)
            {
                return;
            }

            if (count < 0 || count > _count)
            {
                Failed = true;
                return;
            }

            if (count > 1)
            {
                // Rotate by three reversals: all, then the first part, then the rest
                var shift = ((places % count) + count) % count;
                var group = _stack.Slice(_count - count, count);
                group.Reverse();
                group[..shift].Reverse();
                group[shift..].Reverse();
            }
        }
    }
}
