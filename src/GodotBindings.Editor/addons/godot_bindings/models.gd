@tool
extends RefCounted
## The scenes and models that the last build described, for the suggestions.
## The build writes one Suggestions.g.cs for each C# project of the game. Its second line is a comment that holds JSON.

## The folder that the build writes to.
const FOLDER := "res://.godot/godot_bindings"
const _FILE := "Suggestions.g.cs"

var _scenes := {}
var _types := {}


## Reads the files of every project in a folder, and skips those that aren't valid.
static func read(folder := FOLDER) -> RefCounted:
	var result := new()
	result._read(folder)
	return result


## The paths of the scenes that display a model.
func scenes() -> PackedStringArray:
	return _sorted(_scenes.keys())


## The full type name of the model that a scene displays, or an empty text.
## [param declared] is the data_type of the open scene, which can be newer than the build.
func model_of(scene_path: String, declared := "") -> String:
	if not declared:
		return _scenes.get(scene_path, "")
	if declared in _types:
		return declared
	var matches := _types.keys().filter(func(x: String) -> bool: return _short(x) == declared)
	return matches[0] if matches.size() == 1 else ""


## The models that complete the text of data_type, by their short name, or their full name when two share it.
func complete_model(text: String) -> PackedStringArray:
	var names := []
	for type: String in _types:
		if _begins(_short(type), text) or _begins(type, text):
			names.append(_short(type) if model_of("", _short(type)) else type)
	return _sorted(names)


## The paths that complete a text, such as "Leader.Na" to "Leader.Name".
func complete(model: String, text: String, parent_model := "") -> PackedStringArray:
	var start := _path_start(text)
	return _complete(model, text.left(start), text.substr(start), parent_model, "properties")


## The type of the property at a path, as C# writes it, or an empty text.
func type_of(model: String, path: String, parent_model := "") -> String:
	path = path.substr(_path_start(path))
	var property := _property(model, path, parent_model)
	return _short(property.get("item", "")) if path.ends_with("]") else property.get("type", "")


## The full type name of the items of the list at a path, or an empty text.
func item_of(model: String, path: String, parent_model := "") -> String:
	return _property(model, path.strip_edges(), parent_model).get("item", "")


## The commands and methods that complete the text of data_command.
func complete_command(model: String, text: String, parent_model := "") -> PackedStringArray:
	return _complete(model, "", text, parent_model, "commands")


func _read(folder: String) -> void:
	if not DirAccess.dir_exists_absolute(folder):
		return
	for name in DirAccess.get_directories_at(folder):
		_read(folder.path_join(name))
	if not FileAccess.file_exists(folder.path_join(_FILE)):
		return
	var lines := FileAccess.get_file_as_string(folder.path_join(_FILE)).split("\n")
	var json := JSON.new()
	if lines.size() < 2 or json.parse(lines[1].trim_prefix("// ")) != OK or not json.data is Dictionary:
		return
	if json.data.get("scenes") is Dictionary and json.data.get("types") is Dictionary:
		_scenes.merge(json.data.scenes)
		_types.merge(json.data.types)


# Completes the last name of a path with the members of the object before it.
func _complete(model: String, before: String, path: String, parent_model: String, members: String) -> PackedStringArray:
	var dot := path.rfind(".")
	var owner := _owner(model, path.left(maxi(dot, 0)), parent_model)
	var names := []
	for name: String in _types.get(owner, {}).get(members, []):
		if _begins(name, path.substr(dot + 1)):
			names.append(before + path.left(dot + 1) + name)
	return _sorted(names)


# The description of the property at the end of a path, or an empty dictionary.
func _property(model: String, path: String, parent_model: String) -> Dictionary:
	var dot := path.rfind(".")
	var owner := _owner(model, path.left(maxi(dot, 0)), parent_model)
	return _types.get(owner, {}).get("properties", {}).get(path.substr(dot + 1).get_slice("[", 0), {})


# The type of the object that a path reaches, or an empty text when the build doesn't describe it.
func _owner(model: String, path: String, parent_model: String) -> String:
	var type := model
	var names := path.split(".", false)
	if names and names[0] == "parent":
		type = parent_model
		names.remove_at(0)
	for name in names:
		var property: Dictionary = _types.get(type, {}).get("properties", {}).get(name.get_slice("[", 0), {})
		type = property.get("item" if name.ends_with("]") else "model", "")
	return type


# Where the last of several paths starts, after the ! that reverses it.
static func _path_start(text: String) -> int:
	var start := text.rfind(",") + 1
	while start < text.length() and text[start] in " !":
		start += 1
	return start


static func _short(type: String) -> String:
	return type.substr(maxi(type.rfind("."), type.rfind("+")) + 1)


static func _begins(name: String, text: String) -> bool:
	return name.to_lower().begins_with(text.to_lower())


static func _sorted(names: Array) -> PackedStringArray:
	var result := PackedStringArray(names)
	result.sort()
	return result
