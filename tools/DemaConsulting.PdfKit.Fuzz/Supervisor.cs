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

using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Runs worker processes for a target, restarts them after a hang, a memory blow-up, or a fatal crash (such as a
///     stack overflow, which no handler can catch), and saves what the crashed worker was running.
/// </summary>
internal static class Supervisor
{
    /// <summary>
    ///     Fuzzes a target for the configured time.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>0 when no finding was saved, 1 otherwise.</returns>
    public static int Run(FuzzOptions options)
    {
        Targets.Find(options.Target);
        var folder = options.TargetFolder;
        Directory.CreateDirectory(folder);
        var deadline = DateTime.UtcNow.AddMinutes(options.Minutes);
        var fatal = 0;
        long executions = 0;
        var edges = 0;
        var corpus = 0;
        var gate = new object();
        var startedAt = DateTime.UtcNow;
        Console.WriteLine($"[{options.Target}] fuzzing for {options.Minutes} min with {options.Workers} worker(s); findings in {folder}");

        var tasks = Enumerable.Range(0, options.Workers).Select(index => Task.Run(() =>
        {
            var round = 0;
            while (DateTime.UtcNow < deadline)
            {
                lock (gate)
                {
                    if (fatal >= options.StopAfterFatal)
                    {
                        return;
                    }
                }

                var outcome = RunWorker(options, deadline, index * 1000 + round++);
                lock (gate)
                {
                    executions += outcome.Executions;
                    edges = Math.Max(edges, outcome.Edges);
                    corpus = Math.Max(corpus, outcome.Corpus);
                    if (outcome.Fatal)
                    {
                        fatal++;
                    }
                }
            }
        })).ToArray();
        Task.WaitAll(tasks);

        var findings = Directory.Exists(Path.Combine(folder, "findings"))
            ? Directory.GetFiles(Path.Combine(folder, "findings"), "*.txt").Length
            : 0;
        var elapsed = DateTime.UtcNow - startedAt;
        var summary = $"[{options.Target}] {executions} executions in {elapsed.TotalMinutes:F1} min ({executions / Math.Max(1, elapsed.TotalSeconds):F0}/s); coverage {(Coverage.Enabled ? "on" : "see worker")}, edges {edges}, corpus {corpus}; fatal {fatal}; finding files {findings}";
        Console.WriteLine(summary);
        File.AppendAllText(Path.Combine(folder, "summary.txt"), summary + Environment.NewLine);
        return findings > 0 ? 1 : 0;
    }

    private sealed record WorkerOutcome(long Executions, int Edges, int Corpus, bool Fatal);

    private static WorkerOutcome RunWorker(FuzzOptions options, DateTime deadline, int round)
    {
        var (file, prefix) = HostCommand();
        var arguments = new List<string>(prefix)
        {
            "run", options.Target, "--worker",
            "--deadline", deadline.Ticks.ToString(CultureInfo.InvariantCulture),
            "--timeout-ms", options.TimeoutMs.ToString(CultureInfo.InvariantCulture),
            "--slow-ms", options.SlowMs.ToString(CultureInfo.InvariantCulture),
            "--heap-mb", options.HeapMb.ToString(CultureInfo.InvariantCulture),
            "--alloc-mb", options.AllocMb.ToString(CultureInfo.InvariantCulture),
            "--seed", (options.Seed == 0 ? 0 : options.Seed + round).ToString(CultureInfo.InvariantCulture),
            "--findings", options.FindingsRoot,
        };
        if (options.RepositoryRoot.Length > 0)
        {
            arguments.AddRange(["--repo", options.RepositoryRoot]);
        }

        var start = new ProcessStartInfo(file)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var error = new StringBuilder();
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data != null && error.Length < 65536)
            {
                error.AppendLine(e.Data);
            }
        };
        process.OutputDataReceived += (_, _) => { };
        process.BeginErrorReadLine();
        process.BeginOutputReadLine();

        // A worker that has not ended well after the deadline (plus the time limit of an input) is stuck beyond what
        // its own watchdog can handle, so it is killed here.
        var hard = deadline.AddMilliseconds(options.TimeoutMs * 3 + 20_000) - DateTime.UtcNow;
        if (!process.WaitForExit(hard > TimeSpan.Zero ? hard : TimeSpan.FromSeconds(20)))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }

        process.WaitForExit();
        var pid = process.Id;
        var code = process.ExitCode;
        var work = FindingsFolders.Work(options.TargetFolder);
        var statsPath = Path.Combine(work, $"stats-{pid}.txt");
        var stats = ReadStats(statsPath);
        var fatal = false;
        var currentPath = Path.Combine(work, $"current-{pid}.bin");
        if (code is not (ExitCodes.Done or ExitCodes.Hang or ExitCodes.Heap))
        {
            fatal = true;
            SaveCrash(options, code, error.ToString(), currentPath);
        }
        else if (code != ExitCodes.Done)
        {
            fatal = true;
            Console.WriteLine($"[{options.Target}] worker {pid} ended with {(code == ExitCodes.Hang ? "a hang" : "a heap overrun")}; input saved");
        }

        TryDelete(currentPath);
        TryDelete(statsPath);
        return new WorkerOutcome(stats.GetValueOrDefault("execs"), (int)stats.GetValueOrDefault("edges"), (int)stats.GetValueOrDefault("corpus"), fatal);
    }

    private static void SaveCrash(FuzzOptions options, int code, string stderr, string currentPath)
    {
        var findings = FindingsFolders.Findings(options.TargetFolder);
        var frames = stderr.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("at ", StringComparison.Ordinal)).Take(4).ToList();
        var signature = frames.Count > 0 ? string.Join('|', frames) : $"exit-{code}";
        var hash = FindingsFolders.Hash(signature);
        var input = File.Exists(currentPath) ? Worker.ReadCurrent(currentPath) : [];
        var name = $"crash-{hash}";
        var existing = Directory.GetFiles(findings, name + "*.bin").Length;
        if (existing < 3)
        {
            File.WriteAllBytes(Path.Combine(findings, name + (existing == 0 ? string.Empty : "-" + existing.ToString(CultureInfo.InvariantCulture)) + ".bin"), input);
        }

        if (existing == 0)
        {
            File.WriteAllText(Path.Combine(findings, name + ".txt"), $"crash: exit code 0x{code:X8}\r\n{signature}\r\n\r\n{stderr}");
        }

        Console.WriteLine($"[{options.Target}] worker crashed with exit code 0x{code:X8}; input saved as {name}");
    }

    private static Dictionary<string, long> ReadStats(string path)
    {
        var result = new Dictionary<string, long>();
        try
        {
            foreach (var line in File.ReadAllLines(path))
            {
                var parts = line.Split('=');
                if (parts.Length == 2 && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                {
                    result[parts[0]] = value;
                }
            }
        }
        catch (IOException)
        {
            // No statistics: the worker ended before it wrote any.
        }

        return result;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Left behind; the next run overwrites it.
        }
    }

    private static (string File, List<string> Prefix) HostCommand()
    {
        var host = Environment.ProcessPath!;
        var name = Path.GetFileNameWithoutExtension(host);
        return string.Equals(name, "dotnet", StringComparison.OrdinalIgnoreCase)
            ? (host, [Environment.GetCommandLineArgs()[0]])
            : (host, []);
    }
}
