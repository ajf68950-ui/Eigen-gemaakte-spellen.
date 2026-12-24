class_name CharacterData
extends RefCounted
## Het eigen karakter van de speler: welke keuzes er zijn, standaardwaarden,
## opslaan/laden (user://character.cfg) en controleren.
##
## Een karakter is een simpele Dictionary met getallen (index in de lijst
## met keuzes), plus "camera" ("first" of "third"). Klein en makkelijk over
## het netwerk te sturen: CharacterData.clean() controleert alles, dus een
## server kan dezelfde functie gebruiken om rare waarden van clients te weren.

const SAVE_PATH := "user://character.cfg"

## Vaste kleurpaletten. Alles komt uit lijsten, zodat de server en andere
## spelers precies dezelfde kleuren zien.
const SKIN_NAMES := ["Licht", "Licht getint", "Getint", "Bruin", "Donkerbruin", "Donker"]
const SKIN_COLORS := [Color(0.96, 0.8, 0.69), Color(0.9, 0.72, 0.58), Color(0.78, 0.58, 0.42),
	Color(0.6, 0.42, 0.28), Color(0.44, 0.3, 0.2), Color(0.3, 0.2, 0.14)]
const HAIR_NAMES := ["Zwart", "Donkerbruin", "Bruin", "Blond", "Rood", "Grijs"]
const HAIR_COLORS := [Color(0.08, 0.07, 0.07), Color(0.22, 0.14, 0.09), Color(0.4, 0.27, 0.15),
	Color(0.85, 0.7, 0.4), Color(0.6, 0.25, 0.1), Color(0.6, 0.6, 0.6)]
const CLOTH_NAMES := ["Bosgroen", "Woestijn", "Olijf", "Stedelijk grijs", "Zwart", "Marine", "Sneeuw"]
const CLOTH_COLORS := [Color(0.24, 0.32, 0.2), Color(0.72, 0.6, 0.42), Color(0.4, 0.4, 0.24),
	Color(0.42, 0.44, 0.46), Color(0.13, 0.13, 0.14), Color(0.16, 0.22, 0.34), Color(0.86, 0.88, 0.9)]

## Alle keuzes. "names" = wat je in het menu ziet, "colors" = optioneel.
const OPTIONS := {
	"body": {"label": "Postuur", "names": ["Slank", "Normaal", "Stevig"]},
	"height": {"label": "Lengte", "names": ["Klein", "Normaal", "Lang"]},
	"skin": {"label": "Huidskleur", "names": SKIN_NAMES, "colors": SKIN_COLORS},
	"hair": {"label": "Kapsel", "names": ["Kaal", "Kort", "Stekels", "Hanenkam", "Lang", "Millimeter"]},
	"hair_color": {"label": "Haarkleur", "names": HAIR_NAMES, "colors": HAIR_COLORS},
	"face": {"label": "Gezichtshaar", "names": ["Geen", "Snor", "Stoppels", "Baard"]},
	"headgear": {"label": "Hoofddeksel", "names": ["Geen", "Helm", "Pet", "Baret", "Muts", "Helm met net"]},
	"eyewear": {"label": "Bril", "names": ["Geen", "Zonnebril", "Stofbril"]},
	"shirt": {"label": "Jas", "names": CLOTH_NAMES, "colors": CLOTH_COLORS},
	"pants": {"label": "Broek", "names": CLOTH_NAMES, "colors": CLOTH_COLORS},
	"pattern": {"label": "Patroon", "names": ["Effen", "Camo", "Digitale camo"]},
	"vest": {"label": "Vest", "names": ["Geen", "Tactisch vest", "Kogelwerend vest"]},
	"gloves": {"label": "Handschoenen", "names": ["Geen", "Zwart", "Bruin", "Vingerloos"]},
	"kneepads": {"label": "Kniestukken", "names": ["Geen", "Ja"]},
}
## Volgorde in de karaktermaker.
const ORDER := ["body", "height", "skin", "hair", "hair_color", "face", "headgear",
	"eyewear", "shirt", "pants", "pattern", "vest", "gloves", "kneepads"]

const DEFAULTS := {
	"body": 1, "height": 1, "skin": 1, "hair": 1, "hair_color": 1, "face": 0,
	"headgear": 5, "eyewear": 0, "shirt": 0, "pants": 0, "vest": 1,
	"pattern": 1, "gloves": 1, "kneepads": 0,
	"camera": "first",
}


static func defaults() -> Dictionary:
	return DEFAULTS.duplicate()


static func option_count(key: String) -> int:
	return OPTIONS[key].names.size()


static func option_name(key: String, index: int) -> String:
	return OPTIONS[key].names[clampi(index, 0, option_count(key) - 1)]


static func has_colors(key: String) -> bool:
	return OPTIONS[key].has("colors")


static func option_color(key: String, index: int) -> Color:
	var colors: Array = OPTIONS[key].get("colors", [])
	if colors.is_empty():
		return Color.WHITE
	return colors[clampi(index, 0, colors.size() - 1)]


## Kleur van een onderdeel in een (gecontroleerd) karakter, bv. color_of(d, "shirt").
static func color_of(data: Dictionary, key: String) -> Color:
	return option_color(key, int(data.get(key, 0)))


## Geeft altijd een geldig karakter terug: onbekende sleutels weg,
## ontbrekende aangevuld, getallen binnen de grenzen.
static func clean(data: Dictionary) -> Dictionary:
	var out := defaults()
	for key in OPTIONS:
		if data.has(key):
			out[key] = clampi(int(data[key]), 0, option_count(key) - 1)
	if data.get("camera", "first") == "third":
		out.camera = "third"
	return out


static func randomized() -> Dictionary:
	var out := defaults()
	for key in OPTIONS:
		out[key] = randi() % option_count(key)
	return out


static func load_data() -> Dictionary:
	var cfg := ConfigFile.new()
	if cfg.load(SAVE_PATH) != OK:
		return defaults()
	var raw := {}
	for key in DEFAULTS:
		raw[key] = cfg.get_value("character", key, DEFAULTS[key])
	return clean(raw)


static func save_data(data: Dictionary) -> void:
	var cfg := ConfigFile.new()
	var c := clean(data)
	for key in c:
		cfg.set_value("character", key, c[key])
	var err := cfg.save(SAVE_PATH)
	if err != OK:
		push_warning("Karakter opslaan mislukt: %s" % error_string(err))


## Alleen de camera-voorkeur aanpassen (wisselen in het spel met V).
static func save_camera(mode: String) -> void:
	var d := load_data()
	d.camera = "third" if mode == "third" else "first"
	save_data(d)
