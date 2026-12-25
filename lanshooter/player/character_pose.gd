class_name CharacterPose
extends RefCounted
## Zet een CharacterModel in een houding: staan, hurken, liggen, kruipen en
## leunen, met beide handen aan het wapen. Maten volgen shared/body_pose.gd.

const HIP := 0.93        # heuphoogte van het model
const THIGH := 0.44      # heup tot knie
const FOOT := 0.495      # knie tot zool
const KNEE := 0.075      # zo hoog zit het scharnier als de knie op de grond rust
const LEFT_GRIP := Vector3(-0.02, -0.02, -0.22)   # linkerhand op het wapen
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
	var down := clampf(low, 0.0, 1.0)
	var still := 1.0 - clampf(speed, 0.0, 1.0)     # stil = op één knie, lopend = door de knieën

	# Heup: zo hoog dat de voorste voet op de grond blijft, onderweg naar liggen op de knieën
	var kneel_h := FOOT + THIGH * cos(deg_to_rad(86.0) * down)
	var height := lerpf(lerpf(HIP, 0.61, down), kneel_h, still * down)
	height = lerpf(height, 0.16, smoothstep(0.0, 0.9, lying))

	# Romp: draait om de heup
	var hip := Vector3(0.13 * l, height, lerpf(0.08 * cr, 0.5, lying))
	var over := deg_to_rad(90.0) * lying * (1.25 - 0.25 * lying)     # voorover, iets sneller dan de heup zakt
	var lie := Basis(Vector3.RIGHT, -over)
	var bend := pitch * 0.4 * up - deg_to_rad(10.0 * (1.0 - still)) * cr + deg_to_rad(17.0) * lying
	var torso := Transform3D(lie * Basis(Vector3.BACK, deg_to_rad(-22.0) * l) * Basis(Vector3.RIGHT, bend), hip) \
		* Transform3D(Basis(), Vector3(0, -HIP, 0))
	model._torso.transform = torso
	model._head.basis = Basis(Vector3.RIGHT, pitch * 0.5 + deg_to_rad(70.0) * lying) * Basis(Vector3.BACK, deg_to_rad(10.0) * l)

	# Benen: hoeken vanaf recht omlaag, positief = naar achteren
	var crawl := clampf(speed / 0.7, 0.0, 1.0) * lying
	var wave := sin(model._phase * 2.0)
	var on_knee := acos(clampf((height - KNEE) / THIGH, 0.0, 1.0))
	for side: float in [-1.0, 1.0]:
		var leg: Node3D = model._leg_l if side < 0.0 else model._leg_r
		var knee: Node3D = model._knee_l if side < 0.0 else model._knee_r
		# Staan en lopen komt uit animate()
		var thigh := -leg.rotation.x
		var shin := thigh - knee.rotation.x
		# Hurken: lopend door beide knieën, stil met links voor en rechts op de knie
		var low_thigh := lerpf(thigh - deg_to_rad(62.0), deg_to_rad(-86.0) if side < 0.0 else on_knee, still)
		var low_shin := lerpf(shin + deg_to_rad(43.0), 0.0 if side < 0.0 else deg_to_rad(100.0), still)
		thigh = lerpf(thigh, low_thigh, down)
		shin = lerpf(shin, low_shin, pow(down, 0.6))   # voet eerst optillen, dan zakken
		# Liggen: beide knieën op de grond en dan naar achteren schuiven
		thigh = lerpf(thigh, on_knee, smoothstep(0.0, 0.35, lying))
		shin = lerpf(shin, deg_to_rad(100.0), smoothstep(0.0, 0.15, lying))
		var pull := maxf(0.0, wave * side) * crawl     # kruipen: om en om optrekken
		# Leunen: de ene voet blijft staan, de andere stapt opzij
		var spread := side * deg_to_rad(8.0 * lying + 48.0 * pull) - deg_to_rad(8.0) * (l if l * side < 0.0 else 0.0)
		leg.transform = Transform3D(lie * Basis(Vector3.BACK, spread) * Basis(Vector3.RIGHT, over - thigh), \
			hip + lie * Vector3(side * model.hip_width, 0, 0))
		knee.basis = Basis(Vector3.BACK, -side * deg_to_rad(70.0) * pull) * Basis(Vector3.RIGHT, thigh - shin)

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
	gun.transform = Transform3D(held.basis.slerp(rest.basis, minf(1.0, lying * 4.0)), held.origin.lerp(rest.origin, lying))
	# Nooit verder weg dan de linkerhand kan komen
	var shoulder := model._torso.transform * model._arm_l.position * model._rig.scale.x
	var hand := gun.transform * LEFT_GRIP - shoulder
	var most := (UPPER_ARM + FOREARM - 0.01) * model._rig.scale.x
	if hand.length() > most:
		gun.position -= hand.normalized() * (hand.length() - most)
	_reach(model, model._arm_r, model._elbow_r, gun.transform * Vector3(0, -0.05, 0.03), Vector3(0.7, -0.7, 0.2))
	_reach(model, model._arm_l, model._elbow_l, gun.transform * LEFT_GRIP, Vector3(-0.7, -0.7, 0.2))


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


## Mensen zonder wapen, na apply(): zitten (sit 0 tot 1) en met een arm zwaaien.
static func unarmed(model: CharacterModel, sit: float, low: float, waving: bool, t: float) -> void:
	if model._rig == null:
		return
	var lying := clampf(low - 1.0, 0.0, 1.0)
	if sit > 0.0:
		var hip := Vector3(0, lerpf(HIP, 0.13, sit), 0.05 * sit)
		model._torso.transform = Transform3D(Basis(Vector3.RIGHT, deg_to_rad(6.0) * sit), hip) * Transform3D(Basis(), Vector3(0, -HIP, 0))
		model._head.basis = Basis(Vector3.RIGHT, deg_to_rad(6.0 if waving else -14.0) * sit)
		# Links gestrekt over de vloer, rechts met opgetrokken knie
		for side: float in [-1.0, 1.0]:
			var leg: Node3D = model._leg_l if side < 0.0 else model._leg_r
			var knee: Node3D = model._knee_l if side < 0.0 else model._knee_r
			var thigh := deg_to_rad(86.0 if side < 0.0 else 128.0)
			var bend := deg_to_rad(-4.0 if side < 0.0 else -96.0)
			leg.transform = Transform3D(Basis(Vector3.UP, -side * deg_to_rad(8.0) * sit) * Basis(Vector3.RIGHT, lerpf(leg.rotation.x, thigh, sit)),
				hip + Vector3(side * model.hip_width, 0, 0))
			knee.basis = Basis(Vector3.RIGHT, lerpf(knee.rotation.x, bend, sit))
	var rest := maxf(sit, clampf(low, 0.0, 1.0)) * (1.0 - lying)
	for arm: Node3D in [model._arm_l, model._arm_r]:
		arm.rotation.x = lerpf(arm.rotation.x, deg_to_rad(38.0), rest)
	for elbow: Node3D in [model._elbow_l, model._elbow_r]:
		elbow.rotation.x = lerpf(elbow.rotation.x, deg_to_rad(40.0), rest)
	model._arm_r.rotation.z = 0.07
	model._elbow_r.rotation.z = 0.0
	if waving and lying < 0.5:
		var wave := sin(t * 9.0) * deg_to_rad(18.0)
		model._arm_r.rotation = Vector3(deg_to_rad(158.0), 0, deg_to_rad(12.0) + wave * 0.5)
		model._elbow_r.rotation = Vector3(deg_to_rad(12.0), 0, wave)
