extends "case.gd"

const Models := preload("res://addons/godot_bindings/models.gd")
const FOLDER := "res://tests/suggestions"
const SHOP := "Game.Shop"


func test_scene_has_the_model_of_the_build() -> void:
	var models := Models.read(FOLDER)
	equal(models.model_of("res://Shop.tscn"), SHOP, "scene of the game")
	equal(models.model_of("res://Hero.tscn"), "Models.Hero", "scene of another project")
	equal(models.model_of("res://Other.tscn"), "", "unknown scene")


func test_open_scene_declares_its_model_before_a_build() -> void:
	var models := Models.read(FOLDER)
	equal(models.model_of("res://New.tscn", "Shop"), SHOP, "short name")
	equal(models.model_of("res://Shop.tscn", "Models.Hero"), "Models.Hero", "full name of a newer declaration")
	equal(models.model_of("res://New.tscn", "Quest"), "", "name that two types share")
	equal(models.model_of("res://Shop.tscn", "Missing"), "", "unknown name")


func test_complete_model_uses_the_shortest_name() -> void:
	var models := Models.read(FOLDER)
	equal(models.complete_model("Sh"), PackedStringArray(["Shop"]), "short name")
	equal(models.complete_model("Quest"), PackedStringArray(["Game.Quest", "Models.Quest"]), "names that two types share")


func test_complete_follows_the_path() -> void:
	var models := Models.read(FOLDER)
	equal(models.complete(SHOP, "co"), PackedStringArray(["Coins"]), "a property, in any case")
	equal(models.complete(SHOP, ""), PackedStringArray(["Coins", "Icon", "IsOpen", "Leader", "Party"]), "every property")
	equal(models.complete(SHOP, "Leader."), PackedStringArray(["Leader.IsReady", "Leader.Name", "Leader.Rival"]), "an object")
	equal(models.complete(SHOP, "Leader.Rival.Na"), PackedStringArray(["Leader.Rival.Name"]), "a longer path")
	equal(models.complete(SHOP, "Party[0].Na"), PackedStringArray(["Party[0].Name"]), "an item")
	equal(models.complete(SHOP, "!Leader.Is"), PackedStringArray(["!Leader.IsReady"]), "a reversed bool")
	equal(models.complete(SHOP, "Coins, Leader.Na"), PackedStringArray(["Coins, Leader.Name"]), "the last of several values")
	equal(models.complete("Models.Hero", "parent.Co", SHOP), PackedStringArray(["parent.Coins"]), "the outer model")
	equal(models.complete(SHOP, "Icon."), PackedStringArray(), "a type of Godot")


func test_type_shows_beside_each_name() -> void:
	var models := Models.read(FOLDER)
	equal(models.type_of(SHOP, "Party"), "ObservableCollection<Hero>", "list")
	equal(models.type_of(SHOP, "Party[0].Name"), "string", "property of an item")
	equal(models.type_of("Models.Hero", "parent.Coins", SHOP), "int", "outer model")
	equal(models.type_of(SHOP, "Missing"), "", "unknown property")


func test_commands_are_apart_from_properties() -> void:
	var models := Models.read(FOLDER)
	equal(models.complete_command(SHOP, ""), PackedStringArray(["BuyCommand", "Close"]), "every command")
	equal(models.complete_command(SHOP, "bu"), PackedStringArray(["BuyCommand"]), "command by its start")


func test_without_a_build_there_are_no_suggestions() -> void:
	for folder: String in ["res://tests/missing", "res://tests/suggestions/Broken"]:
		var models := Models.read(folder)
		equal(models.complete(SHOP, ""), PackedStringArray(), "paths")
		equal(models.model_of("res://Shop.tscn"), "", "model")
