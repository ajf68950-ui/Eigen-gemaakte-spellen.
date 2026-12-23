extends CharacterBody3D
## Een speler in de netwerkwereld. Dezelfde bewegingscode draait op de server
## (de echte waarheid) en op de eigen client (voorspelling).
## Wordt later gekoppeld aan de echte spelerscene uit player/.

const WALK_SPEED := 5.0
const JUMP_VELOCITY := 4.5
const CROUCH_SPEED := 2.2
const PRONE_SPEED := 0.9
const LEAN_SPEED := 2.8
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
var _shape: CapsuleShape3D
var _col: CollisionShape3D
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
	_shape = cap
	_col = col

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
	_update_pose(delta)
	if not is_on_floor():
		velocity.y -= _gravity * delta
	elif in_jump and stance == BodyPose.STAND:
		velocity.y = JUMP_VELOCITY
	var dir := transform.basis * Vector3(in_move.x, 0.0, in_move.y)
	dir.y = 0.0
	dir = dir.normalized() * minf(in_move.length(), 1.0)
	var speed: float = [WALK_SPEED, CROUCH_SPEED, PRONE_SPEED][stance]
	if absf(lean) > 0.3:
		speed = minf(speed, LEAN_SPEED)
	dir *= speed
	if stance == BodyPose.PRONE:
		# Benen niet door een muur laten steken: naar voren schuiven
		var short := BodyPose.PRONE_BEHIND - room_behind(yaw)
		if short > 0.02:
			dir -= transform.basis.z * minf(short / delta, 3.0)
	velocity.x = dir.x
	velocity.z = dir.z
	move_and_slide()


## Houding bijwerken. Draait op de server en op de eigen client precies gelijk.
func _update_pose(delta: float) -> void:
	var want := clampi(in_stance, BodyPose.STAND, BodyPose.PRONE)
	if want == BodyPose.PRONE and stance != BodyPose.PRONE and not can_lie():
		want = stance
	while want < stance and not _head_room(BodyPose.HEIGHTS[want]):
		want += 1   # iets boven je hoofd: zo laag blijven als nodig
	if want != stance:
		stance = want
		_shape.height = BodyPose.HEIGHTS[stance]
		_col.position.y = _shape.height * 0.5
	low = move_toward(low, float(stance), delta * (2.2 if low > 1.0 or stance == BodyPose.PRONE else 5.0))

	var side := clampf(in_lean, -1.0, 1.0)
	if stance == BodyPose.PRONE or not is_on_floor():
		side = 0.0
	if side != 0.0:
		# Muur naast je: dan leun je maar zo ver als past
		var room := _sweep(BodyPose.eye(low, 0.0), Vector3(signf(side), 0, 0), BodyPose.LEAN_SIDE + 0.02, 0.16)
		side *= clampf((room - 0.02) / BodyPose.LEAN_SIDE, 0.0, 1.0)
	lean = move_toward(lean, side, delta * 5.0)
	head.position = BodyPose.eye(low, lean)


## Past je lichaam hier languit, eventueel na een stukje naar voren schuiven?
func can_lie() -> bool:
	if not is_on_floor():
		return false
	return room_behind(yaw) + _sweep(Vector3(0, 0.4, 0), Vector3.FORWARD, 1.8, 0.18) + 0.18 - 0.36 >= BodyPose.PRONE_BEHIND


## Vrije ruimte vlak boven de grond achter je, als je die kant op zou kijken.
func room_behind(at_yaw: float) -> float:
	var back := Basis(Vector3.UP, at_yaw - rotation.y) * Vector3.BACK
	return _sweep(Vector3(0, 0.4, 0), back, BodyPose.PRONE_BEHIND - 0.18, 0.18) + 0.18


## Hoe ver komt een bol vanaf een lokaal punt in een lokale richting?
func _sweep(from: Vector3, dir: Vector3, dist: float, radius: float) -> float:
	var q := PhysicsShapeQueryParameters3D.new()
	var ball := SphereShape3D.new()
	ball.radius = radius
	q.shape = ball
	q.transform = Transform3D(Basis(), global_transform * from)
	q.motion = global_basis * dir * dist
	q.exclude = [get_rid()]
	return get_world_3d().direct_space_state.cast_motion(q)[0] * dist


func _head_room(height: float) -> bool:
	var need := height - 0.35 - 0.3
	return need <= 0.0 or _sweep(Vector3(0, 0.35, 0), Vector3.UP, need, 0.3) >= need - 0.01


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
