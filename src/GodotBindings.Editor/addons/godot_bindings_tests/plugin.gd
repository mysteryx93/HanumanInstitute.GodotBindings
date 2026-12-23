@tool
extends EditorPlugin
## Checks what only the editor has: the Inspector and its undo history.
## GODOT_BINDINGS_TEST=1 godot --headless --editor --path src/GodotBindings.Editor

const ErrorLog := preload("res://tests/error_log.gd")

var _failures: PackedStringArray = []


func _enter_tree() -> void:
	if OS.get_environment("GODOT_BINDINGS_TEST") == "1":
		_run.call_deferred()


func _run() -> void:
	while EditorInterface.get_resource_filesystem().is_scanning():
		await get_tree().process_frame
	EditorInterface.open_scene_from_path("res://tests/scenes/derived.tscn")
	await _frames()
	var log := ErrorLog.new()
	OS.add_logger(log)
	var count := 0
	var failed := 0
	for test: Callable in [
		_shows_the_bindings, _edits_with_undo, _edits_an_option, _adds_a_binding, _suggests_paths, _shows_inherited_in_gray, _hides_without_a_node,
	]:
		_failures.clear()
		log.errors.clear()
		await test.call()
		_failures.append_array(log.errors)
		count += 1
		if _failures.is_empty():
			print("PASS editor.", test.get_method())
		else:
			failed += 1
			print("FAIL editor.", test.get_method(), ": ", "; ".join(_failures))
	print("EDITOR %d of %d hold" % [count - failed, count])
	get_tree().quit(1 if failed else 0)


func _shows_the_bindings() -> void:
	await _select("Name")
	_check(_field("data_bind"), "the field of data_bind")
	_check(_field("data_bind_visible"), "the field of data_bind_visible")
	_check(_field("data_items") == null, "no field for a binding that the node doesn't have")
	if _field("data_bind"):
		_check(_field("data_bind").text == "Motto", "the path in the field")


func _edits_with_undo() -> void:
	var node := await _select("Coins")
	var field := _field("data_bind")
	_check(field, "the field of data_bind")
	if field == null:
		return
	field.text = "Total"
	field.text_submitted.emit("Total")
	await _frames()
	_check(node.get_meta("data_bind") == "Total", "the metadata after an edit")
	var undo := EditorInterface.get_editor_undo_redo()
	undo.get_history_undo_redo(undo.get_object_history_id(node)).undo()
	await _frames()
	_check(node.get_meta("data_bind") == "Coins", "the metadata after undo")
	_check(_field("data_bind").text == "Coins", "the field after undo")


func _edits_an_option() -> void:
	var node := await _select("Coins")
	node.set_meta("data_bind", "Coins | Future=1")
	EditorInterface.edit_node(null)
	await _select("Coins")
	var row := _row("data_bind")
	(row.find_children("*", "Button", true, false)[0] as Button).button_pressed = true
	var format := row.find_child("Format", true, false) as LineEdit
	_check(format, "a field for the format")
	if format:
		format.text = "{0} coins"
		format.text_submitted.emit(format.text)
		await _frames()
	_check(node.get_meta("data_bind") == "Coins | Future=1 | Format={0} coins", "the option beside the one that the add-on doesn't know")
	node.set_meta("data_bind", "Coins")


func _adds_a_binding() -> void:
	var node := await _select("Coins")
	var menu := _section().find_children("*", "MenuButton", true, false)[0] as MenuButton
	menu.about_to_popup.emit()
	var properties: PopupMenu
	for i in menu.get_popup().item_count:
		if menu.get_popup().get_item_text(i) == "Property":
			properties = menu.get_popup().get_item_submenu_node(i)
	_check(properties, "a menu of properties")
	if properties == null:
		return
	for i in properties.item_count:
		if properties.get_item_text(i) == "tooltip_text":
			properties.index_pressed.emit(i)
	await _frames()
	var field := _field("data_bind_tooltip_text")
	_check(field, "an empty field for the new binding")
	_check(not node.has_meta("data_bind_tooltip_text"), "no metadata before a path")
	if field:
		field.text = "Hint"
		field.text_submitted.emit("Hint")
		await _frames()
	_check(node.get_meta("data_bind_tooltip_text", "") == "Hint", "the metadata of the new binding")


func _suggests_paths() -> void:
	const FOLDER := "res://.godot/godot_bindings/Test"
	DirAccess.make_dir_recursive_absolute(FOLDER)
	DirAccess.copy_absolute("res://tests/suggestions/Game/Generator/Suggestions.g.cs", FOLDER + "/Suggestions.g.cs")
	EditorInterface.edit_node(null)
	await _select("Coins")
	var field := _field("data_bind")
	field.grab_focus()
	field.text = "Pa"
	field.text_changed.emit("Pa")
	var list := field.get_parent().find_children("*", "ItemList", true, false)[0] as ItemList
	_check(list.visible and list.item_count == 1 and "ObservableCollection<Hero>" in list.get_item_text(0), "a path with its type")
	if list.item_count:
		list.item_clicked.emit(0, Vector2.ZERO, MOUSE_BUTTON_LEFT)
		_check(field.text == "Party", "the path that the user picks")
	DirAccess.remove_absolute(FOLDER + "/Suggestions.g.cs")
	DirAccess.remove_absolute(FOLDER)


func _shows_inherited_in_gray() -> void:
	await _select("Name")
	var own := _field("data_bind")
	var inherited := _field("data_bind_visible")
	_check(own and inherited, "both fields")
	if own and inherited:
		_check(own.get_theme_color("font_color") != inherited.get_theme_color("font_color"), "another color for the inherited one")


func _hides_without_a_node() -> void:
	EditorInterface.edit_resource(StyleBoxFlat.new())
	await _frames()
	_check(EditorInterface.get_inspector().find_child("GodotBindings", true, false) == null, "no section for a resource")


# Selects a node of the open scene in the Inspector.
func _select(path: String) -> Node:
	var node := EditorInterface.get_edited_scene_root().get_node(path)
	EditorInterface.edit_node(node)
	await _frames()
	return node


# The text field of the path of a binding: GodotBindings/<metadata name>/Source.
func _field(key: String) -> LineEdit:
	var row := _row(key)
	return row.find_child("Source", true, false) as LineEdit if row else null


func _row(key: String) -> Node:
	return _section().find_child(key, true, false) if _section() else null


func _section() -> Node:
	return EditorInterface.get_inspector().find_child("GodotBindings", true, false)


func _check(valid: Variant, what: String) -> void:
	if not valid:
		_failures.append("expected " + what)


func _frames() -> void:
	for i in 5:
		await get_tree().process_frame
