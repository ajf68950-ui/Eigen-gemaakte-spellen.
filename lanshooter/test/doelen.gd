extends SceneTree
## Beelden van de teammodi met een doel, terwijl bots spelen. Start eerst een server:
##   godot --headless --path . -- --server --mode=redding --bots=11 --port=8901
## en daarna dit, met beeld (in de cloud: xvfb-run en --rendering-driver opengl3):
##   godot --path . --script res://test/doelen.gd -- --connect=127.0.0.1 --port=8901 --shots=/map [--bot | --spectator]
## Toeschouwer: foto's vlak bij de doelen. Met --bot: het scherm van een speler.

var _shots := ""
var _seconds := 40.0


func _initialize() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="):
			_shots = a.substr(8)
		elif a.begins_with("--seconds="):
			_seconds = float(a.substr(10))
	_run()


func _run() -> void:
	await process_frame
	change_scene_to_file("res://net/join_test.tscn")
	var game: Node = null
	while game == null or not game.get("goals") or not game.goals.on:
		await process_frame
		game = root.get_node_or_null("Game")
	var start := Time.get_ticks_msec()
	var n := 0
	await create_timer(4.0).timeout
	while is_instance_valid(game) and Time.get_ticks_msec() - start < _seconds * 1000.0:
		var name := "%02d" % n
		if game.local_player == null and game.goals.view.items.size() > 0:
			var item = game.goals.view.items[n % game.goals.view.items.size()]
			name += "_soort%d_staat%d" % [item.kind, item.state]
			_look_at(game, item)
			await create_timer(0.3).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("%s/%s.png" % [_shots, name])
		n += 1
		await create_timer(3.0 if "--bot" in OS.get_cmdline_user_args() else 0.5).timeout
	print("[foto] %d beelden, %d fps" % [n, Engine.get_frames_per_second()])
	quit()


## Camera op een vrije plek een paar meter van het doel.
func _look_at(game: Node, item: Object) -> void:
	var target: Vector3 = item.root.position + Vector3.UP * 0.8
	var away: float = 7.0 if item.radius > 0.0 else 3.0
	var best := target + Vector3(0, 1, away)
	var far := 0.0
	for i in 12:
		var dir := Vector3(cos(i * TAU / 12), 0.35, sin(i * TAU / 12)).normalized()
		var hit: Dictionary = game.get_world_3d().direct_space_state.intersect_ray(
			PhysicsRayQueryParameters3D.create(target, target + dir * away))
		var d: float = target.distance_to(hit.position) - 0.3 if hit else away
		if d > far + 0.1:
			far = d
			best = target + dir * d
	var v := target - best
	game.camera.position = best
	game._yaw = atan2(-v.x, -v.z)
	game._pitch = atan2(v.y, Vector2(v.x, v.z).length())
	game.camera.rotation = Vector3(game._pitch, game._yaw, 0)
