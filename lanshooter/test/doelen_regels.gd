extends SceneTree
## Controle van de regels van Redding, Vlaggenroof, Zones en Laatste Team op een
## echte server zonder beeld. Zet bots op de juiste plek en kijkt of de score klopt:
##   godot --headless --path . --script res://test/doelen_regels.gd -- --mode=vlag --bots=4 --map=arena --port=8950
## Doe dit voor elke modus. Eindigt met "klaar, 0 fouten".

var _bad := 0
var _game: Node
var _sv: RefCounted
var _hold := {}                    # bot -> plek waar hij moet blijven staan


func _initialize() -> void:
	_run()


func _check(ok: bool, text: String) -> void:
	print("[regels] %s %s" % ["goed:" if ok else "FOUT:", text])
	_bad += int(not ok)


## Een aantal stappen verder, met bots die stilstaan en niet schieten.
func _steps(seconds: float) -> void:
	for i in int(seconds * 60.0):
		for id in _game.players.keys():
			_sv._forget_route(id)
			_sv._brain(id).merge({"look": INF, "next_urgent": INF, "until": INF}, true)
			var p = _game.players[id]
			p.in_move = Vector2.ZERO
			p.velocity = Vector3.ZERO
			if _hold.has(id):
				p.global_position = _hold[id]
		await physics_frame


func _bot(team: int, n := 0) -> int:
	return _sv._bots(team)[n]


func _park_all() -> void:
	_hold.clear()
	for t in 2:
		for n in _sv._bots(t).size():
			_hold[_bot(t, n)] = _sv._area[(t * 7 + n) * _sv._area.size() / 20]
	# niemand mag per ongeluk op een doel staan
	for id in _hold:
		for g in _sv.goals:
			if _hold[id].distance_to(g.pos) < 5.0:
				_hold[id] += Vector3(0, 60, 0)


func _run() -> void:
	await process_frame
	var net: Node = root.get_node("Network")
	if net.start_server(int(net.parse_args().get("port", 8950))) != OK:
		quit(1)
		return
	change_scene_to_file("res://net/game.tscn")
	while _game == null:
		await physics_frame
		_game = root.get_node_or_null("Game")
	_sv = _game.goals.sv
	while _sv.nav == null:
		await physics_frame
	await physics_frame
	_park_all()
	_check(_game.players.size() == _sv.bots_wanted, "alle bots staan in het veld")
	_check(absi(_sv._team_size(0) - _sv._team_size(1)) <= 1, "teams zijn even groot")
	match _sv.mode:
		"redding": await _rescue()
		"vlag": await _flags()
		"zones": await _zones()
		"laatste": await _last_team()
	print("[regels] %s klaar, %d fouten" % [_sv.mode, _bad])
	quit(1 if _bad > 0 else 0)


func _rescue() -> void:
	var lost: Array = _sv.goals.filter(func(g): return g.kind == GoalRules.Kind.PERSON)
	_check(lost.size() == GoalRules.lost_count(_sv.bots_wanted), "%d vermisten in de map" % lost.size())
	var a := _bot(0)
	var g = lost[0]
	_hold[a] = g.pos + Vector3(0, 0.05, 0)
	await _steps(1.0)
	_check(g.state == GoalRules.State.FINDING, "helpen begint")
	await _steps(1.0)
	_check(g.state == GoalRules.State.MOVING and g.who == a, "vermiste loopt mee")
	_kill(a, _bot(1))
	await _steps(0.2)
	_check(g.state == GoalRules.State.DROPPED, "redder uitgeschakeld: vermiste blijft achter")
	var b := _bot(1, 1)
	_hold[b] = g.pos + Vector3(0, 0.05, 0)
	await _steps(2.0)
	_check(g.who == b and g.team == 1, "ander team neemt hem mee")
	# lopen langs de echte route naar het ophaalpunt
	var path: PackedVector3Array = _sv.nav.path(g.pos, _sv.bases[1])
	_check(path.size() > 1, "route naar het ophaalpunt (%d stappen)" % path.size())
	for p in path:
		_hold[b] = p + Vector3(0, 0.05, 0)
		await _steps(0.1)
	await _steps(1.5)
	_check(_sv.scores == [0, 1], "gered: 0-1 (is %s)" % [_sv.scores])
	_check(not _sv.goals.has(g), "geredde persoon is weg")
	_check(int(_sv.points.get(b, 0)) == 1, "redder krijgt een punt")
	await _steps(8.5)
	_check(_sv.goals.filter(func(x): return x.kind == GoalRules.Kind.PERSON).size() == lost.size(), "er komt een nieuwe vermiste bij")
	await _finish(1)


func _flags() -> void:
	var a := _bot(0)
	var b := _bot(1)
	var own = _sv.goals[0]
	var other = _sv.goals[1]
	_hold[a] = other.pos
	await _steps(0.2)
	_check(other.state == GoalRules.State.MOVING and other.who == a, "vlag gepakt")
	_hold[b] = own.pos
	await _steps(0.2)
	_check(own.who == b, "andere vlag ook gepakt")
	_hold[a] = own.home
	_hold[b] = own.home + Vector3(12, 0, 6)
	await _steps(0.3)
	_check(_sv.scores == [0, 0], "geen punt zolang je eigen vlag weg is")
	_kill(b, a)
	await _steps(0.3)
	_check(own.state == GoalRules.State.DROPPED, "vlag valt op de grond")
	_hold[_bot(0, 1)] = own.pos + Vector3(0, 0.1, 0)
	await _steps(0.3)
	_check(own.state == GoalRules.State.IDLE, "eigen vlag teruggebracht")
	await _steps(0.3)
	_check(_sv.scores == [1, 0], "vlag thuisgebracht: 1-0 (is %s)" % [_sv.scores])
	await _finish(0)


func _zones() -> void:
	_check(_sv.goals.size() == 3, "drie zones")
	var g = _sv.goals[0]
	var a := _bot(0)
	_hold[a] = g.pos
	await _steps(6.3)
	_check(g.team == 0, "één speler verovert in 6 s")
	await _steps(2.6)
	_check(_sv.scores[0] >= 1, "zone geeft punten (is %s)" % [_sv.scores])
	_hold[_bot(1)] = g.pos + Vector3(1, 0, 0)
	await _steps(0.5)
	_check(g.state == GoalRules.State.FINDING and g.team == 0, "beide teams erin: omstreden")
	_hold.erase(a)
	_game.players[a].global_position += Vector3(0, 60, 0)
	_hold[a] = _game.players[a].global_position
	_hold[_bot(1, 1)] = g.pos + Vector3(-1, 0, 0)
	await _steps(6.4)
	_check(g.team == 1, "twee tegenstanders nemen hem in 6 s over")
	await _finish(1)


func _last_team() -> void:
	_check(_sv.phase == GoalRules.Phase.RUNNING, "eerste ronde loopt")
	await _steps(1.6)
	for id in _sv._bots(1):
		_kill(id, _bot(0))
	await _steps(0.2)
	_check(_sv.scores == [1, 0] and _sv.phase == GoalRules.Phase.PAUSE, "team 2 is uitgeschakeld: 1-0")
	await _steps(2.0)
	_check(_sv._living(1) == 0, "niemand komt terug tijdens de ronde")
	await _steps(3.5)
	_check(_sv.phase == GoalRules.Phase.RUNNING and _sv._living(1) == _sv._team_size(1), "nieuwe ronde: iedereen is terug")
	_park_all()
	_kill(_bot(0), _bot(1))
	_sv._ends = _sv.now()
	await _steps(0.1)
	_check(_sv.scores == [1, 1], "tijd om: meeste overlevenden wint")
	await _finish(0)


func _kill(victim: int, killer: int) -> void:
	_hold.erase(victim)
	_game.get_node("Combat").health[victim] = 1
	_game.get_node("Combat")._apply_hit(killer, victim, "rifle", 5.0, false)


## Laatste punt: eindstand, stilstaan, en daarna een schone nieuwe ronde.
func _finish(team: int) -> void:
	_sv._team_points(_sv.limit if team == 0 else 0, _sv.limit if team == 1 else 0)
	_check(_sv.phase == GoalRules.Phase.OVER, "limiet gehaald: einde")
	_hold.clear()
	_sv._ends = _sv.now() + 0.2
	await _steps(0.5)
	_check(_sv.phase != GoalRules.Phase.OVER and _sv.scores == [0, 0], "nieuwe ronde begint op 0-0")
	_check(_game.players.size() == _sv.bots_wanted, "iedereen staat weer in het veld")
