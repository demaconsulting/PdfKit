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

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Reproduces a finding from a saved input, and writes the seeds of a target to a folder.
/// </summary>
internal static class Repro
{
    /// <summary>
    ///     Runs one input through a target and prints what happened.
    /// </summary>
    /// <param name="targetName">The target.</param>
    /// <param name="file">The input file.</param>
    /// <param name="args">Options: <c>--timeout-ms</c>, <c>--repo</c>, <c>--hold</c> (keep a hung process alive for a stack dump).</param>
    /// <returns>0 when the input is clean, 1 when it violates the contract, hangs, or exhausts memory.</returns>
    public static int Run(string targetName, string file, IReadOnlyList<string> args)
    {
        Coverage.Initialize();
        var target = Targets.Find(targetName);
        target.Prepare(new SeedContext(RepoOf(args)));
        var timeout = 5000;
        bool hold;
        hold = args.Contains("--hold");
        var at = args.ToList().IndexOf("--timeout-ms");
        if (at >= 0 && at + 1 < args.Count)
        {
            timeout = int.Parse(args[at + 1], CultureInfo.InvariantCulture);
        }

        var input = File.ReadAllBytes(file);
        var executor = new Executor(target, timeout, 4096);
        var result = executor.Execute(input);
        Console.WriteLine($"outcome: {result.Outcome}; {result.Elapsed.TotalMilliseconds:F0} ms; allocated {result.AllocatedBytes / 1024 / 1024} MiB");
        foreach (var slow in result.SlowSites)
        {
            Console.WriteLine($"SLOW {slow}");
        }

        foreach (var violation in result.Violations)
        {
            Console.WriteLine($"VIOLATION {violation.Signature}");
            Console.WriteLine(violation.Exception);
            Console.WriteLine();
        }

        if (result.Outcome == ExecOutcome.Hang && hold)
        {
            Console.WriteLine($"process {Environment.ProcessId} is hung; take a stack with 'dotnet-stack report -p {Environment.ProcessId}'. Waiting 10 minutes.");
            Thread.Sleep(TimeSpan.FromMinutes(10));
        }

        return result.Outcome == ExecOutcome.Completed && result.Violations.Count == 0 ? 0 : 1;
    }

    private static string RepoOf(IReadOnlyList<string> args)
    {
        var at = args.ToList().IndexOf("--repo");
        return at >= 0 && at + 1 < args.Count ? Path.GetFullPath(args[at + 1]) : string.Empty;
    }

    /// <summary>
    ///     Shrinks an input while it keeps the same violation (or, with <c>--slow-ms</c>, keeps taking that long), by
    ///     removing ever smaller chunks, and writes the result next to the input with the extension <c>.min</c>.
    /// </summary>
    /// <param name="targetName">The target.</param>
    /// <param name="file">The input file.</param>
    /// <param name="args">Options: <c>--slow-ms</c> (the input is bad when it takes at least this long), <c>--timeout-ms</c>, and <c>--repo</c>.</param>
    /// <returns>0 when the input was shrunk, 1 when it is not bad to begin with.</returns>
    public static int Minimize(string targetName, string file, IReadOnlyList<string> args)
    {
        Coverage.Initialize();
        var target = Targets.Find(targetName);
        target.Prepare(new SeedContext(RepoOf(args)));
        var list = args.ToList();
        var slowAt = list.IndexOf("--slow-ms");
        var slowMs = slowAt >= 0 ? int.Parse(list[slowAt + 1], CultureInfo.InvariantCulture) : 0;
        var timeoutAt = list.IndexOf("--timeout-ms");
        var timeout = timeoutAt >= 0 ? int.Parse(list[timeoutAt + 1], CultureInfo.InvariantCulture) : 20000;
        var executor = new Executor(target, timeout, 4096);
        var current = File.ReadAllBytes(file);
        var first = executor.Execute(current);

        // A candidate is bad in the same way as the original: the same kind of outcome (a hang stays a hang, a heap
        // overrun a heap overrun), the same violation (its signature holds the kind, the call, the exception type
        // with the code of a PdfException, and the top frames, that is the throw site), or, for a slow input, the
        // same slowness
        var signature = first.Violations.FirstOrDefault()?.Signature;
        bool IsBad(byte[] candidate)
        {
            var result = executor.Execute(candidate);
            if (first.Outcome != ExecOutcome.Completed)
            {
                return result.Outcome == first.Outcome;
            }

            if (signature != null)
            {
                return result.Outcome == ExecOutcome.Completed && result.Violations.Any(v => v.Signature == signature);
            }

            return slowMs > 0 && result.Outcome == ExecOutcome.Completed && result.Elapsed.TotalMilliseconds >= slowMs;
        }

        if (!IsBad(current))
        {
            Console.WriteLine("The input is not bad (no violation, hang, or slow run).");
            return 1;
        }

        for (var chunk = Math.Max(1, current.Length / 2); chunk >= 1; chunk /= 2)
        {
            var offset = 0;
            while (offset < current.Length)
            {
                var length = Math.Min(chunk, current.Length - offset);
                byte[] candidate = [.. current.AsSpan(0, offset), .. current.AsSpan(offset + length)];
                if (IsBad(candidate))
                {
                    current = candidate;
                }
                else
                {
                    offset += length;
                }
            }

            if (chunk == 1)
            {
                break;
            }
        }

        File.WriteAllBytes(file + ".min", current);
        Console.WriteLine($"{current.Length} bytes written to {file}.min");
        return 0;
    }

    /// <summary>
    ///     Writes the seeds of a target to a folder.
    /// </summary>
    /// <param name="targetName">The target.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="args">Options: <c>--repo</c>.</param>
    /// <returns>0.</returns>
    public static int WriteSeeds(string targetName, string folder, IReadOnlyList<string> args)
    {
        var target = Targets.Find(targetName);
        var repo = args.Count >= 2 && args[0] == "--repo" ? args[1] : string.Empty;
        Directory.CreateDirectory(folder);
        var index = 0;
        foreach (var seed in target.Seeds(new SeedContext(repo)))
        {
            File.WriteAllBytes(Path.Combine(folder, $"seed-{index++:D3}.bin"), seed);
        }

        Console.WriteLine($"{index} seeds written to {folder}");
        return 0;
    }
}
