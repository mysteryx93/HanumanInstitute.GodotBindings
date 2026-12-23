# Godot Localization

**Translated texts with plurals, numbers and dates for Godot C#**

Godot finds the translations, and .NET writes the numbers and dates. This package brings them together.

```csharp
GodotLanguage.Set("fr_CA");

var coins = new LocalizedText("{0} coin", plural: "{0} coins");
label.Text = coins.Format(3);
```

- **One call for the language.** It sets the locale of Godot and the culture of .NET together, on every thread.
- **Each language in its own order.** A text is translated before its values are placed, and the rules of the language choose the plural form.
- **Standard interfaces.** `GodotStringLocalizer` gives Godot's translations to code that uses `IStringLocalizer`.

[HanumanInstitute.GodotBindings](https://www.nuget.org/packages/HanumanInstitute.GodotBindings) uses it for the texts of scenes. It also works alone.

[Full documentation](https://github.com/mysteryx93/HanumanInstitute.GodotBindings/blob/main/docs/localization.md)
