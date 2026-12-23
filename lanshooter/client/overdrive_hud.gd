extends CanvasLayer
## HUD van Overdrive: leven, pantser, wapenbalk, lopende powerups met klok,
## meldingen, je plek in de stand en het scorebord (Tab, of Select op de
## controller, en vanzelf aan het eind van een ronde). Alles met _draw.

const R := preload("res://shared/overdrive_rules.gd")

var od: Node
var _root: Control
var _font: Font
var _big := ["", 0.0, Color.WHITE, 40]
var _small := ["", 0.0, Color.WHITE]
var _pick := ["", 0.0, Color.WHITE]
var _hurt := 0.0
var _menu: Control
var _play_btn: Button


func _ready() -> void:
	layer = 6
	_root = Control.new()
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.draw.connect(_draw_hud)
	add_child(_root)
	_font = ThemeDB.fallback_font
	_build_menu()


# ---------------------------------------------------------------- pauzemenu

func _build_menu() -> void:
	_menu = ColorRect.new()
	_menu.color = Color(0, 0, 0, 0.6)
	_menu.set_anchors_preset(Control.PRESET_FULL_RECT)
	_menu.theme = UiTheme.make()
	_menu.visible = false
	add_child(_menu)
	var center := CenterContainer.new()
	center.set_anchors_preset(Control.PRESET_FULL_RECT)
	_menu.add_child(center)
	var v := VBoxContainer.new()
	v.custom_minimum_size.x = 460
	v.add_theme_constant_override("separation", 10)
	center.add_child(v)
	v.add_child(UiTheme.title_label("OVERDRIVE", 40))
	_button(v, "Verder spelen", close_menu)
	_play_btn = _button(v, "", func():
		od.toggle_play()
		close_menu())
	_button(v, "Naar het hoofdmenu", func(): od.leave_game())
	var info := RichTextLabel.new()
	info.bbcode_enabled = true
	info.fit_content = true
	info.add_theme_font_size_override("normal_font_size", 15)
	info.text = "Loop over wapens, leven en pantser om ze te pakken. Houd springen vast om vaart te houden.\n" \
		+ "Wapens: 1 t/m 6, muiswiel of Q/E, controller LB/RB.  Stand: Tab of Select.\n\nPowerups (30 seconden):\n"
	for id in R.POWER_IDS:
		var d: Dictionary = R.ITEMS[id]
		info.text += "[color=#%s]%s[/color]  %s\n" % [d.color.to_html(false), d.name, d.info]
	v.add_child(info)


func _button(parent: Control, text: String, action: Callable) -> Button:
	var b := Button.new()
	b.text = text
	b.custom_minimum_size.y = 46
	b.pressed.connect(action)
	parent.add_child(b)
	return b


func menu_open() -> bool:
	return _menu.visible


func close_menu() -> void:
	_menu.visible = false
	if od.combat.is_alive():
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _input(event: InputEvent) -> void:
	var key: bool = event is InputEventKey and event.pressed and not event.echo and event.physical_keycode == KEY_ESCAPE
	var pad: bool = event is InputEventJoypadButton and event.pressed and event.button_index == JOY_BUTTON_START
	var back: bool = _menu.visible and event is InputEventJoypadButton and event.pressed and event.button_index == JOY_BUTTON_B
	if not (key or pad or back):
		return
	get_viewport().set_input_as_handled()
	if _menu.visible:
		close_menu()
		return
	_play_btn.text = "Meedoen" if od.game.my_team < 0 else "Alleen kijken"
	_menu.visible = true
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	(_menu.find_children("*", "Button", true, false)[0] as Button).grab_focus()


func hurt() -> void:
	_hurt = 0.35


func picked(kind: String) -> void:
	var d: Dictionary = R.ITEMS[kind]
	var extra := "  +%d" % d.amount if d.has("amount") else ("  %s" % d.info if d.has("info") else "")
	_pick = [str(d.name) + extra, 1.8, d.color]


func announce(text: String, kind: String, item: String) -> void:
	if kind == "power_up" or kind == "power_taken" or kind == "full":
		_small = [text, 3.0, R.ITEMS[item].color if R.ITEMS.has(item) else UiTheme.TEXT]
	else:
		var col: Color = {"frag": UiTheme.TEXT, "behind": Color(1, 0.5, 0.4)}.get(kind, UiTheme.ACCENT)
		_big = [text, 2.2, col, 24 if kind == "frag" else 36]


func _process(delta: float) -> void:
	_big[1] -= delta
	_small[1] -= delta
	_pick[1] -= delta
	_hurt = maxf(0.0, _hurt - delta)
	_root.queue_redraw()


func _text(pos: Vector2, s: String, size: int, col: Color, align := 0) -> void:
	# align: 0 links, 1 midden, 2 rechts
	var w := _font.get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
	var at := pos - Vector2(w * align * 0.5, 0)
	_root.draw_string(_font, at + Vector2(1.5, 1.5), s, HORIZONTAL_ALIGNMENT_LEFT, -1, size, Color(0, 0, 0, col.a * 0.8))
	_root.draw_string(_font, at, s, HORIZONTAL_ALIGNMENT_LEFT, -1, size, col)


func ranking() -> Array:
	var stats: Dictionary = od.combat.stats
	var ids: Array = od.game.infos.keys().filter(func(i): return od.game.infos[i].team >= 0 and stats.has(i))
	ids.sort_custom(func(a, b):
		if stats[a].kills != stats[b].kills:
			return stats[a].kills > stats[b].kills
		return stats[a].deaths < stats[b].deaths)
	return ids


func _draw_hud() -> void:
	var size := _root.size
	var c: Node = od.combat
	var me := multiplayer.get_unique_id()
	var rank := ranking()
	_draw_score(size, me, rank)
	if _small[1] > 0.0:
		_text(Vector2(size.x / 2, size.y * 0.27), _small[0], 20, Color(_small[2], minf(_small[1] * 2.5, 1.0)), 1)
	if _big[1] > 0.0:
		_text(Vector2(size.x / 2, size.y * 0.21), _big[0], _big[3], Color(_big[2], minf(_big[1] * 2.5, 1.0)), 1)
	if od.pause_until > 0.0 or Input.is_physical_key_pressed(KEY_TAB) or Input.is_joy_button_pressed(0, JOY_BUTTON_BACK):
		_draw_board(size, me, rank)
		return
	if c.dead_until > 0.0:
		_root.draw_rect(Rect2(Vector2.ZERO, size), Color(0.25, 0, 0, 0.22))
		_text(size * 0.5 + Vector2(0, -20), "UITGESCHAKELD", 38, Color(1, 0.4, 0.35), 1)
		if c.killed_by != "" and c.killed_by != od.game.infos.get(me, {}).get("name", ""):
			_text(size * 0.5 + Vector2(0, 14), "door %s" % c.killed_by, 18, UiTheme.TEXT, 1)
		return
	if od.game.my_team < 0:
		_text(Vector2(size.x / 2, size.y - 60), "Je kijkt toe.  M = meedoen", 18, UiTheme.TEXT, 1)
		return
	if not c.is_alive():
		return
	if _hurt > 0.0:
		_root.draw_rect(Rect2(Vector2.ZERO, size), Color(0.8, 0.05, 0.02, _hurt * 0.35))
	_draw_status(size, int(c.health.get(me, 100)))
	_draw_weapons(size)
	_draw_powers(size)
	if _pick[1] > 0.0:
		_text(Vector2(size.x / 2, size.y - 112), _pick[0], 18, Color(_pick[2], minf(_pick[1] * 2.0, 1.0)), 1)


func _draw_status(size: Vector2, hp: int) -> void:
	var y := size.y - 92
	_root.draw_rect(Rect2(20, y, 250, 70), Color(0, 0, 0, 0.45))
	var hc := Color(1, 0.35, 0.3) if hp <= 30 else (Color(0.45, 0.75, 1.0) if hp > 100 else Color.WHITE)
	_text(Vector2(30, y + 40), str(hp), 34, hc)
	_text(Vector2(30, y + 58), "LEVEN", 12, UiTheme.TEXT_DIM)
	var ac := Color(1.0, 0.8, 0.3) if od.armor > 0 else UiTheme.TEXT_DIM
	_text(Vector2(150, y + 40), str(od.armor), 34, ac)
	_text(Vector2(150, y + 58), "PANTSER", 12, UiTheme.TEXT_DIM)
	_root.draw_rect(Rect2(20, y + 66, 125.0 * clampf(hp / 200.0, 0, 1), 4), hc)
	_root.draw_rect(Rect2(145, y + 66, 125.0 * clampf(od.armor / 200.0, 0, 1), 4), ac)


func _draw_weapons(size: Vector2) -> void:
	var w := 96.0
	var x := size.x / 2 - w * R.WEAPON_ORDER.size() / 2.0
	for i in R.WEAPON_ORDER.size():
		var id: String = R.WEAPON_ORDER[i]
		var have: bool = od.ammo.has(id)
		var cur: bool = od.weapon == id
		var n: int = od.ammo_of(id)
		var box := Rect2(x + i * w + 2, size.y - 78, w - 4, 54)
		_root.draw_rect(box, Color(0.55, 0.33, 0.1, 0.85) if cur else Color(0, 0, 0, 0.45 if have else 0.2))
		if cur:
			_root.draw_rect(Rect2(box.position, Vector2(box.size.x, 3)), UiTheme.ACCENT)
		var col := UiTheme.TEXT if have and n > 0 else Color(0.6, 0.6, 0.6, 0.55)
		_text(box.position + Vector2(box.size.x / 2, 20), "%d %s" % [i + 1, R.WEAPON_SHORT[id]], 13, col, 1)
		_text(box.position + Vector2(box.size.x / 2, 44), "-" if not have else ("∞" if id == R.START_WEAPON else str(n)), 20, col, 1)


func _draw_powers(size: Vector2) -> void:
	var y := size.y * 0.42
	for k in R.POWER_COUNT:
		var left: float = od.power_left(k)
		if left <= 0.0:
			continue
		var d: Dictionary = R.ITEMS[R.POWER_IDS[k]]
		_root.draw_rect(Rect2(20, y, 220, 38), Color(0, 0, 0, 0.45))
		_root.draw_rect(Rect2(20, y + 34, 220.0 * clampf(left / R.POWER_TIME, 0, 1), 4), d.color)
		_text(Vector2(32, y + 25), "%s  %d" % [d.name, ceili(left)], 18, d.color)
		y += 44
		var a := 0.05 if left > 3.0 else 0.03 + 0.06 * absf(sin(od.now() * 6.0))
		_root.draw_rect(Rect2(Vector2.ZERO, size), Color(d.color, a))


func _draw_score(size: Vector2, me: int, rank: Array) -> void:
	var infos: Dictionary = od.game.infos
	var stats: Dictionary = od.combat.stats
	var line := "OVERDRIVE"
	var i := rank.find(me)
	if i >= 0:
		line = "Jij  %d   (%de)" % [stats[me].kills, i + 1]
		var other: int = 0 if rank.size() < 2 else (rank[1] if i == 0 else rank[0])
		if other != 0:
			line += "     %s  %d" % [infos[other].name, stats[other].kills]
	elif rank.size() > 0:
		line = "%s  %d" % [infos[rank[0]].name, stats[rank[0]].kills]
	var clock := "volgende frag wint"
	if od.round_end > 0.0:
		var left := maxi(0, ceili(od.round_end - od.now()))
		clock = "%d:%02d   tot %d frags" % [left / 60, left % 60, od.frag_limit]
	_root.draw_rect(Rect2(size.x / 2 - 190, 10, 380, 52), Color(0, 0, 0, 0.45))
	_text(Vector2(size.x / 2, 32), line, 18, UiTheme.ACCENT, 1)
	_text(Vector2(size.x / 2, 53), clock, 14, UiTheme.TEXT_DIM, 1)


func _draw_board(size: Vector2, me: int, rank: Array) -> void:
	var infos: Dictionary = od.game.infos
	var stats: Dictionary = od.combat.stats
	var rows := mini(rank.size(), 24)
	var h := 96.0 + rows * 22.0
	var box := Rect2(size.x / 2 - 320, maxf(70.0, (size.y - h) / 2), 640, h)
	_root.draw_rect(box, Color(0.03, 0.035, 0.04, 0.88))
	_root.draw_rect(Rect2(box.position, Vector2(box.size.x, 3)), UiTheme.ACCENT)
	var title := "OVERDRIVE"
	if od.pause_until > 0.0 and rows > 0:
		title = "JIJ WINT!" if rank[0] == me else "%s WINT" % str(infos[rank[0]].name).to_upper()
	_text(Vector2(size.x / 2, box.position.y + 38), title, 28, UiTheme.ACCENT, 1)
	var cols := [["FRAGS", 330], ["DOOD", 410], ["HOOFD", 490], ["SCHADE", 590]]
	var y := box.position.y + 66
	for col in cols:
		_text(Vector2(box.position.x + col[1], y), col[0], 12, UiTheme.TEXT_DIM, 1)
	for i in rows:
		y += 22
		var id: int = rank[i]
		var s: Dictionary = stats[id]
		var tc := UiTheme.ACCENT if id == me else UiTheme.TEXT
		_root.draw_rect(Rect2(box.position.x + 18, y - 11, 8, 8), R.color_of(id))
		_text(Vector2(box.position.x + 36, y), "%d.  %s" % [i + 1, infos[id].name], 16, tc)
		var vals := [s.kills, s.deaths, s.headshots, s.damage_dealt]
		for k in 4:
			_text(Vector2(box.position.x + cols[k][1], y), str(vals[k]), 16, tc, 1)
	if od.pause_until > 0.0:
		_text(Vector2(size.x / 2, box.end.y - 6), "Nieuwe ronde over %d s" % maxi(0, ceili(od.pause_until - od.now())), 13, UiTheme.TEXT_DIM, 1)
