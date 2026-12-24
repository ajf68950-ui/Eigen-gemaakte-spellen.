extends Control
## Karaktermaker: links de keuzes, rechts je soldaat in 3D.
## Opslaan schrijft naar user://character.cfg (CharacterData) en je naam naar
## de instellingen (GameConfig). Werkt met muis én controller (d-pad + A).

const MAIN_MENU := "res://client/main_menu.tscn"

var _data: Dictionary
var _preview: CharacterPreview
var _value_labels := {}
var _swatches := {}
var _name_edit: LineEdit
var _camera_button: Button
var _first_focus: Control


func _ready() -> void:
	theme = UiTheme.make()
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	_data = CharacterData.load_data()
	_build_ui()
	_refresh()
	_first_focus.grab_focus.call_deferred()


func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		_back(false)


func _build_ui() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(MenuBackground.new())

	_preview = CharacterPreview.new()
	_preview.auto_rotate = false
	_preview.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_preview.anchor_left = 0.42
	add_child(_preview)

	var margin := MarginContainer.new()
	margin.set_anchors_preset(Control.PRESET_LEFT_WIDE)
	margin.custom_minimum_size.x = 520
	for side in ["left", "top", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 32)
	add_child(margin)

	var panel := PanelContainer.new()
	margin.add_child(panel)
	var inner := MarginContainer.new()
	for side in ["left", "top", "right", "bottom"]:
		inner.add_theme_constant_override("margin_" + side, 20)
	panel.add_child(inner)
	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 8)
	inner.add_child(vbox)

	vbox.add_child(UiTheme.title_label("KARAKTER", 40))

	# Naam (is dezelfde als "Spelernaam" bij Instellingen)
	var name_row := HBoxContainer.new()
	var name_label := Label.new()
	name_label.text = "Naam"
	name_label.custom_minimum_size.x = 150
	name_row.add_child(name_label)
	_name_edit = LineEdit.new()
	_name_edit.text = str(GameConfig.get_value("player", "name"))
	_name_edit.max_length = 20
	_name_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_row.add_child(_name_edit)
	vbox.add_child(name_row)
	_first_focus = _name_edit

	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	vbox.add_child(scroll)
	var rows := VBoxContainer.new()
	rows.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	rows.add_theme_constant_override("separation", 6)
	scroll.add_child(rows)

	for key in CharacterData.ORDER:
		rows.add_child(_option_row(key))
	rows.add_child(_camera_row())

	var hint := Label.new()
	hint.text = "In het spel wissel je met V (controller: d-pad omhoog)\ntussen eerste en derde persoon. Sleep je soldaat om te draaien."
	hint.add_theme_color_override("font_color", UiTheme.TEXT_DIM)
	hint.add_theme_font_size_override("font_size", 14)
	vbox.add_child(hint)

	var buttons := HBoxContainer.new()
	buttons.add_theme_constant_override("separation", 8)
	vbox.add_child(buttons)
	_button(buttons, "Willekeurig", _on_random)
	_button(buttons, "Standaard", _on_default)
	var zoom := _button(buttons, "Zoom", func() -> void: pass)
	zoom.toggle_mode = true   # aan = inzoomen op het hoofd
	zoom.toggled.connect(func(on: bool) -> void: _preview.set_zoom_head(on))
	var row2 := HBoxContainer.new()
	row2.add_theme_constant_override("separation", 8)
	vbox.add_child(row2)
	_button(row2, "Annuleren", _back.bind(false))
	var save := _button(row2, "Opslaan en terug", _back.bind(true))
	save.size_flags_stretch_ratio = 2.0


func _option_row(key: String) -> Control:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 6)
	var label := Label.new()
	label.text = CharacterData.OPTIONS[key].label
	label.custom_minimum_size.x = 150
	row.add_child(label)
	var prev := Button.new()
	prev.text = "<"
	prev.custom_minimum_size = Vector2(40, 34)
	prev.pressed.connect(_step.bind(key, -1))
	row.add_child(prev)
	if CharacterData.has_colors(key):
		var sw := ColorRect.new()
		sw.custom_minimum_size = Vector2(22, 22)
		sw.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		row.add_child(sw)
		_swatches[key] = sw
	var value := Label.new()
	value.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	value.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	row.add_child(value)
	_value_labels[key] = value
	var next := Button.new()
	next.text = ">"
	next.custom_minimum_size = Vector2(40, 34)
	next.pressed.connect(_step.bind(key, 1))
	row.add_child(next)
	return row


func _camera_row() -> Control:
	var row := HBoxContainer.new()
	var label := Label.new()
	label.text = "Camera"
	label.custom_minimum_size.x = 150
	row.add_child(label)
	var btn := Button.new()
	btn.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	btn.custom_minimum_size.y = 34
	btn.pressed.connect(func() -> void:
		_data.camera = "first" if _data.camera == "third" else "third"
		_refresh())
	row.add_child(btn)
	_camera_button = btn
	return row


func _button(parent: Control, text: String, cb: Callable) -> Button:
	var b := Button.new()
	b.text = text
	b.custom_minimum_size.y = 42
	b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	b.pressed.connect(cb)
	parent.add_child(b)
	return b


func _step(key: String, dir: int) -> void:
	var n := CharacterData.option_count(key)
	_data[key] = posmod(int(_data[key]) + dir, n)
	_refresh()


func _refresh() -> void:
	for key in _value_labels:
		_value_labels[key].text = CharacterData.option_name(key, _data[key])
		if _swatches.has(key):
			_swatches[key].color = CharacterData.option_color(key, _data[key])
	_camera_button.text = "Derde persoon" if _data.camera == "third" else "Eerste persoon"
	_preview.show_character(_data)


func _on_random() -> void:
	var cam: String = _data.camera
	_data = CharacterData.randomized()
	_data.camera = cam
	_refresh()


func _on_default() -> void:
	_data = CharacterData.defaults()
	_refresh()


func _back(save: bool) -> void:
	if save:
		CharacterData.save_data(_data)
		var n := _name_edit.text.strip_edges()
		if n != "":
			GameConfig.set_value("player", "name", n)
			GameConfig.save_settings()
	get_tree().change_scene_to_file(MAIN_MENU)
