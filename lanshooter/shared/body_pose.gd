class_name BodyPose
extends RefCounted
## Houding van een speler. Ooghoogte, botsvorm, trefvlakken en model komen hier
## vandaan, zodat camera, server en wat anderen zien gelijk lopen. Zelfde maten
## als BodyPose.cs (Unity) en FFBodyPose (Unreal).
##
## low: 0 = staan, 1 = hurken, 2 = liggen, ertussenin = onderweg.
## lean: -1 = helemaal naar links leunen, 1 = naar rechts.
## Lokaal: voeten op 0, vooruit = -Z, rechts = +X.

const STAND := 0
const CROUCH := 1
const PRONE := 2

const LEAN_SIDE := 0.40       # zo ver gaan hoofd en ogen opzij (m)
const LEAN_ROLL := 10.0       # graden dat het beeld meekantelt
const PRONE_BEHIND := 1.5     # zo ver steken je benen achter je uit
const HEIGHTS := [1.8, 1.25, 0.7]
const CROUCH_HEAD := 1.14     # hierboven = hoofd als je hurkt (staand: Weapons.HEAD_HEIGHT)


## Waarde bij staan, hurken en liggen, vloeiend ertussen.
static func mix(low: float, stand: Vector3, crouch: Vector3, prone: Vector3) -> Vector3:
	return stand.lerp(crouch, low) if low <= 1.0 else crouch.lerp(prone, low - 1.0)


## Hoeveel het leunen telt: liggend niet.
static func lean_now(low: float, lean: float) -> float:
	return clampf(lean, -1.0, 1.0) * clampf(2.0 - low, 0.0, 1.0)


static func _tilt(p: Vector3, l: float, side: float) -> Vector3:
	return p + Vector3(l * side, -absf(l) * side * 0.18, 0.0)   # schuin = ook iets lager


static func eye(low: float, lean: float) -> Vector3:
	return _tilt(mix(low, Vector3(0, 1.6, 0), Vector3(0, 1.2, 0), Vector3(0, 0.46, -0.2)), lean_now(low, lean), LEAN_SIDE)


## Kogelbaan tegen een speler met voeten op base. Hoofd = bol, romp en benen =
## capsules. Geeft [punt, hoofdschot] of [].
static func hit(from: Vector3, to: Vector3, base: Vector3, yaw: float, low: float, lean: float) -> Array:
	var inv := Transform3D(Basis(Vector3.UP, yaw), base).affine_inverse()
	var a := inv * from
	var b := inv * to
	var l := lean_now(low, lean)
	var head := _tilt(mix(low, Vector3(0, 1.68, 0), Vector3(0, 1.3, 0), Vector3(0, 0.49, -0.11)), l, LEAN_SIDE)
	var chest := _tilt(mix(low, Vector3(0, 1.38, 0), Vector3(0, 1.02, 0), Vector3(0, 0.21, 0.02)), l, 0.27)
	var hip := _tilt(mix(low, Vector3(0, 0.95, 0), Vector3(0, 0.62, 0), Vector3(0, 0.22, 0.5)), l, 0.13)
	var foot := mix(low, Vector3(0, 0.25, 0), Vector3(0, 0.25, -0.17), Vector3(0, 0.18, 1.3))
	var r := 0.32 if low <= 1.0 else lerpf(0.32, 0.23, low - 1.0)
	var best := -1.0
	for part in [[hip, chest], [foot, hip]]:
		var d := _segment_vs_capsule(a, b, part[0], part[1], r)
		if d >= 0.0 and (best < 0.0 or d < best):
			best = d
	var dir := (b - a).normalized()
	var s := Geometry3D.segment_intersects_sphere(a, b, head, 0.17)
	if s.size() > 0:
		var dh := a.distance_to(s[0])
		if best < 0.0 or dh <= best:
			return [from + (to - from).normalized() * dh, true]
	if best < 0.0:
		return []
	# Staand en gehurkt steekt de romp-capsule tot in de hals: daarboven is ook hoofd.
	var is_head: bool = low < 1.2 and (a + dir * best).y > lerpf(Weapons.HEAD_HEIGHT, CROUCH_HEAD, low)
	return [from + (to - from).normalized() * best, is_head]


## Afstand langs from->to tot een capsule, of -1.
static func _segment_vs_capsule(from: Vector3, to: Vector3, p: Vector3, q: Vector3, r: float) -> float:
	var d := (to - from).normalized()
	var ba := q - p
	var oa := from - p
	var baba := ba.dot(ba)
	var bard := ba.dot(d)
	var baoa := ba.dot(oa)
	var qa := baba - bard * bard
	var qb := baba * d.dot(oa) - baoa * bard
	var qc := baba * oa.dot(oa) - baoa * baoa - r * r * baba
	var y := 0.0
	if qa > 0.000001:
		var h := qb * qb - qa * qc
		if h < 0.0:
			return -1.0
		var t := (-qb - sqrt(h)) / qa
		y = baoa + t * bard
		if y > 0.0 and y < baba:
			return t if t >= 0.0 and t <= from.distance_to(to) else -1.0
	elif qc > 0.0:
		return -1.0                          # evenwijdig aan de as en ernaast
	else:
		y = 0.0 if bard > 0.0 else baba      # recht van voren of van achteren: eerst de dop
	var s := Geometry3D.segment_intersects_sphere(from, to, p if y <= 0.0 else q, r)
	return from.distance_to(s[0]) if s.size() > 0 else -1.0
