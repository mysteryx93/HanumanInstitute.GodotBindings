@tool
extends Tree
## The Bindings tab of the debugger.

const _TITLES: PackedStringArray = ["Node", "Binding", "Value", "State"]
const _STATES: PackedStringArray = ["Active", "No value", "Null"]


func _init() -> void:
	name = "Bindings"
	hide_root = true
	columns = _TITLES.size()
	column_titles_visible = true
	select_mode = SELECT_ROW
	for i in _TITLES.size():
		set_column_title(i, _TITLES[i])
		set_column_title_alignment(i, HORIZONTAL_ALIGNMENT_LEFT)
		set_column_clip_content(i, true)
	set_column_expand_ratio(1, 2)
	create_item()
	item_selected.connect(func() -> void: _select_node(get_selected().get_text(0)))


## Shows the rows of the game, and keeps the selection and the scrolling.
func show_rows(rows: Array[Array]) -> void:
	var items := get_root().get_children()
	for i in rows.size():
		var item := items[i] if i < items.size() else create_item()
		var texts: PackedStringArray = [rows[i][0], "%s = %s" % [rows[i][1], rows[i][2]], rows[i][3], rows[i][4]]
		for column in texts.size():
			if item.get_text(column) != texts[column]:
				item.set_text(column, texts[column])
				item.set_tooltip_text(column, texts[column])
		if texts[3] in _STATES:
			item.clear_custom_color(3)
		elif item.get_custom_color(3) == Color():
			item.set_custom_color(3, get_theme_color("error_color", "Editor"))
	for i in range(rows.size(), items.size()):
		items[i].free()


# Selects the node of the open scene that the game shows at a path. Other scenes keep the selection.
func _select_node(path: String) -> void:
	var root := EditorInterface.get_edited_scene_root()
	if root == null:
		return
	var names := path.split("/", false)
	var start := names.find(str(root.name))
	var node := root.get_node_or_null("/".join(names.slice(start + 1)) if start >= 0 and start + 1 < names.size() else ".") if start >= 0 else null
	if node:
		EditorInterface.get_selection().clear()
		EditorInterface.get_selection().add_node(node)
		EditorInterface.edit_node(node)
