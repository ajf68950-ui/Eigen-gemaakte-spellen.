class_name Weapons
extends RefCounted
## Alle wapens van Frontline Forge op één plek. Server en client lezen
## dezelfde tabel, dus schade e.d. hoeft nooit over het netwerk.
## Waarden zijn een eerste GOK en later te balanceren (100 levenspunten).
##
##   damage      schade per kogel op het lijf, dichtbij
##   head_mult   vermenigvuldiging bij een headshot
##   interval    seconden tussen twee schoten
##   auto        true = vasthouden blijft vuren, false = per klik
##   mag/reserve kogels in magazijn / extra
##   reload      herlaadtijd in seconden
##   spread      afwijking in graden vanuit de heup / tijdens richten
##   falloff     [vanaf meter, tot meter, minimale factor]
##   range       maximale afstand in meter
##   zoom        beeldhoek (fov) tijdens richten

const HEAD_HEIGHT := 1.42   # alles boven deze hoogte (vanaf de voeten) telt als hoofd
const MAX_HEALTH := 100
const DEFAULT := "rifle"
const ORDER := ["rifle", "smg", "sniper", "pistol"]

const LIST := {
	"rifle": {
		"name": "FF-7 Aanvalsgeweer", "kind": "Aanvalsgeweer",
		"info": "Allrounder voor elke afstand.",
		"damage": 30, "head_mult": 2.0, "interval": 0.1, "auto": true,
		"mag": 30, "reserve": 90, "reload": 2.2,
		"spread": [1.6, 0.25], "falloff": [35.0, 80.0, 0.65], "range": 200.0,
		"zoom": 55.0, "kick": 0.012,
	},
	"smg": {
		"name": "Horzel SMG", "kind": "Machinepistool",
		"info": "Snel vuur, sterk op korte afstand.",
		"damage": 21, "head_mult": 1.8, "interval": 0.065, "auto": true,
		"mag": 32, "reserve": 128, "reload": 1.8,
		"spread": [2.4, 0.9], "falloff": [12.0, 40.0, 0.5], "range": 120.0,
		"zoom": 65.0, "kick": 0.008,
	},
	"sniper": {
		"name": "Langboog .338", "kind": "Sluipschuttersgeweer",
		"info": "Eén headshot is genoeg. Richt met rechtermuis.",
		"damage": 90, "head_mult": 2.5, "interval": 1.3, "auto": false,
		"mag": 5, "reserve": 20, "reload": 3.0,
		"spread": [7.0, 0.0], "falloff": [100.0, 300.0, 0.9], "range": 400.0,
		"zoom": 18.0, "kick": 0.06,
	},
	"pistol": {
		"name": "P9 Pistool", "kind": "Pistool",
		"info": "Licht en snel. Voor wie graag snel herlaadt.",
		"damage": 26, "head_mult": 2.0, "interval": 0.17, "auto": false,
		"mag": 12, "reserve": 60, "reload": 1.3,
		"spread": [1.4, 0.45], "falloff": [15.0, 45.0, 0.55], "range": 100.0,
		"zoom": 68.0, "kick": 0.02,
	},
}


## Staat aan zolang de spelmodus Overdrive draait: dan gelden de wapens uit
## OverdriveRules.WEAPONS in plaats van LIST hierboven.
static var overdrive := false


static func get_def(id: String) -> Dictionary:
	if overdrive:
		return OverdriveRules.WEAPONS.get(id, OverdriveRules.WEAPONS[OverdriveRules.START_WEAPON])
	return LIST.get(id, LIST[DEFAULT])


static func is_valid(id: String) -> bool:
	return LIST.has(id)


## Schade na afstandsverlies en eventuele headshot.
static func damage_at(id: String, dist: float, headshot: bool) -> int:
	var d := get_def(id)
	var f: Array = d.falloff
	var t := clampf((dist - float(f[0])) / maxf(float(f[1]) - float(f[0]), 0.01), 0.0, 1.0)
	var dmg := float(d.damage) * lerpf(1.0, float(f[2]), t)
	if headshot:
		dmg *= float(d.head_mult)
	return maxi(1, roundi(dmg))


## Waarden 0..1 voor de balkjes in het wapenscherm.
static func bars(id: String) -> Dictionary:
	var d := get_def(id)
	return {
		"Schade": clampf(float(d.damage) / 90.0, 0.05, 1.0),
		"Vuursnelheid": clampf(0.065 / float(d.interval), 0.05, 1.0),
		"Bereik": clampf(float(d.falloff[1]) / 300.0 + 0.1, 0.05, 1.0),
		"Precisie": clampf(1.0 - float(d.spread[0]) / 8.0, 0.05, 1.0),
		"Magazijn": clampf(float(d.mag) / 32.0, 0.05, 1.0),
	}
