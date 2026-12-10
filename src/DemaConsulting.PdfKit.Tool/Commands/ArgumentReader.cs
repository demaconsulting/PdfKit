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

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     Reads the arguments of one command into positional arguments, options with values, and flags.
/// </summary>
/// <remarks>
///     Each command declares the options it accepts as specifications such as <c>--output|-o</c>: the first name is
///     the canonical name that the getters use, and the others are aliases. A value option takes the next argument
///     as its value and may be repeated; a flag takes no value. Anything else that starts with <c>-</c> is an
///     unsupported option, so a mistyped option never becomes a file name. The reader performs no file-system access.
/// </remarks>
internal sealed class ArgumentReader
{
    /// <summary>
    ///     The values of each value option, by canonical name, in the order given.
    /// </summary>
    private readonly Dictionary<string, List<string>> _values = new(StringComparer.Ordinal);

    /// <summary>
    ///     The canonical names of the flags that were given.
    /// </summary>
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);

    /// <summary>
    ///     The positional arguments, in order.
    /// </summary>
    private readonly List<string> _positionals = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="ArgumentReader"/> class.
    /// </summary>
    private ArgumentReader()
    {
    }

    /// <summary>
    ///     Gets the arguments that are not options or option values, in order.
    /// </summary>
    public IReadOnlyList<string> Positionals => _positionals;

    /// <summary>
    ///     Parses the arguments of a command.
    /// </summary>
    /// <param name="command">The name of the command, for error messages.</param>
    /// <param name="args">The arguments that follow the command name.</param>
    /// <param name="valueOptions">The specifications of the options that take a value, such as <c>--output|-o</c>.</param>
    /// <param name="flagOptions">The specifications of the options that take no value, such as <c>--raw</c>.</param>
    /// <returns>The parsed arguments.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when an option is not supported by the command or a value option has no value.
    /// </exception>
    public static ArgumentReader Parse(
        string command,
        IReadOnlyList<string> args,
        IReadOnlyCollection<string> valueOptions,
        IReadOnlyCollection<string> flagOptions)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(valueOptions);
        ArgumentNullException.ThrowIfNull(flagOptions);

        // Map every name and alias to its canonical name
        var valueNames = BuildNameMap(valueOptions);
        var flagNames = BuildNameMap(flagOptions);

        var reader = new ArgumentReader();
        var index = 0;
        while (index < args.Count)
        {
            var arg = args[index++];
            if (valueNames.TryGetValue(arg, out var valueName))
            {
                // A value option consumes the next argument, which must not be another option of the command
                if (index >= args.Count || valueNames.ContainsKey(args[index]) || flagNames.ContainsKey(args[index]))
                {
                    throw new ArgumentException($"{arg} requires a value");
                }

                if (!reader._values.TryGetValue(valueName, out var values))
                {
                    values = [];
                    reader._values[valueName] = values;
                }

                values.Add(args[index++]);
            }
            else if (flagNames.TryGetValue(arg, out var flagName))
            {
                reader._flags.Add(flagName);
            }
            else if (arg.Length > 1 && arg[0] == '-')
            {
                throw new ArgumentException($"Unsupported option '{arg}' for command '{command}'");
            }
            else
            {
                reader._positionals.Add(arg);
            }
        }

        return reader;
    }

    /// <summary>
    ///     Gets the value of an option, or the last value when the option was repeated.
    /// </summary>
    /// <param name="name">The canonical name of the option, such as <c>--output</c>.</param>
    /// <returns>The value, or <see langword="null"/> when the option was not given.</returns>
    public string? GetValue(string name) =>
        _values.TryGetValue(name, out var values) ? values[^1] : null;

    /// <summary>
    ///     Gets every value of a repeatable option, in the order given.
    /// </summary>
    /// <param name="name">The canonical name of the option, such as <c>--set</c>.</param>
    /// <returns>The values; empty when the option was not given.</returns>
    public IReadOnlyList<string> GetValues(string name) =>
        _values.TryGetValue(name, out var values) ? values : [];

    /// <summary>
    ///     Determines whether a flag was given.
    /// </summary>
    /// <param name="name">The canonical name of the flag, such as <c>--raw</c>.</param>
    /// <returns><see langword="true"/> when the flag was given; otherwise <see langword="false"/>.</returns>
    public bool HasFlag(string name) => _flags.Contains(name);

    /// <summary>
    ///     Requires exactly one positional argument, the input file.
    /// </summary>
    /// <param name="command">The name of the command, for the error message.</param>
    /// <returns>The input file path.</returns>
    /// <exception cref="ArgumentException">Thrown when there is not exactly one positional argument.</exception>
    public string RequireSingleInput(string command)
    {
        if (_positionals.Count != 1)
        {
            throw new ArgumentException($"Command '{command}' requires exactly one input file");
        }

        return _positionals[0];
    }

    /// <summary>
    ///     Builds the map from every name and alias of a list of specifications to the canonical name.
    /// </summary>
    /// <param name="specifications">The specifications, such as <c>--output|-o</c>.</param>
    /// <returns>The map.</returns>
    private static Dictionary<string, string> BuildNameMap(IReadOnlyCollection<string> specifications)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var specification in specifications)
        {
            var names = specification.Split('|');
            foreach (var name in names)
            {
                map[name] = names[0];
            }
        }

        return map;
    }
}
