extends CanvasLayer
## Scherm van de teammodi met een doel: stand en klok, wat je moet doen, meldingen,
## voortgangsbalk, wijzers naar doelen (blijven aan de rand als ze buiten beeld
## zijn) en het scorebord (Tab, pijltje omhoog op de controller, en aan het eind).

const R := preload("res://shared/goal_rules.gd")
const GOOD := Color(0.55, 0.95, 0.5)
const BAD := Color(1.0, 0.5, 0.4)
const LOST := Color(1.0, 0.85, 0.3)

var goals: Node
var _root: Control
var _font: Font
var _news := ["", 0.0, Color.WHITE]
var _y := 0.0


func _ready() -> void:
	layer = 6
	_root = Control.new()
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.draw.connect(_draw_hud)
	add_child(_root)
	_font = ThemeDB.fallback_font


func news(text: String, team: int) -> void:
	var mine: int = goals.game.my_team
	_news = [text, 3.0, UiTheme.ACCENT if team < 0 or mine < 0 else (GOOD if team == mine else BAD)]


func _process(delta: float) -> void:
	_news[1] -= delta
	_root.visible = not goals.combat.is_menu_open()
	_root.queue_redraw()


func _team_color(team: int) -> Color:
	return (goals.game.TEAM_COLORS[team] as Color).lightened(0.35) if team >= 0 else Color.WHITE


## align: 0 links, 1 midden, 2 rechts
func _text(pos: Vector2, s: String, size: int, col: Color, align := 0) -> void:
	var w := _font.get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
	var at := pos - Vector2(w * align * 0.5, 0)
	_root.draw_string_outline(_font, at, s, HORIZONTAL_ALIGNMENT_LEFT, -1, size, 5, Color(0, 0, 0, col.a * 0.7))
	_root.draw_string(_font, at, s, HORIZONTAL_ALIGNMENT_LEFT, -1, size, col)


func _draw_hud() -> void:
	var size := _root.size
	var over: bool = goals.phase == R.Phase.OVER
	_draw_score(size)
	if _news[1] > 0.0:
		_text(Vector2(size.x / 2, size.y * 0.27), _news[0], 30, Color(_news[2], minf(_news[1] * 2.0, 1.0)), 1)
	if over or Input.is_physical_key_pressed(KEY_TAB) or Input.is_joy_button_pressed(0, JOY_BUTTON_DPAD_UP):
		_draw_board(size, over)
		return
	_y = 88.0
	match goals.mode:
		R.RESCUE: _draw_rescue(size)
		R.FLAG: _draw_flags(size)
		R.ZONES: _draw_zones(size)
		R.LAST_TEAM: _draw_last_team(size)
	if goals.game.my_team < 0:
		_text(Vector2(size.x / 2, size.y - 60), "Je kijkt toe.  M = meedoen", 18, UiTheme.TEXT, 1)


## Bovenin: beide teams met hun punten, de klok en de modus.
func _draw_score(size: Vector2) -> void:
	var x := size.x / 2
	_root.draw_rect(Rect2(x - 230, 10, 460, 56), Color(0, 0, 0, 0.45))
	for t in 2:
		var side := -1.0 if t == 0 else 1.0
		var c: Color = goals.game.TEAM_COLORS[t]
		_root.draw_rect(Rect2(x - 230 if t == 0 else x + 227, 10, 3, 56), c)
		_text(Vector2(x + side * 78, 47), str(goals.scores[t]), 32, _team_color(t), 1)
		var title: String = str(goals.game.team_names[t]) + ("  (jij)" if goals.game.my_team == t else "")
		_text(Vector2(x + side * 216, 34), title.left(14), 15, UiTheme.TEXT, 0 if t == 0 else 2)
	var clock := "tot %d" % goals.limit
	if goals.ends_at > 0.0:
		var left := maxi(0, ceili(goals.ends_at - goals.now()))
		clock = "%d:%02d" % [left / 60, left % 60]
	_text(Vector2(x, 36), clock, 20, UiTheme.TEXT, 1)
	_text(Vector2(x, 56), "%s, tot %d" % [R.MODES[goals.mode].name, goals.limit], 12, UiTheme.TEXT_DIM, 1)


func _task(size: Vector2, text: String) -> void:
	_text(Vector2(size.x / 2, _y), text, 18, UiTheme.TEXT, 1)


func _bar(size: Vector2, text: String, part: float) -> void:
	var box := Rect2(size.x / 2 - 130, size.y * 0.6, 260, 26)
	_root.draw_rect(box, Color(0, 0, 0, 0.55))
	_root.draw_rect(Rect2(box.position, Vector2(box.size.x * clampf(part, 0.0, 1.0), box.size.y)), Color(UiTheme.ACCENT, 0.85))
	_text(box.position + Vector2(130, 19), text, 15, Color.WHITE, 1)


func _draw_rescue(size: Vector2) -> void:
	var missing := 0
	var with := 0
	for i in goals.view.items:
		if i.kind == R.Kind.PERSON:
			if i.state != R.State.MOVING:
				missing += 1
			elif i.mine:
				with += 1
	for i in goals.view.items:
		if i.kind == R.Kind.RESCUE and i.team == goals.game.my_team and with > 0:
			_pointer(size, i.pos + Vector3.UP * 1.6, "Ophaalpunt", GOOD)
		elif i.kind == R.Kind.PERSON and i.state == R.State.DROPPED:
			_pointer(size, i.pos + Vector3.UP * 1.5, "Vermiste", LOST)
		elif i.kind == R.Kind.PERSON and i.state == R.State.FINDING and i.mine:
			_bar(size, "Helpen...", i.progress)
	if with > 0:
		_task(size, "Breng %s naar jullie ophaalpunt" % ("de vermiste" if with == 1 else "%d vermisten" % with))
	else:
		_task(size, "Zoek vermisten: nog %d. Luister naar geroep." % missing)


func _draw_flags(size: Vector2) -> void:
	var own = null
	var other = null
	for i in goals.view.items:
		if i.team == goals.game.my_team:
			own = i
		else:
			other = i
		if not i.mine:
			_pointer(size, i.root.position + Vector3.UP * 2.6, ["Vlag", "", "Vlag onderweg", "Vlag op de grond"][i.state], _team_color(i.team))
	if own == null or other == null:
		return
	if other.mine:
		_task(size, "Breng de vlag naar jullie eigen vlag" if own.state == R.State.IDLE else "Eerst moet jullie eigen vlag terug zijn")
	elif own.state != R.State.IDLE:
		_task(size, "Jullie vlag is weg: haal hem terug")
	else:
		_task(size, "Bescherm de drager van de vlag" if other.state == R.State.MOVING else "Pak de vlag van de tegenstander")


func _draw_zones(size: Vector2) -> void:
	var list: Array = goals.view.items.filter(func(i): return i.kind == R.Kind.ZONE)
	var me = goals.game.local_player
	for k in list.size():
		var i = list[k]
		var box := Rect2(size.x / 2 + (k - (list.size() - 1) / 2.0) * 46.0 - 19.0, 74, 38, 38)
		_root.draw_rect(box, Color(0, 0, 0, 0.5))
		var a := 0.4 + 0.4 * absf(sin(goals.now() * 6.0)) if i.state == R.State.FINDING else 0.85
		var h: float = box.size.y * absf(i.progress)
		_root.draw_rect(Rect2(box.position.x, box.end.y - h, box.size.x, h), Color(goals.game.TEAM_COLORS[0 if i.progress > 0.0 else 1], a))
		_text(box.position + Vector2(19, 27), R.letter(i.sub), 22, Color.WHITE, 1)
		if me == null or not R.near(me.global_position, i.pos, i.radius):
			_pointer(size, i.pos + Vector3.UP * 2.0, "Zone " + R.letter(i.sub), _team_color(i.team))
		elif i.state == R.State.FINDING:
			_bar(size, "Omstreden", absf(i.progress))
		elif i.state == R.State.MOVING:
			_bar(size, "Veroveren...", absf(i.progress))


func _draw_last_team(size: Vector2) -> void:
	var alive := [0, 0]
	var all := [0, 0]
	for id in goals.game.infos:
		var t: int = goals.game.infos[id].team
		if t >= 0:
			all[t] += 1
			alive[t] += int(goals.game.players.has(id))
	if all[0] == 0 or all[1] == 0:
		_task(size, "Wachten op tegenstanders")
	else:
		_task(size, "In leven:  %d  tegen  %d" % alive)
	if goals.game.my_team >= 0 and goals.waiting and not goals.combat.is_alive():
		_text(Vector2(size.x / 2, size.y - 60), "Je doet de volgende ronde weer mee. Kijk intussen rond.", 18, UiTheme.TEXT, 1)


## Naam en afstand op de plek van het doel, of aan de rand als het buiten beeld is.
func _pointer(size: Vector2, world: Vector3, title: String, color: Color) -> void:
	var cam: Camera3D = goals.game.camera
	if cam == null:
		return
	var local := cam.global_transform.affine_inverse() * world
	var half := tan(deg_to_rad(cam.fov) * 0.5)
	var p := Vector2(local.x * size.y / size.x, -local.y) / (maxf(absf(local.z), 0.01) * half * 2.0)
	if local.z > 0.0:          # achter je: onderaan het scherm
		p = Vector2(p.x, maxf(p.y, 0.1)) * 10.0
	var out := maxf(absf(p.x) / 0.44, -p.y / 0.32 if p.y < 0.0 else p.y / 0.33)
	if out > 1.0:
		p /= out
	var dy := world.y - cam.global_position.y
	var level := ", boven" if dy > 3.0 else (", beneden" if dy < -2.5 else "")
	var at := (p + Vector2(0.5, 0.5)) * size
	color.a = 0.7 if out > 1.0 else 0.95
	_text(at, title, 15, color, 1)
	_text(at + Vector2(0, 17), "%d m%s" % [cam.global_position.distance_to(world), level], 13, color, 1)


func _draw_board(size: Vector2, over: bool) -> void:
	var g: Node = goals.game
	var stats: Dictionary = goals.combat.stats
	var teams := [[], []]
	for id in g.infos:
		if g.infos[id].team >= 0:
			teams[g.infos[id].team].append(id)
	var rows := maxi(teams[0].size(), teams[1].size())
	var w := minf(size.x - 60.0, 1000.0)
	var box := Rect2((size.x - w) / 2, 128, w, 112 + rows * 22)
	_root.draw_rect(box, Color(0.03, 0.035, 0.04, 0.88))
	_root.draw_rect(Rect2(box.position, Vector2(w, 3)), UiTheme.ACCENT)
	var title: String = R.MODES[goals.mode].name
	if over:
		title = "GELIJKSPEL" if goals.scores[0] == goals.scores[1] else "%s WINT" % str(g.team_names[0 if goals.scores[0] > goals.scores[1] else 1]).to_upper()
	_text(Vector2(size.x / 2, box.position.y + 36), title, 26, UiTheme.ACCENT, 1)
	var point_name: String = {R.RESCUE: "GERED", R.FLAG: "VLAG", R.ZONES: "ZONE", R.LAST_TEAM: "OVER"}[goals.mode]
	var me := multiplayer.get_unique_id()
	for t in 2:
		var x := box.position.x + 20 + t * w / 2
		var y := box.position.y + 66
		var col := func(k: int) -> float: return x + w / 2 - 40 - (3 - k) * 58
		_text(Vector2(x, y), "%s   %d" % [g.team_names[t], goals.scores[t]], 18, _team_color(t))
		for k in 4:
			_text(Vector2(col.call(k), y), [point_name, "KILLS", "DOOD", "SCHADE"][k], 11, UiTheme.TEXT_DIM, 1)
		teams[t].sort_custom(func(a, b):
			var pa: int = goals.points.get(a, 0)
			var pb: int = goals.points.get(b, 0)
			return pa > pb if pa != pb else int(stats.get(a, {}).get("kills", 0)) > int(stats.get(b, {}).get("kills", 0)))
		for id in teams[t]:
			y += 22
			var c := UiTheme.ACCENT if id == me else (UiTheme.TEXT if g.players.has(id) else UiTheme.TEXT_DIM)
			var s: Dictionary = stats.get(id, {})
			_text(Vector2(x, y), str(g.infos[id].name).left(20), 15, c)
			var vals := [goals.points.get(id, 0), s.get("kills", 0), s.get("deaths", 0), s.get("damage_dealt", 0)]
			for k in 4:
				_text(Vector2(col.call(k), y), str(vals[k]), 15, c, 1)
	if over:
		_text(Vector2(size.x / 2, box.end.y - 12), "Nieuwe ronde over %d s" % maxi(0, ceili(goals.ends_at - goals.now())), 14, UiTheme.TEXT_DIM, 1)
