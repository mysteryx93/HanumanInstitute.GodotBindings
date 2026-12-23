@tool
extends EditorPlugin

const Inspector := preload("inspector.gd")
const Debugger := preload("debugger.gd")

var _inspector := Inspector.new()
var _debugger := Debugger.new()


func _enter_tree() -> void:
	_inspector.undo = get_undo_redo()
	add_inspector_plugin(_inspector)
	add_debugger_plugin(_debugger)


func _exit_tree() -> void:
	remove_inspector_plugin(_inspector)
	_debugger.close()
	remove_debugger_plugin(_debugger)
