@tool
extends RefCounted
## Reads and writes the bindings of a node, which are only its metadata.

const _NAMES: PackedStringArray = [
	"data_bind", "data_command", "data_items", "data_content", "data_context", "data_errors", "data_type", "data_parent", "data_node_type",
]


## The names of the bindings of the node, such as data_bind_visible, in order.
static func list(node: Node) -> PackedStringArray:
	var names: PackedStringArray = []
	for key in node.get_meta_list():
		if (key in _NAMES or key.begins_with("data_bind_") or key.begins_with("data_command_")) and node.get_meta(key) is String:
			names.append(key)
	names.sort()
	return names


## The text of a binding in the scene that this one inherits or instances, or null when that scene has none.
## The binding shows in gray while its text is the same.
static func inherited(node: Node, key: String) -> Variant:
	var edited := node
	while edited.owner:
		edited = edited.owner
	# The scenes that hold the node, from the edited one to the innermost. An outer scene replaces what an inner one declares.
	var scenes: Array[Node] = []
	var current := node
	while current:
		if current == edited or current.scene_file_path:
			scenes.push_front(current)
		if current == edited:
			break
		current = current.get_parent()
	for scene in scenes:
		var packed := load(scene.scene_file_path) as PackedScene if scene.scene_file_path and ResourceLoader.exists(scene.scene_file_path) else null
		var state := packed.get_state() if packed else null
		if state and scene == edited:
			state = state.get_base_scene_state()
		var path := str(scene.get_path_to(node))
		while state:
			var text: Variant = _find(state, path, "metadata/" + key)
			if text != null:
				return text
			state = state.get_base_scene_state()
	return null


## Writes a binding as one action of the undo history, or removes it when the text is empty.
## Removing one that replaces an inherited binding brings the inherited one back.
## [param undo] is the EditorUndoRedoManager.
static func write(undo: Object, node: Node, key: String, text: String) -> void:
	var before: Variant = node.get_meta(key) if node.has_meta(key) else null
	var after: Variant = text if text else inherited(node, key)
	if typeof(before) == typeof(after) and before == after:
		return
	undo.create_action("%s %s" % ["Set" if after != null else "Remove", key], UndoRedo.MERGE_DISABLE, node)
	# Setting null removes the metadata.
	undo.add_do_method(node, &"set_meta", key, after)
	undo.add_undo_method(node, &"set_meta", key, before)
	undo.commit_action()


static func _find(state: SceneState, path: String, property: String) -> Variant:
	for i in state.get_node_count():
		if str(state.get_node_path(i)).trim_prefix("./") == path:
			for j in state.get_node_property_count(i):
				if state.get_node_property_name(i, j) == property:
					return state.get_node_property_value(i, j)
	return null
