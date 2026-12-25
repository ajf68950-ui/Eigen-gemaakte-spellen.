extends CanvasLayer
## Eenvoudige test-HUD: richtkruis, FPS, snelheid en besturingshulp.
## Het echte HUD komt later in client/; dit is alleen voor de testmap.

@export var player_path: NodePath

@onready var _info: Label = $Info
@onready var _help: Label = $Help
var _player: Player


func _ready() -> void:
	_player = get_node_or_null(player_path)


func _process(_delta: float) -> void:
	if Input.is_action_just_pressed("toggle_debug"):
		_help.visible = not _help.visible
	var text := "FPS: %d" % Engine.get_frames_per_second()
	if _player:
		var v := _player.velocity
		var speed := Vector2(v.x, v.z).length()
		text += "\nSnelheid: %.1f m/s%s" % [speed, "  (sprint)" if _player.is_sprinting else ""]
		text += "\nInvoer: %s" % ("controller" if _player.input.last_device == "controller" else "toetsenbord/muis")
		if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
			text += "\n\nKlik om verder te spelen, Esc = hoofdmenu"
	_info.text = text
	_help.text = _help_text()


func _help_text() -> String:
	if _player and _player.input.last_device == "controller":
		return "Linkerstick: lopen   Rechterstick: kijken\nL3 (stick indrukken): sprint   A / Kruisje: springen\nStart: muis los (2x = menu)   Back/Share: deze hulp"
	return "WASD: lopen   Muis: kijken   Shift: sprint   Spatie: springen\nCtrl/C: hurken   Z: liggen   Q/E: om de hoek kijken\nR: terug naar start   Esc: muis los (2x = menu)   F3: deze hulp"
