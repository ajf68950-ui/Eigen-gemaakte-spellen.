extends Control
## Instellingenscherm. De rijen worden vanuit code opgebouwd, zodat een
## nieuwe instelling toevoegen één regel in _build_rows() is.

signal closed

@onready var grid: GridContainer = %Grid
@onready var reset_button: Button = %ResetButton
@onready var back_button: Button = %BackButton

var _first_control: Control


func _ready() -> void:
	reset_button.pressed.connect(_on_reset_pressed)
	back_button.pressed.connect(_on_back_pressed)
	_build_rows()


func open() -> void:
	visible = true
	if _first_control:
		_first_control.grab_focus()


func _unhandled_input(event: InputEvent) -> void:
	if visible and event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		_on_back_pressed()


func _build_rows() -> void:
	for child in grid.get_children():
		child.queue_free()
	_first_control = null
	_add_text("Spelernaam", "player", "name")
	_add_slider("Muisgevoeligheid", "controls", "mouse_sensitivity", 0.05, 1.0, 0.01)
	_add_slider("Controllergevoeligheid", "controls", "controller_sensitivity", 0.5, 8.0, 0.1)
	_add_check("Y-as omkeren", "controls", "invert_y")
	_add_slider("Gezichtsveld (FOV)", "video", "fov", 60.0, 110.0, 1.0)
	_add_option("Grafische kwaliteit", "video", "quality",
		[["low", "Laag (oude pc)"], ["medium", "Midden"], ["high", "Hoog"]])
	_add_slider("Render-schaal (lager = sneller)", "video", "render_scale", 0.5, 1.0, 0.05)
	_add_check("Volledig scherm", "video", "fullscreen")
	_add_check("V-Sync", "video", "vsync")
	_add_slider("Volume", "audio", "master_volume", 0.0, 1.0, 0.05)


func _add_label(text: String) -> void:
	var label := Label.new()
	label.text = text
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	grid.add_child(label)


func _remember_first(control: Control) -> void:
	if _first_control == null:
		_first_control = control


func _add_slider(text: String, section: String, key: String, min_v: float, max_v: float, step: float) -> void:
	_add_label(text)
	var row := HBoxContainer.new()
	row.custom_minimum_size.x = 240
	var slider := HSlider.new()
	slider.min_value = min_v
	slider.max_value = max_v
	slider.step = step
	slider.value = float(GameConfig.get_value(section, key))
	slider.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	slider.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var value_label := Label.new()
	value_label.custom_minimum_size.x = 48
	value_label.text = str(snappedf(slider.value, step))
	slider.value_changed.connect(func(v: float) -> void:
		value_label.text = str(snappedf(v, step))
		GameConfig.set_value(section, key, v)
		GameConfig.apply_settings())
	row.add_child(slider)
	row.add_child(value_label)
	grid.add_child(row)
	_remember_first(slider)


func _add_check(text: String, section: String, key: String) -> void:
	_add_label(text)
	var check := CheckBox.new()
	check.button_pressed = bool(GameConfig.get_value(section, key))
	check.toggled.connect(func(on: bool) -> void:
		GameConfig.set_value(section, key, on)
		GameConfig.apply_settings())
	grid.add_child(check)
	_remember_first(check)


## Keuzelijst: opties = [[waarde, tekst], ...]
func _add_option(text: String, section: String, key: String, options: Array) -> void:
	_add_label(text)
	var opt := OptionButton.new()
	opt.custom_minimum_size.x = 240
	var current := str(GameConfig.get_value(section, key))
	for i in options.size():
		opt.add_item(options[i][1], i)
		if options[i][0] == current:
			opt.select(i)
	opt.item_selected.connect(func(i: int) -> void:
		GameConfig.set_value(section, key, options[i][0])
		GameConfig.apply_settings())
	grid.add_child(opt)
	_remember_first(opt)


func _add_text(text: String, section: String, key: String) -> void:
	_add_label(text)
	var edit := LineEdit.new()
	edit.text = str(GameConfig.get_value(section, key))
	edit.max_length = 20
	edit.custom_minimum_size.x = 240
	edit.text_changed.connect(func(t: String) -> void:
		GameConfig.set_value(section, key, t.strip_edges()))
	grid.add_child(edit)
	_remember_first(edit)


func _on_reset_pressed() -> void:
	GameConfig.reset_settings()
	_build_rows()
	await get_tree().process_frame
	open()


func _on_back_pressed() -> void:
	GameConfig.save_settings()
	visible = false
	closed.emit()
