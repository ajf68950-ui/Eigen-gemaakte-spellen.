extends CharacterBody3D
## Een speler in de netwerkwereld. Dezelfde bewegingscode draait op de server
## (de echte waarheid) en op de eigen client (voorspelling).
## Wordt later gekoppeld aan de echte spelerscene uit player/.

const WALK_SPEED := 5.0
const JUMP_VELOCITY := 4.5
const CROUCH_SPEED := 2.2
const PRONE_SPEED := 0.9
const INTERP_DELAY := 0.1   # andere spelers 100 ms "in het verleden" tonen voor vloeiende beweging

var peer_id := 0
var display_name := ""
var team := 0
var is_local := false

# Laatste input (op de server komt die van de client).
var in_move := Vector2.ZERO
var in_jump := false
var in_stance := BodyPose.STAND
var in_lean := 0.0
var yaw := 0.0
var pitch := 0.0
var last_input_seq := 0

# Alleen voor Overdrive (zie shared/overdrive_rules.gd)
var overdrive := false
var turbo := false
var airborne := false   # net weggeblazen: één stap niet aan de vloer plakken

# Huidige houding (zie shared/body_pose.gd)
var stance := BodyPose.STAND
var low := 0.0
var lean := 0.0

var model: CharacterModel   # alleen bij andere spelers in beeld
var body: StanceBody        # hurken, liggen en leunen (server en eigen client)
var _speed := 0.0
var head: Node3D
var _gravity: float = ProjectSettings.get_setting("physics/3d/default_gravity", 9.8)
var _snaps: Array = []   # [tijd, positie, yaw, pitch] voor interpolatie
var _pose_snaps: Array = []   # [tijd, low, lean], komt van net/stance.gd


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
	body = StanceBody.new(self, col)

	head = Node3D.new()
	head.name = "Head"
	head.position = BodyPose.eye(0.0, 0.0)
	add_child(head)

	if with_visuals:
		var label := Label3D.new()
		label.text = pname
		label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		label.position.y = 2.1
		label.pixel_size = 0.006
		label.modulate = color.lightened(0.4)
		add_child(label)


## Het zichtbare lichaam. Komt van buiten, zodat game.gd het bij een respawn kan hergebruiken.
func wear(m: CharacterModel) -> void:
	model = m
	m.name = "Body"
	add_child(m)


## Eén physics-stap op basis van de huidige input.
func simulate(delta: float) -> void:
	rotation.y = yaw
	if overdrive:
		_simulate_overdrive(delta)
		return
	body.want = in_stance
	body.want_lean = in_lean
	body.update(delta)
	stance = body.stance
	low = body.low
	lean = body.lean
	head.position = BodyPose.eye(low, lean)
	if not is_on_floor():
		velocity.y -= _gravity * delta
	elif in_jump and stance == BodyPose.STAND:
		velocity.y = JUMP_VELOCITY
	var dir := transform.basis * Vector3(in_move.x, 0.0, in_move.y)
	dir.y = 0.0
	dir = dir.normalized() * minf(in_move.length(), 1.0)
	var speed: float = [WALK_SPEED, CROUCH_SPEED, PRONE_SPEED][stance]
	dir = body.limit_speed(dir * speed, delta)
	velocity.x = dir.x
	velocity.z = dir.z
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
func push_snapshot(t: float, pos: Vector3, s_yaw: float, s_pitch := 0.0) -> void:
	_snaps.append([t, pos, s_yaw, s_pitch])
	while _snaps.size() > 20:
		_snaps.pop_front()


## Client: houding van een andere speler opslaan.
func push_pose(t: float, s_low: float, s_lean: float) -> void:
	_pose_snaps.append([t, s_low, s_lean])
	while _pose_snaps.size() > 20:
		_pose_snaps.pop_front()


## Twee momenten rond render_t en hoe ver we ertussen zitten.
static func _around(list: Array, render_t: float) -> Array:
	var a: Array = list[-1]
	var b: Array = a
	if render_t <= list[0][0]:
		a = list[0]
		b = a
	else:
		for i in range(list.size() - 1):
			if render_t >= list[i][0] and render_t <= list[i + 1][0]:
				a = list[i]
				b = list[i + 1]
				break
	return [a, b, clampf((render_t - float(a[0])) / maxf(float(b[0]) - float(a[0]), 0.0001), 0.0, 1.0)]


## Client: andere spelers vloeiend tussen twee snapshots in tekenen.
func interpolate(now: float, delta: float) -> void:
	if _snaps.is_empty():
		return
	var before := global_position
	var render_t := now - INTERP_DELAY
	var pair := _around(_snaps, render_t)
	var a: Array = pair[0]
	var b: Array = pair[1]
	var w: float = pair[2]
	global_position = (a[1] as Vector3).lerp(b[1], w)
	rotation.y = lerp_angle(float(a[2]), float(b[2]), w)
	pitch = lerpf(a[3], b[3], w)
	if not _pose_snaps.is_empty():
		pair = _around(_pose_snaps, render_t)
		low = lerpf(pair[0][1], pair[1][1], pair[2])
		lean = lerpf(pair[0][2], pair[1][2], pair[2])
	head.position = BodyPose.eye(low, lean)
	if model == null:
		return
	var moved := global_position - before
	var flat := Vector2(moved.x, moved.z).length() / maxf(delta, 0.001)
	if flat < 20.0:   # sprong = respawn of correctie
		_speed = lerpf(_speed, flat, minf(1.0, delta * 10.0))
	model.animate(_speed, absf(moved.y) < 2.0 * delta, delta)
	CharacterPose.apply(model, get_node_or_null("Gun"), low, lean, pitch, _speed)
