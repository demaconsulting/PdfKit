### PostScriptFunction

![Functions Structure](FunctionsView.svg)

#### Purpose

The `PostScriptFunction` unit implements the PostScript calculator function (type 4, ISO 32000-2 §7.10.5): the inputs
are pushed on an operand stack, a program in a loop-free subset of PostScript runs, and the top of the stack is the
outputs. Producers write calculator functions for tint transforms that no table describes, so every operator of the
standard must give its result; and because the program comes from untrusted content and may run for every pixel,
compiling is separate from running, and every dimension of both is bounded.

Source files: `src/DemaConsulting.PdfKit.Core/Functions/PostScriptFunction.cs`, `PostScriptCompiler.cs`, and
`PostScriptInstruction.cs`.

#### Data Model

- `PostScriptOp` (internal enum): the constants (`PushInt`, `PushReal`, `PushTrue`, `PushFalse`), the two forward jumps
  (`JumpIfFalse`, `Jump`), and one entry per operator of the standard.
- `PostScriptInstruction` (record struct): an operation, a constant, and a jump distance.
- `PostScriptCompiler` (internal static): the operator name table and a private `Parser` over the program bytes. Limits:
  `MaxSourceBytes` (256 KiB), `MaxInstructions` (8,192), and `MaxNesting` (16 blocks deep).
- `PostScriptFunction` (internal sealed, derives `PdfFunction`): the compiled instructions, with the private `Machine`
  ref struct (the operand stack as a span of 100 values, the count, and the `Failed` and `LimitReached` flags) and the
  private value type
  `PsValue` (a number or a boolean, tagged integer, real, or boolean). Limits: `MaxStackDepth` (100) and
  `MaxExecutedInstructions` (65,536).

#### Key Methods

**PostScriptCompiler.Compile(source, out failure)**: compiles a program once; `failure` says why a program was not
compiled: `LimitExceeded` for a source over 256 KiB, a block nested beyond 16, or more than 8,192 instructions;
`Unsupported` for a word that starts with a letter and is not an operator; `Malformed` for any other defect.

- *Algorithm*: Skip white space and `%` comments; require `{`; read tokens up to the matching `}`. A block (`{`) is
  parsed recursively and kept pending; `if` takes one pending block and emits `JumpIfFalse (length)` then the block;
  `ifelse` takes two and emits `JumpIfFalse (length + 1)`, the first block, `Jump (length of the second)`, and the
  second block; any other token with a block pending is an error. A token is `true`, `false`, an operator of the table,
  or a number (an integer when it has no point or exponent and fits 32 bits, −2,147,483,648 to 2,147,483,647, else a
  real; non-finite numbers are
  rejected). Nothing but white space and comments may follow the closing brace.
- *Postconditions*: The instruction array, or null for any defect or limit (the parser reports with `FormatException`
  internally; compiling is the only place an exception is used, once per function).
- *Notes*: Every jump goes forward, so no program can loop.

**PostScriptFunction.EvaluateCore(input, output)**: runs the program.

- *Algorithm*: Push the clipped inputs as reals; run the instructions with a budget of 65,536 (every instruction counts,
  jumps included); then take the top `n` stack values, lowest first, as the outputs. Each operator pops its operands
  with type checks and pushes its result through a single `Push` that rejects an overflow of the 100-value stack and a
  NaN or infinite number.
- *Operators*: `add sub mul` keep integers when both operands are integers and the result fits 32 bits (else reals);
  `div` gives a real; `idiv mod bitshift copy index roll` and the bitwise `and or xor not` take integers (a real without
  a fraction that fits 32 bits is accepted, as other viewers do and as every function input is a real; a boolean never
  is); `idiv` and `mod` give an integer when the result fits 32 bits, else a real (the one case is −2,147,483,648 `idiv`
  −1), as `add sub mul` do; `neg abs ceiling floor round truncate` keep the type (`neg` and `abs` of −2,147,483,648 give
  a real, as the result is beyond 32 bits), `round` being `floor(x + 0.5)`; `cvi` truncates and fails beyond 32 bits,
  `cvr` converts; `bitshift` wraps to 32 bits; the counts of `copy`, `index`, and `roll` are 32-bit integers checked
  against the stack; `sqrt ln log exp sin cos atan` give reals (angles in degrees, `atan` from 0 to 360);
  `eq ne ge gt le lt` give booleans (a number never equals a boolean); `and or xor not` work on two booleans (logical)
  or two integers (bitwise); `if` and `ifelse` are the compiled jumps; `copy dup exch index pop roll` arrange the stack
  (`roll` is three reversals).
- *Postconditions*: Returns `None` when the program ran and left a number for every output, `LimitExceeded` when the
  budget or the operand stack was exhausted, and `Malformed` for any other failure or a boolean or too few values among
  the outputs (the caller clears the outputs). Values below the top `n` are ignored (a program may leave extra operands,
  as other viewers accept).

#### Error Handling

Compilation reports a malformed or oversized program by returning null (so the function is not loaded). Evaluation never
throws: the `Machine` sets `Failed` for a stack underflow or overflow, an operand of the wrong type, a division by zero,
the square root of a negative number or the logarithm of a non-positive one, `atan` of (0, 0), a result that is not
finite, a `cvi` beyond 32 bits, a count or index out of range, and an exhausted budget, and `EvaluateCore` returns
`Malformed` (`LimitExceeded` for an exhausted budget or a full operand stack). The budget cannot be reached by a program
that compiles (at most 8,192 forward-only instructions); it guards the interpreter against a corrupt instruction array.

#### Dependencies

- **PdfFunction** — the base class (domain, range, clipping) and the loader that constructs the function (in the same
  subsystem).

#### Callers

- **PdfFunction** (`FunctionLoader`) — creates the function for `/FunctionType 4`.

#### Provenance

Ported from the PostScript calculator of the CanvasNet reader (same owner, MIT): the instruction set, the jump encoding,
and the operator semantics; adapted by removing the exceptions at run time (the `Machine` flag), splitting the compiler,
accepting integral reals for the integer operators, and bounding the parser's block count.
