extends CanvasLayer
## Scherm vóór je meedoet: eerst een team kiezen, daarna een wapen.
## Komt vanzelf bij binnenkomst op een server, en later terug met M
## (of Select/Share op de controller) om van team of wapen te wisselen.
## Alle keuzes gaan als verzoek naar de server; die beslist (bijv. team vol).

const WeaponView := preload("res://player/weapon_view.gd")
const LOADOUT_PATH := "user://loadout.cfg"

var combat: Node

var _root: Control
var _team_page: Control
var _weapon_page: Control
var _team_cards: Array = []       # per team: {"name", "count", "list", "button", "panel"}
var _msg: Label
var _mode_info: Label             # uitleg van de spelmodus
var _rename: LineEdit
var _close_btn: Button
var _weapon_buttons := {}
var _sel_weapon := ""
var _w_name: Label
var _w_kind: Label
var _w_info: Label
var _w_bars: VBoxContainer
var _w_ammo: Label
var _preview_holder: Node3D
var _preview_vp: SubViewport
var _deploy: Button
var _open := false
var _refresh_t := 0.0
var _chosen_team := -99


func _ready() -> void:
	layer = 20
	_build()
	_root.visible = false
	combat.team_reply.connect(_on_team_reply)
	var cfg := ConfigFile.new()
	cfg.load(LOADOUT_PATH)
	_sel_weapon = str(cfg.get_value("loadout", "weapon", Weapons.DEFAULT))
	if not Weapons.is_valid(_sel_weapon):
		_sel_weapon = Weapons.DEFAULT
	if Network.want_spectator:
		return
	if Network.bot_mode:
		# testbots kiezen zelf: automatisch team, willekeurig wapen
		_auto_bot.call_deferred()
		return
	open.call_deferred(true)


func _auto_bot() -> void:
	combat.request_team.rpc_id(1, combat.AUTO_TEAM)
	var args := Network.parse_args()
	var w: String = str(args.get("weapon", Weapons.ORDER.pick_random()))
	combat.request_loadout.rpc_id(1, w if Weapons.is_valid(w) else Weapons.DEFAULT)


func is_open() -> bool:
	return _open


func open(_first: bool) -> void:
	_open = true
	_root.visible = true
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	_msg.text = ""
	_show_team_page()


func close() -> void:
	if not _open:
		return
	_open = false
	_root.visible = false
	if combat.is_alive():
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _unhandled_input(event: InputEvent) -> void:
	if not _open:
		return
	var back: bool = (event is InputEventKey and event.pressed and event.physical_keycode == KEY_ESCAPE) \
		or (event is InputEventJoypadButton and event.pressed and event.button_index == JOY_BUTTON_B)
	if back:
		if _weapon_page.visible:
			_show_team_page()
		elif combat.is_alive() or combat.dead_until > 0.0:
			close()
		get_viewport().set_input_as_handled()


func _process(delta: float) -> void:
	if not _open:
		return
	_refresh_t -= delta
	if _refresh_t <= 0.0:
		_refresh_t = 0.5
		_refresh_teams()
	if _preview_holder:
		_preview_holder.rotation.y += delta * 0.5


# ================================================================ bouwen

func _build() -> void:
	_root = Control.new()
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.theme = UiTheme.make()
	add_child(_root)
	var dim := ColorRect.new()
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.color = Color(0.02, 0.025, 0.03, 0.82)
	_root.add_child(dim)
	# dunne oranje lijn bovenaan voor een strak "militair" kader
	var line := ColorRect.new()
	line.color = UiTheme.ACCENT
	line.set_anchors_preset(Control.PRESET_TOP_WIDE)
	line.custom_minimum_size.y = 3
	_root.add_child(line)

	var margin := MarginContainer.new()
	margin.set_anchors_preset(Control.PRESET_FULL_RECT)
	for side in ["left", "right"]:
		margin.add_theme_constant_override("margin_" + side, 64)
	margin.add_theme_constant_override("margin_top", 40)
	margin.add_theme_constant_override("margin_bottom", 36)
	_root.add_child(margin)
	var stack := Control.new()
	margin.add_child(stack)
	_team_page = _build_team_page()
	stack.add_child(_team_page)
	_weapon_page = _build_weapon_page()
	stack.add_child(_weapon_page)


func _header(parent: Control, step: String, title: String, sub: String) -> void:
	var s := Label.new()
	s.text = step
	s.add_theme_color_override("font_color", UiTheme.ACCENT)
	s.add_theme_font_size_override("font_size", 14)
	parent.add_child(s)
	var t := Label.new()
	t.text = title
	t.add_theme_font_size_override("font_size", 38)
	parent.add_child(t)
	var u := Label.new()
	u.text = sub
	u.add_theme_color_override("font_color", UiTheme.TEXT_DIM)
	parent.add_child(u)


func _build_team_page() -> Control:
	var v := VBoxContainer.new()
	v.set_anchors_preset(Control.PRESET_FULL_RECT)
	v.add_theme_constant_override("separation", 14)
	_header(v, "STAP 1 VAN 2", "KIES JE TEAM", "Maximaal %d spelers per team. Zit een team vol, dan kun je toekijken." % Network.MAX_PER_TEAM)
	_mode_info = Label.new()
	_mode_info.add_theme_font_size_override("font_size", 18)
	_mode_info.visible = false
	v.add_child(_mode_info)

	var row := HBoxContainer.new()
	row.size_flags_vertical = Control.SIZE_EXPAND_FILL
	row.add_theme_constant_override("separation", 24)
	v.add_child(row)
	for t in 2:
		_team_cards.append(_team_card(row, t))

	var bottom := HBoxContainer.new()
	bottom.add_theme_constant_override("separation", 12)
	v.add_child(bottom)
	var auto := Button.new()
	auto.text = "Automatisch"
	auto.pressed.connect(_pick_team.bind(combat.AUTO_TEAM))
	bottom.add_child(auto)
	var spec := Button.new()
	spec.text = "Toekijken"
	spec.pressed.connect(_pick_team.bind(-1))
	bottom.add_child(spec)
	_rename = LineEdit.new()
	_rename.placeholder_text = "Eigen teamnaam (optioneel)"
	_rename.custom_minimum_size.x = 300
	_rename.max_length = 24
	_rename.text = Network.wanted_team_name
	_rename.tooltip_text = "Alleen als jouw team nog 'Team 1' of 'Team 2' heet."
	bottom.add_child(_rename)
	var sp := Control.new()
	sp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	bottom.add_child(sp)
	var leave := Button.new()
	leave.text = "Naar het hoofdmenu"
	leave.pressed.connect(func() -> void: combat.game.overdrive.leave_game())
	bottom.add_child(leave)
	_close_btn = Button.new()
	_close_btn.text = "Sluiten"
	_close_btn.pressed.connect(close)
	bottom.add_child(_close_btn)
	_msg = Label.new()
	_msg.add_theme_color_override("font_color", Color(1, 0.45, 0.35))
	v.add_child(_msg)
	return v


func _team_card(parent: Control, t: int) -> Dictionary:
	var col: Color = combat.game.TEAM_COLORS[t]
	var panel := PanelContainer.new()
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.07, 0.08, 0.09, 0.92)
	sb.border_color = Color(col, 0.9)
	sb.border_width_top = 4
	sb.set_border_width(SIDE_LEFT, 1)
	sb.set_border_width(SIDE_RIGHT, 1)
	sb.set_border_width(SIDE_BOTTOM, 1)
	sb.set_content_margin_all(22)
	panel.add_theme_stylebox_override("panel", sb)
	parent.add_child(panel)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	panel.add_child(v)
	var name_l := Label.new()
	name_l.add_theme_font_size_override("font_size", 30)
	v.add_child(name_l)
	var count := Label.new()
	count.add_theme_color_override("font_color", col.lightened(0.35))
	v.add_child(count)
	# 12 vakjes: zie in één oogopslag hoe vol het team is
	var slots := HBoxContainer.new()
	slots.add_theme_constant_override("separation", 4)
	v.add_child(slots)
	for i in Network.MAX_PER_TEAM:
		var r := ColorRect.new()
		r.custom_minimum_size = Vector2(18, 6)
		slots.add_child(r)
	var list := Label.new()
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_color_override("font_color", UiTheme.TEXT_DIM)
	list.autowrap_mode = TextServer.AUTOWRAP_WORD
	v.add_child(list)
	var b := Button.new()
	b.custom_minimum_size.y = 46
	b.pressed.connect(_pick_team.bind(t))
	v.add_child(b)
	return {"name": name_l, "count": count, "slots": slots, "list": list, "button": b, "color": col, "style": sb}


func _build_weapon_page() -> Control:
	var v := VBoxContainer.new()
	v.set_anchors_preset(Control.PRESET_FULL_RECT)
	v.add_theme_constant_override("separation", 14)
	_header(v, "STAP 2 VAN 2", "KIES JE WAPEN", "Je wapen geldt tot je een ander kiest. Wissel later met M.")

	var row := HBoxContainer.new()
	row.size_flags_vertical = Control.SIZE_EXPAND_FILL
	row.add_theme_constant_override("separation", 24)
	v.add_child(row)

	var list := VBoxContainer.new()
	list.custom_minimum_size.x = 300
	list.add_theme_constant_override("separation", 8)
	row.add_child(list)
	for id in Weapons.ORDER:
		var d := Weapons.get_def(id)
		var b := Button.new()
		b.text = "%s\n%s" % [d.name, d.kind]
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		b.custom_minimum_size.y = 64
		b.toggle_mode = true
		b.pressed.connect(_select_weapon.bind(id))
		b.focus_entered.connect(_select_weapon.bind(id))
		list.add_child(b)
		_weapon_buttons[id] = b

	var detail := PanelContainer.new()
	detail.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(detail)
	var dv := VBoxContainer.new()
	dv.add_theme_constant_override("separation", 8)
	detail.add_child(dv)

	# draaiend 3D-voorbeeld van het wapen
	var svc := SubViewportContainer.new()
	svc.stretch = true
	svc.custom_minimum_size = Vector2(0, 160)
	svc.size_flags_vertical = Control.SIZE_EXPAND_FILL
	dv.add_child(svc)
	_preview_vp = SubViewport.new()
	_preview_vp.transparent_bg = true
	_preview_vp.own_world_3d = true
	_preview_vp.msaa_3d = Viewport.MSAA_2X
	svc.add_child(_preview_vp)
	var cam := Camera3D.new()
	cam.position = Vector3(0, 0.08, 1.15)
	cam.fov = 40
	_preview_vp.add_child(cam)
	var key := DirectionalLight3D.new()
	key.rotation = Vector3(-0.6, 0.7, 0)
	key.light_energy = 1.4
	_preview_vp.add_child(key)
	var fill := DirectionalLight3D.new()
	fill.rotation = Vector3(-0.2, -2.4, 0)
	fill.light_energy = 0.5
	fill.light_color = Color(0.7, 0.8, 1.0)
	_preview_vp.add_child(fill)
	var env := WorldEnvironment.new()
	env.environment = Environment.new()
	env.environment.background_mode = Environment.BG_COLOR
	env.environment.background_color = Color(0, 0, 0, 0)
	env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.environment.ambient_light_color = Color(0.45, 0.47, 0.5)
	_preview_vp.add_child(env)

	var info_row := HBoxContainer.new()
	info_row.add_theme_constant_override("separation", 28)
	dv.add_child(info_row)
	var txt := VBoxContainer.new()
	txt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	info_row.add_child(txt)
	_w_name = Label.new()
	_w_name.add_theme_font_size_override("font_size", 26)
	txt.add_child(_w_name)
	_w_kind = Label.new()
	_w_kind.add_theme_color_override("font_color", UiTheme.ACCENT)
	_w_kind.add_theme_font_size_override("font_size", 15)
	txt.add_child(_w_kind)
	_w_info = Label.new()
	_w_info.add_theme_color_override("font_color", UiTheme.TEXT_DIM)
	_w_info.autowrap_mode = TextServer.AUTOWRAP_WORD
	txt.add_child(_w_info)
	_w_ammo = Label.new()
	_w_ammo.add_theme_color_override("font_color", UiTheme.TEXT_DIM)
	_w_ammo.add_theme_font_size_override("font_size", 14)
	_w_ammo.autowrap_mode = TextServer.AUTOWRAP_WORD
	txt.add_child(_w_ammo)
	_w_bars = VBoxContainer.new()
	_w_bars.add_theme_constant_override("separation", 4)
	info_row.add_child(_w_bars)

	var bottom := HBoxContainer.new()
	bottom.add_theme_constant_override("separation", 12)
	v.add_child(bottom)
	var back := Button.new()
	back.text = "Terug"
	back.pressed.connect(_show_team_page)
	bottom.add_child(back)
	var sp := Control.new()
	sp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	bottom.add_child(sp)
	_deploy = Button.new()
	_deploy.text = "INZETTEN"
	_deploy.custom_minimum_size = Vector2(220, 50)
	_deploy.add_theme_font_size_override("font_size", 22)
	_deploy.pressed.connect(_deploy_pressed)
	bottom.add_child(_deploy)
	return v


# ================================================================ team

func _show_team_page() -> void:
	_team_page.visible = true
	_weapon_page.visible = false
	_close_btn.visible = combat.is_alive()
	_refresh_teams()
	var mine: int = combat.game.my_team
	var focus: Button = _team_cards[mine].button if mine >= 0 else _team_cards[0].button
	focus.grab_focus.call_deferred()


func _refresh_teams() -> void:
	var g: Node = combat.game
	var me := multiplayer.get_unique_id()
	_mode_info.visible = g.goals.on
	if g.goals.on:
		_mode_info.text = "%s: %s" % [GoalRules.MODES[g.goals.mode].name, GoalRules.MODES[g.goals.mode].info]
	for t in 2:
		var card: Dictionary = _team_cards[t]
		var names := []
		for id in g.infos:
			if g.infos[id].team == t:
				names.append(("» " if id == me else "") + str(g.infos[id].name))
		var full := names.size() >= Network.MAX_PER_TEAM
		card.name.text = str(g.team_names[t]).to_upper()
		card.count.text = "%d / %d spelers" % [names.size(), Network.MAX_PER_TEAM]
		var slots: HBoxContainer = card.slots
		for i in slots.get_child_count():
			(slots.get_child(i) as ColorRect).color = card.color if i < names.size() else Color(1, 1, 1, 0.1)
		card.list.text = "\n".join(names) if names.size() > 0 else "Nog niemand"
		var b: Button = card.button
		if g.my_team == t:
			b.text = "Blijf in dit team"
			b.disabled = false
		else:
			b.text = "VOL" if full else "Kies %s" % g.team_names[t]
			b.disabled = full
		var sb: StyleBoxFlat = card.style
		sb.bg_color = Color(card.color, 0.12) if g.my_team == t else Color(0.07, 0.08, 0.09, 0.92)


func _pick_team(t: int) -> void:
	_chosen_team = t
	_msg.text = "Even wachten op de server..."
	_msg.add_theme_color_override("font_color", UiTheme.TEXT_DIM)
	combat.request_team.rpc_id(1, t)


func _on_team_reply(ok: bool, team: int, message: String) -> void:
	if not _open:
		return
	if not ok:
		_msg.add_theme_color_override("font_color", Color(1, 0.45, 0.35))
		_msg.text = message
		_refresh_teams()
		return
	_msg.text = ""
	combat.game.my_team = team
	if team < 0:
		close()   # toekijken
		return
	var wanted := _rename.text.strip_edges()
	if wanted != "" and combat.game.team_names[team] == combat.game.DEFAULT_TEAM_NAMES[team]:
		combat.game.request_team_name.rpc_id(1, wanted)
	_show_weapon_page()


# ================================================================ wapen

func _show_weapon_page() -> void:
	_team_page.visible = false
	_weapon_page.visible = true
	_select_weapon(_sel_weapon)
	(_weapon_buttons[_sel_weapon] as Button).grab_focus.call_deferred()


func _select_weapon(id: String) -> void:
	_sel_weapon = id
	for k in _weapon_buttons:
		(_weapon_buttons[k] as Button).set_pressed_no_signal(k == id)
	var d := Weapons.get_def(id)
	_w_name.text = str(d.name)
	_w_kind.text = str(d.kind).to_upper() + ("   ·   AUTOMATISCH" if d.auto else "   ·   PER SCHOT")
	_w_info.text = str(d.info)
	_w_ammo.text = "Magazijn %d  ·  reserve %d  ·  herladen %.1f s\nSchade %d per kogel, %d op het hoofd" % [
		d.mag, d.reserve, d.reload, d.damage, roundi(d.damage * d.head_mult)]
	for c in _w_bars.get_children():
		c.queue_free()
	var bars := Weapons.bars(id)
	for label in bars:
		var h := HBoxContainer.new()
		var l := Label.new()
		l.text = label
		l.custom_minimum_size.x = 130
		l.add_theme_font_size_override("font_size", 15)
		h.add_child(l)
		var bar := ProgressBar.new()
		bar.show_percentage = false
		bar.max_value = 1.0
		bar.value = bars[label]
		bar.custom_minimum_size = Vector2(260, 8)
		bar.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		var bg := StyleBoxFlat.new()
		bg.bg_color = Color(1, 1, 1, 0.1)
		var fg := StyleBoxFlat.new()
		fg.bg_color = UiTheme.ACCENT
		bar.add_theme_stylebox_override("background", bg)
		bar.add_theme_stylebox_override("fill", fg)
		h.add_child(bar)
		_w_bars.add_child(h)
	# 3D-voorbeeld vervangen
	if _preview_holder:
		_preview_holder.queue_free()
	_preview_holder = Node3D.new()
	_preview_vp.add_child(_preview_holder)
	var gun := WeaponView.new()
	gun.build(id, false)
	_preview_holder.add_child(gun)
	gun.position = Vector3(0, 0, 0.12 if id == "sniper" else 0.05)
	_preview_holder.rotation = Vector3(0.12, -1.25, 0)
	var s := 1.1 if id == "sniper" else (2.4 if id == "pistol" else 1.5)
	_preview_holder.scale = Vector3.ONE * s


func _deploy_pressed() -> void:
	var cfg := ConfigFile.new()
	cfg.set_value("loadout", "weapon", _sel_weapon)
	cfg.save(LOADOUT_PATH)   # volgende keer staat je laatste wapen klaar
	var was_alive: bool = combat.is_alive() and combat.my_weapon != ""
	combat.request_loadout.rpc_id(1, _sel_weapon)
	if was_alive or combat.dead_until > 0.0:
		close()   # nieuw wapen geldt bij de volgende keer spawnen
	else:
		_deploy.text = "INZETTEN..."
		get_tree().create_timer(1.5).timeout.connect(func(): _deploy.text = "INZETTEN")
