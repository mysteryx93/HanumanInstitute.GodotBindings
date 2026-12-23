@tool
extends RefCounted
## The bindings of the running games, as they send them.
##
## The editor sends "godot_bindings:watch" with [true] while the tab is open, and [false] after.
## The game sends "godot_bindings:ready" once it listens, and answers with "godot_bindings:state", at most twice per second.
## Its data is the whole list, as rows of [node path, metadata name, declaration, value, state].

## The prefix of the messages.
const PREFIX := "godot_bindings"
const _COLUMNS := 5

var _sessions: Dictionary[int, Array] = {}


## Stores the rows of a message. Returns whether the message is one of the bindings.
func receive(message: String, data: Array, session_id: int) -> bool:
	if message != PREFIX + ":state":
		return false
	_sessions[session_id] = data.filter(_is_row)
	return true


## The rows of the last message of a session. Those that aren't valid are left out.
func rows(session_id: int) -> Array[Array]:
	var result: Array[Array] = []
	result.assign(_sessions.get(session_id, []))
	return result


## Forgets a session whose game stopped.
func clear(session_id: int) -> void:
	_sessions.erase(session_id)


static func _is_row(row: Variant) -> bool:
	return row is Array and row.size() == _COLUMNS and row.all(func(x: Variant) -> bool: return x is String)
