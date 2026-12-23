extends Node3D
## Wapenmodel, opgebouwd uit losse onderdelen (geen modelbestanden nodig).
## first_person = true: hangt aan de camera, met terugslag, richten,
## herlaad-animatie en mondingsvuur. false: kleiner, in handen van een
## andere speler (derde persoon), alleen mondingsvuur.

const HIP_POS := Vector3(0.17, -0.17, -0.62)
const AIM_POS := Vector3(0.0, -0.07, -0.5)

var weapon := "rifle"
var first_person := true
var _muzzle: Node3D
var _flash: Node3D
var _light: OmniLight3D
var _model: Node3D
var _kick := 0.0
var _aim := 0.0
var _aim_target := 0.0
var _hide_for_scope := false
var _reload_t := 0.0
var _reload_len := 0.0
var _sway_t := 0.0
var _flash_t := 0.0
var _sight_y := 0.07       # hoogte van het vizier boven de loop

var _mats := {}


func _mat(key: String) -> StandardMaterial3D:
	if _mats.has(key):
		return _mats[key]
	var m := StandardMaterial3D.new()
	match key:
		"steel":
			m.albedo_color = Color(0.24, 0.245, 0.25)
			m.metallic = 0.45
			m.roughness = 0.42
		"dark":
			m.albedo_color = Color(0.11, 0.112, 0.115)
			m.metallic = 0.3
			m.roughness = 0.55
		"polymer":
			m.albedo_color = Color(0.2, 0.195, 0.18)
			m.roughness = 0.8
		"tan":
			m.albedo_color = Color(0.45, 0.38, 0.27)
			m.roughness = 0.75
		"wood":
			m.albedo_color = Color(0.32, 0.2, 0.11)
			m.roughness = 0.6
		"glass":
			m.albedo_color = Color(0.25, 0.45, 0.6, 0.12)
			m.metallic = 0.9
			m.roughness = 0.05
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		"red":
			m.albedo_color = Color(1, 0.15, 0.1)
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		"flash":
			m.albedo_color = Color(1.0, 0.62, 0.22, 0.9)
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
			m.cull_mode = BaseMaterial3D.CULL_DISABLED
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_mats[key] = m
	return m


func build(id: String, fp: bool) -> void:
	weapon = id
	first_person = fp
	_model = Node3D.new()
	add_child(_model)
	_muzzle = Node3D.new()
	match id:
		"smg":
			_build_smg()
		"sniper":
			_build_sniper()
		"pistol":
			_build_pistol()
		"shotgun":
			_build_shotgun()
		"rocket":
			_build_rocket()
		_:
			_build_rifle()
	_model.add_child(_muzzle)
	_build_flash()
	if fp:
		position = HIP_POS
		for mi in _model.find_children("*", "MeshInstance3D", true, false):
			(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	else:
		scale = Vector3.ONE * 0.95


# ---------------------------------------------------------------- onderdelen

func _box(size: Vector3, pos: Vector3, mat: String, rot := Vector3.ZERO) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var b := BoxMesh.new()
	b.size = size
	b.material = _mat(mat)
	mi.mesh = b
	mi.position = pos
	mi.rotation = rot
	_model.add_child(mi)
	return mi


## Cilinder langs de loop (z-as).
func _tube(r: float, length: float, z_center: float, y: float, mat: String, sides := 12, r2 := -1.0) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var c := CylinderMesh.new()
	c.top_radius = r
	c.bottom_radius = r if r2 < 0.0 else r2
	c.height = length
	c.radial_segments = sides
	c.rings = 1
	c.material = _mat(mat)
	mi.mesh = c
	mi.rotation.x = PI / 2
	mi.position = Vector3(0, y, z_center)
	_model.add_child(mi)
	return mi


func _rails(y: float, z0: float, z1: float) -> void:
	var n := int((z1 - z0) / 0.012)
	_box(Vector3(0.022, 0.006, z1 - z0), Vector3(0, y, (z0 + z1) * 0.5), "dark")
	for i in range(0, n, 2):
		_box(Vector3(0.026, 0.006, 0.006), Vector3(0, y + 0.005, z0 + i * 0.012), "dark")


func _build_rifle() -> void:
	# bovenste body met rail
	_box(Vector3(0.05, 0.055, 0.28), Vector3(0, 0, 0), "steel")
	_rails(0.032, -0.12, 0.12)
	# onderste body + magazijnschacht
	_box(Vector3(0.046, 0.045, 0.2), Vector3(0, -0.045, 0.02), "polymer")
	# gebogen magazijn in drie stukken
	for i in 3:
		_box(Vector3(0.03, 0.07, 0.055), Vector3(0, -0.1 - i * 0.06, 0.0 + i * 0.018), "polymer", Vector3(-0.28 * i, 0, 0))
	# handgreep
	_box(Vector3(0.036, 0.11, 0.045), Vector3(0, -0.095, 0.11), "polymer", Vector3(0.3, 0, 0))
	_box(Vector3(0.004, 0.035, 0.04), Vector3(0, -0.06, 0.07), "dark")   # trekkerbeugel
	# handkap met gleuven
	_tube(0.028, 0.24, -0.26, 0.0, "polymer", 8)
	for i in 5:
		_box(Vector3(0.06, 0.008, 0.025), Vector3(0, 0.0, -0.17 - i * 0.045), "dark")
	# loop, gasblok, flitsdemper
	_tube(0.009, 0.24, -0.48, 0.005, "steel")
	_box(Vector3(0.025, 0.04, 0.025), Vector3(0, 0.012, -0.42), "dark")
	_tube(0.014, 0.06, -0.62, 0.005, "dark", 6)
	# kolf (verstelbaar)
	_tube(0.014, 0.14, 0.2, -0.005, "dark")
	_box(Vector3(0.042, 0.07, 0.13), Vector3(0, -0.015, 0.3), "polymer")
	_box(Vector3(0.044, 0.1, 0.02), Vector3(0, -0.025, 0.37), "dark")
	# reflexvizier
	_box(Vector3(0.036, 0.012, 0.06), Vector3(0, 0.045, -0.02), "dark")
	# open frame (geen dichte buis), zodat je er bij het richten doorheen kijkt
	_box(Vector3(0.004, 0.036, 0.05), Vector3(-0.017, 0.07, -0.02), "dark")
	_box(Vector3(0.004, 0.036, 0.05), Vector3(0.017, 0.07, -0.02), "dark")
	_box(Vector3(0.038, 0.004, 0.05), Vector3(0, 0.088, -0.02), "dark")
	_tube(0.015, 0.002, -0.044, 0.07, "glass", 12)
	_tube(0.0018, 0.001, -0.03, 0.07, "red", 6)
	_muzzle.position = Vector3(0, 0.005, -0.66)


func _build_smg() -> void:
	_box(Vector3(0.05, 0.07, 0.24), Vector3(0, 0, 0), "polymer")
	_box(Vector3(0.052, 0.02, 0.2), Vector3(0, 0.04, -0.01), "steel")
	_rails(0.052, -0.08, 0.08)
	# rechte magazijn
	_box(Vector3(0.028, 0.18, 0.04), Vector3(0, -0.13, -0.02), "dark", Vector3(0.08, 0, 0))
	_box(Vector3(0.036, 0.11, 0.045), Vector3(0, -0.09, 0.09), "polymer", Vector3(0.25, 0, 0))
	# korte loop met demper
	_tube(0.01, 0.08, -0.16, 0.01, "steel")
	_tube(0.022, 0.18, -0.29, 0.01, "dark", 14)
	# inklapkolf: draadframe
	_box(Vector3(0.008, 0.008, 0.2), Vector3(0.018, 0.01, 0.2), "steel")
	_box(Vector3(0.008, 0.008, 0.2), Vector3(-0.018, 0.01, 0.2), "steel")
	_box(Vector3(0.044, 0.07, 0.012), Vector3(0, -0.015, 0.3), "dark")
	# vizier: open richtmiddelen
	# korrel voor, achtervizier met keep: toppen op ooghoogte 0.08
	_box(Vector3(0.005, 0.02, 0.008), Vector3(0, 0.07, -0.1), "dark")
	_box(Vector3(0.024, 0.008, 0.008), Vector3(0, 0.064, 0.08), "dark")
	_box(Vector3(0.006, 0.016, 0.008), Vector3(-0.011, 0.072, 0.08), "dark")
	_box(Vector3(0.006, 0.016, 0.008), Vector3(0.011, 0.072, 0.08), "dark")
	_sight_y = 0.08
	_muzzle.position = Vector3(0, 0.01, -0.39)


func _build_sniper() -> void:
	# houten/tan stock in één lijn met de loop
	_box(Vector3(0.05, 0.06, 0.3), Vector3(0, -0.01, 0.0), "tan")
	_box(Vector3(0.046, 0.09, 0.2), Vector3(0, -0.035, 0.3), "tan")
	_box(Vector3(0.048, 0.12, 0.02), Vector3(0, -0.03, 0.41), "dark")
	_box(Vector3(0.034, 0.1, 0.04), Vector3(0, -0.08, 0.13), "tan", Vector3(0.35, 0, 0))
	_box(Vector3(0.032, 0.04, 0.07), Vector3(0, -0.055, 0.0), "dark")   # magazijn
	# kamer + grendel
	_tube(0.02, 0.18, 0.02, 0.035, "steel")
	_box(Vector3(0.06, 0.008, 0.008), Vector3(0.04, 0.035, 0.07), "steel")
	_tube(0.009, 0.012, 0.07, 0.035, "steel", 8).position.x = 0.075
	# lange loop + mondingsrem
	_tube(0.011, 0.6, -0.42, 0.035, "steel", 14, 0.014)
	_box(Vector3(0.04, 0.022, 0.05), Vector3(0, 0.035, -0.74), "dark")
	# richtkijker
	_tube(0.022, 0.26, 0.0, 0.1, "dark", 16)
	_tube(0.03, 0.06, -0.15, 0.1, "dark", 16, 0.022)
	_tube(0.028, 0.004, -0.18, 0.1, "glass", 16)
	_tube(0.026, 0.05, 0.14, 0.1, "dark", 16, 0.022)
	_box(Vector3(0.015, 0.03, 0.015), Vector3(0, 0.07, -0.05), "dark")
	_box(Vector3(0.015, 0.03, 0.015), Vector3(0, 0.07, 0.06), "dark")
	_tube(0.009, 0.02, 0.0, 0.13, "steel", 10).rotation = Vector3.ZERO   # draaiknop
	# bipod ingeklapt
	_box(Vector3(0.008, 0.008, 0.16), Vector3(0.015, 0.0, -0.3), "dark")
	_box(Vector3(0.008, 0.008, 0.16), Vector3(-0.015, 0.0, -0.3), "dark")
	_sight_y = 0.1
	_muzzle.position = Vector3(0, 0.035, -0.77)


func _build_pistol() -> void:
	_box(Vector3(0.032, 0.035, 0.19), Vector3(0, 0.02, -0.04), "steel")   # slede
	for i in 5:
		_box(Vector3(0.034, 0.024, 0.004), Vector3(0, 0.02, 0.03 + i * 0.01), "dark")
	_box(Vector3(0.03, 0.022, 0.15), Vector3(0, -0.01, -0.05), "polymer")   # frame
	_box(Vector3(0.032, 0.12, 0.048), Vector3(0, -0.07, 0.04), "polymer", Vector3(0.22, 0, 0))
	_box(Vector3(0.004, 0.025, 0.035), Vector3(0, -0.03, -0.005), "dark")
	_tube(0.006, 0.02, -0.14, 0.02, "dark", 8)
	_box(Vector3(0.006, 0.01, 0.006), Vector3(0, 0.042, -0.12), "dark")
	_box(Vector3(0.024, 0.01, 0.006), Vector3(0, 0.042, 0.045), "dark")
	_sight_y = 0.048
	_muzzle.position = Vector3(0, 0.02, -0.15)


## Donderbus: korte dubbelloops met pomp (Overdrive).
func _build_shotgun() -> void:
	_box(Vector3(0.055, 0.075, 0.2), Vector3(0, 0, 0.02), "steel")
	_box(Vector3(0.057, 0.03, 0.07), Vector3(0, 0.0, 0.0), "dark")
	for x in [-0.02, 0.02]:
		var barrel := _tube(0.018, 0.42, -0.28, 0.018, "steel", 12)
		barrel.position.x = x
		var ring := _tube(0.022, 0.03, -0.48, 0.018, "dark", 12)
		ring.position.x = x
	_tube(0.016, 0.34, -0.24, -0.022, "dark", 10)
	_tube(0.032, 0.14, -0.26, -0.018, "wood", 10)   # pomp
	for i in 4:
		_box(Vector3(0.066, 0.008, 0.01), Vector3(0, -0.018, -0.21 - i * 0.03), "dark")
	_box(Vector3(0.038, 0.1, 0.05), Vector3(0, -0.075, 0.11), "wood", Vector3(0.45, 0, 0))
	_box(Vector3(0.042, 0.075, 0.2), Vector3(0, -0.035, 0.22), "wood", Vector3(0.12, 0, 0))
	_box(Vector3(0.044, 0.09, 0.02), Vector3(0, -0.048, 0.325), "dark", Vector3(0.12, 0, 0))
	_box(Vector3(0.008, 0.014, 0.008), Vector3(0, 0.044, -0.47), "tan")
	_sight_y = 0.055
	_muzzle.position = Vector3(0, 0.018, -0.5)


## Hamer: raketwerper met dikke buis en trommel (Overdrive).
func _build_rocket() -> void:
	_tube(0.05, 0.62, -0.18, 0.02, "polymer", 16)
	_tube(0.062, 0.07, -0.5, 0.02, "dark", 16)
	_tube(0.045, 0.012, -0.538, 0.02, "steel", 16)
	_tube(0.036, 0.02, -0.545, 0.02, "dark", 16)
	_tube(0.056, 0.1, 0.16, 0.02, "dark", 16, 0.07)
	for z in [-0.36, -0.12, 0.06]:
		_tube(0.054, 0.018, z, 0.02, "steel", 16)
	_tube(0.075, 0.12, -0.02, -0.03, "tan", 12)      # trommel
	_box(Vector3(0.036, 0.11, 0.045), Vector3(0, -0.12, 0.1), "polymer", Vector3(0.3, 0, 0))
	_box(Vector3(0.034, 0.09, 0.04), Vector3(0, -0.075, -0.27), "polymer")
	_box(Vector3(0.012, 0.05, 0.05), Vector3(0, 0.09, -0.05), "dark")
	_box(Vector3(0.05, 0.008, 0.05), Vector3(0, 0.118, -0.05), "dark")
	_sight_y = 0.135
	_muzzle.position = Vector3(0, 0.02, -0.57)


func _build_flash() -> void:
	_flash = Node3D.new()
	_muzzle.add_child(_flash)
	# drie gekruiste vlakken + ster: leest als mondingsvuur van alle kanten
	for i in 3:
		var mi := MeshInstance3D.new()
		var q := QuadMesh.new()
		q.size = Vector2(0.06, 0.16) if weapon != "sniper" else Vector2(0.1, 0.24)
		q.material = _mat("flash")
		mi.mesh = q
		mi.rotation = Vector3(PI / 2, i * PI / 3, 0)
		mi.position.z = -q.size.y * 0.45
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_flash.add_child(mi)
	var star := MeshInstance3D.new()
	var sq := QuadMesh.new()
	sq.size = Vector2(0.08, 0.08)
	sq.material = _mat("flash")
	star.mesh = sq
	star.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_flash.add_child(star)
	_flash.visible = false
	_light = OmniLight3D.new()
	_light.light_color = Color(1.0, 0.7, 0.35)
	_light.omni_range = 4.0
	_light.light_energy = 0.0
	_light.shadow_enabled = false
	_muzzle.add_child(_light)


# ---------------------------------------------------------------- gedrag

func muzzle_position() -> Vector3:
	return _muzzle.global_position


func flash() -> void:
	_flash_t = 0.045
	_flash.visible = true
	_flash.rotation.z = randf() * TAU
	_flash.scale = Vector3.ONE * randf_range(0.8, 1.25)
	_light.light_energy = 2.5


func kick() -> void:
	_kick = 1.0
	flash()


func set_aim(on: bool, scope: bool) -> void:
	_aim_target = 1.0 if on else 0.0
	_hide_for_scope = scope


func play_reload(time: float) -> void:
	_reload_len = time
	_reload_t = time


func _process(delta: float) -> void:
	if _flash_t > 0.0:
		_flash_t -= delta
		if _flash_t <= 0.0:
			_flash.visible = false
			_light.light_energy = 0.0
	if not first_person:
		return
	_kick = move_toward(_kick, 0.0, delta * 9.0)
	_aim = move_toward(_aim, _aim_target, delta * 6.0)
	_sway_t += delta
	var pos := HIP_POS.lerp(Vector3(AIM_POS.x, -_sight_y, AIM_POS.z), _aim)
	if weapon == "pistol":
		pos += Vector3(0, -0.015, 0.06) * (1.0 - _aim)
	elif weapon == "rocket":
		pos += Vector3(0.05, -0.09, -0.12) * (1.0 - _aim)   # dikke buis: uit het beeld
	var sway := Vector3(sin(_sway_t * 1.3), sin(_sway_t * 2.6) * 0.5, 0) * 0.003 * (1.0 - _aim)
	var rot := Vector3(_kick * 0.09, 0, 0)
	if _reload_t > 0.0:
		_reload_t -= delta
		var k := sin(clampf(1.0 - _reload_t / maxf(_reload_len, 0.01), 0.0, 1.0) * PI)
		pos += Vector3(0, -0.12, 0.05) * k
		rot += Vector3(-0.35, 0.25, 0.4) * k
	position = pos + sway + Vector3(0, 0, _kick * 0.045)
	rotation = rot
	visible = not (_hide_for_scope and _aim > 0.9)
