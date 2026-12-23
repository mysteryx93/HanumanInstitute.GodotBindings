extends "case.gd"

const Catalog := preload("res://addons/godot_bindings/node_catalog.gd")


func test_main_property_is_the_documented_one() -> void:
	var expected := {
		"Label": "text", "Button": "text", "LineEdit": "text", "HSlider": "value", "SpinBox": "value", "ProgressBar": "value",
		"CheckBox": "button_pressed", "CheckButton": "button_pressed", "OptionButton": "selected", "ColorPicker": "color",
		"ColorPickerButton": "color", "TextureRect": "texture", "TabContainer": "current_tab", "TabBar": "current_tab",
		"FoldableContainer": "folded", "Label3D": "text", "Node3D": "", "PanelContainer": "",
	}
	for type: String in expected:
		equal(Catalog.main_property(create(type)), expected[type], type)


func test_properties_use_the_names_of_godot() -> void:
	offers(Catalog.properties(create("Label")), ["text", "tooltip_text", "visible"], ["TooltipText", "script", "Control", "metadata/data_bind"], "Label")


func test_members_of_a_script_are_offered() -> void:
	var node := create("ProgressBar")
	node.set_script(preload("gauge.gd"))
	offers(Catalog.properties(node), ["glow", "value"], ["_hidden"], "properties")
	offers(Catalog.signals(node), ["emptied", "mouse_entered"], [], "signals")


func test_keys_depend_on_the_node() -> void:
	offers(Catalog.keys(create("Button"), false), ["data_bind", "data_command"], ["data_items", "data_type", "data_errors"], "Button")
	offers(Catalog.keys(create("VBoxContainer"), false), ["data_items", "data_content"], ["data_bind", "data_command", "data_type"], "VBoxContainer")
	offers(Catalog.keys(create("Label"), false), ["data_bind", "data_errors"], ["data_command"], "Label")
	offers(Catalog.keys(create("Control"), true), ["data_type", "data_parent"], [], "scene root")


func test_options_depend_on_the_binding() -> void:
	offers(Catalog.options(create("LineEdit"), "data_bind"), ["Signal", "Delay", "Converter", "FallbackValue"], ["SelectedItem", "Parameter"], "LineEdit")
	offers(Catalog.options(create("Label"), "data_bind"), ["Format", "Plural"], ["Delay"], "Label")
	offers(Catalog.options(create("Button"), "data_command"), ["Parameter", "ParameterPath"], ["Format"], "Button")
	offers(Catalog.options(create("ItemList"), "data_items"), ["SelectedItems", "ItemTooltipPath", "ItemDisabledPath"], ["RowHeight"], "ItemList")
	offers(Catalog.options(create("ScrollContainer"), "data_items"), ["RowHeight", "ItemWidth"], ["ItemTooltipPath"], "ScrollContainer")
