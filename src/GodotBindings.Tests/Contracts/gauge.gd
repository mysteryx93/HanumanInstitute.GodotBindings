extends ProgressBar

signal emptied
signal rating_changed(stars: int)

@export var glow := 0.0
@export var caption := ""
@export var rating := 0

func rate(stars: int) -> void:
	rating = stars
	rating_changed.emit(stars)
