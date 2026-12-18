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

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     How an input ended.
/// </summary>
internal enum ExecOutcome
{
    /// <summary>The target returned (possibly with contract violations).</summary>
    Completed,

    /// <summary>The input did not finish within the time limit.</summary>
    Hang,

    /// <summary>The managed heap stayed above the limit.</summary>
    HeapLimit,
}

/// <summary>
///     The result of running one input.
/// </summary>
/// <param name="Outcome">How the input ended.</param>
/// <param name="Elapsed">The time it took.</param>
/// <param name="AllocatedBytes">The bytes the runner thread allocated.</param>
/// <param name="Violations">The contract violations.</param>
internal sealed record ExecResult(ExecOutcome Outcome, TimeSpan Elapsed, long AllocatedBytes, List<Violation> Violations)
{
    /// <summary>Gets the calls that took more than 100 ms, with their time.</summary>
    public List<string> SlowSites { get; init; } = [];
}

/// <summary>
///     Runs inputs through a target on a separate thread, under a time limit and a heap watchdog.
/// </summary>
internal sealed class Executor
{
    private readonly FuzzTarget _target;
    private readonly int _timeoutMs;
    private readonly long _heapBytes;
    private readonly SemaphoreSlim _start = new(0);
    private readonly SemaphoreSlim _done = new(0);
    private byte[] _input = [];
    private long _allocated;
    private volatile bool _stopped;

    /// <summary>
    ///     Initializes a new instance of the <see cref="Executor"/> class.
    /// </summary>
    /// <param name="target">The target to run.</param>
    /// <param name="timeoutMs">The time limit of one input.</param>
    /// <param name="heapMb">The managed heap limit in MiB.</param>
    public Executor(FuzzTarget target, int timeoutMs, int heapMb)
    {
        _target = target;
        _timeoutMs = timeoutMs;
        _heapBytes = (long)heapMb * 1024 * 1024;
        var thread = new Thread(Loop, 0) { IsBackground = true, Name = "fuzz-runner" };
        thread.Start();
    }

    /// <summary>
    ///     Runs one input and waits for it.
    /// </summary>
    /// <param name="input">The input.</param>
    /// <returns>The result.</returns>
    public ExecResult Execute(byte[] input)
    {
        _input = input;
        Guard.Take();
        Guard.TakeSlowSites();
        Coverage.Reset();
        var process = Process.GetCurrentProcess();
        var cpuStart = process.TotalProcessorTime;
        var watch = Stopwatch.StartNew();
        _start.Release();
        var polls = 0;
        while (!_done.Wait(5))
        {
            // The limit is on the processor time the input consumes, so that a machine busy with other work (or a
            // low process priority) does not turn a slow input into a reported hang; an input that blocks without
            // using the processor is still caught by a wall-clock limit of ten times as much.
            if (watch.ElapsedMilliseconds > _timeoutMs && (watch.ElapsedMilliseconds > 10L * _timeoutMs || CpuMilliseconds(process, cpuStart) > _timeoutMs))
            {
                return new ExecResult(ExecOutcome.Hang, watch.Elapsed, 0, []);
            }

            if (++polls % 4 == 0 && GC.GetTotalMemory(false) > _heapBytes)
            {
                GC.Collect(2, GCCollectionMode.Forced, blocking: true);
                if (GC.GetTotalMemory(false) > _heapBytes)
                {
                    return new ExecResult(ExecOutcome.HeapLimit, watch.Elapsed, 0, []);
                }
            }
        }

        return new ExecResult(ExecOutcome.Completed, watch.Elapsed, Interlocked.Read(ref _allocated), Guard.Take()) { SlowSites = Guard.TakeSlowSites() };
    }

    private static double CpuMilliseconds(Process process, TimeSpan start)
    {
        process.Refresh();
        return (process.TotalProcessorTime - start).TotalMilliseconds;
    }

    /// <summary>
    ///     Ends the runner thread.
    /// </summary>
    public void Stop()
    {
        _stopped = true;
        _start.Release();
    }

    private void Loop()
    {
        while (!_stopped)
        {
            _start.Wait();
            var before = GC.GetAllocatedBytesForCurrentThread();
            try
            {
                _target.Run(_input);
            }
            catch (Exception ex)
            {
                Guard.ReportUnhandled(_target.Name, ex);
            }

            Interlocked.Exchange(ref _allocated, GC.GetAllocatedBytesForCurrentThread() - before);
            _done.Release();
        }
    }
}
