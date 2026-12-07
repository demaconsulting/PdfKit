# Introduction

The following diagram shows how an application uses the `DemaConsulting.PdfKit.Core` library and how a user or CI
pipeline runs the `pdfkit` tool. Capabilities drawn dashed are planned and not yet available.

![PdfKit architecture: an application calls the DemaConsulting.PdfKit.Core library (today the Demo placeholder; PDF reading, writing, content, and signing planned), and a user or CI pipeline runs the pdfkit tool, which prints help and writes TRX or JUnit validation results; PDF files in and out are planned](architecture.svg)

## Purpose

This document is the user guide for PdfKit, a foundational .NET library for reading, building, modifying, extracting
content from, and digitally signing PDF files without relying on heavy layout engines or restrictive licenses, and for
its companion `pdfkit` dotnet tool for command-line PDF manipulation.

## Status

PdfKit is at its scaffold stage. Today the packages provide:

- `DemaConsulting.PdfKit.Core`: the library package with a temporary `Demo` greeting class that stands in for the
  PDF API
- `DemaConsulting.PdfKit.Tool`: the `pdfkit` command with the standard options, built-in help, and self-validation

PDF reading and parsing, document building and writing, modification, content and text extraction, and digital
signing are planned and are not available yet.

## Scope

This user guide covers:

- Installation of the library and the tool
- Library usage and the API reference
- The `pdfkit` command, its built-in `pdfkit help` command, and its options
- Practical examples for various scenarios

# Continuous Compliance

PdfKit follows the
[Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance) methodology, which ensures
compliance evidence is generated automatically on every CI run.

## Key Practices

- **Requirements Traceability**: Every requirement is linked to passing tests, and a trace matrix is
  auto-generated on each release
- **Linting Enforcement**: LintMark, TextLint, and YamlLint are enforced before any build proceeds
- **Automated Audit Documentation**: Each release ships with generated requirements, justifications,
  trace matrix, and quality reports
- **CodeQL and SonarCloud**: Security and quality analysis runs on every build
- **Continuous Integration**: GitHub Actions workflows run the quality checks, builds, and xUnit v3 tests on
  Windows, Linux, and macOS, and the tool integration tests and self-validation on each operating system with
  .NET 10 and 11

# Installation

## Library

Install the library using the .NET CLI:

```bash
dotnet add package DemaConsulting.PdfKit.Core
```

The package targets .NET 8, 9, 10, and 11, so it runs on .NET 8 or later. It is tested on .NET 8 to 11 on Windows,
Linux, and macOS.

## Tool

The tool needs the .NET 10 SDK or later. Install it globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.PdfKit.Tool
```

For a repository or CI pipeline, install it as a local tool instead:

```bash
dotnet new tool-manifest
dotnet tool install --local DemaConsulting.PdfKit.Tool
```

# Library Usage

## Basic Usage

```csharp
using DemaConsulting.PdfKit;

var demo = new Demo();
var result = demo.DemoMethod("World");
Console.WriteLine(result); // Output: Hello, World!
```

## API Reference

### Demo

The `Demo` class is a temporary placeholder that demonstrates the library patterns until the first PDF capability
replaces it.

#### Constants

##### DefaultPrefix

```csharp
public const string DefaultPrefix = "Hello";
```

The greeting prefix used when no custom prefix is specified.

#### Constructors

##### Demo()

```csharp
public Demo()
```

Initializes a new instance of the `Demo` class with the default prefix "Hello".

##### Demo(string prefix)

```csharp
public Demo(string prefix)
```

Initializes a new instance of the `Demo` class with a custom prefix.

**Parameters:**

- `prefix` (string): The prefix to use in greetings. Must not be null or empty.

**Exceptions:**

- `ArgumentNullException`: Thrown when `prefix` is null.
- `ArgumentException`: Thrown when `prefix` is an empty string.

#### Properties

##### Prefix

```csharp
public string Prefix { get; }
```

Gets the greeting prefix used by this instance.

#### Methods

##### DemoMethod

```csharp
public string DemoMethod(string name)
```

Returns a greeting message for the specified name.

**Parameters:**

- `name` (string): The name to greet. Must not be null or empty.

**Returns:**

A string containing the greeting message in the format "{prefix}, {name}!".

**Exceptions:**

- `ArgumentNullException`: Thrown when `name` is null.
- `ArgumentException`: Thrown when `name` is an empty string.

**Example:**

```csharp
var demo = new Demo();
var greeting = demo.DemoMethod("World");
// greeting = "Hello, World!"
```

# Command-Line Tool

## Display Version

Display the tool version:

```bash
pdfkit --version
```

## Default Behavior

When invoked with no arguments, the tool displays the banner and copyright notice, then reports that the PDF
commands are not available yet and points to `--help`:

```bash
pdfkit
```

## Display Help

Display usage information:

```bash
pdfkit --help
```

The usage information ends with a pointer to the built-in help.

## Built-in Help

The `help` command prints help topics that explain each task with worked examples, for people and
for AI agents that have only the installed tool. List the topics, then print one with its examples:

```bash
pdfkit help
pdfkit help getting-started
```

Add `--search <words>` to find a topic, `--example <name>` to print one example of a topic, and
`--json` to get any help answer as JSON. `help` is a command, not an option: it must be the first
argument, and `--silent` and `--log` do not apply to it. It exits with code 0 on success, and with
code 2 after printing a hint for an unknown topic or a wrong help argument.

## Self-Validation

Self-validation produces a report demonstrating that the `pdfkit` tool is functioning
correctly. This is useful in regulated industries where tool validation evidence is required.

### Running Validation

To perform self-validation:

```bash
pdfkit --validate
```

To save validation results to a file:

```bash
pdfkit --validate --results results.trx
```

The `--result` option is an accepted alias for `--results`.

When a validation test fails, the tool exits with a non-zero exit code, so a CI step that runs the
validation fails with it.

The results file format is determined by the file extension: `.trx` for TRX (MSTest) format,
or `.xml` for JUnit format. The folder of the results file is created when it does not exist.

### Heading Depth

Use `--depth <#>` to control the heading level of the validation output (default: `1`).
This is useful when embedding the validation report into a larger markdown document:

```bash
# Embed validation at heading level 2
pdfkit --validate --depth 2
```

### Validation Report

The validation report contains the tool version, machine name, operating system version,
.NET runtime version, timestamp, and test results.

Example validation report:

```text
# DEMA Consulting PdfKit Tool

| Information         | Value                                              |
| :------------------ | :------------------------------------------------- |
| Tool Version        | 1.0.0                                              |
| Machine Name        | BUILD-SERVER                                       |
| OS Version          | Ubuntu 22.04.3 LTS                                 |
| DotNet Runtime      | .NET 10.0.0                                        |
| Time Stamp          | 2024-01-15 10:30:00 UTC                            |

✓ PdfKitTool_VersionDisplay - Passed
✓ PdfKitTool_HelpDisplay - Passed

Total Tests: 2
Passed: 2
Failed: 0
```

### Validation Tests

Each test proves specific functionality works correctly:

- **`PdfKitTool_VersionDisplay`** - `--version` outputs a valid version string.
- **`PdfKitTool_HelpDisplay`** - `--help` outputs usage and options information.

## Silent Mode

Suppress console output:

```bash
pdfkit --silent
```

## Logging

Write output to a log file:

```bash
pdfkit --log output.log
```

The folder of the log file is created when it does not exist, for example with
`--log artifacts/logs/tool.log`.

## Error Handling

Unrecognized arguments cause the tool to print an error message to standard error and exit
with a non-zero exit code. For example:

```text
Error: Unsupported argument '--unknown'
```

This behavior enables automated scripts and CI/CD pipelines to detect and surface
misconfiguration failures automatically. Argument errors are found before `--silent` and `--log`
take effect, so they are always printed and never logged. Errors found later, such as a results
file that cannot be written, follow `--silent` and `--log`: they are hidden from the console by
`--silent`, written to the log file by `--log`, and still give exit code 1.

## Command-Line Options

The following command-line options are supported:

| Option | Description |
| --- | --- |
| `-v`, `--version` | Display version information |
| `-?`, `-h`, `--help` | Display help message |
| `--silent` | Suppress console output |
| `--validate` | Run self-validation |
| `--results <file>`, `--result <file>` | Write validation results to file (TRX or JUnit format) |
| `--depth <#>` | Set heading depth for markdown output (default: 1) |
| `--log <file>` | Write output to log file |

# Examples

## Example 1: Basic Greeting

```csharp
using DemaConsulting.PdfKit;

var demo = new Demo();
var result = demo.DemoMethod("Alice");
Console.WriteLine(result);
// Output: Hello, Alice!
```

## Example 2: Custom Prefix

```csharp
using DemaConsulting.PdfKit;

var demo = new Demo("Hi");
var result = demo.DemoMethod("Alice");
Console.WriteLine(result);
// Output: Hi, Alice!
```

## Example 3: Error Handling

```csharp
using DemaConsulting.PdfKit;

var demo = new Demo();
try
{
    var result = demo.DemoMethod(null);
}
catch (ArgumentNullException ex)
{
    Console.WriteLine("Name cannot be null");
}
```

## Example 4: Tool Self-Validation in CI

```bash
pdfkit --validate --results validation-results.trx
```

## Example 5: Silent Mode with Logging

```bash
pdfkit --silent --log tool-output.log
```

# References

- [REF-1] Continuous Compliance Methodology (<https://github.com/demaconsulting/ContinuousCompliance>)
