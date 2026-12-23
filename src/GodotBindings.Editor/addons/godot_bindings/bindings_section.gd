@tool
extends VBoxContainer
## The bindings of a node in the Inspector.

const Bindings := preload("node_bindings.gd")
const Catalog := preload("node_catalog.gd")
const Row := preload("binding_row.gd")
const Suggestions := preload("suggestions.gd")
const Models := preload("models.gd")

# The metadata name of a new binding to a theme override or a shader parameter, whose Target names the property.
const _TARGET_KEY := "data_bind_target"

var _node: Node
var _undo: EditorUndoRedoManager
# The changes of the open scene.
var _history: UndoRedo
var _suggestions: Suggestions
var _rows := VBoxContainer.new()
var _add := MenuButton.new()
var _properties := PopupMenu.new()
var _signals := PopupMenu.new()
# The binding that the user added and that has no text yet.
var _new_key := ""


func _init(node: Node = null, undo: EditorUndoRedoManager = null) -> void:
	name = "GodotBindings"
	_node = node
	_undo = undo
	if node == null:
		return
	_suggestions = Suggestions.new(node, Models.read())
	var header := HBoxContainer.new()
	var title := Label.new()
	title.text = "Bindings"
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(title)
	_add.text = "Add"
	_add.flat = false
	_add.about_to_popup.connect(_fill_menu)
	_add.get_popup().index_pressed.connect(func(index: int) -> void: _add_binding(_add.get_popup().get_item_metadata(index)))
	_properties.index_pressed.connect(func(index: int) -> void: _add_binding(_properties.get_item_metadata(index)))
	_signals.index_pressed.connect(func(index: int) -> void: _add_binding(_signals.get_item_metadata(index)))
	# The menu owns its submenus even before it opens.
	_add.get_popup().add_child(_properties)
	_add.get_popup().add_child(_signals)
	header.add_child(_add)
	add_child(header)
	add_child(_rows)
	add_child(HSeparator.new())
	_refresh()


func _enter_tree() -> void:
	if _undo:
		_history = _undo.get_history_undo_redo(_undo.get_object_history_id(_node))
		# Selecting another node writes the edit in progress while this section leaves, too late to show it.
		_history.version_changed.connect(_show_change, CONNECT_DEFERRED)


func _exit_tree() -> void:
	if is_instance_valid(_history):
		_history.version_changed.disconnect(_show_change)


func _show_change() -> void:
	if is_inside_tree():
		_refresh()


# Shows what the metadata holds now, after an edit, an undo or a redo.
func _refresh() -> void:
	if not is_instance_valid(_node):
		return
	var keys := Bindings.list(_node)
	if _new_key in keys:
		_new_key = ""
	if _new_key:
		keys.append(_new_key)
	for row in _rows.get_children():
		if str(row.name) not in keys:
			_rows.remove_child(row)
			row.queue_free()
	for i in keys.size():
		var row := _rows.get_node_or_null(NodePath(keys[i])) as Row
		if row == null:
			row = Row.new(_node, keys[i], _suggestions)
			row.changed.connect(_write.bind(keys[i]))
			_rows.add_child(row)
		_rows.move_child(row, i)
		var text := str(_node.get_meta(keys[i], ""))
		row.show_text(text, text != "" and Bindings.inherited(_node, keys[i]) == text)


func _write(text: String, key: String) -> void:
	if not text and key == _new_key:
		_new_key = ""
		_refresh()
		return
	Bindings.write(_undo, _node, key, text)


func _add_binding(key: String) -> void:
	_new_key = key
	_refresh()
	(_rows.get_node(NodePath(key)) as Row).focus()


func _fill_menu() -> void:
	var used := Bindings.list(_node)
	var menu := _add.get_popup()
	menu.clear()
	for key in Catalog.keys(_node, _node.owner == null or _node == EditorInterface.get_edited_scene_root()):
		_offer(menu, key.trim_prefix("data_"), key, used)
	_fill(_properties, Catalog.properties(_node), "data_bind_", used)
	_fill(_signals, Catalog.signals(_node), "data_command_", used)
	menu.add_separator()
	menu.add_submenu_node_item("Property", _properties)
	menu.add_submenu_node_item("Signal", _signals)
	var number := 1
	var target := _TARGET_KEY
	while target in used:
		number += 1
		target = _TARGET_KEY + str(number)
	_offer(menu, "Theme override or shader parameter", target, used)


static func _fill(menu: PopupMenu, names: PackedStringArray, prefix: String, used: PackedStringArray) -> void:
	menu.clear()
	for name in names:
		_offer(menu, name, prefix + name, used)


static func _offer(menu: PopupMenu, text: String, key: String, used: PackedStringArray) -> void:
	if key not in used:
		menu.add_item(text)
		menu.set_item_metadata(menu.item_count - 1, key)
