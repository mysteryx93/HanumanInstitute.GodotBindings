namespace HanumanInstitute.GodotBindings.Generators.Tests;

// The members that docs/gdscript.md finds by name while the game runs.
public class ScriptMemberTests
{
    private const string Script = "script = ExtResource(\"gd\")";

    [Theory]
    [InlineData(Script, "data_bind_glow = \"Ratio\"")]
    [InlineData(Script, "data_bind_glow = \"Coins | Converter=PriceConverter\"")]
    [InlineData(Script, "data_bind_caption = \"Coins | Format={0} coins\"")]
    [InlineData(Script, "data_bind_rating = \"Coins | Signal=rating_changed\"")]
    [InlineData(Script, "data_bind = \"Coins\"")]
    [InlineData(Script, "data_command_emptied = \"Buy\"")]
    [InlineData(Script, "data_command_emptied = \"Close\"")]
    [InlineData(Script, "data_command_rating_changed = \"Rate\"")]
    [InlineData(Script, "data_bind_glow = \"Missing\"", "Missing")]
    [InlineData(Script, "data_command_emptied = \"Missing\"", "Missing")]
    [InlineData(Script, "data_bind_glow = \"Tax\"", "Decimal")]
    [InlineData(Script, "data_bind_glow = \"Current\"", "Item")]
    [InlineData(Script, "data_bind_rating = \"Coins | Mode=TwoWay\"", "Signal")]
    [InlineData("", "data_bind_glow = \"Ratio\"", "glow")]
    [InlineData("", "data_command_emptied = \"Buy\"", "emptied")]
    public void GDScript_AcceptsItsNamesAndChecksTheModel(string script, string metadata, string? reason = null) =>
        ShopGame.Check(ShopGame.Build($"""
            [node name="Health" type="ProgressBar" parent="."]
            {script}
            metadata/{metadata}
            """), reason);

    [Fact]
    public void GDScript_OnTheRootOfAnInstancedScene_AcceptsItsNames()
    {
        var game = ShopGame.Build("""
            [ext_resource type="PackedScene" path="res://Gauge.tscn" id="2"]
            [node name="Health" parent="." instance=ExtResource("2")]
            metadata/data_bind_glow = "Ratio"
            """).WithFile("Gauge.tscn", """
            [gd_scene format=3]
            [ext_resource type="Script" path="res://gauge.gd" id="1"]
            [node name="Gauge" type="ProgressBar"]
            script = ExtResource("1")
            """);

        Assert.Empty(game.Errors);
    }

    [Theory]
    [InlineData("metadata/data_node_type = \"Control\"\nmetadata/data_bind_visible = \"IsOpen\"\nmetadata/data_bind_samples = \"Coins\"")]
    [InlineData("metadata/data_node_type = \"Control\"\nmetadata/data_command_refreshed = \"Close\"")]
    [InlineData("metadata/data_node_type = \"Control\"\nmetadata/data_bind_visible = \"Coins\"", "bool")]
    [InlineData("metadata/data_bind_samples = \"Coins\"", "data_node_type")]
    public void NativeExtension_ChecksGodotClassAndAcceptsOtherNames(string metadata, string? reason = null) =>
        ShopGame.Check(ShopGame.Build($"""
            [node name="Chart" type="FancyChart" parent="."]
            {metadata}
            """), reason);

    [Theory]
    [InlineData("data_bind_Glow = \"Ratio\"")]
    [InlineData("data_command_Emptied = \"Close\"")]
    [InlineData("data_bind_glow = \"Ratio\"", "glow")]
    public void CSharpScript_KeepsItsOwnNames(string metadata, string? reason = null) =>
        ShopGame.Check(ShopGame.Build($"""
            [node name="Health" type="Control" parent="."]
            metadata/data_node_type = "Gauge"
            metadata/{metadata}
            """), reason);
}
