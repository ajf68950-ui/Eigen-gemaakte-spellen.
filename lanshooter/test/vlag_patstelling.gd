extends SceneTree
## Vlaggenroof: beide teams hebben elkaars vlag al thuis. Dan mag niemand scoren, dus
## moeten de bots achter de drager van hun eigen vlag aan. Meet hoe lang het vastzit:
##   godot --headless --path . --script res://test/vlag_patstelling.gd -- --mode=vlag --bots=7 --map=arena --port=8951
## Eindigt met "klaar, 0 keer vast" als het elke keer binnen anderhalve minuut loskomt.

const TIMES := 2
const LIMIT := 90.0


func _initialize() -> void:
	_run()


func _run() -> void:
	await process_frame
	var net: Node = root.get_node("Network")
	if net.start_server(int(net.parse_args().get("port", 8951))) != OK:
		quit(1)
		return
	change_scene_to_file("res://net/game.tscn")
	var game: Node = null
	while game == null:
		await physics_frame
		game = root.get_node_or_null("Game")
	var sv: RefCounted = game.goals.sv
	while sv.nav == null:
		await physics_frame
	await physics_frame
	var stuck := 0
	for n in TIMES:
		# Per team een levende bot met de vlag van de ander, bij zijn eigen thuisplek
		while [0, 1].any(func(t): return not sv._bots(t).any(sv._alive)):
			await physics_frame
		for t in 2:
			var id: int = sv._bots(t).filter(sv._alive)[0]
			var flag = sv.goals[1 - t]
			flag.state = GoalRules.State.MOVING
			flag.who = id
			game.players[id].global_position = sv.goals[t].home + Vector3(0, 0.1, 0)
			sv._forget_route(id)
		var steps := 0
		while steps < LIMIT * 60 and sv.goals.all(func(g): return g.state == GoalRules.State.MOVING):
			await physics_frame
			steps += 1
		var loose := steps < LIMIT * 60
		stuck += int(not loose)
		print("[patstelling] %d: %s" % [n + 1, "los na %.0f s" % (steps / 60.0) if loose else "zit na %.0f s nog vast" % LIMIT])
	print("[patstelling] klaar, %d keer vast" % stuck)
	quit(1 if stuck > 0 else 0)
