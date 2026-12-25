"""Haalt rechtenvrije (CC0) fototexturen van polyhaven.com en maakt er de FFTextures van.
python3 textures.py <werkmap> <FFTextures-map>. Per materiaal: <naam>.jpg (kleur), <naam>_n.jpg (normal, OpenGL),
<naam>_m.png (R metaal, G naden, A gladheid). Kleur wordt bijgesteld naar 'doel' (gemiddelde sRGB) en verzadiging."""
import sys,os,json,urllib.request,numpy as np
from PIL import Image
from concurrent.futures import ThreadPoolExecutor
W,O=sys.argv[1:3]
#        bron                     doel-kleur (0-1)      verzadiging contrast
M=dict(
 brick=('red_brick',(.60,.38,.29),.9,1.1), plaster=('painted_plaster_wall',(.86,.85,.83),.3,.5), planks=('laminate_floor_02',(.50,.34,.22),1.1,1.15),
 wood=('oak_veneer_01',(.70,.52,.34),.9,1.), wood_dark=('black_walnut_veneer_02',(.33,.21,.14),1.,1.1), grass=('leafy_grass',(.36,.42,.20),1.1,1.),
 asphalt=('asphalt_04',(.30,.30,.31),.5,1.1), gravel=('gravel_floor_02',(.55,.54,.51),1.,1.), pavement=('concrete_pavement',(.58,.57,.54),.5,1.1),
 carpet=('poly_wool_herringbone',(.24,.28,.36),.6,1.3), fabric=('poly_wool_herringbone',(.80,.80,.80),.2,1.2), vinyl=('linoleum_brown',(.66,.64,.58),.35,1.2),
 concrete=('concrete_floor_worn_001',(.56,.55,.53),1.,1.3), paint=('blue_metal_plate',(.88,.88,.88),.12,.8), corrugated=('corrugated_iron_02',(.60,.61,.61),1.,1.1),
 bark=('bark_brown_02',(.36,.31,.25),.8,1.), leather=('fabric_leather_02',(.80,.80,.80),.1,1.))
def get(u,f=None):
    r=urllib.request.Request(u,headers={'User-Agent':'generic-client'})
    if f is None: return json.load(urllib.request.urlopen(r))
    if not os.path.exists(f):
        import threading; t=f'{f}.{threading.get_ident()}'; open(t,'wb').write(urllib.request.urlopen(r).read()); os.replace(t,f)
    return Image.open(f)
def make(k):
    n,t,s,c=M[k]; F=get('https://api.polyhaven.com/files/'+n); P=lambda m:get(F[m]['1k']['jpg']['url'],f'{W}/{n}_{m}.jpg').convert('RGB')
    d=np.asarray(P('Diffuse' if 'Diffuse' in F else next(x for x in F if x.lower().startswith(('diff','col'))))).astype('f4')/255; g=d.mean(2,keepdims=True); g=g.mean()+(g-g.mean())*c; ch=(d-d.mean(2,keepdims=True))*s; ch-=ch.mean((0,1)); d=g/g.mean()*np.array(t)+ch
    Image.fromarray((np.clip(d,0,1)*255).astype('u1')).save(f'{O}/{k}.jpg',quality=90)
    P('nor_gl').save(f'{O}/{k}_n.jpg',quality=92); a=np.asarray(P('arm').resize((512,512),Image.LANCZOS)); Image.fromarray(np.dstack([a[...,2],a[...,0],a[...,2]*0,255-a[...,1]])).save(f'{O}/{k}_m.png')
    for x in(k,k+'_n'): 
        if os.path.exists(f'{O}/{x}.png'): os.remove(f'{O}/{x}.png')
    return k,n,[x/1000 for x in get('https://api.polyhaven.com/info/'+n).get('dimensions',[0,0])]
os.makedirs(W,exist_ok=True)
with ThreadPoolExecutor(6) as p:
    for r in p.map(make,M): print(*r)
