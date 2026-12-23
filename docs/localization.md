# Localization

Godot finds the translations, and .NET writes the numbers and dates. `HanumanInstitute.GodotLocalization` brings them together: it translates a text, chooses its plural form, places the values in it, and tells when the language changes.

GodotBindings uses it for the texts of scenes. You can also use it alone, for the texts of your C# code.

## The language

```csharp
GodotLanguage.Set("fr_CA");
```

This sets the locale of Godot and the culture of .NET together, on every thread, and shows the bound texts again.

**GodotLanguage.Changed**: Occurs after the language changes, such as to draw a text of your own again.

**GodotLanguage.Refresh()**: Shows the texts again after changing only the culture, or the translation domain of a node.

### Cultures

By default, the culture is the one named like the locale. Pass another one to choose the formats or the calendar of the whole game:

```csharp
var culture = new CultureInfo("ar-SA") { DateTimeFormat = { Calendar = new UmAlQuraCalendar() } };
GodotLanguage.Set("ar", culture);
```

**GodotLanguage.Culture**: The culture of the game, which bindings and converters use. A task or an async method keeps the `CultureInfo.CurrentCulture` it started with, so use this one to write numbers in code that runs while the language can change.

For one binding, use the `Culture` option or a [converter](converters.md#with-a-format).

## Formats

A format is translated before its values are placed, so each language can write them in its own order.

Write the text in the node, and use it as the format:

```ini
[node name="Coins" type="Label" parent="."]
text = "{1} keeps {0} coins"
metadata/data_bind = "Coins, Merchant | Format=Text"
```

The editor shows the text, and Godot collects it in the translation template, as it does for any label. The build reports a text that places none of the values.

A format in the metadata works too, but Godot doesn't collect it, so add it to your template by hand:

```ini
metadata/data_bind = "Coins, Merchant | Format={1} keeps {0} coins"
```

A format without `{` is a key, such as `Format=COINS_LABEL`, whose translations place the value. It can also be the text of the node, with `Format=Text`.

### Plurals

**Plural** is the plural form. The first value is the count, and each language gives the forms that its own rules need.

```ini
metadata/data_bind = "Coins | Format={0} coin | Plural={0} coins"
```

With `Format=Text`, add the plural form to your template by hand, as Godot collects only the text of the node.

### Contexts

**Context** tells apart texts that are equal in one language and not in another, such as a door and a shop that close.

```ini
metadata/data_bind = "Hour | Format=Close at {0} | Context=shop"
```

`Format=Text` uses the `translation_context` of the node, which Godot collects with its text.

### Values

A value shown alone is translated as any text of a node. In a format, only enum values are, as other text is usually data, such as the name of a player. To show a name alone without translating it, set `auto_translate_mode` to Disabled on the node.

A node uses the translation domain set on it, or on its nearest parent that has one.

## Texts in C#

A node script that writes its own text uses `LocalizedText`. It follows the language, and the domain and `auto_translate_mode` of the node:

```csharp
_coins = new LocalizedText("{0} coin", this, plural: "{0} coins");
```

```csharp
Text = _coins.Format(count);
```

Pass several values as a tuple, such as `Format((count, name))`. The first one is the count.

A model that composes a text translates it with `IStringLocalizer`, from Microsoft.Extensions.Localization. Tests can then replace it. `GodotStringLocalizer` reads Godot's translations:

```csharp
services.AddSingleton<IStringLocalizer, GodotStringLocalizer>();
```

```csharp
var text = localizer["Sold for {0} coins", price];
```

For a model that takes an `IStringLocalizer<T>`, register the factory:

```csharp
services.AddSingleton<IStringLocalizerFactory>(_ => new GodotStringLocalizerFactory());
services.AddSingleton(typeof(IStringLocalizer<>), typeof(StringLocalizer<>));
```

`IStringLocalizer` has no plurals or contexts. `GodotStringLocalizer` adds them:

**Plural(singular, plural, count, arguments)**: Chooses the plural form. The count is the first value.

**InContext(text, context, arguments)**: Translates the text in a context.

Pass a translation domain to its constructor to read another one than the project's.

### Threads

`GodotStringLocalizer` translates on any thread, so a model can compose a text in a background task. It writes numbers in the culture that `GodotLanguage.Set` last chose, also in a task that started before. Use `LocalizedText` and `GodotLanguage` on the main thread.

Godot can return a wrong text or crash when one thread translates while another changes the language or chooses a plural form. This library makes its own calls wait for each other, but not those that go straight to Godot. While background tasks translate:

- Change the language with `GodotLanguage.Set`, and not with `TranslationServer.SetLocale`.
- Choose plural forms with this library, and not with `TrN` or `tr_n`.
- Don't add or remove translations.

## Checks

When the project has `.po` files, the build compares the formats of the scenes with them. It doesn't check the texts of C# code.

- `GDB003` names the languages that don't translate a format. An empty or fuzzy entry counts as missing, as Godot skips it. A format without words, such as `{0:N0}`, isn't checked.
- `GDB004` is a translation that places a value the binding doesn't have, on its line in the `.po` file. The game shows the text of the scene instead, and logs an error.
