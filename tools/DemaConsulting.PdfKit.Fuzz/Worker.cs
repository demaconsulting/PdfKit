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
using System.IO.MemoryMappedFiles;
using System.Security.Cryptography;
using System.Text;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     The exit codes a worker uses to tell the supervisor how it ended.
/// </summary>
internal static class ExitCodes
{
    /// <summary>The worker reached its deadline.</summary>
    public const int Done = 0;

    /// <summary>An input hung; it was saved.</summary>
    public const int Hang = 10;

    /// <summary>An input drove the heap past the limit; it was saved.</summary>
    public const int Heap = 11;
}

/// <summary>
///     The folder layout of the findings of one target.
/// </summary>
internal static class FindingsFolders
{
    /// <summary>Gets the folder of the saved findings.</summary>
    /// <param name="target">The target folder.</param>
    /// <returns>The folder.</returns>
    public static string Findings(string target) => Directory.CreateDirectory(Path.Combine(target, "findings")).FullName;

    /// <summary>Gets the corpus folder (inputs that reached new coverage).</summary>
    /// <param name="target">The target folder.</param>
    /// <returns>The folder.</returns>
    public static string Corpus(string target) => Directory.CreateDirectory(Path.Combine(target, "corpus")).FullName;

    /// <summary>Gets the folder of the transient files of the workers.</summary>
    /// <param name="target">The target folder.</param>
    /// <returns>The folder.</returns>
    public static string Work(string target) => Directory.CreateDirectory(Path.Combine(target, "work")).FullName;

    /// <summary>
    ///     Computes a short hash of a text or of bytes.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>Eight hexadecimal characters.</returns>
    public static string Hash(ReadOnlySpan<byte> data) => Convert.ToHexString(SHA256.HashData(data))[..8].ToLowerInvariant();

    /// <summary>
    ///     Computes a short hash of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>Eight hexadecimal characters.</returns>
    public static string Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));
}

/// <summary>
///     One fuzzing process: mutates inputs, runs them, keeps the ones that reach new code, and saves the ones that
///     break the contract.
/// </summary>
internal static class Worker
{
    private const int MaxCorpus = 4000;
    private const int MaxKeptPerSignature = 3;
    private const int MaxKeptSlow = 30;

    /// <summary>
    ///     Runs the worker until its deadline.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The exit code (see <see cref="ExitCodes"/>).</returns>
    public static int Run(FuzzOptions options)
    {
        var target = Targets.Find(options.Target);
        target.Prepare(new SeedContext(options.RepositoryRoot));
        var folder = options.TargetFolder;
        var findings = FindingsFolders.Findings(folder);
        var corpusFolder = FindingsFolders.Corpus(folder);
        var work = FindingsFolders.Work(folder);
        var seed = (options.Seed != 0 ? options.Seed : Environment.TickCount) ^ (Environment.ProcessId * 7919);
        var random = new Random(seed);
        Coverage.Initialize();

        var executor = new Executor(target, options.TimeoutMs, options.HeapMb);
        var mutator = new Mutator(random, target.PdfAware, target.Tokens, target.MaxInputBytes);
        var corpus = new List<byte[]>();
        var seeds = new List<byte[]>();
        var known = new HashSet<string>(StringComparer.Ordinal);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var stats = new Stats(Path.Combine(work, $"stats-{Environment.ProcessId}.txt"));

        using var current = new CurrentInput(Path.Combine(work, $"current-{Environment.ProcessId}.bin"), target.MaxInputBytes + 1024);

        void Evaluate(byte[] input, bool keep, string label)
        {
            current.Set(input);
            var result = executor.Execute(input);
            stats.Executions++;
            switch (result.Outcome)
            {
                case ExecOutcome.Hang:
                    SaveInput(findings, "hang", FindingsFolders.Hash(input), input, $"hang: no result within {options.TimeoutMs} ms ({label})");
                    stats.Write(corpus.Count, force: true);
                    Console.Error.WriteLine($"HANG {FindingsFolders.Hash(input)} ({label})");
                    Environment.Exit(ExitCodes.Hang);
                    return;
                case ExecOutcome.HeapLimit:
                    SaveInput(findings, "heap", FindingsFolders.Hash(input), input, $"heap: managed heap above {options.HeapMb} MiB ({label})");
                    stats.Write(corpus.Count, force: true);
                    Console.Error.WriteLine($"HEAP {FindingsFolders.Hash(input)} ({label})");
                    Environment.Exit(ExitCodes.Heap);
                    return;
            }

            foreach (var violation in result.Violations)
            {
                var signature = violation.Signature;
                counts.TryGetValue(signature, out var seen);
                counts[signature] = seen + 1;
                if (seen < MaxKeptPerSignature)
                {
                    var hash = FindingsFolders.Hash(signature);
                    SaveInput(findings, violation.Kind, hash, input, $"{signature}\r\nsite: {violation.Site}\r\n\r\n{violation.Exception}", seen);
                    stats.Findings++;
                }
            }

            if (result.Elapsed.TotalMilliseconds > options.SlowMs && stats.Slow < MaxKeptSlow)
            {
                stats.Slow++;
                SaveInput(findings, "slow", $"{(int)result.Elapsed.TotalMilliseconds}ms-{FindingsFolders.Hash(input)}", input, $"slow: {result.Elapsed.TotalMilliseconds:F0} ms ({label}); {string.Join("; ", result.SlowSites)}");
            }

            if (result.AllocatedBytes > (long)options.AllocMb * 1024 * 1024 && stats.Heavy < MaxKeptSlow)
            {
                stats.Heavy++;
                SaveInput(findings, "alloc", $"{result.AllocatedBytes / 1024 / 1024}mb-{FindingsFolders.Hash(input)}", input, $"alloc: {result.AllocatedBytes / 1024 / 1024} MiB allocated ({label})");
            }

            var interesting = Coverage.HasNewCoverage();
            if (interesting && keep && corpus.Count < MaxCorpus)
            {
                corpus.Add(input);
                var name = FindingsFolders.Hash(input);
                if (known.Add(name))
                {
                    File.WriteAllBytes(Path.Combine(corpusFolder, name + ".bin"), input);
                }
            }
        }

        // Seeds first, then whatever the other workers and earlier runs left in the corpus folder.
        foreach (var input in target.Seeds(new SeedContext(options.RepositoryRoot)))
        {
            var trimmed = input.Length > target.MaxInputBytes ? input[..target.MaxInputBytes] : input;
            seeds.Add(trimmed);
            corpus.Add(trimmed);
            Evaluate(trimmed, keep: false, "seed");
        }

        if (corpus.Count == 0)
        {
            corpus.Add([]);
        }

        var lastImport = Stopwatch.StartNew();
        ImportCorpus(corpusFolder, known, corpus, Evaluate);
        var deadline = new DateTime(options.DeadlineTicks, DateTimeKind.Utc);
        while (DateTime.UtcNow < deadline)
        {
            var parent = PickParent(random, corpus, seeds);
            var child = mutator.Mutate(parent, corpus);
            Evaluate(child, keep: true, "mutation");
            stats.Write(corpus.Count);
            if (lastImport.ElapsedMilliseconds > 4000)
            {
                lastImport.Restart();
                ImportCorpus(corpusFolder, known, corpus, Evaluate);
            }
        }

        stats.Write(corpus.Count, force: true);
        return ExitCodes.Done;
    }

    private static byte[] PickParent(Random random, List<byte[]> corpus, List<byte[]> seeds)
    {
        var roll = random.Next(10);
        if (roll < 5 || corpus.Count < 4)
        {
            return corpus[random.Next(corpus.Count)];
        }

        if (roll < 8)
        {
            return corpus[Math.Max(0, corpus.Count - 1 - random.Next(Math.Min(corpus.Count, 32)))];
        }

        return seeds.Count > 0 ? seeds[random.Next(seeds.Count)] : corpus[random.Next(corpus.Count)];
    }

    private static void ImportCorpus(string folder, HashSet<string> known, List<byte[]> corpus, Action<byte[], bool, string> evaluate)
    {
        foreach (var file in Directory.EnumerateFiles(folder, "*.bin"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (!known.Add(name) || corpus.Count >= MaxCorpus)
            {
                continue;
            }

            byte[] data;
            try
            {
                data = File.ReadAllBytes(file);
            }
            catch (IOException)
            {
                continue;
            }

            corpus.Add(data);
            evaluate(data, false, "import");
        }
    }

    private static void SaveInput(string folder, string kind, string hash, byte[] input, string description, int index = 0)
    {
        var baseName = $"{Sanitize(kind)}-{Sanitize(hash)}";
        var suffix = index == 0 ? string.Empty : "-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        try
        {
            File.WriteAllBytes(Path.Combine(folder, baseName + suffix + ".bin"), input);
            if (index == 0)
            {
                File.WriteAllText(Path.Combine(folder, baseName + ".txt"), description + Environment.NewLine);
            }
        }
        catch (IOException)
        {
            // Another worker is writing the same finding at the same time; one copy is enough
        }
    }

    private static string Sanitize(string text) => new(text.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());

    /// <summary>
    ///     The counters of a worker, written to a file for the supervisor.
    /// </summary>
    private sealed class Stats(string path)
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _lastWrite = -10_000;

        public long Executions { get; set; }

        public int Findings { get; set; }

        public int Slow { get; set; }

        public int Heavy { get; set; }

        public void Write(int corpus, bool force = false)
        {
            if (!force && _clock.ElapsedMilliseconds - _lastWrite < 2000)
            {
                return;
            }

            _lastWrite = _clock.ElapsedMilliseconds;
            File.WriteAllText(path, $"execs={Executions}\r\nedges={Coverage.Edges}\r\ncorpus={corpus}\r\nfindings={Findings}\r\nslow={Slow}\r\nheavy={Heavy}\r\nseconds={_clock.Elapsed.TotalSeconds:F0}\r\n");
        }
    }

    /// <summary>
    ///     The input that is running, in a memory-mapped file the supervisor can read after a fatal crash.
    /// </summary>
    private sealed class CurrentInput : IDisposable
    {
        private readonly MemoryMappedFile _file;
        private readonly MemoryMappedViewAccessor _view;
        private readonly int _capacity;

        public CurrentInput(string path, int capacity)
        {
            _capacity = capacity;
            _file = MemoryMappedFile.CreateFromFile(path, FileMode.Create, null, capacity + 8, MemoryMappedFileAccess.ReadWrite);
            _view = _file.CreateViewAccessor();
        }

        public void Set(byte[] data)
        {
            if (data.Length > _capacity)
            {
                return;
            }

            _view.WriteArray(8, data, 0, data.Length);
            _view.Write(0, data.Length);
        }

        public void Dispose()
        {
            _view.Dispose();
            _file.Dispose();
        }

        public static byte[] Read(string path)
        {
            var all = File.ReadAllBytes(path);
            var length = BitConverter.ToInt32(all, 0);
            return length < 0 || length > all.Length - 8 ? [] : all.AsSpan(8, length).ToArray();
        }
    }

    /// <summary>
    ///     Reads the input that a crashed worker was running.
    /// </summary>
    /// <param name="path">The current-input file of the worker.</param>
    /// <returns>The input.</returns>
    public static byte[] ReadCurrent(string path) => CurrentInput.Read(path);
}
