namespace HanumanInstitute.GodotBindings.Generators.Tests;

public class DependsOnTests
{
    // A model shared with an Avalonia application keeps Avalonia's attribute.
    [Fact]
    public void AvaloniaAttribute_OnCanMethod_AsksAgainAfterTheProperty()
    {
        var game = new GodotConsumer("Game", """
            namespace Avalonia.Metadata
            {
                public class DependsOnAttribute(string name) : System.Attribute { public string Name => name; }
            }
            namespace Game
            {
                public class Main
                {
                    public bool IsDirty { get; set; }
                    public void Save() { }
                    [Avalonia.Metadata.DependsOn("IsDrity")]
                    public bool CanSave(object parameter) => IsDirty;
                }
            }
            """).WithFile("MainView.tscn", """
            [gd_scene format=3]
            [node name="MainView" type="Button"]
            metadata/data_type = "Main"
            metadata/data_command = "Save"
            """);

        // A name that the build checks is a name that it follows.
        Assert.Contains("IsDrity", Assert.Single(game.Errors));
    }
}
