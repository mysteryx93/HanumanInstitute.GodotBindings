namespace HanumanInstitute.GodotBindings.Generators.Tests;

public class MetadataNameTests
{
    private const string Source = """
        using Godot;
        namespace Game
        {
            public class Main
            {
                public string Name { get; set; } = "";
                public bool Flag { get; set; }
                public Viewport.Scaling3DModeEnum Scaling { get; set; }
                public void Save() { }
            }
            public partial class Gauge : Label { public string Caption { get; set; } = ""; }
        }
        """;

    private static GodotConsumer Game(string type, string metadata, string source = Source) =>
        new GodotConsumer("Game", source).WithFile("MainView.tscn", $"""
            [gd_scene format=3]
            [node name="Root" type="Control"]
            metadata/data_type = "Main"
            [node name="Field" type="{type}" parent="."]
            {metadata}
            """);

    [Theory]
    [InlineData("Label", "metadata/data_bind_tooltip_text = \"Name\"")]
    [InlineData("SubViewport", "metadata/data_bind_scaling_3d_mode = \"Scaling\"")]
    [InlineData("LineEdit", "metadata/data_bind = \"Name | Signal=text_submitted\"")]
    [InlineData("Control", "metadata/data_command_mouse_entered = \"Save\"")]
    [InlineData("Control", "metadata/data_node_type = \"Gauge\"\nmetadata/data_bind_Caption = \"Name\"")]
    public void Name_AsGodotOrTheScriptWritesIt_Compiles(string type, string metadata)
    {
        Assert.Empty(Game(type, metadata).Errors);
    }

    [Theory]
    [InlineData("data_bind_TooltipText = \"Name\"", "Use 'tooltip_text'")]
    [InlineData("data_command_MouseEntered = \"Save\"", "Use 'mouse_entered'")]
    [InlineData("data_bind_tooltip = \"Name\"", "'tooltip' is not a property of Label")]
    public void Name_AsCSharpWritesAGodotMember_ReportsGodotName(string metadata, string error)
    {
        Assert.Contains(error, Assert.Single(Game("Label", "metadata/" + metadata).Errors));
    }

    [Theory]
    [InlineData("data_id = 7")]
    [InlineData("data_items_count = 7")]
    [InlineData("data_table = {\n\"a\": 1\n}")]
    public void UnknownData_BesideABinding_OnlyWarns(string metadata)
    {
        var game = Game("Label", $"metadata/{metadata}\nmetadata/data_bind = \"Name\"");

        Assert.Empty(game.Errors);
        Assert.Contains("is not a binding", Assert.Single(game.Warnings));
    }

    [Fact]
    public void UnknownData_SceneWithoutModel_OnlyWarns()
    {
        var game = new GodotConsumer("Game", Source).WithScene("Prop.tscn", "metadata/data_id = 7");

        Assert.Empty(game.Errors);
        Assert.Single(game.Warnings);
    }
}
