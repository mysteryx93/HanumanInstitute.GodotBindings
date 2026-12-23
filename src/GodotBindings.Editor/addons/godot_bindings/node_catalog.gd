@tool
extends RefCounted
## What a node can bind, by the names that the metadata uses.

# The main property of each class, before the text of any other. The first class that the node derives from counts.
const _MAIN: Dictionary[String, String] = {
	"OptionButton": "selected", "Range": "value", "TextureRect": "texture", "CheckBox": "button_pressed", "CheckButton": "button_pressed",
	"ColorPickerButton": "color", "ColorPicker": "color", "TabContainer": "current_tab", "TabBar": "current_tab", "FoldableContainer": "folded",
}
# The properties that the player edits, by class.
const _EDITED: Dictionary[String, String] = {
	"LineEdit": "text", "TextEdit": "text", "OptionButton": "selected", "BaseButton": "button_pressed", "Range": "value",
	"ColorPickerButton": "color", "ColorPicker": "color", "TabContainer": "current_tab", "TabBar": "current_tab", "FoldableContainer": "folded",
}
const _MENUS: PackedStringArray = ["PopupMenu", "MenuButton"]
const _TEXT_LISTS: PackedStringArray = ["OptionButton", "ItemList", "TabBar", "PopupMenu", "MenuButton"]
const _MULTIMESHES: PackedStringArray = ["MultiMeshInstance2D", "MultiMeshInstance3D"]
# The classes that only hold other nodes, besides the containers.
const _HOLDERS: PackedStringArray = ["Node", "Node2D", "Node3D", "Control", "Panel"]


## The property that data_bind binds, or an empty text when the node has none.
static func main_property(node: Node) -> String:
	for type in _MAIN:
		if node.is_class(type):
			return _MAIN[type]
	return "text" if "text" in properties(node) else ""


## The properties that data_bind_ accepts, with those that the script of the node declares.
static func properties(node: Node) -> PackedStringArray:
	var names: PackedStringArray = []
	for property in node.get_property_list():
		var name: String = property.name
		if property.usage & (PROPERTY_USAGE_EDITOR | PROPERTY_USAGE_SCRIPT_VARIABLE) and name.is_valid_ascii_identifier() \
				and not name.begins_with("_") and name != "script" \
				and not property.usage & (PROPERTY_USAGE_CATEGORY | PROPERTY_USAGE_GROUP | PROPERTY_USAGE_SUBGROUP):
			names.append(name)
	names.sort()
	return names


## The signals that data_command_ accepts, with those that the script of the node declares.
static func signals(node: Node) -> PackedStringArray:
	var names: PackedStringArray = []
	for found in node.get_signal_list():
		if not found.name.begins_with("_"):
			names.append(found.name)
	names.sort()
	return names


## The metadata names that Add offers, without the one of each property and signal.
static func keys(node: Node, is_root: bool) -> PackedStringArray:
	var names: PackedStringArray = []
	var holds := node is Container or node.get_class() in _HOLDERS
	if main_property(node):
		names.append("data_bind")
	if node is BaseButton:
		names.append("data_command")
	if holds or _is_any(node, _TEXT_LISTS) or _is_any(node, _MULTIMESHES):
		names.append("data_items")
	if holds:
		names.append("data_content")
	if not is_root and (node.scene_file_path or node.get_script()):
		names.append("data_context")
	if main_property(node) == "text" and not _edits(node, "text") and not node is BaseButton:
		names.append("data_errors")
	if is_root:
		names.append_array(["data_type", "data_parent"])
	if ClassDB.class_get_api_type(node.get_class()) == ClassDB.API_EXTENSION:
		names.append("data_node_type")
	return names


## The names of the options that a binding of the node accepts.
static func options(node: Node, key: String) -> PackedStringArray:
	if key == "data_command" or key.begins_with("data_command_"):
		return ["Parameter", "ParameterPath"]
	if key == "data_content":
		return ["ContextPath"]
	if key == "data_items":
		return _item_options(node)
	if key != "data_bind" and not key.begins_with("data_bind_"):
		return []
	var property := key.trim_prefix("data_bind_") if key != "data_bind" else main_property(node)
	var names: PackedStringArray = [
		"Format", "Plural", "Context", "Culture", "Converter", "ConverterParameter", "FallbackValue", "TargetNullValue", "Mode",
	]
	if property not in properties(node):
		names.insert(0, "Target")
	elif _edits(node, property):
		names.append_array(["Signal", "Delay"])
	elif node.get_script():
		names.append("Signal")
	return names


## Whether a binding of the node displays a scene that its text can name.
static func takes_scene(node: Node, key: String) -> bool:
	return key == "data_content" or key == "data_items" and not _is_any(node, _TEXT_LISTS) and not _is_any(node, _MULTIMESHES)


static func _item_options(node: Node) -> PackedStringArray:
	if _is_any(node, _MULTIMESHES):
		return ["Instance"]
	var names: PackedStringArray = ["SelectedItem", "ItemValuePath"]
	var has_texts := _is_any(node, _TEXT_LISTS)
	if has_texts or node is TabContainer:
		names.append_array(["ItemTextPath", "ItemIconPath", "ItemTooltipPath", "ItemDisabledPath"])
	if node is ItemList:
		names.append("SelectedItems")
	if _is_any(node, _MENUS) or not has_texts and not node is TabContainer:
		names.append("ItemCommand")
	if not has_texts:
		names.append("ContextPath")
	if node is ScrollContainer:
		names.append_array(["RowHeight", "ItemWidth"])
	if not has_texts and not node is Control:
		names.append("Instance")
	return names


static func _edits(node: Node, property: String) -> bool:
	for type in _EDITED:
		if node.is_class(type) and _EDITED[type] == property:
			return not node is ProgressBar and not node is TextureProgressBar
	return false


static func _is_any(node: Node, types: PackedStringArray) -> bool:
	for type in types:
		if node.is_class(type):
			return true
	return false
