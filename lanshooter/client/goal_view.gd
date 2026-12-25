extends Node3D
## Alles van de doelen dat je in de wereld ziet en hoort: vermiste mensen,
## ophaalpunten, vlaggen en zones. De server stuurt 10x per seconde de lijst;
## hier wordt dat vloeiend getoond. Licht gehouden: geen extra lampen.

const R := preload("res://shared/goal_rules.gd")
const NEUTRAL := Color(0.8, 0.8, 0.75)
const FLAG_PARTS := 6

class Item:
	var id := 0
	var kind := 0
	var team := -1
	var state := 0
	var sub := 0
	var pos := Vector3.ZERO
	var yaw := 0.0
	var progress := 0.0
	var radius := 0.0
	var who := 0
	var mine := false
	var root: Node3D
	var model: CharacterModel
	var paint: StandardMaterial3D
	var cloth: Array[Node3D] = []
	var low := 0.0
	var sit := 0.0
	var speed := 0.0
	var next_call := 0.0
	var wave_until := 0.0

var goals: Node                    # net/goals.gd
var items: Array[Item] = []
var _by_id := {}
var _spare: Array[CharacterModel] = []   # modellen van geredde mensen, voor de volgende
var _voices: Array[AudioStreamWAV] = []
var _tunes := {}
var _pool: Array[AudioStreamPlayer3D] = []
var _tune_player: AudioStreamPlayer


func _ready() -> void:
	_tune_player = AudioStreamPlayer.new()
	_tune_player.volume_db = -9.0
	add_child(_tune_player)
	_tunes = {"info": _tones([660.0, 440.0], 0.11), "good": _tones([440.0, 587.0, 880.0], 0.1), "bad": _tones([440.0, 330.0], 0.14)}
	if goals.mode != R.RESCUE:
		return
	for pitch: float in [175.0, 235.0, 130.0]:
		_voices.append(_help(pitch))
	for i in 3:
		var a := AudioStreamPlayer3D.new()
		a.max_distance = R.CALL_RANGE
		a.unit_size = 5.0
		add_child(a)
		_pool.append(a)


func _exit_tree() -> void:
	for m in _spare:
		m.free()


func read(list: Array) -> void:
	var seen := {}
	var t: float = goals.now()
	for g in list:
		var i: Item = _by_id.get(g[0])
		seen[g[0]] = true
		if i == null:
			i = Item.new()
			i.id = g[0]
			i.kind = g[1]
			i.sub = g[4]
			i.pos = g[5]
			i.radius = g[8]
			i.next_call = t + randf_range(2.0, R.CALL_EVERY)
			_by_id[i.id] = i
			items.append(i)
			_build(i)
			i.root.position = i.pos
			i.root.rotation.y = g[6]
		if i.pos.distance_to(g[5]) > 3.0:
			i.root.position = g[5]   # vlag terug naar huis: niet door de map laten glijden
		i.team = g[2]
		i.state = g[3]
		i.pos = g[5]
		i.yaw = g[6]
		i.progress = g[7]
		i.who = g[9]
		i.mine = i.who == multiplayer.get_unique_id()
		if i.paint:
			i.paint.albedo_color = goals.game.TEAM_COLORS[i.team] if i.team >= 0 else NEUTRAL
	for i in items.duplicate():
		if seen.has(i.id):
			continue
		if i.model:
			i.root.remove_child(i.model)
			_spare.append(i.model)
		i.root.queue_free()
		_by_id.erase(i.id)
		items.erase(i)


# ================================================================ modellen

func _build(i: Item) -> void:
	i.root = Node3D.new()
	add_child(i.root)
	match i.kind:
		R.Kind.PERSON:
			if _spare.size() > 2:
				i.model = _spare.pop_front()
			else:
				i.model = CharacterModel.new()
				i.model.cast_shadows = true
				i.model.apply(_civilian(i.id))
			i.root.add_child(i.model)
			i.sit = 1.0 if i.sub == 0 else 0.0
			i.low = [0.0, 2.0, 1.0][i.sub]
		R.Kind.RESCUE:
			i.paint = _flat_paint()
			_ring(i, 0.1)
			for size in [Vector3(0.35, 0.02, 1.1), Vector3(1.1, 0.021, 0.35)]:
				_box(i.root, size, Vector3(0, 0.02, 0), i.paint)
		R.Kind.ZONE:
			i.paint = _flat_paint()
			_ring(i, 0.14)
		R.Kind.FLAG:
			_build_flag(i)


func _flat_paint() -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	return m


func _mesh(parent: Node3D, mesh: PrimitiveMesh, pos: Vector3, mat: Material) -> MeshInstance3D:
	mesh.material = mat
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.position = pos
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi)
	return mi


func _box(parent: Node3D, size: Vector3, pos: Vector3, mat: Material) -> MeshInstance3D:
	var b := BoxMesh.new()
	b.size = size
	return _mesh(parent, b, pos, mat)


func _cylinder(parent: Node3D, bottom: float, top: float, height: float, pos: Vector3, mat: Material) -> void:
	var c := CylinderMesh.new()
	c.bottom_radius = bottom
	c.top_radius = top
	c.height = height
	c.radial_segments = 14
	c.rings = 0
	_mesh(parent, c, pos, mat)


func _ring(i: Item, width: float) -> void:
	var t := TorusMesh.new()
	t.inner_radius = i.radius - width
	t.outer_radius = i.radius
	t.rings = 56
	t.ring_segments = 6
	_mesh(i.root, t, Vector3(0, 0.015, 0), i.paint).scale.y = 0.3


## Stok met een doek uit smalle banen, die elk iets verder draaien: zo golft hij.
func _build_flag(i: Item) -> void:
	var metal := StandardMaterial3D.new()
	metal.albedo_color = Color(0.55, 0.55, 0.52)
	metal.metallic = 0.6
	metal.roughness = 0.4
	_cylinder(i.root, 0.22, 0.18, 0.06, Vector3(0, 0.03, 0), metal)
	_cylinder(i.root, 0.022, 0.018, 2.2, Vector3(0, 1.15, 0), metal)
	var knob := SphereMesh.new()
	knob.radius = 0.04
	knob.height = 0.08
	knob.radial_segments = 10
	knob.rings = 5
	_mesh(i.root, knob, Vector3(0, 2.27, 0), metal)
	i.paint = StandardMaterial3D.new()
	i.paint.roughness = 0.9
	i.paint.emission_enabled = true          # ook in een donkere hoek te zien
	i.paint.emission_operator = BaseMaterial3D.EMISSION_OP_MULTIPLY
	i.paint.emission = Color(0.35, 0.35, 0.35)
	var parent := i.root
	var at := Vector3(0, 1.88, -0.02)
	for k in FLAG_PARTS:
		var hinge := Node3D.new()
		hinge.position = at
		parent.add_child(hinge)
		_box(hinge, Vector3(0.012, 0.62, 0.175), Vector3(0, 0, -0.085), i.paint)
		i.cloth.append(hinge)
		parent = hinge
		at = Vector3(0, 0, -0.17)


## Gewone kleren, bij iedereen dezelfde persoon (hangt alleen van het nummer af).
func _civilian(id: int) -> Dictionary:
	var rng := RandomNumberGenerator.new()
	rng.seed = id * 7919 + 13
	var d := {}
	for key in CharacterData.OPTIONS:
		d[key] = rng.randi() % CharacterData.option_count(key)
	for key in ["headgear", "eyewear", "pattern", "vest", "gloves", "kneepads"]:
		d[key] = 0
	d.shirt = 3 + rng.randi() % 4      # grijs, zwart, marine of licht: anders dan de uniformen
	d.pants = 1 + rng.randi() % 5
	return d


# ================================================================ elk frame

func _process(delta: float) -> void:
	var t: float = goals.now()
	for i in items:
		if i.kind == R.Kind.PERSON:
			_tick_person(i, t, delta)
		elif i.kind == R.Kind.FLAG:
			_tick_flag(i, t, delta)


func _tick_person(i: Item, t: float, delta: float) -> void:
	var f := 1.0 - exp(-14.0 * delta)
	var before := i.root.position
	i.root.position = before.lerp(i.pos, f)
	i.root.rotation.y = lerp_angle(i.root.rotation.y, i.yaw, f)
	var up := i.state == R.State.MOVING
	var left := i.state == R.State.DROPPED       # achtergelaten: op de hurken
	var low: float = 0.0 if up else (1.0 if left else [0.0, 2.0, 1.0][i.sub])
	i.low = move_toward(i.low, low, delta * 2.5)
	i.sit = move_toward(i.sit, 1.0 if i.sub == 0 and not up and not left else 0.0, delta * 2.5)
	var moved := (i.root.position - before) * Vector3(1, 0, 1)
	i.speed = lerpf(i.speed, minf(moved.length() / maxf(delta, 0.001), 8.0), minf(1.0, delta * 10.0))
	var waving := t < i.wave_until or i.state == R.State.FINDING
	i.model.animate(i.speed, true, delta)
	CharacterPose.apply(i.model, null, i.low, 0.0, 0.0, i.speed)
	CharacterPose.unarmed(i.model, i.sit, i.low, waving, t)
	if up or i.state == R.State.FINDING or t < i.next_call or goals.frozen():
		return
	i.next_call = t + R.CALL_EVERY * randf_range(0.75, 1.25)
	i.wave_until = t + 2.5
	var cam: Camera3D = goals.game.camera
	if cam and cam.global_position.distance_to(i.pos) < R.CALL_RANGE:
		var a: AudioStreamPlayer3D = _pool.pop_front()
		_pool.append(a)
		a.stream = _voices[i.id % _voices.size()]
		a.global_position = i.pos + Vector3.UP * 0.8
		a.play()


func _tick_flag(i: Item, t: float, delta: float) -> void:
	var carrier = goals.game.players.get(i.who) if i.state == R.State.MOVING else null
	var tilt := 0.0
	i.root.visible = true
	if carrier:
		# Op de rug van de drager, op zijn vloeiende plek
		var turn := Basis(Vector3.UP, carrier.rotation.y)
		i.root.position = carrier.global_position + turn * Vector3(0, 0.45, 0.24)
		i.root.basis = turn * Basis(Vector3.RIGHT, deg_to_rad(14.0)) * Basis(Vector3.UP, PI)
		i.root.visible = carrier != goals.game.local_player
	else:
		i.root.position = i.root.position.lerp(i.pos, 1.0 - exp(-14.0 * delta))
		tilt = deg_to_rad(38.0) if i.state == R.State.DROPPED else 0.0
		i.root.basis = Basis(Vector3.UP, i.yaw) * Basis(Vector3.RIGHT, tilt)
	var pace := 9.0 if carrier else 5.0
	for k in i.cloth.size():
		i.cloth[k].rotation.y = deg_to_rad(sin(t * pace - k * 0.9 + i.id) * (6.0 if k == 0 else 13.0))


# ================================================================ geluid

func jingle(team: int, mine: int) -> void:
	_tune_player.stream = _tunes["info" if team < 0 else ("good" if mine < 0 or team == mine else "bad")]
	_tune_player.play()


func _wav(seconds: float, value: Callable) -> AudioStreamWAV:
	var rate := 22050
	var data := PackedByteArray()
	data.resize(int(rate * seconds) * 2)
	for i in data.size() / 2:
		data.encode_s16(i * 2, int(clampf(value.call(float(i) / rate), -1.0, 1.0) * 30000))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = rate
	w.data = data
	return w


func _tones(list: Array, each: float) -> AudioStreamWAV:
	return _wav(list.size() * each + 0.12, func(t: float) -> float:
		var k := mini(int(t / each), list.size() - 1)
		var u := t - k * each
		return sin(TAU * list[k] * t) * minf(u * 200.0, 1.0) * exp(-u * 9.0) * 0.6)


## Roep om hulp: twee lettergrepen ("hal-lo") met de boventonen van een stem.
func _help(pitch: float) -> AudioStreamWAV:
	return _wav(0.95, func(t: float) -> float:
		var first := t < 0.42
		var u := t / 0.42 if first else (t - 0.42) / 0.53
		var env := clampf(u * 12.0, 0.0, 1.0) * clampf((1.0 - u) * 5.0, 0.0, 1.0)
		var hz := pitch * (1.1 + 0.15 * u if first else 1.3 - 0.35 * u)
		var v := 0.0
		for k in range(1, 8):
			var f := hz * k
			v += sin(TAU * f * t) * (exp(-pow((f - 700.0) / 260.0, 2.0)) + 0.6 * exp(-pow((f - 1200.0) / 300.0, 2.0)) + 0.25 / k)
		return v * 0.28 * env)
