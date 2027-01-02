using System.Net;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the PdfSigningTypes unit: the signing and timestamp exceptions, the certification levels, and the field lock.
/// </summary>
/// <remarks>
///     The types have no collaborators other than the PdfKitCore exception base class, so they are tested directly.
/// </remarks>
public class PdfSigningTypesTests
{
    /// <summary>
    ///     Proves that a field lock locks the listed fields, their descendants, all fields, or all but the listed ones.
    /// </summary>
    [Fact]
    public void PdfFieldLock_Locks_ActionsAndAncestors()
    {
        // Arrange: one lock of each action
        var include = new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["form.total"] };
        var exclude = new PdfFieldLock { Action = PdfFieldLockAction.Exclude, Fields = ["notes"] };
        var all = new PdfFieldLock();

        // Act / Assert: which fields each lock protects
        Assert.True(include.Locks("form.total"));
        Assert.True(include.Locks("form.total.cents"));
        Assert.False(include.Locks("form.totals"));
        Assert.False(exclude.Locks("notes"));
        Assert.True(exclude.Locks("total"));
        Assert.True(all.Locks("anything"));
    }

    /// <summary>
    ///     Proves that two locks are the same only with the same action and the same set of listed fields (in any
    ///     order), and that the field list of a lock of every field does not matter.
    /// </summary>
    [Fact]
    public void PdfFieldLock_IsSameAs_ActionAndFieldSet()
    {
        // Arrange: locks that differ in order, content, and action
        var lockAb = new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["A", "B"] };
        var lockBa = new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["B", "A"] };
        var lockA = new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["A"] };
        var excludeAb = new PdfFieldLock { Action = PdfFieldLockAction.Exclude, Fields = ["A", "B"] };
        var all = new PdfFieldLock();
        var allListed = new PdfFieldLock { Action = PdfFieldLockAction.All, Fields = ["A"] };

        // Act / Assert: the comparisons
        Assert.True(lockAb.IsSameAs(lockBa));
        Assert.False(lockAb.IsSameAs(lockA));
        Assert.False(lockAb.IsSameAs(excludeAb));
        Assert.True(all.IsSameAs(allListed));
        Assert.False(all.IsSameAs(lockAb));
    }

    /// <summary>
    ///     Proves that an undefined action, an empty field name, and an include lock without fields are refused.
    /// </summary>
    [Fact]
    public void PdfFieldLock_Validate_InvalidLocks_Throw()
    {
        // Arrange: the invalid locks and a valid one
        var undefined = new PdfFieldLock { Action = (PdfFieldLockAction)7 };
        var emptyName = new PdfFieldLock { Action = PdfFieldLockAction.Exclude, Fields = [string.Empty] };
        var emptyInclude = new PdfFieldLock { Action = PdfFieldLockAction.Include };
        var valid = new PdfFieldLock { Action = PdfFieldLockAction.Exclude };

        // Act / Assert: refused with the option name; the valid lock passes
        Assert.Equal("FieldLock", Assert.Throws<ArgumentException>(() => undefined.Validate("FieldLock")).ParamName);
        Assert.Throws<ArgumentException>(() => emptyName.Validate("FieldLock"));
        Assert.Throws<ArgumentException>(() => emptyInclude.Validate("FieldLock"));
        valid.Validate("FieldLock");
    }

    /// <summary>
    ///     Proves that a lock keeps the field names it was given even when the caller changes the list afterward, that
    ///     the list it reports cannot be changed, and that a null list is still refused when the lock is used.
    /// </summary>
    [Fact]
    public void PdfFieldLock_Fields_CallerListChangedAfterwards_LockUnchanged()
    {
        // Arrange: a lock built from a list the caller keeps
        var names = new List<string> { "form.total" };
        var locked = new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = names };

        // Act: the caller changes its list, also through the interface the lock reports
        names.Add("form.other");
        names[0] = "form.changed";

        // Assert: the lock still has the original names, and its own list is a read-only snapshot
        Assert.Equal(["form.total"], locked.Fields);
        Assert.True(locked.Locks("form.total"));
        Assert.False(locked.Locks("form.other"));
        Assert.False(locked.Fields is List<string>);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)locked.Fields).Add("form.more"));
        Assert.Throws<ArgumentException>(() => new PdfFieldLock { Fields = null! }.Validate("FieldLock"));
    }

    /// <summary>
    ///     Proves that the certification levels carry the DocMDP permission values 1 to 3.
    /// </summary>
    [Fact]
    public void PdfCertificationLevel_Values_MatchDocMdpPermissions()
    {
        // Act / Assert: the values written as /P
        Assert.Equal(1, (int)PdfCertificationLevel.NoChanges);
        Assert.Equal(2, (int)PdfCertificationLevel.FormFilling);
        Assert.Equal(3, (int)PdfCertificationLevel.FormFillingAndAnnotations);
    }

    /// <summary>
    ///     Proves that the signing exception is a PdfKit exception with a default message, a message, and a cause.
    /// </summary>
    [Fact]
    public void PdfSigningException_Constructors_MessageAndCause()
    {
        // Arrange: a cause
        var cause = new InvalidOperationException("token service down");

        // Act: construct each way
        var withDefault = new PdfSigningException();
        var withMessage = new PdfSigningException("no space");
        var withCause = new PdfSigningException("signer failed", cause);

        // Assert: PdfKit exceptions with the message and cause
        Assert.IsType<PdfException>(withDefault, exactMatch: false);
        Assert.False(string.IsNullOrEmpty(withDefault.Message));
        Assert.Equal("no space", withMessage.Message);
        Assert.Equal("signer failed", withCause.Message);
        Assert.Same(cause, withCause.InnerException);
        Assert.Equal(PdfErrorCodes.SigningFailed, withDefault.Code);
    }

    /// <summary>
    ///     Proves that the timestamp exception is a signing exception (so existing handlers for the base still catch
    ///     it) with its own code, a kind, an HTTP status, and a transience that follows the kind and the status.
    /// </summary>
    [Fact]
    public void PdfTimestampException_Constructors_KindStatusTransientAndCode()
    {
        // Arrange: a cause and one exception of every constructor and kind
        var cause = new HttpRequestException("connection refused");
        var withDefault = new PdfTimestampException();
        var withMessage = new PdfTimestampException("down");
        var withCause = new PdfTimestampException("unreachable", cause) { Kind = PdfTimestampFailureKind.Unreachable };
        var byKind = Enum.GetValues<PdfTimestampFailureKind>()
            .ToDictionary(kind => kind, kind => new PdfTimestampException("m") { Kind = kind }.IsTransient);

        // Act: catch it through the base types
        PdfSigningException? caughtAsSigning = null;
        try
        {
            throw withCause;
        }
        catch (PdfSigningException ex)
        {
            caughtAsSigning = ex;
        }

        // Assert: the hierarchy, the code, the defaults, the cause, and the transience of each kind
        Assert.Same(withCause, caughtAsSigning);
        Assert.IsAssignableFrom<PdfException>(withDefault);
        Assert.Equal("signing.timestamp-failed", withDefault.Code);
        Assert.Equal(PdfErrorCodes.SigningTimestampFailed, withCause.Code);
        Assert.False(string.IsNullOrEmpty(withDefault.Message));
        Assert.Equal("down", withMessage.Message);
        Assert.Equal(PdfTimestampFailureKind.Other, withMessage.Kind);
        Assert.Null(withMessage.StatusCode);
        Assert.Same(cause, withCause.InnerException);
        Assert.True(byKind[PdfTimestampFailureKind.Unreachable]);
        Assert.True(byKind[PdfTimestampFailureKind.TimedOut]);
        Assert.False(byKind[PdfTimestampFailureKind.Other]);
        Assert.False(byKind[PdfTimestampFailureKind.Rejected]);
        Assert.False(byKind[PdfTimestampFailureKind.ResponseTooLarge]);
        Assert.False(byKind[PdfTimestampFailureKind.InvalidToken]);
        Assert.False(byKind[PdfTimestampFailureKind.HttpStatus]);

        // An HTTP status is transient only for the statuses that a repeated request can fix
        Assert.All(
            new[] { HttpStatusCode.RequestTimeout, HttpStatusCode.TooManyRequests, HttpStatusCode.InternalServerError, HttpStatusCode.BadGateway, HttpStatusCode.ServiceUnavailable, HttpStatusCode.GatewayTimeout },
            status => Assert.True(new PdfTimestampException("m") { Kind = PdfTimestampFailureKind.HttpStatus, StatusCode = status }.IsTransient));
        Assert.All(
            new[] { HttpStatusCode.BadRequest, HttpStatusCode.Unauthorized, HttpStatusCode.NotFound },
            status => Assert.False(new PdfTimestampException("m") { Kind = PdfTimestampFailureKind.HttpStatus, StatusCode = status }.IsTransient));
    }

    /// <summary>
    ///     Proves that every signature issue kind maps to one defined code and severity of the shared issue model, so
    ///     that a signature issue is handled like the issues of the other families.
    /// </summary>
    [Fact]
    public void PdfSignatureIssue_EveryKind_HasOneCodeAndSeverity()
    {
        // Arrange: one issue of every kind, viewed through the shared interface
        var issues = Enum.GetValues<PdfSignatureIssueKind>()
            .Select(kind => (IPdfIssue)new PdfSignatureIssue(kind, "message"))
            .ToList();
        var catalog = typeof(PdfErrorCodes).GetFields().Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!).ToHashSet();

        // Assert: every code is in the catalog, none is the catch-all, they are all different, and a signature issue
        // has no page or object
        Assert.All(issues, issue =>
        {
            Assert.Contains(issue.Code, catalog);
            Assert.StartsWith("signature.", issue.Code, StringComparison.Ordinal);
            Assert.Null(issue.PageIndex);
            Assert.Null(issue.ObjectId);
        });
        Assert.Equal(issues.Count, issues.Select(issue => issue.Code).Distinct().Count());
        Assert.Equal(PdfIssueSeverity.Error, new PdfSignatureIssue(PdfSignatureIssueKind.DigestMismatch, "m").Severity);
        Assert.Equal(PdfIssueSeverity.Warning, new PdfSignatureIssue(PdfSignatureIssueKind.WeakAlgorithm, "m").Severity);
        Assert.Equal(PdfIssueSeverity.Warning, new PdfSignatureIssue(PdfSignatureIssueKind.UntrustedCertificate, "m").Severity);
        Assert.Equal(PdfIssueSeverity.Warning, new PdfSignatureIssue(PdfSignatureIssueKind.InconsistentTimestamp, "m").Severity);
        Assert.Equal(PdfIssueSeverity.Error, new PdfSignatureIssue(PdfSignatureIssueKind.IncompleteCoverage, "m").Severity);
        Assert.Equal("signature.incomplete-coverage", new PdfSignatureIssue(PdfSignatureIssueKind.IncompleteCoverage, "m").Code);
        Assert.Equal("signature.inconsistent-timestamp", new PdfSignatureIssue(PdfSignatureIssueKind.InconsistentTimestamp, "m").Code);
        Assert.Equal(PdfErrorCodes.IssueOther, new PdfSignatureIssue((PdfSignatureIssueKind)999, "m").Code);
    }
}
