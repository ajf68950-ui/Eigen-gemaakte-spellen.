extends Node3D
## Gedeelde spelwereld. Draait zowel op de dedicated server (de baas) als op
## elke client. De root-node heet altijd "Game" zodat RPC's aan beide kanten
## hetzelfde pad (/root/Game) hebben.

const NetPlayer := preload("res://net/net_player.gd")
const SPECTATOR := -1
const DEFAULT_TEAM_NAMES := ["Team 1", "Team 2"]
const TEAM_NAME_MAX := 24

## Teamnamen. Standaard "Team 1" en "Team 2". Een speler mag de naam van zijn
## eigen team kiezen zolang die nog standaard is (GOK: voorkomt heen-en-weer
## hernoemen). Een admin kan altijd een naam toewijzen via admin_set_team_name().
var team_names: Array = DEFAULT_TEAM_NAMES.duplicate()
const TEAM_COLORS := [Color(0.85, 0.25, 0.2), Color(0.25, 0.45, 0.95)]
const MOUSE_SENS := 0.0025
const PAD_LOOK_SPEED := 3.0
const SPECTATOR_SPEED := 12.0

## Map: "dagbesteding" (standaard) of "arena" (oude testarena) of "ziekenhuis". Server kiest
## via "-- --map=..." of omgevingsvariabele LANSHOOTER_MAP; clients krijgen
## de keuze van de server door.
var map_id := ""
var _spawns := [[], []]     # per team: lijst Marker3D's uit de map
var _spawn_next := [0, 0]   # per team: volgende spawnplek (om de beurt)
var _spectator_cam: Node3D

var players := {}       # peer_id -> NetPlayer
var infos := {}         # peer_id -> {"name": String, "team": int}  (team -1 = spectator)
var ready_peers := {}   # server: peers die de wereld geladen hebben

var overdrive: Node
var goals: Node           # net/goals.gd: Redding, Vlaggenroof, Zones en Laatste Team
var _tick := 0
var _snap_timer := 0.0
var _status_timer := 0.0
var _visuals := true

# Client
var local_player: NetPlayer
var camera: Camera3D
var my_team := SPECTATOR
var _input_seq := 0
var stance: Node          # net/stance.gd: hurken, liggen en leunen
var _models := {}   # peer_id -> CharacterModel, hergebruikt bij respawn (bouwen kost tijd)
var _yaw := 0.0
var _pitch := 0.0
var _bot_t := 0.0
var _log_timer := 0.0
var _hud: Label


func _ready() -> void:
	_visuals = DisplayServer.get_name() != "headless"
	# Teamkeuze, wapens en schieten (net/combat.gd). Eerst toevoegen, zodat
	# /root/Game/Combat bestaat voordat er RPC's binnenkomen.
	var combat: Node = preload("res://net/combat.gd").new()
	combat.name = "Combat"
	add_child(combat)
	stance = preload("res://net/stance.gd").new()
	stance.name = "Stance"
	add_child(stance)
	# Spelmodus Overdrive (net/overdrive.gd); doet niets in de teammodus.
	overdrive = preload("res://net/overdrive.gd").new()
	overdrive.name = "Overdrive"
	add_child(overdrive)
	goals = preload("res://net/goals.gd").new()
	goals.name = "Goals"
	add_child(goals)
	if Network.is_server:
		var args := Network.parse_args()
		_load_map(str(Network.setting(args, "map", "LANSHOOTER_MAP", GameConfig.DEFAULT_MAP)))
		multiplayer.peer_disconnected.connect(_on_peer_disconnected)
		# Vooraf ingestelde namen (Docker: LANSHOOTER_TEAM1 / LANSHOOTER_TEAM2)
		for t in 2:
			var preset := OS.get_environment("LANSHOOTER_TEAM%d" % (t + 1))
			if preset != "":
				team_names[t] = _clean_team_name(preset, t)
		print("[server] map '%s' geladen, wacht op spelers" % map_id)
	else:
		multiplayer.server_disconnected.connect(_on_server_lost)
		_setup_client_view()
		client_ready.rpc_id(1, Network.player_name, Network.want_spectator)
		if Network.wanted_team_name != "":
			request_team_name.rpc_id(1, Network.wanted_team_name)


func _physics_process(delta: float) -> void:
	if Network.is_server:
		_server_tick(delta)
	else:
		_client_tick(delta)


func _process(delta: float) -> void:
	if Network.is_server:
		return
	var now := Time.get_ticks_msec() / 1000.0
	for id in players:
		var p = players[id]
		if p != local_player:
			p.interpolate(now, delta)
	if local_player == null and camera and not $Combat.is_menu_open():
		_spectator_fly(delta)
	_update_hud()


# ---------------------------------------------------------------- server

@rpc("any_peer", "call_remote", "reliable")
func client_ready(pname: String, _spectator: bool) -> void:
	if not Network.is_server:
		return
	var id := multiplayer.get_remote_sender_id()
	if ready_peers.has(id):
		return
	pname = _clean_name(pname, id)
	# Iedereen begint als toekijker; de speler kiest zelf team + wapen in het
	# pre-match scherm (Combat.request_team / request_loadout).
	var team := SPECTATOR
	infos[id] = {"name": pname, "team": team}
	ready_peers[id] = true
	set_map.rpc_id(id, map_id)   # eerst de map, daarna pas spelers
	set_team_names.rpc_id(id, team_names)
	overdrive.greet(id)
	goals.greet(id)
	stance.greet(id)

	# Nieuwe peer krijgt eerst iedereen die er al is.
	for other in infos:
		if other != id:
			spawn_remote.rpc_id(id, other, infos[other].name, infos[other].team, _pos_of(other))
			if players.has(other) and not overdrive.on:   # anders loopt die speler zonder wapen
				$Combat.spawned.rpc_id(id, other, $Combat.loadout.get(other, Weapons.DEFAULT), $Combat.health[other])

	var pos := Vector3.ZERO
	if team != SPECTATOR:
		pos = _spawn_point(team)
		_create_player(id, pname, team, pos)
	for peer in ready_peers:
		spawn_remote.rpc_id(peer, id, pname, team, pos)
	print("[server] %s (peer %d) doet mee als %s" % [pname, id, _team_label(team)])


@rpc("any_peer", "call_remote", "unreliable_ordered")
func submit_input(seq: int, move: Vector2, yaw: float, pitch: float, jump: bool) -> void:
	if not Network.is_server:
		return
	var p = players.get(multiplayer.get_remote_sender_id())
	if p == null or seq <= p.last_input_seq:
		return   # spectator, onbekend of oud pakketje
	p.last_input_seq = seq
	p.in_move = move.limit_length(1.0)   # niet vertrouwen op de client
	p.yaw = wrapf(yaw, -PI, PI)
	p.pitch = clampf(pitch, -1.5, 1.5)
	p.in_jump = jump


func _server_tick(delta: float) -> void:
	for id in players:
		players[id].simulate(delta)
	_snap_timer += delta
	if _snap_timer >= 1.0 / Network.SNAPSHOT_RATE:
		_snap_timer -= 1.0 / Network.SNAPSHOT_RATE
		_tick += 1
		var states := []
		for id in players:
			var p = players[id]
			states.append([id, p.global_position, p.yaw, p.pitch, p.last_input_seq])
		for peer in ready_peers:
			receive_snapshot.rpc_id(peer, _tick, states)
	_status_timer += delta
	if _status_timer >= 10.0:
		_status_timer = 0.0
		var counts := [0, 0, 0]
		for id in infos:
			var t: int = infos[id].team
			counts[2 if t == SPECTATOR else t] += 1
		print("[server] %s %d - %s %d - spectators %d" % [team_names[0], counts[0], team_names[1], counts[1], counts[2]])


func _on_peer_disconnected(id: int) -> void:
	if not infos.has(id):
		return
	print("[server] %s (peer %d) is weg" % [infos[id].name, id])
	infos.erase(id)
	ready_peers.erase(id)
	stance.forget(id)
	_remove_player(id)
	for peer in ready_peers:
		despawn_remote.rpc_id(peer, id)


## Speler vraagt een eigen naam voor zijn team.
@rpc("any_peer", "call_remote", "reliable")
func request_team_name(new_name: String) -> void:
	if not Network.is_server:
		return
	var id := multiplayer.get_remote_sender_id()
	if not infos.has(id) or infos[id].team == SPECTATOR:
		return
	var t: int = infos[id].team
	if team_names[t] != DEFAULT_TEAM_NAMES[t]:
		print("[server] %s wil team hernoemen, maar het heeft al een naam" % infos[id].name)
		return
	_apply_team_name(t, new_name, infos[id].name)


## Voor het admin panel (later): wijst altijd een naam toe, ook als het team al
## een naam heeft. Lege naam = terug naar standaard.
func admin_set_team_name(team: int, new_name: String) -> void:
	if Network.is_server and team >= 0 and team < 2:
		_apply_team_name(team, new_name, "admin")


func _apply_team_name(t: int, new_name: String, by: String) -> void:
	team_names[t] = _clean_team_name(new_name, t)
	print("[server] team %d heet nu '%s' (door %s)" % [t + 1, team_names[t], by])
	for peer in ready_peers:
		set_team_names.rpc_id(peer, team_names)


func _clean_team_name(n: String, t: int) -> String:
	n = n.strip_edges().left(TEAM_NAME_MAX)
	return n if n != "" else DEFAULT_TEAM_NAMES[t]


func _pick_team() -> int:
	var c := [0, 0]
	for id in infos:
		if infos[id].team >= 0:
			c[infos[id].team] += 1
	if c[0] >= Network.MAX_PER_TEAM and c[1] >= Network.MAX_PER_TEAM:
		return SPECTATOR   # teams vol: toekijken
	return 0 if c[0] <= c[1] else 1


func _clean_name(pname: String, id: int) -> String:
	pname = pname.strip_edges().left(20)
	return pname if pname != "" else "Speler%d" % id


func _pos_of(id: int) -> Vector3:
	return players[id].global_position if players.has(id) else Vector3.ZERO


# ---------------------------------------------------------------- client

@rpc("authority", "call_remote", "reliable")
func spawn_remote(id: int, pname: String, team: int, pos: Vector3) -> void:
	infos[id] = {"name": pname, "team": team}
	var mine := id == multiplayer.get_unique_id()
	if mine:
		my_team = team
	if team == SPECTATOR or players.has(id):
		return
	var p = _create_player(id, pname, team, pos)
	if mine:
		local_player = p
		p.is_local = true
		stance.input.reset()
		camera.reparent(p.head, false)
		camera.transform = Transform3D.IDENTITY
		_yaw = _spawn_yaw_near(pos, team)
		_pitch = 0.0
	else:
		if _visuals:
			p.wear(_model_for(id))
		p.push_snapshot(Time.get_ticks_msec() / 1000.0, pos, 0.0)


@rpc("authority", "call_remote", "reliable")
func set_map(id: String) -> void:
	if map_id == "":
		_load_map(id)


@rpc("authority", "call_remote", "reliable")
func set_team_names(names: Array) -> void:
	team_names = names


@rpc("authority", "call_remote", "reliable")
func despawn_remote(id: int) -> void:
	infos.erase(id)
	_remove_player(id)
	if _models.has(id):
		_models[id].queue_free()
		_models.erase(id)


@rpc("authority", "call_remote", "unreliable_ordered")
func receive_snapshot(_server_tick: int, states: Array) -> void:
	var now := Time.get_ticks_msec() / 1000.0
	for s in states:
		var p = players.get(s[0])
		if p == null:
			continue
		if p == local_player:
			# Eenvoudige correctie van onze voorspelling (GOK: goed genoeg op LAN;
			# later echte reconciliatie met input-replay).
			if overdrive.on:
				overdrive.reconcile(p, s[1], s[4])   # nauwkeuriger, nodig bij hoge snelheid
				continue
			var err: Vector3 = s[1] - p.global_position
			if err.length() > 2.0:
				p.global_position = s[1]
			elif err.length() > 0.05:
				p.global_position += err * 0.1
		else:
			p.push_snapshot(now, s[1], s[2], s[3])


func _client_tick(delta: float) -> void:
	if local_player == null:
		return
	var move := Vector2.ZERO
	var jump := false
	if Network.bot_mode and overdrive.on:
		move = overdrive.bot_move(delta)
		jump = overdrive.bot_jump()
	elif Network.bot_mode:
		_bot_t += delta
		move = Vector2(0.0, -1.0)
		_yaw = wrapf(_bot_t * 0.8, -PI, PI)   # loopt rondjes
		jump = int(_bot_t) % 5 == 0
		if Network.bot_stances:
			move = Vector2.ZERO if fmod(_bot_t, 3.0) < 1.5 else move
		_log_timer += delta
		if _log_timer >= 2.0:
			_log_timer = 0.0
			_bot_log()
	else:
		move = _read_move()
		jump = Input.is_physical_key_pressed(KEY_SPACE) or Input.is_joy_button_pressed(0, JOY_BUTTON_A)
		if $Combat.is_menu_open():
			move = Vector2.ZERO   # in het team/wapen-scherm niet lopen
			jump = false
		else:
			_pad_look(delta)
	_input_seq += 1
	jump = stance.client_step(local_player, delta, jump, not Network.bot_mode and $Combat.is_menu_open())
	_pitch = local_player.body.limit_pitch(_pitch, 1.5)
	if not local_player.body.can_turn(_yaw):
		_yaw = local_player.yaw   # benen zouden door de muur gaan
	local_player.in_move = move
	local_player.in_jump = jump
	local_player.yaw = _yaw
	local_player.pitch = _pitch
	if (overdrive.on and overdrive.pause_until > 0.0) or goals.frozen():
		local_player.in_move = Vector2.ZERO   # eindstand in beeld
		local_player.in_jump = false
	local_player.simulate(delta)   # voorspelling, zodat het direct voelt
	if overdrive.on:
		overdrive.remember(_input_seq, local_player.global_position)
	local_player.head.rotation.x = _pitch
	camera.rotation.z = -deg_to_rad(BodyPose.LEAN_ROLL) * BodyPose.lean_now(local_player.low, local_player.lean)
	submit_input.rpc_id(1, _input_seq, move, _yaw, _pitch, jump)


## Soldaat voor een andere speler, met een armband in de teamkleur.
func _model_for(id: int) -> CharacterModel:
	var m: CharacterModel = _models.get(id)
	if m == null:
		m = CharacterModel.new()
		m.cast_shadows = true
		m.apply(infos[id].get("character", {}))
		_models[id] = m
	var team: int = infos[id].team
	m.set_armband(OverdriveRules.color_of(id) if overdrive.on else TEAM_COLORS[team])
	return m


func _unhandled_input(event: InputEvent) -> void:
	if Network.is_server:
		return
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		_yaw = wrapf(_yaw - event.relative.x * MOUSE_SENS, -PI, PI)
		_pitch = clampf(_pitch - event.relative.y * MOUSE_SENS, -1.5, 1.5)
		if local_player == null and camera:
			camera.rotation = Vector3(_pitch, _yaw, 0.0)
	elif event is InputEventMouseButton and event.pressed:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	elif event is InputEventKey and event.pressed and event.physical_keycode == KEY_ESCAPE:
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE


## TODO: overstappen op de input-acties uit project.godot zodra die er zijn.
func _read_move() -> Vector2:
	var v := Vector2(
		float(Input.is_physical_key_pressed(KEY_D)) - float(Input.is_physical_key_pressed(KEY_A)),
		float(Input.is_physical_key_pressed(KEY_S)) - float(Input.is_physical_key_pressed(KEY_W)))
	var pad := Vector2(Input.get_joy_axis(0, JOY_AXIS_LEFT_X), Input.get_joy_axis(0, JOY_AXIS_LEFT_Y))
	if pad.length() > 0.2:
		v += pad
	return v.limit_length(1.0)


func _pad_look(delta: float) -> void:
	var look := Vector2(Input.get_joy_axis(0, JOY_AXIS_RIGHT_X), Input.get_joy_axis(0, JOY_AXIS_RIGHT_Y))
	if look.length() > 0.2:
		_yaw = wrapf(_yaw - look.x * PAD_LOOK_SPEED * delta, -PI, PI)
		_pitch = clampf(_pitch - look.y * PAD_LOOK_SPEED * delta, -1.5, 1.5)


func _spectator_fly(delta: float) -> void:
	var m := _read_move()
	var up := float(Input.is_physical_key_pressed(KEY_SPACE)) - float(Input.is_physical_key_pressed(KEY_CTRL))
	_pad_look(delta)
	camera.rotation = Vector3(_pitch, _yaw, 0.0)
	camera.position += camera.global_basis * Vector3(m.x, up, m.y) * SPECTATOR_SPEED * delta


func _bot_log() -> void:
	var parts := []
	for id in players:
		if players[id] != local_player:
			var p: Vector3 = players[id].global_position
			parts.append("%s@(%.1f,%.1f,%.1f)" % [infos[id].name, p.x, p.y, p.z])
	var me: Vector3 = local_player.global_position
	print("[%s] ik@(%.1f,%.1f,%.1f) zie %d: %s" % [Network.player_name, me.x, me.y, me.z, parts.size(), ", ".join(parts)])


func _setup_client_view() -> void:
	camera = Camera3D.new()
	camera.name = "Camera"
	camera.fov = 80
	camera.position = Vector3(0, 12, 25)   # startpositie voor spectators
	_pitch = -0.4
	camera.rotation = Vector3(_pitch, 0, 0)
	add_child(camera)
	camera.make_current()
	_hud = Label.new()
	_hud.position = Vector2(12, 8)
	var layer := CanvasLayer.new()
	layer.add_child(_hud)
	add_child(layer)


func _update_hud() -> void:
	if _hud == null:
		return
	_hud.visible = not overdrive.on and not goals.on   # die hebben een eigen scherm
	_hud.text = "%s | %s | spelers: %d | ping: %d ms\nKlik = muis vast, Esc = los" % [
		Network.player_name, _team_label(my_team), players.size(), Network.get_ping_ms()]
	if local_player and stance.active:
		_hud.text += "\nCtrl/C = hurken, Z = liggen, Q/E = om de hoek kijken, spatie = springen of opstaan"
	if local_player and local_player.stance != BodyPose.STAND:
		_hud.text += "\n" + ("Liggend" if local_player.stance == BodyPose.PRONE else "Gehurkt")


func _on_server_lost() -> void:
	print("[client] verbinding met server verloren")
	Network.leave()
	get_tree().change_scene_to_file("res://net/join_test.tscn")


# ---------------------------------------------------------------- gedeeld

func _create_player(id: int, pname: String, team: int, pos: Vector3) -> NetPlayer:
	var p := NetPlayer.new()
	var color: Color = OverdriveRules.color_of(id) if overdrive.on else TEAM_COLORS[team]
	p.overdrive = overdrive.on
	p.setup(id, pname, team, color, _visuals)
	add_child(p)
	p.global_position = pos
	p.yaw = _spawn_yaw_near(pos, team)   # kijk zoals de spawnplek wijst
	players[id] = p
	return p


func _remove_player(id: int) -> void:
	if players.has(id):
		if players[id] == local_player:
			local_player = null
		if players[id].model:
			players[id].remove_child(players[id].model)   # bewaren voor de respawn
			players[id].model = null
		players[id].queue_free()
		players.erase(id)


func _team_label(team: int) -> String:
	return "spectator" if team == SPECTATOR else str(team_names[team])


func _spawn_point(team: int) -> Vector3:
	var list: Array = _spawns[team]
	if not list.is_empty():
		# Om de beurt: bij 12 spelers en 12 plekken staat niemand op een ander.
		var m: Node3D = list[_spawn_next[team] % list.size()]
		_spawn_next[team] += 1
		return m.global_position + Vector3(0, 0.05, 0)
	var z := -20.0 if team == 0 else 20.0
	return Vector3(randf_range(-8.0, 8.0), 1.0, z + randf_range(-2.0, 2.0))


## Kijkrichting van de spawnplek die het dichtst bij pos ligt.
func _spawn_yaw_near(pos: Vector3, team: int) -> float:
	var best := INF
	var yaw := PI if team == 0 else 0.0
	if team < 0 or team > 1:
		return yaw
	for m in _spawns[team]:
		var d: float = (m as Node3D).global_position.distance_squared_to(pos)
		if d < best:
			best = d
			yaw = (m as Node3D).global_rotation.y
	return yaw


## Laadt een map uit GameConfig.MAPS. Onbekend of "arena" = oude testarena.
func _load_map(id: String) -> void:
	map_id = id
	var info: Dictionary = GameConfig.MAPS.get(id, {})
	var path: String = info.get("world", "")
	if path == "" or not ResourceLoader.exists(path):
		if id != "arena":
			push_warning("Map '%s' onbekend, testarena wordt gebruikt" % id)
		map_id = "arena"
		_build_test_arena()
		return
	var world: Node3D = load(path).instantiate()
	world.name = "Map"
	if not _visuals:
		# Server zonder scherm: licht en lucht overslaan.
		for n in ["WorldEnvironment", "Sun"]:
			var c := world.get_node_or_null(n)
			if c:
				world.remove_child(c)
				c.free()
	add_child(world)
	move_child(world, 0)
	for m in world.find_children("*", "Marker3D", true, false):
		if m.is_in_group("spawn_a"):
			_spawns[0].append(m)
		elif m.is_in_group("spawn_b"):
			_spawns[1].append(m)
	_spectator_cam = world.get_node_or_null("SpectatorCam")
	if camera and _spectator_cam and local_player == null:
		camera.global_transform = _spectator_cam.global_transform
		_pitch = _spectator_cam.global_rotation.x
		_yaw = _spectator_cam.global_rotation.y
	print("[game] map '%s': %d + %d spawnplekken" % [map_id, _spawns[0].size(), _spawns[1].size()])


## Tijdelijke testarena (vloer + kratten). Wordt vervangen door de echte
## mappen uit maps/ zodra die er zijn.
func _build_test_arena() -> void:
	_add_box(Vector3(0, -0.5, 0), Vector3(60, 1, 60), Color(0.35, 0.4, 0.35))
	var crates := [Vector3(0, 1, 0), Vector3(-6, 0.75, -8), Vector3(6, 0.75, 8),
		Vector3(-10, 0.75, 6), Vector3(10, 0.75, -6)]
	for c in crates:
		_add_box(c, Vector3(2, c.y * 2, 2), Color(0.55, 0.42, 0.25))
	if _visuals:
		var sun := DirectionalLight3D.new()
		sun.rotation = Vector3(-0.9, 0.5, 0)
		add_child(sun)
		var env := WorldEnvironment.new()
		env.environment = Environment.new()
		env.environment.background_mode = Environment.BG_COLOR
		env.environment.background_color = Color(0.55, 0.7, 0.85)
		env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
		env.environment.ambient_light_color = Color(0.6, 0.6, 0.6)
		add_child(env)


func _add_box(pos: Vector3, size: Vector3, color: Color) -> void:
	var body := StaticBody3D.new()
	body.position = pos
	var col := CollisionShape3D.new()
	var shape := BoxShape3D.new()
	shape.size = size
	col.shape = shape
	body.add_child(col)
	if _visuals:
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = size
		var mat := StandardMaterial3D.new()
		mat.albedo_color = color
		bm.material = mat
		mi.mesh = bm
		body.add_child(mi)
	add_child(body)
