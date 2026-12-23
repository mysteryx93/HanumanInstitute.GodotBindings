using System;

namespace HanumanInstitute.GodotBindings.Generators.Tests;

public class GodotBindingRulesTests
{
    private const string Source = """
        #nullable enable
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using System.Globalization;
        using HanumanInstitute.GodotBindings;
        namespace Game
        {
            public class ObservablePropertyAttribute : System.Attribute { }
            public class Unit { public string Name { get; set; } = ""; public bool Muted { get; set; } public int Id { get; set; } }
            public class Hero : Unit { }
            public class Board : IReadOnlyDictionary<string, int>
            {
                int IReadOnlyDictionary<string, int>.this[string key] => 0;
                bool IReadOnlyDictionary<string, int>.TryGetValue(string key, out int value) { value = 0; return false; }
                bool IReadOnlyDictionary<string, int>.ContainsKey(string key) => false;
                IEnumerable<string> IReadOnlyDictionary<string, int>.Keys => [];
                IEnumerable<int> IReadOnlyDictionary<string, int>.Values => [];
                int IReadOnlyCollection<KeyValuePair<string, int>>.Count => 0;
                public IEnumerator<KeyValuePair<string, int>> GetEnumerator() => throw new System.NotSupportedException();
                System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
            }
            public partial class PanelModel
            {
                [ObservableProperty] private int _generated;
                public Unit[] Units { get; } = [];
                public ImmutableArray<Unit> Fixed { get; } = [];
                public Dictionary<string, int> Scores { get; } = [];
                public Board Board { get; } = new();
                public Unit? Rival { get; set; }
                public Hero? Leader { get; set; }
                public int Level { get; set; }
                public int? Bonus { get; set; }
                public decimal Price { get; set; }
                public System.DateTime Date { get; set; }
                public System.DayOfWeek Mode { get; set; }
                public long SelectedId { get; set; }
                public void SetLevel(int level) { }
                public void Pick(Unit unit) { }
                public int?[] Numbers { get; } = [];
                public long? Number { get; set; }
            }
            public partial class PanelModel { public int Generated { get => _generated; set => _generated = value; } }
            public class UnitText : IBindingConverter<Unit?, string> { public string Convert(Unit? value, CultureInfo culture) => ""; }
            public class LevelText(string prefix) : IBindingConverter<int, string> { public string Convert(int value, CultureInfo culture) => prefix; }
            public class LevelSize : IBindingConverter<int, double> { public double Convert(int value, CultureInfo culture) => value; }
        }
        """;

    [Theory]
    [InlineData("Label", "bind = \"Units[0].Name\"")]
    [InlineData("LineEdit", "bind = \"Units[0].Name\"")]
    [InlineData("Label", "bind = \"Fixed[1].Name\"")]
    [InlineData("SpinBox", "bind = \"Scores[a.b, c]\"")]
    [InlineData("Label", "bind = \"Board[Hard]\"")]
    [InlineData("SpinBox", "bind = \"Generated\"")]
    [InlineData("SpinBox", "bind = \"Bonus\"")]
    [InlineData("LineEdit", "bind = \"Level\"")]
    [InlineData("LineEdit", "bind = \"Bonus\"")]
    [InlineData("LineEdit", "bind = \"Level | Signal=text_submitted\"")]
    [InlineData("LineEdit", "bind = \"Level | Signal=focus_exited\"")]
    [InlineData("Label", "bind_visible = \"Mode | Converter=ObjectToBoolConverter | ConverterParameter=Hard\"")]
    [InlineData("LineEdit", "bind = \"Date | Culture=fr-FR\"")]
    [InlineData("Label", "bind = \". | Converter=LevelText | ConverterParameter=x\"", "IBindingConverter")]
    [InlineData("CheckBox", "bind = \"!Rival.Muted | FallbackValue=false\"")]
    [InlineData("Label", "bind = \"Level | Converter=LevelText | ConverterParameter=x | FallbackValue=none\"")]
    [InlineData("Label", "bind = \"Rival.Id | Converter=LevelText | ConverterParameter=x | FallbackValue=none\"")]
    [InlineData("ProgressBar", "bind = \"Rival.Id | Converter=LevelSize\"")]
    [InlineData("Label", "bind = \"Leader | Converter=UnitText\"")]
    [InlineData("Label", "bind_visible = \"Rival | Converter=ObjectToBoolConverter\"")]
    [InlineData("Label", "bind = \"Bonus | Format={0} coin | Plural={0} coins | Context=shop\"")]
    [InlineData("Label", "bind_Shade = \"Level | Target=material:shader_parameter/shade\"")]
    [InlineData("SpinBox", "command_value_changed = \"SetLevel\"")]
    [InlineData("Label", "bind_text = \"Level | Target=text\"", "Unknown bind option")]
    [InlineData("Label", "bind = \"Units[-1].Name\"", "position from 0")]
    [InlineData("Label", "bind = \"Price | Target=material:shader_parameter/price\"", "can't store a Decimal")]
    [InlineData("SpinBox", "bind = \"Level | FallbackValue=NaN\"", "not a valid")]
    [InlineData("Label", "bind = \"Level | Format={0} | Format={0}!\"", "declared twice")]
    [InlineData("Label", "bind = \"Level | Context=shop\"", "requires Format")]
    [InlineData("Label", "bind = \"parent.Name\"", "data_parent")]
    [InlineData("VBoxContainer", "items = \"Units | res://Missing.tscn\"", "does not exist")]
    [InlineData("VBoxContainer", "items = \"Units | res://HeroCard.tscn\"", "displays Hero")]
    [InlineData("VBoxContainer", "items = \"Units\"")]
    [InlineData("OptionButton", "items = \"Units | SelectedItem=SelectedId | ItemValuePath=Id\"")]
    [InlineData("OptionButton", "items = \"Numbers | SelectedItem=Number\"")]
    [InlineData("PopupMenu", "items = \"Units | ItemTextPath=Name | ItemCommand=Pick\"")]
    [InlineData("MenuButton", "items = \"Units | ItemTextPath=Name | SelectedItem=Rival\"")]
    [InlineData("MenuButton", "items = \"Units | ItemTextPath=Name | ItemCommand=SetLevel\"", "")]
    [InlineData("OptionButton", "items = \"Units | ItemTextPath=Name | ItemCommand=Pick\"", "does not")]
    [InlineData("PanelContainer", "content = \"Rival\"")]
    [InlineData("PanelContainer", "content = \"Leader | res://HeroCard.tscn\"")]
    [InlineData("PanelContainer", "content = \"Level\"", "must be a class")]
    [InlineData("GPUParticles3D", "bind_amount = \"Level\"")]
    [InlineData("HTTPRequest", "bind_timeout = \"Level\"")]
    public void Build_Declaration_CompilesOrReportsReason(string control, string binding, string? reason = null)
    {
        var game = Game($"""
            [node name="Field" type="{control}" parent="."]
            metadata/data_{binding}
            """);

        if (reason == null)
        {
            Assert.Empty(game.Errors);
        }
        else
        {
            Assert.Contains(reason, Assert.Single(game.Errors), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Build_SeveralInvalidDeclarations_ReportsEach()
    {
        var game = Game("""
            [node name="First" type="Label" parent="."]
            metadata/data_bind = "Missing.Name"
            metadata/data_bind_visible = "Level"
            [node name="Second" type="Label" parent="."]
            metadata/data_bind = "Units[x].Name"
            """);

        Assert.Equal(2, game.Errors.Length);
    }

    [Fact]
    public void Build_PropertyBoundTwice_ReportsDuplicate()
    {
        var game = Game("""
            [node name="Field" type="Label" parent="."]
            metadata/data_bind = "Level"
            metadata/data_bind_text = "Bonus"
            """);

        Assert.Contains("already binds the property Text", Assert.Single(game.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RepeatedHeaderField_ReadsScene()
    {
        var game = Game("""
            [node name="Field" type="Label" parent="." name="Field"]
            metadata/data_bind = "Level"
            """);

        Assert.Empty(game.Errors);
    }

    [Fact]
    public void Build_SceneThatOnlyInherits_IsGeneratedAndLeavesBasePaired()
    {
        var game = new GodotConsumer("Game", Source + "public static class Use { public static object Scene => Game.GeneratedScenes.Skins.Dark; }")
            .WithScene("Base.tscn", "metadata/data_type = \"Hero\"")
            .WithFile("Skins/Dark.tscn", """
                [gd_scene format=3]
                [ext_resource type="PackedScene" path="res://Base.tscn" id="1"]
                [node name="Dark" instance=ExtResource("1")]
                """);

        Assert.Empty(game.Errors);
        Assert.Equal("res://Base.tscn", game.FindScene("Game.Hero"));
    }

    [Theory]
    [InlineData("Hero", null)]
    [InlineData("PanelModel", null)]
    [InlineData("Board", "parent model")]
    public void Build_ParentPath_ChecksParentOfNestedScene(string parent, string? reason)
    {
        var path = parent == "PanelModel" ? "parent.Level" : "parent";
        var game = Game("""
                [node name="Rows" type="VBoxContainer" parent="."]
                metadata/data_items = "Units | res://UnitCard.tscn"
                """)
            .WithFile("UnitCard.tscn", $"""
                [gd_scene format=3]
                [node name="UnitCard" type="Label"]
                metadata/data_type = "Unit"
                metadata/data_parent = "{(parent == "Hero" ? "PanelModel" : parent)}"
                metadata/data_bind_visible = "{path} | Converter=ObjectToBoolConverter"
                """);

        if (reason == null)
        {
            Assert.Empty(game.Errors);
        }
        else
        {
            Assert.Contains(game.Errors, x => x.Contains(reason, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("metadata/data_context = \"Leader\"", false)]
    [InlineData("metadata/data_context = \"\"", false)]
    public void Build_NestedSceneWithoutContext_Warns(string metadata, bool warns)
    {
        var game = new GodotConsumer("Game", Source)
            .WithScene("HeroCard.tscn", "metadata/data_type = \"Hero\"\nmetadata/data_bind_tooltip_text = \"Name\"")
            .WithFile("PanelView.tscn", $"""
                [gd_scene format=3]
                [ext_resource type="PackedScene" path="res://HeroCard.tscn" id="1"]
                [node name="PanelView" type="Control"]
                metadata/data_type = "PanelModel"
                [node name="Card" parent="." instance=ExtResource("1")]
                {metadata}
                """);

        Assert.Empty(game.Errors);
        Assert.Equal(warns ? 1 : 0, game.Warnings.Count(x => x.Contains("no data_context", StringComparison.Ordinal)));
    }

    [Fact]
    public void Build_NestedSceneThatInheritsBindings_WarnsWithoutContext()
    {
        var game = Game("[node name=\"Card\" parent=\".\" instance=ExtResource(\"1\")]", "[ext_resource type=\"PackedScene\" path=\"res://Skin.tscn\" id=\"1\"]")
            .WithScene("Base.tscn", "metadata/data_type = \"Hero\"\nmetadata/data_bind_tooltip_text = \"Name\"")
            .WithFile("Skin.tscn", """
                [gd_scene format=3]
                [ext_resource type="PackedScene" path="res://Base.tscn" id="1"]
                [node name="Skin" instance=ExtResource("1")]
                """);

        Assert.Empty(game.Errors);
        Assert.Contains("no data_context", Assert.Single(game.Warnings), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Unit", null)]
    [InlineData("Hero", null)]
    [InlineData("PanelModel", "root declares [BindView(typeof(Unit))]")]
    public void Build_ScriptOnRoot_RequiresModelOfScene(string model, string? reason)
    {
        var game = new GodotConsumer("Game", Source + "namespace Game { [HanumanInstitute.GodotBindings.BindView(typeof(Unit))] public partial class Card : Godot.Control { } }")
            .WithFile("Card.tscn", $"""
                [gd_scene format=3]
                [node name="Card" type="Control"]
                metadata/data_node_type = "Game.Card"
                metadata/data_type = "{model}"
                """);

        Assert.Equal(reason == null ? 0 : 1, game.Errors.Count(x => reason == null || x.Contains(reason, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("Level | Format=Level {0}", null)]
    [InlineData("Level | Format={0:N0}", null)]
    [InlineData("Bonus | Format={0} coin | Plural={0} coins", null)]
    [InlineData("Level | Format=Open | Context=door", null)]
    [InlineData("Level | Format=Open", "No translation of 'Open' for fr.")]
    [InlineData("Level | Format=Level {0} | Plural=Levels {0}", "with its plural for fr.")]
    [InlineData("Level | Format=Draft {0}", "No translation of 'Draft {0}' for fr.")]
    [InlineData("Level | Format=Empty {0}", "No translation of 'Empty {0}' for fr.")]
    [InlineData("Level | Format=Wrong {0}", "The translation 'Faux {1}' cannot place the values")]
    public void Build_Format_ComparesWithTranslations(string binding, string? warning)
    {
        var game = Game($"""
            [node name="Field" type="Label" parent="."]
            metadata/data_bind = "{binding}"
            """).WithFile("texts.po", """
            msgid ""
            msgstr ""
            "Language: fr\n"

            msgid "Level "
            "{0}"
            msgstr "Niveau {0}"

            msgid "{0} coin"
            msgid_plural "{0} coins"
            msgstr[0] "{0} pièce"
            msgstr[1] "{0} pièces"

            msgctxt "door"
            msgid "Open"
            msgstr "Ouverte"

            #, fuzzy
            msgid "Draft {0}"
            msgstr "Brouillon {0}"

            msgid "Empty {0}"
            msgstr ""

            msgid "Wrong {0}"
            msgstr "Faux {1}"
            """);

        Assert.Empty(game.Errors);
        if (warning == null)
        {
            Assert.Empty(game.Warnings);
        }
        else
        {
            Assert.Contains(warning, Assert.Single(game.Warnings), StringComparison.Ordinal);
        }
    }

    // A game whose main scene holds the nodes, with an item scene that displays a hero.
    private static GodotConsumer Game(string nodes, string resources = "") => new GodotConsumer("Game", Source)
        .WithScene("HeroCard.tscn", "metadata/data_type = \"Hero\"")
        .WithFile("PanelView.tscn", $"""
            [gd_scene format=3]
            {resources}
            [node name="PanelView" type="Control"]
            metadata/data_type = "PanelModel"
            {nodes}
            """);
}
