using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The scan mode of the content parser: a lean, streaming reader for callers that look for a few operators and the
///     names they use, and need nothing else (the device color scan of <see cref="PdfAChecker"/>).
/// </summary>
/// <remarks>
///     <para>
///         <see cref="TryReadScan"/> reads the same syntax as <see cref="ReadOperations"/> with the same lexical rules
///         (the common tokens are recognized in place, and every defect and rare token goes through the shared
///         <see cref="Lexer"/> and its recovery, so malformed content is reported and skipped identically), but it builds
///         no operands and no operation objects, keeps nothing, and reports only the operators that matter, with the
///         name they use. It counts operands and remembers their kinds, so that the rules of the operand
///         signatures (<c>rg</c> takes three numbers, <c>Do</c> a name, and so on) are applied as the interpreter
///         applies them: an operation whose operands do not match is reported as <see cref="ScanOperator.Other"/>.
///         Arrays and dictionaries are skipped token by token, keeping only whether a <c>TJ</c> array holds a
///         non-empty string.
///     </para>
///     <para>
///         Every value is charged to the value budget as in the other mode (an estimate of the units of the values
///         read, not refunded, because nothing is retained here), so the budget still bounds the work. The scan mode and
///         <see cref="ReadOperations"/> exclude each other for one parser. Not thread-safe.
///     </para>
/// </remarks>
public sealed partial class PdfContentParser
{
    /// <summary>
    ///     The longest name operand the scan mode reports, the limit of the interpreter for the name of a resource.
    /// </summary>
    private const int MaxScanNameLength = 255;

    /// <summary>
    ///     The most numbers a color operator takes before a pattern name (<c>scn</c>, <c>SCN</c>), as in the
    ///     operand rules of the interpreter.
    /// </summary>
    private const int MaxScanColorComponents = 32;

    /// <summary>
    ///     The kind of an operand that is not one of the kinds below (<c>true</c>, <c>false</c>, <c>null</c>).
    /// </summary>
    private const uint OperandOther = 0;

    /// <summary>
    ///     The kind of a number operand.
    /// </summary>
    private const uint OperandNumber = 1;

    /// <summary>
    ///     The kind of a name operand.
    /// </summary>
    private const uint OperandName = 2;

    /// <summary>
    ///     The kind of a string operand that has at least one byte.
    /// </summary>
    private const uint OperandString = 3;

    /// <summary>
    ///     The kind of an empty string operand.
    /// </summary>
    private const uint OperandEmptyString = 4;

    /// <summary>
    ///     The kind of an array operand that holds a non-empty string.
    /// </summary>
    private const uint OperandTextArray = 5;

    /// <summary>
    ///     The kind of an array operand that holds no non-empty string.
    /// </summary>
    private const uint OperandArray = 6;

    /// <summary>
    ///     The kind of a dictionary operand.
    /// </summary>
    private const uint OperandDictionary = 7;

    /// <summary>
    ///     The class of whitespace bytes in <see cref="ByteClasses"/>.
    /// </summary>
    private const byte WhitespaceClass = 1;

    /// <summary>
    ///     The class of delimiter bytes in <see cref="ByteClasses"/>.
    /// </summary>
    private const byte DelimiterClass = 2;

    /// <summary>
    ///     The most digits a number may have to be read in place; a longer one may overflow a real and goes through the
    ///     lexer, which reports that.
    /// </summary>
    private const int MaxScanDigits = 300;

    /// <summary>
    ///     The class of every byte: whitespace, delimiter, or regular (0), built from the lexer's definitions.
    /// </summary>
    private static readonly byte[] ByteClasses = BuildByteClasses();

    /// <summary>
    ///     A value indicating whether the scan mode has been entered.
    /// </summary>
    private bool _scanStarted;

    /// <summary>
    ///     The offset where the scan reads next.
    /// </summary>
    private int _scanPosition;

    /// <summary>
    ///     The number of operands since the last operator, at most <see cref="PdfContentOperation.MaxOperands"/>.
    /// </summary>
    private int _scanCount;

    /// <summary>
    ///     The number of numbers at the end of the operands.
    /// </summary>
    private int _scanRun;

    /// <summary>
    ///     The number of numbers just before the latest name operand.
    /// </summary>
    private int _scanRunBeforeName;

    /// <summary>
    ///     The kinds of the latest operands, four bits each, the newest in the lowest bits.
    /// </summary>
    private uint _scanKinds;

    /// <summary>
    ///     The offset of the latest name operand, or -1.
    /// </summary>
    private int _scanNameOffset = -1;

    /// <summary>
    ///     The latest name operand once it is built, or null.
    /// </summary>
    private PdfName? _scanName;

    /// <summary>
    ///     The number of operands after the latest name operand.
    /// </summary>
    private int _scanSinceName;

    /// <summary>
    ///     The offset of the first operand since the last operator, for issues.
    /// </summary>
    private int _scanFirstOffset;

    /// <summary>
    ///     The budget units of the operands since the last operator, charged with the operator and dropped with the
    ///     operands.
    /// </summary>
    private long _scanPending;

    /// <summary>
    ///     The operators the scan mode tells apart.
    /// </summary>
    internal enum ScanOperator
    {
        /// <summary>Any other operator, or one of these with operands that do not match its signature.</summary>
        Other,

        /// <summary><c>rg</c> or <c>RG</c> with three numbers.</summary>
        FlatRgb,

        /// <summary><c>k</c> or <c>K</c> with four numbers.</summary>
        FlatCmyk,

        /// <summary><c>cs</c> or <c>CS</c> with a name, which <see cref="ScanOperation.Name"/> holds.</summary>
        ColorSpace,

        /// <summary><c>scn</c> or <c>SCN</c> with numbers and a final name (a pattern), which <see cref="ScanOperation.Name"/> holds.</summary>
        PatternColor,

        /// <summary><c>sh</c> with a name, which <see cref="ScanOperation.Name"/> holds.</summary>
        Shading,

        /// <summary><c>Do</c> with a name, which <see cref="ScanOperation.Name"/> holds.</summary>
        XObject,

        /// <summary>An inline image; <see cref="ScanOperation.Image"/> holds its expanded parameters.</summary>
        InlineImage,

        /// <summary><c>Tf</c> with a name and a size; <see cref="ScanOperation.Name"/> holds the name.</summary>
        SelectFont,

        /// <summary><c>q</c>.</summary>
        Save,

        /// <summary><c>Q</c>.</summary>
        Restore,

        /// <summary><c>Tj</c>, <c>TJ</c>, <c>'</c>, or <c>"</c> with operands that match and show at least one byte.</summary>
        ShowText,
    }

    /// <summary>
    ///     One operation of the scan mode.
    /// </summary>
    /// <param name="Operator">What the operation is.</param>
    /// <param name="Name">The name operand the operator uses, or null.</param>
    /// <param name="Image">The expanded parameters of an inline image, or null.</param>
    internal readonly record struct ScanOperation(ScanOperator Operator, PdfName? Name = null, PdfDictionary? Image = null);

    /// <summary>
    ///     What one step of the scan produced.
    /// </summary>
    private enum ScanStep
    {
        /// <summary>Nothing yet; read on.</summary>
        Continue,

        /// <summary>An operation is ready.</summary>
        Operation,

        /// <summary>The content has ended.</summary>
        End,
    }

    /// <summary>
    ///     The operators the scan reads from their bytes; some of them become the same <see cref="ScanOperator"/>.
    /// </summary>
    private enum RawOperator
    {
        /// <summary>Any operator that is not told apart.</summary>
        Other,

        /// <summary><c>rg</c> and <c>RG</c>.</summary>
        Rgb,

        /// <summary><c>k</c> and <c>K</c>.</summary>
        Cmyk,

        /// <summary><c>cs</c> and <c>CS</c>.</summary>
        ColorSpace,

        /// <summary><c>scn</c> and <c>SCN</c>.</summary>
        PatternColor,

        /// <summary><c>sh</c>.</summary>
        Shading,

        /// <summary><c>Do</c>.</summary>
        XObject,

        /// <summary><c>BI</c>.</summary>
        InlineImage,

        /// <summary><c>Tf</c>.</summary>
        SelectFont,

        /// <summary><c>q</c>.</summary>
        Save,

        /// <summary><c>Q</c>.</summary>
        Restore,

        /// <summary><c>Tj</c> and <c>'</c>, which take a string.</summary>
        ShowString,

        /// <summary><c>TJ</c>, which takes an array.</summary>
        ShowArray,

        /// <summary><c>"</c>, which takes two numbers and a string.</summary>
        ShowQuoted,
    }

    /// <summary>
    ///     Reads up to the next operation of interest and reports it, or the end of the content.
    /// </summary>
    /// <remarks>
    ///     Every operator is one operation (the caller counts it), but only the operators of
    ///     <see cref="ScanOperator"/> are told apart; the others come back as <see cref="ScanOperator.Other"/>. Defects
    ///     are recorded in <see cref="Issues"/> and skipped as <see cref="ReadOperations"/> does.
    /// </remarks>
    /// <param name="operation">Receives the operation.</param>
    /// <returns><see langword="true"/> when an operation was read; <see langword="false"/> at the end of the content.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the operations were requested with <see cref="ReadOperations"/>.</exception>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    internal bool TryReadScan(out ScanOperation operation)
    {
        // The two modes exclude each other, because both consume the content
        if (!_scanStarted)
        {
            if (_requested)
            {
                throw new InvalidOperationException("The operations of a parser can be read only once; create a new parser.");
            }

            _requested = true;
            _enumerated = true;
            _scanStarted = true;
        }

        var data = _content.Span;
        var position = _scanPosition;
        while (true)
        {
            // Skip white space and comments; the end of the content ends the scan
            if (!SkipBlanks(data, ref position))
            {
                DropScanOperands(PdfContentIssueKind.OperandsWithoutOperator, "at the end of the content");
                _scanPosition = data.Length;
                operation = default;
                return false;
            }

            var step = ScanStep.Continue;
            operation = default;
            switch (data[position])
            {
                case (byte)'/':
                    position = ScanName(data, position);
                    break;

                case (byte)'(':
                    step = ScanLiteralString(data, ref position, out operation);
                    break;

                case (byte)'[':
                case (byte)'<' when position + 1 < data.Length && data[position + 1] == (byte)'<':
                    step = ScanContainer(data, ref position, out operation);
                    break;

                case (byte)'<':
                    step = ScanHexString(data, ref position, out operation);
                    break;

                case (byte)'+' or (byte)'-' or (byte)'.' or (>= (byte)'0' and <= (byte)'9'):
                    step = ScanNumber(data, ref position, out operation);
                    break;

                case (byte)']' or (byte)'>' or (byte)')' or (byte)'{' or (byte)'}':
                    // Stray closers and braces are rare: the lexer reports and handles them
                    step = ScanWithLexer(ref position, out operation);
                    break;

                default:
                    step = ScanKeyword(data, ref position, out operation);
                    break;
            }

            if (step == ScanStep.Operation)
            {
                _scanPosition = position;
                return true;
            }

            if (step == ScanStep.End)
            {
                _scanPosition = data.Length;
                operation = default;
                return false;
            }
        }
    }

    /// <summary>
    ///     Builds the table of byte classes from the lexer's definitions.
    /// </summary>
    /// <returns>The class of every byte value.</returns>
    private static byte[] BuildByteClasses()
    {
        var classes = new byte[256];
        for (var value = 0; value < classes.Length; value++)
        {
            if (Lexer.IsWhitespace((byte)value))
            {
                classes[value] = WhitespaceClass;
            }
            else if (Lexer.IsDelimiter((byte)value))
            {
                classes[value] = DelimiterClass;
            }
        }

        return classes;
    }

    /// <summary>
    ///     Skips white space and comments.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="position">The position; moved to the next byte that is neither.</param>
    /// <returns><see langword="true"/> when a byte remains; <see langword="false"/> at the end of the content.</returns>
    private static bool SkipBlanks(ReadOnlySpan<byte> data, ref int position)
    {
        var index = position;
        while (index < data.Length)
        {
            var value = data[index];
            if (ByteClasses[value] == WhitespaceClass)
            {
                index++;
            }
            else if (value == (byte)'%')
            {
                // A comment runs to the end of the line, as the lexer reads it
                var end = data[index..].IndexOfAny((byte)'\r', (byte)'\n');
                index = end < 0 ? data.Length : index + end;
            }
            else
            {
                position = index;
                return true;
            }
        }

        position = index;
        return false;
    }

    /// <summary>
    ///     Finds the end of a run of regular bytes.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="start">The offset of the first byte of the run.</param>
    /// <returns>The offset just after the run.</returns>
    private static int EndOfRegularRun(ReadOnlySpan<byte> data, int start)
    {
        var end = start;
        while (end < data.Length && ByteClasses[data[end]] == 0)
        {
            end++;
        }

        return end;
    }

    /// <summary>
    ///     Reads a name operand in place; it is built only when an operator uses it.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="position">The offset of the slash.</param>
    /// <returns>The offset after the name.</returns>
    private int ScanName(ReadOnlySpan<byte> data, int position)
    {
        var end = EndOfRegularRun(data, position + 1);
        _scanPending += 3 + ((end - position - 1) / 8);
        AddScanOperand(OperandName, position);
        _scanNameOffset = position;
        _scanName = null;
        _scanSinceName = 0;
        return end;
    }

    /// <summary>
    ///     Reads a number operand in place.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="position">The offset of the number; moved after it.</param>
    /// <param name="operation">Receives the operation when the lexer produced an operator.</param>
    /// <returns>What the step produced.</returns>
    private ScanStep ScanNumber(ReadOnlySpan<byte> data, ref int position, out ScanOperation operation)
    {
        // The number is a run of signs, digits, and at most one decimal point, as the lexer reads it; what follows is
        // the next token. Only a very long run (which could overflow a real) is left to the lexer.
        var index = position;
        while (index < data.Length && data[index] is (byte)'+' or (byte)'-')
        {
            index++;
        }

        var digitsStart = index;
        var seenPoint = false;
        for (; index < data.Length; index++)
        {
            var value = data[index];
            if (value is >= (byte)'0' and <= (byte)'9')
            {
                continue;
            }

            if (value == (byte)'.' && !seenPoint)
            {
                seenPoint = true;
                continue;
            }

            break;
        }

        if (index - digitsStart > MaxScanDigits)
        {
            return ScanWithLexer(ref position, out operation);
        }

        operation = default;
        _scanPending++;
        AddScanOperand(OperandNumber, position);
        position = index;
        return ScanStep.Continue;
    }

    /// <summary>
    ///     Reads a literal string operand in place.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="position">The offset of the opening parenthesis; moved after the string.</param>
    /// <param name="operation">Receives the operation when the lexer produced an operator.</param>
    /// <returns>What the step produced.</returns>
    private ScanStep ScanLiteralString(ReadOnlySpan<byte> data, ref int position, out ScanOperation operation)
    {
        var end = SkipLiteralString(data, position, out var isEmpty);
        if (end < 0)
        {
            // Unterminated: the lexer reports it and ends the content
            return ScanWithLexer(ref position, out operation);
        }

        operation = default;
        _scanPending += 2 + ((end - position) / 32);
        AddScanOperand(isEmpty ? OperandEmptyString : OperandString, position);
        position = end;
        return ScanStep.Continue;
    }

    /// <summary>
    ///     Reads a hexadecimal string operand in place.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="position">The offset of the opening angle bracket; moved after the string.</param>
    /// <param name="operation">Receives the operation when the lexer produced an operator.</param>
    /// <returns>What the step produced.</returns>
    private ScanStep ScanHexString(ReadOnlySpan<byte> data, ref int position, out ScanOperation operation)
    {
        var end = SkipHexString(data, position, out var isEmpty);
        if (end < 0)
        {
            // A character that is not a hexadecimal digit, or no end: the lexer reports it
            return ScanWithLexer(ref position, out operation);
        }

        operation = default;
        _scanPending += 2 + ((end - position) / 64);
        AddScanOperand(isEmpty ? OperandEmptyString : OperandString, position);
        position = end;
        return ScanStep.Continue;
    }

    /// <summary>
    ///     Reads a keyword: an operand keyword (<c>true</c>, <c>false</c>, <c>null</c>) or an operator.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="position">The offset of the keyword; moved after it.</param>
    /// <param name="operation">Receives the operation when the keyword is an operator.</param>
    /// <returns>What the step produced.</returns>
    private ScanStep ScanKeyword(ReadOnlySpan<byte> data, ref int position, out ScanOperation operation)
    {
        var start = position;
        var end = EndOfRegularRun(data, start);
        var text = data[start..end];
        if (text.Length > PdfContentOperation.MaxOperatorLength)
        {
            // Binary garbage, not an operator: the lexer limits the text and the parser's rule drops it with its operands
            return ScanWithLexer(ref position, out operation);
        }

        position = end;
        if (IsOperandKeyword(text))
        {
            operation = default;
            _scanPending++;
            AddScanOperand(OperandOther, start);
            return ScanStep.Continue;
        }

        return FinishScanOperator(Classify(text), start, ref position, out operation);
    }

    /// <summary>
    ///     Reads one token with the lexer and handles it as the other mode does: for every defect and rare token.
    /// </summary>
    /// <param name="position">The offset of the token; moved after it.</param>
    /// <param name="operation">Receives the operation when the token is an operator.</param>
    /// <returns>What the step produced.</returns>
    private ScanStep ScanWithLexer(ref int position, out ScanOperation operation)
    {
        operation = default;
        _lexer.Position = position;

        // A malformed token has been reported and skipped; read on
        if (!TryNextToken(out var token))
        {
            position = _lexer.Position;
            return ScanStep.Continue;
        }

        position = _lexer.Position;
        switch (token.Kind)
        {
            case TokenKind.EndOfInput:
                DropScanOperands(PdfContentIssueKind.OperandsWithoutOperator, "at the end of the content");
                return ScanStep.End;

            case TokenKind.ArrayEnd:
            case TokenKind.DictionaryEnd:
                Report(
                    PdfContentIssueKind.UnexpectedToken,
                    $"Unexpected '{(token.Kind == TokenKind.ArrayEnd ? "]" : ">>")}' outside an array or dictionary; it is skipped.",
                    token.Offset,
                    -1);
                return ScanStep.Continue;

            case TokenKind.Keyword when !IsOperandKeyword(token):
                return ScanOperatorToken(token, ref position, out operation);

            case TokenKind.Keyword:
                _scanPending++;
                AddScanOperand(OperandOther, token.Offset);
                return ScanStep.Continue;

            case TokenKind.ArrayStart:
            case TokenKind.DictionaryStart:
                // Only a container that is not attempted reaches here, which has no operand
                return ScanStep.Continue;

            default:
                _scanPending += ObjectParser.CostOf(token);
                AddScanOperand(
                    token.Kind switch
                    {
                        TokenKind.Integer or TokenKind.Real => OperandNumber,
                        TokenKind.Name => OperandName,
                        _ => token.Bytes!.Length > 0 ? OperandString : OperandEmptyString,
                    },
                    token.Offset);
                if (token.Kind == TokenKind.Name)
                {
                    _scanNameOffset = token.Offset;
                    _scanName = PdfName.FromBytes(token.Bytes!);
                    _scanSinceName = 0;
                }

                return ScanStep.Continue;
        }
    }

    /// <summary>
    ///     Handles an operator the lexer read: one that is too long, a brace, or any other.
    /// </summary>
    /// <param name="token">The operator token.</param>
    /// <param name="position">The offset after the token.</param>
    /// <param name="operation">Receives the operation.</param>
    /// <returns>What the step produced.</returns>
    private ScanStep ScanOperatorToken(Token token, ref int position, out ScanOperation operation)
    {
        var text = token.Text!;

        // A run of regular bytes this long is binary garbage, not an operator
        if (text.Length > PdfContentOperation.MaxOperatorLength)
        {
            operation = default;
            Report(
                PdfContentIssueKind.OperatorTooLong,
                $"An operator of {_lexer.Position - token.Offset} bytes is longer than {PdfContentOperation.MaxOperatorLength} bytes; it is skipped with its operands.",
                token.Offset,
                -1);
            DropScanOperands(null, null);
            return ScanStep.Continue;
        }

        Span<byte> bytes = stackalloc byte[PdfContentOperation.MaxOperatorLength];
        for (var index = 0; index < text.Length; index++)
        {
            bytes[index] = (byte)text[index];
        }

        return FinishScanOperator(Classify(bytes[..text.Length]), token.Offset, ref position, out operation);
    }

    /// <summary>
    ///     Finishes an operator: charges it, applies the operand rules, and builds its operation.
    /// </summary>
    /// <param name="raw">The operator.</param>
    /// <param name="offset">The offset of the operator.</param>
    /// <param name="position">The offset after the operator; moved after an inline image.</param>
    /// <param name="operation">Receives the operation.</param>
    /// <returns>What the step produced.</returns>
    private ScanStep FinishScanOperator(RawOperator raw, int offset, ref int position, out ScanOperation operation)
    {
        // An inline image takes no operands and has its own syntax
        if (raw == RawOperator.InlineImage)
        {
            DropScanOperands(PdfContentIssueKind.OperandsWithoutOperator, "before an inline image");
            _lexer.Position = position;
            if (!TryReadInlineImage(offset, out var parameters, out var end))
            {
                // Dropped: parsing resumes at the operator that ended the parameters
                position = _lexer.Position;
                operation = default;
                return ScanStep.Continue;
            }

            _budget.Charge(OperationCost + 2 + ((end.DataEnd - end.DataStart) / 32), offset);
            _lexer.Position = end.Resume;
            position = end.Resume;
            _operationCount++;
            operation = new ScanOperation(ScanOperator.InlineImage, null, PdfContentOperation.ExpandInlineImageParameters(parameters));
            return ScanStep.Operation;
        }

        // Any other operator takes the pending operands
        _budget.Charge(_scanPending + OperationCost, offset);
        operation = BuildScanOperation(raw);
        ResetScanOperands();
        _operationCount++;
        return ScanStep.Operation;
    }

    /// <summary>
    ///     Applies the operand rules of the interpreter to an operator and builds its operation.
    /// </summary>
    /// <param name="raw">The operator.</param>
    /// <returns>The operation; <see cref="ScanOperator.Other"/> when the operands do not match the signature.</returns>
    private ScanOperation BuildScanOperation(RawOperator raw)
    {
        var last = _scanKinds & 0xF;
        switch (raw)
        {
            case RawOperator.Rgb:
                return _scanCount >= 3 && (_scanKinds & 0xFFF) == 0x111 ? new ScanOperation(ScanOperator.FlatRgb) : default;

            case RawOperator.Cmyk:
                return _scanCount >= 4 && (_scanKinds & 0xFFFF) == 0x1111 ? new ScanOperation(ScanOperator.FlatCmyk) : default;

            case RawOperator.ColorSpace:
                return NameOperation(ScanOperator.ColorSpace, last == OperandName && _scanSinceName == 0);

            case RawOperator.Shading:
                return NameOperation(ScanOperator.Shading, last == OperandName && _scanSinceName == 0);

            case RawOperator.XObject:
                return NameOperation(ScanOperator.XObject, last == OperandName && _scanSinceName == 0);

            case RawOperator.PatternColor:
                // A pattern name ends the operands; the numbers before it (up to 32) must all be numbers
                return NameOperation(
                    ScanOperator.PatternColor,
                    last == OperandName && _scanSinceName == 0 && _scanRunBeforeName >= Math.Min(_scanCount - 1, MaxScanColorComponents));

            case RawOperator.SelectFont:
                return NameOperation(ScanOperator.SelectFont, _scanCount >= 2 && (_scanKinds & 0xFF) == 0x21 && _scanSinceName == 1);

            case RawOperator.Save:
                return new ScanOperation(ScanOperator.Save);

            case RawOperator.Restore:
                return new ScanOperation(ScanOperator.Restore);

            case RawOperator.ShowString:
                return last == OperandString ? new ScanOperation(ScanOperator.ShowText) : default;

            case RawOperator.ShowArray:
                return last == OperandTextArray ? new ScanOperation(ScanOperator.ShowText) : default;

            case RawOperator.ShowQuoted:
                return _scanCount >= 3 && (_scanKinds & 0xFFF) == 0x113 ? new ScanOperation(ScanOperator.ShowText) : default;

            default:
                return default;
        }
    }

    /// <summary>
    ///     Builds an operation that uses the latest name operand when the operands match.
    /// </summary>
    /// <param name="kind">The operator.</param>
    /// <param name="matches">Whether the operands match the signature.</param>
    /// <returns>The operation; <see cref="ScanOperator.Other"/> when they do not, or the name is too long.</returns>
    private ScanOperation NameOperation(ScanOperator kind, bool matches)
    {
        if (!matches || GetScanName() is not { } name)
        {
            return default;
        }

        return new ScanOperation(kind, name);
    }

    /// <summary>
    ///     Gets the latest name operand, building it on the first use.
    /// </summary>
    /// <returns>The name; null when there is none, or it is longer than 255 characters (the operation is skipped).</returns>
    private PdfName? GetScanName()
    {
        if (_scanName is null)
        {
            if (_scanNameOffset < 0)
            {
                return null;
            }

            // The name is a run of regular bytes, which the lexer reads without a defect
            _lexer.Position = _scanNameOffset;
            _scanName = PdfName.FromBytes(_lexer.NextToken().Bytes!);
        }

        return _scanName.Value.Length > MaxScanNameLength ? null : _scanName;
    }

    /// <summary>
    ///     Adds an operand to the pending operands.
    /// </summary>
    /// <param name="kind">The kind of the operand.</param>
    /// <param name="offset">The offset of the operand.</param>
    private void AddScanOperand(uint kind, int offset)
    {
        if (_scanCount == 0)
        {
            _scanFirstOffset = offset;
        }

        _scanKinds = (_scanKinds << 4) | kind;
        if (_scanCount < PdfContentOperation.MaxOperands)
        {
            _scanCount++;
        }

        _scanSinceName++;
        if (kind == OperandNumber)
        {
            _scanRun++;
        }
        else
        {
            // A name ends the run that a pattern color checks
            _scanRunBeforeName = _scanRun;
            _scanRun = 0;
        }
    }

    /// <summary>
    ///     Forgets the pending operands after an operator took them.
    /// </summary>
    private void ResetScanOperands()
    {
        _scanCount = 0;
        _scanRun = 0;
        _scanRunBeforeName = 0;
        _scanKinds = 0;
        _scanNameOffset = -1;
        _scanName = null;
        _scanSinceName = 0;
        _scanPending = 0;
    }

    /// <summary>
    ///     Drops the pending operands, reporting them when there are any; their budget units are not charged.
    /// </summary>
    /// <param name="kind">The kind of issue to report, or <see langword="null"/> when the caller has reported already.</param>
    /// <param name="where">Where the operands were found, for the message.</param>
    private void DropScanOperands(PdfContentIssueKind? kind, string? where)
    {
        if (_scanCount > 0 && kind is { } issueKind)
        {
            Report(
                issueKind,
                $"{_scanCount} operand(s) {where} have no operator; they are dropped.",
                _scanFirstOffset,
                -1);
        }

        ResetScanOperands();
    }

    /// <summary>
    ///     Reads an array or a dictionary operand: skipped token by token when it is simple, else read by the object
    ///     parser as the other mode does.
    /// </summary>
    /// <remarks>
    ///     A simple container holds only numbers, names, strings, <c>true</c>, <c>false</c>, <c>null</c>, and simple
    ///     containers, with names as the keys of a dictionary (every container of real content). Anything else (a
    ///     reference, an operator, a stray delimiter, a key that is not a name, nesting beyond 64 levels, a defect of
    ///     the lexer) goes through <see cref="TryReadValue"/>, so that damaged content is judged, reported, and recovered
    ///     from exactly as the other mode does it.
    /// </remarks>
    /// <param name="data">The content.</param>
    /// <param name="position">The offset of the opening delimiter; moved after the container.</param>
    /// <param name="operation">Receives the operation; none is produced by a container.</param>
    /// <returns>What the step produced.</returns>
    private ScanStep ScanContainer(ReadOnlySpan<byte> data, ref int position, out ScanOperation operation)
    {
        operation = default;
        var start = position;
        var isArray = data[start] == (byte)'[';
        if (_malformedContainers < MaxMalformedContainers && TrySkipSimpleContainer(data, start, out var end, out var holdsText, out var units))
        {
            _scanPending += units;
            var kind = OperandDictionary;
            if (isArray)
            {
                kind = holdsText ? OperandTextArray : OperandArray;
            }

            AddScanOperand(kind, start);
            position = end;
            return ScanStep.Continue;
        }

        // Not simple: the object parser reads it, or recovers from its defect by reading its contents as plain tokens
        _lexer.Position = start;
        var token = _lexer.NextToken();
        if (TryReadValue(token, out var value, out _))
        {
            AddScanOperand(value is PdfArray array ? ArrayKind(array) : OperandDictionary, start);
        }

        position = _lexer.Position;
        return ScanStep.Continue;
    }

    /// <summary>
    ///     Gets the kind of an array operand: whether it holds a string that is not empty.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <returns><see cref="OperandTextArray"/> or <see cref="OperandArray"/>.</returns>
    private static uint ArrayKind(PdfArray array) =>
        array.Any(item => item is PdfString { Bytes.Length: > 0 }) ? OperandTextArray : OperandArray;

    /// <summary>
    ///     Skips an array or dictionary of the simple kind (see <see cref="ScanContainer"/>).
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="start">The offset of the opening delimiter.</param>
    /// <param name="end">Receives the offset after the container.</param>
    /// <param name="holdsText">Receives whether an array holds a non-empty string directly (not in a nested container).</param>
    /// <param name="units">Receives the budget units of the values in the container.</param>
    /// <returns><see langword="true"/> when the container is simple and was skipped; <see langword="false"/> when it is not (nothing is skipped).</returns>
    private static bool TrySkipSimpleContainer(ReadOnlySpan<byte> data, int start, out int end, out bool holdsText, out long units)
    {
        // Bit n of each mask describes the container at depth n + 1: whether it is a dictionary, and whether it has read a
        // key and waits for the value
        var dictionaries = 0UL;
        var waiting = 0UL;
        var depth = 0;
        var position = start;
        holdsText = false;
        units = 0;
        end = start;
        while (SkipBlanks(data, ref position))
        {
            var value = data[position];
            var top = depth == 0 ? 0UL : 1UL << (depth - 1);
            var inDictionary = (dictionaries & top) != 0;
            var expectsKey = inDictionary && (waiting & top) == 0;
            if (value == (byte)'/')
            {
                // A name is a key, or a value
                units += 3;
                position = EndOfRegularRun(data, position + 1);
                waiting = expectsKey ? waiting | top : waiting & ~top;
                continue;
            }

            if (expectsKey && value != (byte)'>')
            {
                // The key of a dictionary has to be a name
                return false;
            }

            switch (value)
            {
                case (byte)'[':
                case (byte)'<' when position + 1 < data.Length && data[position + 1] == (byte)'<':
                    // A container is a value of its parent, which then needs no more for this key
                    if (++depth > ObjectParser.MaxNestingDepth)
                    {
                        return false;
                    }

                    waiting &= ~top;
                    var opensDictionary = value == (byte)'<';
                    var opened = 1UL << (depth - 1);
                    dictionaries = opensDictionary ? dictionaries | opened : dictionaries & ~opened;
                    waiting &= ~opened;
                    units++;
                    position += opensDictionary ? 2 : 1;
                    break;

                case (byte)']':
                    if (depth == 0 || inDictionary)
                    {
                        return false;
                    }

                    position++;
                    if (--depth == 0)
                    {
                        end = position;
                        return true;
                    }

                    break;

                case (byte)'>':
                    // The end of a dictionary, also after a key that has no value
                    if (!inDictionary || position + 1 >= data.Length || data[position + 1] != (byte)'>')
                    {
                        return false;
                    }

                    position += 2;
                    if (--depth == 0)
                    {
                        end = position;
                        return true;
                    }

                    break;

                case (byte)'(':
                case (byte)'<':
                    var stringEnd = value == (byte)'(' ? SkipLiteralString(data, position, out var isEmpty) : SkipHexString(data, position, out isEmpty);
                    if (stringEnd < 0)
                    {
                        return false;
                    }

                    // Only a string of the array itself shows text (the interpreter ignores other values of a TJ array)
                    holdsText |= !isEmpty && depth == 1 && !inDictionary;
                    units += 2 + ((stringEnd - position) / 32);
                    position = stringEnd;
                    waiting &= ~top;
                    break;

                case (byte)')' or (byte)'{' or (byte)'}':
                    return false;

                default:
                    // A number, or the keyword true, false, or null; any other keyword (a reference's R, an operator) is not simple
                    var tokenEnd = EndOfRegularRun(data, position);
                    if (!IsSimpleNumberOrKeyword(data[position..tokenEnd], data[position]))
                    {
                        return false;
                    }

                    units++;
                    position = value is (byte)'+' or (byte)'-' or (byte)'.' or (>= (byte)'0' and <= (byte)'9') ? EndOfNumber(data, position) : tokenEnd;
                    waiting &= ~top;
                    break;
            }
        }

        // The content ends inside the container
        return false;
    }

    /// <summary>
    ///     Determines whether a run of regular bytes that starts a token is a number the scan reads in place or the keyword
    ///     <c>true</c>, <c>false</c>, or <c>null</c>.
    /// </summary>
    /// <param name="run">The run of regular bytes.</param>
    /// <param name="first">The first byte.</param>
    /// <returns><see langword="true"/> for a number of at most 300 digits and the three keywords.</returns>
    private static bool IsSimpleNumberOrKeyword(ReadOnlySpan<byte> run, byte first)
    {
        if (first is (byte)'+' or (byte)'-' or (byte)'.' or (>= (byte)'0' and <= (byte)'9'))
        {
            return run.Length <= MaxScanDigits;
        }

        return IsOperandKeyword(run);
    }

    /// <summary>
    ///     Finds the end of a number token as the lexer reads it: signs, digits, and at most one decimal point.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="start">The offset of the number.</param>
    /// <returns>The offset after the number.</returns>
    private static int EndOfNumber(ReadOnlySpan<byte> data, int start)
    {
        var index = start;
        while (index < data.Length && data[index] is (byte)'+' or (byte)'-')
        {
            index++;
        }

        var seenPoint = false;
        for (; index < data.Length; index++)
        {
            var value = data[index];
            if (value is >= (byte)'0' and <= (byte)'9')
            {
                continue;
            }

            if (value == (byte)'.' && !seenPoint)
            {
                seenPoint = true;
                continue;
            }

            break;
        }

        return index;
    }

    /// <summary>
    ///     Skips a literal string.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="start">The offset of the opening parenthesis.</param>
    /// <param name="isEmpty">Receives whether the string decodes to no bytes.</param>
    /// <returns>The offset after the closing parenthesis; -1 when the content ends first.</returns>
    private static int SkipLiteralString(ReadOnlySpan<byte> data, int start, out bool isEmpty)
    {
        // Balanced parentheses need no escape; a backslash escapes the next byte, and a backslash before an end of
        // line continues the string and adds no byte, so a string is empty when nothing but continuations is in it
        isEmpty = true;
        var depth = 1;
        var index = start + 1;
        while (index < data.Length)
        {
            var relative = data[index..].IndexOfAny((byte)'(', (byte)')', (byte)'\\');
            if (relative < 0)
            {
                return -1;
            }

            if (relative > 0)
            {
                isEmpty = false;
            }

            index += relative;
            switch (data[index])
            {
                case (byte)'(':
                    depth++;
                    isEmpty = false;
                    index++;
                    break;

                case (byte)')':
                    if (--depth == 0)
                    {
                        return index + 1;
                    }

                    isEmpty = false;
                    index++;
                    break;

                default:
                    index++;
                    if (index >= data.Length)
                    {
                        return -1;
                    }

                    if (data[index] == (byte)'\r')
                    {
                        index += index + 1 < data.Length && data[index + 1] == (byte)'\n' ? 2 : 1;
                    }
                    else if (data[index] == (byte)'\n')
                    {
                        index++;
                    }
                    else
                    {
                        isEmpty = false;
                        index++;
                    }

                    break;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Skips a hexadecimal string.
    /// </summary>
    /// <param name="data">The content.</param>
    /// <param name="start">The offset of the opening angle bracket.</param>
    /// <param name="isEmpty">Receives whether the string holds no digit.</param>
    /// <returns>The offset after the closing angle bracket; -1 for a character that is not a digit or white space, or when the content ends first.</returns>
    private static int SkipHexString(ReadOnlySpan<byte> data, int start, out bool isEmpty)
    {
        isEmpty = true;
        for (var index = start + 1; index < data.Length; index++)
        {
            var value = data[index];
            if (value == (byte)'>')
            {
                return index + 1;
            }

            if (ByteClasses[value] == WhitespaceClass)
            {
                continue;
            }

            if (value is not ((>= (byte)'0' and <= (byte)'9') or (>= (byte)'a' and <= (byte)'f') or (>= (byte)'A' and <= (byte)'F')))
            {
                return -1;
            }

            isEmpty = false;
        }

        return -1;
    }

    /// <summary>
    ///     Determines whether bytes are one of the operand keywords <c>true</c>, <c>false</c>, and <c>null</c>.
    /// </summary>
    /// <param name="text">The keyword.</param>
    /// <returns><see langword="true"/> for an operand keyword.</returns>
    private static bool IsOperandKeyword(ReadOnlySpan<byte> text) =>
        text.SequenceEqual("true"u8) || text.SequenceEqual("false"u8) || text.SequenceEqual("null"u8);

    /// <summary>
    ///     Tells the operators of interest from their bytes.
    /// </summary>
    /// <param name="text">The operator.</param>
    /// <returns>The operator; <see cref="RawOperator.Other"/> for any other.</returns>
    private static RawOperator Classify(ReadOnlySpan<byte> text)
    {
        switch (text.Length)
        {
            case 1:
                return text[0] switch
                {
                    (byte)'q' => RawOperator.Save,
                    (byte)'Q' => RawOperator.Restore,
                    (byte)'k' or (byte)'K' => RawOperator.Cmyk,
                    (byte)'\'' => RawOperator.ShowString,
                    (byte)'"' => RawOperator.ShowQuoted,
                    _ => RawOperator.Other,
                };

            case 2:
                return ((text[0] << 8) | text[1]) switch
                {
                    ('r' << 8) | 'g' or ('R' << 8) | 'G' => RawOperator.Rgb,
                    ('c' << 8) | 's' or ('C' << 8) | 'S' => RawOperator.ColorSpace,
                    ('s' << 8) | 'h' => RawOperator.Shading,
                    ('D' << 8) | 'o' => RawOperator.XObject,
                    ('T' << 8) | 'f' => RawOperator.SelectFont,
                    ('T' << 8) | 'j' => RawOperator.ShowString,
                    ('T' << 8) | 'J' => RawOperator.ShowArray,
                    ('B' << 8) | 'I' => RawOperator.InlineImage,
                    _ => RawOperator.Other,
                };

            case 3:
                return text.SequenceEqual("scn"u8) || text.SequenceEqual("SCN"u8) ? RawOperator.PatternColor : RawOperator.Other;

            default:
                return RawOperator.Other;
        }
    }
}
