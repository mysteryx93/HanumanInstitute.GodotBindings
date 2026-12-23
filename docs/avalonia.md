# Coming from Avalonia

Bindings keep Avalonia's names where the idea is the same, and Godot's names for anything about nodes.

| Avalonia | GodotBindings |
| --- | --- |
| `x:DataType="local:Shop"` | `data_type = "Shop"` |
| `Text="{Binding Name}"` | `data_bind = "Name"` |
| `IsVisible="{Binding !IsBusy}"` | `data_bind_visible = "!IsBusy"` |
| `StringFormat='{}{0} coins'` | `Format={0} coins`, which is also translated |
| `FallbackValue`, `TargetNullValue`, `Mode`, `Delay` | The same |
| `Converter={StaticResource X}` | `Converter=X`, the name of the class |
| `ConverterParameter` | The same, passed to the constructor |
| `UpdateSourceTrigger=LostFocus` | `Signal=focus_exited` |
| `{Binding #Details.IsChecked}` | `%Details.button_pressed` |
| `{Binding $parent[ListBox].DataContext.IsTrading}` | `parent.IsTrading` |
| `<MultiBinding>` | `Name, Level \| Format={0}, level {1}` |
| `Command="{Binding Save}"`, `CanSave`, `[DependsOn]` | `data_command = "Save"`, and the same methods |
| `CommandParameter` | `Parameter` or `ParameterPath` |
| `<ItemsControl ItemsSource="{Binding Items}">` | `data_items = "Items"` |
| `<DataTemplate DataType="local:Item">` | A scene with `data_type = "Item"` |
| `<ContentControl Content="{Binding Step}">` | `data_content = "Step"` |
| `DataContext="{Binding Leader}"` | `data_context = "Leader"` on a nested scene |
| `DataValidationErrors` | `data_errors` |

What differs:

- A nested scene receives its model only through `data_context`. It isn't inherited, as each scene compiles against its own type.
- `parent` is the model of the outer scene, and not a control.
- Several values only display. To edit them, bind each one.
- When one of several values is missing, the whole binding shows its `FallbackValue`, or nothing. Avalonia formats the others, and leaves the missing one to the converter.
- Values are read again when an object raises an event. There are no attached properties, styles or observable streams (`^`) to bind.
