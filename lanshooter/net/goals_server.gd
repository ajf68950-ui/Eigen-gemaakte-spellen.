extends RefCounted
## Serverkant van Redding, Vlaggenroof, Zones en Laatste Team: doelen, rondes,
## score en bots. Wordt gemaakt door net/goals.gd. Schieten, leven en wapens
## blijven in combat.gd. Zelfde regels als ServerGoals.cs in de Unity-versie.

const R := preload("res://shared/goal_rules.gd")
const Kind := R.Kind
const State := R.State
const Phase := R.Phase
const BOT_NAMES := ["Bot Anne", "Bot Bram", "Bot Chris", "Bot Daan", "Bot Eva", "Bot Fleur", "Bot Gijs",
	"Bot Hanna", "Bot Isa", "Bot Jesse", "Bot Kim", "Bot Lars", "Bot Mila", "Bot Noud", "Bot Olaf", "Bot Pien",
	"Bot Ruben", "Bot Sanne", "Bot Tess", "Bot Vera", "Bot Wout", "Bot Yara", "Bot Zoe", "Bot Finn"]
const BOT_ID := -1000              # bots krijgen negatieve ids (geen netwerk-peer)

class Goal:
	var id := 0
	var kind := 0
	var state := 0
	var team := -1
	var sub := 0                   # persoon: houding, zone: 0 = A
	var pos := Vector3.ZERO
	var home := Vector3.ZERO
	var yaw := 0.0
	var progress := 0.0
	var radius := 0.0
	var timer := 0.0
	var who := 0
	var found := false             # is al eens gevonden
	var spot := -1
	var trail := PackedVector3Array()   # spoor van de redder

var goals_node: Node               # net/goals.gd
var game: Node
var combat: Node
var mode := ""
var limit := 0
var round_time := R.ROUND_TIME
var bots_wanted := 0

var phase := Phase.WARMUP
var scores := [0, 0]
var points := {}                   # id -> punten voor het doel
var goals: Array[Goal] = []
var spots: Array = []              # verstopplekken: [positie, yaw, houding]
var bases := [Vector3.ZERO, Vector3.ZERO]
var base_radius := [3.0, 3.0]
var nav: NavGrid
var _area := PackedVector3Array()  # open plekken waar gespeeld wordt
var _brains := {}
var _out := {}                     # Laatste Team: deze ronde al uitgeschakeld
var _ready_in := 4                 # physics-stappen wachten tot de map er echt is
var _next_id := 0
var _ends := INF                   # einde van ronde of pauze
var _began := 0.0
var _dirty := true
var _next_send := 0.0
var _next_score := 0.0
var _next_lost := 0.0
var _next_point := 0.0
var _next_balance := 0.0


func setup(node: Node, bots: int) -> void:
	goals_node = node
	game = node.game
	combat = node.combat
	mode = node.mode
	bots_wanted = clampi(bots, 0, Network.MAX_PER_TEAM * 2)


func now() -> float:
	return Time.get_ticks_msec() / 1000.0


## Straal tegen alleen de map (spelers niet).
func _ray(from: Vector3, to: Vector3) -> Dictionary:
	var q := PhysicsRayQueryParameters3D.create(from, to)
	var ex: Array[RID] = []
	for id in game.players:
		ex.append(game.players[id].get_rid())
	q.exclude = ex
	return game.get_world_3d().direct_space_state.intersect_ray(q)


func _pos(id: int) -> Vector3:
	return game.players[id].global_position


func _eye(id: int) -> Vector3:
	return game.players[id].head.global_position


func _team(id: int) -> int:
	return game.infos[id].team if game.infos.has(id) else -1


func _name(id: int) -> String:
	return str(game.infos[id].name) if game.infos.has(id) else "?"


func _alive(id: int) -> bool:
	return id != 0 and game.players.has(id) and _team(id) >= 0


func _living(team: int) -> int:
	var n := 0
	for id in game.players:
		if _team(id) == team:
			n += 1
	return n


# ================================================================ opzetten

func _build_map_data() -> void:
	var t0 := Time.get_ticks_msec()
	var seeds := []
	for team in game._spawns:
		for m in team:
			seeds.append((m as Node3D).global_position)
	if seeds.is_empty():
		seeds = [Vector3(0, 0.1, -20), Vector3(0, 0.1, 20)]
	nav = NavGrid.build(game.get_world_3d().direct_space_state, seeds)
	if nav == null:
		push_warning("[doelen] geen loopbare vloer gevonden")
	else:
		for i in nav.spots(2):
			_area.append(nav.nodes[i])
	var marked := [_find_base(0), _find_base(1)]
	if mode == R.FLAG and nav:
		var spawns := bases.duplicate()
		for t in 2:
			if not marked[t]:
				bases[t] = _flag_spot(spawns[t], spawns[1 - t])
	if mode == R.RESCUE:
		_find_spots()
	print("[doelen] %d loopbare plekken, %d verstopplekken (%d ms)" % [
		nav.nodes.size() if nav else 0, spots.size(), Time.get_ticks_msec() - t0])


func _markers(group: String) -> Array:
	return game.get_tree().get_nodes_in_group(group).filter(func(n): return n is Node3D)


## Thuisplek van een team: ophaalpunt uit de map, anders het midden van de spawnplekken.
func _find_base(team: int) -> bool:
	for m in _markers("rescue"):
		if int(m.get_meta("team", 0)) == team + 1:
			bases[team] = _on_floor(m.global_position)
			base_radius[team] = float(m.get_meta("radius", 3.0))
			return true
	var mid := Vector3.ZERO
	var list: Array = game._spawns[team]
	if list.is_empty():
		mid = Vector3(0, 0, -20.0 if team == 0 else 20.0)
	for m in list:
		mid += (m as Node3D).global_position / list.size()
	bases[team] = mid
	if nav:
		var n := nav.nearest(mid, 8.0, 8)
		if n < 0 and not list.is_empty():
			n = nav.nearest((list[0] as Node3D).global_position, 4.0)
		if n >= 0:
			bases[team] = nav.nodes[n]
	return false


## Plek voor een vlag: open, en een stuk van de spawn af richting de tegenstander.
## Vlak op de spawn staan er altijd verse verdedigers bij.
func _flag_spot(spawn: Vector3, other: Vector3) -> Vector3:
	var mine := nav.steps_from(nav.nearest(spawn, 3.0))
	var theirs := nav.steps_from(nav.nearest(other, 3.0))
	var far := int(R.FLAG_FROM_SPAWN / NavGrid.CELL)
	var best := spawn
	var top := -INF
	for i in nav.spots(2):
		if mine[i] < 0 or theirs[i] < 0:
			continue
		var v := -absf(mine[i] - far) - theirs[i] * 0.3
		if v > top:
			top = v
			best = nav.nodes[i]
	return best


func _on_floor(pos: Vector3) -> Vector3:
	var n := nav.nearest(pos, 3.0) if nav else -1
	return nav.nodes[n] if n >= 0 else pos


func _far_from_bases(p: Vector3) -> bool:
	return p.distance_to(bases[0]) > 8.0 and p.distance_to(bases[1]) > 8.0


## Verstopplekken uit de map (Marker3D in groep "survivor", metadata "pose"). Zijn
## die er niet, dan langs muren en in hoeken, verspreid over de map.
func _find_spots() -> void:
	for m in _markers("survivor"):
		if nav and nav.nearest(m.global_position, 1.6) < 0:
			push_warning("[doelen] verstopplek op %s is niet te bereiken, overgeslagen" % m.global_position)
			continue
		var pose: int = R.POSES.find(str(m.get_meta("pose", "zit")))
		spots.append([m.global_position, m.global_rotation.y, maxi(pose, 0)])
	if spots.size() >= R.MIN_LOST or nav == null:
		return
	var from := PackedVector3Array()
	for i in nav.spots(1, 3, 5):
		if _far_from_bases(nav.nodes[i]):
			from.append(nav.nodes[i])
	var found := PackedVector3Array()
	for s in spots:
		found.append(s[0])
	var had := found.size()
	found = NavGrid.spread(from, 18, 4.0, found)
	for i in range(had, found.size()):
		spots.append([found[i], _open_yaw(found[i]), i % 3])


## Drie zones uit de map (groep "zone", metadata "name" A, B, C), anders B in het
## midden en A en C aan weerszijden, eerlijk verdeeld naar loopafstand.
func _find_zones() -> PackedVector3Array:
	var res := PackedVector3Array()
	var marked := _markers("zone")
	marked.sort_custom(func(a, b): return str(a.get_meta("name", a.name)) < str(b.get_meta("name", b.name)))
	for m in marked:
		res.append(_on_floor(m.global_position))
	if not res.is_empty() or nav == null:
		return res
	var d0 := nav.steps_from(nav.nearest(bases[0], 3.0))
	var d1 := nav.steps_from(nav.nearest(bases[1], 3.0))
	var nodes := []
	for i in nav.spots(2):
		if d0[i] >= 0 and d1[i] >= 0 and _far_from_bases(nav.nodes[i]):
			nodes.append(i)
	if nodes.is_empty():
		return res
	var skew := func(n: int) -> float: return absf(d0[n] - d1[n]) / maxf(1.0, d0[n] + d1[n])
	var center: Vector3 = (bases[0] + bases[1]) * 0.5
	var pick := func(value: Callable) -> Vector3:
		var best: int = nodes[0]
		var top := -INF
		for n in nodes:
			var v: float = value.call(n)
			if v > top:
				top = v
				best = n
		return nav.nodes[best]
	var b: Vector3 = pick.call(func(n): return -skew.call(n) * 60.0 - nav.nodes[n].distance_to(center))
	var a: Vector3 = pick.call(func(n): return minf(nav.nodes[n].distance_to(b), 25.0) - skew.call(n) * 30.0)
	var c: Vector3 = pick.call(func(n): return minf(minf(nav.nodes[n].distance_to(b), 25.0), nav.nodes[n].distance_to(a)) - skew.call(n) * 30.0)
	return PackedVector3Array([a, b, c])


## De kant op waar het meeste ruimte is.
func _open_yaw(at: Vector3) -> float:
	var far := -1.0
	var yaw := 0.0
	var from := at + Vector3.UP
	for i in 8:
		var a := i * PI / 4.0
		var hit := _ray(from, from + Vector3(-sin(a), 0, -cos(a)) * 40.0)
		var d: float = 40.0 if hit.is_empty() else from.distance_to(hit.position)
		if d > far:
			far = d
			yaw = a
	return yaw


func _add(kind: int, pos: Vector3, team: int) -> Goal:
	_next_id += 1
	var g := Goal.new()
	g.id = _next_id
	g.kind = kind
	g.pos = pos
	g.home = pos
	g.team = team
	goals.append(g)
	return g


# ================================================================ rondes

func _new_match() -> void:
	scores = [0, 0]
	points.clear()
	_out.clear()
	goals.clear()
	_began = now()
	phase = Phase.RUNNING
	_ends = now() + round_time
	match mode:
		R.RESCUE:
			for t in 2:
				_add(Kind.RESCUE, bases[t], t).radius = base_radius[t]
			for i in _lost_wanted():
				_add_lost()
		R.FLAG:
			for t in 2:
				_add(Kind.FLAG, bases[t], t)
		R.ZONES:
			var zones := _find_zones()
			for i in zones.size():
				var g := _add(Kind.ZONE, zones[i], -1)
				g.sub = i
				g.radius = R.ZONE_RADIUS
			_next_point = now() + R.ZONE_POINT_EVERY
		R.LAST_TEAM:
			phase = Phase.WARMUP
			_ends = INF
	for id in combat.stats:
		combat.stats[id] = {"kills": 0, "deaths": 0, "headshots": 0, "damage_dealt": 0, "damage_taken": 0}
		for peer in game.ready_peers:
			combat.set_stats.rpc_id(peer, id, combat.stats[id])
	_respawn_all()
	_next_send = 0.0
	_send_score()


## Iedereen die meedoet opnieuw op zijn spawnplek zetten, met vol leven en vol magazijn.
func _respawn_all() -> void:
	for id in game.infos.keys():
		if _team(id) < 0 or not combat.loadout.has(id):
			continue
		if game.players.has(id):
			combat._kill_silently(id)
			for peer in game.ready_peers:
				combat.team_changed.rpc_id(peer, id, _team(id))   # haalt het oude lijf weg
		combat._server_spawn(id)
		_forget_route(id)


func _end_match(winner: int) -> void:
	phase = Phase.OVER
	_ends = now() + R.ROUND_PAUSE
	for id in game.players:
		game.players[id].in_move = Vector2.ZERO
		game.players[id].in_jump = false
	_news("Gelijkspel!" if winner < 0 else "%s wint!" % game.team_names[winner], winner)
	print("[doelen] einde: %s %d, %s %d" % [game.team_names[0], scores[0], game.team_names[1], scores[1]])
	_send_score()


func _time_up() -> void:
	match phase:
		Phase.OVER:
			_new_match()
		Phase.PAUSE:
			_start_duel()
		Phase.RUNNING:
			if mode == R.LAST_TEAM:
				_duel_time_up()
			else:
				_end_match(-1 if scores[0] == scores[1] else (0 if scores[0] > scores[1] else 1))


func _team_points(t0: int, t1: int) -> void:
	scores[0] += t0
	scores[1] += t1
	_dirty = true
	if maxi(scores[0], scores[1]) >= limit:
		_end_match(-1 if scores[0] == scores[1] else (0 if scores[0] > scores[1] else 1))


func _point(id: int) -> void:
	points[id] = int(points.get(id, 0)) + 1
	_dirty = true


func _news(text: String, team: int, who := 0) -> void:
	print("[doelen] " + text)
	for peer in game.ready_peers:
		goals_node.news.rpc_id(peer, text, team, who)


# ================================================================ elke stap

func tick(delta: float) -> void:
	if _ready_in > 0:
		_ready_in -= 1
		if _ready_in == 0:
			_build_map_data()
			_balance_bots()
			_new_match()
		return
	var t := now()
	if t >= _next_balance:
		_next_balance = t + 1.0
		_balance_bots()
	if t >= _ends:
		_time_up()
	if phase != Phase.OVER:
		match mode:
			R.RESCUE: _tick_rescue(t, delta)
			R.FLAG: _tick_flags(t)
			R.ZONES: _tick_zones(t, delta)
			R.LAST_TEAM: _tick_duel(t)
		_tick_bots(t, delta)
	else:
		for id in game.players:
			game.players[id].in_move = Vector2.ZERO
			game.players[id].in_jump = false
	if t >= _next_send:
		_next_send = t + 0.1
		_send_goals()
	if (_dirty and t >= _next_score - 4.8) or t >= _next_score:
		_send_score()


func welcome(id: int) -> void:
	for pid in combat.stats:
		combat.set_stats.rpc_id(id, pid, combat.stats[pid])
	_dirty = true


func _send_goals() -> void:
	if goals.is_empty() or game.ready_peers.is_empty():
		return
	var list := []
	for g in goals:
		list.append([g.id, g.kind, g.team, g.state, g.sub, g.pos, g.yaw, g.progress, g.radius, g.who])
	for peer in game.ready_peers:
		goals_node.state.rpc_id(peer, list)


func _send_score() -> void:
	_dirty = false
	_next_score = now() + 5.0
	var left := -1.0 if _ends == INF else maxf(0.0, _ends - now())
	for peer in game.ready_peers:
		goals_node.score.rpc_id(peer, phase, scores, limit, left, points)


# ================================================================ Redding

func _lost_wanted() -> int:
	return mini(R.lost_count(_team_size(0) + _team_size(1)), spots.size())


func _followers(id: int) -> int:
	var n := 0
	for g in goals:
		if g.kind == Kind.PERSON and g.state == State.MOVING and g.who == id:
			n += 1
	return n


## Niet waar al iemand zit, en liefst niet onder de ogen van een speler.
func _add_lost() -> void:
	var best := -1
	var top := -INF
	for i in spots.size():
		var at: Vector3 = spots[i][0]
		if goals.any(func(g): return g.kind == Kind.PERSON and (g.spot == i or g.pos.distance_to(at) < 2.0)):
			continue
		var near := 20.0
		for id in game.players:
			near = minf(near, _pos(id).distance_to(at))
		var v := randf() * 15.0 + near * 0.6
		if v > top:
			top = v
			best = i
	if best < 0:
		return
	var g := _add(Kind.PERSON, spots[best][0], -1)
	g.spot = best
	g.yaw = spots[best][1]
	g.sub = spots[best][2]


func _tick_rescue(t: float, delta: float) -> void:
	var lost := goals.filter(func(g): return g.kind == Kind.PERSON)
	if lost.size() >= _lost_wanted():
		_next_lost = t + R.NEW_LOST_AFTER
	elif t >= _next_lost:
		_next_lost = t + R.NEW_LOST_AFTER
		_add_lost()
		_news("Er is weer iemand vermist", -1)
	for g: Goal in lost:
		if g.state == State.MOVING:
			_follow(g, delta)
			if phase == Phase.OVER:
				return
			continue
		if g.state != State.FINDING or not _can_find(g.who, g):
			g.who = _nearest_finder(g)
			g.progress = 0.0
			g.state = State.FINDING if g.who != 0 else (State.DROPPED if g.found else State.IDLE)
			if g.who == 0:
				continue
		g.progress += delta / R.FIND_TIME
		if g.progress < 1.0:
			continue
		g.progress = 0.0
		g.state = State.MOVING
		g.team = _team(g.who)
		g.trail.clear()
		_news(("%s neemt een vermiste mee" if g.found else "%s heeft iemand gevonden") % _name(g.who), g.team, g.who)
		g.found = true


func _nearest_finder(g: Goal) -> int:
	var best := 0
	var near := INF
	for id in game.players:
		var d := _pos(id).distance_to(g.pos)
		if d < near and _can_find(id, g):
			near = d
			best = id
	return best


func _can_find(id: int, g: Goal) -> bool:
	return _alive(id) and R.near(_pos(id), g.pos, R.FIND_RADIUS) and _followers(id) < R.MAX_FOLLOWERS \
		and _ray(_eye(id), g.pos + Vector3.UP * 0.7).is_empty()


## In het spoor van de redder lopen, tot bij zijn ophaalpunt.
func _follow(g: Goal, delta: float) -> void:
	if not _alive(g.who) or _team(g.who) != g.team:
		g.state = State.DROPPED
		g.who = 0
		g.team = -1
		g.trail.clear()
		return
	var lead := _pos(g.who)
	var last := g.trail[-1] if g.trail.size() > 0 else g.pos
	if lead.distance_to(last) > 0.3:
		var floor_hit := _ray(lead + Vector3.UP * 0.5, lead + Vector3.DOWN * 0.6)
		if floor_hit:
			g.trail.append(floor_hit.position)
	var place := 1
	for o in goals:
		if o == g:
			break
		if o.kind == Kind.PERSON and o.state == State.MOVING and o.who == g.who:
			place += 1
	var left := R.FOLLOW_SPEED * delta
	var old := g.pos
	while left > 0.0 and g.trail.size() > 0 and not R.near(g.pos, lead, R.FOLLOW_GAP * place):
		var d := g.pos.distance_to(g.trail[0])
		if d <= left:
			g.pos = g.trail[0]
			g.trail.remove_at(0)
			left -= d
		else:
			g.pos = g.pos.move_toward(g.trail[0], left)
			left = 0.0
	var look := g.pos - old
	look.y = 0.0
	if look.length() < 0.001:
		look = lead - g.pos
	g.yaw = rotate_toward(g.yaw, atan2(-look.x, -look.z), 9.4 * delta)
	if not R.near(g.pos, bases[g.team], base_radius[g.team]):
		return
	goals.erase(g)
	_point(g.who)
	_news("%s heeft iemand gered!" % _name(g.who), g.team, g.who)
	_team_points(int(g.team == 0), int(g.team == 1))


# ================================================================ Vlaggenroof

func _tick_flags(t: float) -> void:
	for g in goals:
		if g.state == State.MOVING:
			if not _alive(g.who) or _team(g.who) == g.team:
				_drop_flag(g, t)
				continue
			g.pos = _pos(g.who)
			g.yaw = game.players[g.who].yaw
			var team := _team(g.who)
			var own: Goal = goals[team]
			if not R.near(g.pos, own.home, R.TOUCH_RADIUS + 0.3):
				continue
			if own.state != State.IDLE:
				if g.progress <= 0.0:
					g.progress = 1.0
					if game.ready_peers.has(g.who):
						goals_node.news.rpc_id(g.who, "Eerst jullie eigen vlag terughalen", -1, g.who)
				continue
			var who := g.who
			_flag_home(g)
			_point(who)
			_news("%s scoort met de vlag!" % _name(who), team, who)
			_team_points(int(team == 0), int(team == 1))
			return
		if g.state == State.DROPPED and t >= g.timer:
			_flag_home(g)
			_news("De vlag van %s staat weer thuis" % game.team_names[g.team], g.team)
			continue
		var best := 0
		var near := INF
		for id in game.players:
			var d := _pos(id).distance_to(g.pos)
			if d < near and _alive(id) and R.near(_pos(id), g.pos, R.TOUCH_RADIUS) \
					and (_team(id) != g.team or g.state == State.DROPPED):
				near = d
				best = id
		if best == 0:
			continue
		if _team(best) == g.team:
			_flag_home(g)
			_news("%s brengt de vlag van %s terug" % [_name(best), game.team_names[g.team]], g.team, best)
		else:
			g.state = State.MOVING
			g.who = best
			g.progress = 0.0
			_news("%s heeft de vlag van %s!" % [_name(best), game.team_names[g.team]], _team(best), best)


func _flag_home(g: Goal) -> void:
	g.state = State.IDLE
	g.who = 0
	g.pos = g.home
	g.yaw = 0.0
	g.progress = 0.0


func _drop_flag(g: Goal, t: float) -> void:
	g.who = 0
	g.progress = 0.0
	var hit := _ray(g.pos + Vector3.UP * 0.8, g.pos + Vector3.DOWN * 30.0)
	if hit.is_empty():
		_flag_home(g)
		return
	g.state = State.DROPPED
	g.pos = hit.position
	g.timer = t + R.FLAG_RETURN
	_news("De vlag van %s ligt op de grond" % game.team_names[g.team], g.team)


# ================================================================ Zones

## progress loopt van -1 (team 2) tot +1 (team 1). Door de 0 heen = weer van niemand.
func _tick_zones(t: float, delta: float) -> void:
	for g in goals:
		var n := [0, 0]
		for id in game.players:
			if _alive(id) and R.near(_pos(id), g.pos, g.radius):
				n[_team(id)] += 1
		var diff := clampi(n[0] - n[1], -R.MAX_CAPTURERS, R.MAX_CAPTURERS)
		var hold: float = [1.0, -1.0, 0.0][g.team]   # -1 = laatste = van niemand
		if diff != 0:
			g.progress = clampf(g.progress + diff * delta / R.CAPTURE_TIME, -1.0, 1.0)
		elif n[0] == 0:
			g.progress = move_toward(g.progress, hold, 0.5 * delta / R.CAPTURE_TIME)
		g.state = State.FINDING if n[0] > 0 and n[1] > 0 else (State.MOVING if absf(g.progress - hold) > 0.01 else State.IDLE)
		if (g.team == 0 and g.progress <= 0.0) or (g.team == 1 and g.progress >= 0.0):
			_news("%s is zone %s kwijt" % [game.team_names[g.team], R.letter(g.sub)], 1 - g.team)
			g.team = -1
		var full := 0 if g.progress >= 1.0 else (1 if g.progress <= -1.0 else -1)
		if full < 0 or g.team == full:
			continue
		g.team = full
		for id in game.players:
			if _team(id) == full and R.near(_pos(id), g.pos, g.radius):
				_point(id)
		_news("%s heeft zone %s" % [game.team_names[full], R.letter(g.sub)], full)
	if t < _next_point:
		return
	_next_point += R.ZONE_POINT_EVERY
	var a := goals.filter(func(g): return g.team == 0).size()
	var b := goals.filter(func(g): return g.team == 1).size()
	if a + b > 0:
		_team_points(a, b)


# ================================================================ Laatste Team

func may_spawn(id: int) -> bool:
	if phase == Phase.OVER:
		return false
	var ok: bool = mode != R.LAST_TEAM or phase == Phase.WARMUP \
		or (phase == Phase.RUNNING and not _out.has(id) and now() - _began < 8.0)
	if not ok and game.ready_peers.has(id):
		goals_node.wait_for_round.rpc_id(id, true)
	return ok


## combat.gd: deze speler is net uitgeschakeld.
func on_death(id: int) -> void:
	_out[id] = true


func _fighters(team: int) -> int:
	var n := 0
	for id in game.infos:
		if _team(id) == team and combat.loadout.has(id):
			n += 1
	return n


func _tick_duel(t: float) -> void:
	var both := _fighters(0) > 0 and _fighters(1) > 0
	if phase != Phase.WARMUP and not both:
		phase = Phase.WARMUP       # niemand meer om tegen te spelen: vrij rondlopen
		_ends = INF
		_out.clear()
		_respawn_all()
		_send_score()
	elif phase == Phase.WARMUP and both:
		_start_duel()
	elif phase == Phase.RUNNING and t - _began > 1.5:
		var a := _living(0)
		var b := _living(1)
		if a == 0 or b == 0:
			_end_duel(0 if a > 0 else (1 if b > 0 else -1), "")


func _start_duel() -> void:
	phase = Phase.RUNNING
	_began = now()
	_ends = _began + R.DUEL_TIME
	_out.clear()
	_respawn_all()
	for peer in game.ready_peers:
		goals_node.wait_for_round.rpc_id(peer, false)
	_news("Ronde %d: schakel het andere team uit" % (scores[0] + scores[1] + 1), -1)
	_send_score()


## Tijd om: het team met de meeste overlevenden wint, bij gelijk het meeste leven.
func _duel_time_up() -> void:
	var sum := [0, 0]
	for id in game.players:
		if _team(id) >= 0:
			sum[_team(id)] += 1000 + int(combat.health.get(id, 0))
	_end_duel(-1 if sum[0] == sum[1] else (0 if sum[0] > sum[1] else 1), "Tijd om. ")


func _end_duel(winner: int, why: String) -> void:
	phase = Phase.PAUSE
	_ends = now() + R.DUEL_PAUSE
	_news(why + ("Niemand wint deze ronde" if winner < 0 else "Ronde voor %s" % game.team_names[winner]), winner)
	for id in game.players:
		if _team(id) == winner and winner >= 0:
			_point(id)
	_team_points(int(winner == 0), int(winner == 1))
	if phase == Phase.PAUSE:
		_send_score()


# ================================================================ bots erbij en eraf

func _team_size(team: int) -> int:
	return combat._team_count(team)


func _bots(team: int) -> Array:
	return game.infos.keys().filter(func(id): return id < 0 and _team(id) == team)


## Genoeg bots, eerlijk verdeeld over de teams. Mensen gaan altijd voor.
func _balance_bots() -> void:
	var humans: int = game.infos.keys().filter(func(id): return id > 0 and _team(id) >= 0).size()
	var want := mini(bots_wanted, Network.MAX_PER_TEAM * 2 - humans)
	var have := _bots(0).size() + _bots(1).size()
	while have > want:
		_drop_bot(0 if not _bots(0).is_empty() and (_team_size(0) >= _team_size(1) or _bots(1).is_empty()) else 1)
		have -= 1
	while have < want:
		_add_bot(0 if _team_size(0) <= _team_size(1) else 1)
		have += 1
	var big := 0 if _team_size(0) > _team_size(1) else 1
	if _team_size(big) - _team_size(1 - big) >= 2 and _drop_bot(big):
		_add_bot(1 - big)


## Plek maken voor een mens in een vol team.
func make_room(team: int) -> void:
	_drop_bot(team)


func _drop_bot(team: int) -> bool:
	var list := _bots(team)
	if list.is_empty():
		return false
	var id: int = list[-1]
	combat._kill_silently(id)
	game.infos.erase(id)
	combat._on_peer_gone(id)
	game.stance.forget(id)
	points.erase(id)
	_brains.erase(id)
	for peer in game.ready_peers:
		game.despawn_remote.rpc_id(peer, id)
	return true


func _add_bot(team: int) -> void:
	var id := BOT_ID
	while game.infos.has(id):
		id -= 1
	var used := {}
	for o in game.infos:
		used[game.infos[o].name] = true
	var free := BOT_NAMES.filter(func(n): return not used.has(n))
	game.infos[id] = {"name": free.pick_random() if not free.is_empty() else "Bot %d" % -id, "team": team}
	combat.loadout[id] = ["rifle", "rifle", "smg", "smg", "sniper", "pistol"].pick_random()
	combat._ensure_stats(id)
	for peer in game.ready_peers:
		game.spawn_remote.rpc_id(peer, id, game.infos[id].name, -1, Vector3.ZERO)
		combat.team_changed.rpc_id(peer, id, team)
	if phase == Phase.RUNNING and may_spawn(id):
		combat._server_spawn(id)
	elif mode == R.LAST_TEAM:
		_out[id] = true


# ================================================================ bots: denken

func _brain(id: int) -> Dictionary:
	if not _brains.has(id):
		_brains[id] = {"look": 0.0, "enemy": 0, "since": -1.0, "path": PackedVector3Array(), "at": 0,
			"target": Vector3.INF, "until": 0.0, "busy": false, "strafe": 0.0, "next_strafe": 0.0,
			"next_shot": 0.0, "stuck": 0.0, "last": Vector3.ZERO}
	return _brains[id]


func _forget_route(id: int) -> void:
	_brains.erase(id)


func _tick_bots(t: float, delta: float) -> void:
	if nav == null:
		return
	for id in game.players.keys():
		if id < 0 and game.players.has(id):
			_think(id, t, delta)


func _think(id: int, t: float, delta: float) -> void:
	var br := _brain(id)
	var p = game.players[id]
	var pos: Vector3 = p.global_position
	if t >= float(br.look):
		br.look = t + randf_range(0.15, 0.25)
		_look(id, br, t)
	var route := _route(id, br, t)
	var move := route
	var speed := 0.84
	var enemy: int = br.enemy if _alive(br.enemy) else 0
	# In Vlaggenroof rent de helft van een team recht op de vlag af, en wie hem heeft
	# recht naar huis. Ze kijken dan vooruit en schieten niet,
	# tot ze vlak bij de drager van hun eigen vlag zijn.
	var run: bool = mode == R.FLAG and route != Vector3.ZERO and (br.busy or (posmod(id, 4) in [1, 2] and not (_hunts(id) and pos.distance_to(goals[_team(id)].pos) < 15.0)))
	if run:
		enemy = 0
		speed = 1.0
	if enemy != 0:
		var dist := pos.distance_to(_pos(enemy))     # na het schot kan hij weg zijn
		var want := _aim(id, enemy, br, t, delta)
		p.yaw = rotate_toward(p.yaw, want, 6.3 * delta)
		# Dragers (vlag of vermiste) lopen door. Anderen ook, maar uitwijkend: zo
		# blijft niemand aan weerszijden van een lange gang op elkaar staan schieten.
		if br.busy:
			speed = 0.68
		else:
			if t > float(br.next_strafe):
				br.next_strafe = t + randf_range(0.6, 1.6)
				br.strafe = randf_range(-1.0, 1.0)
			var side := Vector3(br.strafe, 0, 0).rotated(Vector3.UP, p.yaw)
			move = side + route * (0.9 if dist > 9.0 else 0.35)
			speed = 0.6 * minf(move.length(), 1.0)
			move = move.normalized()
			if nav.nearest(pos + move * 0.8, 0.5) < 0:
				br.strafe = -float(br.strafe)
				move = route
	elif route != Vector3.ZERO:
		p.yaw = rotate_toward(p.yaw, atan2(-route.x, -route.z), 5.2 * delta)
		p.pitch = move_toward(p.pitch, 0.0, delta)
		var st: Dictionary = combat._sv.get(id, {})
		if not st.is_empty() and int(st.mag) < int(Weapons.get_def(st.weapon).mag) / 2:
			combat._start_reload(id)

	# Vast tegen iets aan: springen, daarna een nieuwe route
	var flat := Vector2(pos.x - br.last.x, pos.z - br.last.z).length()
	br.last = pos
	br.stuck = float(br.stuck) + delta if move != Vector3.ZERO and flat < speed * 1.2 * delta else 0.0
	p.in_jump = br.stuck > 0.3 and br.stuck < 0.4
	if br.stuck > 1.0:
		br.stuck = 0.0
		br.until = 0.0
		br.target = Vector3.INF
	var local: Vector3 = move.rotated(Vector3.UP, -p.yaw)
	p.in_move = Vector2(local.x, local.z) * speed


## Dichtstbijzijnde tegenstander die hij kan zien.
func _look(id: int, br: Dictionary, t: float) -> void:
	var found := 0
	var near := 26.0      # verder weg letten ze niet op: anders komt niemand het midden over
	for o in game.players:
		if _team(o) == _team(id) or not _alive(o):
			continue
		var d := _pos(id).distance_to(_pos(o))
		if d < near and _ray(_eye(id), _eye(o)).is_empty():
			near = d
			found = o
	if found == 0:
		br.enemy = 0
		br.since = -1.0
	elif br.enemy != found:
		br.enemy = found
		br.since = t


## Richten en schieten. Geeft de kijkrichting terug die hij wil.
func _aim(id: int, enemy: int, br: Dictionary, t: float, _delta: float) -> float:
	var p = game.players[id]
	var to := _eye(enemy) - Vector3.UP * 0.45 - _eye(id)      # op de borst, niet op het hoofd
	var want := atan2(-to.x, -to.z)
	var pitch := atan2(to.y, Vector2(to.x, to.z).length())
	p.pitch = clampf(pitch, -1.5, 1.5)
	if t - float(br.since) < 0.55 or t < float(br.next_shot) or absf(angle_difference(p.yaw, want)) > 0.25:
		return want
	var st: Dictionary = combat._sv.get(id, {})
	if st.is_empty():
		return want
	if int(st.mag) <= 0:
		combat._start_reload(id)
	else:
		var err := deg_to_rad(2.0 + to.length() * 0.06 + game.players[enemy].velocity.length() * 0.6)   # bots missen expres een beetje, bij rennen meer
		var keep: float = p.yaw
		combat._server_fire(id, want + randf_range(-err, err), pitch + randf_range(-err, err), false)
		p.yaw = keep
	var d := Weapons.get_def(st.weapon)
	br.next_shot = t + float(d.interval) * (randf_range(2.5, 5.0) if d.auto else randf_range(1.5, 2.5))
	return want


# ================================================================ bots: waarheen

## Waar moet deze bot nu meteen heen? Vector3.INF = niks dringends.
func _urgent(id: int) -> Vector3:
	var pos := _pos(id)
	var team := _team(id)
	if mode == R.RESCUE:
		var with := _followers(id)
		var best := Vector3.INF
		var near := 3.0 if with > 0 else 6.0
		if with < R.MAX_FOLLOWERS:
			for g in goals:
				if g.kind != Kind.PERSON or g.state == State.MOVING or (g.state == State.FINDING and g.who != id):
					continue
				var d := pos.distance_to(g.pos)
				if d < near and _ray(_eye(id), g.pos + Vector3.UP * 0.7).is_empty():
					near = d
					best = g.pos
		return bases[team] if best == Vector3.INF and with > 0 else best
	if mode == R.FLAG:
		var own: Goal = goals[team]
		var other: Goal = goals[1 - team]
		if own.state == State.DROPPED:
			return own.pos
		if other.who == id:
			return own.home
		if other.state == State.DROPPED or (other.state == State.IDLE and pos.distance_to(other.pos) < 16.0):
			return other.pos     # zo dichtbij: ervoor rennen
	return Vector3.INF


func _around(p: Vector3, r: float) -> Vector3:
	var o := Vector2.from_angle(randf() * TAU) * r * sqrt(randf())
	var n := nav.nearest(p + Vector3(o.x, 0, o.y), 2.5)
	return nav.nodes[n] if n >= 0 else p


## Vlaggenroof: achter de drager van je eigen vlag aan. Anders houden beide teams elkaars
## vlag vast en scoort niemand. Een op de vier blijft voor de andere vlag gaan als die er nog staat.
func _hunts(id: int) -> bool:
	if mode != R.FLAG or goals.size() != 2:
		return false
	var own: Goal = goals[_team(id)]
	var other: Goal = goals[1 - _team(id)]
	return own.state == State.MOVING and other.who != id and (posmod(id, 4) != 1 or other.state == State.MOVING)


func _wander(id: int) -> Vector3:
	var pos := _pos(id)
	var team := _team(id)
	# Meestal zomaar door het gebouw: een bot weet niet waar de verstopplekken zijn, en jij wilt ook wat vinden
	if mode == R.RESCUE and not spots.is_empty() and randf() < 0.1:
		var at: Vector3 = spots.pick_random()[0]
		for i in 2:      # liever een plek in de buurt
			var q: Vector3 = spots.pick_random()[0]
			if q.distance_to(pos) > 3.0 and q.distance_to(pos) < at.distance_to(pos):
				at = q
		return at
	if mode == R.FLAG:
		if _hunts(id):
			return goals[team].pos
		if posmod(id, 4) == 0:
			return _around(bases[team], 8.0)     # één op de vier bewaakt
		var flag: Goal = goals[1 - team]
		return _around(flag.pos, 5.0) if flag.state == State.MOVING else flag.pos
	if mode == R.ZONES and not goals.is_empty():
		var best := goals[0]
		var least := INF
		for g in goals:
			var v := (g.pos.distance_to(pos) + 6.0) * randf_range(0.5, 1.5)
			if g.team == team and g.state == State.IDLE:
				v *= 4.0
			if v < least:
				least = v
				best = g
		return _around(best.pos, 2.5)
	if mode == R.LAST_TEAM and randf() < 0.5:
		var foes: Array = game.players.keys().filter(func(o): return _alive(o) and _team(o) != team)
		if not foes.is_empty():
			return _around(_pos(foes.pick_random()), 4.0)
	return _area[randi() % _area.size()] if not _area.is_empty() else nav.nodes[randi() % nav.nodes.size()]


## Looprichting (lengte 1 of 0) langs de route naar het doel van deze bot.
func _route(id: int, br: Dictionary, t: float) -> Vector3:
	var pos := _pos(id)
	if t >= float(br.get("next_urgent", 0.0)):
		br.next_urgent = t + randf_range(0.4, 0.6)
		var go := _urgent(id)
		if br.busy and go == Vector3.INF:
			br.until = 0.0
		br.busy = go != Vector3.INF
		if br.busy and (t >= float(br.until) or go.distance_to(br.target) > 1.0):
			_set_route(id, br, go, t + 6.0)
		var hunt := _hunts(id)
		if hunt != br.get("hunt", false) or (hunt and goals[_team(id)].pos.distance_to(br.target) > 4.0):
			br.until = 0.0       # de drager loopt door: route bijstellen
		br.hunt = hunt
	if not br.busy and t >= float(br.until):
		_set_route(id, br, _wander(id), t + 25.0)
	while br.at < br.path.size():
		var to: Vector3 = br.path[br.at] - pos
		to.y = 0.0
		if to.length() > 0.35:
			return to.normalized()
		br.at += 1
		if br.at >= br.path.size() and not br.busy:
			br.until = t + randf_range(0.8, 7.0 if mode == R.ZONES else 2.0)   # aangekomen: even rondkijken
	return Vector3.ZERO


func _set_route(id: int, br: Dictionary, target: Vector3, until: float) -> void:
	br.target = target
	br.path = nav.path(_pos(id), target)
	br.at = 1 if br.path.size() > 1 else 0
	br.until = until if br.path.size() > 0 else now() + 1.0
