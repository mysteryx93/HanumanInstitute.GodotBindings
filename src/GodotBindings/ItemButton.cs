namespace HanumanInstitute.GodotBindings;

/// <summary>
/// Holds an item scene whose root isn't a button, so that a list can select its item or run a command with it,
/// as a ListBoxItem holds an item template. The scene fills the button, the button takes the size the scene needs,
/// and the button shows pressed while its item is selected.
/// Its theme type is ItemButton, which a theme can define to style the items; otherwise they look like buttons.
/// </summary>
public partial class ItemButton : Button
{
    /// <summary>
    /// Creates an empty item button.
    /// </summary>
    public ItemButton() => ThemeTypeVariation = nameof(ItemButton);

    /// <summary>
    /// Creates an item button that holds the root of an item scene.
    /// Clicks on the scene reach the button, except those that a control inside the scene keeps, such as a button.
    /// </summary>
    /// <param name="content">The root of the item scene.</param>
    public ItemButton(Control content) : this()
    {
        content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (content.MouseFilter == MouseFilterEnum.Stop)
        {
            content.MouseFilter = MouseFilterEnum.Pass;
        }
        AddChild(content);
        content.MinimumSizeChanged += () => Fit(content);
        Fit(content);
    }

    // Takes the size that the scene needs.
    private void Fit(Control content) => CustomMinimumSize = content.GetCombinedMinimumSize();
}
