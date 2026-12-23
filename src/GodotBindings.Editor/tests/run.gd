extends SceneTree
## Runs the tests of the add-on: godot --headless --path src/GodotBindings.Editor --script res://tests/run.gd

const ErrorLog := preload("error_log.gd")


func _init() -> void:
	var log := ErrorLog.new()
	OS.add_logger(log)
	var failed := 0
	var count := 0
	for file in DirAccess.get_files_at("res://tests"):
		if not (file.begins_with("test_") and file.ends_with(".gd")):
			continue
		var script := load("res://tests/" + file) as GDScript
		if script == null or not script.can_instantiate():
			failed += 1
			count += 1
			print("FAIL ", file, " doesn't load")
			continue
		for method in script.get_script_method_list():
			if not method.name.begins_with("test_"):
				continue
			log.errors.clear()
			var test: RefCounted = script.new()
			test.call(method.name)
			test.free_nodes()
			count += 1
			var problems: PackedStringArray = test.failures + log.errors
			var name := "%s.%s" % [file.get_basename(), method.name]
			if problems.is_empty():
				print("PASS ", name)
			else:
				failed += 1
				print("FAIL ", name, ": ", "; ".join(problems))
	print("ADD-ON %d of %d hold" % [count - failed, count])
	quit(1 if failed or count == 0 else 0)
