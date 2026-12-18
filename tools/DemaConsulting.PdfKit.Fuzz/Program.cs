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

using System.Globalization;
using System.Runtime.Loader;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     The settings of one fuzzing run, read from the command line.
/// </summary>
internal sealed class FuzzOptions
{
    /// <summary>Gets the name of the target to fuzz.</summary>
    public string Target { get; init; } = string.Empty;

    /// <summary>Gets the wall-clock minutes to fuzz for.</summary>
    public double Minutes { get; init; } = 15;

    /// <summary>Gets the hard time limit of one input in milliseconds.</summary>
    public int TimeoutMs { get; init; } = 5000;

    /// <summary>Gets the time above which an input that completed is recorded as slow, in milliseconds.</summary>
    public int SlowMs { get; init; } = 1000;

    /// <summary>Gets the managed heap size in MiB above which the run of an input is recorded as unbounded memory.</summary>
    public int HeapMb { get; init; } = 2048;

    /// <summary>Gets the bytes allocated by one input, in MiB, above which the input is recorded as heavy.</summary>
    public int AllocMb { get; init; } = 3072;

    /// <summary>Gets the random seed (0 chooses one from the clock).</summary>
    public int Seed { get; init; }

    /// <summary>Gets the number of worker processes.</summary>
    public int Workers { get; init; } = 1;

    /// <summary>Gets the folder that receives the findings and the corpus of every target.</summary>
    public string FindingsRoot { get; init; } = Path.Combine(Path.GetTempPath(), "pdfkit-fuzz-findings");

    /// <summary>Gets the root of the repository, to find the test fixtures; empty to search from the program folder.</summary>
    public string RepositoryRoot { get; init; } = string.Empty;

    /// <summary>Gets the UTC time at which a worker stops, as ticks (0 when not a worker).</summary>
    public long DeadlineTicks { get; init; }

    /// <summary>Gets a value indicating whether the process is a worker run by the supervisor.</summary>
    public bool IsWorker { get; init; }

    /// <summary>Gets the number of hangs or crashes after which the supervisor stops the target.</summary>
    public int StopAfterFatal { get; init; } = 3;

    /// <summary>Gets the folder of the findings of this target.</summary>
    public string TargetFolder => Path.Combine(FindingsRoot, Target);

    /// <summary>
    ///     Parses the options that follow the command and the target.
    /// </summary>
    /// <param name="target">The target name.</param>
    /// <param name="args">The remaining arguments.</param>
    /// <returns>The options.</returns>
    public static FuzzOptions Parse(string target, IReadOnlyList<string> args)
    {
        var minutes = 15.0;
        var timeout = 5000;
        var slow = 1000;
        var heap = 2048;
        var alloc = 3072;
        var seed = 0;
        var workers = 1;
        var findings = Path.Combine(Path.GetTempPath(), "pdfkit-fuzz-findings");
        var repo = string.Empty;
        long deadline = 0;
        var worker = false;
        var stopAfter = 3;
        var queue = new Queue<string>(args);
        while (queue.Count > 0)
        {
            var name = queue.Dequeue();
            if (name == "--worker")
            {
                worker = true;
                continue;
            }

            if (queue.Count == 0)
            {
                throw new ArgumentException($"Missing value for '{name}'.");
            }

            var value = queue.Dequeue();
            switch (name)
            {
                case "--minutes": minutes = double.Parse(value, CultureInfo.InvariantCulture); break;
                case "--timeout-ms": timeout = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--slow-ms": slow = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--heap-mb": heap = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--alloc-mb": alloc = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--seed": seed = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--workers": workers = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--findings": findings = Path.GetFullPath(value); break;
                case "--repo": repo = Path.GetFullPath(value); break;
                case "--deadline": deadline = long.Parse(value, CultureInfo.InvariantCulture); break;
                case "--stop-after-fatal": stopAfter = int.Parse(value, CultureInfo.InvariantCulture); break;
                default: throw new ArgumentException($"Unknown option '{name}'.");
            }
        }

        return new FuzzOptions
        {
            Target = target,
            Minutes = minutes,
            TimeoutMs = timeout,
            SlowMs = slow,
            HeapMb = heap,
            AllocMb = alloc,
            Seed = seed,
            Workers = workers,
            FindingsRoot = findings,
            RepositoryRoot = repo,
            DeadlineTicks = deadline,
            IsWorker = worker,
            StopAfterFatal = stopAfter,
        };
    }
}

/// <summary>
///     The entry point of the fuzzing harness.
/// </summary>
internal static class Program
{
    /// <summary>
    ///     Runs the harness.
    /// </summary>
    /// <param name="args">The command line: <c>list</c>, <c>run &lt;target&gt;</c>, or <c>repro &lt;target&gt; &lt;file&gt;</c>.</param>
    /// <returns>0 when clean, 1 when findings exist, 2 for a usage error.</returns>
    public static int Main(string[] args)
    {
        // The SharpFuzz.Common assembly that instrumented assemblies reference is copied next to the program but is not
        // listed in its dependency file, so it is loaded from the program folder on demand.
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            var path = Path.Combine(AppContext.BaseDirectory, name.Name + ".dll");
            return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        };

        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            Usage();
            return args.Length == 0 ? 2 : 0;
        }

        try
        {
            switch (args[0])
            {
                case "list":
                    foreach (var target in Targets.All)
                    {
                        Console.WriteLine($"{target.Name,-10} {target.Description}");
                    }

                    return 0;
                case "run" when args.Length >= 2:
                    {
                        var options = FuzzOptions.Parse(args[1], args.Skip(2).ToList());
                        return options.IsWorker ? Worker.Run(options) : Supervisor.Run(options);
                    }

                case "repro" when args.Length >= 3:
                    return Repro.Run(args[1], args[2], args.Skip(3).ToList());
                case "minimize" when args.Length >= 3:
                    return Repro.Minimize(args[1], args[2], args.Skip(3).ToList());
                case "seeds" when args.Length >= 3:
                    return Repro.WriteSeeds(args[1], args[2], args.Skip(3).ToList());
                default:
                    Usage();
                    return 2;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            Console.Error.WriteLine(ex is ArgumentException ? ex.Message : "Invalid option value: " + ex.Message);
            Usage();
            return 2;
        }
    }

    /// <summary>
    ///     Prints the usage text.
    /// </summary>
    private static void Usage()
    {
        Console.WriteLine("""
            DemaConsulting.PdfKit.Fuzz - fuzzing harness for the untrusted-input parsers of PdfKit

            Usage:
              list                          List the targets.
              run <target> [options]        Fuzz a target (supervises worker processes).
              repro <target> <file>         Run one input through a target and print the result (--timeout-ms, --repo, --hold).
              minimize <target> <file>      Shrink an input that keeps its violation (--slow-ms <n> for slow inputs); writes <file>.min.
              seeds <target> <folder>       Write the seed inputs of a target to a folder.

            Options of run:
              --minutes <n>        Wall-clock minutes to fuzz (default 15).
              --workers <n>        Parallel worker processes sharing one corpus (default 1).
              --timeout-ms <n>     Hard time limit of one input (default 5000).
              --slow-ms <n>        Record inputs slower than this as slow (default 1000).
              --heap-mb <n>        Managed heap that counts as unbounded memory (default 2048).
              --alloc-mb <n>       Bytes allocated by one input that count as heavy (default 3072).
              --seed <n>           Random seed (default: from the clock).
              --findings <dir>     Findings and corpus folder (default: %TEMP%\pdfkit-fuzz-findings).
              --repo <dir>         Repository root, to find the test fixtures (default: searched from the program).
              --stop-after-fatal <n>  Stop the target after n hangs or crashes (default 3).
            """);
    }
}
