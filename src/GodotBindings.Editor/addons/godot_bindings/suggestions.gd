@tool
extends RefCounted
## What to suggest in each field of a binding, as rows of [text, type].

const Models := preload("models.gd")
const Catalog := preload("node_catalog.gd")

var _node: Node
var _models: Models
var _model := ""
var _parent_model := ""


## [param node] is the node that has the bindings, in the open scene.
func _init(node: Node = null, models: Models = null) -> void:
	_node = node
	_models = models
	if node:
		var root := node.owner if node.owner else node
		_model = models.model_of(root.scene_file_path, str(root.get_meta("data_type", "")))
		var parent := str(root.get_meta("data_parent", ""))
		_parent_model = models.model_of("", parent) if parent else ""


## The suggestions for the main text of a binding.
func for_source(key: String, text: String) -> Array:
	if key == "data_type" or key == "data_parent":
		return _names(_models.complete_model(text))
	if key == "data_node_type":
		return []
	return _commands(text) if key.begins_with("data_command") else _paths(_model, text)


## The suggestions for an option of a binding, whose source tells the list that the option is about.
func for_option(source: String, option: String, text: String) -> Array:
	match option:
		"ParameterPath", "ContextPath", "SelectedItem", "SelectedItems":
			return _paths(_model, text)
		"ItemValuePath", "ItemTextPath", "ItemIconPath", "ItemTooltipPath", "ItemDisabledPath":
			return _paths(_models.item_of(_model, source, _parent_model), text)
		"ItemCommand":
			return _commands(text)
		"Signal":
			return _names(_starting(Catalog.signals(_node), text))
		"Scene":
			return _names(_starting(_models.scenes(), text))
	return []


func _paths(model: String, text: String) -> Array:
	return Array(_models.complete(model, text, _parent_model)).map(
		func(path: String) -> Array: return [path, _models.type_of(model, path, _parent_model)])


func _commands(text: String) -> Array:
	return _names(_models.complete_command(_model, text, _parent_model))


static func _starting(names: PackedStringArray, text: String) -> PackedStringArray:
	return Array(names).filter(func(name: String) -> bool: return name.containsn(text) or not text)


static func _names(names: PackedStringArray) -> Array:
	return Array(names).map(func(name: String) -> Array: return [name, ""])
