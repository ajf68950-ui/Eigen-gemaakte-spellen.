@tool
class_name Props
extends RefCounted
## Meubels en spulletjes, opgebouwd uit afgeronde blokken en cilinders.
## Elke functie krijgt de bouwdoos (MapKit) en een Transform3D: oorsprong op de
## vloer, voorkant van het meubel wijst naar lokaal +Z.
## tier 1 = meubels (LOD 45 m), tier 2 = kleine spulletjes (LOD 22 m, geen schaduw).


## Tafel met 4 poten. solid = botsing (dekking).
static func table(k: MapKit, t: Transform3D, w: float, d: float, h := 0.75, top := "wood", legs := "metal") -> void:
	k.box(t, Vector3(0, h - 0.02, 0), Vector3(w, 0.04, d), top, 1, 0.012)
	var lx := w / 2.0 - 0.06
	var lz := d / 2.0 - 0.06
	for sx in [-1, 1]:
		for sz in [-1, 1]:
			k.box(t, Vector3(sx * lx, (h - 0.04) / 2.0, sz * lz), Vector3(0.04, h - 0.04, 0.04), legs, 1, 0.008)
	# Frame onder het blad
	k.box(t, Vector3(0, h - 0.08, lz), Vector3(w - 0.12, 0.06, 0.02), legs, 2)
	k.box(t, Vector3(0, h - 0.08, -lz), Vector3(w - 0.12, 0.06, 0.02), legs, 2)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, h / 2.0, 0)), Vector3(w, h, d))


## Ronde tafel op één poot.
static func round_table(k: MapKit, t: Transform3D, r: float, h := 0.75, top := "wood") -> void:
	k.cyl(t, Vector3(0, h - 0.02, 0), r, r, 0.04, top, 1, 20)
	k.cyl(t, Vector3(0, h / 2.0, 0), 0.04, 0.04, h - 0.04, "metal", 1, 8)
	k.cyl(t, Vector3(0, 0.015, 0), 0.28, 0.24, 0.03, "metal", 1, 12)
	k.collide_cyl(t * Transform3D(Basis.IDENTITY, Vector3(0, h / 2.0, 0)), r, h)


## Gewone stoel (zit naar +Z, rugleuning aan -Z).
static func chair(k: MapKit, t: Transform3D, seat := "wood", frame := "metal") -> void:
	k.box(t, Vector3(0, 0.45, 0), Vector3(0.44, 0.04, 0.42), seat, 1, 0.012)
	for sx in [-1, 1]:
		for sz in [-1, 1]:
			k.box(t, Vector3(sx * 0.19, 0.22, sz * 0.18), Vector3(0.03, 0.44, 0.03), frame, 2)
		k.box(t, Vector3(sx * 0.19, 0.68, -0.19), Vector3(0.03, 0.46, 0.03), frame, 2)
	k.box(t, Vector3(0, 0.78, -0.2), Vector3(0.42, 0.22, 0.03), seat, 1, 0.01)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, 0.25, 0)), Vector3(0.44, 0.5, 0.42))


## Bureaustoel met 5-poot.
static func office_chair(k: MapKit, t: Transform3D, fabric := "fabric_grey") -> void:
	for i in 5:
		var a := TAU * i / 5.0
		var d := Vector3(sin(a), 0, cos(a))
		var arm := Transform3D(Basis(Vector3.UP, a), d * 0.16 + Vector3(0, 0.06, 0))
		k.box(t * arm, Vector3.ZERO, Vector3(0.04, 0.03, 0.32), "plastic", 2)
		k.cyl(t, d * 0.3 + Vector3(0, 0.03, 0), 0.025, 0.025, 0.05, "black", 2, 6)
	k.cyl(t, Vector3(0, 0.27, 0), 0.025, 0.025, 0.4, "chrome", 2, 8)
	k.box(t, Vector3(0, 0.48, 0), Vector3(0.48, 0.08, 0.46), fabric, 1, 0.03)
	k.box(t, Vector3(0, 0.82, -0.22), Vector3(0.44, 0.5, 0.07), fabric, 1, 0.03)
	k.box(t, Vector3(0, 0.6, -0.24), Vector3(0.05, 0.25, 0.04), "plastic", 2)
	for sx in [-1, 1]:
		k.box(t, Vector3(sx * 0.25, 0.64, -0.02), Vector3(0.04, 0.03, 0.26), "plastic", 2, 0.01)
		k.box(t, Vector3(sx * 0.25, 0.57, -0.02), Vector3(0.03, 0.12, 0.03), "plastic", 2)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, 0.26, 0)), Vector3(0.5, 0.52, 0.5))


## Bureau met beeldscherm, toetsenbord, muis en pc-kast. Gebruiker zit aan +Z.
static func desk_pc(k: MapKit, t: Transform3D, w := 1.4, d := 0.75) -> void:
	k.box(t, Vector3(0, 0.735, 0), Vector3(w, 0.03, d), "wood_white", 1, 0.01)
	for sx in [-1, 1]:
		k.box(t, Vector3(sx * (w / 2.0 - 0.03), 0.36, 0), Vector3(0.03, 0.72, d - 0.04), "plastic", 1)
	k.box(t, Vector3(0, 0.45, -d / 2.0 + 0.03), Vector3(w - 0.08, 0.4, 0.02), "plastic", 1)
	# Scherm
	k.box(t, Vector3(0, 0.76, -0.18), Vector3(0.22, 0.015, 0.16), "black", 2)
	k.box(t, Vector3(0, 0.86, -0.2), Vector3(0.05, 0.2, 0.03), "black", 2)
	k.box(t, Vector3(0, 1.02, -0.17), Vector3(0.56, 0.34, 0.03), "black", 1, 0.008)
	k.box(t, Vector3(0, 1.025, -0.153), Vector3(0.52, 0.30, 0.004), "screen", 2)
	# Toetsenbord + muis
	k.box(t, Vector3(0, 0.76, 0.08), Vector3(0.44, 0.02, 0.14), "plastic", 2, 0.005)
	k.box(t, Vector3(0.32, 0.758, 0.1), Vector3(0.06, 0.02, 0.1), "plastic", 2, 0.008)
	# PC-kast onder het bureau
	k.box(t, Vector3(w / 2.0 - 0.2, 0.22, -0.05), Vector3(0.2, 0.44, 0.45), "black", 1, 0.01)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, 0.375, 0)), Vector3(w, 0.75, d))


## Bank (zit naar +Z).
static func sofa(k: MapKit, t: Transform3D, w: float, fabric := "fabric_blue") -> void:
	var d := 0.85
	k.box(t, Vector3(0, 0.2, 0), Vector3(w, 0.26, d), fabric, 1, 0.04)
	k.box(t, Vector3(0, 0.6, -d / 2.0 + 0.11), Vector3(w, 0.6, 0.22), fabric, 1, 0.06)
	for sx in [-1, 1]:
		k.box(t, Vector3(sx * (w / 2.0 - 0.1), 0.38, 0.0), Vector3(0.2, 0.36, d), fabric, 1, 0.05)
	var cushions := maxi(1, int(round((w - 0.4) / 0.65)))
	var cw := (w - 0.4) / cushions
	for i in cushions:
		var x := -w / 2.0 + 0.2 + cw * (i + 0.5)
		k.box(t, Vector3(x, 0.39, 0.05), Vector3(cw - 0.02, 0.14, d - 0.26), fabric, 1, 0.05)
		k.box(t, Vector3(x, 0.66, -d / 2.0 + 0.27), Vector3(cw - 0.04, 0.4, 0.12), fabric, 2, 0.05)
	for sx in [-1, 1]:
		for sz in [-1, 1]:
			k.box(t, Vector3(sx * (w / 2.0 - 0.06), 0.035, sz * (d / 2.0 - 0.06)), Vector3(0.05, 0.07, 0.05), "black", 2)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, 0.4, 0)), Vector3(w, 0.8, d))


## Kast met deurtjes (front naar +Z).
static func cabinet(k: MapKit, t: Transform3D, w: float, h: float, d := 0.5, mat := "wood_white", top := "") -> void:
	k.box(t, Vector3(0, h / 2.0 + 0.04, 0), Vector3(w, h - 0.08, d), mat, 1, 0.008)
	k.box(t, Vector3(0, 0.04, 0.02), Vector3(w - 0.04, 0.08, d - 0.04), "trim", 2)
	if top != "":
		k.box(t, Vector3(0, h + 0.02, 0.02), Vector3(w + 0.02, 0.04, d + 0.04), top, 1, 0.008)
	var doors := maxi(1, int(round(w / 0.5)))
	var dw := w / doors
	for i in doors:
		var x := -w / 2.0 + dw * (i + 0.5)
		k.box(t, Vector3(x, h / 2.0 + 0.04, d / 2.0 + 0.005), Vector3(dw - 0.01, h - 0.1, 0.012), mat, 2, 0.003)
		var hx := x + (dw / 2.0 - 0.06) * (1 if i % 2 == 0 else -1)
		k.box(t, Vector3(hx, h * 0.55 + 0.04 if h < 1.2 else 1.0, d / 2.0 + 0.025), Vector3(0.015, 0.14, 0.02), "chrome", 2)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, h / 2.0, 0)), Vector3(w, h, d))


## Keukenblok met granieten blad, deurtjes en (optioneel) spoelbak.
static func kitchen(k: MapKit, t: Transform3D, w: float, sink := true) -> void:
	cabinet(k, t, w, 0.86, 0.6, "wood_white", "granite")
	if sink:
		k.box(t, Vector3(-w / 4.0, 0.9, 0.0), Vector3(0.5, 0.02, 0.4), "chrome", 2)
		k.cyl(t, Vector3(-w / 4.0, 1.0, -0.2), 0.015, 0.015, 0.2, "chrome", 2, 6)
		k.box(t, Vector3(-w / 4.0, 1.1, -0.12), Vector3(0.025, 0.025, 0.18), "chrome", 2)
	# Koffiezetapparaat
	k.box(t, Vector3(w / 4.0, 1.06, -0.1), Vector3(0.22, 0.32, 0.26), "black", 2, 0.02)
	k.cyl(t, Vector3(w / 4.0, 0.97, 0.0), 0.06, 0.06, 0.12, "bottle_clear", 2, 8)


## Hoge kast / locker-rij.
static func lockers(k: MapKit, t: Transform3D, count: int) -> void:
	var w := 0.4
	for i in count:
		var x := -count * w / 2.0 + w * (i + 0.5)
		k.box(t, Vector3(x, 0.95, 0), Vector3(w - 0.01, 1.8, 0.5), "locker", 1, 0.01)
		for j in 4:
			k.box(t, Vector3(x, 1.6 + j * 0.03, 0.252), Vector3(0.22, 0.012, 0.005), "black", 2)
		k.box(t, Vector3(x + 0.13, 1.1, 0.26), Vector3(0.02, 0.1, 0.02), "chrome", 2)
	k.box(t, Vector3(0, 0.025, 0.02), Vector3(count * w, 0.05, 0.46), "trim", 2)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, 0.95, 0)), Vector3(count * w, 1.9, 0.5))


## Boekenkast met boeken/ordners in willekeurige kleuren.
static func bookshelf(k: MapKit, t: Transform3D, w: float, h := 1.9, d := 0.35) -> void:
	var mat := "wood"
	k.box(t, Vector3(-w / 2.0 + 0.01, h / 2.0, 0), Vector3(0.02, h, d), mat, 1)
	k.box(t, Vector3(w / 2.0 - 0.01, h / 2.0, 0), Vector3(0.02, h, d), mat, 1)
	k.box(t, Vector3(0, h / 2.0, -d / 2.0 + 0.005), Vector3(w, h, 0.01), mat, 1)
	var shelves := 5
	var colors := ["poster_a", "poster_b", "poster_c", "poster_d", "red", "black", "paper"]
	for s in shelves:
		var y := 0.04 + s * (h - 0.06) / (shelves - 1)
		k.box(t, Vector3(0, y, 0), Vector3(w - 0.02, 0.025, d), mat, 1)
		if s == shelves - 1:
			break
		var x := -w / 2.0 + 0.04
		while x < w / 2.0 - 0.12:
			if k.randf_range(0, 1) < 0.15:
				x += k.randf_range(0.06, 0.2)
				continue
			var bw := k.randf_range(0.03, 0.08)
			var bh := k.randf_range(0.2, 0.32)
			var c: String = colors[k.randi_range(0, colors.size() - 1)]
			k.box(t, Vector3(x + bw / 2.0, y + 0.012 + bh / 2.0, 0.01), Vector3(bw, bh, d - 0.08), c, 2)
			x += bw + 0.004
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, h / 2.0, 0)), Vector3(w, h, d))


## Plant in pot.
static func plant(k: MapKit, t: Transform3D, size := 1.0) -> void:
	var s := size
	k.cyl(t, Vector3(0, 0.2 * s, 0), 0.16 * s, 0.2 * s, 0.4 * s, "terracotta", 1, 12)
	k.cyl(t, Vector3(0, 0.39 * s, 0), 0.18 * s, 0.18 * s, 0.02, "soil", 2, 12)
	k.cyl(t, Vector3(0, 0.6 * s, 0), 0.02, 0.025, 0.45 * s, "bark", 2, 6)
	for i in 6:
		var a := TAU * i / 6.0 + 0.4
		var r := 0.17 * s
		var y := (0.8 + 0.12 * (i % 3)) * s
		k.sphere(t, Vector3(cos(a) * r, y, sin(a) * r), Vector3(0.2, 0.15, 0.2) * s, "leaves", 1, 4, 7)
	k.sphere(t, Vector3(0, 1.05 * s, 0), Vector3(0.18, 0.2, 0.18) * s, "leaves_dark", 1, 4, 7)
	k.collide_cyl(t * Transform3D(Basis.IDENTITY, Vector3(0, 0.5 * s, 0)), 0.22 * s, 1.0 * s)


## Toilet (voorkant naar +Z, tegen de muur aan -Z).
static func toilet(k: MapKit, t: Transform3D) -> void:
	k.box(t, Vector3(0, 0.6, -0.27), Vector3(0.38, 0.36, 0.16), "ceramic", 1, 0.03)
	k.cyl(t, Vector3(0, 0.2, -0.02), 0.13, 0.11, 0.4, "ceramic", 1, 12)
	k.cyl(t, Vector3(0, 0.39, 0.02), 0.19, 0.2, 0.08, "ceramic", 1, 14)
	k.cyl(t, Vector3(0, 0.44, 0.02), 0.2, 0.2, 0.02, "plastic_white", 2, 14)
	k.box(t, Vector3(0.12, 0.8, -0.27), Vector3(0.06, 0.012, 0.04), "chrome", 2)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, 0.25, -0.1)), Vector3(0.4, 0.5, 0.5))


## Wastafel met spiegel (tegen de muur aan -Z).
static func sink(k: MapKit, t: Transform3D) -> void:
	k.box(t, Vector3(0, 0.82, -0.05), Vector3(0.5, 0.12, 0.4), "ceramic", 1, 0.04)
	k.box(t, Vector3(0, 0.88, -0.03), Vector3(0.38, 0.02, 0.28), "chrome", 2)
	k.cyl(t, Vector3(0, 0.95, -0.2), 0.015, 0.015, 0.14, "chrome", 2, 6)
	k.box(t, Vector3(0, 1.0, -0.15), Vector3(0.02, 0.02, 0.1), "chrome", 2)
	k.cyl(t, Vector3(0, 0.55, -0.2), 0.04, 0.06, 0.4, "ceramic", 2, 8)
	k.box(t, Vector3(0, 1.45, -0.24), Vector3(0.55, 0.7, 0.01), "mirror", 2)
	k.box(t, Vector3(0.38, 1.2, -0.2), Vector3(0.12, 0.22, 0.1), "plastic_white", 2, 0.01)


## Schilderij / poster aan de muur (lokaal: muur aan -Z, hangt naar +Z).
static func picture(k: MapKit, t: Transform3D, w: float, h: float, mat: String, frame := "black") -> void:
	k.box(t, Vector3(0, 0, 0.012), Vector3(w, h, 0.024), frame, 2, 0.005)
	k.box(t, Vector3(0, 0, 0.026), Vector3(w - 0.06, h - 0.06, 0.004), mat, 2)


## Whiteboard met wat 'tekst'-streepjes.
static func whiteboard(k: MapKit, t: Transform3D, w := 1.8, h := 1.0) -> void:
	k.box(t, Vector3(0, 0, 0.012), Vector3(w, h, 0.024), "chrome", 2, 0.006)
	k.box(t, Vector3(0, 0, 0.026), Vector3(w - 0.04, h - 0.04, 0.004), "plastic_white", 2)
	for i in 5:
		var lw := k.randf_range(0.3, w * 0.6)
		k.box(t, Vector3(-w / 2.0 + 0.15 + lw / 2.0, h / 2.0 - 0.15 - i * 0.12, 0.029), Vector3(lw, 0.015, 0.002), "poster_b" if i % 2 else "black", 2)
	k.box(t, Vector3(0, -h / 2.0 - 0.02, 0.05), Vector3(w * 0.6, 0.02, 0.06), "chrome", 2)


## Prikbord met briefjes.
static func notice_board(k: MapKit, t: Transform3D, w := 1.2, h := 0.8) -> void:
	k.box(t, Vector3(0, 0, 0.015), Vector3(w, h, 0.03), "wood", 2, 0.006)
	k.box(t, Vector3(0, 0, 0.031), Vector3(w - 0.06, h - 0.06, 0.004), "cork", 2)
	var papers := ["paper", "poster_a", "paper", "poster_d", "paper", "poster_b"]
	for i in 6:
		var x := k.randf_range(-w / 2.0 + 0.15, w / 2.0 - 0.15)
		var y := k.randf_range(-h / 2.0 + 0.15, h / 2.0 - 0.15)
		var pt := t * Transform3D(Basis(Vector3.FORWARD, k.randf_range(-0.15, 0.15)), Vector3(x, y, 0.035 + i * 0.001))
		k.box(pt, Vector3.ZERO, Vector3(0.18, 0.24, 0.002), papers[i], 2)


## Brandblusser met beugel en bordje (muur aan -Z).
static func extinguisher(k: MapKit, t: Transform3D) -> void:
	k.cyl(t, Vector3(0, 0.55, 0.1), 0.075, 0.075, 0.5, "red", 1, 10)
	k.sphere(t, Vector3(0, 0.8, 0.1), Vector3(0.075, 0.05, 0.075), "red", 2, 3, 10)
	k.box(t, Vector3(0, 0.87, 0.1), Vector3(0.04, 0.08, 0.04), "black", 2)
	k.box(t, Vector3(0.05, 0.86, 0.12), Vector3(0.1, 0.02, 0.03), "black", 2)
	k.box(t, Vector3(0, 0.55, 0.015), Vector3(0.1, 0.3, 0.03), "metal", 2)
	k.box(t, Vector3(0, 1.25, 0.006), Vector3(0.2, 0.2, 0.012), "red", 2)
	k.box(t, Vector3(0, 1.25, 0.013), Vector3(0.12, 0.12, 0.002), "paper", 2)


## Groen nooduitgangbordje (muur aan -Z).
static func exit_sign(k: MapKit, t: Transform3D) -> void:
	k.box(t, Vector3(0, 0, 0.03), Vector3(0.36, 0.14, 0.06), "plastic_white", 2, 0.01)
	k.box(t, Vector3(0, 0, 0.061), Vector3(0.32, 0.1, 0.004), "sign_green", 2)


## Radiator onder een raam (muur aan -Z).
static func radiator(k: MapKit, t: Transform3D, w: float) -> void:
	var fins := int(w / 0.06)
	for i in fins:
		k.box(t, Vector3(-w / 2.0 + 0.03 + i * 0.06, 0.45, 0.07), Vector3(0.04, 0.5, 0.08), "plastic_white", 2, 0.01)
	k.box(t, Vector3(0, 0.45, 0.04), Vector3(w, 0.42, 0.02), "plastic_white", 2)
	k.cyl(t, Vector3(-w / 2.0 - 0.04, 0.2, 0.07), 0.012, 0.012, 0.4, "chrome", 2, 6)


## Wandklok.
static func clock(k: MapKit, t: Transform3D) -> void:
	var r := Transform3D(Basis(Vector3.RIGHT, PI / 2.0), Vector3.ZERO)
	k.cyl(t * r, Vector3(0, 0.02, 0), 0.16, 0.16, 0.04, "black", 2, 16)
	k.cyl(t * r, Vector3(0, 0.041, 0), 0.14, 0.14, 0.003, "plastic_white", 2, 16)
	k.box(t, Vector3(0, 0.04, 0.045), Vector3(0.012, 0.1, 0.003), "black", 2)
	k.box(t * Transform3D(Basis(Vector3.FORWARD, 1.1), Vector3.ZERO), Vector3(0.03, 0, 0.046), Vector3(0.008, 0.12, 0.003), "black", 2)


## Prullenbak.
static func bin(k: MapKit, t: Transform3D) -> void:
	k.cyl(t, Vector3(0, 0.22, 0), 0.15, 0.17, 0.44, "metal", 2, 10, false, false)
	k.cyl(t, Vector3(0, 0.01, 0), 0.15, 0.15, 0.02, "metal", 2, 10)


## Kapstok.
static func coat_rack(k: MapKit, t: Transform3D) -> void:
	k.cyl(t, Vector3(0, 0.9, 0), 0.02, 0.02, 1.8, "wood_dark", 1, 8)
	k.cyl(t, Vector3(0, 0.02, 0), 0.25, 0.25, 0.04, "wood_dark", 1, 12)
	for i in 4:
		var a := TAU * i / 4.0
		k.box(t * Transform3D(Basis(Vector3.UP, a), Vector3(0, 1.72, 0)), Vector3(0, 0, 0.08), Vector3(0.02, 0.02, 0.16), "wood_dark", 2)
	k.box(t, Vector3(0.1, 1.35, 0.05), Vector3(0.12, 0.7, 0.3), "fabric_red", 2, 0.05)
	k.collide_cyl(t * Transform3D(Basis.IDENTITY, Vector3(0, 0.9, 0)), 0.12, 1.8)


## Kruk (barkruk of laag).
static func stool(k: MapKit, t: Transform3D, h := 0.75, seat := "leather") -> void:
	k.cyl(t, Vector3(0, h - 0.04, 0), 0.18, 0.18, 0.08, seat, 1, 14)
	k.cyl(t, Vector3(0, h / 2.0, 0), 0.025, 0.025, h - 0.08, "chrome", 2, 8)
	k.cyl(t, Vector3(0, 0.015, 0), 0.2, 0.2, 0.03, "chrome", 2, 12)
	if h > 0.6:
		var ring := Transform3D(Basis.IDENTITY, Vector3(0, 0.3, 0))
		k.cyl(t * ring, Vector3.ZERO, 0.16, 0.16, 0.02, "chrome", 2, 12, false, false)
	k.collide_cyl(t * Transform3D(Basis.IDENTITY, Vector3(0, h / 2.0, 0)), 0.18, h)


## Statafel (hoog, rond).
static func high_table(k: MapKit, t: Transform3D) -> void:
	round_table(k, t, 0.38, 1.1, "wood_dark")


## Houten krat met latten.
static func crate(k: MapKit, t: Transform3D, s := Vector3(1, 1, 1)) -> void:
	k.box(t, Vector3(0, s.y / 2.0, 0), s - Vector3(0.04, 0.04, 0.04), "wood_dark", 1, 0.01, true)
	for y in [0.15, 0.5, 0.85]:
		for side in [-1, 1]:
			k.box(t, Vector3(0, s.y * y, side * s.z / 2.0), Vector3(s.x, 0.1 * s.y, 0.03), "wood", 1, 0.008)
			k.box(t, Vector3(side * s.x / 2.0, s.y * y, 0), Vector3(0.03, 0.1 * s.y, s.z), "wood", 1, 0.008)
	for sx in [-1, 1]:
		for sz in [-1, 1]:
			k.box(t, Vector3(sx * (s.x / 2.0 - 0.03), s.y / 2.0, sz * (s.z / 2.0 - 0.03)), Vector3(0.07, s.y, 0.07), "wood", 1, 0.01)


## Kartonnen doos.
static func box_carton(k: MapKit, t: Transform3D, s: Vector3) -> void:
	k.box(t, Vector3(0, s.y / 2.0, 0), s, "cork", 1, 0.01, true)
	k.box(t, Vector3(0, s.y + 0.001, 0), Vector3(0.06, 0.002, s.z + 0.002), "poster_a", 2)


## Bierfust.
static func keg(k: MapKit, t: Transform3D) -> void:
	k.cyl(t, Vector3(0, 0.3, 0), 0.2, 0.2, 0.6, "chrome", 1, 14, true)
	for y in [0.06, 0.54]:
		k.cyl(t, Vector3(0, y, 0), 0.21, 0.21, 0.04, "metal", 2, 14)


## Fles.
static func bottle(k: MapKit, t: Transform3D, pos: Vector3, mat: String) -> void:
	k.cyl(t, pos + Vector3(0, 0.1, 0), 0.035, 0.035, 0.2, mat, 2, 8)
	k.cyl(t, pos + Vector3(0, 0.23, 0), 0.035, 0.012, 0.06, mat, 2, 8)
	k.cyl(t, pos + Vector3(0, 0.28, 0), 0.012, 0.012, 0.05, mat, 2, 6)


## Wandplank met flessen (muur aan -Z).
static func bottle_shelf(k: MapKit, t: Transform3D, w: float) -> void:
	var mats := ["bottle_green", "bottle_brown", "bottle_clear"]
	for level in 3:
		var y := 1.1 + level * 0.42
		k.box(t, Vector3(0, y, 0.13), Vector3(w, 0.03, 0.26), "wood_dark", 1, 0.008)
		var x := -w / 2.0 + 0.08
		while x < w / 2.0 - 0.06:
			bottle(k, t, Vector3(x, y + 0.015, 0.13), mats[k.randi_range(0, 2)])
			x += k.randf_range(0.09, 0.14)
	k.box(t, Vector3(0, 1.7, 0.005), Vector3(w, 1.4, 0.01), "chrome", 2)


## Koelkast.
static func fridge(k: MapKit, t: Transform3D) -> void:
	k.box(t, Vector3(0, 0.9, 0), Vector3(0.6, 1.8, 0.62), "chrome", 1, 0.02, true)
	k.box(t, Vector3(0, 1.2, 0.315), Vector3(0.58, 0.01, 0.01), "black", 2)
	k.box(t, Vector3(0.24, 1.45, 0.33), Vector3(0.025, 0.4, 0.03), "black", 2)
	k.box(t, Vector3(0.24, 0.8, 0.33), Vector3(0.025, 0.4, 0.03), "black", 2)


## Televisie aan de muur (muur aan -Z).
static func tv(k: MapKit, t: Transform3D, w := 1.2) -> void:
	k.box(t, Vector3(0, 0, 0.04), Vector3(w, w * 0.58, 0.05), "black", 2, 0.01)
	k.box(t, Vector3(0, 0, 0.066), Vector3(w - 0.04, w * 0.58 - 0.04, 0.003), "screen", 2)


## Printer/kopieerapparaat.
static func copier(k: MapKit, t: Transform3D) -> void:
	k.box(t, Vector3(0, 0.45, 0), Vector3(0.6, 0.9, 0.6), "plastic_white", 1, 0.03, true)
	k.box(t, Vector3(0, 0.92, -0.05), Vector3(0.58, 0.06, 0.5), "plastic", 2, 0.01)
	k.box(t, Vector3(0.18, 0.95, 0.24), Vector3(0.16, 0.03, 0.08), "screen", 2)
	for y in [0.2, 0.45]:
		k.box(t, Vector3(0, y, 0.305), Vector3(0.5, 0.008, 0.01), "black", 2)


## Plafondlamp (paneel van 60x60 in het systeemplafond).
static func ceiling_panel(k: MapKit, t: Transform3D, ceiling_y: float) -> void:
	k.box(t, Vector3(0, ceiling_y - 0.01, 0), Vector3(0.62, 0.02, 0.62), "chrome", 2)
	k.box(t, Vector3(0, ceiling_y - 0.022, 0), Vector3(0.56, 0.004, 0.56), "lamp", 0)


## Hanglamp (bar).
static func pendant(k: MapKit, t: Transform3D, ceiling_y: float, drop := 0.9) -> void:
	k.cyl(t, Vector3(0, ceiling_y - drop / 2.0, 0), 0.005, 0.005, drop, "black", 2, 4)
	k.cyl(t, Vector3(0, ceiling_y - drop - 0.08, 0), 0.2, 0.05, 0.16, "black", 1, 12, false, false)
	k.sphere(t, Vector3(0, ceiling_y - drop - 0.15, 0), Vector3(0.06, 0.06, 0.06), "lamp", 0, 3, 6)


## Boom (buiten).
static func tree(k: MapKit, t: Transform3D, h := 6.0) -> void:
	k.cyl(t, Vector3(0, h * 0.3, 0), 0.18, 0.12, h * 0.6, "bark", 1, 8, true)
	for i in 5:
		var a := TAU * i / 5.0
		var r := 0.9 * h / 6.0
		k.sphere(t, Vector3(cos(a) * r, h * (0.62 + 0.06 * (i % 2)), sin(a) * r), Vector3(1.3, 1.1, 1.3) * h / 6.0, "leaves" if i % 2 else "leaves_dark", 1, 4, 8)
	k.sphere(t, Vector3(0, h * 0.85, 0), Vector3(1.4, 1.2, 1.4) * h / 6.0, "leaves", 1, 4, 8)


## Haag (buiten), lengte langs lokale X.
static func hedge(k: MapKit, t: Transform3D, length: float, h := 1.2) -> void:
	k.box(t, Vector3(0, h / 2.0, 0), Vector3(length, h, 0.8), "leaves_dark", 1, 0.25, true)


## Parkbank (buiten).
static func park_bench(k: MapKit, t: Transform3D) -> void:
	for i in 3:
		k.box(t, Vector3(0, 0.45, -0.15 + i * 0.15), Vector3(1.6, 0.03, 0.12), "wood", 1, 0.01)
	for i in 2:
		k.box(t, Vector3(0, 0.7 + i * 0.15, -0.27), Vector3(1.6, 0.1, 0.03), "wood", 1, 0.01)
	for sx in [-1, 1]:
		k.box(t, Vector3(sx * 0.7, 0.42, -0.05), Vector3(0.05, 0.84, 0.5), "black", 1, 0.01)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, 0.4, 0)), Vector3(1.6, 0.8, 0.5))


## Lantaarnpaal (buiten).
static func lamp_post(k: MapKit, t: Transform3D) -> void:
	k.cyl(t, Vector3(0, 1.8, 0), 0.06, 0.05, 3.6, "black", 1, 8, true)
	k.box(t, Vector3(0, 3.65, 0.15), Vector3(0.18, 0.1, 0.45), "black", 1, 0.02)
	k.box(t, Vector3(0, 3.59, 0.2), Vector3(0.14, 0.02, 0.3), "lamp", 2)


## Fietsenrek met een paar fietsen (simpel).
static func bike_rack(k: MapKit, t: Transform3D, count := 3) -> void:
	for i in count:
		var x := -count * 0.35 + i * 0.7 + 0.35
		var bt := t * Transform3D(Basis.IDENTITY, Vector3(x, 0, 0))
		for wz in [-0.5, 0.5]:
			var wheel := Transform3D(Basis(Vector3.FORWARD, PI / 2.0), Vector3(0, 0.33, wz))
			k.cyl(bt * wheel, Vector3.ZERO, 0.33, 0.33, 0.04, "black", 2, 14)
		k.box(bt, Vector3(0, 0.55, 0), Vector3(0.04, 0.04, 0.95), "red" if i % 2 else "locker", 2)
		k.box(bt, Vector3(0, 0.75, -0.25), Vector3(0.06, 0.04, 0.22), "black", 2)
		k.box(bt, Vector3(0, 0.9, 0.42), Vector3(0.5, 0.03, 0.03), "chrome", 2)
	k.box(t, Vector3(0, 0.15, 0), Vector3(count * 0.7, 0.04, 0.08), "metal", 1)


# ------------------------------------------------------------------ buiten (luchtfoto)

## Auto (voorkant naar +Z). Lengte ~4,3 m. Goede dekking.
static func car(k: MapKit, t: Transform3D, paint := "car_grey") -> void:
	k.box(t, Vector3(0, 0.55, 0), Vector3(1.78, 0.62, 4.3), paint, 1, 0.12, true)
	k.box(t, Vector3(0, 1.08, -0.25), Vector3(1.6, 0.5, 2.2), paint, 1, 0.15)
	k.box(t, Vector3(0, 1.08, -0.25), Vector3(1.62, 0.42, 2.0), "glass", 1)
	k.box(t, Vector3(0, 1.08, -0.25), Vector3(1.55, 0.44, 2.22), "black", 2)
	for sx in [-1, 1]:
		for sz in [-1, 1]:
			var w := Transform3D(Basis(Vector3.FORWARD, PI / 2.0), Vector3(sx * 0.8, 0.32, sz * 1.35))
			k.cyl(t * w, Vector3.ZERO, 0.32, 0.32, 0.22, "black", 1, 12)
			k.cyl(t * w, Vector3(0, sx * 0.115, 0), 0.18, 0.18, 0.01, "chrome", 2, 10)
		k.box(t, Vector3(sx * 0.62, 0.62, 2.15), Vector3(0.3, 0.12, 0.02), "lamp", 2)
		k.box(t, Vector3(sx * 0.62, 0.65, -2.15), Vector3(0.3, 0.1, 0.02), "red", 2)
	k.box(t, Vector3(0, 0.35, 2.17), Vector3(1.6, 0.2, 0.06), "plastic", 2, 0.02)
	k.box(t, Vector3(0, 0.35, -2.17), Vector3(1.6, 0.2, 0.06), "plastic", 2, 0.02)


## Bestelbus (voorkant naar +Z). Lengte ~5 m.
static func van(k: MapKit, t: Transform3D, paint := "car_white") -> void:
	k.box(t, Vector3(0, 1.2, -0.35), Vector3(1.95, 1.9, 4.0), paint, 1, 0.1, true)
	k.box(t, Vector3(0, 0.75, 2.05), Vector3(1.9, 1.0, 0.9), paint, 1, 0.15, true)
	k.box(t, Vector3(0, 1.55, 1.62), Vector3(1.85, 0.6, 0.06), "glass", 1)
	for sx in [-1, 1]:
		for sz in [-1, 1]:
			var w := Transform3D(Basis(Vector3.FORWARD, PI / 2.0), Vector3(sx * 0.85, 0.35, sz * 1.6))
			k.cyl(t * w, Vector3.ZERO, 0.35, 0.35, 0.24, "black", 1, 12)
		k.box(t, Vector3(sx * 0.7, 0.85, 2.5), Vector3(0.3, 0.14, 0.02), "lamp", 2)
		k.box(t, Vector3(sx * 0.99, 1.55, 1.2), Vector3(0.02, 0.5, 0.7), "glass", 2)


## Schuur met golfplaat en een dicht garagedeur (voorkant naar +Z).
static func shed(k: MapKit, t: Transform3D, w: float, d: float, h: float, wall := "corrugated") -> void:
	k.box(t, Vector3(0, h / 2.0, 0), Vector3(w, h, d), wall, 0, 0.0, true)
	k.box(t, Vector3(0, h + 0.06, 0), Vector3(w + 0.4, 0.12, d + 0.4), "metal", 0, 0.02)
	k.box(t, Vector3(0, 0.1, 0), Vector3(w + 0.02, 0.2, d + 0.02), "trim", 1)
	var dw := minf(3.0, w * 0.6)
	k.box(t, Vector3(0, minf(2.6, h - 0.3) / 2.0, d / 2.0 + 0.03), Vector3(dw, minf(2.6, h - 0.3), 0.05), "door", 1)
	for i in 8:
		k.box(t, Vector3(0, 0.3 + i * 0.3, d / 2.0 + 0.06), Vector3(dw - 0.05, 0.02, 0.02), "trim", 2)


## Container / witte opslagunit.
static func container(k: MapKit, t: Transform3D, w := 6.0, d := 2.45, h := 2.6) -> void:
	k.box(t, Vector3(0, h / 2.0, 0), Vector3(w, h, d), "plastic_white", 0, 0.03, true)
	var n := int(w / 0.3)
	for i in n:
		k.box(t, Vector3(-w / 2.0 + 0.15 + i * 0.3, h / 2.0, d / 2.0 + 0.02), Vector3(0.12, h - 0.2, 0.04), "plastic_white", 2)
		k.box(t, Vector3(-w / 2.0 + 0.15 + i * 0.3, h / 2.0, -d / 2.0 - 0.02), Vector3(0.12, h - 0.2, 0.04), "plastic_white", 2)


## Struik (los), radius ~r.
static func bush(k: MapKit, t: Transform3D, r := 1.0) -> void:
	k.sphere(t, Vector3(0, r * 0.7, 0), Vector3(r, r * 0.8, r), "leaves_dark", 1, 4, 8)
	k.sphere(t, Vector3(r * 0.4, r * 1.0, r * 0.2), Vector3(r * 0.7, r * 0.6, r * 0.7), "leaves", 1, 4, 7)
	k.collide_cyl(t * Transform3D(Basis.IDENTITY, Vector3(0, r * 0.75, 0)), r * 0.8, r * 1.5)


## Hek (lengte langs lokale X): palen + gaas (doorzichtig gezien als dunne staven).
static func fence(k: MapKit, t: Transform3D, length: float, h := 2.0) -> void:
	var posts := int(ceil(length / 2.5))
	for i in posts + 1:
		var x := -length / 2.0 + length * i / posts
		k.cyl(t, Vector3(x, h / 2.0, 0), 0.04, 0.04, h, "car_grey", 1, 6)
	for y in [0.1, h / 2.0, h - 0.05]:
		k.box(t, Vector3(0, y, 0), Vector3(length, 0.04, 0.04), "car_grey", 1)
	var bars := int(length / 0.25)
	for i in bars:
		k.box(t, Vector3(-length / 2.0 + 0.125 + i * 0.25, h / 2.0, 0), Vector3(0.012, h - 0.15, 0.012), "car_grey", 1)
	k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, h, 0)), Vector3(length, h * 2.0, 0.2))


## Fietsenstalling met (teal) dak, lengte langs X, open naar +Z.
static func bike_shelter(k: MapKit, t: Transform3D, length := 7.0) -> void:
	var n := int(length / 2.3) + 1
	for i in n:
		var x := -length / 2.0 + length * i / (n - 1)
		k.cyl(t, Vector3(x, 1.1, -0.9), 0.05, 0.05, 2.2, "metal", 1, 8, true)
	k.box(t, Vector3(0, 2.25, -0.2), Vector3(length + 0.3, 0.08, 2.0), "teal", 1, 0.02)
	k.box(t, Vector3(0, 1.1, -1.0), Vector3(length, 2.2, 0.03), "glass", 1)
	for i in int(length / 0.8):
		k.box(t, Vector3(-length / 2.0 + 0.4 + i * 0.8, 0.4, -0.3), Vector3(0.03, 0.8, 0.6), "metal", 2)
