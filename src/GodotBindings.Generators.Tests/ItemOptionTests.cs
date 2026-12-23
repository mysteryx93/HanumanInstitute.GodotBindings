namespace HanumanInstitute.GodotBindings.Generators.Tests;

// The options that docs/lists.md gives to the items of text lists and tabs.
public class ItemOptionTests
{
    [Theory]
    [InlineData("OptionButton", "SelectedItem=Current")]
    [InlineData("ItemList", "SelectedItem=Current")]
    [InlineData("TabBar", "SelectedItem=Current")]
    [InlineData("PopupMenu", "SelectedItem=Current")]
    [InlineData("MenuButton", "ItemCommand=Buy")]
    [InlineData("TabContainer", "res://ItemPage.tscn | SelectedItem=Current")]
    public void TooltipAndDisabled_OnTextListOrTabs_Compile(string type, string options)
    {
        var game = Page(ShopGame.BuildNode(type, $"items = \"Items | {options} | ItemTextPath=Name | ItemTooltipPath=Hint | ItemDisabledPath=IsSold\""));

        Assert.Empty(game.Errors);
    }

    [Theory]
    [InlineData("OptionButton", "SelectedItem=Current | ItemDisabledPath=Price", "bool")]
    [InlineData("OptionButton", "SelectedItem=Current | ItemTooltipPath=Missing", "Missing")]
    [InlineData("VBoxContainer", "res://ItemPage.tscn | ItemTooltipPath=Hint", "ItemTooltipPath")]
    [InlineData("VBoxContainer", "res://ItemPage.tscn | ItemDisabledPath=IsSold", "ItemDisabledPath")]
    public void TooltipAndDisabled_Mistakes_AreReported(string type, string options, string reason) =>
        ShopGame.Check(Page(ShopGame.BuildNode(type, $"items = \"Items | {options}\"")), reason);

    private static GodotConsumer Page(GodotConsumer game) => game.WithFile("ItemPage.tscn", """
        [gd_scene format=3]
        [node name="ItemPage" type="Control"]
        metadata/data_type = "Item"
        """);
}
