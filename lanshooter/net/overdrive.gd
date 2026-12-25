extends Node
## Spelmodus Overdrive (ieder voor zich, supersnel, met powerups). Hangt als
## kind "Overdrive" onder Game. De teammodus blijft gewoon bestaan: deze node
## doet niets zolang de server niet met "--mode=overdrive" is gestart
## (Docker: LANSHOOTER_MODE=overdrive).
##
## Alle nieuwe RPC's staan bewust hier en niet in game.gd/combat.gd. Zo kan een
## nieuwe client nog steeds meedoen op een oudere server in de teammodus.
## De server rekent alles uit in overdrive_server.gd; hier zitten de berichten
## en wat de eigen speler doet: schieten, wapens wisselen en bijsturen.

const R := preload("res://shared/overdrive_rules.gd")
const Server := preload("res://net/overdrive_server.gd")
const View := preload("res://client/overdrive_view.gd")
const Hud := preload("res://client/overdrive_hud.gd")

var game: Node
var combat: Node
var on := false                    # server draait Overdrive (geldt ook op de client)
var sv                             # alleen op de server

# --- client: eigen speler
var weapon := R.START_WEAPON
var armor := 0
var ammo := {}
var flags := {}                    # id -> bits van actieve powerups
var pause_until := 0.0             # eindstand in beeld
var round_end := 0.0               # 0 = geen tijdslimiet (volgende frag wint)
var frag_limit := R.FRAG_LIMIT
var view: Node3D
var hud: CanvasLayer
var _power_until := [0.0, 0.0, 0.0, 0.0, 0.0]
var _local := false                # server alleen voor deze pc ("Overdrive tegen bots")
var _empty := -30.0                # seconden zonder spelers; begint met wat extra tijd
var _seq := 0
var _acked := 0
var _pending: Array = []           # [seq, wapen] van schoten die de server nog niet bevestigde
var _next_fire := 0.0
var _history: Array = []           # [input-seq, positie] voor bijsturen
var _bot := {"t": 0.0, "stuck": 0.0, "last": Vector3.ZERO, "turn": 0.0}


func _ready() -> void:
	game = get_parent()
	combat = game.get_node("Combat")
	if not Network.is_server:
		return
	multiplayer.peer_disconnected.connect(_on_peer_gone)
	var args := Network.parse_args()
	if str(Network.setting(args, "mode", "LANSHOOTER_MODE", "team")).to_lower() != R.MODE:
		return
	on = true
	Weapons.overdrive = true
	_local = args.has("local")
	sv = Server.new()
	sv.setup(self, int(Network.setting(args, "bots", "LANSHOOTER_BOTS", 0)))
	sv.frag_limit = maxi(1, int(Network.setting(args, "frags", "LANSHOOTER_FRAG_LIMIT", R.FRAG_LIMIT)))
	sv.round_time = maxf(30.0, float(Network.setting(args, "minutes", "LANSHOOTER_ROUND_MINUTES", R.ROUND_TIME / 60.0)) * 60.0)
	print("[overdrive] modus aan: %d frags of %d minuten, %d bots" % [sv.frag_limit, sv.round_time / 60.0, sv._bots_wanted])


func _exit_tree() -> void:
	Weapons.overdrive = false


func _physics_process(delta: float) -> void:
	if not on:
		return
	if Network.is_server:
		sv.tick(delta)
		if _local:
			stop_when_empty(delta)
	else:
		_client_tick(delta)


func _on_peer_gone(id: int) -> void:
	if sv:
		sv.gone(id)


## Ook voor net/goals.gd.
func stop_when_empty(delta: float) -> void:
	_empty += delta
	if not game.ready_peers.is_empty():
		_empty = 0.0
	elif _empty > 4.0:
		print("[server] niemand meer, server stopt")
		get_tree().quit()


## Server: game.gd roept dit aan zodra een nieuwe client binnen is.
func greet(id: int) -> void:
	if on:
		start.rpc_id(id)


func menu_open() -> bool:
	return hud != null and hud.menu_open()


## Terug naar het hoofdmenu. Een eigen server op deze pc stopt dan vanzelf.
func leave_game() -> void:
	Network.leave()
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	get_tree().change_scene_to_file("res://client/main_menu.tscn")


func now() -> float:
	return Time.get_ticks_msec() / 1000.0


# ================================================================ client -> server

@rpc("any_peer", "call_remote", "reliable")
func join(play: bool) -> void:
	if sv:
		var id := multiplayer.get_remote_sender_id()
		sv.join(id, play)
		if game.ready_peers.has(id):
			sv.welcome(id)


@rpc("any_peer", "call_remote", "reliable")
func select_weapon(w: String) -> void:
	if sv:
		sv.switch_weapon(multiplayer.get_remote_sender_id(), w)


@rpc("any_peer", "call_remote", "reliable")
func shoot(w: String, yaw: float, pitch: float, aim: bool, seq: int) -> void:
	if sv:
		sv.shoot(multiplayer.get_remote_sender_id(), w, yaw, pitch, aim, seq)


# ================================================================ server -> client

@rpc("authority", "call_remote", "reliable")
func start() -> void:
	if on:
		return
	on = true
	Weapons.overdrive = true
	view = View.new()
	view.od = self
	add_child(view)
	hud = Hud.new()
	hud.od = self
	add_child(hud)
	if combat.prematch:
		combat.prematch.close()
	join.rpc_id(1, not Network.want_spectator)


@rpc("authority", "call_remote", "reliable")
func spawned(id: int, yaw: float) -> void:
	combat.loadout[id] = R.START_WEAPON
	combat._ensure_stats(id)
	if id != multiplayer.get_unique_id():
		combat._attach_third_person_gun(id, R.START_WEAPON)
		view.dress(id)
		return
	combat.dead_until = 0.0
	combat.prematch.close()
	game._yaw = yaw
	game._pitch = 0.0
	ammo = {R.START_WEAPON: 999}
	_pending.clear()
	_history.clear()
	_power_until = [0.0, 0.0, 0.0, 0.0, 0.0]
	armor = 0
	combat.health[id] = 100
	_take_in_hand(R.START_WEAPON)
	if not Network.bot_mode:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


@rpc("authority", "call_remote", "reliable")
func my_state(hp: int, new_armor: int, new_ammo: Dictionary, powers: PackedFloat32Array, last_seq: int) -> void:
	var fresh := new_ammo.keys().filter(func(w): return not ammo.has(w))
	combat.health[multiplayer.get_unique_id()] = hp
	armor = new_armor
	ammo = new_ammo
	_acked = last_seq
	_pending = _pending.filter(func(s): return s[0] > last_seq)
	for k in R.POWER_COUNT:
		_power_until[k] = now() + powers[k] if powers[k] > 0.0 else 0.0
	if game.local_player:
		game.local_player.turbo = powers[R.Power.TURBO] > 0.0
	# Nieuw wapen meteen in de hand als je alleen nog het pistool had.
	if fresh.size() > 0 and weapon == R.START_WEAPON and combat.is_alive():
		change_to(fresh[0])


@rpc("authority", "call_remote", "reliable")
func weapon_of(id: int, w: String) -> void:
	combat.loadout[id] = w
	combat._attach_third_person_gun(id, w)
	view.dress(id)


@rpc("authority", "call_remote", "reliable")
func power_flags(id: int, f: int) -> void:
	flags[id] = f
	view.dress(id)


@rpc("authority", "call_remote", "unreliable")
func shots(id: int, w: String, ends: PackedVector3Array, hit: bool) -> void:
	var p = game.players.get(id)
	if p == null:
		return
	var from: Vector3 = p.head.global_position + p.global_basis * Vector3(0.25, -0.2, -0.6)
	for i in ends.size():
		combat._tracer(from, ends[i])
		if not hit:
			combat._impact(ends[i])
	view.sound(w, from)
	var gun: Node = p.get_node_or_null("Gun")
	if gun and gun.has_method("flash"):
		gun.flash()


@rpc("authority", "call_remote", "reliable")
func hurt(from: Vector3) -> void:
	combat._hud.damage_from(from)
	hud.hurt()


@rpc("authority", "call_remote", "reliable")
func pushed(v: Vector3) -> void:
	if game.local_player:
		game.local_player.velocity += v
		game.local_player.airborne = true


@rpc("authority", "call_remote", "reliable")
func rocket_fired(rid: int, owner_id: int, pos: Vector3, vel: Vector3) -> void:
	view.rocket(rid, pos, vel, owner_id == multiplayer.get_unique_id())
	if owner_id != multiplayer.get_unique_id():
		view.sound("rocket", pos)


@rpc("authority", "call_remote", "reliable")
func rocket_boom(rid: int, pos: Vector3) -> void:
	view.boom(rid, pos)


@rpc("authority", "call_remote", "reliable")
func all_items(list: Array) -> void:
	view.set_items(list)


@rpc("authority", "call_remote", "reliable")
func item_state(it: Array) -> void:
	view.set_item(it)


@rpc("authority", "call_remote", "reliable")
func item_gone(id: int) -> void:
	view.remove_item(id)


@rpc("authority", "call_remote", "reliable")
func picked_up(kind: String) -> void:
	hud.picked(kind)
	view.sound_2d("power" if R.is_power(kind) else ("mega" if kind == "mega" else "pickup"))


## kind: power_up, power_taken, medal, frag, lead, behind, full
@rpc("authority", "call_remote", "reliable")
func announce(text: String, kind: String, item: String, who: int) -> void:
	hud.announce(text, kind, item)
	if kind == "medal" or kind == "lead" or kind == "behind" or kind == "frag" or kind == "power_up":
		view.sound_2d(kind)
	if Network.bot_mode:
		print("[client] melding: %s%s" % [text, " (ik)" if who == multiplayer.get_unique_id() else ""])


@rpc("authority", "call_remote", "reliable")
func round_state(left: float, limit: int, pause: float) -> void:
	frag_limit = limit
	round_end = now() + left if left >= 0.0 else 0.0
	pause_until = now() + pause if pause > 0.0 else 0.0


# ================================================================ eigen speler

func power_left(k: int) -> float:
	return maxf(0.0, float(_power_until[k]) - now())


## Kogels, inclusief schoten die de server nog niet verwerkt heeft.
func ammo_of(w: String) -> int:
	var n: int = ammo.get(w, 0)
	if w == R.START_WEAPON:
		return n
	for s in _pending:
		if s[1] == w:
			n -= 1
	return maxi(0, n)


## Beweging bijsturen: vergelijk waar de server ons had bij input "seq" met
## waar wij toen dachten te zijn, en schuif het verschil er rustig bij.
func remember(seq: int, pos: Vector3) -> void:
	_history.append([seq, pos])
	if _history.size() > 90:
		_history.pop_front()


func reconcile(p: Node3D, server_pos: Vector3, seq: int) -> void:
	while _history.size() > 0 and _history[0][0] < seq:
		_history.pop_front()
	if _history.is_empty() or _history[0][0] != seq:
		if p.global_position.distance_to(server_pos) > 4.0:
			p.global_position = server_pos
		return
	var err: Vector3 = server_pos - _history[0][1]
	var fix := Vector3.ZERO
	if err.length() > 3.0:
		fix = err
	elif err.length() > 0.12:
		fix = err * 0.25
	if fix != Vector3.ZERO:
		p.global_position += fix
		for h in _history:
			h[1] += fix


func _client_tick(delta: float) -> void:
	if not combat.is_alive() or pause_until > 0.0 or combat.is_menu_open():
		combat.aiming = false
		return
	var trigger := false
	var aim := false
	if Network.bot_mode:
		trigger = _bot_fire()
	elif Input.mouse_mode == Input.MOUSE_MODE_CAPTURED or Input.get_connected_joypads().size() > 0:
		var mouse := Input.mouse_mode == Input.MOUSE_MODE_CAPTURED
		trigger = (mouse and Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT)) \
			or Input.get_joy_axis(0, JOY_AXIS_TRIGGER_RIGHT) > 0.5
		aim = (mouse and Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT)) \
			or Input.get_joy_axis(0, JOY_AXIS_TRIGGER_LEFT) > 0.5
	var d: Dictionary = R.WEAPONS[weapon]
	combat.aiming = aim
	var fov: float = d.zoom if aim else float(GameConfig.get_value("video", "fov")) \
		+ clampf(Vector2(game.local_player.velocity.x, game.local_player.velocity.z).length() - R.SPEED, 0.0, 9.0) * 0.9
	game.camera.fov = lerpf(game.camera.fov, fov, minf(1.0, delta * 14.0))
	if combat._view:
		combat._view.set_aim(aim, weapon == "sniper")
	if trigger and now() >= _next_fire:
		if ammo_of(weapon) <= 0:
			view.sound_2d("empty")
			change_to(_best_weapon())
		else:
			_fire(d, aim)


func _fire(d: Dictionary, aim: bool) -> void:
	_seq += 1
	_next_fire = now() + float(d.interval) / (R.TURBO_FIRE if power_left(R.Power.TURBO) > 0.0 else 1.0)
	shoot.rpc_id(1, weapon, game._yaw, game._pitch, aim, _seq)
	if weapon != R.START_WEAPON:
		_pending.append([_seq, weapon])
	var cam: Camera3D = game.camera
	var from := cam.global_position
	var muzzle: Vector3 = combat._view.muzzle_position() if combat._view else from
	if weapon != "rocket":
		var spread: float = d.spread[1] if aim else d.spread[0]
		var ex: Array[RID] = [game.local_player.get_rid()]
		for i in (R.PELLETS if weapon == "shotgun" else 1):
			var dir := R.pellet(cam.global_basis, _seq, i, spread) if weapon == "shotgun" else -cam.global_basis.z
			var q := PhysicsRayQueryParameters3D.create(from, from + dir * float(d.range))
			q.exclude = ex
			var hit := cam.get_world_3d().direct_space_state.intersect_ray(q)
			var to: Vector3 = hit.position if hit else from + dir * float(d.range)
			combat._tracer(muzzle, to)
			if hit and not (hit.collider is CharacterBody3D):
				combat._impact(to)
	if combat._view:
		combat._view.kick()
	view.sound(weapon, from)
	game._pitch = clampf(game._pitch + float(d.kick) * (0.5 if aim else 1.0), -1.5, 1.5)
	combat._hud.on_shot()


func change_to(w: String) -> void:
	if w == weapon or not ammo.has(w) or not combat.is_alive():
		return
	_next_fire = now() + clampf(_next_fire - now(), R.SWITCH_TIME, 0.5)
	_take_in_hand(w)
	select_weapon.rpc_id(1, w)
	view.sound_2d("switch")


func _take_in_hand(w: String) -> void:
	weapon = w
	combat.my_weapon = w
	combat._attach_view()


## Volgende of vorige wapen dat je hebt en waar nog kogels in zitten.
func _cycle(dir: int) -> void:
	var i := R.WEAPON_ORDER.find(weapon)
	for n in R.WEAPON_ORDER.size():
		i = posmod(i + dir, R.WEAPON_ORDER.size())
		if ammo.has(R.WEAPON_ORDER[i]) and ammo_of(R.WEAPON_ORDER[i]) > 0:
			change_to(R.WEAPON_ORDER[i])
			return


func _best_weapon() -> String:
	for w in ["rocket", "rifle", "shotgun", "smg", "sniper"]:
		if ammo_of(w) > 0:
			return w
	return R.START_WEAPON


func _unhandled_input(event: InputEvent) -> void:
	if not on or Network.is_server or menu_open():
		return
	if event is InputEventKey and event.pressed and not event.echo:
		var k: int = event.physical_keycode
		if k >= KEY_1 and k <= KEY_6:
			change_to(R.WEAPON_ORDER[k - KEY_1])
		elif k == KEY_E:
			_cycle(1)
		elif k == KEY_Q:
			_cycle(-1)
		elif k == KEY_M:
			toggle_play()
	elif event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			_cycle(1)
		elif event.button_index == MOUSE_BUTTON_WHEEL_UP:
			_cycle(-1)
	elif event is InputEventJoypadButton and event.pressed:
		match event.button_index:
			JOY_BUTTON_RIGHT_SHOULDER, JOY_BUTTON_DPAD_RIGHT, JOY_BUTTON_X:
				_cycle(1)
			JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_DPAD_LEFT:
				_cycle(-1)


## M: wisselen tussen meedoen en toekijken.
func toggle_play() -> void:
	join.rpc_id(1, game.my_team < 0)


# ================================================================ testbot (client met --bot)

## Loopt rond, springt en kijkt naar vijanden. Alleen om het netwerk te testen.
func bot_move(delta: float) -> Vector2:
	var p = game.local_player
	_bot.t += delta
	var moved: float = p.global_position.distance_to(_bot.last)
	_bot.last = p.global_position
	_bot.stuck = _bot.stuck + delta if moved < 1.5 * delta else 0.0
	if _bot.stuck > 0.3:
		_bot.stuck = 0.0
		_bot.turn = randf_range(1.2, 2.6) * (1.0 if randf() < 0.5 else -1.0)
	game._yaw = wrapf(game._yaw + _bot.turn * minf(1.0, delta * 8.0), -PI, PI)
	_bot.turn *= 1.0 - minf(1.0, delta * 8.0)
	return Vector2(0, -1)


func bot_jump() -> bool:
	return fmod(_bot.t, 3.0) < 1.2


func _bot_fire() -> bool:
	var me = game.local_player
	for id in game.players:
		var p = game.players[id]
		if p == me or me.global_position.distance_to(p.global_position) > 40.0:
			continue
		var eye: Vector3 = me.head.global_position
		var target: Vector3 = p.global_position + Vector3(0, 1.1, 0)
		var q := PhysicsRayQueryParameters3D.create(eye, target)
		q.exclude = [me.get_rid(), p.get_rid()]
		if me.get_world_3d().direct_space_state.intersect_ray(q):
			continue
		var v := target - eye
		game._yaw = atan2(-v.x, -v.z)
		game._pitch = atan2(v.y, Vector2(v.x, v.z).length())
		return true
	return false
