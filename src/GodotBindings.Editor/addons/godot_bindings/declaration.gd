@tool
extends RefCounted
## The value of a binding, such as "Coins | Format={0} coins", as a source and its options.

## The path or paths that the binding reads.
var source := ""
## The scene path of a list or content, or an empty text.
var scene := ""
## The options by name, in the order of the text.
var options: Dictionary[String, String] = {}
# The parts that are neither, which a mistake or another version can write.
var _others: PackedStringArray = []


## Reads a declaration. A part that isn't an option stays, and to_text() writes it back.
static func parse(text: String) -> RefCounted:
	var result := new()
	var parts := _split(text)
	result.source = parts[0]
	for part in parts.slice(1):
		var equals := part.find("=")
		var name := part.left(equals).strip_edges() if equals > 0 else ""
		if name and not name in result.options:
			result.options[name] = part.substr(equals + 1).strip_edges()
		elif part.begins_with("res://") and not result.scene:
			result.scene = part
		else:
			result._others.append(part)
	return result


## Writes the declaration, without the options whose value is empty.
func to_text() -> String:
	var parts: PackedStringArray = [source.strip_edges()]
	if scene:
		parts.append(scene)
	for name in options:
		if options[name]:
			parts.append("%s=%s" % [name, options[name]])
	parts.append_array(_others)
	var escaped: PackedStringArray = []
	for part in parts:
		escaped.append(part.replace("\\", "\\\\").replace("|", "\\|"))
	return " | ".join(escaped)


# Splits a text at each | and trims the parts. \| keeps a | in a part, and \\ a \.
static func _split(text: String) -> PackedStringArray:
	var parts: PackedStringArray = []
	var part := ""
	var i := 0
	while i < text.length():
		if text[i] == "\\" and i + 1 < text.length() and text[i + 1] in "|\\":
			i += 1
			part += text[i]
		elif text[i] == "|":
			parts.append(part.strip_edges())
			part = ""
		else:
			part += text[i]
		i += 1
	parts.append(part.strip_edges())
	return parts
