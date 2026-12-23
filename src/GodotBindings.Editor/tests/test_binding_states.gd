extends "case.gd"

const BindingStates := preload("res://addons/godot_bindings/binding_states.gd")
const ROW := ["/root/Shop/Name", "data_bind", "Leader.Name", "Mira", "Active"]


func test_receives_only_its_own_messages() -> void:
	var states := BindingStates.new()
	equal(states.receive("godot_bindings:state", [ROW], 0), true, "its message")
	equal(states.receive("godot_bindings:unknown", [], 0), false, "an unknown message")


func test_each_message_replaces_the_list() -> void:
	var states := BindingStates.new()
	states.receive("godot_bindings:state", [ROW, ["/root/Shop/Motto", "data_bind", "Motto", "", "Null"]], 0)
	equal(states.rows(0).size(), 2, "count of rows")
	states.receive("godot_bindings:state", [["/root/Shop/Name", "data_bind", "Leader.Name", "", "No value"]], 0)
	var rows := states.rows(0)
	equal(rows.size(), 1, "count of rows after a scene closed")
	equal(rows[0][4] if rows else "", "No value", "state")


func test_rows_of_another_version_are_left_out() -> void:
	var states := BindingStates.new()
	states.receive("godot_bindings:state", [ROW, ["short"], 3], 0)
	equal(states.rows(0).size(), 1, "count of rows")


func test_sessions_are_apart() -> void:
	var states := BindingStates.new()
	states.receive("godot_bindings:state", [ROW], 0)
	states.receive("godot_bindings:state", [ROW], 1)
	states.clear(0)
	equal(states.rows(0).size(), 0, "rows of the game that stopped")
	equal(states.rows(1).size(), 1, "rows of the other game")
