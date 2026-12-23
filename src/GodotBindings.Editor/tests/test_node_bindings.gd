extends "case.gd"

const Bindings := preload("res://addons/godot_bindings/node_bindings.gd")
const FakeUndo := preload("fake_undo.gd")


func test_list_holds_only_bindings() -> void:
	var node := create("Label", { "data_bind": "Name", "view_focus": true, "score": 3, "data_id": 7, "data_bind_visible": "IsOpen" })
	equal(Bindings.list(node), PackedStringArray(["data_bind", "data_bind_visible"]), "names")


func test_write_stores_a_text_and_nothing_else() -> void:
	var node := create("Label", { "score": 3 })
	Bindings.write(FakeUndo.new(), node, "data_bind", "Name")
	equal(node.get_meta("data_bind", ""), "Name", "metadata")
	equal(node.get_meta_list().size(), 2, "count of metadata")


func test_write_empty_removes_the_metadata() -> void:
	var node := create("Label", { "data_bind": "Name" })
	Bindings.write(FakeUndo.new(), node, "data_bind", "")
	equal(node.has_meta("data_bind"), false, "metadata")


func test_undo_restores_the_former_state() -> void:
	var node := create("Label", { "data_bind": "Name" })
	var undo := FakeUndo.new()
	Bindings.write(undo, node, "data_bind", "Motto")
	equal(node.get_meta("data_bind"), "Motto", "metadata after the change")
	undo.undo()
	equal(node.get_meta("data_bind"), "Name", "metadata after undo")
	Bindings.write(undo, node, "data_bind_visible", "IsOpen")
	undo.undo()
	equal(node.has_meta("data_bind_visible"), false, "new metadata after undo")
	equal(undo.actions.size(), 2, "count of actions")


func test_write_the_same_text_adds_no_action() -> void:
	var undo := FakeUndo.new()
	var node := create("Label", { "data_bind": "Name" })
	Bindings.write(undo, node, "data_bind", "Name")
	Bindings.write(undo, node, "data_bind", "Motto")
	equal(undo.actions.size(), 1, "count of actions")


func test_inherited_binding_is_the_one_of_the_nearest_base() -> void:
	var derived := open("res://tests/scenes/derived.tscn")
	equal(Bindings.inherited(derived.get_node("Name"), "data_bind"), "Name", "replaced binding")
	equal(Bindings.inherited(derived.get_node("Name"), "data_bind_visible"), "IsOpen", "inherited binding")
	equal(Bindings.inherited(derived.get_node("Coins"), "data_bind"), null, "binding of a new node")
	equal(Bindings.inherited(derived, "data_type"), "Shop", "binding of the root")

	var outer := open("res://tests/scenes/outer.tscn")
	equal(Bindings.inherited(outer.get_node("Shop/Name"), "data_bind"), "Motto", "binding of an instanced scene")
	equal(Bindings.inherited(outer.get_node("Shop"), "data_context"), null, "binding that the outer scene adds")


func test_clearing_a_replacement_brings_the_inherited_one_back() -> void:
	var name := open("res://tests/scenes/derived.tscn").get_node("Name")
	var undo := FakeUndo.new()
	Bindings.write(undo, name, "data_bind", "")
	equal(name.get_meta("data_bind", ""), "Name", "metadata")
	undo.undo()
	equal(name.get_meta("data_bind", ""), "Motto", "metadata after undo")
	Bindings.write(undo, name, "data_bind_visible", "")
	equal(name.get_meta("data_bind_visible", ""), "IsOpen", "inherited binding, which can't be removed")
