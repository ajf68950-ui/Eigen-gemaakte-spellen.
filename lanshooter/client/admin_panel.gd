extends Control
## Admin-scherm in het hoofdmenu, met wachtwoord.
##
## Eerste keer: je kiest zelf een wachtwoord (2x intypen). Het wordt NIET als
## tekst opgeslagen maar als SHA-256-hash met zout in user://admin.cfg.
## GOK: dit beveiligt alleen het admin-scherm op deze pc. Echte serverrechten
## (teamnamen toewijzen, spelers kicken) komen in het web-admin dashboard,
## dat met een eigen wachtwoord op de server zelf werkt.
## Wachtwoord vergeten? Verwijder user://admin.cfg, dan kies je een nieuw.

signal closed

const ADMIN_PATH := "user://admin.cfg"
const MIN_LENGTH := 4

var _panel_box: VBoxContainer
var _status: Label
var _unlocked := false


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.55)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(center)
	var panel := PanelContainer.new()
	panel.custom_minimum_size = Vector2(520, 0)
	center.add_child(panel)
	var margin := MarginContainer.new()
	for side in ["left", "top", "right", "bottom"]:
		margin.add_theme_constant_override("margin_" + side, 24)
	panel.add_child(margin)
	_panel_box = VBoxContainer.new()
	_panel_box.add_theme_constant_override("separation", 10)
	margin.add_child(_panel_box)


func open() -> void:
	visible = true
	_unlocked = false
	if _has_password():
		_show_login()
	else:
		_show_create()


func _unhandled_input(event: InputEvent) -> void:
	if visible and event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		_close()


func _close() -> void:
	_unlocked = false
	visible = false
	closed.emit()


# ---------------------------------------------------------------- schermen

func _clear(title: String) -> void:
	for c in _panel_box.get_children():
		_panel_box.remove_child(c)
		c.queue_free()
	_panel_box.add_child(UiTheme.title_label(title, 32))
	_status = Label.new()
	_status.add_theme_color_override("font_color", UiTheme.ACCENT)
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART


func _show_login() -> void:
	_clear("Admin")
	_text("Voer het admin-wachtwoord in.")
	var pw := _password_field("Wachtwoord")
	_panel_box.add_child(_status)
	var row := _row()
	_btn(row, "Terug", _close)
	var ok := _btn(row, "Inloggen", func() -> void: _try_login(pw.text))
	pw.text_submitted.connect(func(_t: String) -> void: ok.pressed.emit())
	pw.grab_focus.call_deferred()


func _show_create() -> void:
	_clear("Admin instellen")
	_text("Er is nog geen admin-wachtwoord. Kies er nu één (minimaal %d tekens)." % MIN_LENGTH)
	var pw1 := _password_field("Nieuw wachtwoord")
	var pw2 := _password_field("Nog een keer")
	_panel_box.add_child(_status)
	var row := _row()
	_btn(row, "Terug", _close)
	var ok := _btn(row, "Opslaan", func() -> void: _try_set(pw1.text, pw2.text))
	pw2.text_submitted.connect(func(_t: String) -> void: ok.pressed.emit())
	pw1.grab_focus.call_deferred()


func _show_admin() -> void:
	_unlocked = true
	_clear("Admin")
	_text("Je bent ingelogd als admin.")
	var pick := _row()
	var mode := _options(pick, GoalRules.MODES, GoalRules.TEAM)
	var map := _options(pick, GameConfig.MAPS, GameConfig.DEFAULT_MAP)
	var start := _btn(_panel_box, "Server starten op deze pc (poort %d)" % GameConfig.DEFAULT_PORT,
		func() -> void: _start_local_server(mode.get_selected_metadata(), map.get_selected_metadata()))
	start.tooltip_text = "Start een dedicated server op de achtergrond. Anderen verbinden via Multiplayer met het IP van deze pc."
	_btn(_panel_box, "Admin-wachtwoord wijzigen", _show_create)
	_btn(_panel_box, "Instellingenmap openen", func() -> void:
		OS.shell_open(ProjectSettings.globalize_path("user://")))
	_text("Teamnamen toewijzen en spelers beheren komt in het web-admin dashboard van de server.", true)
	_panel_box.add_child(_status)
	_btn(_panel_box, "Uitloggen en terug", _close).grab_focus.call_deferred()


# ---------------------------------------------------------------- acties

func _try_login(pw: String) -> void:
	if _check_password(pw):
		_show_admin()
	else:
		_status.text = "Verkeerd wachtwoord."


func _try_set(pw1: String, pw2: String) -> void:
	if pw1.length() < MIN_LENGTH:
		_status.text = "Te kort: minimaal %d tekens." % MIN_LENGTH
	elif pw1 != pw2:
		_status.text = "De twee wachtwoorden zijn niet gelijk."
	else:
		_save_password(pw1)
		_show_admin()
		_status.text = "Wachtwoord opgeslagen."


func _start_local_server(mode: String, map: String) -> void:
	if not _unlocked:
		return
	var args := PackedStringArray()
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--headless", "--", "--server", "--mode=" + mode, "--map=" + map])
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_status.text = "Server gestart (proces %d) op poort %d. Sluit hem af via Taakbeheer of 'Start server.bat'." % [pid, GameConfig.DEFAULT_PORT]
	else:
		_status.text = "Server starten is mislukt."


# ---------------------------------------------------------------- wachtwoord

func _has_password() -> bool:
	var cfg := ConfigFile.new()
	return cfg.load(ADMIN_PATH) == OK and cfg.has_section_key("admin", "hash")


func _check_password(pw: String) -> bool:
	var cfg := ConfigFile.new()
	if cfg.load(ADMIN_PATH) != OK:
		return false
	var salt: String = cfg.get_value("admin", "salt", "")
	return _hash(salt, pw) == cfg.get_value("admin", "hash", "")


func _save_password(pw: String) -> void:
	var crypto := Crypto.new()
	var salt := crypto.generate_random_bytes(16).hex_encode()
	var cfg := ConfigFile.new()
	cfg.set_value("admin", "salt", salt)
	cfg.set_value("admin", "hash", _hash(salt, pw))
	cfg.save(ADMIN_PATH)


static func _hash(salt: String, pw: String) -> String:
	return (salt + ":" + pw).sha256_text()


# ---------------------------------------------------------------- hulpjes

func _text(t: String, dim := false) -> void:
	var l := Label.new()
	l.text = t
	l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	if dim:
		l.add_theme_color_override("font_color", UiTheme.TEXT_DIM)
	_panel_box.add_child(l)


func _password_field(placeholder: String) -> LineEdit:
	var e := LineEdit.new()
	e.secret = true
	e.placeholder_text = placeholder
	e.custom_minimum_size.y = 40
	_panel_box.add_child(e)
	return e


func _row() -> HBoxContainer:
	var r := HBoxContainer.new()
	r.add_theme_constant_override("separation", 8)
	_panel_box.add_child(r)
	return r


## Keuzelijst uit een Dictionary met id -> {"name"}.
func _options(parent: Control, from: Dictionary, selected: String) -> OptionButton:
	var o := OptionButton.new()
	o.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	o.custom_minimum_size.y = 42
	for id in from:
		o.add_item(from[id].name)
		o.set_item_metadata(-1, id)
		if id == selected:
			o.select(o.item_count - 1)
	parent.add_child(o)
	return o


func _btn(parent: Control, text: String, cb: Callable) -> Button:
	var b := Button.new()
	b.text = text
	b.custom_minimum_size.y = 42
	b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	b.pressed.connect(cb)
	parent.add_child(b)
	return b
