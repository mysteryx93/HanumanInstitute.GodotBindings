@tool
extends VBoxContainer
## One binding of a node: its path, and a field for each of its options.

## The user changed the binding, or cleared it with an empty text.
signal changed(text: String)

const Declaration := preload("declaration.gd")
const Catalog := preload("node_catalog.gd")
const Field := preload("suggestion_field.gd")
const Suggestions := preload("suggestions.gd")

const _MODES: PackedStringArray = ["", "OneWay", "TwoWay", "OneTime", "OneWayToSource"]
# Whether the options of a binding are open, by its name. It stays while the user goes from node to node.
static var _open: Dictionary[String, bool] = {}

var _node: Node
var _key := ""
var _suggestions: Suggestions
var _declaration := Declaration.new()
var _source: Field
var _clear := Button.new()
var _fold := Button.new()
var _options := GridContainer.new()
var _fields: Dictionary[String, Control] = {}


func _init(node: Node = null, key := "", suggestions: Suggestions = null) -> void:
	name = key
	_node = node
	_key = key
	_suggestions = suggestions
	_build()


## Shows the text of the metadata, in gray when a base scene declares it.
func show_text(text: String, is_inherited: bool) -> void:
	_declaration = Declaration.parse(text) if _has_options() else Declaration.new()
	if not _has_options():
		_declaration.source = text
	_source.show_text(_declaration.source)
	if is_inherited:
		_source.edit.add_theme_color_override("font_color", EditorInterface.get_editor_theme().get_color("font_placeholder_color", "LineEdit"))
	else:
		_source.edit.remove_theme_color_override("font_color")
	_clear.disabled = is_inherited
	_source.tooltip_text = "Inherited from the base scene. Edit it to replace it in this scene." if is_inherited else ""
	_source.edit.tooltip_text = _source.tooltip_text
	_show_options()


## Lets the user type the path.
func focus() -> void:
	_source.edit.grab_focus()


func _build() -> void:
	var line := HBoxContainer.new()
	_fold.text = _key.trim_prefix("data_")
	_fold.tooltip_text = _key
	_fold.flat = true
	_fold.toggle_mode = true
	_fold.alignment = HORIZONTAL_ALIGNMENT_LEFT
	_fold.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_fold.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	_fold.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_fold.button_pressed = _open.get(_key, false)
	_fold.disabled = not _has_options()
	_fold.toggled.connect(func(pressed: bool) -> void:
		_open[_key] = pressed
		_show_options())
	line.add_child(_fold)
	_source = Field.new("Source")
	_source.size_flags_stretch_ratio = 1.3
	_source.suggest = func(text: String) -> Array: return _suggestions.for_source(_key, text)
	_source.committed.connect(func(text: String) -> void:
		_declaration.source = text
		_emit())
	line.add_child(_source)
	_clear.text = "✕"
	_clear.flat = true
	_clear.tooltip_text = "Clear"
	_clear.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	_clear.pressed.connect(func() -> void: changed.emit(""))
	line.add_child(_clear)
	add_child(line)
	_options.columns = 2
	_options.name = "Options"
	add_child(_options)


# Names a type or an object, and not a source with options.
func _has_options() -> bool:
	return Catalog.takes_scene(_node, _key) or not Catalog.options(_node, _key).is_empty()


func _emit() -> void:
	changed.emit(_declaration.to_text() if _declaration.source.strip_edges() else "")


# Shows a field for each option that the binding accepts, and for those of its text that aren't known.
func _show_options() -> void:
	_options.visible = _fold.button_pressed and _has_options()
	if _has_options():
		_fold.icon = EditorInterface.get_editor_theme().get_icon("GuiTreeArrowDown" if _options.visible else "GuiTreeArrowRight", "EditorIcons")
	if not _options.visible:
		return
	var names := Catalog.options(_node, _key)
	for option in _declaration.options:
		if option not in names:
			names.append(option)
	if Catalog.takes_scene(_node, _key):
		_show_field("Scene", _declaration.scene, func(text: String) -> void: _declaration.scene = text)
	for option in names:
		_show_field(option, _declaration.options.get(option, ""), func(text: String) -> void: _declaration.options[option] = text)


func _show_field(option: String, text: String, store: Callable) -> void:
	if option in _fields:
		var shown := _fields[option]
		if shown is Field:
			shown.show_text(text)
		else:
			shown.select(maxi(_MODES.find(text), 0))
		return
	var label := Label.new()
	label.text = "    " + option
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_options.add_child(label)
	var commit := func(value: String) -> void:
		store.call(value)
		_emit()
	if option == "Mode" and text in _MODES:
		var modes := OptionButton.new()
		for mode in _MODES:
			modes.add_item(mode if mode else "Default")
		modes.select(_MODES.find(text))
		modes.item_selected.connect(func(index: int) -> void: commit.call(_MODES[index]))
		_fields[option] = modes
	else:
		var field := Field.new(option, text)
		field.suggest = func(value: String) -> Array: return _suggestions.for_option(_declaration.source, option, value)
		field.committed.connect(commit)
		_fields[option] = field
	_fields[option].name = option + "Field"
	_fields[option].size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_fields[option].size_flags_stretch_ratio = 1.3
	_options.add_child(_fields[option])
