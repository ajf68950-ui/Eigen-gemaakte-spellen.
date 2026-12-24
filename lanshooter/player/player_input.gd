class_name PlayerInput
extends Node
## Verzamelt de input van een speler in een paar simpele velden.
##
## De speler (player.gd) leest ALLEEN deze velden en nooit direct Input.
## Daardoor kan de netwerklaag later dezelfde velden vullen met input die
## van een client binnenkomt (server-authoritative), zonder dat player.gd
## hoeft te veranderen. Zet daarvoor `is_local = false` en vul de velden zelf.

## Beweging: x = links/rechts, y = vooruit(-)/achteruit(+). Lengte max 1.
var move := Vector2.ZERO
## Kijkbeweging deze physics-frame in radialen: x = yaw (links/rechts), y = pitch.
var look_delta := Vector2.ZERO
## True in de frame dat springen net is ingedrukt.
var jump_pressed := false
## True zolang er gesprint wordt.
var sprint := false
## Houding: BodyPose.STAND, CROUCH of PRONE, en leunen van -1 (links) tot 1.
var stance := BodyPose.STAND
var lean := 0.0
## Zet de speler: past hij hier languit?
var can_lie := func() -> bool: return true
## True zolang er geschoten wordt (nog geen wapen, alvast voor later).
var fire := false
## True in de frame dat wisselen tussen eerste/derde persoon is ingedrukt.
var toggle_view_pressed := false

## Leest deze node zelf toetsenbord/muis/controller? Zet uit voor netwerkspelers.
@export var is_local := true

# --- Instellingen (later te koppelen aan het instellingenscherm) ---
## Muisgevoeligheid in radialen per pixel (wordt overschreven door GameConfig).
@export var mouse_sensitivity := 0.0025
## Controller kijksnelheid in graden per seconde bij stick volledig uitgeslagen.
@export var stick_look_speed_deg := 180.0
## Responscurve van de rechterstick (1 = lineair, 2 = fijner richten bij kleine uitslag).
@export var stick_curve := 2.0
## Dode zone voor beide sticks.
@export var stick_deadzone := 0.15
@export var invert_y := false

## Welk apparaat is als laatste gebruikt: "keyboard" of "controller".
var last_device := "keyboard"

var _mouse_accum := Vector2.ZERO
var _stance_input := StanceInput.new()
var _sprint_latched := false  # controller: L3 klikken zet sprint aan tot je stopt


func _ready() -> void:
	ensure_actions()
	# Instellingen uit het instellingenmenu (autoload GameConfig), als die er is.
	var config := get_node_or_null("/root/GameConfig")
	if config:
		_apply_config(config)
		config.connect("settings_changed", _apply_config.bind(config))


## Zet de waarden uit het instellingenmenu om naar onze eenheden.
## Muis: menu 0,25 = 0,0025 rad per pixel. Controller: menu 3,0 = 180 graden per seconde.
func _apply_config(config: Node) -> void:
	mouse_sensitivity = float(config.get_value("controls", "mouse_sensitivity")) * 0.01
	stick_look_speed_deg = float(config.get_value("controls", "controller_sensitivity")) * 60.0
	invert_y = bool(config.get_value("controls", "invert_y"))


func _unhandled_input(event: InputEvent) -> void:
	if not is_local:
		return
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		_mouse_accum += event.relative
		last_device = "keyboard"
	elif event is InputEventKey or event is InputEventMouseButton:
		last_device = "keyboard"
	elif event is InputEventJoypadButton:
		last_device = "controller"
	elif event is InputEventJoypadMotion and absf(event.axis_value) > 0.5:
		last_device = "controller"


## Roep dit één keer per physics-frame aan, vóór de speler beweegt.
func gather(delta: float) -> void:
	if not is_local:
		return

	var captured := Input.mouse_mode == Input.MOUSE_MODE_CAPTURED

	# Beweging: toetsenbord en linkerstick komen via dezelfde actions binnen.
	move = Input.get_vector("move_left", "move_right", "move_forward", "move_back", stick_deadzone)

	# Kijken: muis
	var look := Vector2.ZERO
	if captured:
		look = _mouse_accum * mouse_sensitivity
	_mouse_accum = Vector2.ZERO

	# Kijken: rechterstick met dode zone en curve
	var stick := Input.get_vector("look_left", "look_right", "look_up", "look_down", stick_deadzone)
	if stick != Vector2.ZERO:
		var strength := pow(stick.length(), stick_curve)
		look += stick.normalized() * strength * deg_to_rad(stick_look_speed_deg) * delta

	if invert_y:
		look.y = -look.y
	look_delta = look

	var may_jump := _stance_input.update(delta, Input.is_action_pressed("jump"), false, can_lie)
	stance = _stance_input.stance
	lean = _stance_input.lean
	jump_pressed = Input.is_action_just_pressed("jump") and may_jump
	toggle_view_pressed = Input.is_action_just_pressed("toggle_view")
	fire = captured and Input.is_action_pressed("fire")

	# Sprint: toetsenbord = vasthouden (Shift), controller = L3 klikken (blijft aan tot je stopt).
	if Input.is_action_just_pressed("sprint_toggle"):
		_sprint_latched = not _sprint_latched
	if move.length() < 0.3:
		_sprint_latched = false
	sprint = Input.is_action_pressed("sprint") or _sprint_latched


# ---------------------------------------------------------------------------
# Standaard toetsen. Staat in code zodat project.godot er niet voor hoeft te
# veranderen; acties die al bestaan (bv. later via instellingen) blijven staan.
# Xbox en PlayStation gebruiken in Godot dezelfde knopnummers (SDL-mapping):
#   A = Kruisje, B = Rondje, LB/RB = L1/R1, LT/RT = L2/R2, L3/R3 = stickklik.
# ---------------------------------------------------------------------------
static func ensure_actions() -> void:
	_add_action("move_forward", [_key(KEY_W), _key(KEY_UP), _axis(JOY_AXIS_LEFT_Y, -1.0)])
	_add_action("move_back", [_key(KEY_S), _key(KEY_DOWN), _axis(JOY_AXIS_LEFT_Y, 1.0)])
	_add_action("move_left", [_key(KEY_A), _key(KEY_LEFT), _axis(JOY_AXIS_LEFT_X, -1.0)])
	_add_action("move_right", [_key(KEY_D), _key(KEY_RIGHT), _axis(JOY_AXIS_LEFT_X, 1.0)])
	_add_action("look_left", [_axis(JOY_AXIS_RIGHT_X, -1.0)])
	_add_action("look_right", [_axis(JOY_AXIS_RIGHT_X, 1.0)])
	_add_action("look_up", [_axis(JOY_AXIS_RIGHT_Y, -1.0)])
	_add_action("look_down", [_axis(JOY_AXIS_RIGHT_Y, 1.0)])
	_add_action("jump", [_key(KEY_SPACE), _button(JOY_BUTTON_A)])
	_add_action("sprint", [_key(KEY_SHIFT)])
	_add_action("sprint_toggle", [_button(JOY_BUTTON_LEFT_STICK)])
	_add_action("fire", [_mouse(MOUSE_BUTTON_LEFT), _axis(JOY_AXIS_TRIGGER_RIGHT, 1.0)])
	_add_action("pause", [_key(KEY_ESCAPE), _button(JOY_BUTTON_START)])
	_add_action("toggle_debug", [_key(KEY_F3), _button(JOY_BUTTON_BACK)])
	# GOK: d-pad omhoog voor camera wisselen; R3 houden we vrij voor later (mes/hurken).
	_add_action("toggle_view", [_key(KEY_V), _button(JOY_BUTTON_DPAD_UP)])


static func _add_action(action: StringName, events: Array) -> void:
	if InputMap.has_action(action):
		return
	InputMap.add_action(action, 0.2)
	for ev in events:
		InputMap.action_add_event(action, ev)


static func _key(code: Key) -> InputEventKey:
	var ev := InputEventKey.new()
	ev.physical_keycode = code  # fysieke positie: werkt ook op AZERTY
	ev.device = -1
	return ev


static func _mouse(button: MouseButton) -> InputEventMouseButton:
	var ev := InputEventMouseButton.new()
	ev.button_index = button
	ev.device = -1
	return ev


static func _button(button: JoyButton) -> InputEventJoypadButton:
	var ev := InputEventJoypadButton.new()
	ev.button_index = button
	ev.device = -1
	return ev


static func _axis(axis: JoyAxis, value: float) -> InputEventJoypadMotion:
	var ev := InputEventJoypadMotion.new()
	ev.axis = axis
	ev.axis_value = value
	ev.device = -1
	return ev
