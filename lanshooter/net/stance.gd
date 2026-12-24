extends Node
## Houding over het netwerk (node "Stance" onder Game). Los van game.gd, zodat
## de bestaande berichten niet veranderen: een oude server of client blijft
## werken, alleen zonder hurken, liggen en leunen.
##
## Server zegt hallo -> client antwoordt -> client stuurt elke stap zijn wens,
## server stuurt ieders echte houding mee op het tempo van de snapshots.

var active := false      # client: deze server kent houdingen
var input := StanceInput.new()

@onready var game: Node = get_parent()
var _peers := {}         # server: clients die houdingen kennen
var _seq := 0
var _last_seq := {}
var _timer := 0.0


## Server: bij het meedoen van een nieuwe client.
func greet(id: int) -> void:
	hello.rpc_id(id)


@rpc("authority", "call_remote", "reliable")
func hello() -> void:
	active = true
	hello_back.rpc_id(1)


@rpc("any_peer", "call_remote", "reliable")
func hello_back() -> void:
	if Network.is_server:
		_peers[multiplayer.get_remote_sender_id()] = true


func forget(id: int) -> void:
	_peers.erase(id)
	_last_seq.erase(id)


## Client, elke stap vóór simulate(): toetsen lezen en doorsturen. Geeft terug
## of er gesprongen mag worden.
func client_step(p: Node, delta: float, jump: bool, blocked: bool) -> bool:
	if not active or game.overdrive.on:
		return jump   # Overdrive: alleen rechtop, Q/E en LB/RB wisselen daar wapens
	if Network.bot_mode:
		if Network.bot_stances:
			_bot_stance()
			jump = false
	else:
		jump = input.update(delta, jump, blocked, p.body.can_lie)
	p.in_stance = input.stance
	p.in_lean = input.lean
	_seq += 1
	submit.rpc_id(1, _seq, input.stance, input.lean)
	return jump


@rpc("any_peer", "call_remote", "unreliable_ordered")
func submit(seq: int, stance: int, lean: float) -> void:
	if not Network.is_server or game.overdrive.on:
		return
	var id := multiplayer.get_remote_sender_id()
	var p = game.players.get(id)
	if p == null or seq <= int(_last_seq.get(id, 0)):
		return
	_last_seq[id] = seq
	p.in_stance = clampi(stance, BodyPose.STAND, BodyPose.PRONE)
	p.in_lean = clampf(lean, -1.0, 1.0)


func _physics_process(delta: float) -> void:
	if not Network.is_server or game.overdrive.on or _peers.is_empty():
		return
	_timer += delta
	if _timer < 1.0 / Network.SNAPSHOT_RATE:
		return
	_timer -= 1.0 / Network.SNAPSHOT_RATE
	var states := []
	for id in game.players:
		var p = game.players[id]
		states.append([id, p.low, p.lean])
	for peer in _peers:
		poses.rpc_id(peer, states)


@rpc("authority", "call_remote", "unreliable_ordered")
func poses(states: Array) -> void:
	var now := Time.get_ticks_msec() / 1000.0
	for s in states:
		var p = game.players.get(s[0])
		if p != null and p != game.local_player:
			p.push_pose(now, s[1], s[2])


## Testbots met --houdingen: elke 3 seconden een andere houding.
func _bot_stance() -> void:
	var step: Array = [[0, 0], [1, 0], [2, 0], [0, -1], [0, 1], [1, 1]][int(Time.get_ticks_msec() / 3000.0) % 6]
	input.stance = step[0]
	input.lean = step[1]
