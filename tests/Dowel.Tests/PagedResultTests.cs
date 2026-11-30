using Xunit;

namespace Dowel.Tests;

// Checks the page position PagedResult derives from its page, size, row count and total, as a "21-40 of 133" label
// reads it.
public class PagedResultTests
{
    private const int PageSize = 20;
    private const int TotalCount = 133;

    [Theory]
    [InlineData(1, PageSize, TotalCount, 1, 20, false, true)]
    [InlineData(2, PageSize, TotalCount, 21, 40, true, true)]
    [InlineData(7, 13, TotalCount, 121, 133, true, false)]
    [InlineData(8, 0, TotalCount, 0, 0, true, false)]
    [InlineData(1, 0, 0, 0, 0, false, false)]
    public void PagePositionFollowsThePageAndTheRowsOnIt(int page, int rows, int totalCount, int firstItem, int lastItem, bool hasPrevious, bool hasNext)
    {
        PagedResult<int> result = new([.. Enumerable.Range(0, rows)], page, PageSize, totalCount);

        Assert.Equal((firstItem, lastItem, hasPrevious, hasNext), (result.FirstItem, result.LastItem, result.HasPreviousPage, result.HasNextPage));
    }
}
