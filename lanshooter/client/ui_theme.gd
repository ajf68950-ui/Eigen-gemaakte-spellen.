class_name UiTheme
extends RefCounted
## Gedeelde stijl voor alle menu's: donkere panelen, oranje accent.
## Gebruik: control.theme = UiTheme.make()  (geldt dan ook voor alle kinderen).

const ACCENT := Color(0.91, 0.64, 0.24)
const TEXT := Color(0.9, 0.91, 0.92)
const TEXT_DIM := Color(0.62, 0.64, 0.67)
const PANEL := Color(0.07, 0.08, 0.09, 0.86)

static var _cached: Theme


static func make() -> Theme:
	if _cached:
		return _cached
	var t := Theme.new()
	t.default_font_size = 18

	var normal := _box(Color(0.1, 0.11, 0.12, 0.82), Color(0.25, 0.27, 0.29), 0)
	var hover := _box(Color(0.16, 0.17, 0.18, 0.92), ACCENT, 4)
	var pressed := _box(Color(0.24, 0.18, 0.1, 0.95), ACCENT, 4)
	var disabled := _box(Color(0.1, 0.11, 0.12, 0.5), Color(0.2, 0.2, 0.2), 0)
	for type in ["Button", "OptionButton"]:
		t.set_stylebox("normal", type, normal)
		t.set_stylebox("hover", type, hover)
		t.set_stylebox("focus", type, hover)
		t.set_stylebox("pressed", type, pressed)
		t.set_stylebox("disabled", type, disabled)
		t.set_color("font_color", type, TEXT)
		t.set_color("font_hover_color", type, Color.WHITE)
		t.set_color("font_focus_color", type, Color.WHITE)
		t.set_color("font_pressed_color", type, ACCENT)

	# Vinkjes: geen knopachtergrond, alleen het vakje zelf.
	for state in ["normal", "hover", "pressed", "focus", "hover_pressed"]:
		t.set_stylebox(state, "CheckBox", StyleBoxEmpty.new() if state != "focus" else _box(Color(0, 0, 0, 0), ACCENT, 0, 1))
	t.set_stylebox("panel", "PanelContainer", _box(PANEL, Color(0.22, 0.24, 0.26), 0, 1))
	t.set_stylebox("panel", "Panel", _box(PANEL, Color(0.22, 0.24, 0.26), 0, 1))

	var edit := _box(Color(0.05, 0.05, 0.06, 0.9), Color(0.3, 0.32, 0.34), 0, 1)
	var edit_focus := _box(Color(0.05, 0.05, 0.06, 0.95), ACCENT, 0, 2)
	t.set_stylebox("normal", "LineEdit", edit)
	t.set_stylebox("focus", "LineEdit", edit_focus)
	t.set_color("font_color", "Label", TEXT)
	_cached = t
	return t


## left = dikte van het oranje streepje links (bij hover/focus).
static func _box(bg: Color, border: Color, left: int, all := 1) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = bg
	s.border_color = border
	s.set_border_width_all(all)
	if left > 0:
		s.border_width_left = left
	s.content_margin_left = 16
	s.content_margin_right = 16
	s.content_margin_top = 6
	s.content_margin_bottom = 6
	return s


## Grote titel-label met omlijning.
static func title_label(text: String, size := 56) -> Label:
	var l := Label.new()
	l.text = text
	var ls := LabelSettings.new()
	ls.font_size = size
	ls.font_color = ACCENT
	ls.outline_size = 8
	ls.outline_color = Color(0, 0, 0, 0.8)
	ls.shadow_size = 0
	l.label_settings = ls
	return l
