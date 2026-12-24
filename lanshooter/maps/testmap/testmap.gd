extends Node3D
## Testmap: vangt de muis, Esc/Start laat hem los, klikken pakt hem weer.
## Nog een keer Esc/Start (met losse muis) = terug naar het hoofdmenu.

const MAIN_MENU := "res://client/main_menu.tscn"

@onready var player: Player = $Player


func _ready() -> void:
	PlayerInput.ensure_actions()
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("pause"):
		if Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
			Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
		elif ResourceLoader.exists(MAIN_MENU):
			Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
			get_tree().change_scene_to_file(MAIN_MENU)
		else:
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif event is InputEventMouseButton and event.pressed and Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
		get_viewport().set_input_as_handled()  # deze klik telt niet als schot
	elif event is InputEventKey and event.pressed and event.physical_keycode == KEY_R:
		player.respawn()
