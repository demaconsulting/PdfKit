// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Tool.Commands;

namespace DemaConsulting.PdfKit.Tool.Cli;

/// <summary>
///     Context class that handles command-line arguments and program output.
/// </summary>
internal sealed class Context : IDisposable
{
    /// <summary>
    ///     Log file stream writer (if logging is enabled).
    /// </summary>
    private StreamWriter? _logWriter;

    /// <summary>
    ///     Indicates whether errors have been reported.
    /// </summary>
    private bool _hasErrors;

    /// <summary>
    ///     Gets a value indicating whether the version flag was specified.
    /// </summary>
    public bool Version { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the help flag was specified.
    /// </summary>
    public bool Help { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the silent flag was specified.
    /// </summary>
    public bool Silent { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the validate flag was specified.
    /// </summary>
    public bool Validate { get; private init; }

    /// <summary>
    ///     Gets the validation results file path.
    /// </summary>
    public string? ResultsFile { get; private init; }

    /// <summary>
    ///     Gets the heading depth for markdown output (default is 1).
    /// </summary>
    public int HeadingDepth { get; private init; } = 1;

    /// <summary>
    ///     Gets the name of the PDF command (the first argument that is not an option), or <see langword="null"/>
    ///     when no command was given.
    /// </summary>
    public string? Command { get; private init; }

    /// <summary>
    ///     Gets the arguments that follow the command name, in order, other than the global options of the tool.
    /// </summary>
    /// <remarks>
    ///     The global options (<c>--silent</c>, <c>--log</c>, and the others the parser knows) are accepted anywhere
    ///     on the command line, also after the command, and are not part of these arguments. The command itself
    ///     validates the rest.
    /// </remarks>
    public IReadOnlyList<string> CommandArguments { get; private init; } = [];

    /// <summary>
    ///     Gets the proposed exit code for the application (0 for success, 1 for errors).
    /// </summary>
    public int ExitCode => _hasErrors ? 1 : 0;

    /// <summary>
    ///     Gets the file scope through which the run reads its inputs and writes its outputs.
    /// </summary>
    /// <remarks>
    ///     A trusted FileScope scope (links are followed, no roots are enforced, which is how the tool behaves for the
    ///     person who runs it) whose base folder is the working directory at the time the context was created
    ///     (<see cref="Scope.Trusted()"/>, the one place the tool reads the working directory). Every relative path
    ///     of the command line is resolved against that folder, never against hidden process state. The context owns
    ///     the scope and disposes it.
    /// </remarks>
    public Scope Files { get; } = Scope.Trusted();

    /// <summary>
    ///     Private constructor - use Create factory method instead.
    /// </summary>
    private Context()
    {
    }

    /// <summary>
    ///     Creates a Context instance from command-line arguments.
    /// </summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>A new Context instance.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when arguments are invalid, or when the log file is a file that the command uses.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the specified log file cannot be opened.</exception>
    public static Context Create(string[] args)
    {
        // Validate input
        ArgumentNullException.ThrowIfNull(args);

        var parser = new ArgumentParser();
        parser.ParseArguments(args);

        var result = new Context
        {
            Version = parser.Version,
            Help = parser.Help,
            Silent = parser.Silent,
            Validate = parser.Validate,
            ResultsFile = parser.ResultsFile,
            HeadingDepth = parser.HeadingDepth,
            Command = parser.Command,
            CommandArguments = parser.CommandArguments
        };

        // Open log file if specified
        if (parser.LogFile != null)
        {
            try
            {
                // The log replaces an existing file, so it must not name any file the command reads or writes
                result.RequireLogDistinct(parser.LogFile);
                result.OpenLogFile(parser.LogFile);
            }
            catch
            {
                // Do not leak the scope of a context that is never returned
                result.Dispose();
                throw;
            }
        }

        return result;
    }

    /// <summary>
    ///     Requires that the log file is not a file that the command line names for the command, so that opening
    ///     (and so replacing) the log can never destroy an input or an output of the command.
    /// </summary>
    /// <param name="logFile">The log file path.</param>
    /// <remarks>
    ///     <para>
    ///         The log is created while the context is created, before the command parses its arguments and opens
    ///         its files, so the check cannot rely on what the command declares: every argument that follows the
    ///         command name, and the <c>--results</c> file, is a candidate. An argument names the same file as the log
    ///         under the rule of <see cref="PdfFile.NamesSameFile"/> (links, other spellings, and hard links
    ///         included). The text before a trailing page range of an argument is a candidate too, for an input such as
    ///         <c>report.pdf:1-3</c>. An argument that is not a path, such as a <c>Key=Value</c> pair, names no
    ///         file and is skipped, so only a value that is spelled exactly like the log path is refused although it
    ///         is not a file name.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when the log file is named as a file of the command.</exception>
    private void RequireLogDistinct(string logFile)
    {
        var candidates = new List<string>(CommandArguments);
        if (ResultsFile != null)
        {
            candidates.Add(ResultsFile);
        }

        var culprit = candidates.SelectMany(Candidates).FirstOrDefault(candidate => NamesLogFile(logFile, candidate));
        if (culprit != null)
        {
            throw new ArgumentException(
                $"The log file '{logFile}' is the file '{culprit}' that the command uses; choose a different log file");
        }
    }

    /// <summary>
    ///     Lists the paths an argument may name: the argument, and the text before a trailing page range.
    /// </summary>
    /// <param name="argument">The argument.</param>
    /// <returns>The candidate paths.</returns>
    private static IEnumerable<string> Candidates(string argument)
    {
        yield return argument;
        var colon = argument.LastIndexOf(':');
        if (colon > 0 && PageRangeParser.LooksLikeRange(argument[(colon + 1)..]))
        {
            yield return argument[..colon];
        }
    }

    /// <summary>
    ///     Decides whether a candidate path names the log file.
    /// </summary>
    /// <param name="logFile">The log file path.</param>
    /// <param name="candidate">The candidate path.</param>
    /// <returns><see langword="true"/> when both name one file; <see langword="false"/> for a malformed path.</returns>
    private bool NamesLogFile(string logFile, string candidate)
    {
        try
        {
            return !string.IsNullOrWhiteSpace(candidate) && PdfFile.NamesSameFile(Files, candidate, logFile);
        }
        catch (ArgumentException)
        {
            // A malformed path names no file; a malformed log path is reported when the log is opened
            return false;
        }
    }

    /// <summary>
    ///     Opens the log file for writing
    /// </summary>
    /// <param name="logFile">Log file path</param>
    /// <remarks>
    ///     The log is created with <see cref="Scope.CreateOrReplace"/>, which creates the missing folder and replaces
    ///     an existing log file when the new one is opened, so the previous log is kept when the open fails, and a link
    ///     at the log path is replaced as a name and never written through. The stream is an ordinary write stream, so
    ///     every entry that was flushed survives a crash.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the folder cannot be created or the file cannot be opened.
    /// </exception>
    private void OpenLogFile(string logFile)
    {
        try
        {
            // Open with AutoFlush enabled so log entries are immediately written to disk
            // even if the application terminates unexpectedly before Dispose is called
            _logWriter = new StreamWriter(Files.CreateOrReplace(logFile), new UTF8Encoding(false)) { AutoFlush = true };
        }
        // Only the exceptions that FileScope and the open stream document are wrapped with context, which Main then
        // reports as an expected 'Error:' line with exit code 1; a malformed path, such as one with a NUL character,
        // raises PathException (an ArgumentException). Anything else is a defect and must not be disguised.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            throw new InvalidOperationException($"Failed to open log file '{logFile}': {ex.Message}", ex);
        }
    }
    /// <summary>
    ///     Helper class for parsing command-line arguments
    /// </summary>
    private sealed class ArgumentParser
    {
        /// <summary>
        ///     Every option name the parser accepts; keep in step with <see cref="ParseArgument"/>.
        /// </summary>
        /// <remarks>
        ///     An option that takes a value must not swallow another option of the tool as that value
        ///     (for example <c>--log --silent</c>), so the next token is checked against this exact list.
        ///     Other values that start with <c>-</c> are still accepted.
        /// </remarks>
        private static readonly HashSet<string> KnownOptions = new(StringComparer.Ordinal)
        {
            "-v", "--version",
            "-?", "-h", "--help",
            "--silent",
            "--validate",
            "--log",
            "--results", "--result",
            "--depth"
        };

        /// <summary>
        ///     Gets a value indicating whether the version flag was specified.
        /// </summary>
        public bool Version { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the help flag was specified.
        /// </summary>
        public bool Help { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the silent flag was specified.
        /// </summary>
        public bool Silent { get; private set; }

        /// <summary>
        ///     Gets a value indicating whether the validate flag was specified.
        /// </summary>
        public bool Validate { get; private set; }

        /// <summary>
        ///     Gets the log file path.
        /// </summary>
        public string? LogFile { get; private set; }

        /// <summary>
        ///     Gets the validation results file path.
        /// </summary>
        public string? ResultsFile { get; private set; }

        /// <summary>
        ///     Gets the heading depth for markdown output.
        /// </summary>
        public int HeadingDepth { get; private set; } = 1;

        /// <summary>
        ///     Gets the command name, or null when no command was given.
        /// </summary>
        public string? Command { get; private set; }

        /// <summary>
        ///     Gets the arguments that follow the command name and are not global options.
        /// </summary>
        public List<string> CommandArguments { get; } = [];

        /// <summary>
        ///     Parses command-line arguments
        /// </summary>
        /// <param name="args">Command-line arguments.</param>
        public void ParseArguments(string[] args)
        {
            // Validate input
            ArgumentNullException.ThrowIfNull(args);

            int i = 0;
            while (i < args.Length)
            {
                var arg = args[i++];
                i = ParseArgument(arg, args, i);
            }
        }

        /// <summary>
        ///     Parses a single argument
        /// </summary>
        /// <param name="arg">Argument to parse</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <returns>Updated index</returns>
        private int ParseArgument(string arg, string[] args, int index)
        {
            switch (arg)
            {
                case "-v":
                case "--version":
                    Version = true;
                    return index;

                case "-?":
                case "-h":
                case "--help":
                    Help = true;
                    return index;

                case "--silent":
                    Silent = true;
                    return index;

                case "--validate":
                    Validate = true;
                    return index;

                case "--log":
                    LogFile = GetRequiredStringArgument(arg, args, index, "a filename argument");
                    return index + 1;

                case "--results":
                case "--result":
                    ResultsFile = GetRequiredStringArgument(arg, args, index, "a results filename argument");
                    return index + 1;

                case "--depth":
                    HeadingDepth = GetRequiredIntArgument(arg, args, index, "a heading depth argument", 1, 6);
                    return index + 1;

                default:
                    return ParseOther(arg, index);
            }
        }

        /// <summary>
        ///     Handles an argument that is not a global option: the command name, or an argument of the command
        /// </summary>
        /// <param name="arg">Argument to parse</param>
        /// <param name="index">Current index</param>
        /// <returns>Updated index</returns>
        /// <exception cref="ArgumentException">Thrown for an option when no command was given.</exception>
        private int ParseOther(string arg, int index)
        {
            // The first argument that is not an option is the command; everything after it belongs to the command
            if (Command == null && !arg.StartsWith('-'))
            {
                Command = arg;
                return index;
            }

            if (Command != null)
            {
                CommandArguments.Add(arg);
                return index;
            }

            // No parameter name: Program prints the message, which must not end in "(Parameter 'args')"
            throw new ArgumentException($"Unsupported argument '{arg}'");
        }

        /// <summary>
        ///     Gets a required string argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <param name="description">Description of what's required</param>
        /// <returns>Argument value</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when the value is missing or is one of the tool's own option names.
        /// </exception>
        private static string GetRequiredStringArgument(string arg, string[] args, int index, string description)
        {
            // A missing value, or another option of the tool in its place, is a missing value
            if (index >= args.Length || KnownOptions.Contains(args[index]))
            {
                throw new ArgumentException($"{arg} requires {description}");
            }

            return args[index];
        }

        /// <summary>
        ///     Gets a required integer argument value
        /// </summary>
        /// <param name="arg">Argument name</param>
        /// <param name="args">All arguments</param>
        /// <param name="index">Current index</param>
        /// <param name="description">Description of what's required</param>
        /// <param name="min">Minimum valid value (inclusive)</param>
        /// <param name="max">Maximum valid value (inclusive)</param>
        /// <returns>Argument value as an integer in [min, max]</returns>
        private static int GetRequiredIntArgument(string arg, string[] args, int index, string description, int min = 1, int max = int.MaxValue)
        {
            var value = GetRequiredStringArgument(arg, args, index, description);
            if (!int.TryParse(value, out var result) || result < min || result > max)
            {
                throw new ArgumentException($"{arg} requires an integer between {min} and {max} for {description}");
            }

            return result;
        }
    }

    /// <summary>
    ///     Writes a line of output to the console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The message to write.</param>
    /// <remarks>
    ///     Output is written to stdout. When <see cref="Silent"/> is <c>true</c>, stdout output is
    ///     suppressed, but the message is still written to the log file when one is open.
    /// </remarks>
    public void WriteLine(string message)
    {
        // Write to console unless silent mode is enabled
        if (!Silent)
        {
            Console.WriteLine(message);
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes an error message to the error console and log file (if logging is enabled).
    /// </summary>
    /// <param name="message">The error message to write.</param>
    /// <remarks>
    ///     <c>_hasErrors</c> is set to <c>true</c> unconditionally, so <see cref="ExitCode"/> will
    ///     return 1 regardless of whether <see cref="Silent"/> suppresses the console output.
    ///     Stderr output is suppressed when <see cref="Silent"/> is <c>true</c>, but the message
    ///     is still written to the log file when one is open.
    /// </remarks>
    public void WriteError(string message)
    {
        // Mark that we have encountered errors
        _hasErrors = true;

        // Write to error console unless silent mode is enabled
        if (!Silent)
        {
            var previousColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Error.WriteLine(message);
            Console.ForegroundColor = previousColor;
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Writes a warning message to the error console and log file (if logging is enabled), without making the run
    ///     fail.
    /// </summary>
    /// <param name="message">The warning message to write.</param>
    /// <remarks>
    ///     For diagnostics about the input that do not stop the command, such as the issues found while extracting
    ///     text. Unlike <see cref="WriteError"/> it does not mark the context as failed, so <see cref="ExitCode"/> is
    ///     unchanged. The message goes to stderr (never stdout, so redirected output stays clean), unless
    ///     <see cref="Silent"/> is <c>true</c>; it is still written to the log file when one is open.
    /// </remarks>
    public void WriteWarning(string message)
    {
        // Write to error console unless silent mode is enabled
        if (!Silent)
        {
            var previousColor = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Error.WriteLine(message);
            Console.ForegroundColor = previousColor;
        }

        // Write to log file if logging is enabled
        _logWriter?.WriteLine(message);
    }

    /// <summary>
    ///     Disposes resources used by the Context.
    /// </summary>
    public void Dispose()
    {
        // Close and dispose the log file writer if it exists
        _logWriter?.Dispose();
        _logWriter = null;

        // Release the file scope
        Files.Dispose();
    }
}
