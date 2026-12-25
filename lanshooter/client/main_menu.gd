extends Control
## Voorscherm / hoofdmenu van Frontline Forge.
## Spelen, Multiplayer, Admin (wachtwoord), Karakter, Instellingen, Afsluiten.
## Achtergrond (MenuBackground), 3D-karakter (CharacterPreview) en het
## admin-scherm worden in _ready() vanuit code toegevoegd.

const CHARACTER_SCENE := "res://client/character_creator.tscn"
const AdminPanel := preload("res://client/admin_panel.gd")

@onready var play_button: Button = %PlayButton
@onready var multiplayer_button: Button = %MultiplayerButton
@onready var admin_button: Button = %AdminButton
@onready var character_button: Button = %CharacterButton
@onready var settings_button: Button = %SettingsButton
@onready var quit_button: Button = %QuitButton
@onready var menu: Control = $Menu
@onready var settings_menu: Control = $SettingsMenu
@onready var version_label: Label = $Version

var _preview: CharacterPreview
var _name_label: Label
var _admin: Control


func _ready() -> void:
	theme = UiTheme.make()
	_add_background_and_preview()

	version_label.text = "v%s" % ProjectSettings.get_setting("application/config/version", "0.0.0")
	play_button.pressed.connect(_on_play_pressed)
	multiplayer_button.pressed.connect(_on_multiplayer_pressed)
	admin_button.pressed.connect(_on_admin_pressed)
	character_button.pressed.connect(_on_character_pressed)
	settings_button.pressed.connect(_on_settings_pressed)
	quit_button.pressed.connect(get_tree().quit)
	settings_menu.closed.connect(_on_overlay_closed.bind(settings_button))

	_admin = AdminPanel.new()
	_admin.visible = false
	add_child(_admin)
	_admin.closed.connect(_on_overlay_closed.bind(admin_button))

	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	# Snelkoppeling: "-- --connect=192.168.1.10" gaat direct naar het verbindscherm.
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--connect"):
			_on_multiplayer_pressed.call_deferred()
			return
	# Focus op de eerste knop, zodat het menu ook met een controller werkt.
	play_button.grab_focus()


func _add_background_and_preview() -> void:
	var bg := MenuBackground.new()
	add_child(bg)
	move_child(bg, 0)

	_preview = CharacterPreview.new()
	_preview.allow_drag = false
	_preview.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_preview.anchor_left = 0.45
	_preview.offset_bottom = -40
	add_child(_preview)
	move_child(_preview, 1)

	# Titel boven de knoppen
	var vbox: VBoxContainer = $Menu/VBox
	var title := UiTheme.title_label("FRONTLINE\nFORGE", 64)
	vbox.add_child(title)
	vbox.move_child(title, 0)
	var sub := Label.new()
	sub.text = "LAN-shooter  ·  tot 12 tegen 12"
	sub.add_theme_color_override("font_color", UiTheme.TEXT_DIM)
	vbox.add_child(sub)
	vbox.move_child(sub, 1)
	var spacer := Control.new()
	spacer.custom_minimum_size.y = 28
	vbox.add_child(spacer)
	vbox.move_child(spacer, 2)

	# Naam onder het karakter
	_name_label = Label.new()
	_name_label.set_anchors_preset(Control.PRESET_BOTTOM_RIGHT)
	_name_label.anchor_left = 0.45
	_name_label.offset_top = -64
	_name_label.offset_bottom = -36
	_name_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_name_label.add_theme_font_size_override("font_size", 26)
	_name_label.add_theme_color_override("font_color", UiTheme.ACCENT)
	add_child(_name_label)
	move_child(_name_label, 2)
	_update_name()
	GameConfig.settings_changed.connect(_update_name)


func _update_name() -> void:
	_name_label.text = str(GameConfig.get_value("player", "name"))


## Spelen: de knoppen worden even een mapkeuze (alleen rondlopen, zonder server).
## Toont elke map uit GameConfig.MAPS met een "solo"-scene, plus de testmap.
func _on_play_pressed() -> void:
	var buttons: VBoxContainer = %Buttons
	buttons.visible = false
	var list := VBoxContainer.new()
	list.name = "MapList"
	list.add_theme_constant_override("separation", 10)
	buttons.get_parent().add_child(list)
	var header := Label.new()
	header.text = "Kies een map"
	header.add_theme_color_override("font_color", UiTheme.ACCENT)
	header.add_theme_font_size_override("font_size", 24)
	list.add_child(header)
	var first: Button
	var maps: Dictionary = GameConfig.get("MAPS") if GameConfig.get("MAPS") is Dictionary else {}
	for id in maps:
		var path: String = maps[id].get("solo", "")
		if path != "" and ResourceLoader.exists(path):
			var b := _map_button(list, str(maps[id].get("name", id)), path)
			if first == null:
				first = b
	if ResourceLoader.exists(GameConfig.TESTMAP_SCENE):
		var t := _map_button(list, "Testmap", GameConfig.TESTMAP_SCENE)
		if first == null:
			first = t
	var bots := _map_button(list, "Tegen bots: kies een modus", "")
	bots.pressed.connect(func() -> void:
		list.queue_free()
		_choose_mode())
	var back := _map_button(list, "Terug", "")
	back.pressed.connect(func() -> void:
		list.queue_free()
		buttons.visible = true
		play_button.grab_focus())
	(first if first else back).grab_focus()


## Tegen bots: eerst een modus, dan een map.
func _choose_mode() -> void:
	var list := _choice_list("Kies een modus", _on_play_pressed)
	for id in GoalRules.MODES:
		if id == GoalRules.TEAM:
			continue
		var b := _map_button(list, GoalRules.MODES[id].name, "")
		b.tooltip_text = GoalRules.MODES[id].info
		b.pressed.connect(func() -> void:
			list.queue_free()
			_choose_bot_map(id))
	_finish_list(list)


func _choose_bot_map(mode: String) -> void:
	var list := _choice_list("%s: kies een map" % GoalRules.MODES[mode].name, _choose_mode)
	var info := Label.new()
	info.text = GoalRules.MODES[mode].info
	info.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	info.custom_minimum_size.x = 420
	info.add_theme_color_override("font_color", UiTheme.TEXT_DIM)
	list.add_child(info)
	for id in GameConfig.MAPS:
		var b := _map_button(list, str(GameConfig.MAPS[id].get("name", id)), "")
		b.pressed.connect(_start_with_bots.bind(mode, str(id), b))
	_finish_list(list)


func _choice_list(title: String, go_back: Callable) -> VBoxContainer:
	var list := VBoxContainer.new()
	list.add_theme_constant_override("separation", 10)
	list.set_meta("back", go_back)
	%Buttons.get_parent().add_child(list)
	var header := Label.new()
	header.text = title
	header.add_theme_color_override("font_color", UiTheme.ACCENT)
	header.add_theme_font_size_override("font_size", 24)
	list.add_child(header)
	return list


func _finish_list(list: VBoxContainer) -> void:
	var back := _map_button(list, "Terug", "")
	back.pressed.connect(func() -> void:
		list.queue_free()
		(list.get_meta("back") as Callable).call())
	(list.find_children("*", "Button", false, false)[0] as Button).grab_focus()


## Tegen bots op deze pc: start een eigen server op de achtergrond (stopt
## vanzelf als je weggaat) en doe daar meteen aan mee.
func _start_with_bots(mode: String, map: String, button: Button) -> void:
	var port := 8840 + randi() % 100   # niet 8832: daar kan al een server draaien
	var args := PackedStringArray()
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--headless", "--", "--server", "--local", "--mode=" + mode,
		"--bots=%d" % (7 if mode == "overdrive" else 11), "--map=" + map, "--port=%d" % port])
	if OS.create_process(OS.get_executable_path(), args) <= 0:
		button.text = "Starten is mislukt"
		return
	for b in button.get_parent().find_children("*", "Button", false, false):
		(b as Button).disabled = true
	button.text = "%s wordt gestart..." % GoalRules.MODES[mode].name
	Network.player_name = str(GameConfig.get_value("player", "name"))
	Network.want_spectator = false
	Network.wanted_team_name = ""
	Network.connected_to_server.connect(func() -> void:
		get_tree().change_scene_to_file("res://net/game.tscn"), CONNECT_ONE_SHOT)
	Network.connection_failed.connect(func() -> void:
		get_tree().reload_current_scene(), CONNECT_ONE_SHOT)
	await get_tree().create_timer(2.0).timeout
	if Network.join_server("127.0.0.1", port) != OK:
		get_tree().reload_current_scene()


func _map_button(parent: Control, text: String, scene_path: String) -> Button:
	var b := Button.new()
	b.text = text
	b.alignment = HORIZONTAL_ALIGNMENT_LEFT
	b.custom_minimum_size.y = 50
	if scene_path != "":
		b.pressed.connect(func() -> void: get_tree().change_scene_to_file(scene_path))
	parent.add_child(b)
	return b


func _on_multiplayer_pressed() -> void:
	# Tijdelijk verbindscherm uit de netwerkcode; krijgt later een eigen menu.
	get_tree().change_scene_to_file(GameConfig.JOIN_SCENE)


func _on_admin_pressed() -> void:
	menu.visible = false
	_admin.open()


func _on_character_pressed() -> void:
	get_tree().change_scene_to_file(CHARACTER_SCENE)


func _on_settings_pressed() -> void:
	menu.visible = false
	_preview.visible = false
	settings_menu.open()


func _on_overlay_closed(focus_button: Button) -> void:
	menu.visible = true
	_preview.visible = true
	_update_name()
	focus_button.grab_focus()
