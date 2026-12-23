using static HanumanInstitute.GodotBindings.Generators.GodotBindingGenerator;

namespace HanumanInstitute.GodotBindings.Generators;

// Emits lists, tab pages, MultiMesh instances and single models, and the errors of a property.
internal partial class BindingEmitter
{
    // Emit a typed item projection with an optional parent command and virtual row height.
    private void Items(StringBuilder code, string control, ITypeSymbol type, BindingPath path, BindingOptions options)
    {
        if (Derives(type, "Godot.OptionButton") || Derives(type, "Godot.ItemList") || Derives(type, "Godot.TabBar") || IsMenu(type))
        {
            Options(code, control, type, path, options);
            return;
        }
        var drawsItself = Derives(type, "Godot.MultiMeshInstance3D") || Derives(type, "Godot.MultiMeshInstance2D");
        if (drawsItself || options.Instance != null)
        {
            Instances(code, control, path, options, drawsItself);
            return;
        }
        if (Derives(type, "Godot.TabContainer"))
        {
            Tabs(code, control, path, options);
            return;
        }
        if (options.FirstOf("ItemTextPath", "ItemIconPath", "ItemTooltipPath", "ItemDisabledPath", "SelectedItems") is { } textOption)
        {
            throw new BindingDeclarationException($"{textOption} requires an OptionButton, an ItemList, a TabBar, a TabContainer or a menu. An item scene binds its own text.");
        }
        var height = options.RowHeight;
        var width = options.ItemWidth;
        // A Container lays out the item scenes; any other node, such as a Node3D, holds them in list order.
        if ((height != 0 || width != 0) && !Derives(type, "Godot.ScrollContainer"))
        {
            throw new BindingDeclarationException("RowHeight and ItemWidth require a ScrollContainer.");
        }
        if (height < 0 && width != 0)
        {
            throw new BindingDeclarationException("RowHeight=Auto measures the rows of a list. A grid or a strip needs a fixed size.");
        }
        var cmdPath = options.ItemCommand is string c ? Command(c) : null;
        var itemType = ItemType(path);
        if (cmdPath != null)
        {
            CheckParameter(cmdPath, itemType);
        }
        var cmd = cmdPath == null ? "null" : cmdPath.Reader;
        var (arguments, scene, contextReader, template) = ItemScene(options, itemType);
        var selection = "";
        if (options.SelectedItem is string selected)
        {
            selection = ", " + Selection(selected, options, itemType, cmdPath == null);
        }
        else if (options.ItemValuePath != null)
        {
            throw new BindingDeclarationException("ItemValuePath requires SelectedItem.");
        }
        code.AppendLine($"            scope.BindItems{arguments}({control}, {scene}, {path.Reader()}, {cmd}, {height}, {width}, {contextReader}, {template}{selection});");
    }

    // Emit the scene of the single model that a path reaches.
    private void Content(StringBuilder code, string control, BindingPath path, BindingOptions options)
    {
        if (path.Type is { IsReferenceType: false })
        {
            throw new BindingDeclarationException($"{path.Name} must be a class to display it with a scene.");
        }
        var (arguments, scene, context, template) = ItemScene(options, path.Type?.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
        code.AppendLine($"            scope.BindContent{arguments}({control}, {scene}, {path.Reader()}, {context}, {template});");
    }

    // The type arguments, the scene, the parent context and the binding of an item scene. Without a scene, the type of each item finds its own.
    private (string Arguments, string Scene, string Context, string Bind) ItemScene(BindingOptions options, ITypeSymbol? itemType)
    {
        var contextPath = options.ContextPath is string name ? Path(name) : null;
        var contextType = contextPath == null ? model : contextPath.Type;
        var resource = options.Scene;
        if (itemType != null && options.Template?.Model is { } displayed && !Converts(itemType, displayed))
        {
            throw new BindingDeclarationException($"{resource} displays {displayed.Name}, but its item is {itemType.Name}.");
        }
        if (contextType != null && options.Template?.Parent is { } expected && !Converts(contextType, expected))
        {
            throw new BindingDeclarationException($"{resource} declares {expected.Name} as its parent model, but its parent is {contextType.Name}.");
        }
        if (itemType != null && resource == null)
        {
            SearchedItems.Add(itemType);
        }
        return (
            itemType == null || contextType == null ? "" : $"<{TypeName(itemType)}, {TypeName(contextType)}>",
            resource == null ? "null" : SymbolDisplay.FormatLiteral(resource, true),
            contextPath?.Reader() ?? "_ => model",
            options.Template?.Bind ?? "null");
    }

    // Emit the pages of a TabContainer: an item scene per page, with the tab text and icon of its item, and the current tab as the selection.
    private void Tabs(StringBuilder code, string control, BindingPath path, BindingOptions options)
    {
        if (options.FirstOf("ItemCommand", "RowHeight", "ItemWidth", "SelectedItems") is { } option)
        {
            throw new BindingDeclarationException($"A TabContainer does not support {option}.");
        }
        var itemType = ItemType(path);
        var (arguments, scene, contextReader, template) = ItemScene(options, itemType);
        var text = ItemPath(options, "ItemTextPath", itemType)?.Reader(root: "item") ?? "null";
        var icon = IconReader(options, itemType);
        var selection = "";
        if (options.SelectedItem is string selected)
        {
            if (Path(selected).IsReadOnly(Writable))
            {
                throw new BindingDeclarationException("SelectedItem requires an accessible setter.");
            }
            Claim(code, control, "property CurrentTab");
            selection = ", " + Selection(selected, options, itemType, true);
        }
        else if (options.ItemValuePath != null)
        {
            throw new BindingDeclarationException("ItemValuePath requires SelectedItem.");
        }
        code.AppendLine(
            $"            scope.BindTabs{arguments}({control}, {scene}, {path.Reader()}, {contextReader}, " +
            $"{template}, {text}, {icon}{selection}{TooltipAndDisabled(options, itemType)});");
    }

    // Emit a list drawn as MultiMesh instances by a template, without item scenes.
    // On a MultiMeshInstance the template draws into its MultiMesh; on another node a selector picks one of its MultiMeshInstance children.
    private void Instances(StringBuilder code, string control, BindingPath path, BindingOptions options, bool drawsItself)
    {
        if (options.FirstOf("Scene", "ItemCommand", "ContextPath", "RowHeight", "ItemWidth", "SelectedItem", "SelectedItems", "ItemValuePath", "ItemTextPath", "ItemIconPath", "ItemTooltipPath", "ItemDisabledPath") is { } option)
        {
            throw new BindingDeclarationException($"A MultiMesh draws its items with Instance and does not support {(option == "Scene" ? "an item scene" : option)}.");
        }
        if (options.Instance is not INamedTypeSymbol template)
        {
            throw new BindingDeclarationException("data_items on a MultiMesh requires Instance, the type that writes each item into its instance.");
        }
        var itemType = ItemType(path);
        // The template accepts the items when its contract takes the item type or one of its bases.
        INamedTypeSymbol? Contract(string name)
        {
            var definition = compilation.GetTypeByMetadataName(Api + "." + name + "`1")!;
            return template.AllInterfaces.FirstOrDefault(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, definition) &&
                                                              (itemType == null || Converts(itemType, i.TypeArguments[0])));
        }
        var selects = Contract("IMultiMeshSelector") != null;
        if (drawsItself && selects)
        {
            throw new BindingDeclarationException($"{template.Name} selects among MultiMeshes. Set data_items on the parent of the MultiMeshInstance nodes.");
        }
        if (!drawsItself && !selects)
        {
            throw new BindingDeclarationException(
                $"Instance requires a MultiMeshInstance3D or a MultiMeshInstance2D, or an IMultiMeshSelector<{itemType?.Name ?? "T"}> that picks among those under the node.");
        }
        if (Contract("IMultiMeshTemplate") == null || template.IsAbstract ||
            !template.InstanceConstructors.Any(c => c.Parameters.Length == 0 && compilation.IsSymbolAccessibleWithin(c, view)))
        {
            throw new BindingDeclarationException(
                $"{template.Name} must implement IMultiMeshTemplate<{itemType?.Name ?? "T"}> and have an accessible parameterless constructor.");
        }
        var typeArgument = itemType == null ? "" : $"<{TypeName(itemType)}>";
        code.AppendLine($"            scope.BindInstances{typeArgument}({control}, {path.Reader()}, new {TypeName(template)}());");
    }

    // Emits the arguments that read the tooltip of an item, and whether it is disabled.
    private string TooltipAndDisabled(BindingOptions options, ITypeSymbol? itemType)
    {
        var tooltip = ItemPath(options, "ItemTooltipPath", itemType);
        var disabled = ItemPath(options, "ItemDisabledPath", itemType);
        if (disabled?.Type is { SpecialType: not SpecialType.System_Boolean })
        {
            throw new BindingDeclarationException("ItemDisabledPath must be a bool property of the item.");
        }
        return (tooltip == null ? "" : $", itemTooltip: {tooltip.Reader(root: "item")}") + (disabled == null ? "" : $", itemDisabled: {disabled.Reader(root: "item")}");
    }

    // Emits the reader of the icon of an item.
    private string IconReader(BindingOptions options, ITypeSymbol? itemType)
    {
        var path = ItemPath(options, "ItemIconPath", itemType);
        return path?.Type is { } type && !Derives(type, "Godot.Texture2D")
            ? throw new BindingDeclarationException("ItemIconPath must be a Texture2D property of the item.")
            : path?.Reader(root: "item") ?? "null";
    }

    private static bool IsMenu(ITypeSymbol type) => Derives(type, "Godot.PopupMenu") || Derives(type, "Godot.MenuButton");

    // Emit a list of texts whose picked item is the selection: the options of an OptionButton, the items of an ItemList, the tabs of a TabBar or the entries of a menu.
    // An ItemList can instead select the items whose value a collection contains.
    private void Options(StringBuilder code, string control, ITypeSymbol type, BindingPath path, BindingOptions options)
    {
        if (options.Scene != null)
        {
            throw new BindingDeclarationException($"An {type.Name} displays text. Use ItemTextPath in place of an item scene.");
        }
        var isMenu = IsMenu(type);
        if ((isMenu ? options.FirstOf("ContextPath", "RowHeight", "ItemWidth") : options.FirstOf("ItemCommand", "ContextPath", "RowHeight", "ItemWidth")) is { } option)
        {
            throw new BindingDeclarationException($"An {type.Name} does not support {option}.");
        }
        var selected = options.SelectedItem;
        var selectedItems = options.SelectedItems;
        if (selectedItems != null && (selected != null || !Derives(type, "Godot.ItemList")))
        {
            throw new BindingDeclarationException("SelectedItems requires an ItemList, without SelectedItem.");
        }
        if (selected == null && selectedItems == null && options.ItemValuePath != null)
        {
            throw new BindingDeclarationException("ItemValuePath requires SelectedItem.");
        }
        var command = options.ItemCommand is string itemCommand ? Command(itemCommand) : null;
        if (selected == null && selectedItems == null && command == null)
        {
            throw new BindingDeclarationException($"data_items on an {type.Name} requires SelectedItem{(Derives(type, "Godot.ItemList") ? " or SelectedItems" : isMenu ? " or ItemCommand" : "")}.");
        }
        var itemType = ItemType(path);
        var typeArgument = itemType == null ? "" : $"<{TypeName(itemType)}>";
        var text = ItemPath(options, "ItemTextPath", itemType)?.Reader(root: "item") ?? "null";
        var icon = IconReader(options, itemType);
        var details = TooltipAndDisabled(options, itemType);
        Claim(code, control, Derives(type, "Godot.TabBar") ? "property CurrentTab" : "property Selected");
        if (command != null)
        {
            CheckParameter(command, itemType);
            // The command receives the picked item, and the selection only marks it.
            var marked = selected == null ? "null, null, null" : Selection(selected, options, itemType, false) + ", null";
            code.AppendLine($"            scope.BindOptions{typeArgument}({control}, {path.Reader()}, {text}, {icon}, {marked}, null, {command.Reader}{details});");
            return;
        }
        if (selected != null)
        {
            code.AppendLine($"            scope.BindOptions{typeArgument}({control}, {path.Reader()}, {text}, {icon}, {Selection(selected, options, itemType, true)}{details});");
            return;
        }
        var key = ItemPath(options, "ItemValuePath", itemType);
        var keyType = key == null ? itemType : key.Type;
        var collection = Path(selectedItems);
        if (collection.Type is { } collectionType && keyType != null)
        {
            var expected = compilation.GetTypeByMetadataName("System.Collections.Generic.ICollection`1")!.Construct(keyType);
            if (!Converts(collectionType, expected) || !Converts(collectionType, compilation.GetTypeByMetadataName("System.Collections.IList")!))
            {
                throw new BindingDeclarationException($"SelectedItems must be a list of {keyType.Name}, such as ObservableCollection<{keyType.Name}>.");
            }
        }
        code.AppendLine(
            $"            scope.BindOptions{typeArgument}({control}, {path.Reader()}, {text}, {icon}, null, {key?.Reader(root: "item") ?? "null"}, null, " +
            $"{collection.Reader()}{details});");
    }

    // Emit the display of the validation errors of a property, which the object that declares it reports through INotifyDataErrorInfo.
    // The path names the property, such as Name or Address.City, or "." for the errors of the whole model.
    internal void Errors(StringBuilder code, ITypeSymbol type, string path, BindingOrigin origin)
    {
        var control = Start(code, origin, "text");
        var text = BindingPath.FindProperty(type, "Text");
        if (text?.Type.SpecialType != SpecialType.System_String || !Writable(text) || BindingPath.FindProperty(type, "Visible") == null)
        {
            throw new BindingDeclarationException("data_errors requires a node that shows text, such as a Label.");
        }
        var split = path.Length - BindingPath.Split(path, '.').Last().Length - 1;
        var owner = path == "." || split < 0 ? null : Path(path.Substring(0, split));
        var property = path == "." ? "" : path.Substring(split + 1);
        if (property.Length > 0)
        {
            _ = Path(path);
        }
        var ownerType = owner == null ? model : owner.Type;
        if (ownerType != null && !Converts(ownerType, compilation.GetTypeByMetadataName("System.ComponentModel.INotifyDataErrorInfo")!))
        {
            throw new BindingDeclarationException($"{ownerType.Name} must implement INotifyDataErrorInfo to report errors.");
        }
        Claim(code, control, "property Text");
        Claim(code, control, "property Visible");
        code.AppendLine(
            $"            scope.BindErrors({control}, {owner?.Reader() ?? "_ => model"}, {SymbolDisplay.FormatLiteral(property, true)}, " +
            $"errors => {{ {control}.Text = errors ?? \"\"; {control}.Visible = errors != null; }});");
    }

    // The item type of a list, or null when another generator declares the list.
    private ITypeSymbol? ItemType(BindingPath path)
    {
        if (path.Type is not { } source)
        {
            return null;
        }
        var list = compilation.GetTypeByMetadataName("System.Collections.Generic.IReadOnlyList`1");
        var contract = new[] { source }.Concat(source.AllInterfaces).OfType<INamedTypeSymbol>()
            .FirstOrDefault(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, list));
        return contract?.TypeArguments[0] ?? (source as IArrayTypeSymbol)?.ElementType
            ?? throw new BindingDeclarationException($"{path.Name} must implement IReadOnlyList<T>.");
    }

    // Resolve a path that an option declares on the item, or null without the option.
    private BindingPath? ItemPath(BindingOptions options, string option, ITypeSymbol? itemType) =>
        options.Text(option) is not string name ? null :
        itemType is INamedTypeSymbol type ? new BindingPath(type, name, compilation, view) :
        throw new BindingDeclarationException($"{option} requires a known item type.");

    // Emit the arguments that read the selection and the value of an item, and write the selection unless a command receives the item.
    private string Selection(string selected, BindingOptions options, ITypeSymbol? itemType, bool writes)
    {
        var path = Path(selected);
        var key = ItemPath(options, "ItemValuePath", itemType);
        var keyType = key == null ? itemType : key.Type;
        if (keyType != null && path.Type != null && !Converts(keyType, path.Type))
        {
            throw new BindingDeclarationException("SelectedItem must accept the item or its ItemValuePath.");
        }
        // The selection equals a value of its own type only, so an int key is compared with a long selection as a long.
        var cast = keyType is { IsValueType: true } && path.Type is { IsValueType: true } &&
                   !SymbolEqualityComparer.Default.Equals(Underlying(keyType), Underlying(path.Type)) ? $"({TypeName(Underlying(path.Type))})" : "";
        var arguments = $"{path.Reader()}, {key?.Reader(root: "item", cast: cast) ?? (cast.Length == 0 ? "null" : $"(watch, item) => {BindingPath.Convert("item", cast, itemType)}")}";
        if (!writes)
        {
            return arguments;
        }
        if (path.IsReadOnly(Writable))
        {
            throw new BindingDeclarationException("SelectedItem requires an accessible setter" + (options.Scene == null ? "." : " or an ItemCommand."));
        }
        return arguments + ", " + path.Writer(key?.ItemValue() ?? "item", "item");
    }
}
