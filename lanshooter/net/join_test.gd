extends Control
## Eenvoudig verbindscherm om de netwerkcode te testen.
## Wordt later vervangen door het echte hoofdmenu (client/main_menu.tscn).
## Automatisch verbinden: -- --connect=192.168.1.10 --name=Aljan [--team=Wolven] [--spectator] [--bot [--houdingen]]

var _ip: LineEdit
var _name: LineEdit
var _spec: CheckBox
var _team: LineEdit
var _status: Label


func _ready() -> void:
	Network.connected_to_server.connect(_on_connected)
	Network.connection_failed.connect(func(): _set_status("Verbinden mislukt"))
	_build_ui()
	var args := Network.parse_args()
	Network.bot_mode = args.has("bot")
	Network.bot_stances = args.has("houdingen")
	if args.has("name"):
		_name.text = str(args["name"])
	if args.has("team"):
		_team.text = str(args["team"])
	if args.has("spectator"):
		_spec.button_pressed = true
	if args.has("connect"):
		_ip.text = str(args["connect"])
		_join()


func _build_ui() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	var box := VBoxContainer.new()
	box.position = Vector2(40, 40)
	box.custom_minimum_size = Vector2(320, 0)
	add_child(box)
	var title := Label.new()
	title.text = "LanShooter - verbind met server (test)"
	box.add_child(title)
	_ip = LineEdit.new()
	_ip.placeholder_text = "IP-adres server"
	_ip.text = "127.0.0.1"
	box.add_child(_ip)
	_name = LineEdit.new()
	_name.placeholder_text = "Jouw naam"
	_name.text = "Speler"
	box.add_child(_name)
	_team = LineEdit.new()
	_team.placeholder_text = "Eigen teamnaam (optioneel)"
	box.add_child(_team)
	_spec = CheckBox.new()
	_spec.text = "Alleen kijken (spectator)"
	box.add_child(_spec)
	var btn := Button.new()
	btn.text = "Verbinden"
	btn.pressed.connect(_join)
	box.add_child(btn)
	_status = Label.new()
	box.add_child(_status)


func _join() -> void:
	var args := Network.parse_args()
	var addr := _ip.text.strip_edges()
	var port := Network.DEFAULT_PORT
	if addr.contains(":"):
		port = int(addr.get_slice(":", 1))
		addr = addr.get_slice(":", 0)
	port = int(args.get("port", port))
	Network.player_name = _name.text.strip_edges()
	Network.want_spectator = _spec.button_pressed
	Network.wanted_team_name = _team.text.strip_edges()
	var err := Network.join_server(addr, port)
	_set_status("Verbinden met %s:%d ..." % [addr, port] if err == OK else "Fout %d" % err)


func _on_connected() -> void:
	print("[client] verbonden als peer %d" % multiplayer.get_unique_id())
	get_tree().change_scene_to_file("res://net/game.tscn")


func _set_status(t: String) -> void:
	_status.text = t
	print("[client] " + t)
