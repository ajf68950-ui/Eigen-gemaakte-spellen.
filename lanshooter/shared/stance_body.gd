class_name StanceBody
extends RefCounted
## Laat een CharacterBody3D hurken, liggen en leunen: botsvorm, ruimte boven en
## achter je, en hoe ver je opzij kunt. Gebruikt door de netwerkspeler (server en
## client, precies gelijk) en door de speler die alleen rondloopt.

const LEAN_SPEED := 2.8       # sneller dan dit loop je niet terwijl je leunt

# Wens
var want := BodyPose.STAND
var want_lean := 0.0
# Huidige houding (zie shared/body_pose.gd)
var stance := BodyPose.STAND
var low := 0.0
var lean := 0.0

var _body: CharacterBody3D
var _col: CollisionShape3D
var _shape: CapsuleShape3D


func _init(body: CharacterBody3D, col: CollisionShape3D) -> void:
	_body = body
	_col = col
	_shape = col.shape


## Elke physics-stap, vóór het lopen.
func update(delta: float) -> void:
	var next := clampi(want, BodyPose.STAND, BodyPose.PRONE)
	if next == BodyPose.PRONE and stance != BodyPose.PRONE and not can_lie():
		next = stance
	while next < stance and not _head_room(BodyPose.HEIGHTS[next]):
		next += 1   # iets boven je hoofd: zo laag blijven als nodig
	if next != stance:
		stance = next
		_shape.height = BodyPose.HEIGHTS[stance]
		_col.position.y = _shape.height * 0.5
	low = move_toward(low, float(stance), delta * (2.2 if low > 1.0 or stance == BodyPose.PRONE else 5.0))

	var side := clampf(want_lean, -1.0, 1.0)
	if stance == BodyPose.PRONE or not _body.is_on_floor():
		side = 0.0
	if side != 0.0:
		# Muur naast je: dan leun je maar zo ver als past
		var room := _sweep(BodyPose.eye(low, 0.0), Vector3(signf(side), 0, 0), BodyPose.LEAN_SIDE + 0.02, 0.16)
		side *= clampf((room - 0.02) / BodyPose.LEAN_SIDE, 0.0, 1.0)
	lean = move_toward(lean, side, delta * 5.0)


## Snelheid (vlak) bij deze houding: stand/hurk/kruip-tempo en benen uit de muur.
func limit_speed(flat: Vector3, delta: float) -> Vector3:
	if absf(lean) > 0.3:
		flat = flat.limit_length(LEAN_SPEED)
	if stance == BodyPose.PRONE:
		# Benen niet door een muur laten steken: naar voren schuiven
		var short := BodyPose.PRONE_BEHIND - room_behind(_body.rotation.y)
		if short > 0.02:
			flat -= _body.transform.basis.z * minf(short / delta, 3.0)
	return flat


## Mag je liggend naar deze kant draaien, of gaan je benen dan door een muur?
func can_turn(yaw: float) -> bool:
	if stance != BodyPose.PRONE:
		return true
	var room := room_behind(yaw)
	return room >= BodyPose.PRONE_BEHIND - 0.15 or room >= room_behind(_body.rotation.y)


## Liggend kijk je minder ver omhoog en omlaag.
func limit_pitch(pitch: float, most: float) -> float:
	var lying := clampf(low - 1.0, 0.0, 1.0)
	return clampf(pitch, lerpf(-most, -0.52, lying), lerpf(most, 0.78, lying))


## Past je lichaam hier languit, eventueel na een stukje naar voren schuiven?
func can_lie() -> bool:
	if not _body.is_on_floor():
		return false
	return room_behind(_body.rotation.y) + _sweep(Vector3(0, 0.4, 0), Vector3.FORWARD, 1.8, 0.18) + 0.18 - 0.36 >= BodyPose.PRONE_BEHIND


## Vrije ruimte vlak boven de grond achter je, als je die kant op zou kijken.
func room_behind(at_yaw: float) -> float:
	var back := Basis(Vector3.UP, at_yaw - _body.rotation.y) * Vector3.BACK
	return _sweep(Vector3(0, 0.4, 0), back, BodyPose.PRONE_BEHIND - 0.18, 0.18) + 0.18


## Hoe ver komt een bol vanaf een lokaal punt in een lokale richting?
func _sweep(from: Vector3, dir: Vector3, dist: float, radius: float) -> float:
	var q := PhysicsShapeQueryParameters3D.new()
	var ball := SphereShape3D.new()
	ball.radius = radius
	q.shape = ball
	q.transform = Transform3D(Basis(), _body.global_transform * from)
	q.motion = _body.global_basis * dir * dist
	q.collision_mask = _body.collision_mask
	q.exclude = [_body.get_rid()]
	return _body.get_world_3d().direct_space_state.cast_motion(q)[0] * dist


func _head_room(height: float) -> bool:
	var need := height - 0.35 - 0.3
	return need <= 0.0 or _sweep(Vector3(0, 0.35, 0), Vector3.UP, need, 0.3) >= need - 0.01
