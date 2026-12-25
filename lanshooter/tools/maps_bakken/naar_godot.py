"""Zet de uitvoer van bake.py om naar tussenbestanden voor maak_scene.gd en maakt de fototexturen klaar.
python3 naar_godot.py <bake-prefix> <botsing.col> <map-id> <godot-projectmap> <map met FFTextures>"""
import sys, os, json, struct, shutil, numpy as np
from PIL import Image
pre, col, mid, proj, texdir = sys.argv[1:6]
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from kaarten import KAARTEN; KAART = KAARTEN[mid]
CELL = 12.0; RANGE = 8.0          # vakgrootte in meters; hoogste lichtwaarde die in 8 bit past
FOTO = proj + '/maps/common/foto/'; OUT = proj + '/maps/baked/'; TMP = proj + '/maps/baked/_tussen/'
for d in (FOTO, OUT, TMP): os.makedirs(d, exist_ok=True)
open(TMP + '.gdignore', 'w').close()
mats = json.load(open(pre + '_mats.json')); enc = lambda l: np.sqrt(np.clip(l, 0, RANGE) / RANGE)
G = lambda p: np.c_[p[:, 0], p[:, 2], -p[:, 1]]      # Blender (z omhoog) -> Godot (y omhoog)

lm = np.load(pre + '_lm.npy').astype('f4') + KAART.get('opvullen', 0)
# Pixels die in een andere muur liggen zijn zwart: vullen vanuit de buren
from scipy.ndimage import uniform_filter, binary_dilation
L = lm.sum(2); goed = ~binary_dilation(uniform_filter((L <= 3 * KAART.get('opvullen', 0) + 1e-6).astype('f4'), 5) > .6, np.ones((3, 3)))
for _ in range(14):
    g = goed.astype('f4'); w = uniform_filter(g, 3); v = np.stack([uniform_filter(lm[..., k] * g, 3) for k in range(3)], 2) / np.maximum(w, 1e-6)[..., None]
    nieuw = ~goed & (w > .01); lm[nieuw] = v[nieuw]; goed |= nieuw
# Ruis uit de lichtkaart (Intel Open Image Denoise, pip install pyoidn)
import subprocess, importlib.util, tempfile
spec = importlib.util.find_spec('pyoidn')
if spec:
    exe = os.path.dirname(spec.origin) + '/oidn/bin/oidnDenoise'; os.chmod(exe, 0o755); t = tempfile.mkdtemp()
    open(t + '/i.pfm', 'wb').write(b'PF\n%d %d\n-1.0\n' % lm.shape[1::-1] + lm.tobytes())
    subprocess.run([exe, '-f', 'RTLightmap', '--hdr', t + '/i.pfm', '-o', t + '/o.pfm'], check=True, stdout=subprocess.DEVNULL, env={**os.environ, 'LD_LIBRARY_PATH': exe[:-15] + 'lib'})
    lm = np.frombuffer(open(t + '/o.pfm', 'rb').read()[-lm.nbytes:], 'f4').reshape(lm.shape); shutil.rmtree(t)
else: print('LET OP: pyoidn ontbreekt, de lichtkaart houdt ruis')

def glad(d):
    """Licht per hoekpunt middelen over buren met dezelfde kijkrichting. Punten die in iets anders steken (0) tellen niet mee."""
    from scipy.spatial import cKDTree
    gi = d['gi'].astype('f4'); co = d['co'][d['ix']]; n = d['nr']
    cut = np.array([mats.get(str(m).split('.')[0], {}).get('cut', False) for m in d['mats']]); blad = np.repeat(cut[d['mi']], 3)
    _, f, inv = np.unique(np.round(np.c_[co / .02, n * 4]).astype('i4'), axis=0, return_index=True, return_inverse=True); co, n, gi, blad = co[f], n[f], gi[f], blad[f]
    ok = gi.sum(1) > 1e-3; T = cKDTree(co[ok]); out = np.zeros_like(gi)
    for i in range(0, len(co), 40000):
        q = slice(i, i + 40000); dist, j = T.query(co[q], k=16, distance_upper_bound=.6, workers=-1); m = np.isfinite(dist); j = np.where(m, j, 0)
        w = np.exp(-(np.where(m, dist, 9) / .07) ** 2) * m; c = np.clip((n[ok][j] * n[q][:, None]).sum(2), 0, 1) ** 4
        w = w * np.where(blad[q][:, None], 1, c) + 1e-9 * m
        out[q] = (gi[ok][j] * w[..., None]).sum(1) / np.maximum(w.sum(1), 1e-15)[:, None]
    return out[inv.ravel()]
Image.fromarray((enc(lm[::-1]) * 255 + .5).astype('u1')).save(OUT + mid + '_licht.png')

def imp(path, normal=False, vram=True, mip=True):
    if os.path.exists(path + '.import'): return
    open(path + '.import', 'w').write('[remap]\n\nimporter="texture"\ntype="CompressedTexture2D"\n\n[params]\n\ncompress/mode=%d\ncompress/high_quality=false\ncompress/normal_map=%d\nmipmaps/generate=%s\ndetect_3d/compress_to=0\n' % (2 if vram else 0, 1 if normal else 2, str(mip).lower()))
imp(OUT + mid + '_licht.png', vram=False, mip=False)

hdr, blob, off = [], [], 0
def put(a):
    global off
    b = a.tobytes(); blob.append(b); r = [off, len(b)]; off += len(b); return r
used = set()
for part in 'abg':
    f = f'{pre}_{part}.npz'
    if not os.path.exists(f): continue
    d = np.load(f); 
    if 'ix' not in d: continue
    d = dict(d)
    weg = None
    if 'gi' in d and part == 'b':
        weg = d['gi'].reshape(-1, 9).sum(1) < 1e-5; q = d['co'][d['ix']].reshape(-1, 3, 3); weg &= np.ptp(q, axis=1).max(1) < .25       # ligt helemaal in iets anders: nooit te zien
        d['gi'] = glad(d) + KAART.get('opvullen', 0)
        # De donkere kern van struiken zit helemaal in het blad: geef hem de helft van het licht op dat blad, anders is hij pikzwart
        naam = np.repeat(np.array([str(m).split('.')[0] for m in d['mats']])[d['mi']], 3); kern, blad = naam == 'leaves_core', naam == 'leafcard'
        if kern.any() and blad.any(): d['gi'][kern] = np.maximum(d['gi'][kern], d['gi'][blad].mean(0) * .5)
    ix = d['ix'].reshape(-1, 3); P = G(d['co']); nt = len(ix); cen = P[ix].mean(1)
    N = G(d['nr']).reshape(nt, 3, 3); U = d['uv'].reshape(nt, 3, 2) * [1, -1]
    X = d['uv2'].reshape(nt, 3, 2) * [1, -1] + [0, 1] if part == 'a' else enc(d['gi'].reshape(nt, 3, 3)) if 'gi' in d else np.ones((nt, 3, 3))
    pano = KAART['welk'](d['co'][ix].mean(1))
    for m in range(len(d['mats'])):
        name = str(d['mats'][m]).split('.')[0]; D = mats.get(name)
        s0 = d['mi'] == m
        if weg is not None: s0 &= ~weg
        if not s0.any(): continue
        if D is None: print('onbekend materiaal', name); continue
        used.add(name); shiny = D['rough'] < .6 or D['metal'] > 0
        key = np.c_[d['tier'][s0], pano[s0] if shiny else np.zeros(s0.sum(), int), np.floor(cen[s0][:, 0] / CELL), np.floor(cen[s0][:, 2] / CELL)].astype(int)
        sel = np.flatnonzero(s0); uq, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
        for q in range(len(uq)):
            t = sel[inv == q]; v = np.concatenate([P[ix[t]], N[t], U[t], X[t]], 2).reshape(-1, 8 + X.shape[2]).astype('f4')
            vv, ii = np.unique(np.round(v, 4), axis=0, return_inverse=True); ii = ii.reshape(-1, 3)[:, ::-1].astype('i4')
            hdr.append(dict(mat=name, part=part, tier=int(uq[q][0]), pano=int(uq[q][1]) if shiny else -1, pos=put(vv[:, :3].astype('f4')), nor=put(vv[:, 3:6].astype('f4')), uv=put(vv[:, 6:8].astype('f4')), x=put(vv[:, 8:].astype('f4')), ix=put(ii)))
c = open(col, 'rb').read(); n = struct.unpack_from('i', c)[0]; B = np.frombuffer(c, 'f4', n * 15, 4).reshape(-1, 15).copy()
B[:, [2, 5, 8]] *= -1; B[:, 9:11] *= -1      # z spiegelen; derde as omdraaien zodat het rechtshandig blijft
boxes = np.round(B, 5).tolist()
# Grote dichte vlakken (muren, vloeren, plafonds) verbergen wat erachter ligt: die kamers tekent Godot dan niet
d = np.load(pre + '_a.npz'); ix = d['ix'].reshape(-1, 3); P = G(d['co']).astype('f4'); q = P[ix]
groot = (np.linalg.norm(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]), axis=1) / 2 > .9) & (np.ptp(q, axis=1).max(1) < 20) & KAART['binnen'](d['co'][ix].mean(1))
ov, oi = np.unique(np.round(q[groot].reshape(-1, 3), 3), axis=0, return_inverse=True)
schild = dict(pos=put(ov.astype('f4')), ix=put(oi.reshape(-1).astype('i4'))) if mid not in ('arena', 'dagbesteding') else None
for name in used:
    t = mats[name]['tex']
    for suf in ('', '_n', '_m') if t else ():
        for e in ('.jpg', '.png'):
            s = f'{texdir}/{t}{suf}{e}'
            if os.path.exists(s):
                if suf == '_m':
                    im = Image.open(s).convert('RGBA').getchannel('A'); im.resize((512, 512)).save(FOTO + t + '_m.png'); imp(FOTO + t + '_m.png')
                else: shutil.copy(s, FOTO + t + suf + e); imp(FOTO + t + suf + e, suf == '_n')
                break
panos = [p[0] for p in KAART['panos']]
for p in panos:
    import bpy
    i = bpy.data.images.load(f'{pre}_{p}.hdr'); w, h = i.size; a = np.empty(w * h * 4, 'f4'); i.pixels.foreach_get(a); a = a.reshape(h, w, 4)[::-1, :, :3]
    f = OUT + f'{mid}_spiegel_{p}.png'; Image.fromarray((enc(a) * 255 + .5).astype('u1')).save(f); imp(f, vram=False)
open(TMP + mid + '.bin', 'wb').write(b''.join(blob))
json.dump(dict(id=mid, meshes=hdr, boxes=boxes, panos=panos, schild=schild, map=json.load(open(col[:-4] + '.json')) if os.path.exists(col[:-4] + '.json') else None, mats={k: mats[k] for k in used}), open(TMP + mid + '.json', 'w'))
print(mid, len(hdr), 'meshes', sum(h['ix'][1] for h in hdr) // 12, 'driehoeken', len(boxes), 'botsvormen')
