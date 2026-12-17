### ArgumentReader

![Commands Structure](CommandsView.svg)

#### Purpose

`ArgumentReader` reads the arguments of one PDF command into positional arguments, options with
values, and flags. Each command declares the options it accepts as specifications, so every command
reads its arguments the same way and a mistyped option is reported instead of becoming a file name.
The reader performs no file-system access.

#### Data Model

`ArgumentReader` is an `internal sealed` class created only by `Parse` (the constructor is private).
It holds the following state:

- **_values**: `Dictionary<string, List<string>>` — the values of each value option, by canonical
  name, in the order given.
- **_flags**: `HashSet<string>` — the canonical names of the flags that were given.
- **_positionals**: `List<string>` — the positional arguments, in order.
- **Positionals**: `IReadOnlyList<string>` — read-only view of the positional arguments.

An option specification is a string such as `--output|-o`: the first name is the canonical name that
the getters use, and the others are aliases.

#### Key Methods

**Parse**: Parses the arguments of a command.

- *Parameters*: `string command` — the command name, for error messages;
  `IReadOnlyList<string> args` — the arguments that follow the command name;
  `IReadOnlyCollection<string> valueOptions` — the specifications of the options that take a value;
  `IReadOnlyCollection<string> flagOptions` — the specifications of the options that take no value.
- *Returns*: `ArgumentReader` — the parsed arguments.
- *Preconditions*: No parameter is null.
- *Postconditions*: Every argument is a positional, an option value, or a flag.

Steps: (1) map every name and alias of both specification lists to its canonical name; (2) read the
arguments in order; (3) a value option takes the next argument as its value, which must exist and must
not itself be a value option or flag of the command, and is appended to the values of that option;
(4) a flag is added to the set of flags; (5) any other argument longer than one character that starts
with `-` is an unsupported option; (6) everything else, including a lone `-`, is a positional argument.

**GetValue**: Returns the value of an option, or the last value when the option was repeated, or
`null` when the option was not given. The parameter is the canonical name.

**GetValues**: Returns every value of a repeatable option in the order given; empty when the option
was not given. The parameter is the canonical name.

**HasFlag**: Returns whether a flag was given. The parameter is the canonical name.

**RequireSingleInput**: Requires exactly one positional argument.

- *Parameters*: `string command` — the command name, for the error message.
- *Returns*: `string` — the input file path.
- *Preconditions*: `Parse` has been called.
- *Postconditions*: The returned path is the only positional argument.

#### Error Handling

`Parse` throws `ArgumentNullException` for a null parameter and `ArgumentException` for an
unsupported option (`"Unsupported option '{arg}' for command '{command}'"`) and for a value option
without a value or followed by another option of the command (`"{arg} requires a value"`).
`RequireSingleInput` throws `ArgumentException` (`"Command '{command}' requires exactly one input
file"`) when there is not exactly one positional argument. The reader does not report errors itself;
the `CommandDispatcher` turns these exceptions into an `Error:` message and exit code 1.

#### Dependencies

- **.NET BCL** — `Dictionary`, `HashSet`, `List`, and `ArgumentException` are the only dependencies.
  No other tool units or subsystems are used.

#### Callers

- **InfoCommand**, **TextCommand**, **StructureCommand**, **MergeCommand**, **PagesCommand**,
  **MetadataCommand**, **DecryptCommand**, **VerifyCommand**, **CheckUaCommand**, and **CheckPdfACommand** — each calls
  `ArgumentReader.Parse` with its own option specifications and reads the result through the getters.
