extends Node
## Teamkeuze, wapenkeuze en schieten. Hangt als kind "Combat" onder Game
## (/root/Game/Combat), zodat RPC-paden op server en client gelijk zijn.
##
## De server is de baas: de client vraagt alleen "ik wil team X", "ik wil
## wapen Y" en "ik schiet nu in deze richting". De server controleert of dat
## mag (teamgrootte, vuursnelheid, kogels, leven), rekent de kogelbaan uit
## (met terugspoelen van andere spelers voor ping, zie _rewind_time) en
## deelt schade, headshots, kills en statistieken uit.

const ViewModel := preload("res://player/weapon_view.gd")
const CombatHud := preload("res://client/combat_hud.gd")
const PreMatch := preload("res://client/prematch.gd")

const AUTO_TEAM := -2
const RESPAWN_TIME := 5.0          # GOK
const FRIENDLY_FIRE := false       # GOK: eigen team raken doet niks
const HISTORY_TIME := 0.5          # zoveel seconden posities bewaren voor terugspoelen
const HIP_FOV := 80.0

signal stats_changed(id: int)
signal health_changed(id: int, hp: int)
signal kill_happened(killer: int, victim: int, weapon: String, headshot: bool)
signal team_reply(ok: bool, team: int, message: String)
signal local_state_changed

var game: Node                     # de Game-node (ouder)

## Statistieken per peer, ook voor het scoreboard (staat op server én clients).
## {"kills", "deaths", "headshots", "damage_dealt", "damage_taken"}
var stats := {}
var health := {}                   # peer -> hp (op server en clients)
var loadout := {}                  # peer -> wapen-id

# --- alleen server
var _sv := {}                      # peer -> {"mag","reserve","next_fire","reload_end","respawn_at"}
var _history := {}                 # peer -> Array van [tijd, positie, yaw, low, lean]

# --- alleen client
var my_weapon := ""
var mag := 0
var reserve := 0
var reloading_until := 0.0
var dead_until := 0.0
var killed_by := ""
var aiming := false
var _next_fire := 0.0
var _trigger_was_down := false
var _shot_seq := 0
var _view: Node3D
var _hud: CanvasLayer
var prematch: CanvasLayer
var _bot_fire_t := 0.0
var _sounds := {}
var _audio_pool: Array[AudioStreamPlayer3D] = []


func _ready() -> void:
	game = get_parent()
	if Network.is_server:
		multiplayer.peer_disconnected.connect(_on_peer_gone)
	else:
		_hud = CombatHud.new()
		_hud.combat = self
		add_child(_hud)
		prematch = PreMatch.new()
		prematch.combat = self
		add_child(prematch)
		_make_sounds()


func now() -> float:
	return Time.get_ticks_msec() / 1000.0


func _physics_process(delta: float) -> void:
	if Network.is_server:
		_server_tick()
	else:
		_client_tick(delta)


# ================================================================ teamkeuze

## Client -> server: ik wil in team 0/1, of AUTO_TEAM, of SPECTATOR (-1).
@rpc("any_peer", "call_remote", "reliable")
func request_team(team: int) -> void:
	if not Network.is_server or game.overdrive.on:
		return
	var id := multiplayer.get_remote_sender_id()
	if not game.infos.has(id):
		return
	var old: int = game.infos[id].team
	if team == AUTO_TEAM:
		team = game._pick_team()
		if old >= 0:
			team = old   # al in een team: blijven
	if team < game.SPECTATOR or team > 1:
		return
	if team >= 0 and team != old and _team_count(team) >= Network.MAX_PER_TEAM and game.goals.sv:
		game.goals.sv.make_room(team)
	if team >= 0 and team != old and _team_count(team) >= Network.MAX_PER_TEAM:
		team_answer.rpc_id(id, false, team, "%s is vol (%d/%d)" % [
			game.team_names[team], Network.MAX_PER_TEAM, Network.MAX_PER_TEAM])
		return
	if team != old:
		_kill_silently(id)     # van team wisselen: lijf weghalen, geen death
		game.infos[id].team = team
		for peer in game.ready_peers:
			team_changed.rpc_id(peer, id, team)
		print("[server] %s gaat naar %s" % [game.infos[id].name, game._team_label(team)])
	team_answer.rpc_id(id, true, team, "")


## Client -> server: dit wapen wil ik. Spawnt meteen als je in een team zit
## en nog niet leeft; leef je al, dan krijg je het bij de volgende spawn.
@rpc("any_peer", "call_remote", "reliable")
func request_loadout(weapon: String) -> void:
	if not Network.is_server or game.overdrive.on:
		return
	var id := multiplayer.get_remote_sender_id()
	if not game.infos.has(id) or not Weapons.is_valid(weapon):
		return
	loadout[id] = weapon
	if game.infos[id].team >= 0 and not game.players.has(id):
		var st: Dictionary = _sv.get(id, {})
		if st.get("respawn_at", 0.0) > now():
			return   # nog dood: _server_tick spawnt straks met het nieuwe wapen
		if game.goals.may_spawn(id):
			_server_spawn(id)


@rpc("authority", "call_remote", "reliable")
func team_answer(ok: bool, team: int, message: String) -> void:
	team_reply.emit(ok, team, message)


@rpc("authority", "call_remote", "reliable")
func team_changed(id: int, team: int) -> void:
	if game.infos.has(id):
		game.infos[id].team = team
	if id == multiplayer.get_unique_id():
		game.my_team = team
	_remove_body(id)
	local_state_changed.emit()


func _team_count(team: int) -> int:
	var c := 0
	for id in game.infos:
		if game.infos[id].team == team:
			c += 1
	return c


# ================================================================ server

func _server_spawn(id: int) -> void:
	var info: Dictionary = game.infos[id]
	var weapon: String = loadout.get(id, Weapons.DEFAULT)
	var d := Weapons.get_def(weapon)
	var pos: Vector3 = game._spawn_point(info.team)
	game._create_player(id, info.name, info.team, pos)
	_sv[id] = {"mag": int(d.mag), "reserve": int(d.reserve), "next_fire": 0.0,
		"reload_end": 0.0, "respawn_at": 0.0, "weapon": weapon}
	health[id] = Weapons.MAX_HEALTH
	_history[id] = []
	_ensure_stats(id)
	for peer in game.ready_peers:
		game.spawn_remote.rpc_id(peer, id, info.name, info.team, pos)
		spawned.rpc_id(peer, id, weapon, health[id])
	_tell_ammo(id, 0.0)


func _tell_ammo(id: int, reload_time: float) -> void:
	if game.ready_peers.has(id):   # bots hebben geen scherm
		ammo_state.rpc_id(id, int(_sv[id].mag), int(_sv[id].reserve), reload_time)


func _server_tick() -> void:
	var t := now()
	for id in game.players:
		var h: Array = _history.get(id, [])
		var hp = game.players[id]
		h.append([t, hp.global_position, hp.yaw, hp.low, hp.lean])
		while h.size() > 2 and t - float(h[0][0]) > HISTORY_TIME:
			h.pop_front()
		_history[id] = h
	for id in _sv:
		var st: Dictionary = _sv[id]
		if st.reload_end > 0.0 and t >= st.reload_end:
			_finish_reload(id)
		if st.respawn_at > 0.0 and t >= st.respawn_at and game.infos.has(id):
			st.respawn_at = 0.0
			if game.infos[id].team >= 0 and not game.players.has(id) and game.goals.may_spawn(id):
				_server_spawn(id)


## Client -> server: schot. seq is alleen voor de client (geluid/tracer).
@rpc("any_peer", "call_remote", "unreliable_ordered")
func fire(yaw: float, pitch: float, aim: bool) -> void:
	if Network.is_server:
		_server_fire(multiplayer.get_remote_sender_id(), yaw, pitch, aim)


func _server_fire(id: int, yaw: float, pitch: float, aim: bool) -> void:
	if game.goals.frozen():
		return
	var p = game.players.get(id)
	var st: Dictionary = _sv.get(id, {})
	if p == null or st.is_empty():
		return
	var t := now()
	var d := Weapons.get_def(st.weapon)
	# 15% speling voor netwerk-jitter (GOK)
	if t < float(st.next_fire) - float(d.interval) * 0.15 or st.reload_end > 0.0:
		return
	if int(st.mag) <= 0:
		return
	st.mag = int(st.mag) - 1
	st.next_fire = maxf(float(st.next_fire), t) + float(d.interval)
	p.yaw = wrapf(yaw, -PI, PI)
	p.pitch = clampf(pitch, -1.5, 1.5)

	var spread_deg: float = d.spread[1] if aim else d.spread[0]
	var basis := Basis.from_euler(Vector3(p.pitch, p.yaw, 0.0))
	var dir := -basis.z
	spread_deg *= [1.0, 0.7, 0.5][p.stance]
	if spread_deg > 0.0:
		var a := deg_to_rad(spread_deg) * sqrt(randf())
		var r := randf() * TAU
		dir = (basis * Vector3(sin(a) * cos(r), sin(a) * sin(r), -cos(a))).normalized()
	var from: Vector3 = p.head.global_position
	var to: Vector3 = from + dir * float(d.range)

	# 1) wereld (muren, kratten), spelers niet meegerekend
	var q := PhysicsRayQueryParameters3D.create(from, to)
	var ex: Array[RID] = []
	for oid in game.players:
		ex.append(game.players[oid].get_rid())
	q.exclude = ex
	var hit: Dictionary = p.get_world_3d().direct_space_state.intersect_ray(q)
	var end: Vector3 = hit.position if hit else to
	var max_dist := from.distance_to(end)

	# 2) spelers, teruggespoeld naar wat de schutter op zijn scherm zag
	var back := _rewind_time(id)
	var best_id := 0
	var best_d := max_dist
	var best_head := false
	var best_point := end
	for oid in game.players:
		if oid == id:
			continue
		var o := _pose_at(oid, t - back)
		var res := BodyPose.hit(from, end, o[1], o[2], o[3], o[4])
		if res.is_empty():
			continue
		var dd := from.distance_to(res[0])
		if dd < best_d:
			best_d = dd
			best_id = oid
			best_point = res[0]
			best_head = res[1]

	for peer in game.ready_peers:
		if peer != id:
			shot_fx.rpc_id(peer, id, best_point, best_id != 0)
	if best_id != 0:
		_apply_hit(id, best_id, st.weapon, best_d, best_head)
	_tell_ammo(id, 0.0)
	if int(st.mag) == 0:
		_start_reload(id)


@rpc("any_peer", "call_remote", "reliable")
func request_reload() -> void:
	if Network.is_server:
		_start_reload(multiplayer.get_remote_sender_id())


func _start_reload(id: int) -> void:
	var st: Dictionary = _sv.get(id, {})
	if st.is_empty() or st.reload_end > 0.0 or not game.players.has(id):
		return
	var d := Weapons.get_def(st.weapon)
	if int(st.mag) >= int(d.mag) or int(st.reserve) <= 0:
		return
	st.reload_end = now() + float(d.reload)
	_tell_ammo(id, float(d.reload))


func _finish_reload(id: int) -> void:
	var st: Dictionary = _sv[id]
	st.reload_end = 0.0
	var d := Weapons.get_def(st.weapon)
	var take := mini(int(d.mag) - int(st.mag), int(st.reserve))
	st.mag = int(st.mag) + take
	st.reserve = int(st.reserve) - take
	if game.players.has(id):
		_tell_ammo(id, 0.0)


func _apply_hit(shooter: int, victim: int, weapon: String, dist: float, head: bool) -> void:
	var same_team: bool = game.infos[shooter].team == game.infos[victim].team
	if same_team and not FRIENDLY_FIRE:
		return
	var dmg := mini(Weapons.damage_at(weapon, dist, head), int(health.get(victim, 0)))
	if dmg <= 0:
		return
	health[victim] = int(health[victim]) - dmg
	_ensure_stats(shooter)
	_ensure_stats(victim)
	stats[shooter].damage_dealt += dmg
	stats[victim].damage_taken += dmg
	var dead: bool = health[victim] <= 0
	if head:
		stats[shooter].headshots += 1
	if game.ready_peers.has(shooter):
		hit_confirm.rpc_id(shooter, victim, dmg, head, dead)
	var from_pos: Vector3 = game.players[shooter].global_position
	for peer in game.ready_peers:
		set_health.rpc_id(peer, victim, health[victim], shooter, from_pos)
	if dead:
		stats[shooter].kills += 1
		stats[victim].deaths += 1
		_kill(victim, shooter, weapon, head)
	for pid in [shooter, victim]:
		for peer in game.ready_peers:
			set_stats.rpc_id(peer, pid, stats[pid])


func _kill(victim: int, killer: int, weapon: String, head: bool) -> void:
	print("[server] %s schakelt %s uit met %s%s" % [game.infos[killer].name,
		game.infos[victim].name, Weapons.get_def(weapon).name, " (headshot)" if head else ""])
	_sv[victim].respawn_at = now() + RESPAWN_TIME
	_sv[victim].reload_end = 0.0
	game._remove_player(victim)
	_history.erase(victim)
	if game.goals.sv:
		game.goals.sv.on_death(victim)
	for peer in game.ready_peers:
		died.rpc_id(peer, victim, killer, weapon, head, 0.0 if game.goals.mode == GoalRules.LAST_TEAM else RESPAWN_TIME)


## Lijf weghalen zonder death (teamwissel, naar spectator).
func _kill_silently(id: int) -> void:
	if _sv.has(id):
		_sv[id].respawn_at = 0.0
		_sv[id].reload_end = 0.0
	if game.players.has(id):
		game._remove_player(id)
	_history.erase(id)


func _on_peer_gone(id: int) -> void:
	_sv.erase(id)
	_history.erase(id)
	loadout.erase(id)
	health.erase(id)
	stats.erase(id)


func _ensure_stats(id: int) -> void:
	if not stats.has(id):
		stats[id] = {"kills": 0, "deaths": 0, "headshots": 0, "damage_dealt": 0, "damage_taken": 0}


## Hoe ver terug in de tijd de schutter de anderen zag: interpolatie-
## vertraging + ping + halve snapshot-tijd. GOK, prima voor LAN.
func _rewind_time(id: int) -> float:
	if id < 0:
		return 0.0   # bots zien iedereen zonder vertraging
	var rtt := 0.0
	var enet := multiplayer.multiplayer_peer as ENetMultiplayerPeer
	if enet:
		var pp := enet.get_peer(id)
		if pp:
			rtt = pp.get_statistic(ENetPacketPeer.PEER_ROUND_TRIP_TIME) / 1000.0
	return clampf(0.1 + rtt + 0.5 / Network.SNAPSHOT_RATE, 0.0, HISTORY_TIME - 0.05)


func _pos_at(id: int, t: float) -> Vector3:
	var h: Array = _history.get(id, [])
	if h.is_empty():
		return game.players[id].global_position
	if t <= float(h[0][0]):
		return h[0][1]
	for i in range(h.size() - 1, -1, -1):
		if float(h[i][0]) <= t:
			if i == h.size() - 1:
				return h[i][1]
			var a: Array = h[i]
			var b: Array = h[i + 1]
			var w := (t - float(a[0])) / maxf(float(b[0]) - float(a[0]), 0.0001)
			return (a[1] as Vector3).lerp(b[1], w)
	return h[-1][1]


## Plek en houding op dat moment: [tijd, positie, yaw, low, lean].
func _pose_at(id: int, t: float) -> Array:
	var h: Array = _history.get(id, [])
	if h.is_empty():
		var p = game.players[id]
		return [t, p.global_position, p.yaw, p.low, p.lean]
	if t <= float(h[0][0]):
		return h[0]
	for i in range(h.size() - 2, -1, -1):
		if float(h[i][0]) <= t:
			var a: Array = h[i]
			var b: Array = h[i + 1]
			var w := clampf((t - float(a[0])) / maxf(float(b[0]) - float(a[0]), 0.0001), 0.0, 1.0)
			return [t, (a[1] as Vector3).lerp(b[1], w), lerp_angle(a[2], b[2], w), lerpf(a[3], b[3], w), lerpf(a[4], b[4], w)]
	return h[-1]


## Alleen Overdrive (daar staat iedereen rechtop). Kogelbaan tegen de capsule van een speler (zelfde maat als NetPlayer:
## straal 0.35, hoogte 1.8, voeten op base). Geeft [punt] of [].
func _ray_vs_capsule(from: Vector3, to: Vector3, base: Vector3) -> Array:
	const R := 0.35
	var best: Array = []
	var best_d := INF
	var lf := from - base - Vector3(0, 0.9, 0)
	var lt := to - base - Vector3(0, 0.9, 0)
	var c := Geometry3D.segment_intersects_cylinder(lf, lt, 1.1, R)
	if c.size() > 0:
		best = [c[0] + base + Vector3(0, 0.9, 0)]
		best_d = lf.distance_to(c[0])
	for cy in [0.35, 1.45]:
		var s := Geometry3D.segment_intersects_sphere(from, to, base + Vector3(0, cy, 0), R)
		if s.size() > 0 and from.distance_to(s[0]) < best_d:
			best_d = from.distance_to(s[0])
			best = [s[0]]
	return best


# ================================================================ client RPC's

@rpc("authority", "call_remote", "reliable")
func spawned(id: int, weapon: String, hp: int) -> void:
	loadout[id] = weapon
	health[id] = hp
	_ensure_stats(id)
	if id == multiplayer.get_unique_id():
		my_weapon = weapon
		dead_until = 0.0
		reloading_until = 0.0
		var d := Weapons.get_def(weapon)
		mag = int(d.mag)
		reserve = int(d.reserve)
		_attach_view()
		if prematch:
			prematch.close()
		local_state_changed.emit()
	else:
		_attach_third_person_gun(id, weapon)
	health_changed.emit(id, hp)


@rpc("authority", "call_remote", "unreliable_ordered")
func ammo_state(m: int, r: int, reload_time: float) -> void:
	mag = m
	reserve = r
	if reload_time > 0.0:
		reloading_until = now() + reload_time
		if _view:
			_view.play_reload(reload_time)
	elif reloading_until > 0.0 and now() >= reloading_until - 0.2:
		reloading_until = 0.0


@rpc("authority", "call_remote", "unreliable")
func shot_fx(shooter: int, point: Vector3, hit_player: bool) -> void:
	var p = game.players.get(shooter)
	if p == null:
		return
	var from: Vector3 = p.head.global_position + p.global_basis * Vector3(0.25, -0.2, -0.6)
	_tracer(from, point)
	_play_sound(loadout.get(shooter, Weapons.DEFAULT), from)
	var gun: Node3D = p.get_node_or_null("Gun")
	if gun and gun.has_method("flash"):
		gun.flash()
	if not hit_player:
		_impact(point)


@rpc("authority", "call_remote", "reliable")
func hit_confirm(_victim: int, dmg: int, head: bool, kill: bool) -> void:
	if _hud:
		_hud.hit_marker(dmg, head, kill)


@rpc("authority", "call_remote", "reliable")
func set_health(id: int, hp: int, from_id: int, from_pos: Vector3) -> void:
	health[id] = hp
	health_changed.emit(id, hp)
	if id == multiplayer.get_unique_id() and _hud and from_id != id:
		_hud.damage_from(from_pos)


@rpc("authority", "call_remote", "reliable")
func set_stats(id: int, s: Dictionary) -> void:
	stats[id] = s
	stats_changed.emit(id)


@rpc("authority", "call_remote", "reliable")
func died(victim: int, killer: int, weapon: String, head: bool, respawn: float) -> void:
	health[victim] = 0
	if victim == multiplayer.get_unique_id():
		dead_until = now() + respawn
		killed_by = game.infos[killer].name if game.infos.has(killer) else "?"
		aiming = false
		_view = null
	_remove_body(victim)
	kill_happened.emit(killer, victim, weapon, head)
	local_state_changed.emit()


## Lijf van een speler weghalen op de client; de camera eerst redden als het
## onze eigen speler is (die hangt aan zijn hoofd).
func _remove_body(id: int) -> void:
	var p = game.players.get(id)
	if p == null:
		return
	if p == game.local_player and game.camera:
		var xf: Transform3D = game.camera.global_transform
		game.camera.reparent(game, false)
		game.camera.global_transform = xf
		game.camera.fov = HIP_FOV
		for c in game.camera.get_children():
			c.queue_free()   # wapen in beeld
		_view = null
	game._remove_player(id)


# ================================================================ client: schieten

func is_menu_open() -> bool:
	return (prematch != null and prematch.is_open()) or game.overdrive.menu_open()


func is_alive() -> bool:
	return game.local_player != null and my_weapon != "" and dead_until == 0.0


func _client_tick(delta: float) -> void:
	if game.overdrive.on:
		return   # net/overdrive.gd regelt schieten en wapens
	if not is_alive() or game.goals.frozen():
		return
	var d := Weapons.get_def(my_weapon)
	var trigger := false
	var want_aim := false
	if Network.bot_mode:
		trigger = _bot_aim(delta)
	elif Input.mouse_mode == Input.MOUSE_MODE_CAPTURED or Input.get_connected_joypads().size() > 0:
		if not (prematch and prematch.is_open()):
			trigger = (Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT) and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED) \
				or Input.get_joy_axis(0, JOY_AXIS_TRIGGER_RIGHT) > 0.5
			want_aim = (Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT) and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED) \
				or Input.get_joy_axis(0, JOY_AXIS_TRIGGER_LEFT) > 0.5
	aiming = want_aim and reloading_until == 0.0
	var target_fov: float = float(d.zoom) if aiming else float(GameConfig.get_value("video", "fov"))
	game.camera.fov = lerpf(game.camera.fov, target_fov, minf(1.0, delta * 14.0))
	if _view:
		_view.set_aim(aiming, my_weapon == "sniper")

	if reloading_until > 0.0 and now() >= reloading_until + 0.5:
		reloading_until = 0.0   # server-antwoord gemist: niet eeuwig blijven hangen
	var can_fire := trigger and now() >= _next_fire and reloading_until == 0.0
	if can_fire and not d.auto and _trigger_was_down:
		can_fire = false
	_trigger_was_down = trigger
	if can_fire:
		if mag <= 0:
			_request_reload()
		else:
			_shoot(d)


func _shoot(d: Dictionary) -> void:
	_next_fire = now() + float(d.interval)
	mag -= 1   # voorspelling, server corrigeert met ammo_state
	fire.rpc_id(1, game._yaw, game._pitch, aiming)
	# eigen effecten meteen tonen
	var cam: Camera3D = game.camera
	var from := cam.global_position
	var dir := -cam.global_basis.z
	var q := PhysicsRayQueryParameters3D.create(from, from + dir * float(d.range))
	q.exclude = [game.local_player.get_rid()]
	var hit := cam.get_world_3d().direct_space_state.intersect_ray(q)
	var to: Vector3 = hit.position if hit else from + dir * float(d.range)
	var muzzle: Vector3 = _view.muzzle_position() if _view else from
	_tracer(muzzle, to)
	if hit and not (hit.collider is CharacterBody3D):
		_impact(to)
	if _view:
		_view.kick()
	_play_sound(my_weapon, from)
	# terugslag: camera iets omhoog
	var kick: float = d.kick * (0.5 if aiming else 1.0)
	if game.local_player.stance == BodyPose.PRONE:
		kick *= 0.6   # het wapen steunt op de grond
	game._pitch = clampf(game._pitch + kick, -1.5, 1.5)
	game._yaw += randf_range(-kick, kick) * 0.4
	if _hud:
		_hud.on_shot()


func _request_reload() -> void:
	var d := Weapons.get_def(my_weapon)
	if reloading_until > 0.0 or mag >= int(d.mag) or reserve <= 0:
		return
	reloading_until = now() + float(d.reload)
	if _view:
		_view.play_reload(float(d.reload))
	request_reload.rpc_id(1)


func _unhandled_input(event: InputEvent) -> void:
	if Network.is_server or game.overdrive.on:
		return
	var reload := false
	var menu := false
	if event is InputEventKey and event.pressed and not event.echo:
		reload = event.physical_keycode == KEY_R
		menu = event.physical_keycode == KEY_M or event.physical_keycode == KEY_COMMA
	elif event is InputEventJoypadButton and event.pressed:
		reload = event.button_index == JOY_BUTTON_X
		menu = event.button_index == JOY_BUTTON_BACK
	if reload and is_alive():
		_request_reload()
	if menu and prematch and not prematch.is_open():
		prematch.open(false)
		get_viewport().set_input_as_handled()


## Testbot: draai naar de dichtstbijzijnde vijand die je kunt zien en schiet.
func _bot_aim(delta: float) -> bool:
	_bot_fire_t += delta
	var me = game.local_player
	var best = null
	var best_d := 60.0
	for id in game.players:
		var p = game.players[id]
		if p == me or game.infos.get(id, {}).get("team", -1) == game.my_team:
			continue
		var dd: float = me.global_position.distance_to(p.global_position)
		if dd < best_d:
			best_d = dd
			best = p
	if best == null:
		return false
	var eye: Vector3 = me.head.global_position
	var target: Vector3 = best.head.global_position - Vector3(0, 0.15, 0)
	var q := PhysicsRayQueryParameters3D.create(eye, target)
	q.exclude = [me.get_rid(), best.get_rid()]
	if me.get_world_3d().direct_space_state.intersect_ray(q):
		return false   # muur ertussen
	var v := target - eye
	game._yaw = atan2(-v.x, -v.z)
	game._pitch = atan2(v.y, Vector2(v.x, v.z).length())
	return fmod(_bot_fire_t, 1.0) < 0.5   # salvo's van een halve seconde


# ================================================================ client: beeld

func _attach_view() -> void:
	for c in game.camera.get_children():
		c.queue_free()
	_view = ViewModel.new()
	_view.build(my_weapon, true)
	game.camera.add_child(_view)


func _attach_third_person_gun(id: int, weapon: String) -> void:
	var p = game.players.get(id)
	if p == null or p.head == null:
		return
	var old: Node = p.get_node_or_null("Gun")
	if old:
		old.queue_free()
	var g := ViewModel.new()
	g.name = "Gun"
	g.build(weapon, false)
	p.add_child(g)
	g.position = Vector3(0.22, 1.32, -0.35)


func _tracer(from: Vector3, to: Vector3) -> void:
	if from.distance_to(to) < 0.5:
		return
	var mi := MeshInstance3D.new()
	var m := CylinderMesh.new()
	m.top_radius = 0.012
	m.bottom_radius = 0.012
	m.height = 1.0
	m.radial_segments = 4
	m.rings = 1
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.albedo_color = Color(1.0, 0.85, 0.5, 0.7)
	m.material = mat
	mi.mesh = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	game.add_child(mi)
	var mid := (from + to) * 0.5
	var len := from.distance_to(to)
	mi.global_position = mid
	var up := (to - from).normalized()
	var side := up.cross(Vector3.UP if absf(up.y) < 0.95 else Vector3.RIGHT).normalized()
	mi.global_basis = Basis(side, up, side.cross(up)).scaled(Vector3(1, len, 1))
	var tw := mi.create_tween()
	tw.tween_property(mat, "albedo_color:a", 0.0, 0.07)
	tw.tween_callback(mi.queue_free)


func _impact(point: Vector3) -> void:
	var mi := MeshInstance3D.new()
	var s := SphereMesh.new()
	s.radius = 0.05
	s.height = 0.1
	s.radial_segments = 6
	s.rings = 3
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.albedo_color = Color(0.85, 0.8, 0.7, 0.8)
	s.material = mat
	mi.mesh = s
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	game.add_child(mi)
	mi.global_position = point
	var tw := mi.create_tween().set_parallel()
	tw.tween_property(mi, "scale", Vector3.ONE * 3.0, 0.25)
	tw.tween_property(mat, "albedo_color:a", 0.0, 0.25)
	tw.chain().tween_callback(mi.queue_free)


# ================================================================ geluid
## Geen geluidsbestanden nodig: elk wapen krijgt een kort ruisknalletje dat
## in code wordt gemaakt (GOK: tijdelijk tot er echte samples zijn).

func _make_sounds() -> void:
	var tone := {"rifle": [0.10, 0.55], "smg": [0.07, 0.65], "sniper": [0.28, 0.35], "pistol": [0.08, 0.6]}
	for id in tone:
		var dur: float = tone[id][0]
		var bright: float = tone[id][1]
		var rate := 22050
		var n := int(rate * dur)
		var data := PackedByteArray()
		data.resize(n * 2)
		var lp := 0.0
		var rng := RandomNumberGenerator.new()
		rng.seed = hash(id)
		for i in n:
			var t := float(i) / n
			var env := exp(-t * 7.0) * (1.0 if i > 30 else float(i) / 30.0)
			lp = lerpf(lp, rng.randf_range(-1.0, 1.0), bright)
			var thump := sin(TAU * 70.0 * i / rate) * exp(-t * 12.0) * 0.6
			var v := clampf((lp + thump) * env, -1.0, 1.0)
			data.encode_s16(i * 2, int(v * 30000))
		var w := AudioStreamWAV.new()
		w.format = AudioStreamWAV.FORMAT_16_BITS
		w.mix_rate = rate
		w.data = data
		_sounds[id] = w
	for i in 8:
		var ap := AudioStreamPlayer3D.new()
		ap.max_distance = 150.0
		ap.unit_size = 12.0
		add_child(ap)
		_audio_pool.append(ap)


func _play_sound(weapon: String, pos: Vector3) -> void:
	if _audio_pool.is_empty() or not _sounds.has(weapon):
		return
	var ap: AudioStreamPlayer3D = _audio_pool.pop_front()
	_audio_pool.append(ap)
	ap.stream = _sounds[weapon]
	ap.pitch_scale = randf_range(0.93, 1.07)
	ap.global_position = pos
	ap.play()
