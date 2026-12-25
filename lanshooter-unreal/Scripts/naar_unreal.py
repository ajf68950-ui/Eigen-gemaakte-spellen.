"""Maakt van de gebakken Godot-map (lanshooter/tools/maps_bakken/naar_godot.py) importbestanden voor Unreal.
python3 naar_unreal.py <godot-projectmap> <map-id> <uitvoermap>
Uitvoer: <id>.glb (alle vormen, 1 mesh per materiaal en vak), <id>.json (materialen, botsing) en de texturen.
UV0 = textuur. UV1 = plek in de lichtkaart, of bij licht per hoekpunt UV1+UV2.x = wortel van het licht (rood, groen, blauw)."""
import json, os, shutil, struct, sys
import numpy as np

proj, mid, uit = sys.argv[1:4]
T = f'{proj}/maps/baked/_tussen/{mid}'
info = json.load(open(T + '.json')); blob = open(T + '.bin', 'rb').read()
os.makedirs(uit + '/Texturen', exist_ok=True)
buf = bytearray(); views, accs, meshes, nodes, mats, namen = [], [], [], [], [], {}


def acc(a, typ, target, minmax=False):
    while len(buf) % 4: buf.append(0)
    views.append(dict(buffer=0, byteOffset=len(buf), byteLength=a.nbytes, target=target)); buf.extend(a.tobytes())
    r = dict(bufferView=len(views) - 1, componentType=5125 if a.dtype == np.uint32 else 5126, count=len(a), type=typ)
    if minmax: r.update(min=a.min(0).tolist(), max=a.max(0).tolist())
    accs.append(r); return len(accs) - 1


f = lambda r, n: np.frombuffer(blob, 'f4', r[1] // 4, r[0]).reshape(-1, n)
lijst = []
for i, h in enumerate(info['meshes']):
    d = info['mats'][h['mat']]
    m = f"{h['mat']}_{'kaart' if h['part'] == 'a' else 'punt'}" + (f"_{info['panos'][max(0, h['pano'])]}" if h['pano'] >= 0 or d['glass'] else '')
    if m not in namen:
        namen[m] = dict(i=len(mats), kaart=h['part'] == 'a', spiegel=info['panos'][max(0, h['pano'])] if h['pano'] >= 0 or d['glass'] else '', **d); mats.append(dict(name=m))
    x = f(h['x'], 2 if h['part'] == 'a' else 3)
    a = dict(POSITION=acc(f(h['pos'], 3), 'VEC3', 34962, True), NORMAL=acc(f(h['nor'], 3), 'VEC3', 34962), TEXCOORD_0=acc(f(h['uv'], 2), 'VEC2', 34962), TEXCOORD_1=acc(np.ascontiguousarray(x[:, :2]), 'VEC2', 34962))
    if h['part'] != 'a': a['TEXCOORD_2'] = acc(np.c_[x[:, 2], np.zeros(len(x), 'f4')].astype('f4'), 'VEC2', 34962)
    ix = np.frombuffer(blob, 'i4', h['ix'][1] // 4, h['ix'][0]).reshape(-1, 3)[:, ::-1]      # Godot draait andersom
    n = f"{mid}_{i:04d}_{h['mat']}"
    meshes.append(dict(name=n, primitives=[dict(attributes=a, indices=acc(ix.ravel().astype(np.uint32), 'SCALAR', 34963), material=namen[m]['i'])])); nodes.append(dict(name=n, mesh=i)); lijst.append(dict(naam=n, materiaal=m, tier=h['tier']))
while len(buf) % 4: buf.append(0)
js = json.dumps(dict(asset=dict(version='2.0'), scene=0, scenes=[dict(nodes=list(range(len(nodes))))], nodes=nodes, meshes=meshes, materials=mats, accessors=accs, bufferViews=views, buffers=[dict(byteLength=len(buf))])).encode(); js += b' ' * (-len(js) % 4)
with open(f'{uit}/{mid}.glb', 'wb') as g:
    g.write(struct.pack('<4sII', b'glTF', 2, 28 + len(js) + len(buf)) + struct.pack('<I4s', len(js), b'JSON') + js + struct.pack('<I4s', len(buf), b'BIN\0') + buf)

# Botsing: Godot (x, y omhoog, z) in meters -> Unreal (x, z, y) in centimeters
dozen = []
for b in info['boxes']:
    s = lambda v: [v[0], v[2], v[1]]
    dozen.append(dict(plek=[c * 100 for c in s(b[0:3])], x=s(b[3:6]), y=s(b[9:12]), z=s(b[6:9]), maat=[b[12] * 100, b[14] * 100, b[13] * 100]))
tex = {}
for n, d in namen.items():
    for suf in ('', '_n', '_m') if d['tex'] else ():
        for e in ('.jpg', '.png'):
            p = f"{proj}/maps/common/foto/{d['tex']}{suf}{e}"
            if os.path.exists(p): shutil.copy(p, uit + '/Texturen/'); tex[d['tex'] + suf] = d['tex'] + suf + e
shutil.copy(f'{proj}/maps/common/foto/paint_m.png', uit + '/Texturen/')    # hoofdmateriaal gebruikt deze altijd
for n in [mid + '_licht'] + [f'{mid}_spiegel_{p}' for p in info['panos']]:
    shutil.copy(f'{proj}/maps/baked/{n}.png', uit + '/Texturen/'); tex[n] = n + '.png'
lucht = 'lucht2d_' + mid if os.path.exists(f'{proj}/maps/common/foto/lucht_{mid}.hdr') else 'lucht2d'
json.dump(dict(id=mid, materialen=namen, meshes=lijst, botsing=dozen, texturen=tex, map=info.get('map'), lucht=lucht), open(f'{uit}/{mid}.json', 'w'))
print(mid, len(meshes), 'meshes', len(mats), 'materialen', os.path.getsize(f'{uit}/{mid}.glb') >> 20, 'MB')

# Unreal maakt van .hdr een cubemap; als .exr blijft de lucht een gewone foto
if not os.path.exists(f'{uit}/Texturen/{lucht}.exr'):
    import bpy
    i = bpy.data.images.load(f'{proj}/maps/common/foto/lucht{lucht[7:]}.hdr'); s = bpy.context.scene.render.image_settings
    s.file_format, s.color_depth, s.exr_codec = 'OPEN_EXR', '16', 'DWAA'
    i.save_render(f'{uit}/Texturen/{lucht}.exr')
