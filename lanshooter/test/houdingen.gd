extends SceneTree
## Controle van de houdingen, zonder netwerk:
##   godot --headless --path . --script res://test/houdingen.gd
## Met beeld erbij (schermafbeeldingen): zonder --headless en met -- --shots=/map

const POSES := [["staan", 0.0, 0.0], ["links", 0.0, -1.0], ["rechts", 0.0, 1.0], ["hurken", 1.0, 0.0],
	["hurken-rechts", 1.0, 1.0], ["bijna-liggen", 1.5, 0.0], ["liggen", 2.0, 0.0]]

var _bad := 0


func _initialize() -> void:
	_run()


func _check(ok: bool, text: String) -> void:
	if not ok:
		_bad += 1
		printerr("[houding] FOUT: " + text)


func _run() -> void:
	await process_frame
	var world := Node3D.new()
	root.add_child(world)
	_box(world, Vector3(0, -0.5, 0), Vector3(40, 1, 40))
	var models: Array[CharacterModel] = []
	var weapon_view: GDScript = load("res://player/weapon_view.gd")
	for i in POSES.size():
		var spot := Node3D.new()
		spot.position = Vector3((i - 3) * 1.6, 0, 0)
		spot.rotation.y = PI
		world.add_child(spot)
		var m := CharacterModel.new()
		spot.add_child(m)
		m.set_armband(Color(0.85, 0.25, 0.2))
		var gun: Node3D = weapon_view.new()
		gun.build("rifle", false)
		spot.add_child(gun)
		CharacterPose.apply(m, gun, POSES[i][1], POSES[i][2], 0.0, 0.0)
		models.append(m)
	await process_frame
	for i in models.size():
		_check_hits(models[i], POSES[i])
	var shots := ""
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="):
			shots = a.substr(8)
			await _photos(world, shots)
	await _check_movement(world)
	await _check_solo(world, shots)
	print("[houding] klaar, %d fouten" % _bad)
	quit(1 if _bad > 0 else 0)


## Schiet van alle kanten op hoofd, borst, heup en knie van het model.
func _check_hits(m: CharacterModel, pose: Array) -> void:
	var spot: Node3D = m.get_parent()
	var parts := [["hoofd", m._head.global_transform * Vector3(0, 0.12, 0), true],
		["borst", m._torso.global_transform * Vector3(0, 1.22, 0), false],
		["heup", m._torso.global_transform * Vector3(0, 0.93, 0), false],
		["linkerknie", m._knee_l.global_position, false],
		["rechterknie", m._knee_r.global_position, false]]
	for part in parts:
		for side in [Vector3.FORWARD, Vector3.LEFT, Vector3.RIGHT, Vector3.BACK, Vector3.UP]:
			if side == Vector3.UP and not part[2]:
				continue
			var p: Vector3 = part[1]
			var res := BodyPose.hit(p + side * 5.0, p - side * 5.0, spot.global_position, spot.rotation.y, pose[1], pose[2])
			var ok: bool = not res.is_empty() and (res[1] == part[2] or (not part[2] and pose[1] > 1.2))
			_check(ok, "%s: %s vanaf %s: %s, punt %s" % [pose[0], part[0], side, res, p - spot.global_position])


func _photos(world: Node3D, dir: String) -> void:
	DirAccess.make_dir_recursive_absolute(dir)
	var sun := DirectionalLight3D.new()
	sun.rotation = Vector3(-0.9, 0.6, 0)
	sun.shadow_enabled = true
	world.add_child(sun)
	var env := WorldEnvironment.new()
	env.environment = Environment.new()
	env.environment.background_mode = Environment.BG_COLOR
	env.environment.background_color = Color(0.6, 0.7, 0.8)
	env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.environment.ambient_light_color = Color(0.6, 0.6, 0.6)
	world.add_child(env)
	var cam := Camera3D.new()
	cam.fov = 45
	world.add_child(cam)
	cam.make_current()
	for v in [["voor", Vector3(0, 1.8, 9.0), Vector3(0, 0.8, 0)], ["schuin", Vector3(-6, 2.2, 6), Vector3(0, 0.8, 0)],
			["liggen", Vector3(6.6, 0.9, 2.6), Vector3(4.6, 0.3, -0.3)], ["hurken", Vector3(2.6, 1.3, 2.8), Vector3(0.8, 0.8, 0)]]:
		cam.look_at_from_position(v[1], v[2])
		await process_frame
		await process_frame
		root.get_texture().get_image().save_png(dir.path_join("houding-%s.png" % v[0]))


## Een echte speler laten hurken, liggen, leunen en onder iets door kruipen.
func _check_movement(world: Node3D) -> void:
	var p := preload("res://net/net_player.gd").new()
	p.setup(1, "Test", 0, Color.RED, false)
	world.add_child(p)
	p.global_position = Vector3(0, 0.05, 12)
	_box(world, Vector3(1.0, 1.0, 12), Vector3(1.0, 2.0, 4.0))      # muur rechts op 0,5 m
	_box(world, Vector3(0, 1.5, 5), Vector3(4, 1.4, 2))             # plaat op 0,8 m hoogte
	_box(world, Vector3(0, 1.0, 14.2), Vector3(6, 2.0, 0.4))        # muur achter op 2 m
	await _sim(p, 0.5)
	p.in_lean = -1.0
	await _sim(p, 0.5)
	_check(is_equal_approx(p.lean, -1.0) and p.head.position.x < -0.35, "leunt niet naar links: %s" % p.head.position)
	p.in_lean = 1.0
	await _sim(p, 0.8)
	_check(p.lean < 0.9 and p.head.position.x < 0.35, "leunt door de muur: %s" % p.head.position)
	p.in_lean = 0.0
	p.in_stance = BodyPose.CROUCH
	await _sim(p, 0.6)
	_check(is_equal_approx(p.low, 1.0) and absf(p.head.position.y - 1.2) < 0.01, "hurkt niet: %s" % p.low)
	p.in_stance = BodyPose.PRONE
	await _sim(p, 1.0)
	_check(is_equal_approx(p.low, 2.0), "ligt niet: %s" % p.low)
	p.in_move = Vector2(0, -1)
	await _sim(p, 7.6)
	p.in_move = Vector2.ZERO
	_check(absf(p.global_position.z - 5.0) < 1.0, "kruipt niet onder de plaat door: %s" % p.global_position)
	p.in_stance = BodyPose.STAND
	await _sim(p, 0.8)
	_check(p.stance == BodyPose.PRONE, "staat op door de plaat heen")
	p.in_move = Vector2(0, -1)
	await _sim(p, 3.0)
	p.in_move = Vector2.ZERO
	await _sim(p, 1.0)
	_check(p.stance == BodyPose.STAND and is_equal_approx(p.low, 0.0), "staat niet op na de plaat: %s" % p.global_position)
	p.in_jump = true
	await _sim(p, 0.25)
	p.in_jump = false
	_check(p.global_position.y > 0.4, "springt niet: %s" % p.global_position)
	# Met de rug vlak voor een muur gaan liggen: vooruit schuiven
	p.global_position = Vector3(-2, 0.05, 13.6)
	p.velocity = Vector3.ZERO
	await _sim(p, 0.3)
	p.in_stance = BodyPose.PRONE
	await _sim(p, 1.2)
	_check(p.stance == BodyPose.PRONE and p.body.room_behind(p.yaw) > BodyPose.PRONE_BEHIND - 0.05, "benen door de muur: %s" % p.body.room_behind(p.yaw))


## Dezelfde houdingen bij de speler die alleen rondloopt, via echte toetsen.
func _check_solo(world: Node3D, shots: String) -> void:
	var p: Player = load("res://player/player.tscn").instantiate()
	p.position = Vector3(8, 0.05, 8)
	world.add_child(p)
	p.set_third_person(true, false)
	await _wait(0.4)
	for step in [["liggen", KEY_Z, 2.0, 0.0], ["opstaan", KEY_SPACE, 0.0, 0.0], ["hurken", KEY_CTRL, 1.0, 0.0],
			["links", KEY_Q, 0.0, -1.0], ["rechts", KEY_E, 0.0, 1.0]]:
		_key(step[1], true)
		await _wait(1.2)
		_check(absf(p.body.low - step[2]) < 0.01 and absf(p.body.lean - step[3]) < 0.01,
			"alleen rondlopen, %s: low %.2f lean %.2f" % [step[0], p.body.low, p.body.lean])
		_check(p.global_position.y < 0.1, "%s: springt mee" % step[0])
		if shots != "":
			await process_frame
			root.get_texture().get_image().save_png(shots.path_join("solo-%s.png" % step[0]))
		_key(step[1], false)
		await _wait(0.5)
	p.queue_free()


func _key(code: Key, down: bool) -> void:
	var ev := InputEventKey.new()
	ev.physical_keycode = code
	ev.keycode = code
	ev.pressed = down
	Input.parse_input_event(ev)


func _wait(seconds: float) -> void:
	for i in int(seconds * 60.0):
		await physics_frame


func _sim(p: Node, seconds: float) -> void:
	for i in int(seconds * 60.0):
		await physics_frame
		p.simulate(1.0 / 60.0)


func _box(parent: Node3D, pos: Vector3, size: Vector3) -> void:
	var b := StaticBody3D.new()
	b.position = pos
	var c := CollisionShape3D.new()
	var s := BoxShape3D.new()
	s.size = size
	c.shape = s
	b.add_child(c)
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	b.add_child(mi)
	parent.add_child(b)
