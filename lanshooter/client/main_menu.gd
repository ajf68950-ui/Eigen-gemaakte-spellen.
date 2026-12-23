extends Control
## Voorscherm / hoofdmenu van Frontline Forge.

@onready var testmap_button: Button = %TestmapButton
@onready var join_button: Button = %JoinButton
@onready var settings_button: Button = %SettingsButton
@onready var quit_button: Button = %QuitButton
@onready var settings_menu: Control = $SettingsMenu
@onready var version_label: Label = $Version


func _ready() -> void:
	version_label.text = "v%s" % ProjectSettings.get_setting("application/config/version", "0.0.0")
	testmap_button.pressed.connect(_on_testmap_pressed)
	join_button.pressed.connect(_on_join_pressed)
	settings_button.pressed.connect(_on_settings_pressed)
	quit_button.pressed.connect(get_tree().quit)
	settings_menu.closed.connect(_on_settings_closed)
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	# Snelkoppeling: "-- --connect=192.168.1.10" gaat direct naar het verbindscherm.
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--connect"):
			_on_join_pressed.call_deferred()
			return
	# Focus op de eerste knop, zodat het menu ook met een controller werkt.
	testmap_button.grab_focus()


func _on_testmap_pressed() -> void:
	if not ResourceLoader.exists(GameConfig.TESTMAP_SCENE):
		push_warning("Testmap bestaat nog niet: %s" % GameConfig.TESTMAP_SCENE)
		testmap_button.text = "Testmap nog niet gebouwd"
		return
	get_tree().change_scene_to_file(GameConfig.TESTMAP_SCENE)


func _on_join_pressed() -> void:
	# Tijdelijk verbindscherm uit de netwerkcode; krijgt later een eigen menu.
	get_tree().change_scene_to_file(GameConfig.JOIN_SCENE)


func _on_settings_pressed() -> void:
	$Center.visible = false
	settings_menu.open()


func _on_settings_closed() -> void:
	$Center.visible = true
	settings_button.grab_focus()
