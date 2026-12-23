using System;
using HanumanInstitute.GodotBindings.Generators;

namespace HanumanInstitute.GodotBindings.Generators.Tests;

/// <summary>
/// Compiles declarations against the public runtime and reports mistakes at the game source.
/// </summary>
public class GodotBindingGeneratorTests
{
    private static readonly string s_projectDirectory = Path.GetFullPath("GodotConsumer");
    private static readonly MetadataReference[] s_references = GetReferences();

    private const string View = """
        #nullable enable
        using Godot;
        using HanumanInstitute.GodotBindings;
        public class State { public string Name { get; set; } = ""; }
        public class Model { public State? Selection { get; set; } public int Count { get; } }
        [BindView(typeof(Model))]
        public partial class PanelView : Control
        {
            DECLARATION
        }
        """;

    private const string State = """
        #nullable enable
        using Godot;
        public enum Difficulty { Easy, Hard }
        public class State { public string Name { get; set; } = ""; public int Level { get; set; } public Texture2D? Icon => null; }
        public class Form : System.ComponentModel.INotifyDataErrorInfo
        {
            public string Name { get; set; } = "";
            public bool HasErrors => false;
            public event System.EventHandler<System.ComponentModel.DataErrorsChangedEventArgs>? ErrorsChanged;
            public System.Collections.IEnumerable GetErrors(string? propertyName) => System.Array.Empty<string>();
        }
        public class Model
        {
            public Form Form { get; } = new();
            public System.Collections.ObjectModel.ObservableCollection<State> Picked { get; } = [];
            public System.Collections.ObjectModel.ObservableCollection<int> PickedLevels { get; } = [];
            public State? Selection { get; set; }
            public State? ReadOnlySelection => Selection;
            public State[] Rows => [];
            public Texture2D? Icon => null;
            public int Count { get; }
            public int Level { get; set; }
            public float Speed { get; set; }
            public bool Muted { get; set; }
            public Difficulty Difficulty { get; set; }
            public Difficulty[] Difficulties => [];
            public System.Windows.Input.ICommand Run => null!;
            public CommunityToolkit.Mvvm.Input.IRelayCommand<int> Use => null!;
            public System.Collections.Generic.List<State> Party { get; } = [];
            public System.Collections.Generic.Dictionary<Difficulty, int> Scores { get; } = [];
            public Color Tint { get; set; }
            public double? Bonus { get; set; }
        }
        public class RomanConverter(string letters) : HanumanInstitute.GodotBindings.IBindingConverter<int, string>
        {
            public string Convert(int value, System.Globalization.CultureInfo culture) => letters;
        }
        public class RatioConverter : HanumanInstitute.GodotBindings.IBindingConverter<(int, float), double>
        {
            public double Convert((int, float) value, System.Globalization.CultureInfo culture) => 0;
        }
        public class LevelFlag : HanumanInstitute.GodotBindings.IBindingConverter<int, bool>
        {
            public bool Convert(int value, System.Globalization.CultureInfo culture) => value > 0;
        }
        namespace CommunityToolkit.Mvvm.Input { public interface IRelayCommand<T> : System.Windows.Input.ICommand { } }
        public class StateInstance : HanumanInstitute.GodotBindings.IMultiMeshTemplate<State>
        {
            public void Write(State item, HanumanInstitute.GodotBindings.MultiMeshInstanceWriter instance) { }
        }
        public class AnyInstance : HanumanInstitute.GodotBindings.IMultiMeshTemplate<object>
        {
            public void Write(object item, HanumanInstitute.GodotBindings.MultiMeshInstanceWriter instance) { }
        }
        public class StateSelector : HanumanInstitute.GodotBindings.IMultiMeshSelector<State>
        {
            public string? Select(State item) => item.Name;
            public void Write(State item, HanumanInstitute.GodotBindings.MultiMeshInstanceWriter instance) { }
        }
        public class LevelInstance : HanumanInstitute.GodotBindings.IMultiMeshTemplate<int>
        {
            public void Write(int item, HanumanInstitute.GodotBindings.MultiMeshInstanceWriter instance) { }
        }
        """;

    [Theory]
    [InlineData("Label", "bind = \"Selection.Missing\"", "Missing")]
    [InlineData("SpinBox", "bind = \"Count | Mode=TwoWay\"", "setters")]
    [InlineData("LineEdit", "bind = \"Count | Signal=text_submitted\"", "setters")]
    [InlineData("Button", "command = \"Selection.Name\"", "ICommand")]
    [InlineData("VBoxContainer", "items = \"Count | res://Row.tscn\"", "IReadOnlyList")]
    [InlineData("LineEdit", "bind = \"Difficulty\"", "Mode=OneWay")]
    [InlineData("LineEdit", "command_Missing = \"Run\"", "Missing")]
    [InlineData("LineEdit", "bind = \"Selection.Name | Signal=Missing\"", "Missing")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | ItemCommand=Use\"", "expects Int32")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | SelectedItem=ReadOnlySelection\"", "setter")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | ItemCommand=Run | ItemValuePath=Name\"", "SelectedItem")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | ItemCommand=Run | SelectedItem=Count\"", "must accept")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | ItemTextPath=Name\"", "OptionButton")]
    [InlineData("OptionButton", "items = \"Rows\"", "SelectedItem")]
    [InlineData("OptionButton", "items = \"Rows | SelectedItem=ReadOnlySelection\"", "setter")]
    [InlineData("OptionButton", "items = \"Rows | SelectedItem=Selection | ItemTextPath=Missing\"", "Missing")]
    [InlineData("OptionButton", "items = \"Rows | SelectedItem=Level\"", "must accept")]
    [InlineData("OptionButton", "items = \"Rows | res://Row.tscn | SelectedItem=Selection\"", "ItemTextPath")]
    [InlineData("OptionButton", "items = \"Rows | SelectedItem=Selection | ItemCommand=Run\"", "ItemCommand")]
    [InlineData("OptionButton", "items = \"Level | SelectedItem=Level\"", "IReadOnlyList")]
    [InlineData("CheckButton", "bind = \"Selection.Name | Converter=StringToBoolConverter\"", "ITwoWayBindingConverter")]
    [InlineData("Label", "bind = \"Level | Format={1} points\"", "Invalid format")]
    [InlineData("SpinBox", "bind = \"Level | Format={0} points\"", "string target")]
    [InlineData("LineEdit", "bind = \"Selection.Name | Format={0}!\"", "Mode=OneWay")]
    [InlineData("Label", "bind_visible = \"!Level\"", "bool")]
    [InlineData("Label", "bind = \"!Muted\"", "bool")]
    [InlineData("Label", "bind = \"Selection.Name | Converter=Missing\"", "Unknown converter")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | RowHeight=20\"", "ScrollContainer")]
    [InlineData("Node3D", "bind = \"Level\"", "'Text' is not a property")]
    [InlineData("MultiMeshInstance3D", "items = \"Rows\"", "requires Instance")]
    [InlineData("MultiMeshInstance3D", "items = \"Rows | Instance=LevelInstance\"", "must implement IMultiMeshTemplate<State>")]
    [InlineData("MultiMeshInstance3D", "items = \"Rows | Instance=Missing\"", "Unknown instance template")]
    [InlineData("MultiMeshInstance3D", "items = \"Rows | res://Row.tscn | Instance=StateInstance\"", "an item scene")]
    [InlineData("MultiMeshInstance2D", "items = \"Rows | Instance=StateInstance | ItemCommand=Run\"", "ItemCommand")]
    [InlineData("Node3D", "items = \"Rows | Instance=StateInstance\"", "IMultiMeshSelector<State>")]
    [InlineData("MultiMeshInstance3D", "items = \"Rows | Instance=StateSelector\"", "parent of the MultiMeshInstance nodes")]
    [InlineData("Node3D", "items = \"Rows | res://Row.tscn | Instance=StateSelector\"", "an item scene")]
    [InlineData("Label", "bind = \"Level | ConverterParameter=5\"", "requires a Converter")]
    [InlineData("Label", "bind = \"Level | Converter=RomanConverter\"", "requires ConverterParameter")]
    [InlineData("Label", "bind = \"Level, Speed\"", "several values")]
    [InlineData("ProgressBar", "bind = \"Level, Speed\"", "several values")]
    [InlineData("LineEdit", "bind = \"Selection.Name, Level | Format={0}{1} | Mode=TwoWay\"", "only display")]
    [InlineData("Label", "bind = \"Level, Speed | Format={2}\"", "Invalid format")]
    [InlineData("Label", "bind = \"!Muted, Muted | Format={0}{1}\"", "single bool")]
    [InlineData("Label", "bind = \"Speed | Format={0} | Plural={0}s\"", "whole number")]
    [InlineData("Label", "bind = \"Level | Plural={0}s\"", "Plural requires Format")]
    [InlineData("Label", "bind = \"Level | Culture=Nowhere!\"", "Unknown culture")]
    [InlineData("Label", "bind = \"Selection.Name | Culture=fr-FR\"", "Culture applies")]
    [InlineData("CheckButton", "bind = \"Muted | FallbackValue=maybe\"", "not a valid bool")]
    [InlineData("Label", "bind = \"Party[x].Name\"", "no readable index")]
    [InlineData("Label", "bind = \"Party[0.Name\"", "unclosed index")]
    [InlineData("Label", "bind = \"Tint | Target=theme_override_colors/font_color | Mode=TwoWay\"", "only displays")]
    [InlineData("Label", "bind_text = \"Level | Target=text\"", "Unknown bind option")]
    [InlineData("OptionButton", "items = \"Rows | SelectedItems=Picked\"", "requires an ItemList")]
    [InlineData("ItemList", "items = \"Rows | SelectedItems=PickedLevels\"", "must be a list of State")]
    [InlineData("ItemList", "items = \"Rows\"", "SelectedItem or SelectedItems")]
    [InlineData("TabBar", "items = \"Rows | SelectedItem=Selection | ItemIconPath=Name\"", "Texture2D")]
    [InlineData("TabContainer", "items = \"Rows | res://Row.tscn | ItemCommand=Use\"", "does not support ItemCommand")]
    [InlineData("TabContainer", "items = \"Rows | res://Row.tscn | SelectedItems=Picked\"", "does not support SelectedItems")]
    [InlineData("TabContainer", "items = \"Rows | res://Row.tscn | SelectedItem=ReadOnlySelection\"", "accessible setter")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | ItemWidth=20\"", "ScrollContainer")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | RowHeight=Auto\"", "ScrollContainer")]
    [InlineData("ScrollContainer", "items = \"Rows | res://Row.tscn | RowHeight=Auto | ItemWidth=40\"", "fixed size")]
    [InlineData("ScrollContainer", "items = \"Rows | res://Row.tscn | RowHeight=0\"", "positive size or Auto")]
    [InlineData("ScrollContainer", "items = \"Rows | res://Row.tscn | ItemWidth=Auto\"", "ItemWidth requires a positive size")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | ItemIconPath=Icon\"", "ItemList")]
    [InlineData("TextureRect", "errors = \"Form.Name\"", "shows text")]
    [InlineData("Label", "errors = \"Selection.Name\"", "INotifyDataErrorInfo")]
    [InlineData("Label", "errors = \"Form.Missing\"", "Missing")]
    [InlineData("Label", "errors = \".\"", "INotifyDataErrorInfo")]
    public void Generate_InvalidBinding_ReportsSceneLine(string control, string binding, string reason)
    {
        var scene = BoundScene(control, binding);

        var diagnostic = Assert.Single(Compile(State, scene: scene), d => d.Id == "GDB001");

        Assert.Contains(reason, diagnostic.GetMessage());
        Assert.Equal(scene.Path, diagnostic.Location.GetLineSpan().Path);
        Assert.Equal(4, diagnostic.Location.GetLineSpan().StartLinePosition.Line);
    }

    [Theory]
    [InlineData("Label", "bind = \"Level\"")]
    [InlineData("Label", "bind = \"Level | Format={0:N0} points\"")]
    [InlineData("Label", "bind = \"Selection.Level | Format={0} points | FallbackValue=None\"")]
    [InlineData("Label", "bind = \"Selection.Name | Format=Hello {0}\"")]
    [InlineData("Label", "bind = \"Difficulty\"")]
    [InlineData("LineEdit", "bind = \"Level | Mode=OneWay\"")]
    [InlineData("LineEdit", "bind = \"Selection.Name\"")]
    [InlineData("LineEdit", "bind = \"Selection.Name | Signal=text_submitted\"")]
    [InlineData("SpinBox", "bind = \"Level\"")]
    [InlineData("SpinBox", "bind = \"Speed\"")]
    [InlineData("OptionButton", "bind = \"Difficulty\"")]
    [InlineData("OptionButton", "items = \"Rows | SelectedItem=Selection\"")]
    [InlineData("OptionButton", "items = \"Rows | SelectedItem=Selection | ItemTextPath=Name\"")]
    [InlineData("OptionButton", "items = \"Rows | SelectedItem=Level | ItemValuePath=Level | ItemTextPath=Name\"")]
    [InlineData("OptionButton", "items = \"Difficulties | SelectedItem=Difficulty\"")]
    [InlineData("CheckButton", "bind = \"!Muted\"")]
    [InlineData("Button", "bind_disabled = \"!Muted\"")]
    [InlineData("Label", "bind_visible = \"Selection.Name | Converter=StringToBoolConverter\"")]
    [InlineData("ProgressBar", "bind = \"Count\"")]
    [InlineData("TextureProgressBar", "bind = \"Count\"")]
    [InlineData("TextureRect", "bind = \"Icon\"")]
    [InlineData("Node3D", "items = \"Rows | res://Row.tscn\"")]
    [InlineData("Node3D", "bind_visible = \"Muted\"")]
    [InlineData("Label3D", "bind = \"Selection.Name\"")]
    [InlineData("Node2D", "items = \"Rows | res://Row.tscn\"")]
    [InlineData("MultiMeshInstance3D", "items = \"Rows | Instance=StateInstance\"")]
    [InlineData("MultiMeshInstance2D", "items = \"Rows | Instance=AnyInstance\"")]
    [InlineData("Node3D", "items = \"Rows | Instance=StateSelector\"")]
    [InlineData("Label", "bind = \"Level | Format=SCORE_KEY\"")]
    [InlineData("Label", "bind = \"Level | Format={0} coin | Plural={0} coins\"")]
    [InlineData("Label", "bind = \"Level | Converter=RomanConverter | ConverterParameter=Upper\"")]
    [InlineData("Label", "bind = \"Level | Converter=RomanConverter | ConverterParameter=Upper | Format=Level {0}\"")]
    [InlineData("Label", "bind = \"Level, Speed | Format={0} at {1:N1}\"")]
    [InlineData("Label", "bind = \"Selection.Name, Selection.Level | Format={0}: {1}\"")]
    [InlineData("ProgressBar", "bind = \"Level, Speed | Converter=RatioConverter\"")]
    [InlineData("Label", "bind = \"Speed | Culture=fr-FR\"")]
    [InlineData("Label", "bind = \"Speed | Culture=Invariant | Format={0:N2}\"")]
    [InlineData("Label", "bind = \"Level | Converter=RomanConverter | ConverterParameter=Upper | Culture=fr\"")]
    [InlineData("Button", "bind_disabled = \"Selection.Name | Converter=StringToBoolConverter | FallbackValue=true\"")]
    [InlineData("CheckButton", "bind = \"Selection.Level | Converter=LevelFlag | Mode=OneWay | FallbackValue=false\"")]
    [InlineData("TextureRect", "bind = \"Icon | FallbackValue=res://icon.png\"")]
    [InlineData("SpinBox", "bind = \"Selection.Level | Mode=OneWay | FallbackValue=5\"")]
    [InlineData("ProgressBar", "bind = \"Bonus | FallbackValue=42\"")]
    [InlineData("Label", "bind = \"Tint | Target=theme_override_colors/font_color\"")]
    [InlineData("Label", "bind = \"Level | Target=material:shader_parameter/level\"")]
    [InlineData("Label", "bind = \"Party[0].Name\"")]
    [InlineData("LineEdit", "bind = \"Party[0].Name\"")]
    [InlineData("SpinBox", "bind = \"Scores[Hard]\"")]
    [InlineData("Label", "bind = \"Selection.Name | Format=a \\\\| b {0}\"")]
    [InlineData("ItemList", "items = \"Rows | SelectedItem=Selection | ItemTextPath=Name\"")]
    [InlineData("TabBar", "items = \"Rows | SelectedItem=Selection | ItemTextPath=Name | ItemIconPath=Icon\"")]
    [InlineData("TabContainer", "items = \"Rows | res://Row.tscn | SelectedItem=Selection | ItemTextPath=Name | ItemIconPath=Icon\"")]
    [InlineData("TabContainer", "items = \"Rows | res://Row.tscn\"")]
    [InlineData("TabContainer", "bind = \"Level\"")]
    [InlineData("TabBar", "bind = \"Level\"")]
    [InlineData("FoldableContainer", "bind = \"Muted\"")]
    [InlineData("ColorPicker", "bind = \"Tint\"")]
    [InlineData("OptionButton", "items = \"Rows | SelectedItem=Selection | ItemIconPath=Icon\"")]
    [InlineData("ItemList", "items = \"Rows | SelectedItems=Picked | ItemTextPath=Name\"")]
    [InlineData("ItemList", "items = \"Rows | SelectedItems=PickedLevels | ItemValuePath=Level\"")]
    [InlineData("ScrollContainer", "items = \"Rows | res://Row.tscn | RowHeight=20 | ItemWidth=40 | SelectedItem=Selection\"")]
    [InlineData("ScrollContainer", "items = \"Rows | res://Row.tscn | ItemWidth=40\"")]
    [InlineData("ScrollContainer", "items = \"Rows | res://Row.tscn | RowHeight=Auto | SelectedItem=Selection\"")]
    [InlineData("Label", "errors = \"Form.Name\"")]
    public void Generate_ValidBinding_Compiles(string control, string binding)
    {
        var errors = Compile(State, scene: BoundScene(control, binding));

        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(x => x.ToString())));
    }

    [Fact]
    public void Generate_TextLineStartingWithBracket_KeepsNodeBindings()
    {
        var scene = new SceneText("""
            [gd_scene format=3]
            [node name="Panel" type="Control"]
            metadata/data_type = "Model"
            [node name="Help" type="RichTextLabel" parent="."]
            text = "Controls: \"keys\"
            [b]WASD[/b] move
            [node name=\"Fake\"]"
            metadata/data_bind_visible = "Missing"
            """);

        var diagnostic = Assert.Single(Compile(State, scene: scene), d => d.Id == "GDB001");

        Assert.Contains("Missing", diagnostic.GetMessage());
        Assert.Equal(7, diagnostic.Location.GetLineSpan().StartLinePosition.Line);
    }

    [Fact]
    public void Generate_MultilineBinding_DiagnosesDeclaration()
    {
        var scene = BoundScene("Label", "bind = \"Level |\nFormat={0} points\"");

        var diagnostic = Assert.Single(Compile(State, scene: scene), d => d.Id == "GDB001");

        Assert.Contains("one line", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("Level", "")]
    [InlineData("Missing", "Missing")]
    public void Generate_InheritedSceneControl_ResolvesItsType(string path, string error)
    {
        var template = new SceneText("""
            [gd_scene format=3]
            [node name="Template" type="Control"]
            [node name="Card" type="VBoxContainer" parent="."]
            [node name="Title" type="Label" parent="Card"]
            """, "Template.tscn");
        var scene = new SceneText($$"""
            [gd_scene format=3]
            [ext_resource type="PackedScene" path="res://Template.tscn" id="1"]
            [node name="Panel" instance=ExtResource("1")]
            metadata/data_type = "Model"
            [node name="Title" parent="Card" index="0"]
            metadata/data_bind = "{{path}}"
            """);

        var messages = Errors(Generate(State, null, template, scene));

        Assert.Equal(error.Length == 0 ? 0 : 1, messages.Length);
        Assert.All(messages, x => Assert.Contains(error, x));
    }

    [Fact]
    public void Generate_InheritedScene_MergesBindings()
    {
        var template = new SceneText("""
            [gd_scene format=3]
            [node name="Template" type="Control"]
            metadata/data_type = "State"
            [node name="Title" type="Label" parent="."]
            metadata/data_bind = "Name"
            [node name="Cancel" type="Button" parent="."]
            metadata/data_bind_tooltip_text = "Level"
            """, "Template.tscn");
        var scene = new SceneText("""
            [gd_scene format=3]
            [ext_resource type="PackedScene" path="res://Template.tscn" id="1"]
            [node name="Panel" instance=ExtResource("1")]
            metadata/data_type = "Model"
            [node name="Title" parent="." index="0"]
            metadata/data_bind = "Speed"
            [node name="Accept" type="Button" parent="."]
            """);

        var result = Generate(State, null, template, scene);

        Assert.Empty(Errors(result));
        var panel = result.Compilation.SyntaxTrees.Select(x => x.ToString()).Single(x => x.Contains(" Panel { get; }", StringComparison.Ordinal));
        Assert.Contains("model.@Speed", panel);
        Assert.Contains("model.@Level", panel);
        Assert.DoesNotContain("model.@Name", panel);
    }

    [Theory]
    [InlineData("Player", "")]
    [InlineData("ViewModels.Player", "")]
    [InlineData("My.Game.ViewModels.Player", "")]
    [InlineData("Enemy", "Use the qualified name")]
    [InlineData("Outside", "Cannot find the model type 'Outside'")]
    public void Generate_ModelName_ResolvesUnderRootNamespace(string model, string error)
    {
        const string Source = """
            namespace My.Game.ViewModels { public class Player { } public class Enemy { } }
            namespace My.Game.Combat { public class Enemy { } }
            namespace Other { public class Outside { } }
            """;
        var scene = new SceneText($$"""
            [gd_scene format=3]
            [node name="Panel" type="Control"]
            metadata/data_type = "{{model}}"
            """);

        var messages = Errors(Generate(Source, "My.Game", scene));

        Assert.Equal(error.Length == 0 ? 0 : 1, messages.Length);
        Assert.All(messages, x => Assert.Contains(error, x));
    }

    [Fact]
    public void Generate_InheritedEventPath_Compiles()
    {
        var source = View.Replace("public class State {", "public class Signals { public event System.Action<int>? Hit; } public class State : Signals {")
            .Replace("DECLARATION", "[Subscribe(\"Selection.Hit\")] void OnHit(int damage) { }");

        var errors = Compile(source);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("protected", "", 1)]
    [InlineData("protected virtual", "protected override void OnHit() { }", 1)]
    [InlineData("protected virtual", "[Subscribe(\"Selection.Hit\")] protected override void OnHit() { }", 1)]
    [InlineData("public", "[Subscribe(\"Selection.Hit\")] void OnStrike() { }", 1)]
    public void Generate_InheritedSubscription_SubscribesOnce(string access, string declaration, int expected)
    {
        var source = View.Replace("public class State {", "public class Signals { public event System.Action? Hit; } public class State : Signals {")
            .Replace(": Control", ": UnitBase")
            .Replace("DECLARATION", declaration) +
            $"public abstract partial class UnitBase : Control {{ [Subscribe(\"Selection.Hit\")] {access} void OnHit() {{ }} }}";

        var result = GenerateBindings(source);

        Assert.Empty(Errors(result));
        var code = string.Concat(result.Compilation.SyntaxTrees.Select(x => x.ToString()));
        Assert.Equal(expected, code.Split("this.@OnHit(").Length - 1);
    }

    [Fact]
    public void Generate_InheritedPrivateSubscription_Diagnoses()
    {
        var source = View.Replace("public class State {", "public class Signals { public event System.Action? Hit; } public class State : Signals {")
            .Replace(": Control", ": UnitBase")
            .Replace("DECLARATION", "") +
            "public abstract partial class UnitBase : Control { [Subscribe(\"Selection.Hit\")] void OnHit() { } }";

        var errors = Compile(source);

        var diagnostic = Assert.Single(errors, d => d.Id == "GDB001");
        Assert.Contains("protected or public", diagnostic.GetMessage());
    }

    [Fact]
    public void Generate_BindViewOnNode3D_Compiles()
    {
        var source = View.Replace(": Control", ": Node3D")
            .Replace("public class State {", "public class Signals { public event System.Action<int>? Hit; } public class State : Signals {")
            .Replace("DECLARATION", "[Subscribe(\"Selection.Hit\")] void OnHit(int damage) { }");

        var errors = Compile(source);

        Assert.Empty(errors);
    }

    [Fact]
    public void Generate_Node3DSceneRoot_Compiles()
    {
        var scene = new SceneText("""
            [gd_scene format=3]
            [node name="Unit" type="Node3D"]
            metadata/data_type = "Model"
            metadata/data_bind_visible = "Muted"
            [node name="Caption" type="Label3D" parent="."]
            metadata/data_bind = "Selection.Name"
            """);

        var errors = Compile(State, scene: scene);

        Assert.Empty(errors);
    }

    [Fact]
    public void Generate_ModelBoundHook_Compiles()
    {
        var source = View.Replace("DECLARATION", "public Model? Bound { get; private set; } partial void OnModelBound(Model model) => Bound = model;");

        var errors = Compile(source);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("[Subscribe(\"Missing.Hit\")] void OnHit() { }", "Missing")]
    [InlineData("[Subscribe(\"Selection.Name\")] void OnHit() { }", "event")]
    [InlineData("[Subscribe(\"Count.Hit\")] void OnHit() { }", "reference-type")]
    public void Generate_InvalidEventPath_DiagnosesDeclaration(string declaration, string reason)
    {
        var source = View.Replace("DECLARATION", declaration);

        var errors = Compile(source);

        var diagnostic = Assert.Single(errors, d => d.Id == "GDB001");
        Assert.Contains(reason, diagnostic.GetMessage());
        Assert.True(diagnostic.Location.IsInSource);
    }

    [Fact]
    public void Generate_UnannotatedView_DiagnosesMissingModel()
    {
        var source = View.Replace("[BindView(typeof(Model))]", "")
            .Replace("DECLARATION", "public event System.Action? Hit; [Subscribe(\"Hit\")] void OnHit() { }");

        var errors = Compile(source);

        Assert.Contains(errors, d => d.Id == "GDB001" && d.GetMessage().Contains("BindView"));
    }

    [Theory]
    [InlineData("LineEdit", "PlayerName")]
    [InlineData("Label", "PlayerName")]
    [InlineData("Label", "Coins")]
    public void Generate_PeerGeneratedProperty_CompilesConsumer(string control, string property)
    {
        const string PeerModel = "public partial class Model { public string PlayerName { get; set; } = string.Empty; public int Coins { get; } }";

        var errors = Compile(State.Replace("public class Model", "public partial class Model"), PeerModel,
            BoundScene(control, $"bind = \"{property}\""));

        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(x => x.ToString())));
    }

    [Fact]
    public void Generate_PeerGeneratedPropertyOnBaseModel_CompilesConsumer()
    {
        const string PeerModel = "public partial class ModelBase { public string PlayerName { get; set; } = string.Empty; }";

        var errors = Compile(State.Replace("public class Model", "public partial class ModelBase { } public class Model : ModelBase"), PeerModel,
            BoundScene("LineEdit", "bind = \"PlayerName\""));

        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(x => x.ToString())));
    }

    private const string CommandSource = """
        #nullable enable
        using Godot;
        using CommunityToolkit.Mvvm.Input;
        public enum Difficulty { Easy, Hard }
        public partial class Model
        {
            public System.Windows.Input.ICommand Run => null!;
            public string Title => "";
            public IRelayCommand<string> Open => null!;
            public IRelayCommand<int> Buy => null!;
            public IRelayCommand<int?> Sell => null!;
            public IRelayCommand<bool> Mute => null!;
            public IRelayCommand<Difficulty> Start => null!;
            [RelayCommand] private void Choose(Difficulty difficulty) { }
            [RelayCommand] private void OnPick(int item) { }
            [RelayCommand] private System.Threading.Tasks.Task LoadAsync(int slot, System.Threading.CancellationToken token) => null!;
            [RelayCommand] private void Reset() { }
        }
        namespace CommunityToolkit.Mvvm.Input
        {
            public interface IRelayCommand<T> : System.Windows.Input.ICommand { }
            public class RelayCommandAttribute : System.Attribute { }
        }
        """;

    // What the command toolkit adds to the model in the same compiler pass.
    private const string PeerCommands = """
        public partial class Model
        {
            public System.Windows.Input.ICommand ChooseCommand => null!;
            public System.Windows.Input.ICommand PickCommand => null!;
            public System.Windows.Input.ICommand LoadCommand => null!;
            public System.Windows.Input.ICommand OtherCommand => null!;
        }
        """;

    [Theory]
    [InlineData("Run | Parameter=Inbox", "\"Inbox\"")]
    [InlineData("Open | Parameter=5", "\"5\"")]
    [InlineData("Open | Parameter=", "\"\"")]
    [InlineData("Buy | Parameter=-5", "-5")]
    [InlineData("Sell | Parameter=5", "5")]
    [InlineData("Mute | Parameter=true", "true")]
    [InlineData("Start | Parameter=Hard", "global::Difficulty.@Hard")]
    [InlineData("ChooseCommand | Parameter=Hard", "global::Difficulty.@Hard")]
    [InlineData("PickCommand | Parameter=5", "5")]
    [InlineData("LoadCommand | Parameter=5", "5")]
    [InlineData("OtherCommand | Parameter=5", "\"5\"")]
    public void Generate_CommandParameter_ConvertsToCommandType(string command, string expected)
    {
        var scene = BoundScene("Button", $"command = \"{command}\"");

        var (compilation, diagnostics) = Generate(CommandSource, null, scene);

        Assert.Empty(diagnostics);
        Assert.Contains($"_ => {expected});", string.Concat(compilation.SyntaxTrees), StringComparison.Ordinal);
        Assert.Empty(Compile(CommandSource, PeerCommands, scene));
    }

    [Theory]
    [InlineData("HSlider", "command_value_changed = \"PickCommand\"", "invoke(unchecked((int)global::System.Math.Round(arg0)))")]
    [InlineData("HSlider", "command_value_changed = \"LoadCommand\"", "invoke(unchecked((int)global::System.Math.Round(arg0)))")]
    [InlineData("OptionButton", "command_item_selected = \"ChooseCommand\"", "invoke(unchecked((global::Difficulty)(arg0)))")]
    [InlineData("HSlider", "command_value_changed = \"ResetCommand\"", "invoke(arg0)")]
    [InlineData("HSlider", "command_value_changed = \"OtherCommand\"", "invoke(arg0)")]
    public void Generate_ToolkitCommandOnSignal_ConvertsTheArgument(string control, string command, string expected)
    {
        var (compilation, diagnostics) = Generate(CommandSource, null, BoundScene(control, command));

        Assert.Empty(diagnostics);
        Assert.Contains(expected, string.Concat(compilation.SyntaxTrees), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("LineEdit", "command_text_submitted = \"PickCommand\"", "PickCommand expects Int32 but receives String")]
    [InlineData("Button", "command = \"PickCommand | ParameterPath=Title\"", "PickCommand expects Int32 but receives String")]
    public void Generate_ToolkitCommandWithAnotherType_DiagnosesDeclaration(string control, string command, string reason)
    {
        var diagnostic = Assert.Single(Generate(CommandSource, null, BoundScene(control, command)).Diagnostics);

        Assert.Equal("GDB001", diagnostic.Id);
        Assert.Contains(reason, diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("LineEdit", "Count")]
    [InlineData("HSlider", "Count")]
    [InlineData("LineEdit", "Count | Format={0} items")]
    public void Generate_ReadOnlyPropertyOnEditor_OnlyDisplays(string control, string binding)
    {
        var (compilation, diagnostics) = Generate(State, null, BoundScene(control, $"bind = \"{binding}\""));

        Assert.Empty(diagnostics);
        Assert.Contains("BindingMode)1,", string.Concat(compilation.SyntaxTrees), StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_CommandParameterOnSignal_ReplacesItsArguments()
    {
        Assert.Empty(Compile(CommandSource, scene: BoundScene("LineEdit", "command_text_submitted = \"Buy | Parameter=5\"")));
    }

    [Theory]
    [InlineData("Buy | Parameter=Five", "'Five' is not a valid int for Buy")]
    [InlineData("Start | Parameter=Medium", "'Medium' is not a valid Difficulty for Start")]
    [InlineData("ChooseCommand | Parameter=Medium", "'Medium' is not a valid Difficulty for ChooseCommand")]
    [InlineData("ResetCommand | Parameter=5", "ResetCommand takes no parameter")]
    [InlineData("Buy | Parameter=5 | ParameterPath=Run", "not both")]
    public void Generate_InvalidCommandParameter_DiagnosesDeclaration(string command, string reason)
    {
        var diagnostic = Assert.Single(Generate(CommandSource, null, BoundScene("Button", $"command = \"{command}\"")).Diagnostics);

        Assert.Equal("GDB001", diagnostic.Id);
        Assert.Contains(reason, diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    private const string MethodSource = """
        #nullable enable
        using Godot;
        using Avalonia.Metadata;
        public enum Difficulty { Easy, Hard }
        public class Section { public void Close() { } }
        public class Model : System.ComponentModel.INotifyPropertyChanged
        {
            public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
            public bool IsDirty { get; set; }
            public Section? Current { get; set; }
            public int[] Rows { get; } = [];
            public void Save() { }
            [DependsOn(nameof(IsDirty))] public bool CanSave(object? parameter) => IsDirty;
            public void Reload() { }
            [HanumanInstitute.GodotBindings.DependsOn(nameof(IsDirty))] public bool CanReload(object? parameter) => IsDirty;
            public void Start(Difficulty difficulty) { }
            public System.Threading.Tasks.Task LoadAsync(int slot) => System.Threading.Tasks.Task.CompletedTask;
            public void Pick(int row) { }
            public void Rename(string name) { }
            public void Twice() { }
            public void Twice(int count) { }
            public void Bad() { }
            public bool CanBad() => true;
            public void Typo() { }
            [DependsOn("Missing")] public bool CanTypo(object? parameter) => true;
        }
        namespace Avalonia.Metadata
        {
            [System.AttributeUsage(System.AttributeTargets.All, AllowMultiple = true)]
            public sealed class DependsOnAttribute(string name) : System.Attribute { public string Name { get; } = name; }
        }
        """;

    [Theory]
    [InlineData("Button", "command = \"Save\"", "watch.Track(target, \"IsDirty\"); return new global::HanumanInstitute.GodotBindings.Compiled.MethodCommand(parameter => target.@Save(), parameter => target.@CanSave(parameter));")]
    [InlineData("Button", "command = \"Reload\"", "watch.Track(target, \"IsDirty\"); return new global::HanumanInstitute.GodotBindings.Compiled.MethodCommand(parameter => target.@Reload(), parameter => target.@CanReload(parameter));")]
    [InlineData("Button", "command = \"Start | Parameter=Hard\"", "_ => global::Difficulty.@Hard")]
    [InlineData("Button", "command = \"LoadAsync | Parameter=3\"", "MethodCommand.Observe(target.@LoadAsync(global::HanumanInstitute.GodotBindings.Compiled.MethodCommand.Argument<int>(parameter)))")]
    [InlineData("Button", "command = \"Current.Close\"", "var target = model.@Current; if ((object?)target is null) return default!;")]
    [InlineData("LineEdit", "command_text_submitted = \"Rename\"", "target.@Rename(")]
    [InlineData("Button", "command = \"Rename\"", "target.@Rename(")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | ItemCommand=Pick\"", "target.@Pick(")]
    public void Generate_MethodCommand_RunsMethod(string control, string binding, string expected)
    {
        var scene = BoundScene(control, binding);

        var (compilation, diagnostics) = Generate(MethodSource, null, scene);

        Assert.Empty(diagnostics);
        Assert.Contains(expected, string.Concat(compilation.SyntaxTrees), StringComparison.Ordinal);
        Assert.Empty(Compile(MethodSource, scene: scene));
    }

    [Theory]
    [InlineData("Button", "command = \"Twice\"", "one method that takes no parameter or one")]
    [InlineData("Button", "command = \"Bad\"", "CanBad must take an object parameter and return bool")]
    [InlineData("Button", "command = \"Typo\"", "names Missing, which Model doesn't declare")]
    [InlineData("Button", "command = \"Save | Parameter=5\"", "Save takes no parameter")]
    [InlineData("Button", "command = \"Pick\"", "Pick requires an Int32. Set Parameter or ParameterPath")]
    [InlineData("LineEdit", "command_focus_exited = \"Start\"", "Start requires a Difficulty. Set Parameter or ParameterPath")]
    [InlineData("PopupMenu", "items = \"Rows | ItemCommand=Pick | ItemValuePath=Level\"", "ItemValuePath requires SelectedItem")]
    [InlineData("Button", "command = \"Start | Parameter=Medium\"", "'Medium' is not a valid Difficulty for Start")]
    [InlineData("VBoxContainer", "items = \"Rows | res://Row.tscn | ItemCommand=Start\"", "Start expects Difficulty but receives Int32")]
    public void Generate_InvalidMethodCommand_DiagnosesDeclaration(string control, string binding, string reason)
    {
        var diagnostic = Assert.Single(Generate(MethodSource, null, BoundScene(control, binding)).Diagnostics);

        Assert.Equal("GDB001", diagnostic.Id);
        Assert.Contains(reason, diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_EventArgumentMismatch_DiagnosesSubscription()
    {
        var source = View.Replace("DECLARATION", "[Subscribe(\"Presented\")] void Draw(string wrong) { }")
            .Replace("public int Count", "public event System.Action<int>? Presented; public int Count");

        Assert.Single(Compile(source), x => x.Id == "GDB001");
    }

    [Fact]
    public void Generate_MissingSceneProperty_ReportsSceneLine()
    {
        var scene = new SceneText("""
            [gd_scene format=3]
            [node name="Panel" type="Control"]
            metadata/data_type="Model"
            [node name="Caption" type="Label" parent="."]
            metadata/data_bind = "Selection.Missing"
            """);

        var diagnostic = Assert.Single(Compile(View.Replace("DECLARATION", ""), scene: scene),
            d => d.Id == "GDB001");

        Assert.Contains("Missing", diagnostic.GetMessage());
        Assert.Equal(scene.Path, diagnostic.Location.GetLineSpan().Path);
        Assert.Equal(4, diagnostic.Location.GetLineSpan().StartLinePosition.Line);
    }

    [Fact]
    public void Generate_UnknownSceneMode_NamesTheMode()
    {
        var scene = new SceneText("""
            [gd_scene format=3]
            [node name="Panel" type="Control"]
            metadata/data_type="Model"
            [node name="Caption" type="LineEdit" parent="."]
            metadata/data_bind = "Selection.Name | Mode=Twoway"
            """);

        var diagnostic = Assert.Single(Compile(View.Replace("DECLARATION", ""), scene: scene), d => d.Id == "GDB001");

        Assert.Contains("Unknown binding mode 'Twoway'", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData(".")]
    [InlineData("Selection")]
    public void Generate_ContextOnBindViewScript_Compiles(string path)
    {
        var scene = new SceneText($$"""
            [gd_scene format=3]
            [node name="Panel" type="Control"]
            metadata/data_type="Model"
            [node name="Canvas" type="Control" parent="."]
            metadata/data_node_type="StateView"
            metadata/data_context="{{path}}"
            """);
        var model = path == "." ? "Model" : "State";
        var view = $$"""
            [BindView(typeof({{model}}))]
            public partial class StateView : Control { }
            """;

        var errors = Compile(View.Replace("DECLARATION", "") + view, scene: scene);

        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(x => x.ToString())));
    }

    [Fact]
    public void Generate_ContextOnPlainControl_DiagnosesDeclaration()
    {
        var scene = new SceneText("""
            [gd_scene format=3]
            [node name="Panel" type="Control"]
            metadata/data_type="Model"
            [node name="Canvas" type="Control" parent="."]
            metadata/data_context="."
            """);

        var diagnostic = Assert.Single(Compile(View.Replace("DECLARATION", ""), scene: scene), d => d.Id == "GDB001");

        Assert.Contains("BindView", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData("RowHeight=Auto", ", -1, 0, ")]
    [InlineData("RowHeight=20", ", 20, 0, ")]
    public void Generate_RowHeight_PassesHeightToItems(string option, string expected)
    {
        var result = Generate(State, null, BoundScene("ScrollContainer", $"items = \"Rows | res://Row.tscn | {option}\""));

        Assert.Empty(Errors(result));
        var call = string.Concat(result.Compilation.SyntaxTrees.Select(x => x.ToString())).Split('\n').Single(x => x.Contains("scope.BindItems", StringComparison.Ordinal));
        Assert.Contains(expected, call, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("My.Game", "My.Game.GeneratedScenes")]
    [InlineData("", "GodotConsumer.GeneratedScenes")]
    [InlineData("Game.class", "Game.class.GeneratedScenes")]
    public void Generate_Registry_UsesRootNamespace(string rootNamespace, string registry)
    {
        var scene = new SceneText("""
            [gd_scene format=3]
            [node name="Panel" type="Control"]
            metadata/data_type="Model"
            """);

        var (generated, diagnostics) = Generate(View.Replace("DECLARATION", ""), rootNamespace, scene);

        Assert.DoesNotContain(diagnostics.Concat(generated.GetDiagnostics(TestContext.Current.CancellationToken)),
            d => d.Severity == DiagnosticSeverity.Error);
        Assert.NotNull(generated.GetTypeByMetadataName(registry));
    }

    [Fact]
    public void Generate_InvalidRootNamespace_Diagnoses()
    {
        var (_, diagnostics) = Generate(View.Replace("DECLARATION", ""), "My Game");

        Assert.Contains(diagnostics, d => d.Id == "GDB001" && d.GetMessage().Contains("RootNamespace", StringComparison.Ordinal));
    }

    // A scene of Model with one control that declares one binding, on the fifth line.
    private static SceneText BoundScene(string control, string binding) => new($$"""
        [gd_scene format=3]
        [node name="Panel" type="Control"]
        metadata/data_type = "Model"
        [node name="Field" type="{{control}}" parent="."]
        metadata/data_{{binding}}
        """);

    private static string[] Errors((Compilation Compilation, System.Collections.Immutable.ImmutableArray<Diagnostic> Diagnostics) result) =>
        result.Diagnostics.Concat(result.Compilation.GetDiagnostics(TestContext.Current.CancellationToken))
            .Where(d => d.Severity == DiagnosticSeverity.Error).Select(x => x.ToString()).ToArray();

    // Supplies the project directory that scene paths are resolved against, and the root namespace of the generated registry.
    private class ProjectOptions(string directory, string? rootNamespace = null) : Microsoft.CodeAnalysis.Diagnostics.AnalyzerConfigOptionsProvider
    {
        private static readonly Options s_empty = new([]);
        public override Microsoft.CodeAnalysis.Diagnostics.AnalyzerConfigOptions GlobalOptions { get; } =
            new Options(rootNamespace == null
                ? new() { ["build_property.MSBuildProjectDirectory"] = directory }
                : new() { ["build_property.MSBuildProjectDirectory"] = directory, ["build_property.RootNamespace"] = rootNamespace });
        public override Microsoft.CodeAnalysis.Diagnostics.AnalyzerConfigOptions GetOptions(SyntaxTree tree) => s_empty;
        public override Microsoft.CodeAnalysis.Diagnostics.AnalyzerConfigOptions GetOptions(AdditionalText textFile) => s_empty;
    }

    private class Options(System.Collections.Generic.Dictionary<string, string> values) : Microsoft.CodeAnalysis.Diagnostics.AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value) =>
            values.TryGetValue(key, out value);
    }

    private class SceneText(string contents, string fileName = "Panel.tscn") : AdditionalText
    {
        public override string Path => System.IO.Path.Combine(s_projectDirectory, fileName);
        public override Microsoft.CodeAnalysis.Text.SourceText GetText(System.Threading.CancellationToken token = default) =>
            Microsoft.CodeAnalysis.Text.SourceText.From(contents);
    }

    // Runs the scene generator over several scenes and returns the compilation with its output.
    private static (Compilation Compilation, System.Collections.Immutable.ImmutableArray<Diagnostic> Diagnostics) Generate(
        string source, string? rootNamespace, params AdditionalText[] scenes)
    {
        var compilation = CSharpCompilation.Create("GodotConsumer", [CSharpSyntaxTree.ParseText(source)], s_references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        CSharpGeneratorDriver.Create([new SceneBindingGenerator().AsSourceGenerator()], WithRow(scenes), optionsProvider: new ProjectOptions(s_projectDirectory, rootNamespace))
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var diagnostics);
        return (generated, diagnostics);
    }

    // Adds the item scene that the scenes name, without a model, unless a case supplies its own.
    private static AdditionalText[] WithRow(params AdditionalText[] scenes) =>
        scenes.Any(x => x.Path.EndsWith("Row.tscn", StringComparison.Ordinal)) ? scenes :
        [.. scenes, new SceneText("[gd_scene format=3]\n[node name=\"Row\" type=\"Control\"]", "Row.tscn")];

    private static MetadataReference[] GetReferences() =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(global::Godot.Control).Assembly.Location)
            .Append(typeof(GodotBindings.BindViewAttribute).Assembly.Location)
            .Distinct().Select(x => MetadataReference.CreateFromFile(x)).ToArray();

    // Load the public assemblies that an ordinary consumer references and compile the generated partial.
    private static Diagnostic[] Compile(string source, string? peerModel = null, AdditionalText? scene = null)
    {
        var compilation = CSharpCompilation.Create("GodotConsumer", [CSharpSyntaxTree.ParseText(source)], s_references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = scene == null ? CSharpGeneratorDriver.Create(new GodotBindingGenerator().AsSourceGenerator())
            : CSharpGeneratorDriver.Create([new SceneBindingGenerator().AsSourceGenerator()], WithRow(scene), optionsProvider: new ProjectOptions(s_projectDirectory));
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var diagnostics);
        if (peerModel != null)
        {
            generated = generated.AddSyntaxTrees(CSharpSyntaxTree.ParseText(peerModel));
        }
        return diagnostics.Concat(generated.GetDiagnostics()).Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
    }

    // Runs the BindView generator and returns the compilation with its output.
    private static (Compilation Compilation, System.Collections.Immutable.ImmutableArray<Diagnostic> Diagnostics) GenerateBindings(string source)
    {
        var compilation = CSharpCompilation.Create("GodotConsumer", [CSharpSyntaxTree.ParseText(source)], s_references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        CSharpGeneratorDriver.Create(new GodotBindingGenerator().AsSourceGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var diagnostics);
        return (generated, diagnostics);
    }
}
