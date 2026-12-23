extends RefCounted
## Serverkant van Overdrive: oppakplekken, powerups, pantser, wapens, raketten,
## frags, rondes en bots. Wordt gemaakt door net/overdrive.gd en alleen op de
## server gebruikt. De client krijgt alles via de RPC's in overdrive.gd.

const R := preload("res://shared/overdrive_rules.gd")
const BOT_NAMES := ["Bot Falk", "Bot Mira", "Bot Tycho", "Bot Senna", "Bot Bram", "Bot Juno",
	"Bot Ravi", "Bot Elin", "Bot Otis", "Bot Vera", "Bot Kaito", "Bot Noor"]
const BOT_ID := -1000              # bots krijgen negatieve ids (geen netwerk-peer)

var od: Node                       # net/overdrive.gd
var game: Node
var combat: Node
var frag_limit := R.FRAG_LIMIT
var round_time := R.ROUND_TIME

var st := {}                       # id -> speler-gegevens, zie _new_state()
var items: Array = []              # Dictionaries, zie _add_item()
var rockets: Array = []
var nav: NavGrid
var spawn_spots := PackedVector3Array()
var _ready_in := 4                 # physics-stappen wachten tot de map er echt is
var _next_id := 0
var _round_ends := INF
var _pause_until := 0.0
var _sudden := false
var _first_frag := false
var _one_to_go := false
var _leader := 0
var _bots_wanted := 0


func setup(node: Node, bots: int) -> void:
	od = node
	game = od.game
	combat = od.combat
	_bots_wanted = clampi(bots, 0, R.MAX_PLAYERS - 1)


func now() -> float:
	return Time.get_ticks_msec() / 1000.0


func is_bot(id: int) -> bool:
	return id < 0


func _new_state() -> Dictionary:
	return {"hp": 100, "armor": 0, "weapon": R.START_WEAPON, "ammo": {R.START_WEAPON: 999},
		"power": [0.0, 0.0, 0.0, 0.0, 0.0], "protect": 0.0, "next_fire": 0.0, "respawn_at": 0.0,
		"last_seq": 0, "streak": 0, "multi": 0, "last_frag": -99.0, "decay": 0.0, "regen": 0.0,
		"dirty": true, "next_send": 0.0, "flags": 0, "brain": {}}


func _has(id: int, power: int) -> bool:
	return st.has(id) and float(st[id].power[power]) > now()


func _alive(id: int) -> bool:
	return game.players.has(id) and st.has(id)


func _eye(id: int) -> Vector3:
	return game.players[id].global_position + Vector3.UP * 1.6


func _space() -> PhysicsDirectSpaceState3D:
	return game.get_world_3d().direct_space_state


## Straal tegen alleen de map (spelers niet).
func _ray(from: Vector3, to: Vector3) -> Dictionary:
	var q := PhysicsRayQueryParameters3D.create(from, to)
	var ex: Array[RID] = []
	for id in game.players:
		ex.append(game.players[id].get_rid())
	q.exclude = ex
	return _space().intersect_ray(q)


# ================================================================ meedoen

func join(id: int, play: bool) -> void:
	if not game.infos.has(id):
		return
	var old: int = game.infos[id].team
	if play and old < 0:
		if _playing() >= R.MAX_PLAYERS and not _drop_a_bot():
			od.announce.rpc_id(id, "De server is vol: je kijkt nu toe", "full", "", 0)
			return
		_set_team(id, 0)
		st[id] = _new_state()
		combat._ensure_stats(id)
	elif not play and old >= 0:
		combat._kill_silently(id)
		_set_team(id, -1)
		st.erase(id)
	_send_scores()


func _set_team(id: int, team: int) -> void:
	game.infos[id].team = team
	for peer in game.ready_peers:
		combat.team_changed.rpc_id(peer, id, team)


func gone(id: int) -> void:
	st.erase(id)
	rockets = rockets.filter(func(r): return r.owner != id)
	if _leader == id:
		_leader = 0


func _playing() -> int:
	var n := 0
	for id in game.infos:
		if game.infos[id].team >= 0:
			n += 1
	return n


## Nieuwe client: alles wat hij van de lopende ronde moet weten.
func welcome(id: int) -> void:
	for pid in combat.stats:
		combat.set_stats.rpc_id(id, pid, combat.stats[pid])
	_send_items(id)
	_send_round(id)
	for pid in st:
		if int(st[pid].flags) != 0:
			od.power_flags.rpc_id(id, pid, st[pid].flags)


func _add_bot() -> void:
	var id := BOT_ID
	while game.infos.has(id):
		id -= 1
	var used := {}
	for o in game.infos:
		used[game.infos[o].name] = true
	var bname := "Bot %d" % (BOT_ID - id + 1)
	for n in BOT_NAMES:
		if not used.has(n):
			bname = n
			break
	game.infos[id] = {"name": bname, "team": 0}
	st[id] = _new_state()
	combat._ensure_stats(id)


func _drop_a_bot() -> bool:
	for id in game.infos.keys():
		if is_bot(id):
			combat._kill_silently(id)
			game.infos.erase(id)
			combat._on_peer_gone(id)
			gone(id)
			for peer in game.ready_peers:
				game.despawn_remote.rpc_id(peer, id)
			return true
	return false


# ================================================================ elke stap

func tick(delta: float) -> void:
	if _ready_in > 0:
		_ready_in -= 1
		if _ready_in == 0:
			_build_map_data()
			_new_round()
		return
	var t := now()
	if _pause_until > 0.0:
		for id in game.players:
			game.players[id].in_move = Vector2.ZERO
		if t >= _pause_until:
			_new_round()
		return
	if t >= _round_ends:
		_time_up()
	for id in st.keys():
		var s: Dictionary = st[id]
		if not game.players.has(id):
			if t >= float(s.respawn_at) and game.infos.has(id):
				_spawn(id)
			continue
		if game.players[id].global_position.y < -25.0:
			_kill(id, id, "val")
	_tick_items(t)
	_tick_rockets(delta)
	_tick_status(t, delta)
	_tick_bots(t, delta)


func _spawn(id: int) -> void:
	var pos := _pick_spawn(id)
	var s := _new_state()
	s.last_seq = st[id].last_seq
	s.brain = {}
	s.protect = now() + R.SPAWN_PROTECTION
	st[id] = s
	var info: Dictionary = game.infos[id]
	var p = game._create_player(id, info.name, 0, pos)
	p.yaw = _open_yaw(pos)
	combat._history[id] = []
	for peer in game.ready_peers:
		game.spawn_remote.rpc_id(peer, id, info.name, 0, pos)
		od.spawned.rpc_id(peer, id, p.yaw)
		od.power_flags.rpc_id(peer, id, 0)
	_send_state(id)


func _pick_spawn(id: int) -> Vector3:
	if spawn_spots.is_empty():
		return game._spawn_point(randi() % 2)
	var best := spawn_spots[0]
	var best_score := -INF
	for pos in spawn_spots:
		var near := 40.0
		var score := randf() * 10.0
		for o in game.players:
			if o == id:
				continue
			var d: float = game.players[o].global_position.distance_to(pos)
			near = minf(near, d)
			if d < 30.0 and _ray(_eye(o), pos + Vector3.UP * 1.4).is_empty():
				score -= 12.0   # liever niet in iemands zicht
		score += minf(near, 25.0) - (100.0 if near < 2.0 else 0.0)
		if score > best_score:
			best_score = score
			best = pos
	return best + Vector3.UP * 0.05


## Kijk bij het spawnen de kant op waar de meeste ruimte is.
func _open_yaw(pos: Vector3) -> float:
	var far := -1.0
	var yaw := 0.0
	for i in 8:
		var a := i * PI / 4.0
		var from := pos + Vector3.UP * 1.4
		var hit := _ray(from, from + Vector3(-sin(a), 0, -cos(a)) * 40.0)
		var d: float = 40.0 if hit.is_empty() else from.distance_to(hit.position)
		if d > far:
			far = d
			yaw = a
	return yaw


# ================================================================ plekken in de map

func _build_map_data() -> void:
	var t0 := Time.get_ticks_msec()
	var seeds := []
	for team in game._spawns:
		for m in team:
			seeds.append((m as Node3D).global_position)
	if seeds.is_empty():
		seeds = [Vector3(0, 0.1, -20), Vector3(0, 0.1, 20)]
	nav = NavGrid.build(_space(), seeds)
	if nav == null:
		push_warning("[overdrive] geen loopbare vloer gevonden")
	_build_items()
	_build_spawns()
	print("[overdrive] %d loopbare plekken, %d oppakplekken, %d spawnplekken (%d ms)" % [
		nav.nodes.size() if nav else 0, items.size(), spawn_spots.size(), Time.get_ticks_msec() - t0])
	for i in _bots_wanted:
		_add_bot()


## Open plekken waar gespeeld wordt. Heeft de map binnenruimtes, dan tellen
## buitenplekken alleen mee als ze dicht bij het gebouw liggen.
func _open_spots(every: int) -> PackedVector3Array:
	var inside := PackedVector3Array()
	var outside := PackedVector3Array()
	for i in range(0, nav.nodes.size(), every):
		if nav.openness[i] == 8:
			if nav.indoor[i] == 1:
				inside.append(nav.nodes[i])
			else:
				outside.append(nav.nodes[i])
	if inside.size() * every < 400:
		inside.append_array(outside)
		return inside
	var near := {}
	for p in inside:
		near[Vector2i(roundi(p.x / 6.0), roundi(p.z / 6.0))] = true
	for p in outside:
		if near.has(Vector2i(roundi(p.x / 6.0), roundi(p.z / 6.0))):
			inside.append(p)
	return inside


## Kiest er tot n, steeds de plek die het verst van alle gekozen plekken ligt.
func _spread(from: PackedVector3Array, n: int, min_dist: float) -> PackedVector3Array:
	var res := PackedVector3Array()
	if from.is_empty():
		return res
	var center := Vector3.ZERO
	for p in from:
		center += p
	center /= from.size()
	var dist := PackedFloat32Array()
	dist.resize(from.size())
	var first := 0
	for i in from.size():
		dist[i] = INF
		if from[i].distance_squared_to(center) < from[first].distance_squared_to(center):
			first = i
	var pick := first
	while res.size() < n:
		var at := from[pick]
		res.append(at)
		pick = 0
		for i in from.size():
			dist[i] = minf(dist[i], from[i].distance_squared_to(at))
			if dist[i] > dist[pick]:
				pick = i
		if dist[pick] < min_dist * min_dist:
			break
	return res


## Eigen plekken in de map: Marker3D in groep "pickup" met metadata "item"
## (bijvoorbeeld "rocket", "mega" of "powerup"). Zijn die er niet, dan verdeelt
## de server alles zelf over de map.
func _build_items() -> void:
	items.clear()
	for m in game.get_tree().get_nodes_in_group("pickup"):
		if m is Node3D:
			var kind := str(m.get_meta("item", "powerup"))
			if kind == "powerup" or R.ITEMS.has(kind):
				_add_item(kind, m.global_position)
			else:
				push_warning("[overdrive] onbekend item in de map: %s" % kind)
	if not items.is_empty() or nav == null:
		return
	var spots := _open_spots(3)
	var order := _spread(spots, clampi(spots.size() * 3 / 100, 32, 44), 3.5)
	var major := ["powerup", "powerup", "rocket", "mega", "armor_heavy", "sniper", "shotgun", "rifle",
		"smg", "armor", "health_big", "rocket", "ammo", "shotgun"]
	var minor := ["health", "ammo", "shard", "health_big", "rifle", "shard", "ammo", "smg", "health", "armor"]
	for i in order.size():
		_add_item(major[i] if i < major.size() else minor[(i - major.size()) % minor.size()], order[i])


func _build_spawns() -> void:
	if nav:
		spawn_spots = _spread(_open_spots(2), 32, 3.0)


func _add_item(kind: String, pos: Vector3) -> Dictionary:
	_next_id += 1
	var it := {"id": _next_id, "kind": "triple" if kind == "powerup" else kind, "pos": pos,
		"random": kind == "powerup", "active": true, "respawn_at": 0.0, "expire": 0.0, "amount": 0, "left": 0.0}
	items.append(it)
	return it


func _reset_item(it: Dictionary) -> void:
	it.active = not (it.random or R.is_power(it.kind))
	it.respawn_at = 0.0 if it.active else now() + R.POWER_FIRST


# ================================================================ oppakken

func _tick_items(t: float) -> void:
	for it in items.duplicate():
		if float(it.expire) > 0.0 and t >= float(it.expire):
			_remove_item(it)
			continue
		if not it.active:
			if t < float(it.respawn_at):
				continue
			if it.random:
				it.kind = R.POWER_IDS.pick_random()
				for tries in 4:
					if not items.any(func(o): return o != it and o.active and o.kind == it.kind):
						break
					it.kind = R.POWER_IDS.pick_random()
			it.active = true
			if R.is_power(it.kind):
				_announce_all("%s ligt klaar!" % R.ITEMS[it.kind].name, "power_up", it.kind)
			_send_item(it)
		for id in game.players:
			if not st.has(id):
				continue
			var d: Vector3 = game.players[id].global_position - it.pos
			if d.x * d.x + d.z * d.z > 0.9 or d.y > 1.4 or d.y < -1.6:
				continue
			if not _take(id, it, t):
				continue
			if not is_bot(id):
				od.picked_up.rpc_id(id, it.kind)
			st[id].dirty = true
			if float(it.expire) > 0.0:
				_remove_item(it)
			else:
				it.active = false
				it.respawn_at = t + (R.POWER_RESPAWN if R.is_power(it.kind) else float(R.ITEMS[it.kind].respawn))
				_send_item(it)
			break


func _take(id: int, it: Dictionary, t: float) -> bool:
	var s: Dictionary = st[id]
	var def: Dictionary = R.ITEMS[it.kind]
	match it.kind:
		"health", "health_big":
			if s.hp >= R.SOFT_MAX:
				return false
			s.hp = mini(R.SOFT_MAX, s.hp + def.amount)
			return true
		"mega":
			if s.hp >= R.HARD_MAX:
				return false
			s.hp = mini(R.HARD_MAX, s.hp + def.amount)
			return true
		"shard", "armor", "armor_heavy":
			if s.armor >= R.HARD_MAX:
				return false
			s.armor = mini(R.HARD_MAX, s.armor + def.amount)
			return true
		"ammo":
			var got := false
			for w in s.ammo:
				if w == R.START_WEAPON or s.ammo[w] >= R.WEAPONS[w].reserve:
					continue
				s.ammo[w] = mini(R.WEAPONS[w].reserve, s.ammo[w] + ceili(R.WEAPONS[w].mag * 0.6))
				got = true
			return got
	if def.has("weapon"):
		var top: int = R.WEAPONS[it.kind].reserve
		if s.ammo.get(it.kind, -1) >= top:
			return false
		var extra: int = it.amount if float(it.expire) > 0.0 else R.WEAPONS[it.kind].mag
		s.ammo[it.kind] = mini(top, int(s.ammo.get(it.kind, 0)) + extra)
		return true
	if def.has("power"):
		var left: float = it.left if float(it.expire) > 0.0 else R.POWER_TIME
		s.power[def.power] = maxf(s.power[def.power], t) + left
		_announce_all("%s heeft %s!" % [game.infos[id].name, def.name], "power_taken", it.kind, id)
		return true
	return false


func _remove_item(it: Dictionary) -> void:
	items.erase(it)
	for peer in game.ready_peers:
		od.item_gone.rpc_id(peer, it.id)


## Bij uitschakelen: huidig wapen en lopende powerups blijven even liggen.
func _drop(id: int) -> void:
	var s: Dictionary = st[id]
	var from: Vector3 = game.players[id].global_position + Vector3.UP * 0.8
	var hit := _ray(from, from + Vector3.DOWN * 30.0)
	if hit.is_empty():
		return
	var left_ammo: int = s.ammo.get(s.weapon, 0)
	if s.weapon != R.START_WEAPON and left_ammo > 0:
		_drop_item(s.weapon, hit.position, maxi(1, left_ammo / 2), 0.0)
	var side := 0
	for k in R.POWER_COUNT:
		var left: float = float(s.power[k]) - now()
		if left > 3.0:
			_drop_item(R.POWER_IDS[k], hit.position + Vector3.FORWARD.rotated(Vector3.UP, side * TAU / 5.0) * 0.5, 0, left)
			side += 1


func _drop_item(kind: String, pos: Vector3, amount: int, left: float) -> void:
	var it := _add_item(kind, pos)
	it.expire = now() + 20.0
	it.amount = amount
	it.left = left
	_send_item(it)


# ================================================================ schieten

func switch_weapon(id: int, weapon: String) -> bool:
	if not _alive(id) or not st[id].ammo.has(weapon):
		return false
	var s: Dictionary = st[id]
	if s.weapon != weapon:
		s.weapon = weapon
		s.next_fire = now() + clampf(float(s.next_fire) - now(), R.SWITCH_TIME * 0.7, 0.5)
		s.dirty = true
		for peer in game.ready_peers:
			if peer != id:
				od.weapon_of.rpc_id(peer, id, weapon)
	return true


func shoot(id: int, weapon: String, yaw: float, pitch: float, aim: bool, seq: int) -> void:
	if not _alive(id) or _pause_until > 0.0 or not is_finite(yaw) or not is_finite(pitch):
		return
	if not switch_weapon(id, weapon):
		return
	var s: Dictionary = st[id]
	s.last_seq = seq
	s.dirty = true
	var d: Dictionary = R.WEAPONS[weapon]
	var t := now()
	var interval := float(d.interval) / (R.TURBO_FIRE if _has(id, R.Power.TURBO) else 1.0)
	if int(s.ammo[weapon]) <= 0 or t < float(s.next_fire) - interval * 0.35:
		return
	if weapon != R.START_WEAPON:
		s.ammo[weapon] -= 1
	s.next_fire = maxf(t, float(s.next_fire)) + interval
	s.protect = 0.0
	var p = game.players[id]
	p.yaw = wrapf(yaw, -PI, PI)
	p.pitch = clampf(pitch, -1.5, 1.5)
	var basis := Basis.from_euler(Vector3(p.pitch, p.yaw, 0.0))
	var from := _eye(id)

	if weapon == "rocket":
		_next_id += 1
		var r := {"id": _next_id, "owner": id, "pos": from, "vel": -basis.z * R.ROCKET_SPEED,
			"die": t + 6.0, "triple": _has(id, R.Power.TRIPLE)}
		rockets.append(r)
		for peer in game.ready_peers:
			od.rocket_fired.rpc_id(peer, r.id, id, r.pos, r.vel)
		return

	var back := 0.12 if is_bot(id) else float(combat._rewind_time(id))
	var spread: float = d.spread[1] if aim else d.spread[0]
	var ends := PackedVector3Array()
	var hits := {}                  # slachtoffer -> [schade, hoofd]
	for i in (R.PELLETS if weapon == "shotgun" else 1):
		var dir := R.pellet(basis, seq, i, spread) if weapon == "shotgun" \
			else R.cone(basis, spread, randf(), randf())
		var res := _trace(id, from, from + dir * float(d.range), t - back)
		ends.append(res.point)
		if res.victim != 0:
			var h: Array = hits.get(res.victim, [0, false])
			h[0] += Weapons.damage_at(weapon, res.dist, res.head)
			h[1] = h[1] or res.head
			hits[res.victim] = h
	for peer in game.ready_peers:
		if peer != id:
			od.shots.rpc_id(peer, id, weapon, ends, not hits.is_empty())
	for v in hits:
		_damage(v, id, float(hits[v][0]), hits[v][1], weapon, _has(id, R.Power.TRIPLE))


func _trace(id: int, from: Vector3, to: Vector3, at_time: float) -> Dictionary:
	var hit := _ray(from, to)
	var end: Vector3 = to if hit.is_empty() else hit.position
	var out := {"point": end, "victim": 0, "dist": from.distance_to(end), "head": false}
	for oid in game.players:
		if oid == id:
			continue
		var base: Vector3 = combat._pos_at(oid, at_time)
		var res: Array = combat._ray_vs_capsule(from, end, base)
		if res.is_empty() or from.distance_to(res[0]) >= out.dist:
			continue
		out.victim = oid
		out.point = res[0]
		out.dist = from.distance_to(res[0])
		out.head = res[0].y - base.y >= Weapons.HEAD_HEIGHT
	return out


func _damage(victim: int, attacker: int, dmg: float, head: bool, weapon: String, triple: bool) -> void:
	if not _alive(victim) or _pause_until > 0.0:
		return
	var v: Dictionary = st[victim]
	if now() < float(v.protect) and victim != attacker:
		return
	if triple:
		dmg *= R.TRIPLE_MULT
	if victim == attacker:
		dmg *= R.SELF_DAMAGE
	if _has(victim, R.Power.SHIELD):
		dmg *= R.SHIELD_MULT
	var total := maxi(1, roundi(dmg))
	var absorbed := mini(v.armor, ceili(total * R.ARMOR_ABSORB))
	v.armor -= absorbed
	var dealt := mini(total - absorbed, v.hp)
	v.hp -= dealt
	v.dirty = true
	var dead: bool = v.hp <= 0
	combat._ensure_stats(victim)
	combat.stats[victim].damage_taken += dealt
	if attacker != victim and combat.stats.has(attacker):
		combat.stats[attacker].damage_dealt += dealt
		if head:
			combat.stats[attacker].headshots += 1
		if not is_bot(attacker):
			combat.hit_confirm.rpc_id(attacker, victim, total, head, dead)
		if not is_bot(victim) and game.players.has(attacker):
			od.hurt.rpc_id(victim, game.players[attacker].global_position)
	if dead:
		_kill(victim, attacker, weapon, head)


# ================================================================ raketten

func _tick_rockets(delta: float) -> void:
	for r in rockets.duplicate():
		var speed: float = r.vel.length()
		var dir: Vector3 = r.vel / speed
		var step := speed * delta
		var boom: bool = now() >= float(r.die)
		var direct := 0
		var hit := _ray(r.pos, r.pos + dir * (step + 0.05))
		if not hit.is_empty():
			step = maxf(0.0, r.pos.distance_to(hit.position) - 0.05)
			boom = true
		for oid in game.players:
			if oid == r.owner:
				continue
			var res: Array = combat._ray_vs_capsule(r.pos, r.pos + dir * maxf(step, 0.01), game.players[oid].global_position)
			if not res.is_empty() and r.pos.distance_to(res[0]) <= step:
				step = r.pos.distance_to(res[0])
				direct = oid
				boom = true
		r.pos += dir * step
		if boom:
			rockets.erase(r)
			_explode(r, direct, dir)
			if _pause_until > 0.0:
				return   # ronde net afgelopen, lijst is leeg


func _explode(r: Dictionary, direct: int, dir: Vector3) -> void:
	for peer in game.ready_peers:
		od.rocket_boom.rpc_id(peer, r.id, r.pos)
	var full := float(R.WEAPONS.rocket.damage)
	for id in game.players.keys():
		if not _alive(id):
			continue
		var p = game.players[id]
		var base: Vector3 = p.global_position
		var near := base + Vector3.UP * clampf(r.pos.y - base.y, 0.1, 1.6)
		var dist := 0.0 if id == direct else maxf(0.0, near.distance_to(r.pos) - 0.35)
		if dist > R.SPLASH_RADIUS:
			continue
		if id != direct and not _ray(r.pos, near).is_empty() and not _ray(r.pos, _eye(id)).is_empty():
			continue   # veilig achter een muur
		var f := 1.0 - dist / R.SPLASH_RADIUS
		var away: Vector3 = (dir + Vector3.UP * 0.4) if id == direct else (base + Vector3.UP * 0.95 - r.pos)
		var push := (away.normalized() + Vector3.UP * 0.25).normalized() * R.KNOCKBACK * lerpf(0.4, 1.0, f)
		p.velocity += push
		p.airborne = true
		if not is_bot(id):
			od.pushed.rpc_id(id, push)
		_damage(id, r.owner, full * (1.0 if id == direct else lerpf(0.15, 0.9, f)), false, "rocket", r.triple)
		if _pause_until > 0.0:
			return


# ================================================================ frags en rondes

func _kill(victim: int, killer: int, weapon: String, head := false) -> void:
	_drop(victim)
	var t := now()
	st[victim].respawn_at = t + R.RESPAWN_TIME
	combat._ensure_stats(victim)
	combat.stats[victim].deaths += 1
	var suicide: bool = killer == victim or not game.infos.has(killer)
	if suicide:
		killer = victim
		combat.stats[victim].kills -= 1
	else:
		combat.stats[killer].kills += 1
		if st.has(killer):
			_medals(killer, victim)
	st[victim].streak = 0
	print("[overdrive] %s -> %s (%s)" % [game.infos[killer].name, game.infos[victim].name, weapon])
	game._remove_player(victim)
	combat._history.erase(victim)
	for peer in game.ready_peers:
		combat.died.rpc_id(peer, victim, killer, weapon, head, R.RESPAWN_TIME)
		for pid in ([victim] if suicide else [killer, victim]):
			combat.set_stats.rpc_id(peer, pid, combat.stats[pid])
	_check_score()


func _medals(killer: int, victim: int) -> void:
	var k: Dictionary = st[killer]
	k.streak += 1
	k.multi = k.multi + 1 if now() - float(k.last_frag) < 3.0 else 1
	k.last_frag = now()
	var medal := ""
	if not _first_frag:
		medal = "Eerste frag!"
	match int(k.streak):
		5: medal = "5 op rij: op dreef!"
		10: medal = "10 op rij: niet te stoppen!"
		15: medal = "15 op rij: overdrive!"
	if k.multi == 2:
		medal = "Dubbelslag!"
	elif k.multi == 3:
		medal = "Driedubbel!"
	elif k.multi > 3:
		medal = "%dx: slachting!" % k.multi
	_first_frag = true
	if not is_bot(killer):
		od.announce.rpc_id(killer, medal if medal != "" else "Frag: %s" % game.infos[victim].name,
			"medal" if medal != "" else "frag", "", 0)


func _ranking() -> Array:
	var ids: Array = game.infos.keys().filter(func(i): return game.infos[i].team >= 0 and combat.stats.has(i))
	ids.sort_custom(func(a, b): return combat.stats[a].kills > combat.stats[b].kills)
	return ids


func _check_score() -> void:
	var r := _ranking()
	if r.is_empty():
		return
	var top: int = combat.stats[r[0]].kills
	var alone: bool = r.size() == 1 or top > int(combat.stats[r[1]].kills)
	if alone and top > 0 and _leader != r[0]:
		if _leader != 0 and not is_bot(_leader) and game.ready_peers.has(_leader):
			od.announce.rpc_id(_leader, "Je bent de koppositie kwijt", "behind", "", 0)
		_leader = r[0]
		if top > 1 and not is_bot(_leader):
			od.announce.rpc_id(_leader, "Je staat voor!", "lead", "", 0)
	if top >= frag_limit or (_sudden and alone):
		_end_round()
	elif frag_limit > 3 and top == frag_limit - 1 and not _one_to_go:
		_one_to_go = true
		_announce_all("%s heeft nog 1 frag nodig!" % game.infos[r[0]].name, "lead")


func _time_up() -> void:
	var r := _ranking()
	if r.size() > 1 and combat.stats[r[0]].kills > 0 and combat.stats[r[0]].kills == combat.stats[r[1]].kills:
		_sudden = true
		_round_ends = INF
		_announce_all("Gelijke stand: de volgende frag wint!", "lead")
		_send_round(0)
	else:
		_end_round()


func _end_round() -> void:
	_pause_until = now() + R.ROUND_PAUSE
	rockets.clear()
	var r := _ranking()
	print("[overdrive] ronde klaar, winnaar: %s" % (game.infos[r[0]].name if r.size() > 0 else "niemand"))
	_send_round(0)


func _new_round() -> void:
	_pause_until = 0.0
	_sudden = false
	_first_frag = false
	_one_to_go = false
	_leader = 0
	_round_ends = now() + round_time
	rockets.clear()
	items = items.filter(func(i): return float(i.expire) == 0.0)
	for it in items:
		_reset_item(it)
	for id in st:
		combat.stats[id] = {"kills": 0, "deaths": 0, "headshots": 0, "damage_dealt": 0, "damage_taken": 0}
		if game.players.has(id):
			for peer in game.ready_peers:
				combat.team_changed.rpc_id(peer, id, 0)   # haalt het lijf weg
			combat._kill_silently(id)
		st[id].respawn_at = 0.0
	_send_items(0)
	_send_round(0)
	_send_scores()


# ================================================================ leven, powerups en versturen

func _tick_status(t: float, delta: float) -> void:
	for id in st:
		if not game.players.has(id):
			continue
		var s: Dictionary = st[id]
		var regen := _has(id, R.Power.REGEN)
		if t >= float(s.decay):
			s.decay = t + 1.0
			if s.hp > R.SOFT_MAX and not regen:
				s.hp -= 1
				s.dirty = true
			if s.armor > R.SOFT_MAX:
				s.armor -= 1
				s.dirty = true
		if regen and s.hp < R.HARD_MAX:
			s.regen += R.REGEN_PER_SEC * delta
			var add := int(s.regen)
			if add > 0:
				s.regen -= add
				s.hp = mini(R.HARD_MAX, s.hp + add)
				s.dirty = true
		var flags := 0
		for k in R.POWER_COUNT:
			if float(s.power[k]) > t:
				flags |= 1 << k
		game.players[id].turbo = flags & (1 << R.Power.TURBO) != 0
		if flags != s.flags:
			s.flags = flags
			s.dirty = true
			for peer in game.ready_peers:
				od.power_flags.rpc_id(peer, id, flags)
		if s.dirty and t >= float(s.next_send):
			_send_state(id)


func _send_state(id: int) -> void:
	var s: Dictionary = st[id]
	s.dirty = false
	s.next_send = now() + 0.05
	if is_bot(id) or not game.ready_peers.has(id):
		return
	var left := PackedFloat32Array()
	for k in R.POWER_COUNT:
		left.append(maxf(0.0, float(s.power[k]) - now()))
	od.my_state.rpc_id(id, s.hp, s.armor, s.ammo, left, s.last_seq)


func _pack(it: Dictionary) -> Array:
	return [it.id, it.kind, it.pos, it.active, it.random]


func _send_item(it: Dictionary) -> void:
	for peer in game.ready_peers:
		od.item_state.rpc_id(peer, _pack(it))


func _send_items(to: int) -> void:
	var list := items.map(_pack)
	for peer in ([to] if to != 0 else game.ready_peers.keys()):
		od.all_items.rpc_id(peer, list)


func _send_round(to: int) -> void:
	var left := -1.0 if _round_ends == INF else maxf(0.0, _round_ends - now())
	var pause := maxf(0.0, _pause_until - now()) if _pause_until > 0.0 else 0.0
	for peer in ([to] if to != 0 else game.ready_peers.keys()):
		od.round_state.rpc_id(peer, left, frag_limit, pause)


func _send_scores() -> void:
	for peer in game.ready_peers:
		for id in combat.stats:
			combat.set_stats.rpc_id(peer, id, combat.stats[id])


func _announce_all(text: String, kind: String, item := "", who := 0) -> void:
	for peer in game.ready_peers:
		od.announce.rpc_id(peer, text, kind, item, who)


# ================================================================ bots

func _tick_bots(t: float, delta: float) -> void:
	if nav == null:
		return
	for id in st.keys():
		if is_bot(id) and _alive(id):
			_think(id, t, delta)
			if _pause_until > 0.0:
				return


func _think(id: int, t: float, delta: float) -> void:
	var s: Dictionary = st[id]
	var p = game.players[id]
	var br: Dictionary = s.brain
	if br.is_empty():
		br.merge({"look": 0.0, "enemy": 0, "seen": 0.0, "since": -1.0, "visible": false, "think": 0.0,
			"path": PackedVector3Array(), "at": 0, "strafe": 1.0, "next_strafe": 0.0, "next_shot": 0.0,
			"stuck": 0.0, "last": p.global_position, "seq": 0})
	var pos: Vector3 = p.global_position
	var eye := _eye(id)

	# Dichtstbijzijnde tegenstander die hij kan zien (6x per seconde is genoeg)
	if t >= float(br.look):
		br.look = t + randf_range(0.12, 0.2)
		var found := 0
		var best_d := 45.0
		for o in game.players:
			if o == id:
				continue
			var d: float = pos.distance_to(game.players[o].global_position)
			if d > best_d or (_has(o, R.Power.GHOST) and d > 5.0) or not _ray(eye, _eye(o)).is_empty():
				continue
			found = o
			best_d = d
		br.visible = found != 0
		if found != 0:
			if br.enemy != found or float(br.since) < 0.0:
				br.enemy = found
				br.since = t
			br.seen = t
		elif t - float(br.seen) > 1.5:
			br.enemy = 0
			br.since = -1.0
	var enemy: int = br.enemy if br.enemy != 0 and game.players.has(br.enemy) else 0
	if enemy == 0:
		br.visible = false

	# Waarheen? Spullen die hij nodig heeft en dichtbij liggen, anders ergens heen.
	if t >= float(br.think) or (br.path.size() > 0 and br.at >= br.path.size()):
		br.think = t + randf_range(3.0, 6.0)
		br.path = nav.path(pos, _goal(id, enemy))
		br.at = 1 if br.path.size() > 1 else 0
	var move := Vector3.ZERO
	while br.at < br.path.size():
		var to: Vector3 = br.path[br.at] - pos
		to.y = 0.0
		if to.length() > 0.45:
			move = to.normalized()
			break
		br.at += 1

	if enemy != 0 and br.visible:
		move = _fight(id, enemy, move, t, delta)
		if not game.players.has(id):
			return   # eigen raket
	elif move != Vector3.ZERO:
		p.yaw = rotate_toward(p.yaw, atan2(-move.x, -move.z), 6.5 * delta)
		p.pitch = move_toward(p.pitch, 0.0, 2.0 * delta)

	# Vast tegen iets aan: springen, daarna een nieuwe route
	var flat := Vector2(pos.x - br.last.x, pos.z - br.last.z).length()
	br.last = pos
	br.stuck = float(br.stuck) + delta if move != Vector3.ZERO and flat < 1.2 * delta else 0.0
	p.in_jump = br.stuck > 0.25 and br.stuck < 0.35
	if br.stuck > 0.9:
		br.stuck = 0.0
		br.think = 0.0
	var local: Vector3 = move.rotated(Vector3.UP, -p.yaw)
	p.in_move = Vector2(local.x, local.z) * 0.82   # iets langzamer dan een speler


func _fight(id: int, enemy: int, move: Vector3, t: float, delta: float) -> Vector3:
	var s: Dictionary = st[id]
	var br: Dictionary = s.brain
	var p = game.players[id]
	var e = game.players[enemy]
	var eye := _eye(id)
	var dist: float = p.global_position.distance_to(e.global_position)
	var ev := Vector3(e.velocity.x, 0, e.velocity.z)
	switch_weapon(id, _best_weapon(s, dist))
	var target: Vector3 = _eye(enemy) - Vector3.UP * 0.35
	if s.weapon == "rocket":
		# voorspellen en op de voeten mikken
		var lead: Vector3 = e.global_position + ev * dist / R.ROCKET_SPEED * 0.7 + Vector3.UP * 0.25
		if _ray(eye, lead).is_empty():
			target = lead
	var aim := target - eye
	var want := atan2(-aim.x, -aim.z)
	p.yaw = rotate_toward(p.yaw, want, 7.3 * delta)
	p.pitch = clampf(atan2(aim.y, Vector2(aim.x, aim.z).length()), -1.5, 1.5)
	var facing := absf(angle_difference(p.yaw, want)) < 0.2
	if facing and not (s.weapon == "rocket" and dist < 3.0) and t - float(br.since) > 0.4 and t >= float(br.next_shot):
		var err := deg_to_rad(1.1 + minf(ev.length(), 9.0) * 0.22)   # bots missen expres
		br.seq += 1
		br.next_shot = t + float(R.WEAPONS[s.weapon].interval) * randf_range(1.1, 1.7)
		var keep: float = p.yaw
		shoot(id, s.weapon, want + randf_range(-err, err), p.pitch + randf_range(-err, err), false, br.seq)
		if not game.players.has(id):
			return move
		p.yaw = keep
	if t > float(br.next_strafe):
		br.next_strafe = t + randf_range(0.4, 1.1)
		br.strafe = -1.0 if randf() < 0.5 else 1.0
	if move == Vector3.ZERO or dist < 9.0:
		var side := Vector3(br.strafe, 0, -0.4 if dist > 7.0 else 0.2).rotated(Vector3.UP, p.yaw)
		side = (side + move * 0.8).normalized()
		if nav.nearest(p.global_position + side * 0.8, 0.5) >= 0:
			return side
		br.strafe = -float(br.strafe)
	return move


func _best_weapon(s: Dictionary, dist: float) -> String:
	var best := R.START_WEAPON
	var top := 1.0
	for w in s.ammo:
		if w == R.START_WEAPON or s.ammo[w] <= 0:
			continue
		var v := 3.0
		match w:
			"rocket": v = 8.0 if dist > 3.5 and dist < 18.0 else 0.5
			"shotgun": v = 9.0 if dist < 8.0 else 1.5
			"sniper": v = 9.0 if dist > 14.0 else 3.0
			"rifle": v = 6.0
			"smg": v = 5.0 if dist < 15.0 else 3.0
		if w == s.weapon:
			v += 1.0
		if v > top:
			top = v
			best = w
	return best


func _goal(id: int, enemy: int) -> Vector3:
	var s: Dictionary = st[id]
	var pos: Vector3 = game.players[id].global_position
	var best := Vector3.INF
	var top := 0.06
	for it in items:
		if not it.active and not (it.random and float(it.respawn_at) - now() < 5.0):
			continue
		var want := 0.0
		var def: Dictionary = R.ITEMS[it.kind]
		if it.random or def.has("power"):
			want = 6.0
		elif def.has("weapon"):
			var have: int = s.ammo.get(it.kind, -1)
			want = 5.0 if have < 0 else (2.0 if have < int(R.WEAPONS[it.kind].mag) / 2 else 0.0)
		else:
			match it.kind:
				"mega": want = 5.0 if s.hp < 180 else 0.0
				"health", "health_big": want = maxf(0.0, (100.0 - s.hp) / 14.0)
				"armor", "armor_heavy": want = 3.5 if s.armor < 100 else 0.0
				"shard": want = 0.6
				"ammo": want = 0.8 if s.ammo.size() > 1 else 0.0
		var v: float = want * randf_range(0.6, 1.4) / (4.0 + pos.distance_to(it.pos))
		if v > top:
			top = v
			best = it.pos
	if best != Vector3.INF:
		return best
	if enemy != 0 and s.hp > 40:
		return game.players[enemy].global_position
	return nav.nodes[randi() % nav.nodes.size()]
