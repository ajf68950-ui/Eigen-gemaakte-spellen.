class_name Player
extends CharacterBody3D
## Speler: lopen, rennen, springen en rondkijken, in eerste of derde persoon
## (wisselen met V / d-pad omhoog). Het uiterlijk komt uit de karaktermaker
## (CharacterData, user://character.cfg) en wordt getekend door $Body (CharacterModel).
## Leest alleen het PlayerInput-kind ($PlayerInput), nooit direct Input,
## zodat dezelfde code later op de server kan draaien.

# --- Beweging (alles in meters en seconden). GOK: waarden voelen "militair",
# --- dus wat trager dan een arena-shooter. Makkelijk bij te stellen in de Inspector.
@export var walk_speed := 4.5
@export var sprint_speed := 7.0
## Sprinten mag alleen als je (ongeveer) vooruit loopt.
@export var sprint_max_angle_deg := 50.0
@export var jump_velocity := 4.6
@export var crouch_speed := 2.2
@export var prone_speed := 0.9
@export var ground_accel := 12.0
@export var ground_friction := 10.0
@export var air_accel := 2.5
## Na van een rand lopen mag je nog even springen.
@export var coyote_time := 0.12
## Spring je net te vroeg, dan springt hij alsnog bij de landing.
@export var jump_buffer := 0.12
## Valt de speler hieronder, dan wordt hij teruggezet naar de spawn.
@export var kill_height := -30.0

@export_group("Camera")
@export var base_fov := 80.0
@export var sprint_fov_bonus := 6.0
@export var max_pitch_deg := 88.0
## Camera in derde persoon: rechts (x), omhoog (y) en achter (z) het hoofd.
@export var third_person_offset := Vector3(0.75, 0.08, 1.75)

@onready var input: PlayerInput = $PlayerInput
@onready var head: Node3D = $Head
@onready var camera: Camera3D = $Head/Camera3D
@onready var model: CharacterModel = $Body

var body: StanceBody
var is_sprinting := false
var third_person := false

## Camera-lagen: laag 2 = eigen lichaam. In eerste persoon zie je dat niet.
const CULL_FIRST_PERSON := 1048573
const CULL_THIRD_PERSON := 1048575

var _gravity: float = ProjectSettings.get_setting("physics/3d/default_gravity", 9.8)
var _coyote_left := 0.0
var _jump_buffer_left := 0.0
var _spawn_transform: Transform3D


func _ready() -> void:
	_spawn_transform = global_transform
	body = StanceBody.new(self, $CollisionShape3D)
	input.can_lie = body.can_lie
	if input.is_local:
		camera.make_current()
		var character := CharacterData.load_data()
		model.apply(character)
		set_third_person(character.camera == "third", false)
		var config := get_node_or_null("/root/GameConfig")
		if config:
			_apply_config(config)
			config.connect("settings_changed", _apply_config.bind(config))
	camera.fov = base_fov


func _apply_config(config: Node) -> void:
	base_fov = float(config.get_value("video", "fov"))


func _physics_process(delta: float) -> void:
	input.gather(delta)
	_apply_look(input.look_delta)
	body.want = input.stance
	body.want_lean = input.lean
	body.update(delta)
	head.position = BodyPose.eye(body.low, body.lean)
	head.rotation.x = body.limit_pitch(head.rotation.x, deg_to_rad(max_pitch_deg))
	_apply_movement(delta)
	if global_position.y < kill_height:
		respawn()
	if input.is_local and input.toggle_view_pressed:
		set_third_person(not third_person)
	model.animate(Vector2(velocity.x, velocity.z).length(), is_on_floor(), delta)
	CharacterPose.apply(model, null, body.low, body.lean, head.rotation.x, velocity.length())
	if input.is_local:
		camera.rotation.z = -deg_to_rad(BodyPose.LEAN_ROLL) * BodyPose.lean_now(body.low, body.lean)
		_update_camera()


## Wisselt tussen eerste en derde persoon. save = keuze onthouden voor de volgende keer.
func set_third_person(on: bool, save := true) -> void:
	third_person = on
	camera.cull_mask = CULL_THIRD_PERSON if on else CULL_FIRST_PERSON
	if not on:
		camera.position = Vector3.ZERO
	if save:
		CharacterData.save_camera("third" if on else "first")


## Derde persoon: camera achter de schouder, maar niet door muren heen.
func _update_camera() -> void:
	if not third_person:
		return
	var from := head.global_position
	# Naar links leunen = over de linkerschouder kijken; liggend iets hoger.
	var l := BodyPose.lean_now(body.low, body.lean)
	var offset := third_person_offset
	offset.x *= 1.0 - 2.0 * smoothstep(0.0, 1.0, -l)
	offset.y += 0.35 * clampf(body.low - 1.0, 0.0, 1.0)
	var to := head.global_transform * offset
	var query := PhysicsRayQueryParameters3D.create(from, to, 1, [get_rid()])
	var hit := get_world_3d().direct_space_state.intersect_ray(query)
	if hit:
		to = hit.position + (from - hit.position).normalized() * 0.2
	camera.global_position = to


func respawn() -> void:
	global_transform = _spawn_transform
	velocity = Vector3.ZERO
	head.rotation.x = 0.0


func _apply_look(look: Vector2) -> void:
	if look == Vector2.ZERO:
		return
	if body.can_turn(rotation.y - look.x):   # liggend: benen niet door een muur
		rotate_y(-look.x)
	head.rotation.x = clampf(head.rotation.x - look.y, -deg_to_rad(max_pitch_deg), deg_to_rad(max_pitch_deg))


func _apply_movement(delta: float) -> void:
	var on_floor := is_on_floor()

	# Zwaartekracht
	if not on_floor:
		velocity.y -= _gravity * delta

	# Springen met coyote time en jump buffer
	_coyote_left = coyote_time if on_floor else maxf(_coyote_left - delta, 0.0)
	_jump_buffer_left = jump_buffer if input.jump_pressed else maxf(_jump_buffer_left - delta, 0.0)
	if _jump_buffer_left > 0.0 and _coyote_left > 0.0 and body.stance == BodyPose.STAND:
		velocity.y = jump_velocity
		_jump_buffer_left = 0.0
		_coyote_left = 0.0
		on_floor = false

	# Gewenste richting in wereldruimte
	var wish := Vector3(input.move.x, 0.0, input.move.y)
	var amount := minf(wish.length(), 1.0)  # analoge stick: halve uitslag = halve snelheid
	var wish_dir := (global_transform.basis * wish).normalized() if amount > 0.0 else Vector3.ZERO

	# Sprint alleen vooruit en op de grond (in de lucht blijft je snelheid behouden)
	var forward_ok := input.move.y < 0.0 and absf(input.move.angle_to(Vector2.UP)) <= deg_to_rad(sprint_max_angle_deg)
	if on_floor:
		is_sprinting = body.stance == BodyPose.STAND and input.sprint and forward_ok and amount > 0.3
	var pace: float = [walk_speed, crouch_speed, prone_speed][body.stance]
	var target_speed := (sprint_speed if is_sprinting else pace) * amount

	var horizontal := Vector3(velocity.x, 0.0, velocity.z)
	var target := wish_dir * target_speed
	if on_floor:
		var rate := ground_accel if amount > 0.0 else ground_friction
		horizontal = horizontal.move_toward(target, rate * walk_speed * delta)
	else:
		# Beperkte luchtbesturing: in de lucht stuur je maar langzaam bij.
		horizontal = horizontal.move_toward(target, air_accel * walk_speed * delta) if amount > 0.0 else horizontal
	if on_floor:
		horizontal = body.limit_speed(horizontal, delta)
	velocity.x = horizontal.x
	velocity.z = horizontal.z

	move_and_slide()

	# Camera FOV iets breder tijdens sprinten (alleen voor de lokale speler)
	if input.is_local:
		var target_fov := base_fov + (sprint_fov_bonus if is_sprinting and horizontal.length() > walk_speed else 0.0)
		camera.fov = lerpf(camera.fov, target_fov, 1.0 - exp(-10.0 * delta))
