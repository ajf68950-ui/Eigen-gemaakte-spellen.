extends SceneTree
## Maakt van de tussenbestanden (naar_godot.py) de gebakken map-scenes.
## godot --headless --path <project> -s tools/maps_bakken/maak_scene.gd -- <map-id>

const FOTO := "res://maps/common/foto/"
const UIT := "res://maps/baked/"
var _shaders := {}
var _mats := {}
var _bin: PackedByteArray
var _info: Dictionary


func _init() -> void:
	for id in OS.get_cmdline_user_args():
		_maak(id)
	quit()


func _floats(r: Array) -> PackedFloat32Array:
	return _bin.slice(int(r[0]), int(r[0]) + int(r[1])).to_float32_array()


func _maak(id: String) -> void:
	_mats.clear()
	_info = JSON.parse_string(FileAccess.get_file_as_string(UIT + "_tussen/" + id + ".json"))
	_bin = FileAccess.get_file_as_bytes(UIT + "_tussen/" + id + ".bin")
	var root := Node3D.new()
	root.name = "Beeld"
	var i := 0
	for h: Dictionary in _info["meshes"]:
		var def: Dictionary = _info["mats"][h["mat"]]
		var pos := _floats(h["pos"])
		var nor := _floats(h["nor"])
		var uv := _floats(h["uv"])
		var x := _floats(h["x"])
		var ix := _bin.slice(int(h["ix"][0]), int(h["ix"][0]) + int(h["ix"][1])).to_int32_array()
		var n := pos.size() / 3
		var v3 := PackedVector3Array(); v3.resize(n)
		var n3 := PackedVector3Array(); n3.resize(n)
		var u2 := PackedVector2Array(); u2.resize(n)
		var l2 := PackedVector2Array(); l2.resize(n)
		var c4 := PackedColorArray(); c4.resize(n)
		var lm: bool = h["part"] == "a"
		for k in n:
			v3[k] = Vector3(pos[k * 3], pos[k * 3 + 1], pos[k * 3 + 2])
			n3[k] = Vector3(nor[k * 3], nor[k * 3 + 1], nor[k * 3 + 2])
			u2[k] = Vector2(uv[k * 2], uv[k * 2 + 1])
			if lm: l2[k] = Vector2(x[k * 2], x[k * 2 + 1])
			else: c4[k] = Color(x[k * 3], x[k * 3 + 1], x[k * 3 + 2])
		var a := []
		a.resize(Mesh.ARRAY_MAX)
		a[Mesh.ARRAY_VERTEX] = v3
		a[Mesh.ARRAY_NORMAL] = n3
		a[Mesh.ARRAY_TEX_UV] = u2
		if lm: a[Mesh.ARRAY_TEX_UV2] = l2
		else: a[Mesh.ARRAY_COLOR] = c4
		a[Mesh.ARRAY_INDEX] = ix
		var st := SurfaceTool.new()
		st.create_from_arrays(a)
		if _heeft_normaal(def): st.generate_tangents()
		var mesh := st.commit()
		mesh.surface_set_material(0, _materiaal(id, h, def))
		var mi := MeshInstance3D.new()
		mi.name = "M%d_%s" % [i, h["mat"]]
		mi.mesh = mesh
		mi.layers = MapKit.INTERIOR_LAYER
		# Alleen muren, daken en containers werpen nog schaduw: op spelers, niet op de map zelf.
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if lm else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		mi.set_meta("tier", int(h["tier"]))
		root.add_child(mi)
		mi.owner = root
		i += 1
	if _info.get("schild") != null:
		var p := _floats(_info["schild"]["pos"])
		var pv := PackedVector3Array(); pv.resize(p.size() / 3)
		for k in pv.size(): pv[k] = Vector3(p[k * 3], p[k * 3 + 1], p[k * 3 + 2])
		var r: Array = _info["schild"]["ix"]
		var occ := ArrayOccluder3D.new()
		occ.set_arrays(pv, _bin.slice(int(r[0]), int(r[0]) + int(r[1])).to_int32_array())
		var oi := OccluderInstance3D.new()
		oi.name = "Schild"
		oi.occluder = occ
		root.add_child(oi)
		oi.owner = root
	_bewaar(root, UIT + id + "_beeld.scn")

	var body := StaticBody3D.new()
	body.name = "Collision"
	for b: Array in _info["boxes"]:
		var shape := BoxShape3D.new()
		shape.size = Vector3(b[12], b[13], b[14])
		var col := CollisionShape3D.new()
		col.shape = shape
		col.transform = Transform3D(Basis(Vector3(b[3], b[4], b[5]), Vector3(b[6], b[7], b[8]), Vector3(b[9], b[10], b[11])), Vector3(b[0], b[1], b[2]))
		body.add_child(col)
		col.owner = body
	print("[bakken] %s: %d meshes, %d materialen, %d botsvormen" % [id, i, _mats.size(), body.get_child_count()])
	_bewaar(body, UIT + id + "_botsing.scn")


func _bewaar(n: Node, pad: String) -> void:
	var ps := PackedScene.new()
	ps.pack(n)
	var err := ResourceSaver.save(ps, pad, ResourceSaver.FLAG_COMPRESS)
	if err != OK: push_error("Bewaren mislukt: " + pad)
	n.free()


func _tex(naam: String) -> Texture2D:
	for e in [".jpg", ".png"]:
		if ResourceLoader.exists(FOTO + naam + e): return load(FOTO + naam + e)
	return null


func _heeft_normaal(def: Dictionary) -> bool:
	return def["tex"] != "" and float(def["nrm"]) > 0.0 and not def["cut"] and _tex(def["tex"] + "_n") != null


func _shader(opties: Array) -> Shader:
	var naam := "gebakken_" + "_".join(opties).to_lower()
	if _shaders.has(naam): return _shaders[naam]
	var s := Shader.new()
	var modus := "unshaded, cull_disabled" if "UITGEKNIPT" in opties else "unshaded, cull_back"
	if "GLAS" in opties: modus = "unshaded, cull_disabled, blend_mix, depth_draw_never"
	var code := "shader_type spatial;\nrender_mode %s;\n" % modus
	for o in opties: code += "#define %s\n" % o
	s.code = code + "#include \"res://maps/common/gebakken.gdshaderinc\"\n"
	var pad := "res://maps/common/" + naam + ".gdshader"
	ResourceSaver.save(s, pad)
	s.take_over_path(pad)
	_shaders[naam] = s
	return s


func _lin(c: Array) -> Vector3:
	var k := Color(c[0], c[1], c[2]).srgb_to_linear()
	return Vector3(k.r, k.g, k.b)


func _materiaal(id: String, h: Dictionary, def: Dictionary) -> ShaderMaterial:
	var sleutel := "%s|%s|%d" % [h["mat"], h["part"], int(h["pano"])]
	if _mats.has(sleutel): return _mats[sleutel]
	var o := []
	if h["part"] == "a": o.append("LICHTKAART")
	var nrm := _heeft_normaal(def)
	if nrm: o.append("NORMAAL")
	if int(h["pano"]) >= 0 or def["glass"]: o.append("SPIEGEL")
	if def["cut"]: o.append("UITGEKNIPT")
	if def["glass"]: o.append("GLAS")
	if o.is_empty(): o.append("HOEKPUNT")
	var m := ShaderMaterial.new()
	m.shader = _shader(o)
	m.set_shader_parameter("tint", _lin(def["col"]))
	m.set_shader_parameter("ruw", def["rough"])
	m.set_shader_parameter("metaal", def["metal"])
	if def["tex"] != "": m.set_shader_parameter("kleur", _tex(def["tex"]))
	if nrm:
		m.set_shader_parameter("normaal", _tex(def["tex"] + "_n"))
		m.set_shader_parameter("normaal_sterkte", def["nrm"])
	if def["em"] != null: m.set_shader_parameter("gloed", _lin(def["em"][0]) * float(def["em"][1]))
	if "LICHTKAART" in o: m.set_shader_parameter("lichtkaart", load(UIT + id + "_licht.png"))
	if "SPIEGEL" in o:
		m.set_shader_parameter("spiegel", load(UIT + id + "_spiegel_" + _info["panos"][maxi(0, int(h["pano"]))] + ".png"))
		var g := _tex(def["tex"] + "_m") if def["tex"] != "" else null
		if g:
			m.set_shader_parameter("glad", g)
			m.set_shader_parameter("ruw", clampf(0.5 * float(def["rough"]) - 0.25, 0.0, 1.0))
	m.resource_name = h["mat"]
	_mats[sleutel] = m
	return m
