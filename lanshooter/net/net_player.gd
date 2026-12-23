extends CharacterBody3D
## Een speler in de netwerkwereld. Dezelfde bewegingscode draait op de server
## (de echte waarheid) en op de eigen client (voorspelling).
## Wordt later gekoppeld aan de echte spelerscene uit player/.

const WALK_SPEED := 5.0
const JUMP_VELOCITY := 4.5
const EYE_HEIGHT := 1.6
const INTERP_DELAY := 0.1   # andere spelers 100 ms "in het verleden" tonen voor vloeiende beweging

var peer_id := 0
var display_name := ""
var team := 0
var is_local := false

# Laatste input (op de server komt die van de client).
var in_move := Vector2.ZERO
var in_jump := false
var yaw := 0.0
var pitch := 0.0
var last_input_seq := 0

# Alleen voor Overdrive (zie shared/overdrive_rules.gd)
var overdrive := false
var turbo := false
var airborne := false   # net weggeblazen: één stap niet aan de vloer plakken

var head: Node3D
var _gravity: float = ProjectSettings.get_setting("physics/3d/default_gravity", 9.8)
var _snaps: Array = []   # [tijd, positie, yaw] voor interpolatie


func setup(id: int, pname: String, p_team: int, color: Color, with_visuals: bool) -> void:
	peer_id = id
	display_name = pname
	team = p_team
	name = "P%d" % id

	var col := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.35
	cap.height = 1.8
	col.shape = cap
	col.position.y = 0.9
	add_child(col)

	head = Node3D.new()
	head.name = "Head"
	head.position.y = EYE_HEIGHT
	add_child(head)

	if with_visuals:
		var mi := MeshInstance3D.new()
		mi.name = "Body"
		var cm := CapsuleMesh.new()
		cm.radius = 0.35
		cm.height = 1.8
		var mat := StandardMaterial3D.new()
		mat.albedo_color = color
		cm.material = mat
		mi.mesh = cm
		mi.position.y = 0.9
		add_child(mi)
		var label := Label3D.new()
		label.text = pname
		label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		label.position.y = 2.1
		label.pixel_size = 0.006
		label.modulate = color.lightened(0.4)
		add_child(label)


## Eén physics-stap op basis van de huidige input.
func simulate(delta: float) -> void:
	rotation.y = yaw
	if overdrive:
		_simulate_overdrive(delta)
		return
	if not is_on_floor():
		velocity.y -= _gravity * delta
	elif in_jump:
		velocity.y = JUMP_VELOCITY
	var dir := transform.basis * Vector3(in_move.x, 0.0, in_move.y)
	dir.y = 0.0
	dir = dir.normalized() * minf(in_move.length(), 1.0)
	velocity.x = dir.x * WALK_SPEED
	velocity.z = dir.z * WALK_SPEED
	move_and_slide()


## Snelle beweging: vaart opbouwen, bijsturen in de lucht en doorspringen.
func _simulate_overdrive(delta: float) -> void:
	var wish := transform.basis * Vector3(in_move.x, 0.0, in_move.y)
	wish.y = 0.0
	var grounded := is_on_floor() and not airborne
	velocity = OverdriveRules.move(velocity, wish, grounded, in_jump, turbo, delta)
	floor_snap_length = 0.0 if airborne or in_jump else 0.25
	airborne = false
	move_and_slide()


## Client: snapshot van een andere speler opslaan.
func push_snapshot(t: float, pos: Vector3, s_yaw: float) -> void:
	_snaps.append([t, pos, s_yaw])
	while _snaps.size() > 20:
		_snaps.pop_front()


## Client: andere spelers vloeiend tussen twee snapshots in tekenen.
func interpolate(now: float) -> void:
	if _snaps.is_empty():
		return
	var render_t := now - INTERP_DELAY
	if _snaps.size() == 1 or render_t <= _snaps[0][0]:
		global_position = _snaps[0][1]
		rotation.y = _snaps[0][2]
		return
	for i in range(_snaps.size() - 1):
		var a: Array = _snaps[i]
		var b: Array = _snaps[i + 1]
		if render_t >= a[0] and render_t <= b[0]:
			var w: float = (render_t - float(a[0])) / maxf(float(b[0]) - float(a[0]), 0.0001)
			global_position = (a[1] as Vector3).lerp(b[1], w)
			rotation.y = lerp_angle(float(a[2]), float(b[2]), w)
			return
	var last: Array = _snaps[-1]
	global_position = last[1]
	rotation.y = last[2]
