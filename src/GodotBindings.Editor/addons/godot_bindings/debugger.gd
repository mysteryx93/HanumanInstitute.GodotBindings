@tool
extends EditorDebuggerPlugin
## Passes the messages of the running games on, and shows their bindings in a tab of the debugger.

const BindingStates := preload("binding_states.gd")
const Tab := preload("bindings_tab.gd")

var states := BindingStates.new()
var _tabs: Dictionary[int, Tab] = {}


func _has_capture(capture: String) -> bool:
	return capture == BindingStates.PREFIX


func _capture(message: String, data: Array, session_id: int) -> bool:
	if message == BindingStates.PREFIX + ":ready":
		_watch(session_id)
		return true
	if not states.receive(message, data, session_id):
		return false
	_show(session_id)
	return true


func _setup_session(session_id: int) -> void:
	var tab := Tab.new()
	_tabs[session_id] = tab
	tab.visibility_changed.connect(_watch.bind(session_id))
	var session := get_session(session_id)
	session.stopped.connect(func() -> void:
		states.clear(session_id)
		_show(session_id))
	session.add_session_tab(tab)


## Removes the tabs, when the add-on is turned off.
func close() -> void:
	for session_id in _tabs:
		if is_instance_valid(_tabs[session_id]):
			get_session(session_id).remove_session_tab(_tabs[session_id])
			_tabs[session_id].queue_free()
	_tabs.clear()


# Asks for the bindings while the tab is open. The game costs nothing otherwise.
func _watch(session_id: int) -> void:
	var session := get_session(session_id)
	if session and session.is_active() and session_id in _tabs:
		session.send_message(BindingStates.PREFIX + ":watch", [_tabs[session_id].is_visible_in_tree()])


func _show(session_id: int) -> void:
	if session_id in _tabs and is_instance_valid(_tabs[session_id]):
		_tabs[session_id].show_rows(states.rows(session_id))
