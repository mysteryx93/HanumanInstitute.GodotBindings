namespace HanumanInstitute.GodotBindings.Generators.Tests;

// The options of data_bind in docs/bindings.md.
public class BindingOptionTests
{
    [Theory]
    [InlineData("LineEdit", "bind = \"Name | Delay=300\"")]
    [InlineData("HSlider", "bind = \"Coins | Delay=300\"")]
    [InlineData("LineEdit", "bind = \"Name | Delay=300 | Signal=focus_exited\"", "Delay")]
    [InlineData("LineEdit", "bind = \"Name | Delay=soon\"", "Delay")]
    [InlineData("LineEdit", "bind = \"Name | Delay=0\"", "Delay")]
    [InlineData("LineEdit", "bind = \"Name | Delay=300 | Mode=OneWay\"", "Delay")]
    [InlineData("Label", "bind = \"Name | Delay=300\"", "Delay")]
    public void Delay_AppliesToEdits(string type, string metadata, string? reason = null) => ShopGame.Check(type, metadata, reason);

    [Theory]
    [InlineData("Label", "bind = \"Guild.Name | FallbackValue=No guild | TargetNullValue=Unnamed guild\"")]
    [InlineData("Label", "bind = \"Guild.Name | FallbackValue=No guild\"")]
    [InlineData("Label", "bind = \"Motto | TargetNullValue=None\"")]
    [InlineData("ProgressBar", "bind = \"Guild.Size | FallbackValue=5\"")]
    [InlineData("TextureRect", "bind = \"Guild.Flag | FallbackValue=res://none.png | TargetNullValue=res://plain.png\"")]
    [InlineData("Label", "bind_modulate = \"Tint | FallbackValue=#ff8000\"")]
    [InlineData("Label", "bind = \"Guild.Name, Coins | Format={0}: {1} | FallbackValue=No guild\"")]
    [InlineData("Label", "bind = \"Guild.Name, Coins | Format={0}: {1} | TargetNullValue=None\"", "TargetNullValue")]
    [InlineData("ProgressBar", "bind = \"Guild.Size | FallbackValue=many\"", "many")]
    [InlineData("Label", "bind = \"Motto | Fallback=None\"", "Fallback")]
    [InlineData("Label", "bind_visible = \"Guild | Converter=ObjectToBoolConverter | TargetNullValue=maybe\"", "maybe")]
    public void MissingValue_IsAnOptionOfTheType(string type, string metadata, string? reason = null) => ShopGame.Check(type, metadata, reason);

    [Theory]
    [InlineData("Culture=fr-FR")]
    [InlineData("Culture=Invariant")]
    [InlineData("Culture=EraCulture", "EraCulture")]
    public void Culture_IsANameOnly(string option, string? reason = null) => ShopGame.Check("Label", $"bind = \"Ratio | {option}\"", reason);

    [Theory]
    [InlineData("{0} coins", "Coins | Format=Text")]
    [InlineData("COINS_LABEL", "Coins | Format=Text")]
    [InlineData("COINS", "Coins | Format=Text")]
    [InlineData("coins_label", "Coins | Format=Text")]
    [InlineData("{1} keeps {0}", "Coins, Name | Format=Text")]
    [InlineData("{0} coin", "Coins | Format=Text | Plural={0} coins")]
    [InlineData("Some coins", "Coins | Format=Text", "Some coins")]
    [InlineData("Coins", "Coins | Format=Text", "Coins")]
    [InlineData("{1} coins", "Coins | Format=Text", "{1} coins")]
    [InlineData("", "Coins | Format=Text", "text")]
    public void FormatText_ChecksTextOfNode(string text, string binding, string? reason = null) =>
        ShopGame.Check(ShopGame.Build($"""
            [node name="Field" type="Label" parent="."]
            text = "{text}"
            metadata/data_bind = "{binding}"
            """), reason);

    [Fact]
    public void FormatText_OnAnotherProperty_ReadsThatProperty()
    {
        var game = ShopGame.Build("""
            [node name="Field" type="Label" parent="."]
            text = "Shop"
            tooltip_text = "{0} coins"
            metadata/data_bind_tooltip_text = "Coins | Format=Text"
            """);

        Assert.Empty(game.Errors);
    }

    [Fact]
    public void FormatText_InheritedScene_ReadsTextOfBase()
    {
        var game = ShopGame.Build("""
            [node name="Field" type="Label" parent="."]
            text = "{0} coins"
            """).WithFile("Skin.tscn", """
            [gd_scene format=3]
            [ext_resource type="PackedScene" path="res://Shop.tscn" id="1"]
            [node name="Skin" instance=ExtResource("1")]
            [node name="Field" parent="." index="0"]
            metadata/data_bind = "Coins | Format=Text"
            """);

        Assert.Empty(game.Errors);
    }

    [Theory]
    [InlineData("", "No translation of '{0} coins' for fr.")]
    [InlineData("msgid \"{0} coins\"\nmsgstr \"{0} pièces\"", null)]
    [InlineData("msgid \"{0} coins\"\nmsgstr \"{1} pièces\"", "{1} pièces")]
    public void FormatText_ComparesTextWithTranslations(string entry, string? warning)
    {
        var game = ShopGame.Build("""
            [node name="Field" type="Label" parent="."]
            text = "{0} coins"
            metadata/data_bind = "Coins | Format=Text"
            """).WithFile("fr.po", $"""
            msgid ""
            msgstr ""
            "Language: fr\n"

            {entry}
            """);

        Assert.Empty(game.Errors);
        Assert.Equal(warning == null ? 0 : 1, game.Warnings.Length);
        Assert.All(game.Warnings, x => Assert.Contains(warning!, x));
    }

    // Godot collects the text of a node with the context that the node declares.
    [Fact]
    public void FormatText_NodeWithContext_ComparesInThatContext()
    {
        var game = ShopGame.Build("""
            [node name="Field" type="Label" parent="."]
            translation_context = "shop"
            text = "Close at {0}"
            metadata/data_bind = "Coins | Format=Text"
            """).WithFile("fr.po", """
            msgid ""
            msgstr ""
            "Language: fr\n"

            msgctxt "shop"
            msgid "Close at {0}"
            msgstr "Ferme à {0}"
            """);

        Assert.Empty(game.Errors);
        Assert.Empty(game.Warnings);
    }
}
