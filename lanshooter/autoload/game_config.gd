extends Node
## Centrale spelinstellingen en vaste waarden van Frontline Forge.
## Staat als autoload "GameConfig" in project.godot, dus overal bereikbaar
## als GameConfig.settings, GameConfig.save_settings(), enz.

signal settings_changed

const GAME_NAME := "Frontline Forge"
const MAX_PLAYERS_PER_TEAM := 12
const MAX_SPECTATORS := 8 # GOK: aantal toeschouwers, later aan te passen.
const DEFAULT_PORT := 8832 # Standaard serverpoort (UDP), gekozen door Aljan.

const SETTINGS_PATH := "user://settings.cfg"
const TESTMAP_SCENE := "res://maps/testmap/testmap.tscn"

## Speelbare mappen. "solo" = alleen rondlopen vanuit het menu,
## "world" = alleen de wereld + spawnplekken, voor de server en online spelen.
const MAPS := {
	"dagbesteding": {
		"name": "Dagbesteding",
		"solo": "res://maps/dagbesteding/dagbesteding.tscn",
		"world": "res://maps/dagbesteding/dagbesteding_world.tscn",
	},
	"arena": {
		"name": "Testarena",
		"solo": "res://maps/arena/arena.tscn",
		"world": "res://maps/arena/arena_world.tscn",
	},
	"ziekenhuis": {
		"name": "Verlaten ziekenhuis",
		"solo": "res://maps/ziekenhuis/ziekenhuis.tscn",
		"world": "res://maps/ziekenhuis/ziekenhuis_world.tscn",
	},
}
## GOK: nieuwe map is meteen de standaard op de server. Oude arena: "-- --map=arena".
const DEFAULT_MAP := "dagbesteding"
const JOIN_SCENE := "res://net/join_test.tscn"
const SERVER_SCENE := "res://server/server_main.tscn"

## Standaardwaarden. Laag gekozen zodat het spel soepel loopt op een
## OptiPlex 3070 met alleen Intel UHD 630 graphics.
const DEFAULTS := {
	"player": {
		"name": "Soldaat",
	},
	"controls": {
		"mouse_sensitivity": 0.25,
		"controller_sensitivity": 3.0,
		"invert_y": false,
	},
	"video": {
		"fullscreen": false,
		"vsync": true,
		"fov": 80.0,
		"render_scale": 0.75,
		"max_fps": 0,
		## Grafische kwaliteit: "low", "medium" of "high" (schaduwen, LOD, MSAA).
		"quality": "medium",
	},
	"audio": {
		"master_volume": 0.8,
	},
}

var settings: Dictionary = {}


func _ready() -> void:
	load_settings()
	if OS.has_feature("dedicated_server") or "--server" in OS.get_cmdline_user_args():
		_start_server_instead_of_menu.call_deferred()
	if not is_dedicated_server():
		apply_settings()


## True als dit proces als dedicated server draait (headless build of
## gestart met "-- --server").
func is_dedicated_server() -> bool:
	return OS.has_feature("dedicated_server") \
		or DisplayServer.get_name() == "headless" \
		or "--server" in OS.get_cmdline_user_args()


## Start je het spel met "-- --server" (of als headless server-build), dan
## gaat het hoofdmenu meteen door naar de dedicated server.
func _start_server_instead_of_menu() -> void:
	var scene := get_tree().current_scene
	if scene and scene.scene_file_path == ProjectSettings.get_setting("application/run/main_scene"):
		get_tree().change_scene_to_file(SERVER_SCENE)


func get_value(section: String, key: String) -> Variant:
	return settings.get(section, {}).get(key, DEFAULTS[section][key])


func set_value(section: String, key: String, value: Variant) -> void:
	if not settings.has(section):
		settings[section] = {}
	settings[section][key] = value


func load_settings() -> void:
	settings = DEFAULTS.duplicate(true)
	var cfg := ConfigFile.new()
	if cfg.load(SETTINGS_PATH) != OK:
		return
	for section in DEFAULTS:
		for key in DEFAULTS[section]:
			settings[section][key] = cfg.get_value(section, key, DEFAULTS[section][key])


func save_settings() -> void:
	var cfg := ConfigFile.new()
	for section in settings:
		for key in settings[section]:
			cfg.set_value(section, key, settings[section][key])
	var err := cfg.save(SETTINGS_PATH)
	if err != OK:
		push_warning("Instellingen opslaan mislukt: %s" % error_string(err))


func reset_settings() -> void:
	settings = DEFAULTS.duplicate(true)
	apply_settings()


## Zet video- en audio-instellingen direct door naar de engine.
func apply_settings() -> void:
	var fullscreen: bool = get_value("video", "fullscreen")
	DisplayServer.window_set_mode(
		DisplayServer.WINDOW_MODE_FULLSCREEN if fullscreen else DisplayServer.WINDOW_MODE_WINDOWED)
	DisplayServer.window_set_vsync_mode(
		DisplayServer.VSYNC_ENABLED if get_value("video", "vsync") else DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = int(get_value("video", "max_fps"))

	# Lagere render-schaal = minder pixels voor de 3D-wereld, UI blijft scherp.
	var vp := get_viewport()
	vp.scaling_3d_mode = Viewport.SCALING_3D_MODE_BILINEAR
	vp.scaling_3d_scale = clampf(float(get_value("video", "render_scale")), 0.5, 1.0)

	var bus := AudioServer.get_bus_index("Master")
	AudioServer.set_bus_volume_db(bus, linear_to_db(float(get_value("audio", "master_volume"))))
	settings_changed.emit()
