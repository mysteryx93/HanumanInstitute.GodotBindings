extends RefCounted
## Records actions as EditorUndoRedoManager does, which only exists in the editor.

var actions: PackedStringArray = []
var _do: Array[Callable] = []
var _undo: Array[Callable] = []


func create_action(name: String, _merge := 0, _context: Object = null) -> void:
	actions.append(name)
	_do.clear()
	_undo.clear()


func add_do_method(object: Object, method: StringName, ...args: Array) -> void:
	_do.append(Callable(object, method).bindv(args))


func add_undo_method(object: Object, method: StringName, ...args: Array) -> void:
	_undo.append(Callable(object, method).bindv(args))


func commit_action(execute := true) -> void:
	if execute:
		for call in _do:
			call.call()


func undo() -> void:
	for call in _undo:
		call.call()
