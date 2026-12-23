extends Logger
## Collects errors, as one in a script ends a test before its checks.

var errors: PackedStringArray = []


func _log_error(_function: String, file: String, line: int, code: String, rationale: String, _notify: bool, type: int, _traces: Array[ScriptBacktrace]) -> void:
	if type != ERROR_TYPE_WARNING:
		errors.append("%s %s at %s:%d" % [rationale, code, file, line])
