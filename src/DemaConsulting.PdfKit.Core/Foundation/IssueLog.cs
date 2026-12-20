namespace DemaConsulting.PdfKit;

/// <summary>
///     The bounded, thread-safe list of issues that a read-only snapshot of document data (embedded files, page
///     labels, XMP) collects while it is read.
/// </summary>
/// <remarks>
///     <para>
///         The log applies the rules every such snapshot documents: each distinct message is kept once; at most
///         <see cref="MaxIssues"/> defects are kept, followed by one defect that says so; and an issue that reports a
///         limit (<see cref="PdfIssueKind.LimitReached"/>) is always kept, because there is a fixed, small
///         number of distinct limit messages, so that a truncated snapshot always says why however many defects came
///         first. Reporting a limit also sets <see cref="IsTruncated"/>.
///     </para>
///     <para>
///         The log is thread-safe: a snapshot may be read while another thread is still adding to it.
///     </para>
/// </remarks>
/// <param name="createDefect">Creates the defect issue of the log's kind from a message; must not be null.</param>
/// <param name="subject">The plural noun the "more than" message uses, such as <c>embedded file</c>; must not be null.</param>
internal sealed class IssueLog(Func<string, PdfIssue> createDefect, string subject)
{
    /// <summary>
    ///     The largest number of defects kept; later ones are replaced by one defect that says so.
    /// </summary>
    internal const int MaxIssues = 100;

    /// <summary>
    ///     The issues kept, guarded by <see cref="_lock"/>.
    /// </summary>
    private readonly List<PdfIssue> _issues = [];

    /// <summary>
    ///     The messages of the issues kept, so that a defect met again is reported once.
    /// </summary>
    private readonly HashSet<string> _messages = new(StringComparer.Ordinal);

    /// <summary>
    ///     Guards the list and the flags.
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    ///     Whether the defect that says the budget is spent was added.
    /// </summary>
    private bool _full;

    /// <summary>
    ///     Whether a limit was reported.
    /// </summary>
    private bool _truncated;

    /// <summary>
    ///     Gets whether a limit was reported, that is, whether the snapshot is incomplete.
    /// </summary>
    public bool IsTruncated
    {
        get
        {
            lock (_lock)
            {
                return _truncated;
            }
        }
    }

    /// <summary>
    ///     Records a defect.
    /// </summary>
    /// <param name="message">The description; a message already recorded is not recorded again.</param>
    public void AddDefect(string message) => Add(createDefect(message));

    /// <summary>
    ///     Records a defect that has a finer code than the general one of its kind.
    /// </summary>
    /// <param name="message">The description; a message already recorded is not recorded again.</param>
    /// <param name="code">The finer code, one of the constants of <see cref="PdfErrorCodes"/>.</param>
    public void AddDefect(string message, string code)
    {
        var defect = createDefect(message);
        Add(new PdfIssue(defect.Kind, defect.Severity, defect.Message) { Code = code });
    }

    /// <summary>
    ///     Records that a limit cut the reading short.
    /// </summary>
    /// <param name="message">The description; a message already recorded is not recorded again.</param>
    /// <param name="limitName">The name of the limit.</param>
    /// <param name="limitValue">The value of the limit.</param>
    public void AddLimit(string message, string limitName, long limitValue)
    {
        lock (_lock)
        {
            _truncated = true;
        }

        Add(IssueFactory.CreateLimitReached(message, limitName, limitValue, null, null));
    }

    /// <summary>
    ///     Gets the issues recorded so far, in the order found.
    /// </summary>
    /// <returns>A new array, so that later additions do not change it.</returns>
    public IReadOnlyList<PdfIssue> Snapshot()
    {
        lock (_lock)
        {
            return _issues.ToArray();
        }
    }

    /// <summary>
    ///     Adds an issue to the list, once per message and within the budget.
    /// </summary>
    /// <param name="issue">The issue.</param>
    private void Add(PdfIssue issue)
    {
        lock (_lock)
        {
            var isLimit = issue.Kind == PdfIssueKind.LimitReached;
            if ((_full && !isLimit) || !_messages.Add(issue.Message))
            {
                return;
            }

            if (_issues.Count >= MaxIssues && !isLimit)
            {
                _full = true;
                _issues.Add(createDefect($"More than {MaxIssues} {subject} issues were found; later ones are not recorded."));
                return;
            }

            _issues.Add(issue);
        }
    }
}
