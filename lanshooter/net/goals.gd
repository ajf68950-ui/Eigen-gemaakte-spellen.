extends Node
## Teammodi met een doel: Redding, Vlaggenroof, Zones en Laatste Team. Hangt als
## kind "Goals" onder Game en doet niets zolang de server niet met bijvoorbeeld
## "--mode=redding" is gestart (Docker: LANSHOOTER_MODE=redding).
##
## Net als bij Overdrive staan alle nieuwe berichten hier en niet in game.gd of
## combat.gd, zodat een nieuwe client nog op een oudere teamserver kan spelen.
## De server rekent alles uit in goals_server.gd; hier staan de berichten.

const R := preload("res://shared/goal_rules.gd")
const Server := preload("res://net/goals_server.gd")
const View := preload("res://client/goal_view.gd")
const Hud := preload("res://client/goal_hud.gd")

var game: Node
var combat: Node
var on := false                    # deze server draait een modus met een doel
var mode := R.TEAM
var sv                             # alleen op de server
var _local := false                # server alleen voor deze pc ("tegen bots")

# --- client
var view: Node3D
var hud: CanvasLayer
var phase := R.Phase.WARMUP
var scores := [0, 0]
var limit := 0
var points := {}                   # id -> punten voor het doel
var ends_at := 0.0                 # 0 = geen tijd in beeld
var waiting := false               # Laatste Team: volgende ronde weer mee


func _ready() -> void:
	game = get_parent()
	combat = game.get_node("Combat")
	if not Network.is_server:
		return
	var args := Network.parse_args()
	var wanted := str(Network.setting(args, "mode", "LANSHOOTER_MODE", R.TEAM)).to_lower()
	if not R.MODES.has(wanted):
		push_warning("[server] onbekende modus '%s', het wordt de teammodus. Kies uit: %s" % [wanted, ", ".join(R.MODES.keys())])
	if not R.is_goal_mode(wanted):
		return
	on = true
	mode = wanted
	_local = args.has("local")
	sv = Server.new()
	sv.setup(self, int(Network.setting(args, "bots", "LANSHOOTER_BOTS", 0)))
	sv.limit = maxi(1, int(Network.setting(args, "score", "LANSHOOTER_SCORE_LIMIT", R.MODES[mode].limit)))
	sv.round_time = maxf(30.0, float(Network.setting(args, "minutes", "LANSHOOTER_ROUND_MINUTES", R.ROUND_TIME / 60.0)) * 60.0)
	multiplayer.peer_disconnected.connect(func(_id: int) -> void: sv.points.erase(_id))
	print("[doelen] modus %s: tot %d punten, %d bots" % [R.MODES[mode].name, sv.limit, sv.bots_wanted])


func _physics_process(delta: float) -> void:
	if on and Network.is_server:
		sv.tick(delta)
		if _local:
			game.overdrive.stop_when_empty(delta)


func now() -> float:
	return Time.get_ticks_msec() / 1000.0


## Server: game.gd roept dit aan zodra een nieuwe client binnen is.
func greet(id: int) -> void:
	if on:
		start.rpc_id(id, mode)
		sv.welcome(id)


## Mag deze speler nu het veld in? Alleen in Laatste Team soms niet.
func may_spawn(id: int) -> bool:
	return sv == null or sv.may_spawn(id)


## Er is niemand die mag bewegen of schieten: de eindstand is in beeld.
func frozen() -> bool:
	return on and (sv.phase if sv else phase) == R.Phase.OVER


# ================================================================ server -> client

@rpc("authority", "call_remote", "reliable")
func start(new_mode: String) -> void:
	if on or not R.is_goal_mode(new_mode):
		return
	on = true
	mode = new_mode
	view = View.new()
	view.goals = self
	add_child(view)
	hud = Hud.new()
	hud.goals = self
	add_child(hud)


## Alle doelen in de map, 10x per seconde. Zie goals_server.gd _send_goals().
@rpc("authority", "call_remote", "unreliable_ordered")
func state(list: Array) -> void:
	if view:
		view.read(list)


@rpc("authority", "call_remote", "reliable")
func score(new_phase: int, team_scores: Array, new_limit: int, left: float, new_points: Dictionary) -> void:
	phase = new_phase as R.Phase
	scores = team_scores
	limit = new_limit
	points = new_points
	ends_at = now() + left if left >= 0.0 else 0.0


## Melding midden in beeld. team = voor wie het goed nieuws is (-1 = neutraal).
@rpc("authority", "call_remote", "reliable")
func news(text: String, team: int, who: int) -> void:
	if hud == null:
		return
	hud.news(text, team)
	view.jingle(team, game.my_team)
	if Network.bot_mode:
		print("[client] melding: %s%s" % [text, " (ik)" if who == multiplayer.get_unique_id() else ""])


## Laatste Team: je doet pas de volgende ronde (weer) mee.
@rpc("authority", "call_remote", "reliable")
func wait_for_round(wait: bool) -> void:
	waiting = wait
	if wait and combat.prematch:
		combat.prematch.close()
