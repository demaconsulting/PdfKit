using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds the pair array of a name tree leaf with more pairs than the tree reader follows, which the tree editors
///     refuse to merge with.
/// </summary>
internal static class OversizedTree
{
    /// <summary>
    ///     Builds a <c>/Names</c> array with one pair more than <see cref="NameTreeReader.MaxNodes"/>.
    /// </summary>
    /// <returns>The array; every pair shares one key and one value object, so it is cheap to build.</returns>
    internal static PdfArray Pairs()
    {
        var key = PdfString.FromText("k");
        var pairs = new PdfArray();
        for (var index = 0; index <= NameTreeReader.MaxNodes; index++)
        {
            pairs.Add(key);
            pairs.Add(PdfNull.Instance);
        }

        return pairs;
    }
}
