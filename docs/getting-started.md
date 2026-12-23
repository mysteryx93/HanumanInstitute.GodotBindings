# Getting Started

This page binds a small shop screen: a name to edit, a number of coins, and a button.

## Install

Add package `HanumanInstitute.GodotBindings`, which includes `HanumanInstitute.GodotLocalization`.

Optionally, add a library that writes change notifications for you such as `CommunityToolkit.Mvvm`.

## Write the model

The model holds what the screen shows and what the player can do there.

```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MyGame;

public partial class Shop : ObservableObject
{
    [ObservableProperty]
    public partial string Name { get; set; } = "Mira";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuyCommand))]
    public partial int Coins { get; set; } = 30;

    [RelayCommand(CanExecute = nameof(CanBuy))]
    private void Buy() => Coins -= 10;

    private bool CanBuy() => Coins >= 10;
}
```

## Bind the scene

Create `ShopView.tscn` with a `LineEdit`, a `Label` and a `Button`. Set the text of the label to `{0} coins`.

Select each node, choose **Add Metadata** at the bottom of the Inspector, and add a `String`:

| Node | Metadata | Value |
| --- | --- | --- |
| `ShopView`, the root | `data_type` | `Shop` |
| `LineEdit` | `data_bind` | `Name` |
| `Label` | `data_bind` | `Coins \| Format=Text` |
| `Button` | `data_command` | `BuyCommand` |

Godot saves the scene in this form, which the other pages use:

```ini
[node name="ShopView" type="VBoxContainer"]
script = ExtResource("1")
metadata/data_type = "Shop"

[node name="Name" type="LineEdit" parent="."]
metadata/data_bind = "Name"

[node name="Coins" type="Label" parent="."]
text = "{0} coins"
metadata/data_bind = "Coins | Format=Text"

[node name="Buy" type="Button" parent="."]
text = "Buy a potion"
metadata/data_command = "BuyCommand"
```

`data_type` is the type of the model that the scene displays. The build checks the other names against it.

## Show it

One line starts the bindings. The build generates `GeneratedScenes`, with a member for each scene.

```csharp
public partial class ShopView : VBoxContainer
{
    public override void _Ready() => GeneratedScenes.ShopView.Bind(this, new Shop());
}
```

Only the first scene needs this. The scenes inside it get their models from [nested bindings](scenes.md#nested-scenes) or [lists](lists.md).

Run the game. The button takes 10 coins, the label follows, and the button turns off when fewer than 10 are left.

## See the build check it

Change `Coins` to `Coin` in the metadata and build. The error names the scene and the line:

```
ShopView.tscn(15): error CS1061: 'Shop' does not contain a definition for 'Coin'
```

Build again after changing a scene.

## Test it

The model needs no scene:

```csharp
[Fact]
public void Buy_NotEnoughCoins_IsDisabled()
{
    var shop = new Shop { Coins = 9 };

    Assert.False(shop.BuyCommand.CanExecute(null));
}
```