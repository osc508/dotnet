namespace Osc508.Tests;

public class BoundsTests
{
    [Theory]
    [InlineData(12, 6, 3, 1, 12, 6, 3, 1)]
    [InlineData(-5, -5, 80, 24, 10, 5, 20, 10)]
    [InlineData(5, 14, 10, 4, 10, 14, 5, 1)]
    [InlineData(25, 3, 10, 4, 25, 5, 5, 2)]
    [InlineData(12, 6, int.MaxValue, 1, 12, 6, 18, 1)]
    public void Clip(int col, int row, int cols, int rows, int left, int top, int width, int height)
    {
        var pane = new Bounds(10, 5, 20, 10);
        var bounds = new Bounds(col, row, cols, rows);
        Assert.Equal(new Bounds(left, top, width, height), bounds.Clip(pane));
        Assert.Equal(new Bounds(left, top, width, height), pane.Clip(bounds));
    }

    [Theory]
    [InlineData(30, 5, 5, 1)]
    [InlineData(10, 0, 5, 5)]
    [InlineData(12, 6, 0, 1)]
    [InlineData(12, 6, 3, -1)]
    public void ClipToNothing(int col, int row, int cols, int rows)
    {
        var pane = new Bounds(10, 5, 20, 10);
        var bounds = new Bounds(col, row, cols, rows);
        Assert.Null(bounds.Clip(pane));
        Assert.Null(pane.Clip(bounds));
    }

    [Theory]
    [InlineData(10, 3, 20, 1, 2, 3, 28, 1)]
    [InlineData(-1, 5, 4, 2, -1, 3, 9, 4)]
    [InlineData(3, 3, 1, 1, 2, 3, 6, 1)]
    [InlineData(50, 50, 0, 1, 2, 3, 6, 1)]
    [InlineData(1, 3, int.MaxValue, 1, 1, 3, int.MaxValue, 1)]
    public void Union(int col, int row, int cols, int rows, int left, int top, int width, int height)
    {
        var label = new Bounds(2, 3, 6, 1);
        var other = new Bounds(col, row, cols, rows);
        Assert.Equal(new Bounds(left, top, width, height), label.Union(other));
        Assert.Equal(new Bounds(left, top, width, height), other.Union(label));
    }
}
