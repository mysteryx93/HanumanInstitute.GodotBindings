@tool
extends VBoxContainer
## A text field that lists suggestions under it while the user types.

## The user entered a text.
signal committed(text: String)

const _MAX_ROWS := 8

## Returns the suggestions for a text, as rows of [text, type].
var suggest: Callable
var edit := LineEdit.new()
var _list := ItemList.new()
var _committed := ""


func _init(field_name := "", text := "") -> void:
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	edit.name = field_name
	edit.text = text
	_committed = text
	edit.text_changed.connect(func(_text: String) -> void: _show_list())
	edit.text_submitted.connect(func(_text: String) -> void: _submit())
	edit.focus_entered.connect(_show_list)
	edit.focus_exited.connect(_commit)
	edit.gui_input.connect(_on_input)
	add_child(edit)
	# The field keeps the focus while the user picks, so leaving the field always means that the text is done.
	_list.focus_mode = Control.FOCUS_NONE
	_list.auto_height = true
	_list.hide()
	_list.item_clicked.connect(func(index: int, _at: Vector2, _button: int) -> void: _pick(index))
	add_child(_list)


## Shows a text without an edit.
func show_text(text: String) -> void:
	_committed = text
	if edit.text != text:
		edit.text = text
		edit.caret_column = text.length()


func _show_list() -> void:
	_list.clear()
	if suggest.is_valid() and edit.has_focus():
		for row: Array in suggest.call(edit.text):
			if _list.item_count == _MAX_ROWS:
				break
			if row[0] != edit.text:
				var index := _list.add_item("%s   %s" % row if row[1] else row[0])
				_list.set_item_metadata(index, row[0])
	_list.visible = _list.item_count > 0


func _pick(index: int) -> void:
	edit.text = _list.get_item_metadata(index)
	edit.caret_column = edit.text.length()
	_show_list()


func _submit() -> void:
	var selected := _list.get_selected_items()
	if _list.visible and selected:
		_pick(selected[0])
	else:
		_commit()


func _commit() -> void:
	_list.hide()
	if edit.text != _committed:
		_committed = edit.text
		committed.emit(edit.text)


func _on_input(event: InputEvent) -> void:
	if not _list.visible:
		return
	var step := 1 if event.is_action_pressed("ui_down", true) else -1 if event.is_action_pressed("ui_up", true) else 0
	if step:
		var selected := _list.get_selected_items()
		var index := posmod((selected[0] if selected else (-1 if step > 0 else 0)) + step, _list.item_count)
		_list.select(index)
		edit.accept_event()
	elif event.is_action_pressed("ui_cancel"):
		_list.hide()
		edit.accept_event()
