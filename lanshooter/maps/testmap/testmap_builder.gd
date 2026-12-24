@tool
extends Node3D
## Bouwt de grijze testmap uit een simpele lijst blokken.
##
## Waarom in code en niet met de hand in de editor? Zo kun je een blok
## toevoegen door één regel in BLOCKS te zetten, en het blijft licht:
## alleen boxen, 3 gedeelde materialen, geen textures van schijf.
## @tool = je ziet de map ook gewoon in de Godot-editor.
## De gegenereerde nodes worden NIET in de .tscn opgeslagen (geen owner).

const WALL_H := 6.0
const SIZE := 80.0  # vloer is SIZE x SIZE meter, midden op (0,0,0)

# Elk blok: [positie van het MIDDEN, grootte, materiaal]
# Materiaal: "floor", "wall" of "prop". Vloer bovenkant ligt op y = 0.
const BLOCKS := [
	# --- Dekking in het midden (1,2 m = hurkdekking, 2,5 m = staande dekking) ---
	[Vector3(0, 0.6, 0), Vector3(4, 1.2, 0.5), "prop"],
	[Vector3(-6, 1.25, 4), Vector3(0.5, 2.5, 5), "wall"],
	[Vector3(6, 1.25, -4), Vector3(0.5, 2.5, 5), "wall"],
	[Vector3(-3, 0.6, -8), Vector3(3, 1.2, 0.5), "prop"],
	[Vector3(3, 0.6, 8), Vector3(3, 1.2, 0.5), "prop"],

	# --- Kratten verspreid ---
	[Vector3(-12, 0.75, -2), Vector3(1.5, 1.5, 1.5), "prop"],
	[Vector3(-12, 0.75, -0.3), Vector3(1.5, 1.5, 1.5), "prop"],
	[Vector3(-12, 2.25, -1.1), Vector3(1.5, 1.5, 1.5), "prop"],
	[Vector3(12, 0.75, 2), Vector3(1.5, 1.5, 1.5), "prop"],
	[Vector3(12, 0.75, 0.3), Vector3(1.5, 1.5, 1.5), "prop"],
	[Vector3(13.6, 0.5, 1), Vector3(1, 1, 1), "prop"],
	[Vector3(-20, 1, 16), Vector3(2, 2, 2), "prop"],
	[Vector3(20, 1, -16), Vector3(2, 2, 2), "prop"],
	[Vector3(-24, 0.5, -20), Vector3(1, 1, 1), "prop"],
	[Vector3(24, 0.5, 20), Vector3(1, 1, 1), "prop"],

	# --- Gebouwtje A (west): 3 muren + dak, ingang aan de oostkant ---
	[Vector3(-26, 1.75, -6), Vector3(10, 3.5, 0.4), "wall"],
	[Vector3(-26, 1.75, 6), Vector3(10, 3.5, 0.4), "wall"],
	[Vector3(-31, 1.75, 0), Vector3(0.4, 3.5, 12.4), "wall"],
	[Vector3(-21, 1.75, -4), Vector3(0.4, 3.5, 4), "wall"],
	[Vector3(-21, 1.75, 4), Vector3(0.4, 3.5, 4), "wall"],
	[Vector3(-26, 3.6, 0), Vector3(10.4, 0.2, 12.4), "floor"],

	# --- Gebouwtje B (oost), gespiegeld ---
	[Vector3(26, 1.75, -6), Vector3(10, 3.5, 0.4), "wall"],
	[Vector3(26, 1.75, 6), Vector3(10, 3.5, 0.4), "wall"],
	[Vector3(31, 1.75, 0), Vector3(0.4, 3.5, 12.4), "wall"],
	[Vector3(21, 1.75, -4), Vector3(0.4, 3.5, 4), "wall"],
	[Vector3(21, 1.75, 4), Vector3(0.4, 3.5, 4), "wall"],
	[Vector3(26, 3.6, 0), Vector3(10.4, 0.2, 12.4), "floor"],

	# --- Uitkijkplatform noord (3 m hoog), bereikbaar via trap en helling ---
	[Vector3(0, 1.5, -28), Vector3(8, 3, 6), "wall"],

	# --- Springtest: hoogtes 0,5 / 1,0 / 1,5 m (1,0 m is het maximum) ---
	[Vector3(-30, 0.25, 26), Vector3(2, 0.5, 2), "prop"],
	[Vector3(-27, 0.5, 26), Vector3(2, 1.0, 2), "prop"],
	[Vector3(-24, 0.75, 26), Vector3(2, 1.5, 2), "prop"],

	# --- Gat-springtest: platforms 1 m hoog met gaten van 2, 3 en 4 m ---
	[Vector3(-10, 0.5, 30), Vector3(3, 1, 3), "prop"],
	[Vector3(-5, 0.5, 30), Vector3(3, 1, 3), "prop"],
	[Vector3(1, 0.5, 30), Vector3(3, 1, 3), "prop"],
	[Vector3(8, 0.5, 30), Vector3(3, 1, 3), "prop"],
	[Vector3(-12.75, 0.25, 30), Vector3(2.5, 0.5, 3), "prop"],  # opstapje
]

# Hellingen: [voet (midden onderkant van de lage kant), lengte, breedte, hoek in graden, richting (yaw graden), materiaal]
# Een helling loopt "omhoog" in de richting -Z van de yaw.
const RAMPS := [
	[Vector3(30, 0, 22), 8.0, 3.0, 15.0, 0.0, "prop"],
	[Vector3(25, 0, 22), 6.0, 3.0, 30.0, 0.0, "prop"],
	[Vector3(20, 0, 22), 5.0, 3.0, 45.0, 0.0, "prop"],   # net te lopen (max 46°)
	[Vector3(15, 0, 22), 4.0, 3.0, 55.0, 0.0, "prop"],   # te steil: je glijdt eraf
	# Helling naar het uitkijkplatform (oostkant), 3 m omhoog
	[Vector3(13, 0, -28), 9.5, 2.5, 18.5, 90.0, "prop"],
]

# Trappen: [voet, aantal treden, treehoogte, treediepte, breedte, richting (yaw graden)]
# Zichtbaar als treden, maar de botsing is een gladde helling: zo loopt
# de speler soepel omhoog zonder te blijven haken.
const STAIRS := [
	[Vector3(-2, 0, -18.25), 15, 0.2, 0.45, 2.0, 0.0],  # naar platform (zuidkant)
]

# Labels in de wereld: [positie, tekst]
const LABELS := [
	[Vector3(-30, 1.2, 27.2), "0,5 m"],
	[Vector3(-27, 1.7, 27.2), "1,0 m"],
	[Vector3(-24, 2.2, 27.2), "1,5 m"],
	[Vector3(-7.5, 1.8, 31.6), "2 m"],
	[Vector3(-2, 1.8, 31.6), "3 m"],
	[Vector3(4.5, 1.8, 31.6), "4 m"],
	[Vector3(30, 0.8, 23.6), "15°"],
	[Vector3(25, 0.8, 23.6), "30°"],
	[Vector3(20, 0.8, 23.6), "45°"],
	[Vector3(15, 0.8, 23.6), "55°"],
	[Vector3(0, 4.0, -25), "Uitkijk 3 m"],
]

var _materials := {}


func _ready() -> void:
	rebuild()


func rebuild() -> void:
	for c in get_children():
		if c.has_meta("generated"):
			c.queue_free()
	_make_materials()

	# Vloer en buitenmuren
	_add_box(Vector3(0, -0.5, 0), Vector3(SIZE, 1, SIZE), "floor")
	var h := SIZE / 2.0
	_add_box(Vector3(0, WALL_H / 2, -h - 0.5), Vector3(SIZE + 2, WALL_H, 1), "wall")
	_add_box(Vector3(0, WALL_H / 2, h + 0.5), Vector3(SIZE + 2, WALL_H, 1), "wall")
	_add_box(Vector3(-h - 0.5, WALL_H / 2, 0), Vector3(1, WALL_H, SIZE), "wall")
	_add_box(Vector3(h + 0.5, WALL_H / 2, 0), Vector3(1, WALL_H, SIZE), "wall")

	for b in BLOCKS:
		_add_box(b[0], b[1], b[2])
	for r in RAMPS:
		_add_ramp(r[0], r[1], r[2], r[3], r[4], r[5])
	for s in STAIRS:
		_add_stairs(s[0], s[1], s[2], s[3], s[4], s[5])
	for l in LABELS:
		_add_label(l[0], l[1])


func _make_materials() -> void:
	var grid := _grid_texture()
	_materials["floor"] = _mat(Color(0.55, 0.55, 0.56), grid)
	_materials["wall"] = _mat(Color(0.42, 0.42, 0.44), grid)
	_materials["prop"] = _mat(Color(0.68, 0.67, 0.64), grid)


func _mat(color: Color, tex: Texture2D) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	m.albedo_texture = tex
	m.roughness = 0.95
	m.metallic_specular = 0.2
	# Triplanar in wereldcoördinaten: raster van 1 m op elk blok, ongeacht de grootte.
	m.uv1_triplanar = true
	m.uv1_world_triplanar = true
	m.uv1_scale = Vector3(0.5, 0.5, 0.5)  # textuur = 2x2 tegels -> 1 tegel per meter
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	return m


## Kleine rastertextuur (64x64) in het geheugen: lichte lijnen om 1 m-tegels.
func _grid_texture() -> ImageTexture:
	var n := 64
	var img := Image.create(n, n, false, Image.FORMAT_RGB8)
	img.fill(Color(1, 1, 1))
	var line := Color(0.78, 0.78, 0.78)
	for i in n:
		for t in [0, 1, n / 2, n / 2 + 1]:
			img.set_pixel(i, t, line)
			img.set_pixel(t, i, line)
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)


func _add_box(center: Vector3, size: Vector3, mat: String, rot_basis := Basis.IDENTITY, collide := true) -> Node3D:
	var root: Node3D
	if collide:
		var body := StaticBody3D.new()
		var shape := CollisionShape3D.new()
		var box_shape := BoxShape3D.new()
		box_shape.size = size
		shape.shape = box_shape
		body.add_child(shape)
		root = body
	else:
		root = Node3D.new()
	var mesh_instance := MeshInstance3D.new()
	var mesh := BoxMesh.new()
	mesh.size = size
	mesh.material = _materials[mat]
	mesh_instance.mesh = mesh
	root.add_child(mesh_instance)
	root.transform = Transform3D(rot_basis, center)
	_adopt(root)
	return root


func _add_ramp(foot: Vector3, length: float, width: float, angle_deg: float, yaw_deg: float, mat: String) -> void:
	var thickness := 0.4
	var a := deg_to_rad(angle_deg)
	var yaw := Basis(Vector3.UP, deg_to_rad(yaw_deg))
	var tilt := Basis(Vector3.RIGHT, a)  # kantelt zodat -Z omhoog gaat
	var rb := yaw * tilt
	# Midden van het bovenvlak ligt halverwege de helling; schuif de box half dikte naar beneden.
	var up_dir := rb * Vector3(0, 0, -1)
	var normal := rb * Vector3.UP
	var center := foot + up_dir * (length / 2.0) - normal * (thickness / 2.0)
	_add_box(center, Vector3(width, thickness, length), mat, rb)


func _add_stairs(foot: Vector3, steps: int, rise: float, run: float, width: float, yaw_deg: float) -> void:
	var yaw := Basis(Vector3.UP, deg_to_rad(yaw_deg))
	var fwd := yaw * Vector3(0, 0, -1)
	# Zichtbare treden, zonder botsing
	for i in steps:
		var top := rise * (i + 1)
		var c := foot + fwd * (run * (i + 0.5)) + Vector3(0, top / 2.0, 0)
		_add_box(c, Vector3(width, top, run), "prop", yaw, false)
	# Onzichtbare gladde helling over de neuzen van de treden
	var total_rise := rise * steps
	var total_run := run * steps
	var length := sqrt(total_rise * total_rise + total_run * total_run)
	var a := atan2(total_rise, total_run)
	var rb := yaw * Basis(Vector3.RIGHT, a)
	var up_dir := rb * Vector3(0, 0, -1)
	var normal := rb * Vector3.UP
	var thickness := 0.2
	var center := foot + up_dir * (length / 2.0) - normal * (thickness / 2.0)
	var body := StaticBody3D.new()
	var shape := CollisionShape3D.new()
	var box_shape := BoxShape3D.new()
	box_shape.size = Vector3(width, thickness, length)
	shape.shape = box_shape
	body.add_child(shape)
	body.transform = Transform3D(rb, center)
	_adopt(body)


func _add_label(pos: Vector3, text: String) -> void:
	var l := Label3D.new()
	l.text = text
	l.position = pos
	l.font_size = 64
	l.pixel_size = 0.005
	l.billboard = BaseMaterial3D.BILLBOARD_FIXED_Y
	l.modulate = Color(0.15, 0.15, 0.15)
	l.outline_modulate = Color(1, 1, 1, 0.8)
	l.outline_size = 8
	_adopt(l)


func _adopt(n: Node) -> void:
	n.set_meta("generated", true)
	add_child(n)
