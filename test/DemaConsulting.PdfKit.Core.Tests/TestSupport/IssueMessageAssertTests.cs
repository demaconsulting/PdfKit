namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Tests of the <see cref="IssueMessageAssert"/> helper, so that it rejects a message that repeats itself and
///     accepts one that legitimately reuses a phrase in another clause.
/// </summary>
public sealed class IssueMessageAssertTests
{
    /// <summary>
    ///     Proves that a phrase shared by two sentences or clauses is accepted.
    /// </summary>
    [Theory]
    [InlineData("The page is missing. The page is valid.")]
    [InlineData("The page tree is damaged, so the page tree root is ignored.")]
    public void IssueMessageAssert_ReadsCleanly_PhraseSharedByClauses_Accepted(string message)
    {
        // Act / Assert: no exception
        IssueMessageAssert.ReadsCleanly(message);
    }

    /// <summary>
    ///     Proves that a message that repeats a phrase inside one clause, or repeats a whole sentence, is rejected.
    /// </summary>
    [Theory]
    [InlineData("The page could not be read could not be read.")]
    [InlineData("No page could be recovered. No page could be recovered.")]
    public void IssueMessageAssert_ReadsCleanly_SelfDuplicatedText_Rejected(string message)
    {
        // Act / Assert
        Assert.ThrowsAny<Exception>(() => IssueMessageAssert.ReadsCleanly(message));
    }
}
