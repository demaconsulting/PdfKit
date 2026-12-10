### ArgumentReader

#### Verification Approach

`ArgumentReader` is verified with unit tests defined in `ArgumentReaderTests.cs`. The reader performs
no file-system access and uses only .NET BCL types, so no mocking or test doubles are required. Tests
call `ArgumentReader.Parse` with controlled option specifications and arguments and assert on the
getters, the positional list, or the thrown exception type and message.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Positional arguments, value options (by canonical name or alias), repeated values, and flags are read
  correctly, and the single getter returns the last value of a repeated option.
- Options that were not given are reported as absent, and a lone hyphen is a positional argument.
- An unsupported option causes `ArgumentException` with a message that names the option and the command.
- A value option at the end of the arguments, or followed by another option, causes `ArgumentException`.
- `RequireSingleInput` returns the only positional argument and throws `ArgumentException` for none or
  several.

#### Test Scenarios

**ArgumentReader_Parse_MixedArguments_ReadsEachKind**: Arguments with a positional, an alias
(`-o`), a repeated option (`--set`), and a flag are parsed; the positional is listed, the alias is
read under its canonical name, the repeated values are listed in order, the single getter returns the
last value, and the flag is reported. This scenario is tested by
`ArgumentReader_Parse_MixedArguments_ReadsEachKind`.

**ArgumentReader_Parse_NoOptions_ReportsAbsent**: Only a positional is parsed; the single getter
returns `null`, the list getter is empty, and the flag is absent. This scenario is tested by
`ArgumentReader_Parse_NoOptions_ReportsAbsent`.

**ArgumentReader_Parse_UnknownOption_ThrowsArgumentException**: An option the command does not have
is parsed; an `ArgumentException` is thrown whose message is `Unsupported option '--bogus' for command
'test'`. This scenario is tested by `ArgumentReader_Parse_UnknownOption_ThrowsArgumentException`.

**ArgumentReader_Parse_MissingValue_ThrowsArgumentException**: A value option (`-o` and `--output`) is
given at the end of the arguments and again followed by a flag; an `ArgumentException` saying that the
option requires a value is thrown for each. This scenario is tested by
`ArgumentReader_Parse_MissingValue_ThrowsArgumentException`.

**ArgumentReader_Parse_SingleHyphen_IsPositional**: A lone hyphen is parsed; it is listed as a
positional argument and not rejected as an option. This scenario is tested by
`ArgumentReader_Parse_SingleHyphen_IsPositional`.

**ArgumentReader_RequireSingleInput_WrongCount_ThrowsArgumentException**: A reader with no positional
and a reader with two are asked for the single input; an `ArgumentException` is thrown for each, the
first naming the command and the second saying "exactly one". This scenario is tested by
`ArgumentReader_RequireSingleInput_WrongCount_ThrowsArgumentException`.

**ArgumentReader_RequireSingleInput_OnePositional_ReturnsIt**: A reader with one positional is asked
for the single input; the positional is returned. This scenario is tested by
`ArgumentReader_RequireSingleInput_OnePositional_ReturnsIt`.
