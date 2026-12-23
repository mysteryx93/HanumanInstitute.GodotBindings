extends "case.gd"

const Declaration := preload("res://addons/godot_bindings/declaration.gd")


func test_parse_reads_source_and_options() -> void:
	var value := Declaration.parse(" Coins, Name |Format={1}: {0}  | Mode = OneWay ")
	equal(value.source, "Coins, Name", "source")
	equal(value.options.keys(), ["Format", "Mode"], "names")
	equal(value.options.values(), ["{1}: {0}", "OneWay"], "values")


func test_parse_reads_scene_path() -> void:
	var value := Declaration.parse("Items | res://Slot.tscn | SelectedItem=Current")
	equal(value.scene, "res://Slot.tscn", "scene")
	equal(value.options.keys(), ["SelectedItem"], "names")


func test_escapes_survive_an_edit() -> void:
	var text := "Name | Format=a \\| b \\\\ {0}"
	var value := Declaration.parse(text)
	equal(value.options.get("Format"), "a | b \\ {0}", "format")
	equal(value.to_text(), text, "text")


func test_to_text_leaves_out_empty_options() -> void:
	var value := Declaration.new()
	value.source = "Coins"
	value.options = { "Format": "{0} coins", "Culture": "" }
	equal(value.to_text(), "Coins | Format={0} coins", "text")


func test_unknown_parts_stay() -> void:
	for text: String in ["Coins | Future=1 | Format={0}", "Items | res://Slot.tscn | Typo"]:
		equal(Declaration.parse(text).to_text(), text, "text")
