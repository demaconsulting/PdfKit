namespace DemaConsulting.PdfKit;

/// <summary>
///     The operations of a compiled PostScript calculator program (ISO 32000-2 §7.10.5): the operators of the
///     standard, the constants, and the two jumps that the <c>if</c> and <c>ifelse</c> blocks are compiled to.
/// </summary>
internal enum PostScriptOp : byte
{
    /// <summary>Pushes an integer constant.</summary>
    PushInt,

    /// <summary>Pushes a real constant.</summary>
    PushReal,

    /// <summary>Pushes <c>true</c>.</summary>
    PushTrue,

    /// <summary>Pushes <c>false</c>.</summary>
    PushFalse,

    /// <summary>Pops a boolean and skips the following instructions when it is false.</summary>
    JumpIfFalse,

    /// <summary>Skips the following instructions.</summary>
    Jump,

    /// <summary>The <c>abs</c> operator.</summary>
    Abs,

    /// <summary>The <c>add</c> operator.</summary>
    Add,

    /// <summary>The <c>atan</c> operator.</summary>
    Atan,

    /// <summary>The <c>ceiling</c> operator.</summary>
    Ceiling,

    /// <summary>The <c>cos</c> operator.</summary>
    Cos,

    /// <summary>The <c>cvi</c> operator.</summary>
    Cvi,

    /// <summary>The <c>cvr</c> operator.</summary>
    Cvr,

    /// <summary>The <c>div</c> operator.</summary>
    Div,

    /// <summary>The <c>exp</c> operator.</summary>
    Exp,

    /// <summary>The <c>floor</c> operator.</summary>
    Floor,

    /// <summary>The <c>idiv</c> operator.</summary>
    Idiv,

    /// <summary>The <c>ln</c> operator.</summary>
    Ln,

    /// <summary>The <c>log</c> operator.</summary>
    Log,

    /// <summary>The <c>mod</c> operator.</summary>
    Mod,

    /// <summary>The <c>mul</c> operator.</summary>
    Mul,

    /// <summary>The <c>neg</c> operator.</summary>
    Neg,

    /// <summary>The <c>round</c> operator.</summary>
    Round,

    /// <summary>The <c>sin</c> operator.</summary>
    Sin,

    /// <summary>The <c>sqrt</c> operator.</summary>
    Sqrt,

    /// <summary>The <c>sub</c> operator.</summary>
    Sub,

    /// <summary>The <c>truncate</c> operator.</summary>
    Truncate,

    /// <summary>The <c>and</c> operator.</summary>
    And,

    /// <summary>The <c>bitshift</c> operator.</summary>
    Bitshift,

    /// <summary>The <c>eq</c> operator.</summary>
    Eq,

    /// <summary>The <c>ge</c> operator.</summary>
    Ge,

    /// <summary>The <c>gt</c> operator.</summary>
    Gt,

    /// <summary>The <c>le</c> operator.</summary>
    Le,

    /// <summary>The <c>lt</c> operator.</summary>
    Lt,

    /// <summary>The <c>ne</c> operator.</summary>
    Ne,

    /// <summary>The <c>not</c> operator.</summary>
    Not,

    /// <summary>The <c>or</c> operator.</summary>
    Or,

    /// <summary>The <c>xor</c> operator.</summary>
    Xor,

    /// <summary>The <c>copy</c> operator.</summary>
    Copy,

    /// <summary>The <c>dup</c> operator.</summary>
    Dup,

    /// <summary>The <c>exch</c> operator.</summary>
    Exch,

    /// <summary>The <c>index</c> operator.</summary>
    Index,

    /// <summary>The <c>pop</c> operator.</summary>
    Pop,

    /// <summary>The <c>roll</c> operator.</summary>
    Roll,
}

/// <summary>
///     One compiled instruction of a PostScript calculator program: an operation with its constant or jump distance.
/// </summary>
/// <param name="Op">The operation.</param>
/// <param name="Value">The constant of a push; 0 for other operations.</param>
/// <param name="Offset">The number of instructions a jump skips; 0 for other operations.</param>
internal readonly record struct PostScriptInstruction(PostScriptOp Op, double Value = 0, int Offset = 0);
