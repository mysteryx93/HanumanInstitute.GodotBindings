@tool
extends EditorInspectorPlugin
## Shows the bindings of the selected node at the top of the Inspector.

const Section := preload("bindings_section.gd")

## The undo history of the editor.
var undo: EditorUndoRedoManager


func _can_handle(object: Object) -> bool:
	return object is Node


func _parse_begin(object: Object) -> void:
	add_custom_control(Section.new(object as Node, undo))
