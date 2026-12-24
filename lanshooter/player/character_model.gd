class_name CharacterModel
extends Node3D
## Soldaat met ronde, vloeiende vormen: gezicht met ogen, neus, oren en mond,
## kleding met zakken, kraag, riem, vest met tasjes, laarzen met zool en
## veters, handschoenen en camo. Alles wordt in code opgebouwd uit "lofts":
## een reeks ellipsen boven elkaar die tot één glad oppervlak verbonden worden.
## Geen modellen of plaatjes van schijf nodig.
##
## Snel genoeg voor Intel UHD 630: alles wat samen beweegt wordt samengevoegd
## tot één mesh per materiaal, dus een heel karakter kost maar ~30 draw calls.
##
## Gebruik: model.apply(CharacterData.load_data()) en elke frame
## model.animate(snelheid, op_de_grond, delta). Voorkant = -Z.

## Render-laag. Laag 2 = "eigen lichaam": de first-person camera laat die weg.
@export_flags_3d_render var model_layers := 2
@export var cast_shadows := false
## Rondingen: meer = gladder maar zwaarder. Volgt Instellingen > Grafische
## kwaliteit (GameConfig video/quality): low 10, medium 14, high 18.
var segments := 14
const QUALITY_SEGMENTS := {"low": 10, "medium": 14, "high": 18}

var data: Dictionary = {}

var _rig: Node3D
var _torso: Node3D
var _head: Node3D
var _leg_l: Node3D
var _leg_r: Node3D
var _knee_l: Node3D
var _knee_r: Node3D
var _arm_l: Node3D
var _arm_r: Node3D
var _elbow_l: Node3D
var _elbow_r: Node3D
var _phase := 0.0
var hip_width := 0.098   # voor player/character_pose.gd
var _amount := 0.0
var _air := 0.0
var _shadow: MeshInstance3D

var _surfaces := {}   # pivot -> {materiaalnaam: SurfaceTool}
var _mat_defs := {}

static var _mat_cache := {}
static var _tex_cache := {}


func _ready() -> void:
	if data.is_empty():
		apply(CharacterData.defaults())
	_add_ground_shadow()


## Zachte vlek onder de voeten. Maps met gebakken licht vangen geen echte schaduw van spelers.
func _add_ground_shadow() -> void:
	var g := GradientTexture2D.new()
	g.width = 64
	g.height = 64
	g.fill = GradientTexture2D.FILL_RADIAL
	g.fill_from = Vector2(0.5, 0.5)
	g.fill_to = Vector2(0.5, 0.0)
	g.gradient = Gradient.new()
	g.gradient.colors = PackedColorArray([Color(0, 0, 0, 0.55), Color(0, 0, 0, 0)])
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.albedo_texture = g
	_shadow = MeshInstance3D.new()
	var q := PlaneMesh.new()
	q.size = Vector2(1.1, 1.1)
	q.material = m
	_shadow.mesh = q
	_shadow.position.y = 0.025
	_shadow.layers = model_layers
	_shadow.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_shadow)


func apply(new_data: Dictionary) -> void:
	data = CharacterData.clean(new_data)
	if _rig:
		remove_child(_rig)
		_rig.queue_free()
	_build()


## Loopanimatie: heupen, knieën, schouders en ellebogen bewegen mee.
func animate(speed: float, on_floor: bool, delta: float) -> void:
	if _shadow:
		_shadow.visible = on_floor
	if _rig == null:
		return
	var k := 1.0 - exp(-12.0 * delta)
	_amount = lerpf(_amount, clampf(speed / 5.0, 0.0, 1.3) if on_floor else 0.0, k)
	_air = lerpf(_air, 0.0 if on_floor else 1.0, k)
	_phase = fmod(_phase + delta * (2.0 + speed * 1.55), TAU)
	var s := sin(_phase)
	var a := _amount
	_leg_l.rotation.x = s * 0.6 * a + _air * 0.5
	_leg_r.rotation.x = -s * 0.6 * a + _air * 0.2
	_knee_l.rotation.x = -(maxf(0.0, -sin(_phase - 0.6)) * 1.1 * a + 0.05 + _air * 0.8)
	_knee_r.rotation.x = -(maxf(0.0, sin(_phase - 0.6)) * 1.1 * a + 0.05 + _air * 0.4)
	_arm_l.rotation.x = -s * 0.45 * a
	_arm_r.rotation.x = s * 0.45 * a
	_elbow_l.rotation.x = 0.18 + maxf(0.0, -s) * 0.5 * a
	_elbow_r.rotation.x = 0.18 + maxf(0.0, s) * 0.5 * a
	_rig.position.y = -absf(cos(_phase)) * 0.03 * a
	_torso.rotation.y = s * 0.06 * a
	_head.rotation.y = -s * 0.04 * a


# =================================================================== opbouw

func _build() -> void:
	_surfaces.clear()
	segments = _quality_segments()
	_rig = Node3D.new()
	_rig.name = "Rig"
	add_child(_rig)

	var h: float = [0.94, 1.0, 1.06][data.height]
	var w: float = [0.88, 1.0, 1.16][data.body]
	_rig.scale = Vector3.ONE * h
	_define_materials()

	hip_width = 0.098 * w
	_torso = _pivot(_rig, Vector3.ZERO)
	_leg_l = _pivot(_rig, Vector3(-0.098 * w, 0.93, 0))
	_leg_r = _pivot(_rig, Vector3(0.098 * w, 0.93, 0))
	_knee_l = _pivot(_leg_l, Vector3(0, -0.44, 0))
	_knee_r = _pivot(_leg_r, Vector3(0, -0.44, 0))
	var sx := 0.19 * w + 0.035
	_arm_l = _pivot(_torso, Vector3(-sx, 1.44, 0))
	_arm_r = _pivot(_torso, Vector3(sx, 1.44, 0))
	_elbow_l = _pivot(_arm_l, Vector3(0, -0.29, 0))
	_elbow_r = _pivot(_arm_r, Vector3(0, -0.29, 0))
	_head = _pivot(_torso, Vector3(0, 1.585, 0))
	_arm_l.rotation.z = -0.07   # armen in rust iets van het lijf af
	_arm_r.rotation.z = 0.07

	_build_legs(w)
	_build_torso(w)
	_build_arms(w)
	_build_head()
	_commit_all()


# ------------------------------------------------------------------ benen

func _build_legs(w: float) -> void:
	for side in [-1.0, 1.0]:
		var hip: Node3D = _leg_l if side < 0 else _leg_r
		var knee: Node3D = _knee_l if side < 0 else _knee_r
		# Bovenbeen
		_loft(hip, "pants", [
			[0.06, 0.001, 0.001], [0.05, 0.07 * w, 0.075 * w], [0.0, 0.088 * w, 0.092 * w],
			[-0.2, 0.082 * w, 0.085 * w], [-0.38, 0.066 * w, 0.07 * w], [-0.46, 0.06 * w, 0.064 * w],
			[-0.47, 0.001, 0.001]])
		# Cargozak met klep op de zijkant
		_rbox(hip, "pants_dark", Transform3D(Basis(), Vector3(side * 0.083 * w, -0.21, 0.0)), Vector3(0.035, 0.13, 0.11))
		_rbox(hip, "pants_dark", Transform3D(Basis(), Vector3(side * 0.09 * w, -0.14, 0.0)), Vector3(0.03, 0.03, 0.115))
		# Onderbeen met kuit
		_loft(knee, "pants", [
			[0.03, 0.001, 0.001], [0.02, 0.058 * w, 0.062 * w], [-0.12, 0.06 * w, 0.066 * w, 0.008],
			[-0.3, 0.05 * w, 0.054 * w, 0.004], [-0.36, 0.05 * w, 0.054 * w], [-0.37, 0.001, 0.001]])
		if int(data.kneepads) == 1:
			_ellipsoid(knee, "gear", Transform3D(Basis(), Vector3(0, -0.01, -0.045 * w)), Vector3(0.062 * w, 0.075, 0.04))
			_band(knee, "dark", 0.035, 0.02, 0.063 * w, 0.068 * w)
		# Hoge legerlaars met neus naar voren, zool en veters
		_loft(knee, "boots", [
			[-0.24, 0.001, 0.001], [-0.24, 0.056 * w, 0.06 * w], [-0.38, 0.054 * w, 0.06 * w],
			[-0.43, 0.056, 0.085, -0.025], [-0.46, 0.06, 0.125, -0.045], [-0.475, 0.062, 0.135, -0.05]])
		_loft(knee, "sole", [
			[-0.475, 0.064, 0.137, -0.05], [-0.495, 0.064, 0.138, -0.05], [-0.495, 0.001, 0.001, -0.05]])
		for i in 3:
			_band(knee, "dark", -0.284 - i * 0.04, -0.29 - i * 0.04, 0.059 * w, 0.063 * w)


# ------------------------------------------------------------------ romp

func _build_torso(w: float) -> void:
	var t := _torso
	_loft(t, "shirt", [
		[0.86, 0.001, 0.001], [0.87, 0.13 * w, 0.09 * w], [0.94, 0.172 * w, 0.112 * w],
		[1.04, 0.158 * w, 0.104 * w], [1.18, 0.175 * w, 0.114 * w, -0.004], [1.31, 0.195 * w, 0.124 * w, -0.01],
		[1.41, 0.2 * w, 0.115 * w, -0.004, 0.0, 2.6], [1.47, 0.18 * w, 0.1 * w, 0.0, 0.0, 3.0],
		[1.52, 0.1 * w, 0.075 * w], [1.535, 0.001, 0.001]])
	# Kraag en hals
	_loft(t, "shirt_dark", [[1.5, 0.001, 0.001], [1.5, 0.078, 0.074], [1.56, 0.07, 0.068, 0.004], [1.56, 0.001, 0.001]])
	_loft(t, "skin", [[1.49, 0.001, 0.001], [1.49, 0.05, 0.052], [1.6, 0.047, 0.05, 0.005], [1.62, 0.001, 0.001]])
	# Riem met gesp
	_band(t, "belt", 1.0, 0.95, 0.172 * w, 0.116 * w)
	_rbox(t, "metal", Transform3D(Basis(), Vector3(0, 0.975, -0.115 * w)), Vector3(0.05, 0.04, 0.012))
	if int(data.vest) == 0:
		for side in [-1.0, 1.0]:
			var tilt := Basis(Vector3.RIGHT, -0.12)
			_rbox(t, "shirt_dark", Transform3D(tilt, Vector3(side * 0.085 * w, 1.29, -0.122 * w)), Vector3(0.09, 0.1, 0.02))
			_rbox(t, "shirt_dark", Transform3D(tilt, Vector3(side * 0.085 * w, 1.345, -0.127 * w)), Vector3(0.095, 0.03, 0.022))
		_rbox(t, "shirt_dark", Transform3D(Basis(), Vector3(0, 1.2, -0.114 * w)), Vector3(0.012, 0.5, 0.01))
	match int(data.vest):
		1: _tactical_vest(t, w)
		2: _plate_carrier(t, w)


func _tactical_vest(t: Node3D, w: float) -> void:
	_loft(t, "gear", [[1.02, 0.001, 0.001], [1.02, 0.18 * w, 0.122 * w], [1.3, 0.2 * w, 0.134 * w, -0.008],
		[1.42, 0.2 * w, 0.122 * w, -0.004, 0.0, 2.6], [1.44, 0.001, 0.001]])
	for side in [-1.0, 1.0]:   # schouderbanden
		_loft(t, "gear", [[1.4, 0.001, 0.001], [1.4, 0.04, 0.115 * w], [1.49, 0.035, 0.1 * w], [1.49, 0.001, 0.001]],
			Transform3D(Basis(), Vector3(side * 0.11 * w, 0, 0)))
	for i in 3:   # magazijntassen
		var x := (i - 1) * 0.07 * w
		var tilt := Basis(Vector3.RIGHT, -0.06)
		_rbox(t, "gear_dark", Transform3D(tilt, Vector3(x, 1.14, -0.138 * w)), Vector3(0.062, 0.12, 0.04))
		_rbox(t, "gear", Transform3D(tilt, Vector3(x, 1.205, -0.15 * w)), Vector3(0.066, 0.025, 0.045))
	_rbox(t, "gear_dark", Transform3D(Basis(), Vector3(0.12 * w, 1.33, -0.13 * w)), Vector3(0.05, 0.09, 0.035))   # radio
	_rbox(t, "dark", Transform3D(Basis(), Vector3(0.13 * w, 1.42, -0.128 * w)), Vector3(0.008, 0.08, 0.008))   # antenne
	_rbox(t, "gear_dark", Transform3D(Basis(), Vector3(0, 1.22, 0.14 * w)), Vector3(0.22 * w, 0.24, 0.06))   # rugpakje


func _plate_carrier(t: Node3D, w: float) -> void:
	_loft(t, "plate", [[1.04, 0.001, 0.001], [1.04, 0.19 * w, 0.13 * w, 0.0, 0.0, 3.2], [1.34, 0.205 * w, 0.142 * w, -0.008, 0.0, 3.2],
		[1.44, 0.2 * w, 0.128 * w, -0.004, 0.0, 3.0], [1.45, 0.001, 0.001]])
	for side in [-1.0, 1.0]:
		_loft(t, "plate", [[1.42, 0.001, 0.001], [1.42, 0.045, 0.12 * w], [1.5, 0.04, 0.105 * w], [1.5, 0.001, 0.001]],
			Transform3D(Basis(), Vector3(side * 0.1 * w, 0, 0)))
		_ellipsoid(t, "plate", Transform3D(Basis(Vector3.BACK, side * 0.5), Vector3(side * (0.2 * w + 0.02), 1.45, 0)), Vector3(0.07, 0.035, 0.08))
	_loft(t, "plate", [[1.5, 0.001, 0.001], [1.5, 0.085, 0.082], [1.55, 0.08, 0.078, 0.006], [1.55, 0.001, 0.001]])
	_rbox(t, "plate_dark", Transform3D(Basis(), Vector3(0, 1.0, -0.12 * w)), Vector3(0.22 * w, 0.1, 0.03))
	for i in 3:
		_rbox(t, "plate_dark", Transform3D(Basis(), Vector3((i - 1) * 0.075 * w, 1.15, -0.152 * w)), Vector3(0.065, 0.11, 0.035))
	_rbox(t, "patch", Transform3D(Basis(), Vector3(0, 1.36, -0.155 * w)), Vector3(0.1, 0.045, 0.006))


# ------------------------------------------------------------------ armen

func _build_arms(w: float) -> void:
	var gloves := int(data.gloves)
	var palm := "skin"
	if gloves == 1 or gloves == 3:
		palm = "glove_black"
	elif gloves == 2:
		palm = "glove_brown"
	var fingers := "skin" if gloves == 0 or gloves == 3 else palm
	for side in [-1.0, 1.0]:
		var arm: Node3D = _arm_l if side < 0 else _arm_r
		var elbow: Node3D = _elbow_l if side < 0 else _elbow_r
		_loft(arm, "shirt", [
			[0.075, 0.001, 0.001], [0.06, 0.045 * w, 0.05 * w], [0.03, 0.064 * w, 0.064 * w], [-0.05, 0.062 * w, 0.06 * w],
			[-0.2, 0.054 * w, 0.054 * w], [-0.3, 0.048 * w, 0.05 * w], [-0.31, 0.001, 0.001]])
		if side < 0:   # embleem op de linkermouw
			_ellipsoid(arm, "patch", Transform3D(Basis(), Vector3(-0.058 * w, -0.08, 0)), Vector3(0.008, 0.035, 0.03))
		# Onderarm met opgerolde mouw en blote pols
		_loft(elbow, "shirt", [
			[0.03, 0.001, 0.001], [0.02, 0.047 * w, 0.049 * w], [-0.08, 0.05 * w, 0.052 * w], [-0.16, 0.046 * w, 0.048 * w],
			[-0.165, 0.001, 0.001]])
		_band(elbow, "shirt_dark", -0.14, -0.175, 0.05 * w, 0.052 * w)
		_loft(elbow, "skin", [[-0.15, 0.001, 0.001], [-0.15, 0.04, 0.042], [-0.24, 0.033, 0.03], [-0.245, 0.001, 0.001]])
		# Hand: palm, vingers als één geheel en losse duim
		_loft(elbow, palm, [[-0.225, 0.001, 0.001], [-0.23, 0.036, 0.026], [-0.28, 0.044, 0.021], [-0.3, 0.042, 0.018],
			[-0.3, 0.001, 0.001]])
		_loft(elbow, fingers, [[-0.3, 0.001, 0.001], [-0.3, 0.04, 0.016], [-0.345, 0.036, 0.014, 0.004],
			[-0.36, 0.02, 0.01, 0.006], [-0.365, 0.001, 0.001]])
		var thumb := Basis(Vector3.BACK, side * -0.5) * Basis(Vector3.RIGHT, 0.35)
		_loft(elbow, fingers, [[0.0, 0.001, 0.001], [-0.005, 0.013, 0.013], [-0.05, 0.011, 0.011], [-0.06, 0.001, 0.001]],
			Transform3D(thumb, Vector3(side * -0.03, -0.25, -0.012)))


# ------------------------------------------------------------------ hoofd

func _build_head() -> void:
	var hd := _head
	# Schedel met kaak, jukbeenderen en voorhoofd (y = hoogte boven de hals).
	_loft(hd, "skin", [
		[-0.005, 0.001, 0.001], [0.0, 0.045, 0.05, 0.005], [0.02, 0.058, 0.07, -0.008], [0.035, 0.07, 0.082, -0.012],
		[0.065, 0.082, 0.092, -0.006], [0.1, 0.09, 0.1, -0.002], [0.14, 0.092, 0.104, 0.004], [0.175, 0.087, 0.1, 0.008],
		[0.205, 0.074, 0.088, 0.01], [0.225, 0.052, 0.064, 0.01], [0.235, 0.001, 0.001, 0.01]])
	_ellipsoid(hd, "skin", Transform3D(Basis(), Vector3(0, 0.035, -0.078)), Vector3(0.03, 0.022, 0.018))   # kin
	_loft(hd, "skin", [[0.13, 0.001, 0.001, -0.095], [0.125, 0.008, 0.01, -0.097], [0.09, 0.013, 0.016, -0.106],
		[0.08, 0.016, 0.012, -0.104], [0.075, 0.001, 0.001, -0.1]])   # neus
	for side in [-1.0, 1.0]:
		_ellipsoid(hd, "skin", Transform3D(Basis(Vector3.UP, side * 0.3), Vector3(side * 0.09, 0.11, 0.008)), Vector3(0.012, 0.028, 0.02))
		_ellipsoid(hd, "eye_white", Transform3D(Basis(), Vector3(side * 0.033, 0.122, -0.084)), Vector3(0.013, 0.008, 0.008))
		_ellipsoid(hd, "iris", Transform3D(Basis(), Vector3(side * 0.033, 0.122, -0.0915)), Vector3(0.0055, 0.0055, 0.003))
		_ellipsoid(hd, "hair", Transform3D(Basis(Vector3.BACK, side * -0.12), Vector3(side * 0.035, 0.142, -0.094)), Vector3(0.02, 0.005, 0.007))
	_ellipsoid(hd, "lips", Transform3D(Basis(), Vector3(0, 0.06, -0.09)), Vector3(0.022, 0.006, 0.008))
	_build_hair(hd)
	_build_face_hair(hd)
	_build_headgear(hd)
	_build_eyewear(hd)


## Haarkap: schedelvorm, iets groter en achterover gekanteld (voorhoofd vrij).
func _hair_cap(hd: Node3D, mat: String, extra: float) -> void:
	_loft(hd, mat, [
		[0.11, 0.001, 0.001, 0.01], [0.11, 0.09 + extra, 0.1 + extra, 0.008], [0.14, 0.093 + extra, 0.105 + extra, 0.006],
		[0.18, 0.089 + extra, 0.101 + extra, 0.01], [0.21, 0.075 + extra, 0.088 + extra, 0.012],
		[0.232, 0.05 + extra, 0.062 + extra, 0.012], [0.243 + extra, 0.001, 0.001, 0.012]],
		Transform3D(Basis(Vector3.RIGHT, 0.3), Vector3(0, 0.012, -0.045)))


func _build_hair(hd: Node3D) -> void:
	var hat := int(data.headgear) != 0
	match int(data.hair):
		1: # kort
			_hair_cap(hd, "hair", 0.006)
		2: # stekels
			_hair_cap(hd, "hair", 0.005)
			if not hat:
				for i in 9:
					var a := float(i) / 9.0 * TAU
					var r := 0.045 if i % 2 == 0 else 0.02
					var axis := Vector3(sin(a), 0, -cos(a)).normalized()
					_loft(hd, "hair", [[0.0, 0.016, 0.016], [0.045, 0.001, 0.001]],
						Transform3D(Basis(axis, 0.35 * r / 0.045), Vector3(cos(a) * r, 0.215, sin(a) * r + 0.01)))
		3: # hanenkam: zijkanten kortgeschoren, kam in het midden
			_hair_cap(hd, "hair_buzz", 0.002)
			if not hat:
				for i in 7:
					var y := 0.2 + sin(float(i) / 6.0 * PI) * 0.03
					_loft(hd, "hair", [[0.0, 0.012, 0.022], [0.06, 0.001, 0.001, 0.012]],
						Transform3D(Basis(Vector3.RIGHT, 0.4 - i * 0.12), Vector3(0, y, -0.08 + i * 0.03)))
		4: # lang, tot op de schouders
			_hair_cap(hd, "hair", 0.008)
			_loft(hd, "hair", [[0.16, 0.001, 0.001, 0.06], [0.15, 0.092, 0.05, 0.06], [0.05, 0.095, 0.05, 0.065],
				[-0.06, 0.085, 0.04, 0.075], [-0.08, 0.001, 0.001, 0.075]])
		5: # millimeter
			_hair_cap(hd, "hair_buzz", 0.002)


func _build_face_hair(hd: Node3D) -> void:
	match int(data.face):
		1: # snor
			_loft(hd, "hair", [[0.0, 0.001, 0.001], [0.0, 0.03, 0.008], [-0.012, 0.028, 0.007], [-0.012, 0.001, 0.001]],
				Transform3D(Basis(), Vector3(0, 0.077, -0.094)))
		2: # stoppels: dun laagje over kaak en kin
			_loft(hd, "stubble", [[0.015, 0.001, 0.001, -0.008], [0.015, 0.06, 0.072, -0.01], [0.035, 0.072, 0.084, -0.013],
				[0.065, 0.084, 0.094, -0.007], [0.085, 0.088, 0.098, -0.004], [0.085, 0.001, 0.001]])
		3: # volle baard met snor
			_loft(hd, "hair", [[0.0, 0.001, 0.001, -0.015], [0.0, 0.05, 0.062, -0.015], [0.03, 0.072, 0.083, -0.016],
				[0.065, 0.085, 0.095, -0.008], [0.09, 0.09, 0.1, -0.003], [0.09, 0.001, 0.001]])
			_loft(hd, "hair", [[0.0, 0.001, 0.001], [0.0, 0.032, 0.009], [-0.014, 0.03, 0.008], [-0.014, 0.001, 0.001]],
				Transform3D(Basis(), Vector3(0, 0.078, -0.095)))


func _build_headgear(hd: Node3D) -> void:
	match int(data.headgear):
		1, 5: # gevechtshelm (5 = met camonet) met band en kinriem
			var mat := "helmet_net" if int(data.headgear) == 5 else "helmet"
			var tilt := Basis(Vector3.RIGHT, -0.12)
			_loft(hd, mat, [
				[0.1, 0.001, 0.001, 0.008], [0.1, 0.112, 0.124, 0.008], [0.115, 0.118, 0.13, 0.006], [0.13, 0.112, 0.124, 0.006],
				[0.19, 0.11, 0.122, 0.008], [0.24, 0.088, 0.1, 0.01], [0.27, 0.05, 0.06, 0.01], [0.282, 0.001, 0.001, 0.01]],
				Transform3D(tilt, Vector3(0, 0.055, 0.014)))
			for side in [-1.0, 1.0]:
				_loft(hd, "dark", [[0.0, 0.004, 0.006], [-0.1, 0.004, 0.006]],
					Transform3D(Basis(Vector3.BACK, side * -0.3), Vector3(side * 0.088, 0.135, 0.0)))
			_ellipsoid(hd, "dark", Transform3D(Basis(), Vector3(0, 0.035, -0.07)), Vector3(0.03, 0.006, 0.02))
			if int(data.headgear) == 5:   # takjes en lapjes in het net
				for i in 6:
					var a := float(i) / 6.0 * TAU + 0.4
					var p := Vector3(cos(a) * 0.09, 0.26 + (i % 2) * 0.03, sin(a) * 0.09 + 0.02)
					_ellipsoid(hd, "net_scrap", Transform3D(Basis(Vector3(sin(a), 0, -cos(a)), 0.6), p), Vector3(0.025, 0.006, 0.02), 4)
		2: # pet met klep
			_loft(hd, "shirt", [[0.13, 0.001, 0.001, 0.01], [0.13, 0.098, 0.11, 0.008], [0.2, 0.096, 0.108, 0.006],
				[0.235, 0.08, 0.092, 0.006], [0.25, 0.001, 0.001, 0.006]], Transform3D(Basis(Vector3.RIGHT, -0.08), Vector3(0, 0.0, 0.01)))
			_loft(hd, "shirt_dark", [[0.0, 0.001, 0.001], [0.0, 0.075, 0.07, -0.02, 0.0, 2.4], [0.008, 0.075, 0.07, -0.02, 0.0, 2.4],
				[0.008, 0.001, 0.001]], Transform3D(Basis(Vector3.RIGHT, 0.12), Vector3(0, 0.168, -0.098)))
		3: # baret met insigne
			_loft(hd, "beret", [[0.0, 0.001, 0.001], [0.0, 0.098, 0.108], [0.02, 0.105, 0.115], [0.055, 0.11, 0.12, 0.0, 0.025],
				[0.075, 0.06, 0.07, 0.0, 0.03], [0.08, 0.001, 0.001, 0.0, 0.03]],
				Transform3D(Basis(Vector3.BACK, 0.18) * Basis(Vector3.RIGHT, -0.1), Vector3(0, 0.155, 0.01)))
			_ellipsoid(hd, "metal", Transform3D(Basis(), Vector3(-0.055, 0.19, -0.088)), Vector3(0.016, 0.02, 0.006))
		4: # muts met omgeslagen rand
			_loft(hd, "beanie", [[0.1, 0.001, 0.001, 0.01], [0.1, 0.1, 0.112, 0.008], [0.145, 0.1, 0.112, 0.008],
				[0.15, 0.096, 0.108, 0.008], [0.2, 0.093, 0.105, 0.01], [0.25, 0.07, 0.08, 0.012], [0.275, 0.001, 0.001, 0.012]],
				Transform3D(Basis(Vector3.RIGHT, -0.15), Vector3(0, 0.0, 0.02)))


func _build_eyewear(hd: Node3D) -> void:
	match int(data.eyewear):
		1: # zonnebril
			for side in [-1.0, 1.0]:
				_ellipsoid(hd, "lens", Transform3D(Basis(), Vector3(side * 0.034, 0.12, -0.1)), Vector3(0.026, 0.018, 0.006))
				_loft(hd, "dark", [[0.0, 0.002, 0.003], [-0.09, 0.002, 0.003]],
					Transform3D(Basis(Vector3.RIGHT, -PI / 2.0), Vector3(side * 0.086, 0.125, -0.07)))
			_ellipsoid(hd, "dark", Transform3D(Basis(), Vector3(0, 0.128, -0.104)), Vector3(0.012, 0.003, 0.004))
		2: # stofbril met band
			for side in [-1.0, 1.0]:
				_loft(hd, "goggle_frame", [[0.0, 0.001, 0.001], [0.0, 0.028, 0.022], [0.02, 0.026, 0.02], [0.02, 0.001, 0.001]],
					Transform3D(Basis(Vector3.RIGHT, PI / 2.0), Vector3(side * 0.034, 0.122, -0.088)))
				_ellipsoid(hd, "goggle_lens", Transform3D(Basis(), Vector3(side * 0.034, 0.122, -0.108)), Vector3(0.024, 0.018, 0.004))
			_band(hd, "dark", 0.134, 0.112, 0.098, 0.108, Transform3D(Basis(), Vector3(0, 0, 0.003)))


# ================================================================ materialen

## naam -> [kleur, patroon (0 effen, 1 camo, 2 digitaal, 3 camonet, -1 glanzend), ruwheid]
func _define_materials() -> void:
	var skin := CharacterData.color_of(data, "skin")
	var hair := CharacterData.color_of(data, "hair_color")
	var shirt := CharacterData.color_of(data, "shirt")
	var pants := CharacterData.color_of(data, "pants")
	var pattern := int(data.pattern)
	var gear := shirt.darkened(0.25).lerp(Color(0.3, 0.3, 0.22), 0.3)
	_mat_defs = {
		"skin": [skin, 0, 0.55],
		"lips": [skin.darkened(0.25).lerp(Color(0.6, 0.3, 0.3), 0.3), 0, 0.5],
		"eye_white": [Color(0.93, 0.92, 0.9), 0, 0.3],
		"iris": [Color(0.12, 0.08, 0.05), 0, 0.2],
		"hair": [hair, 0, 0.75],
		"hair_buzz": [skin.lerp(hair, 0.65), 0, 0.85],
		"stubble": [skin.lerp(hair, 0.4), 0, 0.85],
		"shirt": [shirt, pattern, 0.9],
		"shirt_dark": [shirt.darkened(0.18), pattern, 0.9],
		"pants": [pants, pattern, 0.9],
		"pants_dark": [pants.darkened(0.15), pattern, 0.9],
		"gear": [gear, 0, 0.85],
		"gear_dark": [gear.darkened(0.15), 0, 0.85],
		"plate": [Color(0.24, 0.25, 0.24), 0, 0.8],
		"plate_dark": [Color(0.19, 0.2, 0.19), 0, 0.8],
		"helmet": [shirt.darkened(0.15), pattern, 0.8],
		"helmet_net": [shirt.darkened(0.1), 3, 0.95],
		"net_scrap": [shirt.lerp(Color(0.45, 0.4, 0.25), 0.4), 0, 0.95],
		"boots": [Color(0.16, 0.12, 0.09), 0, 0.6],
		"sole": [Color(0.06, 0.06, 0.06), 0, 0.9],
		"belt": [Color(0.14, 0.13, 0.11), 0, 0.7],
		"dark": [Color(0.08, 0.08, 0.08), 0, 0.7],
		"metal": [Color(0.7, 0.62, 0.4), -1, 0.35],
		"patch": [Color(0.55, 0.45, 0.2), 0, 0.8],
		"lens": [Color(0.03, 0.03, 0.04), -1, 0.08],
		"goggle_frame": [Color(0.12, 0.12, 0.1), 0, 0.6],
		"goggle_lens": [Color(0.75, 0.55, 0.2), -1, 0.1],
		"beret": [Color(0.42, 0.07, 0.09), 0, 0.95],
		"beanie": [Color(0.14, 0.14, 0.15), 0, 0.95],
		"glove_black": [Color(0.07, 0.07, 0.07), 0, 0.6],
		"glove_brown": [Color(0.32, 0.22, 0.13), 0, 0.6],
	}


func _material(key: String) -> StandardMaterial3D:
	var def: Array = _mat_defs.get(key, [Color.MAGENTA, 0, 0.8])
	var color: Color = def[0]
	var pattern: int = def[1]
	var cache_key := "%s|%d|%.2f" % [color.to_html(), pattern, def[2]]
	if _mat_cache.has(cache_key):
		return _mat_cache[cache_key]
	var mat := StandardMaterial3D.new()
	mat.roughness = def[2]
	if pattern > 0:
		mat.albedo_texture = _pattern_texture(color, pattern)
		mat.uv1_triplanar = true
		mat.uv1_scale = Vector3.ONE * [0.0, 3.0, 5.0, 6.0][pattern]
		if pattern == 2:
			mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST_WITH_MIPMAPS
	else:
		mat.albedo_color = color
	if pattern == -1:
		mat.metallic = 0.6
	_mat_cache[cache_key] = mat
	return mat


## Camo in vier tinten van de gekozen kleur, naadloos herhalend.
## Patroon 3 = camo met een donker net eroverheen (voor de helm).
static func _pattern_texture(base: Color, pattern: int) -> Texture2D:
	var key := "%s|%d" % [base.to_html(), pattern]
	if _tex_cache.has(key):
		return _tex_cache[key]
	var size := 32 if pattern == 2 else 128
	var n1 := FastNoiseLite.new()
	n1.seed = 11
	n1.frequency = 0.12 if pattern == 2 else 0.035
	n1.fractal_octaves = 2
	var n2 := FastNoiseLite.new()
	n2.seed = 23
	n2.frequency = 0.15 if pattern == 2 else 0.05
	n2.fractal_octaves = 2
	var a := n1.get_seamless_image(size, size)
	var b := n2.get_seamless_image(size, size)
	var tones := [base, base.darkened(0.3), base.lightened(0.18).lerp(Color(0.55, 0.5, 0.38), 0.25), base.darkened(0.55)]
	var img := Image.create(size, size, false, Image.FORMAT_RGB8)
	for y in size:
		for x in size:
			var va := a.get_pixel(x, y).r
			var vb := b.get_pixel(x, y).r
			var c: Color = tones[0]
			if va > 0.58:
				c = tones[1]
			if vb > 0.62:
				c = tones[2]
			if va < 0.36 and vb < 0.45:
				c = tones[3]
			if pattern == 3 and ((x + y) % 16 < 2 or (x - y + 128) % 16 < 2):
				c = base.darkened(0.7)   # touwtjes van het net
			img.set_pixel(x, y, c)
	img.generate_mipmaps()
	var tex := ImageTexture.create_from_image(img)
	_tex_cache[key] = tex
	return tex


# ================================================================ geometrie

func _quality_segments() -> int:
	# Via de boom zelf: apply() mag ook voordat dit model in de scene hangt.
	var tree := Engine.get_main_loop() as SceneTree
	var config := tree.root.get_node_or_null("GameConfig") if tree else null
	if config == null:
		return 14
	var q: String = str(config.settings.get("video", {}).get("quality", "medium"))
	return QUALITY_SEGMENTS.get(q, 14)


func _pivot(parent: Node3D, pos: Vector3) -> Node3D:
	var n := Node3D.new()
	n.position = pos
	parent.add_child(n)
	return n


func _tool(pivot: Node3D, mat: String) -> SurfaceTool:
	if not _surfaces.has(pivot):
		_surfaces[pivot] = {}
	var per: Dictionary = _surfaces[pivot]
	if not per.has(mat):
		var st := SurfaceTool.new()
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
		per[mat] = st
	return per[mat]


## Loft: secties [y, rx, rz, cz=0, cx=0, n=2], van onder naar boven of omgekeerd.
## rx/rz = halve breedte/diepte, cz/cx = verschuiving (cz < 0 = naar voren),
## n = vorm (2 = ellips, hoger = hoekiger). Begin en eind met een piepkleine
## straal (0.001) om de vorm dicht te maken.
func _loft(pivot: Node3D, mat: String, sections: Array, xf := Transform3D.IDENTITY) -> void:
	var seg := segments
	var rings := sections.size()
	var grid := []
	for i in rings:
		var s: Array = sections[i]
		var rx: float = s[1]
		var rz: float = s[2]
		var cz: float = s[3] if s.size() > 3 else 0.0
		var cx: float = s[4] if s.size() > 4 else 0.0
		var e: float = 2.0 / (s[5] if s.size() > 5 else 2.0)
		var ring := PackedVector3Array()
		ring.resize(seg)
		for j in seg:
			var ang := TAU * j / seg
			var sa := sin(ang)
			var ca := cos(ang)
			ring[j] = Vector3(cx + signf(sa) * pow(absf(sa), e) * rx, s[0], cz - signf(ca) * pow(absf(ca), e) * rz)
		grid.append(ring)
	var down := float(sections[-1][0]) < float(sections[0][0])
	var normals := []
	for i in rings:
		var nr := PackedVector3Array()
		nr.resize(seg)
		var i0 := maxi(i - 1, 0)
		var i1 := mini(i + 1, rings - 1)
		for j in seg:
			var around: Vector3 = grid[i][(j + 1) % seg] - grid[i][(j - 1 + seg) % seg]
			var along: Vector3 = grid[i1][j] - grid[i0][j]
			var nn := along.cross(around)
			if around.length_squared() < 1e-9 or nn.length_squared() < 1e-14:
				# Punt of plat stuk: normaal recht weg van de vorm.
				var top := (i == rings - 1) != down
				nn = Vector3(0, 1 if top else -1, 0)
			elif down:
				nn = -nn
			nr[j] = nn.normalized()
		normals.append(nr)
	var st := _tool(pivot, mat)
	var nbasis := xf.basis.inverse().transposed()
	for i in rings - 1:
		for j in seg:
			var j1 := (j + 1) % seg
			var p := [grid[i][j], grid[i][j1], grid[i + 1][j1], grid[i + 1][j]]
			var n := [normals[i][j], normals[i][j1], normals[i + 1][j1], normals[i + 1][j]]
			var order := [0, 2, 3, 0, 1, 2] if not down else [0, 3, 2, 0, 2, 1]
			for k in order:
				st.set_normal((nbasis * (n[k] as Vector3)).normalized())
				st.add_vertex(xf * (p[k] as Vector3))


## Dunne ring om een ledemaat (riem, bandje, veters, mouwrand).
func _band(pivot: Node3D, mat: String, y_top: float, y_bottom: float, rx: float, rz: float,
		xf := Transform3D.IDENTITY) -> void:
	_loft(pivot, mat, [[y_bottom, 0.001, 0.001], [y_bottom, rx, rz], [y_top, rx, rz], [y_top, 0.001, 0.001]], xf)


## Ellipsoïde (bol, ei, schijfje) met halve assen r.
func _ellipsoid(pivot: Node3D, mat: String, xf: Transform3D, r: Vector3, rings := 7) -> void:
	var secs := []
	for k in rings + 1:
		var t := PI * k / rings
		var f := maxf(sin(t), 0.001)
		secs.append([-cos(t) * r.y, r.x * f, r.z * f])
	_loft(pivot, mat, secs, xf)


## Afgerond blokje (zakken, gespen, tasjes).
func _rbox(pivot: Node3D, mat: String, xf: Transform3D, size: Vector3) -> void:
	var hx := size.x / 2.0
	var hy := size.y / 2.0
	var hz := size.z / 2.0
	var e := minf(minf(hx, hz), hy) * 0.35
	_loft(pivot, mat, [
		[-hy, 0.001, 0.001], [-hy, hx - e, hz - e, 0, 0, 5.0], [-hy + e, hx, hz, 0, 0, 5.0],
		[hy - e, hx, hz, 0, 0, 5.0], [hy, hx - e, hz - e, 0, 0, 5.0], [hy, 0.001, 0.001]], xf)


## Alles per bewegend onderdeel samenvoegen tot één MeshInstance.
func _commit_all() -> void:
	for pivot in _surfaces:
		var mesh := ArrayMesh.new()
		var per: Dictionary = _surfaces[pivot]
		for mat in per:
			(per[mat] as SurfaceTool).commit(mesh)
			mesh.surface_set_material(mesh.get_surface_count() - 1, _material(mat))
		var mi := MeshInstance3D.new()
		mi.mesh = mesh
		mi.layers = model_layers
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if cast_shadows \
			else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		(pivot as Node3D).add_child(mi)
	_surfaces.clear()


## Band om beide bovenarmen, zodat je ziet bij wie iemand hoort.
func set_armband(color: Color) -> void:
	for arm: Node3D in [_arm_l, _arm_r]:
		var band: MeshInstance3D = arm.get_node_or_null("Armband")
		if band == null:
			band = MeshInstance3D.new()
			band.name = "Armband"
			var c := CylinderMesh.new()
			c.top_radius = 0.075
			c.bottom_radius = 0.073
			c.height = 0.06
			c.radial_segments = 12
			c.rings = 0
			c.material = StandardMaterial3D.new()
			band.mesh = c
			band.position.y = -0.13
			arm.add_child(band)
		(band.mesh.surface_get_material(0) as StandardMaterial3D).albedo_color = color
