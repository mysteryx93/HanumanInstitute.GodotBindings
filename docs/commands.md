# Commands

Set `data_command` on a button to run a command when it is pressed. It names an `ICommand` property or a method of the model.

```ini
metadata/data_command = "SaveCommand"
```

The button is disabled while the command can't run, and stays enabled when the property holds no command. A button that also has `data_bind_disabled` is enabled only when both allow it.

## Signals

To run a command from another signal, on any node, add its name as Godot writes it:

```ini
metadata/data_command_text_submitted = "SearchCommand"
metadata/data_command_mouse_entered = "PreviewCommand"
```

The signals of your own controls keep their C# name, such as `data_command_Emptied`.

## Parameters

By default, the command receives the argument of the signal. To pass something else, add an option. A signal with several arguments requires one.

**Parameter**: The value to pass: text, a number, `true` or `false`, or the name of an enum value. It converts to the type that the command expects. A property declared as `ICommand` doesn't tell its type, so its command receives text.

```ini
metadata/data_command = "StartCommand | Parameter=Hard"
```

**ParameterPath**: The property to pass. A method that takes a number, an enum or another value type can't run while the path has no value, which disables the button.

```ini
metadata/data_command = "DeleteCommand | ParameterPath=SelectedItem"
```

## Methods

A method takes no parameter or one. The build refuses a method that takes a value type when nothing gives it one. When it returns a task that fails, the error log of Godot shows the exception.

To disable the button, add a method named `Can` followed by the name of the method. It takes an `object` and returns `bool`. Mark it with `[DependsOn]` for each property that changes the answer.

```csharp
public void Save() { }

[DependsOn(nameof(IsDirty))]
public bool CanSave(object? parameter) => IsDirty;
```

```ini
metadata/data_command = "Save"
```

`[DependsOn]` of Avalonia works too, for a model that both share.

## Failures

When the command, its parameter or `CanExecute` throws while it is read, the button stays disabled until a change makes it succeed.
