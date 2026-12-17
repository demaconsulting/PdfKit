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
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     Dispatches the PDF command named on the command line to the unit that implements it.
/// </summary>
/// <remarks>
///     An expected failure of a command (invalid arguments, a missing or malformed file, a wrong password, a file that
///     cannot be written) is reported through <see cref="Context.WriteError"/> as <c>Error: {message}</c>, so
///     <c>--silent</c> and <c>--log</c> apply to it and the exit code is 1. Any other exception propagates.
/// </remarks>
internal static class CommandDispatcher
{
    /// <summary>
    ///     The commands by name, in the order the help lists them.
    /// </summary>
    private static readonly (string Name, Action<Context, IReadOnlyList<string>> Run)[] Commands =
    [
        (InfoCommand.Name, InfoCommand.Run),
        (TextCommand.Name, TextCommand.Run),
        (StructureCommand.Name, StructureCommand.Run),
        (MergeCommand.Name, MergeCommand.Run),
        (PagesCommand.Name, PagesCommand.Run),
        (MetadataCommand.Name, MetadataCommand.Run),
        (DecryptCommand.Name, DecryptCommand.Run),
        (VerifyCommand.Name, VerifyCommand.Run),
        (CheckUaCommand.Name, CheckUaCommand.Run),
        (CheckPdfACommand.Name, CheckPdfACommand.Run)
    ];

    /// <summary>
    ///     Gets the names of the commands, in the order the help lists them.
    /// </summary>
    public static IReadOnlyList<string> CommandNames { get; } = [.. Commands.Select(command => command.Name)];

    /// <summary>
    ///     Runs the command that the context names.
    /// </summary>
    /// <param name="context">The context with the command name and its arguments.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the context names no command.</exception>
    public static void Run(Context context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Command == null)
        {
            throw new InvalidOperationException("The context names no command");
        }

        ConfigureConsoleEncoding();
        try
        {
            var command = Commands.FirstOrDefault(entry => entry.Name == context.Command);
            if (command.Run == null)
            {
                throw new ArgumentException(
                    $"Unknown command '{context.Command}'; the commands are {string.Join(", ", CommandNames)}");
            }

            command.Run(context, context.CommandArguments);
        }
        catch (Exception ex) when (Program.IsExpectedError(ex))
        {
            context.WriteError($"Error: {ex.Message}");
        }
    }

    /// <summary>
    ///     Makes the console write UTF-8 without a byte order mark, so that document text (titles, text of pages,
    ///     signer names) is shown correctly on a Windows console and in redirected output.
    /// </summary>
    /// <remarks>
    ///     Only the encoding of the console streams changes; a writer installed with <see cref="Console.SetOut"/>
    ///     is left as it is, and the <c>--log</c> file is always UTF-8. A host that has no console to configure
    ///     (the setter throws <see cref="IOException"/>) keeps its encoding.
    /// </remarks>
    private static void ConfigureConsoleEncoding()
    {
        try
        {
            Console.OutputEncoding = new UTF8Encoding(false);
        }
        catch (IOException)
        {
            // No console to configure: keep the encoding the host has
        }
    }
}
