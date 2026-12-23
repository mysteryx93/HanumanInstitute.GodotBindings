extends RefCounted
## The base of the test classes. The runner calls each method that starts with test_ on a new instance.

var failures: PackedStringArray = []
var _nodes: Array[Node] = []


## Fails the test unless both values are equal.
func equal(actual: Variant, expected: Variant, what: String) -> void:
	if typeof(actual) != typeof(expected) or actual != expected:
		failures.append("%s: expected %s, received %s" % [what, var_to_str(expected), var_to_str(actual)])


## Fails the test unless the list has every name of one array and none of the other.
func offers(actual: PackedStringArray, included: Array, excluded: Array, what: String) -> void:
	for name: String in included:
		if name not in actual:
			failures.append("%s: %s is missing" % [what, name])
	for name: String in excluded:
		if name in actual:
			failures.append("%s: %s must not show" % [what, name])


## Creates a node that is freed after the test.
func create(type: String, metadata := {}) -> Node:
	var node: Node = ClassDB.instantiate(type)
	for key: String in metadata:
		node.set_meta(key, metadata[key])
	_nodes.append(node)
	return node


## Opens a scene that is freed after the test.
func open(path: String) -> Node:
	var node := (load(path) as PackedScene).instantiate()
	_nodes.append(node)
	return node


func free_nodes() -> void:
	for node in _nodes:
		node.free()
	_nodes.clear()
