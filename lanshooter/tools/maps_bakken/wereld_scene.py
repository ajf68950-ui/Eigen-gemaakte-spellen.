"""Maakt maps/<id>/<id>_world.tscn (lucht, zon, spawns, vermisten, ophaalpunten, zones) en <id>.tscn (solo)
uit de gegevens die uitvoer/ naast de map zet. python3 wereld_scene.py <map.bin.json> <godot-projectmap>"""
import sys, os, json, math
d = json.load(open(sys.argv[1])); proj = sys.argv[2]; mid = d['id']; naam = d['naam'].title().replace(' ', '')
arena = open(proj + '/maps/arena/arena_world.tscn').read(); kop = arena[:arena.index('[node name="SpectatorCam"')]
def wissel(a, b):
    global kop
    assert a in kop, a; kop = kop.replace(a, b)
wissel('foto/lucht.hdr', f'foto/lucht_{mid}.hdr'); wissel('"Testarena"', f'"{naam}"'); wissel('map_id = "arena"', f'map_id = "{mid}"')
wissel('light_energy = 0.75', f'light_energy = {round(.75 * d["zon"] / 1.6, 3)}')
if d.get('mist'): wissel('fog_enabled = false', 'fog_enabled = true\nfog_light_color = Color(0.6, 0.63, 0.64, 1)\nfog_light_energy = 0.45\nfog_density = 0.0035\nfog_sky_affect = 0.25')
wissel('background_energy_multiplier = 1.3', 'background_energy_multiplier = 2.2')
def tr(p, yaw):   # Unity (z naar voren, met de klok mee) -> Godot (-z naar voren, tegen de klok in)
    a = math.radians(-yaw); c, s = math.cos(a), math.sin(a)
    return 'Transform3D(%.4f, 0, %.4f, 0, 1, 0, %.4f, 0, %.4f, %.3f, %.3f, %.3f)' % (c, s, -s, c, p[0], p[1], -p[2])
o = [kop]
def groep(n): o.append(f'[node name="{n}" type="Node3D" parent="."]\n\n')
def punt(ouder, n, groep_, p, yaw=0, **meta):
    o.append(f'[node name="{n}" type="Marker3D" parent="{ouder}" groups=["{groep_}"]]\ntransform = {tr(p, yaw)}\n' + ''.join(f'metadata/{k} = {json.dumps(v)}\n' for k, v in meta.items()) + '\n')
o.append(f'[node name="SpectatorCam" type="Marker3D" parent="."]\ntransform = {tr(d["toeschouwer"], 0)}\n\n')
groep('Spawns')
for t, lijst in enumerate(d['spawns']):
    for i, (p, yaw) in enumerate(lijst): punt('Spawns', f'Team{t + 1}_{i + 1:02d}', 'spawn_' + 'ab'[t], p, yaw)
groep('Vermisten')
for i, (p, yaw, houding) in enumerate(d['vermisten']): punt('Vermisten', f'Vermist_{i + 1:02d}', 'survivor', p, yaw, pose=houding)
groep('Ophaalpunten')
for i, (p, r) in enumerate(d['ophalen']): punt('Ophaalpunten', f'Ophaal_{i + 1}', 'rescue', p, 0, radius=float(r), team=i + 1)
groep('Zones')
for p, n in d['zones']: punt('Zones', f'Zone_{n}', 'zone', p, 0, name=n)
os.makedirs(f'{proj}/maps/{mid}', exist_ok=True); open(f'{proj}/maps/{mid}/{mid}_world.tscn', 'w').write(''.join(o).rstrip() + '\n')
solo = open(proj + '/maps/arena/arena.tscn').read().replace('maps/arena/arena_world', f'maps/{mid}/{mid}_world').replace('TestarenaSolo', naam + 'Solo')
oud = 'Transform3D(-1, 0, 0, 0, 1, 0, 0, 0, -1, -1.7, 0.05, -26.5)'; assert oud in solo
open(f'{proj}/maps/{mid}/{mid}.tscn', 'w').write(solo.replace(oud, tr(*d['spawns'][0][4])))
