extends Node3D
## Alles wat je in de wereld ziet en hoort van Overdrive: zwevende spullen,
## raketten, ontploffingen, de gloed van powerups en geluiden. Modellen en
## geluiden worden in code gemaakt, dus er zijn geen losse bestanden nodig.

const R := preload("res://shared/overdrive_rules.gd")
const WeaponView := preload("res://player/weapon_view.gd")

var od: Node
var _items := {}                   # id -> {"node", "model", "base", "kind", "active"}
var _rockets := {}                 # id -> {"node", "vel", "trail", "die"}
var _sounds := {}
var _pool_3d: Array[AudioStreamPlayer3D] = []
var _pool_2d: Array[AudioStreamPlayer] = []
var _mats := {}
var _t := 0.0


func _ready() -> void:
	_make_sounds()
	for i in 10:
		var a := AudioStreamPlayer3D.new()
		a.max_distance = 90.0
		a.unit_size = 9.0
		add_child(a)
		_pool_3d.append(a)
	for i in 4:
		var b := AudioStreamPlayer.new()
		b.volume_db = -7.0
		add_child(b)
		_pool_2d.append(b)


func _process(delta: float) -> void:
	_t += delta
	for id in _items:
		var it: Dictionary = _items[id]
		if it.active:
			it.model.rotation.y = _t * 1.6 + id
			it.model.position.y = 0.62 + sin(_t * 2.2 + id) * 0.07
	for id in _rockets.keys():
		var r: Dictionary = _rockets[id]
		r.node.global_position += r.vel * delta
		r.trail -= delta
		if r.trail <= 0.0:
			r.trail = 0.03
			_puff(r.node.global_position, 0.12, 0.35, Color(0.75, 0.72, 0.68, 0.5))
		if od.now() > r.die:
			r.node.queue_free()
			_rockets.erase(id)


# ================================================================ spullen

func set_items(list: Array) -> void:
	for id in _items.keys():
		remove_item(id)
	for it in list:
		set_item(it)


## it = [id, soort, positie, ligt er, willekeurige powerup]
func set_item(it: Array) -> void:
	var id: int = it[0]
	if _items.has(id) and _items[id].kind != it[1]:
		remove_item(id)
	if not _items.has(id):
		var node := Node3D.new()
		add_child(node)
		node.global_position = it[2]
		var col: Color = Color(0.7, 0.5, 1.0) if it[4] else R.ITEMS[it[1]].color
		var ring := _mesh(node, _cyl(0.42, 0.42, 0.03, 20), _mat(col, 0.55), Vector3(0, 0.02, 0))
		ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		var model := _build_item(it[1])
		node.add_child(model)
		for m in model.find_children("*", "MeshInstance3D", true, false):
			(m as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			(m as MeshInstance3D).visibility_range_end = 60.0
		_items[id] = {"node": node, "model": model, "kind": it[1], "active": false}
	var e: Dictionary = _items[id]
	if it[3] and not e.active:
		_puff(it[2] + Vector3.UP * 0.6, 0.3, 0.3, Color(R.ITEMS[it[1]].color, 0.6))
	e.active = it[3]
	e.model.visible = it[3]


func remove_item(id: int) -> void:
	if _items.has(id):
		_items[id].node.queue_free()
		_items.erase(id)


func _build_item(kind: String) -> Node3D:
	var n := Node3D.new()
	var col: Color = R.ITEMS[kind].color
	var glow := _mat(col, 1.0)
	var solid := _solid(col.darkened(0.15))
	var dark := _solid(Color(0.13, 0.13, 0.14))
	var white := _solid(Color(0.92, 0.92, 0.9))
	if R.WEAPONS.has(kind):
		var gun := WeaponView.new()
		gun.build(kind, false)
		gun.scale = Vector3.ONE * 1.25
		gun.position = Vector3(0, 0, 0.15)
		n.add_child(gun)
		return n
	match kind:
		"health", "health_big":
			var s := 0.3 if kind == "health" else 0.42
			_mesh(n, _box(Vector3(s, s * 0.7, s * 0.55)), white)
			for z in [-1.0, 1.0]:
				_mesh(n, _box(Vector3(s * 0.5, s * 0.15, 0.01)), glow, Vector3(0, 0, z * s * 0.28))
				_mesh(n, _box(Vector3(s * 0.15, s * 0.5, 0.01)), glow, Vector3(0, 0, z * s * 0.28))
		"mega":
			_mesh(n, _ball(0.17), glow, Vector3(-0.11, 0.08, 0))
			_mesh(n, _ball(0.17), glow, Vector3(0.11, 0.08, 0))
			_mesh(n, _cyl(0.235, 0.0, 0.34, 14), glow, Vector3(0, -0.14, 0))
			_mesh(n, _torus(0.36, 0.4), white)
		"shard":
			_mesh(n, _cyl(0.13, 0.13, 0.05, 6), solid, Vector3.ZERO, Vector3(PI / 2, 0, 0))
			_mesh(n, _cyl(0.07, 0.07, 0.07, 6), glow, Vector3.ZERO, Vector3(PI / 2, 0, 0))
		"armor", "armor_heavy":
			_mesh(n, _box(Vector3(0.38, 0.42, 0.2)), solid)
			_mesh(n, _box(Vector3(0.26, 0.24, 0.24)), dark, Vector3(0, 0.02, 0))
			for x in [-1.0, 1.0]:
				_mesh(n, _box(Vector3(0.09, 0.16, 0.18)), dark, Vector3(x * 0.14, 0.27, 0))
				if kind == "armor_heavy":
					_mesh(n, _ball(0.12), solid, Vector3(x * 0.25, 0.2, 0))
			_mesh(n, _box(Vector3(0.12, 0.05, 0.25)), glow, Vector3(0, 0.04, 0))
		"ammo":
			_mesh(n, _box(Vector3(0.42, 0.24, 0.26)), _solid(Color(0.3, 0.33, 0.22)))
			_mesh(n, _box(Vector3(0.44, 0.04, 0.28)), dark, Vector3(0, 0.1, 0))
			for i in 3:
				_mesh(n, _cyl(0.03, 0.03, 0.16, 8), glow, Vector3(-0.1 + i * 0.1, 0.19, 0))
				_mesh(n, _cyl(0.0, 0.03, 0.06, 8), dark, Vector3(-0.1 + i * 0.1, 0.3, 0))
		"triple":   # drie bollen om elkaar
			for i in 3:
				var a := i * TAU / 3.0
				_mesh(n, _ball(0.14), glow, Vector3(cos(a), 0, sin(a)) * 0.19)
			_mesh(n, _torus(0.34, 0.38), white)
		"turbo":    # dubbele pijl omhoog
			for i in 2:
				_mesh(n, _cyl(0.0, 0.22, 0.24, 4), glow, Vector3(0, -0.1 + i * 0.24, 0))
			_mesh(n, _torus(0.3, 0.34), white, Vector3(0, -0.18, 0))
		"ghost":    # doorzichtige bol met kern
			_mesh(n, _ball(0.3), _mat(col, 0.25))
			_mesh(n, _ball(0.12), glow)
		"shield":   # schild met rand
			_mesh(n, _cyl(0.3, 0.3, 0.06, 6), solid, Vector3.ZERO, Vector3(PI / 2, 0, 0))
			_mesh(n, _cyl(0.2, 0.2, 0.09, 6), glow, Vector3.ZERO, Vector3(PI / 2, 0, 0))
		"regen":    # batterij
			_mesh(n, _cyl(0.16, 0.16, 0.4, 14), dark)
			for i in 3:
				_mesh(n, _cyl(0.17, 0.17, 0.07, 14), glow, Vector3(0, -0.12 + i * 0.12, 0))
			_mesh(n, _cyl(0.06, 0.06, 0.07, 10), white, Vector3(0, 0.23, 0))
	return n


# ================================================================ spelers

## Gloed om iemand met een powerup; Schim maakt bijna onzichtbaar.
func dress(id: int) -> void:
	var p = od.game.players.get(id)
	if p == null:
		return
	var f: int = od.flags.get(id, 0)
	var ghost := f & (1 << R.Power.GHOST) != 0
	for part in ["Body", "Gun"]:
		var n: Node = p.get_node_or_null(part)
		if n == null:
			continue
		var meshes: Array = n.find_children("*", "GeometryInstance3D", true, false)
		if n is GeometryInstance3D:
			meshes.append(n)
		for m in meshes:
			(m as GeometryInstance3D).material_override = _mat(Color(0.6, 0.95, 1.0), 0.07) if ghost else null
	for c in p.get_children():
		if c is Label3D:
			c.visible = not ghost
	var old: Node = p.get_node_or_null("Aura")
	if old:
		p.remove_child(old)
		old.queue_free()
	if p == od.game.local_player:
		return
	var aura := Node3D.new()
	aura.name = "Aura"
	p.add_child(aura)
	var size := 0.42
	for k in R.POWER_COUNT:
		if k == R.Power.GHOST or f & (1 << k) == 0:
			continue
		var m := CapsuleMesh.new()
		m.radius = size
		m.height = 1.85 + (size - 0.42) * 2.0
		m.radial_segments = 14
		m.rings = 4
		var mi := _mesh(aura, m, _mat(R.ITEMS[R.POWER_IDS[k]].color, 0.1 if ghost else 0.28), Vector3(0, 0.92, 0))
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		size += 0.06


# ================================================================ raketten en effecten

func rocket(id: int, pos: Vector3, vel: Vector3, mine: bool) -> void:
	var n := Node3D.new()
	add_child(n)
	n.global_position = pos + vel.normalized() * 0.5
	if absf(vel.normalized().y) < 0.99:
		n.look_at(n.global_position + vel)
	_mesh(n, _cyl(0.05, 0.05, 0.3, 8), _solid(Color(0.3, 0.32, 0.28)), Vector3.ZERO, Vector3(PI / 2, 0, 0))
	_mesh(n, _cyl(0.05, 0.0, 0.12, 8), _solid(Color(0.8, 0.2, 0.12)), Vector3(0, 0, -0.2), Vector3(PI / 2, 0, 0))
	_mesh(n, _ball(0.08), _mat(Color(1, 0.65, 0.2), 1.0), Vector3(0, 0, 0.18))
	if mine:
		n.global_position += n.global_basis * Vector3(0.15, -0.12, 0)
	_rockets[id] = {"node": n, "vel": vel, "trail": 0.0, "die": od.now() + 6.5}


func boom(id: int, pos: Vector3) -> void:
	if _rockets.has(id):
		_rockets[id].node.queue_free()
		_rockets.erase(id)
	_puff(pos, 0.5, 0.28, Color(1.0, 0.75, 0.3, 0.9), 4.2)
	_puff(pos, 0.35, 0.4, Color(1.0, 0.4, 0.12, 0.8), 5.5)
	for i in 5:
		var off := Vector3(randf_range(-1, 1), randf_range(0, 1.2), randf_range(-1, 1)) * 0.8
		_puff(pos + off, 0.3, randf_range(0.6, 1.0), Color(0.3, 0.29, 0.28, 0.55), 3.0)
	var l := OmniLight3D.new()
	l.light_color = Color(1, 0.65, 0.3)
	l.omni_range = 8.0
	l.light_energy = 4.0
	add_child(l)
	l.global_position = pos
	var tw := l.create_tween()
	tw.tween_property(l, "light_energy", 0.0, 0.3)
	tw.tween_callback(l.queue_free)
	sound("boom", pos)


func _puff(pos: Vector3, size: float, time: float, col: Color, grow := 2.2) -> void:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.albedo_color = col
	var mi := _mesh(self, _ball(1.0, 8), m)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.global_position = pos
	mi.scale = Vector3.ONE * size
	var tw := mi.create_tween().set_parallel()
	tw.tween_property(mi, "scale", Vector3.ONE * size * grow, time).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUAD)
	tw.tween_property(m, "albedo_color:a", 0.0, time)
	tw.chain().tween_callback(mi.queue_free)


# ================================================================ bouwstenen

func _mesh(parent: Node3D, mesh: Mesh, mat: Material, pos := Vector3.ZERO, rot := Vector3.ZERO) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = pos
	mi.rotation = rot
	parent.add_child(mi)
	return mi


func _box(size: Vector3) -> BoxMesh:
	var b := BoxMesh.new()
	b.size = size
	return b


func _ball(r: float, seg := 14) -> SphereMesh:
	var s := SphereMesh.new()
	s.radius = r
	s.height = r * 2.0
	s.radial_segments = seg
	s.rings = seg / 2
	return s


func _cyl(top: float, bottom: float, h: float, seg: int) -> CylinderMesh:
	var c := CylinderMesh.new()
	c.top_radius = top
	c.bottom_radius = bottom
	c.height = h
	c.radial_segments = seg
	c.rings = 1
	return c


func _torus(inner: float, outer: float) -> TorusMesh:
	var t := TorusMesh.new()
	t.inner_radius = inner
	t.outer_radius = outer
	t.rings = 24
	t.ring_segments = 6
	return t


## Lichtgevende kleur (geen lamp nodig). Gedeeld per kleur: weinig tekenwerk.
func _mat(col: Color, alpha: float) -> StandardMaterial3D:
	var key := "%s%.2f" % [col.to_html(false), alpha]
	if not _mats.has(key):
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.albedo_color = Color(col, alpha)
		if alpha < 1.0:
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_mats[key] = m
	return _mats[key]


func _solid(col: Color) -> StandardMaterial3D:
	var key := "s" + col.to_html(false)
	if not _mats.has(key):
		var m := StandardMaterial3D.new()
		m.albedo_color = col
		m.roughness = 0.5
		m.metallic = 0.2
		_mats[key] = m
	return _mats[key]


# ================================================================ geluid

func sound(id: String, pos: Vector3) -> void:
	if not _sounds.has(id):
		combat_sound(id, pos)
		return
	var a: AudioStreamPlayer3D = _pool_3d.pop_front()
	_pool_3d.append(a)
	a.stream = _sounds[id]
	a.pitch_scale = randf_range(0.94, 1.06)
	a.global_position = pos
	a.play()


func combat_sound(id: String, pos: Vector3) -> void:
	od.combat._play_sound(id, pos)


func sound_2d(id: String) -> void:
	var a: AudioStreamPlayer = _pool_2d.pop_front()
	_pool_2d.append(a)
	a.stream = _sounds[id]
	a.play()


func _make_sounds() -> void:
	_sounds["shotgun"] = _noise(0.35, 0.4, 60.0, 6.0)
	_sounds["rocket"] = _noise(0.4, 0.18, 95.0, 5.0)
	_sounds["boom"] = _noise(0.9, 0.12, 42.0, 4.5)
	_sounds["empty"] = _noise(0.04, 0.8, 300.0, 9.0)
	_sounds["switch"] = _noise(0.07, 0.5, 180.0, 8.0)
	_sounds["pickup"] = _tones([520.0, 780.0], 0.06)
	_sounds["mega"] = _tones([330.0, 495.0, 660.0, 990.0], 0.08)
	_sounds["power"] = _tones([220.0, 330.0, 440.0, 660.0, 880.0], 0.08)
	_sounds["power_up"] = _tones([660.0, 440.0, 660.0], 0.12)
	_sounds["frag"] = _tones([880.0], 0.09)
	_sounds["medal"] = _tones([660.0, 880.0, 1320.0], 0.09)
	_sounds["lead"] = _tones([440.0, 587.0, 880.0], 0.12)
	_sounds["behind"] = _tones([440.0, 330.0], 0.14)


func _wav(samples: PackedFloat32Array) -> AudioStreamWAV:
	var data := PackedByteArray()
	data.resize(samples.size() * 2)
	for i in samples.size():
		data.encode_s16(i * 2, int(clampf(samples[i], -1.0, 1.0) * 30000))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = 22050
	w.data = data
	return w


func _noise(dur: float, bright: float, thump: float, decay: float) -> AudioStreamWAV:
	var n := int(22050 * dur)
	var out := PackedFloat32Array()
	out.resize(n)
	var rng := RandomNumberGenerator.new()
	rng.seed = int(thump * 100)
	var lp := 0.0
	for i in n:
		var t := float(i) / n
		lp = lerpf(lp, rng.randf_range(-1.0, 1.0), bright)
		out[i] = (lp * (0.6 + 0.4 / bright * 0.4) + sin(TAU * thump * i / 22050.0 * (1.0 - t * 0.4)) * 0.7) \
			* exp(-t * decay) * minf(1.0, i / 40.0)
	return _wav(out)


func _tones(freqs: Array, each: float) -> AudioStreamWAV:
	var step := int(22050 * each)
	var out := PackedFloat32Array()
	out.resize(step * (freqs.size() + 2))
	for k in freqs.size():
		for i in step * 3:
			var at: int = k * step + i
			if at >= out.size():
				break
			var ph: float = TAU * freqs[k] * i / 22050.0
			out[at] += (sin(ph) + 0.3 * sin(ph * 2.0)) * exp(-3.5 * i / float(step)) * minf(1.0, i / 60.0) * 0.4
	return _wav(out)
