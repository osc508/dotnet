using Xunit;

namespace Osc508.Tests;

public class ListTests
{
    private static readonly Element List = new(Role.Listbox, "list")
    {
        Children =
        [
            new(Role.Option, "a"),
            new(Role.Group, "more") { Children = [new(Role.Option, "b")] },
            new(Role.Option, "c") { Hidden = true },
        ],
    };

    [Theory]
    [InlineData(true, "a", false, "field", "a")]
    [InlineData(true, "a", true, "a", null)]
    [InlineData(true, "b", true, "b", null)]
    [InlineData(true, "c", true, "field", null)]
    [InlineData(true, "gone", true, "field", null)]
    [InlineData(true, null, true, "field", null)]
    [InlineData(false, "a", true, "field", null)]
    public void ConnectsList(bool shown, string? current, bool atItem, string focus, string? active)
    {
        var field = new Element(Role.Combobox, "field");
        Assert.Equal(focus, field.ConnectList(shown ? List : null, current, atItem));
        Assert.Equal(active, field.ActiveDescendant);
        Assert.Equal(shown ? ["list"] : [], field.Controls);
        Assert.Equal(shown, field.Expanded);
    }

    [Fact]
    public void DoesNotExpandTextbox()
    {
        var field = new Element(Role.Textbox, "field");
        Assert.Equal("field", field.ConnectList(List, "a", false));
        Assert.Null(field.Expanded);
    }
}
