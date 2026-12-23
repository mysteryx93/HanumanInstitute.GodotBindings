namespace HanumanInstitute.GodotBindings.Generators.Tests;

// The paths of docs/bindings.md.
public class PathTests
{
    private const string Details = """
        [node name="Details" type="CheckBox" parent="."]
        unique_name_in_owner = true
        [node name="Hint" type="Label" parent="."]
        unique_name_in_owner = true
        [node name="Hidden" type="CheckBox" parent="."]

        """;

    [Theory]
    [InlineData("Label", "bind = \"Guild.Name\"")]
    [InlineData("Label", "bind = \"Items[0].Name\"")]
    [InlineData("Label", "bind = \"Stats[Strength]\"")]
    [InlineData("Label", "bind = \"Floors[2]\"")]
    [InlineData("Label", "bind = \"Scores[Mira]\"")]
    [InlineData("Label", "bind = \"Potion.Price\"")]
    [InlineData("Label", "bind_visible = \"!IsOpen\"")]
    [InlineData("Label", "bind = \"Stats[Charm]\"", "Charm")]
    [InlineData("Label", "bind = \"Floors[Top]\"", "Top")]
    [InlineData("Label", "bind = \"$parent.Name\"", "$parent")]
    [InlineData("Label", "bind_visible = \"Coins < Level\"", "Coins < Level")]
    public void Path_ReadsMemberOrReportsIt(string type, string metadata, string? reason = null) => ShopGame.Check(type, metadata, reason);

    [Theory]
    [InlineData("Panel", "bind_visible = \"%Details.button_pressed\"")]
    [InlineData("Panel", "bind_visible = \"!%Details.button_pressed\"")]
    [InlineData("Label", "bind = \"%Details.button_pressed, Coins | Format={0} {1}\"")]
    [InlineData("Panel", "bind_visible = \"%Missing.button_pressed\"", "%Missing")]
    [InlineData("Panel", "bind_visible = \"%Hidden.button_pressed\"", "%Hidden")]
    [InlineData("Panel", "bind_visible = \"%Details.pressed_button\"", "pressed_button")]
    [InlineData("Panel", "bind_visible = \"%Details.ButtonPressed\"", "Use 'button_pressed'")]
    [InlineData("Panel", "bind_tooltip_text = \"%Hint.text\"", "text")]
    [InlineData("Panel", "bind_visible = \"%Details\"", "%Details")]
    [InlineData("CheckBox", "bind = \"%Details.button_pressed | Mode=TwoWay\"", "display")]
    public void NodePath_ReadsEditablePropertyOfUniqueNode(string type, string metadata, string? reason = null) =>
        ShopGame.Check(ShopGame.Build($"""
            {Details}[node name="Field" type="{type}" parent="."]
            metadata/data_{metadata}
            """), reason);

    [Theory]
    [InlineData("Label", "bind = \"Name\"")]
    [InlineData("RichTextLabel", "bind = \"Name\"")]
    [InlineData("LinkButton", "bind = \"Name\"")]
    [InlineData("TextEdit", "bind = \"Name\"")]
    [InlineData("HSlider", "bind = \"Coins\"")]
    [InlineData("CheckBox", "bind = \"IsOpen\"")]
    [InlineData("OptionButton", "bind = \"Level\"")]
    [InlineData("OptionButton", "bind = \"Stat\"")]
    [InlineData("ColorPickerButton", "bind = \"Tint\"")]
    [InlineData("TextureRect", "bind = \"Icon\"")]
    [InlineData("TabBar", "bind = \"Level\"")]
    [InlineData("FoldableContainer", "bind = \"IsOpen\"")]
    public void MainProperty_IsTheOneOfTheNode(string type, string metadata) => ShopGame.Check(type, metadata, null);

    [Fact]
    public void Signal_RunsTwoCommands_ReportsDuplicate()
    {
        var game = ShopGame.BuildNode("Button", "command = \"Buy\"\nmetadata/data_command_pressed = \"Close\"");

        Assert.Contains("Pressed", Assert.Single(game.Errors));
    }
}
