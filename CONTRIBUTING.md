# Contributing to PdfKit

Thank you for your interest in contributing to PdfKit! We welcome contributions from the community and
appreciate your help in making this project better.

## Code of Conduct

This project adheres to a [Code of Conduct][code-of-conduct]. By participating, you are expected to uphold this code.
Please report unacceptable behavior through GitHub.

## How to Contribute

### Reporting Bugs

If you find a bug, please create an issue on GitHub with the following information:

- **Description**: Clear description of the bug
- **Steps to Reproduce**: Detailed steps to reproduce the issue
- **Expected Behavior**: What you expected to happen
- **Actual Behavior**: What actually happened
- **Environment**: Operating system, .NET version, PdfKit version
- **Logs**: Any relevant error messages or logs

### Suggesting Features

We welcome feature suggestions! Please create an issue on GitHub with:

- **Feature Description**: Clear description of the proposed feature
- **Use Case**: Why this feature would be useful
- **Proposed Solution**: Your ideas on how to implement it (optional)
- **Alternatives**: Any alternative solutions you've considered (optional)

### Submitting Pull Requests

We follow a standard GitHub workflow for contributions:

1. **Fork** the repository
2. **Clone** your fork locally
3. **Create a branch** for your changes (`git checkout -b feature/my-feature`)
4. **Make your changes** following our coding standards
5. **Test your changes** thoroughly
6. **Commit your changes** with clear commit messages
7. **Push** to your fork
8. **Create a Pull Request** to the main repository

## Development Setup

### Prerequisites

- [.NET SDK][dotnet-download] 11.0 (required to build every target framework)
- .NET 10.0 runtime (or SDK) to run the tests on the .NET 10 target
- Git
- A code editor (Visual Studio, VS Code, or Rider recommended)

### Getting Started

1. Clone the repository:

   ```bash
   git clone https://github.com/demaconsulting/PdfKit.git
   cd PdfKit
   ```

2. Restore dependencies:

   ```bash
   dotnet tool restore
   dotnet restore
   ```

3. Build the project:

   ```bash
   dotnet build --configuration Release
   ```

4. Run unit tests:

   ```bash
   dotnet test --configuration Release
   ```

## Coding Standards

### General Guidelines

- Follow the [C# Coding Conventions][csharp-conventions]
- Use clear, descriptive names for variables, methods, and classes
- Write XML documentation comments for all public, internal, and private members
- Keep methods focused and single-purpose
- Write tests for new functionality

### Code Style

This project enforces code style through `.editorconfig`. Key requirements:

- **Indentation**: 4 spaces for C#, 2 spaces for YAML/JSON/XML
- **Line Endings**: LF (Unix-style)
- **Encoding**: UTF-8
- **Namespaces**: Use file-scoped namespace declarations
- **Braces**: Required for all control statements
- **Naming Conventions**:
  - Interfaces: `IInterfaceName`
  - Classes/Structs/Enums: `PascalCase`
  - Methods/Properties: `PascalCase`
  - Parameters/Local Variables: `camelCase`

### XML Documentation

All members require XML documentation with proper indentation:

```csharp
/// <summary>
///     Brief description of what this does.
/// </summary>
/// <param name="parameter">Description of the parameter.</param>
/// <returns>Description of the return value.</returns>
public int ExampleMethod(string parameter)
{
    // Implementation
}
```

Note the spaces after `///` for proper indentation in summary blocks.

### Public API Changes

The public API of Core, Layout, Signing, and CJK is tracked with the `Microsoft.CodeAnalysis.PublicApiAnalyzers`
package. Each library has a `PublicAPI.Shipped.txt` (the released surface) and a `PublicAPI.Unshipped.txt` (changes
since the last release) in its project folder. A public change that is missing from `PublicAPI.Unshipped.txt` is a build
error, so record every added, changed, or removed member in the same pull request:

```bash
# Generate entries for the new members, then review every generated line
dotnet format analyzers src/DemaConsulting.PdfKit.Core/DemaConsulting.PdfKit.Core.csproj --diagnostics RS0016 --severity info
```

Use the `*REMOVED*` prefix to remove a member that is already in `PublicAPI.Shipped.txt`. The naming, failure,
diagnostics, options, overload, and builder rules for the API are in the
[API design standard][api-design-standard]. The reviewer reads the `PublicAPI.Unshipped.txt` diff as the API change.

## Testing Guidelines

### Test Framework

We use xUnit v3 for unit and integration tests, running on Microsoft.Testing.Platform (selected in `global.json`).

### Test Naming Convention

Use the pattern: `ClassName_MethodUnderTest_Scenario_ExpectedBehavior`

Examples:

- `Program_Main_NoArguments_ReturnsSuccess`
- `Context_Create_WithInvalidFlag_ThrowsArgumentException`
- `Validation_Run_AllTests_ReturnsSuccess`

### Writing Tests

- Write tests that are clear and focused
- Mark tests with `[Fact]` (or `[Theory]` with `[InlineData]` for data-driven tests)
- Use xUnit v3 assertions:
  - `Assert.Equal(expected, actual)`
  - `Assert.Single(collection)` and `Assert.Empty(collection)`
  - `Assert.Contains(item, collection)` and `Assert.DoesNotContain(item, collection)`
  - `Assert.Throws<TException>(() => ...)`
- Always clean up resources (use `try/finally` for console redirection)
- Link tests to requirements in `requirements.yaml` when applicable

### Running Tests

#### Unit Tests

```bash
# Run all unit tests
dotnet test --configuration Release

# Run specific unit test
dotnet test --configuration Release --filter-method "*YourTestName"

# Run with coverage
dotnet test --configuration Release --coverlet --coverlet-output-format opencover
```

#### veraPDF Validation of PDF/A and PDF/UA Output

CI validates the PDF/A and PDF/UA output of PdfKit with veraPDF on the Ubuntu build leg, using the official Docker image
`verapdf/cli`. The image is pinned by version and digest in `.github/verapdf/Dockerfile`; the digest provides the
integrity check, and Dependabot proposes updates (including digest refreshes of the same version when veraPDF rebuilds
the image). To run the same check locally with Docker, from the repository root:

```bash
# Build the pinned veraPDF image (resolves the reference in .github/verapdf/Dockerfile)
docker build --tag pdfkit-verapdf .github/verapdf

# Write the sample documents with the public API of PdfKit
dotnet run --project tools/DemaConsulting.PdfKit.Samples --configuration Release -- artifacts/verapdf-samples

# Validate them (veraPDF exits non-zero for a file that is not compliant; FileAssert judges the reports)
mkdir -p artifacts/verapdf
vp() { docker run --rm --volume "$PWD/artifacts/verapdf-samples:/data:ro" pdfkit-verapdf "$@"; }
vp --flavour 3a  --format mrr /data/pdfa-3a-ua1.pdf    > artifacts/verapdf/verapdf-3a.xml
vp --flavour ua1 --format mrr /data/pdfa-3a-ua1.pdf    > artifacts/verapdf/verapdf-ua1.xml
vp --flavour 3b  --format mrr /data/pdfa-3b.pdf        > artifacts/verapdf/verapdf-3b.xml
vp --flavour 3u  --format mrr /data/pdfa-3u.pdf        > artifacts/verapdf/verapdf-3u.xml
vp --flavour 3b  --format mrr /data/pdfa-3b-broken.pdf > artifacts/verapdf/verapdf-3b-broken.xml
vp --flavour 2b  --format mrr /data/pdfa-2b.pdf        > artifacts/verapdf/verapdf-2b.xml
vp --flavour 2u  --format mrr /data/pdfa-2u.pdf        > artifacts/verapdf/verapdf-2u.xml
vp --flavour 2a  --format mrr /data/pdfa-2a.pdf        > artifacts/verapdf/verapdf-2a.xml
vp --flavour 2b  --format mrr /data/pdfa-2b-attachment-pdfa.pdf > artifacts/verapdf/verapdf-2b-attachment-pdfa.xml
vp --flavour 2b  --format mrr /data/pdfa-2b-attachment.pdf      > artifacts/verapdf/verapdf-2b-attachment.xml
vp --flavour 2b  --format mrr /data/pdfa-2b-javascript.pdf      > artifacts/verapdf/verapdf-2b-javascript.xml
vp --flavour 2b  --format mrr /data/pdfa-2b-pdf20.pdf           > artifacts/verapdf/verapdf-2b-pdf20.xml
vp --flavour 2b  --format mrr /data/pdfa-2b-attachment-pdfa1.pdf > artifacts/verapdf/verapdf-2b-attachment-pdfa1.xml
vp --flavour 1b  --format mrr /data/pdfa-1b.pdf          > artifacts/verapdf/verapdf-1b.xml
vp --flavour 1a  --format mrr /data/pdfa-1a.pdf          > artifacts/verapdf/verapdf-1a.xml
vp --flavour 1a  --format mrr /data/pdfa-1a-untagged.pdf > artifacts/verapdf/verapdf-1a-untagged.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-soft-mask.pdf    > artifacts/verapdf/verapdf-1b-soft-mask.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-alpha.pdf    > artifacts/verapdf/verapdf-1b-alpha.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-group.pdf    > artifacts/verapdf/verapdf-1b-group.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-ocg.pdf      > artifacts/verapdf/verapdf-1b-ocg.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-attachment.pdf > artifacts/verapdf/verapdf-1b-attachment.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-info.pdf     > artifacts/verapdf/verapdf-1b-info.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-cross-reference-stream.pdf > artifacts/verapdf/verapdf-1b-cross-reference-stream.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-lzw.pdf      > artifacts/verapdf/verapdf-1b-lzw.xml
vp --flavour 4   --format mrr /data/pdfa-4.pdf           > artifacts/verapdf/verapdf-4.xml
vp --flavour 4e  --format mrr /data/pdfa-4e.pdf          > artifacts/verapdf/verapdf-4e.xml
vp --flavour 4f  --format mrr /data/pdfa-4f.pdf          > artifacts/verapdf/verapdf-4f.xml
vp --flavour 4   --format mrr /data/pdfa-4-javascript.pdf        > artifacts/verapdf/verapdf-4-javascript.xml
vp --flavour 4   --format mrr /data/pdfa-4-attachment-pdfa.pdf   > artifacts/verapdf/verapdf-4-attachment-pdfa.xml
vp --flavour 4   --format mrr /data/pdfa-4-info.pdf              > artifacts/verapdf/verapdf-4-info.xml
vp --flavour 4   --format mrr /data/pdfa-4-rev-missing.pdf       > artifacts/verapdf/verapdf-4-rev-missing.xml
vp --flavour 4   --format mrr /data/pdfa-4-header-17.pdf         > artifacts/verapdf/verapdf-4-header-17.xml
vp --flavour 4   --format mrr /data/pdfa-4-attachment.pdf        > artifacts/verapdf/verapdf-4-attachment.xml
vp --flavour 4f  --format mrr /data/pdfa-4f-attachment-missing.pdf > artifacts/verapdf/verapdf-4f-attachment-missing.xml
vp --flavour 4   --format mrr /data/pdfa-4-additional-actions.pdf > artifacts/verapdf/verapdf-4-additional-actions.xml
vp --flavour 4f  --format mrr /data/pdfa-4f-empty-tree.pdf       > artifacts/verapdf/verapdf-4f-empty-tree.xml
vp --flavour 4f  --format mrr /data/pdfa-4f-associated-only.pdf  > artifacts/verapdf/verapdf-4f-associated-only.xml
vp --flavour 4f  --format mrr /data/pdfa-4f-uf-null.pdf          > artifacts/verapdf/verapdf-4f-uf-null.xml
vp --flavour 4   --format mrr /data/pdfa-4-action-unknown.pdf    > artifacts/verapdf/verapdf-4-action-unknown.xml
vp --flavour 2b  --format mrr /data/pdfa-2b-action-unknown.pdf   > artifacts/verapdf/verapdf-2b-action-unknown.xml
vp --flavour 3b  --format mrr /data/pdfa-3b-paint.pdf            > artifacts/verapdf/verapdf-3b-paint.xml
vp --flavour 2b  --format mrr /data/pdfa-2b-paint.pdf            > artifacts/verapdf/verapdf-2b-paint.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-paint.pdf            > artifacts/verapdf/verapdf-1b-paint.xml
vp --flavour 1b  --format mrr /data/pdfa-1b-paint-soft-mask.pdf  > artifacts/verapdf/verapdf-1b-paint-soft-mask.xml
vp --flavour 3b  --format mrr /data/pdfa-3b-paint-cmyk-shading.pdf > artifacts/verapdf/verapdf-3b-paint-cmyk-shading.xml

# Assert on the reports; the broken files must be reported as not compliant, for the rule each one breaks
dotnet fileassert verapdf
```

Without Docker, install Java 11 or later and the native veraPDF from <https://docs.verapdf.org/install/>, preferably the
version pinned in `.github/verapdf/Dockerfile`, and validate the samples by their host paths instead (`verapdf.bat` on
Windows):

```bash
dotnet run --project tools/DemaConsulting.PdfKit.Samples --configuration Release -- artifacts/verapdf-samples
mkdir -p artifacts/verapdf
s=artifacts/verapdf-samples
verapdf --flavour 3a  --format mrr "$s/pdfa-3a-ua1.pdf"    > artifacts/verapdf/verapdf-3a.xml
verapdf --flavour ua1 --format mrr "$s/pdfa-3a-ua1.pdf"    > artifacts/verapdf/verapdf-ua1.xml
verapdf --flavour 3b  --format mrr "$s/pdfa-3b.pdf"        > artifacts/verapdf/verapdf-3b.xml
verapdf --flavour 3u  --format mrr "$s/pdfa-3u.pdf"        > artifacts/verapdf/verapdf-3u.xml
verapdf --flavour 3b  --format mrr "$s/pdfa-3b-broken.pdf" > artifacts/verapdf/verapdf-3b-broken.xml
verapdf --flavour 2b  --format mrr "$s/pdfa-2b.pdf"        > artifacts/verapdf/verapdf-2b.xml
verapdf --flavour 2u  --format mrr "$s/pdfa-2u.pdf"        > artifacts/verapdf/verapdf-2u.xml
verapdf --flavour 2a  --format mrr "$s/pdfa-2a.pdf"        > artifacts/verapdf/verapdf-2a.xml
verapdf --flavour 2b  --format mrr "$s/pdfa-2b-attachment-pdfa.pdf" > artifacts/verapdf/verapdf-2b-attachment-pdfa.xml
verapdf --flavour 2b  --format mrr "$s/pdfa-2b-attachment.pdf"      > artifacts/verapdf/verapdf-2b-attachment.xml
verapdf --flavour 2b  --format mrr "$s/pdfa-2b-javascript.pdf"      > artifacts/verapdf/verapdf-2b-javascript.xml
verapdf --flavour 2b  --format mrr "$s/pdfa-2b-pdf20.pdf"           > artifacts/verapdf/verapdf-2b-pdf20.xml
verapdf --flavour 2b  --format mrr "$s/pdfa-2b-attachment-pdfa1.pdf" > artifacts/verapdf/verapdf-2b-attachment-pdfa1.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b.pdf"          > artifacts/verapdf/verapdf-1b.xml
verapdf --flavour 1a  --format mrr "$s/pdfa-1a.pdf"          > artifacts/verapdf/verapdf-1a.xml
verapdf --flavour 1a  --format mrr "$s/pdfa-1a-untagged.pdf" > artifacts/verapdf/verapdf-1a-untagged.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-soft-mask.pdf"    > artifacts/verapdf/verapdf-1b-soft-mask.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-alpha.pdf"    > artifacts/verapdf/verapdf-1b-alpha.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-group.pdf"    > artifacts/verapdf/verapdf-1b-group.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-ocg.pdf"      > artifacts/verapdf/verapdf-1b-ocg.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-attachment.pdf" > artifacts/verapdf/verapdf-1b-attachment.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-info.pdf"     > artifacts/verapdf/verapdf-1b-info.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-cross-reference-stream.pdf" > artifacts/verapdf/verapdf-1b-cross-reference-stream.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-lzw.pdf"      > artifacts/verapdf/verapdf-1b-lzw.xml
verapdf --flavour 4   --format mrr "$s/pdfa-4.pdf"           > artifacts/verapdf/verapdf-4.xml
verapdf --flavour 4e  --format mrr "$s/pdfa-4e.pdf"          > artifacts/verapdf/verapdf-4e.xml
verapdf --flavour 4f  --format mrr "$s/pdfa-4f.pdf"          > artifacts/verapdf/verapdf-4f.xml
verapdf --flavour 4   --format mrr "$s/pdfa-4-javascript.pdf"        > artifacts/verapdf/verapdf-4-javascript.xml
verapdf --flavour 4   --format mrr "$s/pdfa-4-attachment-pdfa.pdf"   > artifacts/verapdf/verapdf-4-attachment-pdfa.xml
verapdf --flavour 4   --format mrr "$s/pdfa-4-info.pdf"              > artifacts/verapdf/verapdf-4-info.xml
verapdf --flavour 4   --format mrr "$s/pdfa-4-rev-missing.pdf"       > artifacts/verapdf/verapdf-4-rev-missing.xml
verapdf --flavour 4   --format mrr "$s/pdfa-4-header-17.pdf"         > artifacts/verapdf/verapdf-4-header-17.xml
verapdf --flavour 4   --format mrr "$s/pdfa-4-attachment.pdf"        > artifacts/verapdf/verapdf-4-attachment.xml
verapdf --flavour 4f  --format mrr "$s/pdfa-4f-attachment-missing.pdf" > artifacts/verapdf/verapdf-4f-attachment-missing.xml
verapdf --flavour 4   --format mrr "$s/pdfa-4-additional-actions.pdf" > artifacts/verapdf/verapdf-4-additional-actions.xml
verapdf --flavour 4f  --format mrr "$s/pdfa-4f-empty-tree.pdf"       > artifacts/verapdf/verapdf-4f-empty-tree.xml
verapdf --flavour 4f  --format mrr "$s/pdfa-4f-associated-only.pdf"  > artifacts/verapdf/verapdf-4f-associated-only.xml
verapdf --flavour 4f  --format mrr "$s/pdfa-4f-uf-null.pdf"          > artifacts/verapdf/verapdf-4f-uf-null.xml
verapdf --flavour 4   --format mrr "$s/pdfa-4-action-unknown.pdf"    > artifacts/verapdf/verapdf-4-action-unknown.xml
verapdf --flavour 2b  --format mrr "$s/pdfa-2b-action-unknown.pdf"   > artifacts/verapdf/verapdf-2b-action-unknown.xml
verapdf --flavour 3b  --format mrr "$s/pdfa-3b-paint.pdf"            > artifacts/verapdf/verapdf-3b-paint.xml
verapdf --flavour 2b  --format mrr "$s/pdfa-2b-paint.pdf"            > artifacts/verapdf/verapdf-2b-paint.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-paint.pdf"            > artifacts/verapdf/verapdf-1b-paint.xml
verapdf --flavour 1b  --format mrr "$s/pdfa-1b-paint-soft-mask.pdf"  > artifacts/verapdf/verapdf-1b-paint-soft-mask.xml
verapdf --flavour 3b  --format mrr "$s/pdfa-3b-paint-cmyk-shading.pdf" > artifacts/verapdf/verapdf-3b-paint-cmyk-shading.xml
dotnet fileassert verapdf
```

#### Self-Validation Tests

```bash
# Run self-validation tests
dotnet run --project src/DemaConsulting.PdfKit.Tool \
  --configuration Release --framework net10.0 --no-build -- --validate
```

## Documentation

### Markdown Guidelines

All markdown files must follow these rules (enforced by LintMark):

- Maximum line length: 120 characters
- Use ATX-style headers (`# Header`)
- Lists must be surrounded by blank lines
- Use reference-style links: `[text][ref]` with `[ref]: url` at document end
- **Exceptions**:
  - `README.md` uses absolute URLs (it's included in the NuGet package)
  - AI agent markdown files (`.github/agents/*.agent.md`) use inline links
    `[text](url)` so URLs are visible in agent context

### Spell Checking

All files are spell-checked using TextLint. **Never** add a word to the `.textlint.yaml` word list in order to silence a
spell-checking failure. Doing so defeats the purpose of spell-checking and reduces the quality of the repository.

- If TextLint flags a word that is **misspelled**, fix the spelling in the source file.
- If TextLint flags a word that is a **genuine technical term** (tool name, project identifier, etc.) and is spelled
  correctly, raise a **proposal** (e.g. comment in a pull request) explaining why the word should be added. The
  proposal must be reviewed and approved before the word is added to the list.

### Help Cards

The built-in help (`pdfkit help`) is served from Markdown help cards in
`src/DemaConsulting.PdfKit.Tool/Help/`, which the DemaConsulting.HelpCards package embeds in the tool
assembly. `Cli/HelpCommand.cs` is the only code that uses the package.

- **One file per topic.** The path below `Help/`, without `.md`, is the card id. `_source.md` names the source
  (`name:`) and sets `schema: 2`.
- **Front matter.** Every card has a `title`, a `summary` (at most 80 characters for a topic, 100 otherwise), and
  exactly one purpose tag: `tutorial`, `reference`, or `troubleshooting`. Add `aliases` for topic names that users
  commonly guess, such as `examples`, so `help <name>` finds the card.
- **New topics.** Add the id of every new top-level card to `HelpCommand.RootCardIds`, the one list of topics; a
  missing or extra topic fails the tests.
- **Examples.** Give every task a runnable `command` example, one command per example: no pipes, redirection, or
  `&&`. Wrap `content` in single quotes and use double quotes inside the command, which bash, PowerShell, and cmd
  read alike. State the result when it matters with `exit:` (default 0) and `expect:`, a short fragment that must
  appear somewhere in the console output; `expect` cannot check a file that the command writes. Keep each
  `description` to one short line.
- **Getting started.** Say how to install the tool for CI: the .NET version it needs (from `TargetFrameworks`), a
  local tool manifest, and the global install as the alternative. The CI example must be a complete GitHub Actions
  steps snippet (`language: yaml`) with `actions/setup-dotnet` for that .NET version, `dotnet tool restore`, and a
  `dotnet <command>` step that runs the tool's main function; prose alone is not enough. Mark the install and CI
  examples as `snippet` examples so that the example runner does not run them.
- **Input files.** Show complete files only for formats that users author, and describe formats that the tool
  produces (TRX, JUnit) in prose. When an example reads a file that users do not author (for example a SARIF file
  from an analyzer), keep it in the test project under `TestData/HelpExamples/`, copy it to the test output with
  `<None Update=…>` (not a second `Include`), and copy it into `invocation.WorkingDirectory` in the example-runner
  test before running the tool. `save-as` cannot write dotfiles or `.md` names (HelpCards 0.1.0): stage
  such files from `TestData` or use `.markdown`. Check that `.gitignore` does not hide staged files. Generate binary
  inputs in the test or link them from `src`. Examples that need a network, a server, or credentials are
  `kind: snippet` with `save-as`.
- **Width.** A printed card may not be wider than 120 characters. Links print as full commands (`[[#name]]` as
  about 50 characters) and `{{version}}` of a development build as about 46, so keep body lines near 75 characters
  with at most one link each, and avoid one-word wrapped lines.
- **Text.** Cards are linted and spell-checked like any Markdown file: no body line starting with `#`, no wide
  tables, and every fenced block names its language.

Run `pwsh ./build.ps1 -Changed -Property Version=0.0.0-run.123` after changing a card, so the tool is stamped with a
CI-style version. The `HelpCommand` unit tests validate every card, with
warnings treated as errors, and check its printed width; an integration test runs every command example against
the built tool and compares the result with the card.

## Quality Checks

Before submitting a pull request, ensure all quality checks pass.

While developing, the scripts can limit themselves to what your change affects (compared with `origin/main`,
including uncommitted files). Each script requires a scope and prints its usage with `-Help`; run the full
`-All` checks below before submitting:

```pwsh
pwsh ./build.ps1 -Changed    # build and test only the test projects the changes affect
pwsh ./fix.ps1 -Changed      # auto-fix only the changed file types
pwsh ./lint.ps1 -Changed     # run only the lint checks whose inputs changed
```

### 1. Build and Test

```bash
# Build the project
dotnet build --configuration Release

# Run unit tests
dotnet test --configuration Release
```

All tests must pass with zero warnings. The script equivalent is `pwsh ./build.ps1 -All`.

### 2. Linting

```pwsh
# After making changes: applies dotnet format, markdown, and YAML fixes silently
pwsh ./fix.ps1 -All

# Before submitting a pull request: all linters must pass
pwsh ./lint.ps1 -All
```

### 3. Code Coverage

Maintain or improve code coverage. Use the `--coverlet` option (provided by the `coverlet.MTP` extension) when running
tests.

## Commit Messages

Write clear, concise commit messages:

- Use present tense ("Add feature" not "Added feature")
- Use imperative mood ("Move cursor to..." not "Moves cursor to...")
- Limit first line to 72 characters
- Reference issues and pull requests when applicable

Examples:

- `Add support for custom report headers`
- `Fix crash when results file path is invalid`
- `Update documentation for --report-depth option`
- `Refactor argument parsing for better testability`

## Pull Request Process

1. **Update Documentation**: Update relevant documentation for your changes
2. **Add Tests**: Include tests that cover your changes
3. **Run Quality Checks**: Ensure all linters, tests, and builds pass
4. **Submit PR**: Create a pull request with a clear description
5. **Code Review**: Address feedback from maintainers
6. **Merge**: Once approved, a maintainer will merge your PR

### Pull Request Template

When creating a pull request, include:

- **Description**: What changes does this PR introduce?
- **Motivation**: Why are these changes needed?
- **Related Issues**: Link to any related issues
- **Testing**: How have you tested these changes?
- **Checklist**:
  - [ ] Tests added/updated
  - [ ] Documentation updated
  - [ ] All tests pass
  - [ ] Code follows style guidelines
  - [ ] No new warnings introduced

## Requirements Management

PdfKit uses [DemaConsulting.ReqStream][reqstream] for requirements traceability:

- All requirements are defined in `requirements.yaml`
- Each requirement should be linked to test cases
- Run `dotnet reqstream` to generate requirements documentation
- Use the `--enforce` flag to ensure all requirements have test coverage

## Release Process

Releases are managed by project maintainers. The process includes:

1. Version bump in project files
2. Move the public API baseline: in each library (Core, Layout, Signing, CJK) move every entry of
   `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt` (a `*REMOVED*` entry deletes the member it names from the
   Shipped file and is not copied), keep the Shipped file sorted the way the analyzer writes it (ignoring case), and
   reset `PublicAPI.Unshipped.txt` to the `#nullable enable` header line; the build must then pass with no RS00xx
   diagnostics
3. Tag the release in Git
4. Build and test across all supported platforms
5. Publish NuGet package
6. Create GitHub release with artifacts and release notes

The release workflow marks a version that contains a `-` (for example `0.2.0-beta.1`) as a GitHub prerelease; a plain
version such as `0.1.0` is a stable release. Breaking changes of the 0.x versions go with a minor version bump.

## Getting Help

- **Questions**: Use [GitHub Discussions][discussions]
- **Bugs**: Report via [GitHub Issues][issues]
- **Security**: See [SECURITY.md][security] for vulnerability reporting

## License

By contributing to PdfKit, you agree that your contributions will be licensed under the MIT License.

Thank you for contributing to PdfKit!

[code-of-conduct]: https://github.com/demaconsulting/PdfKit/blob/main/CODE_OF_CONDUCT.md
[dotnet-download]: https://dotnet.microsoft.com/download
[api-design-standard]: https://github.com/demaconsulting/PdfKit/blob/main/.github/standards/api-design.md
[csharp-conventions]: https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions
[reqstream]: https://github.com/demaconsulting/ReqStream
[discussions]: https://github.com/demaconsulting/PdfKit/discussions
[issues]: https://github.com/demaconsulting/PdfKit/issues
[security]: https://github.com/demaconsulting/PdfKit/blob/main/SECURITY.md
