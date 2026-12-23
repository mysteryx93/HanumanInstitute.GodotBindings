namespace HanumanInstitute.GodotBindings.Generators.Tests;

public class GodotTypeNameTests
{
    private const string Helpers = """
        using Godot;
        namespace Common.Helpers
        {
            public class Slot { public string Name { get; set; } = ""; }
            public class RomanConverter(string letters) : HanumanInstitute.GodotBindings.IBindingConverter<int, string>
            {
                public string Convert(int value, System.Globalization.CultureInfo culture) => letters;
            }
            public partial class Gauge : Label { }
        }
        namespace Common.Helpers.Deep { public class Hidden { } }
        namespace Common.Other { public class Slot { } }
        """;

    [Theory]
    [InlineData("global using Common.Helpers;", "data_type = \"Slot\"", "data_bind = \"Name\"", "")]
    [InlineData("global using Common.Helpers;", "data_type = \"Hud\"", "data_bind = \"Level | Converter=RomanConverter | ConverterParameter=x\"", "")]
    [InlineData("global using Common.Helpers;", "data_type = \"Hud\"", "data_node_type = \"Gauge\"\nmetadata/data_bind = \"Name\"", "")]
    [InlineData("global using global::Common.Helpers;", "data_type = \"Slot\"", "data_bind = \"Name\"", "")]
    [InlineData("global using Common.Helpers;\nglobal using Common.Helpers;", "data_type = \"Slot\"", "data_bind = \"Name\"", "")]
    [InlineData("", "data_type = \"Slot\"", "data_bind = \"Name\"", "import the namespace with a global using")]
    [InlineData("using Common.Helpers;", "data_type = \"Slot\"", "data_bind = \"Name\"", "import the namespace with a global using")]
    [InlineData("#if NEVER\nglobal using Common.Helpers;\n#endif", "data_type = \"Slot\"", "data_bind = \"Name\"", "import the namespace with a global using")]
    [InlineData("global using static Common.Helpers.Slot;", "data_type = \"Slot\"", "data_bind = \"Name\"", "import the namespace with a global using")]
    [InlineData("global using Common.Helpers;", "data_type = \"Hidden\"", "data_bind = \"Name\"", "Cannot find the model type 'Hidden'")]
    [InlineData("global using Common.Helpers;\nglobal using Common.Other;", "data_type = \"Slot\"", "data_bind = \"Name\"",
        "'Slot' matches Common.Helpers.Slot and Common.Other.Slot, which global usings import")]
    [InlineData("global using System;", "data_type = \"Random\"", "data_bind = \"Name\"", "'Random' is System.Random, which a global using imports.")]
    [InlineData("global using Common.Helpers;", "data_type = \"Hud\"", "data_bind = \"Name | Converter=RomanConverter | ConverterParameter=x\"",
        "'RomanConverter' is Common.Helpers.RomanConverter, which a global using imports.")]
    public void ShortName_FromHelperProject_ResolvesThroughGlobalUsings(string usings, string root, string child, string error)
    {
        var helpers = new GodotConsumer("Common.Helpers", Helpers, "Helpers");
        var game = new GodotConsumer("Game", usings + """

            namespace Game
            {
                public class Hud { public int Level { get; set; } public string Name { get; set; } = ""; }
            }
            """, references: helpers)
            .WithFile("HudView.tscn", $"""
                [gd_scene format=3]
                [node name="Root" type="Control"]
                metadata/{root}
                [node name="Field" type="Label" parent="."]
                metadata/{child}
                """);

        if (error.Length == 0)
        {
            Assert.Empty(game.Errors);
        }
        else
        {
            Assert.Contains(error, Assert.Single(game.Errors));
        }
    }

    [Fact]
    public void ShortName_UnderRootNamespace_TakesPrecedenceOverGlobalUsings()
    {
        var helpers = new GodotConsumer("Common.Helpers", Helpers, "Helpers");
        var game = new GodotConsumer("Game", """
            global using Common.Helpers;
            namespace Game.Inventory { public class Slot { public int Count { get; set; } } }
            """, references: helpers)
            .WithFile("SlotView.tscn", """
                [gd_scene format=3]
                [node name="Root" type="Control"]
                metadata/data_type = "Slot"
                [node name="Count" type="SpinBox" parent="."]
                metadata/data_bind = "Count"
                """);

        Assert.Empty(game.Errors);
    }
}
