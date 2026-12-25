@tool
class_name MapKit
extends RefCounted
## Bouwdoos voor mappen: maakt nette (afgeronde) vormen en voegt ze per
## materiaal en per stuk van de map samen tot weinig meshes.
##
## Waarom zo?
## - Een OptiPlex 3070 (Intel UHD 630) trekt veel driehoeken prima, maar niet
##   honderden losse objecten. Alles wordt daarom samengevoegd: per materiaal
##   en per vak van CHUNK x CHUNK meter één mesh.
## - LOD: meubels (tier 1) en kleine spulletjes (tier 2) worden op afstand
##   niet meer getekend (visibility range). Muren en vloeren (tier 0) altijd.
## - Op de server (headless) wordt alleen botsing gebouwd, geen graphics.
##
## Coördinaten: alles in wereldmeters. Props geven een Transform3D mee
## (positie + draaiing) en tekenen in hun eigen lokale ruimte.

const TEX := "res://maps/common/textures/"
## Vakgrootte. Klein genoeg dat elk vak door hooguit ~8 lampen geraakt wordt
## (limiet per object in de Compatibility-renderer).
const CHUNK := 8.0
## Vakgrootte per tier: kleine spulletjes in grotere vakken (minder draw calls).
const TIER_CHUNK := [8.0, 10.0, 14.0]
## Renderlaag voor alles binnen. De zon schijnt hier niet op (dak), dus
## binnen heb je geen dure zon-schaduw nodig.
const INTERIOR_LAYER := 1 << 10
## Tot welke afstand (m) tier 1 en tier 2 zichtbaar zijn.
const TIER_RANGE := [0.0, 45.0, 22.0]

## Materialen: textuur, tegelgrootte in meters, kleur, ruwheid, normal-sterkte, extra.
## Lege textuur = effen kleur.
const MATS := {
	"plaster": ["plaster", 2.0, Color(1, 1, 1), 0.92, 0.4, {}],
	"plaster_warm": ["plaster", 2.0, Color(1.0, 0.93, 0.84), 0.92, 0.4, {}],
	"plaster_green": ["plaster", 2.0, Color(0.80, 0.90, 0.82), 0.92, 0.4, {}],
	"brick": ["brick", 1.8, Color(1, 1, 1), 0.95, 1.0, {}],
	"tiles_corridor": ["tiles_corridor", 1.2, Color(1, 1, 1), 0.55, 0.8, {"floor": true}],
	"tiles_toilet": ["tiles_toilet", 1.2, Color(1, 1, 1), 0.35, 0.8, {"floor": true}],
	"tiles_wall": ["tiles_toilet", 1.2, Color(0.92, 0.97, 1.0), 0.3, 0.6, {}],
	"pavement": ["pavement", 1.2, Color(1, 1, 1), 0.9, 1.0, {"floor": true}],
	"planks": ["planks", 2.4, Color(1, 1, 1), 0.6, 0.8, {"floor": true}],
	"vinyl": ["vinyl", 2.0, Color(1, 1, 1), 0.7, 0.3, {"floor": true}],
	"carpet": ["carpet", 1.0, Color(1, 1, 1), 1.0, 0.6, {"floor": true}],
	"ceiling": ["ceiling", 1.2, Color(1, 1, 1), 0.85, 0.6, {}],
	"gravel": ["gravel", 2.0, Color(1, 1, 1), 1.0, 0.8, {"floor": true}],
	"asphalt": ["asphalt", 3.0, Color(1, 1, 1), 0.85, 0.6, {"floor": true}],
	"corrugated": ["corrugated", 2.0, Color(1, 1, 1), 0.5, 1.0, {"metallic": 0.4}],
	"corrugated_blue": ["corrugated", 2.0, Color(0.55, 0.65, 0.95), 0.5, 1.0, {"metallic": 0.4}],
	"car_white": ["", 1.0, Color(0.90, 0.90, 0.92), 0.25, 0.0, {"metallic": 0.3}],
	"car_grey": ["", 1.0, Color(0.42, 0.44, 0.47), 0.25, 0.0, {"metallic": 0.5}],
	"car_black": ["", 1.0, Color(0.08, 0.08, 0.09), 0.25, 0.0, {"metallic": 0.5}],
	"car_red": ["", 1.0, Color(0.55, 0.06, 0.05), 0.25, 0.0, {"metallic": 0.4}],
	"teal": ["", 1.0, Color(0.20, 0.55, 0.52), 0.5, 0.0, {}],
	"line_white": ["", 1.0, Color(0.88, 0.88, 0.85), 0.8, 0.0, {}],
	"grass": ["grass", 3.0, Color(1, 1, 1), 1.0, 0.6, {"floor": true}],
	"wood": ["wood", 1.0, Color(1, 1, 1), 0.6, 0.3, {}],
	"wood_dark": ["wood_dark", 1.0, Color(1, 1, 1), 0.55, 0.3, {}],
	"wood_white": ["plaster", 1.0, Color(1.08, 1.08, 1.06), 0.45, 0.1, {}],
	"fabric_blue": ["fabric", 0.5, Color(0.30, 0.38, 0.55), 1.0, 0.5, {}],
	"fabric_red": ["fabric", 0.5, Color(0.60, 0.20, 0.18), 1.0, 0.5, {}],
	"fabric_grey": ["fabric", 0.5, Color(0.42, 0.43, 0.45), 1.0, 0.5, {}],
	"fabric_green": ["fabric", 0.5, Color(0.30, 0.45, 0.32), 1.0, 0.5, {}],
	"leather": ["fabric", 0.5, Color(0.18, 0.12, 0.09), 0.5, 0.2, {}],
	"granite": ["granite", 1.0, Color(1, 1, 1), 0.25, 0.0, {}],
	"metal": ["metal", 1.0, Color(1, 1, 1), 0.35, 0.0, {"metallic": 0.7}],
	"leaves": ["leaves", 1.0, Color(1, 1, 1), 0.9, 1.0, {}],
	"leaves_dark": ["leaves", 1.0, Color(0.7, 0.8, 0.7), 0.9, 1.0, {}],
	"bark": ["wood_dark", 0.6, Color(0.9, 0.85, 0.8), 1.0, 0.5, {}],
	# Effen materialen
	"trim": ["", 1.0, Color(0.22, 0.23, 0.25), 0.6, 0.0, {}],
	"frame": ["", 1.0, Color(0.92, 0.92, 0.90), 0.45, 0.0, {}],
	"door": ["", 1.0, Color(0.72, 0.74, 0.76), 0.5, 0.0, {}],
	"door_wood": ["wood", 1.0, Color(1.1, 1.05, 1.0), 0.5, 0.2, {}],
	"black": ["", 1.0, Color(0.06, 0.06, 0.07), 0.4, 0.0, {}],
	"plastic": ["", 1.0, Color(0.16, 0.17, 0.19), 0.5, 0.0, {}],
	"plastic_white": ["", 1.0, Color(0.85, 0.86, 0.87), 0.4, 0.0, {}],
	"chrome": ["", 1.0, Color(0.80, 0.81, 0.83), 0.15, 0.0, {"metallic": 0.9}],
	"locker": ["", 1.0, Color(0.30, 0.40, 0.52), 0.45, 0.0, {"metallic": 0.4}],
	"ceramic": ["", 1.0, Color(0.95, 0.95, 0.96), 0.12, 0.0, {}],
	"red": ["", 1.0, Color(0.75, 0.08, 0.06), 0.35, 0.0, {}],
	"terracotta": ["", 1.0, Color(0.62, 0.32, 0.20), 0.9, 0.0, {}],
	"soil": ["", 1.0, Color(0.20, 0.14, 0.10), 1.0, 0.0, {}],
	"cork": ["granite", 0.6, Color(2.6, 1.9, 1.2), 1.0, 0.0, {}],
	"paper": ["", 1.0, Color(0.95, 0.95, 0.92), 0.9, 0.0, {}],
	"poster_a": ["", 1.0, Color(0.85, 0.55, 0.15), 0.8, 0.0, {}],
	"poster_b": ["", 1.0, Color(0.20, 0.45, 0.70), 0.8, 0.0, {}],
	"poster_c": ["", 1.0, Color(0.55, 0.25, 0.50), 0.8, 0.0, {}],
	"poster_d": ["", 1.0, Color(0.30, 0.60, 0.35), 0.8, 0.0, {}],
	"art0": ["art0", 1.0, Color(1, 1, 1), 0.7, 0.0, {}],
	"art1": ["art1", 1.0, Color(1, 1, 1), 0.7, 0.0, {}],
	"art2": ["art2", 1.0, Color(1, 1, 1), 0.7, 0.0, {}],
	"art3": ["art3", 1.0, Color(1, 1, 1), 0.7, 0.0, {}],
	"mirror": ["", 1.0, Color(0.72, 0.78, 0.82), 0.08, 0.0, {"metallic": 0.2}],
	"bottle_green": ["", 1.0, Color(0.10, 0.35, 0.15), 0.1, 0.0, {}],
	"bottle_brown": ["", 1.0, Color(0.35, 0.18, 0.05), 0.1, 0.0, {}],
	"bottle_clear": ["", 1.0, Color(0.70, 0.80, 0.82), 0.1, 0.0, {}],
	"glass": ["", 1.0, Color(0.70, 0.85, 0.95, 0.25), 0.05, 0.0, {"transparent": true, "shadow": false}],
	"screen": ["", 1.0, Color(0.05, 0.08, 0.12), 0.2, 0.0, {"emission": Color(0.20, 0.35, 0.55), "shadow": false}],
	"sign_green": ["", 1.0, Color(0.10, 0.60, 0.25), 0.5, 0.0, {"emission": Color(0.10, 0.80, 0.30), "shadow": false}],
	"lamp": ["", 1.0, Color(1.0, 0.95, 0.85), 0.5, 0.0, {"emission": Color(1.0, 0.92, 0.75), "shadow": false}],
}

var root: Node3D
var body: StaticBody3D
var visuals := true
## true = wat nu getekend wordt hoort bij binnen (renderlaag INTERIOR_LAYER).
var interior := true
## LOD-afstanden per tier (te verlagen via grafische kwaliteit).
var tier_range := TIER_RANGE.duplicate()
var _buckets := {}     # "tier|mat|cx|cz" -> [SurfaceTool, tier, mat]
var _mat_cache := {}
var _rng := RandomNumberGenerator.new()
var _cur_color := Color.WHITE
var _cur_paint := false


func _init(p_root: Node3D, p_visuals: bool) -> void:
	root = p_root
	visuals = p_visuals
	_rng.seed = 12345
	body = StaticBody3D.new()
	body.name = "Collision"
	adopt(body)


func adopt(n: Node) -> void:
	n.set_meta("generated", true)
	root.add_child(n)


func randf_range(a: float, b: float) -> float:
	return _rng.randf_range(a, b)


func randi_range(a: int, b: int) -> int:
	return _rng.randi_range(a, b)


# ------------------------------------------------------------------ botsing

func collide(t: Transform3D, size: Vector3) -> void:
	var shape := BoxShape3D.new()
	shape.size = size
	var col := CollisionShape3D.new()
	col.shape = shape
	col.transform = t
	body.add_child(col)


func collide_cyl(t: Transform3D, radius: float, height: float) -> void:
	var shape := CylinderShape3D.new()
	shape.radius = radius
	shape.height = height
	var col := CollisionShape3D.new()
	col.shape = shape
	col.transform = t
	body.add_child(col)


# ------------------------------------------------------------------ vormen

## Box (midden + grootte) in de ruimte van t. bevel = afgeronde rand (m).
func box(t: Transform3D, center: Vector3, size: Vector3, mat: String, tier := 1, bevel := 0.0, solid := false) -> void:
	var tt := t * Transform3D(Basis.IDENTITY, center)
	if solid:
		collide(tt, size)
	if not visuals:
		return
	var st := _st(tt.origin, mat, tier)
	var h := size / 2.0
	var b := minf(bevel, minf(h.x, minf(h.y, h.z)) * 0.8)
	var inner := h - Vector3(b, b, b)
	# 6 vlakken
	for i in 3:
		for s in [-1.0, 1.0]:
			var j := (i + 1) % 3
			var k := (i + 2) % 3
			var pts := []
			for c in [[-1, -1], [1, -1], [1, 1], [-1, 1]]:
				var v := Vector3.ZERO
				v[i] = s * h[i]
				v[j] = c[0] * inner[j]
				v[k] = c[1] * inner[k]
				pts.append(v)
			var n := Vector3.ZERO
			n[i] = s
			_quad(st, tt, pts[0], pts[1], pts[2], pts[3], n)
	if b <= 0.0005:
		return
	# 12 randen
	for i in 3:
		var j := (i + 1) % 3
		var k := (i + 2) % 3
		for si in [-1.0, 1.0]:
			for sj in [-1.0, 1.0]:
				var a1 := Vector3.ZERO
				a1[i] = si * h[i]
				a1[j] = sj * inner[j]
				a1[k] = -inner[k]
				var a2 := a1
				a2[k] = inner[k]
				var b1 := Vector3.ZERO
				b1[i] = si * inner[i]
				b1[j] = sj * h[j]
				b1[k] = -inner[k]
				var b2 := b1
				b2[k] = inner[k]
				var n := Vector3.ZERO
				n[i] = si
				n[j] = sj
				_quad(st, tt, a1, a2, b2, b1, n.normalized())
	# 8 hoekjes
	for sx in [-1.0, 1.0]:
		for sy in [-1.0, 1.0]:
			for sz in [-1.0, 1.0]:
				var p1 := Vector3(sx * h.x, sy * inner.y, sz * inner.z)
				var p2 := Vector3(sx * inner.x, sy * h.y, sz * inner.z)
				var p3 := Vector3(sx * inner.x, sy * inner.y, sz * h.z)
				_tri(st, tt, p1, p2, p3, Vector3(sx, sy, sz).normalized())


## Cilinder langs lokale Y, midden op center. Gladde zijkant.
func cyl(t: Transform3D, center: Vector3, r_bottom: float, r_top: float, height: float, mat: String, tier := 1, segs := 12, solid := false, caps := true) -> void:
	var tt := t * Transform3D(Basis.IDENTITY, center)
	if solid:
		collide_cyl(tt, maxf(r_bottom, r_top), height)
	if not visuals:
		return
	var st := _st(tt.origin, mat, tier)
	var y0 := -height / 2.0
	var y1 := height / 2.0
	var slope := (r_bottom - r_top) / height
	for s in segs:
		var a0 := TAU * s / segs
		var a1 := TAU * (s + 1) / segs
		var d0 := Vector3(cos(a0), 0, sin(a0))
		var d1 := Vector3(cos(a1), 0, sin(a1))
		var n0 := (d0 + Vector3(0, slope, 0)).normalized()
		var n1 := (d1 + Vector3(0, slope, 0)).normalized()
		var p00 := d0 * r_bottom + Vector3(0, y0, 0)
		var p01 := d0 * r_top + Vector3(0, y1, 0)
		var p10 := d1 * r_bottom + Vector3(0, y0, 0)
		var p11 := d1 * r_top + Vector3(0, y1, 0)
		_tri_n(st, tt, [p00, p10, p11], [n0, n1, n1])
		_tri_n(st, tt, [p00, p11, p01], [n0, n1, n0])
		if caps:
			if r_top > 0.001:
				_tri(st, tt, Vector3(0, y1, 0), p01, p11, Vector3.UP)
			if r_bottom > 0.001:
				_tri(st, tt, Vector3(0, y0, 0), p00, p10, Vector3.DOWN)


## Bol (of ellipsoïde via scale), glad, weinig polygonen.
func sphere(t: Transform3D, center: Vector3, radius: Vector3, mat: String, tier := 1, rings := 5, segs := 8) -> void:
	if not visuals:
		return
	var tt := t * Transform3D(Basis.IDENTITY, center)
	var st := _st(tt.origin, mat, tier)
	for r in rings:
		var t0 := PI * r / rings
		var t1 := PI * (r + 1) / rings
		for s in segs:
			var a0 := TAU * s / segs
			var a1 := TAU * (s + 1) / segs
			var u := [_sp(t0, a0), _sp(t0, a1), _sp(t1, a1), _sp(t1, a0)]
			var p := []
			var n := []
			for d in u:
				p.append(d * radius)
				n.append((d / radius).normalized() if radius.x != radius.y else d)
			if r > 0:
				_tri_n(st, tt, [p[0], p[1], p[2]], [n[0], n[1], n[2]])
			if r < rings - 1:
				_tri_n(st, tt, [p[0], p[2], p[3]], [n[0], n[2], n[3]])


func _sp(theta: float, phi: float) -> Vector3:
	return Vector3(sin(theta) * cos(phi), cos(theta), sin(theta) * sin(phi))


## Plat vlak met normaal +Y (lokaal), voor vloeren zonder dikte.
func plane(t: Transform3D, center: Vector3, size: Vector2, mat: String, tier := 0) -> void:
	if not visuals:
		return
	var tt := t * Transform3D(Basis.IDENTITY, center)
	var st := _st(tt.origin, mat, tier)
	var hx := size.x / 2.0
	var hz := size.y / 2.0
	_quad(st, tt, Vector3(-hx, 0, -hz), Vector3(hx, 0, -hz), Vector3(hx, 0, hz), Vector3(-hx, 0, hz), Vector3.UP)


# ------------------------------------------------------------------ intern

## Effen materialen (zonder textuur, zonder gloed/glas/metaal) worden samen één
## "verf"-materiaal met de kleur per hoekpunt: scheelt veel draw calls.
static func is_paint(mat: String) -> bool:
	var def: Array = MATS.get(mat, [])
	if def.is_empty() or def[0] != "":
		return false
	var extra: Dictionary = def[5]
	return extra.is_empty()


func _st(world_pos: Vector3, mat: String, tier: int) -> SurfaceTool:
	_cur_paint = is_paint(mat)
	if _cur_paint:
		_cur_color = MATS[mat][2]
		mat = "_paint"
	# Buiten raken de lampen niks, dus daar mogen de vakken veel groter.
	var size: float = TIER_CHUNK[clampi(tier, 0, 2)] if interior else 32.0
	var cx := int(floor(world_pos.x / size))
	var cz := int(floor(world_pos.z / size))
	var key := "%d|%s|%d|%d|%d" % [tier, mat, cx, cz, int(interior)]
	if not _buckets.has(key):
		var st := SurfaceTool.new()
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
		_buckets[key] = [st, tier, mat, interior]
	return _buckets[key][0]


func _quad(st: SurfaceTool, t: Transform3D, a: Vector3, b: Vector3, c: Vector3, d: Vector3, n: Vector3) -> void:
	_tri(st, t, a, b, c, n)
	_tri(st, t, a, c, d, n)


func _tri(st: SurfaceTool, t: Transform3D, a: Vector3, b: Vector3, c: Vector3, n: Vector3) -> void:
	_tri_n(st, t, [a, b, c], [n, n, n])


## Godot tekent driehoeken met de klok mee als voorkant; we draaien de
## volgorde zo nodig om, zodat de normaal altijd naar buiten wijst.
func _tri_n(st: SurfaceTool, t: Transform3D, p: Array, n: Array) -> void:
	var a: Vector3 = t * p[0]
	var b: Vector3 = t * p[1]
	var c: Vector3 = t * p[2]
	var na: Vector3 = (t.basis * n[0]).normalized()
	var nb: Vector3 = (t.basis * n[1]).normalized()
	var nc: Vector3 = (t.basis * n[2]).normalized()
	var avg := na + nb + nc
	if (b - a).cross(c - a).dot(avg) > 0.0:
		var tmp := b
		b = c
		c = tmp
		var tn := nb
		nb = nc
		nc = tn
	if _cur_paint:
		st.set_color(_cur_color)
	st.set_normal(na)
	st.add_vertex(a)
	st.set_normal(nb)
	st.add_vertex(b)
	st.set_normal(nc)
	st.add_vertex(c)


## Zet alle verzamelde vormen om in MeshInstances. Roep dit één keer aan.
func finish() -> void:
	if not visuals:
		return
	var count := 0
	for key in _buckets:
		var item: Array = _buckets[key]
		var st: SurfaceTool = item[0]
		var tier: int = item[1]
		var mat_name: String = item[2]
		var mi := MeshInstance3D.new()
		mi.name = "M_" + key.replace("|", "_")
		mi.mesh = st.commit()
		mi.material_override = material(mat_name)
		var def: Array = MATS.get(mat_name, MATS["trim"])
		var extra: Dictionary = def[5]
		var no_shadow: bool = extra.get("floor", false) or not extra.get("shadow", true) or tier == 2
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF if no_shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_ON
		if tier > 0:
			mi.visibility_range_end = tier_range[tier]
			mi.set_meta("tier", tier)
		if item[3]:
			mi.layers = INTERIOR_LAYER
		adopt(mi)
		count += 1
	_buckets.clear()
	root.set_meta("mesh_count", count)


func material(name: String) -> Material:
	if _mat_cache.has(name):
		return _mat_cache[name]
	if name == "_paint":
		var pm := StandardMaterial3D.new()
		pm.vertex_color_use_as_albedo = true
		pm.vertex_color_is_srgb = true
		pm.roughness = 0.5
		pm.metallic_specular = 0.4
		_mat_cache[name] = pm
		return pm
	var def: Array = MATS.get(name, MATS["plaster"])
	var m := StandardMaterial3D.new()
	var tex_name: String = def[0]
	var color: Color = def[2]
	m.albedo_color = color
	m.roughness = def[3]
	m.metallic_specular = 0.3
	var extra: Dictionary = def[5]
	if tex_name != "":
		var tex_path := TEX + tex_name + ".png"
		if ResourceLoader.exists(tex_path):
			m.albedo_texture = load(tex_path)
		var n_path := TEX + tex_name + "_n.png"
		if float(def[4]) > 0.0 and ResourceLoader.exists(n_path):
			m.normal_enabled = true
			m.normal_texture = load(n_path)
			m.normal_scale = def[4]
		# Triplanar in wereldcoördinaten: textuur loopt door over samengevoegde blokken.
		m.uv1_triplanar = true
		m.uv1_world_triplanar = true
		var s := 1.0 / float(def[1])
		m.uv1_scale = Vector3(s, s, s)
		m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	if extra.has("metallic"):
		m.metallic = extra["metallic"]
	if extra.has("emission"):
		m.emission_enabled = true
		m.emission = extra["emission"]
		m.emission_energy_multiplier = 1.0
	if extra.get("transparent", false):
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.cull_mode = BaseMaterial3D.CULL_DISABLED
		m.metallic_specular = 0.8
	_mat_cache[name] = m
	return m
