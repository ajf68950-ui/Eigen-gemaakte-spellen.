class_name CharacterPose
extends RefCounted
## Zet een CharacterModel in een houding: staan, hurken, liggen, kruipen en
## leunen, met beide handen aan het wapen. Maten volgen shared/body_pose.gd.

const HIP := 0.93        # heuphoogte van het model
const UPPER_ARM := 0.29
const FOREARM := 0.29


## Elke frame, na model.animate(). gun = het wapen (zelfde ouder als het model) of null.
static func apply(model: CharacterModel, gun: Node3D, low: float, lean: float, pitch: float, speed: float) -> void:
	if model._rig == null:
		return
	var lying := clampf(low - 1.0, 0.0, 1.0)
	var up := 1.0 - lying
	var cr := clampf(low, 0.0, 1.0) * up
	var l := BodyPose.lean_now(low, lean)
	var walk_l := model._leg_l.rotation.x * up   # looppas van animate()
	var walk_r := model._leg_r.rotation.x * up
	var knee_l := model._knee_l.rotation.x * up
	var knee_r := model._knee_r.rotation.x * up

	# Romp: draait om de heup
	var hip := Vector3(0.13 * l, lerpf(lerpf(HIP, 0.61, clampf(low, 0.0, 1.0)), 0.2, lying), lerpf(0.08 * cr, 0.5, lying * (2.0 - lying)))
	var lie := Basis(Vector3.RIGHT, deg_to_rad(-90.0) * lying)
	var bend := pitch * 0.4 * up - deg_to_rad(10.0) * cr + deg_to_rad(14.0) * lying
	var torso := Transform3D(lie * Basis(Vector3.BACK, deg_to_rad(-22.0) * l) * Basis(Vector3.RIGHT, bend), hip) \
		* Transform3D(Basis(), Vector3(0, -HIP, 0))
	model._torso.transform = torso
	model._head.basis = Basis(Vector3.RIGHT, pitch * 0.5 + deg_to_rad(70.0) * lying) * Basis(Vector3.BACK, deg_to_rad(10.0) * l)

	# Benen: lopen en hurken, of plat gespreid en om en om optrekken (kruipen)
	var kneel := deg_to_rad(70.0) * sin(lying * PI)
	var crawl := clampf(speed / 0.7, 0.0, 1.0) * lying
	var wave := sin(model._phase * 2.0)
	for side: float in [-1.0, 1.0]:
		var leg: Node3D = model._leg_l if side < 0.0 else model._leg_r
		var knee: Node3D = model._knee_l if side < 0.0 else model._knee_r
		var pull := maxf(0.0, wave * side) * crawl
		var x := (walk_l if side < 0.0 else walk_r) + deg_to_rad(62.0) * cr - kneel
		var spread := side * deg_to_rad(8.0 * lying + 48.0 * pull) - deg_to_rad(8.0) * l
		leg.transform = Transform3D(lie * Basis(Vector3.BACK, spread) * Basis(Vector3.RIGHT, x), hip + lie * Vector3(side * model.hip_width, 0, 0))
		knee.basis = Basis(Vector3.BACK, -side * deg_to_rad(70.0) * pull) \
			* Basis(Vector3.RIGHT, (knee_l if side < 0.0 else knee_r) - deg_to_rad(105.0) * cr)

	if gun == null:
		# Zonder wapen: liggend steun je op je onderarmen
		for arm: Node3D in [model._arm_l, model._arm_r]:
			arm.rotation.x = lerpf(arm.rotation.x, deg_to_rad(125.0), lying)
		for elbow: Node3D in [model._elbow_l, model._elbow_r]:
			elbow.rotation.x = lerpf(elbow.rotation.x, deg_to_rad(50.0), lying)
		return
	# Wapen: aan de romp, liggend voor je op de grond
	var held := torso * Transform3D(Basis(Vector3.RIGHT, pitch - bend), Vector3(0.16, 1.33, -0.3))
	var rest := Transform3D(Basis(Vector3.RIGHT, pitch), Vector3(0.09, 0.26, -0.55))
	gun.transform = held.interpolate_with(rest, lying)
	_reach(model, model._arm_r, model._elbow_r, gun.transform * Vector3(0, -0.05, 0.03), Vector3(0.7, -0.7, 0.2))
	_reach(model, model._arm_l, model._elbow_l, gun.transform * Vector3(-0.02, -0.02, -0.22), Vector3(-0.7, -0.7, 0.2))


## Hand naar een punt brengen (twee botten, elleboog naar buiten en omlaag).
static func _reach(model: CharacterModel, arm: Node3D, elbow: Node3D, target: Vector3, outward: Vector3) -> void:
	target = target / model._rig.scale.x                       # het model kan iets groter of kleiner zijn
	var from := model._torso.transform * arm.position
	var to := target - from
	var d := clampf(to.length(), 0.05, UPPER_ARM + FOREARM - 0.005)
	var dir := to.normalized()
	var side := (outward - dir * outward.dot(dir)).normalized()
	var along := (UPPER_ARM * UPPER_ARM - FOREARM * FOREARM + d * d) / (2.0 * d)
	var joint := dir * along + side * sqrt(maxf(0.0, UPPER_ARM * UPPER_ARM - along * along))
	var upper := Basis(Quaternion(Vector3.DOWN, joint.normalized()))
	var lower := Basis(Quaternion(Vector3.DOWN, (dir * d - joint).normalized()))
	arm.basis = model._torso.basis.orthonormalized().inverse() * upper
	elbow.basis = upper.inverse() * lower
