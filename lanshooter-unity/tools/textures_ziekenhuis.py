"""Vervallen materialen voor de map Ziekenhuis: verf die afbladdert, vuile tegels, gaten in het stucwerk, bordjes.
Fototexturen van polyhaven.com (CC0). python3 textures_ziekenhuis.py <werkmap> <FFTextures-map> [naam ...]"""
import sys,os,json,urllib.request,numpy as np
from PIL import Image,ImageDraw,ImageFont
from scipy.ndimage import gaussian_filter as gf
W,O=sys.argv[1:3]; ALLEEN=set(sys.argv[3:]); os.makedirs(W,exist_ok=True)
def haal(u,f=None):
    if f and os.path.exists(f): return f
    d=urllib.request.urlopen(urllib.request.Request(u,headers={'User-Agent':'generic-client'})).read()
    if f is None: return json.loads(d)
    open(f,'wb').write(d); return f
def foto(n,m):
    f=f'{W}/{n}_{m}.jpg'
    if not os.path.exists(f):
        F=haal('https://api.polyhaven.com/files/'+n); k=m
        if m=='Diffuse' and k not in F: k=next(x for x in F if x.lower().startswith(('diff','col')))
        haal(F[k]['1k']['jpg']['url'],f)
    return Image.open(f).convert('RGB')
def ruis(seed,s,n=1024):   # naadloze wolken, 0..1
    a=gf(np.random.default_rng(seed).normal(size=(n,n)),s,mode='wrap'); a-=a.min(); return (a/a.max()).astype('f4')
def vuil(d,seed,sterk=.35,kleur=(.42,.36,.26)):
    m=np.clip((ruis(seed,46)*.65+ruis(seed+1,11)*.35-.42)*3.2,0,1)[...,None]*sterk; return d*(1-m)+d*np.array(kleur)*1.5*m
def bewaar(k,n,d,glad=1.):
    Image.fromarray((np.clip(d,0,1)*255).astype('u1')).save(f'{O}/{k}.jpg',quality=88)
    foto(n,'nor_gl').save(f'{O}/{k}_n.jpg',quality=90); a=np.asarray(foto(n,'arm').resize((512,512),Image.LANCZOS)).astype('f4')
    Image.fromarray(np.dstack([a[...,2],a[...,0],a[...,2]*0,(255-a[...,1])*glad]).astype('u1')).save(f'{O}/{k}_m.png'); print(k)
def kleur(n): return np.asarray(foto(n,'Diffuse')).astype('f4')/255
def toon(n,doel,verz=1.,contrast=1.):
    d=kleur(n); g=d.mean(2,keepdims=True); ch=(d-g)*verz; ch-=ch.mean((0,1)); g=g.mean()+(g-g.mean())*contrast; return np.clip(g/g.mean()*np.array(doel)+ch,0,1)
def bladder(verf,seed):   # rode verf vervangen door 'verf', kaal pleister blijft
    d=kleur('peeling_painted_wall'); rood=d[...,0]-(d[...,1]+d[...,2])/2; m=np.clip((rood-.07)/.08,0,1)[...,None]; g=d.mean(2,keepdims=True); gm=(g*m).sum()/m.sum()
    return vuil(g/gm*np.array(verf)*m+(g/g.mean()*np.array((.52,.50,.45)))*(1-m),seed,.55)
B=dict(
 zh_wand=lambda k:bewaar(k,'peeling_painted_wall',bladder((.80,.78,.70),3)),
 zh_lambris=lambda k:bewaar(k,'peeling_painted_wall',bladder((.44,.52,.45),7)),
 zh_kaal=lambda k:bewaar(k,'damaged_plaster',toon('damaged_plaster',(.63,.57,.50),.75)),
 zh_schimmel=lambda k:bewaar(k,'worn_mossy_plasterwall',toon('worn_mossy_plasterwall',(.56,.56,.50),1.,1.05)),
 zh_beton=lambda k:bewaar(k,'dirty_concrete',vuil(toon('dirty_concrete',(.50,.49,.46),1.),11,.4)),
 zh_vloer=lambda k:bewaar(k,'floor_tiles_06',vuil(toon('floor_tiles_06',(.55,.53,.49),.5,1.25),15,.6)),
 zh_lino=lambda k:bewaar(k,'old_linoleum_flooring_01',vuil(toon('old_linoleum_flooring_01',(.47,.49,.43),.12,.8),19,.6)),
 zh_tegel=lambda k:bewaar(k,'long_white_tiles',vuil(toon('long_white_tiles',(.74,.76,.71),.8,1.1),23,.6)),
 zh_tegelvloer=lambda k:bewaar(k,'worn_tile_floor',toon('worn_tile_floor',(.40,.40,.37),.8,.9)),
 zh_metaal=lambda k:bewaar(k,'green_metal_rust',vuil(toon('green_metal_rust',(.70,.70,.63),.45,1.6),27,.75,(.45,.25,.12))),
 zh_roest=lambda k:bewaar(k,'rusty_metal_02',np.clip(toon('rusty_metal_02',(.36,.27,.20),.35),0,1)),
 zh_puin=lambda k:bewaar(k,'concrete_debris',toon('concrete_debris',(.52,.49,.45),1.,1.3)),
 zh_plank=lambda k:bewaar(k,'weathered_planks',toon('weathered_planks',(.46,.40,.33),.9,1.1)),
)
def plafond(k):
    d=np.asarray(Image.open(O+'/ceiling.png').convert('RGB').resize((1024,1024))).astype('f4')/255
    Image.fromarray((np.clip(vuil(d*np.array((.86,.84,.78)),31,.85,(.44,.36,.24)),0,1)*255).astype('u1')).save(f'{O}/{k}.jpg',quality=88); Image.open(O+'/ceiling_n.png').convert('RGB').save(f'{O}/{k}_n.jpg',quality=90); print(k)
def gat(k):   # 2x2 gaten in het stucwerk: baksteen met een rafelige, donkere rand
    st=np.asarray(Image.open(O+'/brick.jpg').convert('RGB').resize((512,512))).astype('f4')/255; S=np.zeros((1024,1024,4),'f4'); y,x=np.mgrid[-1:1:512j,-1:1:512j]
    for i in range(4):
        a=np.arctan2(y,x); r=np.hypot(x*(1,.7,1.05,.62)[i],y*(1,1.05,.68,1.3)[i]); n=(ruis(50+i,34,512)-.5)*1.15+(ruis(60+i,7,512)-.5)*.28; f=.60+n-r; al=(f>0); rand=np.clip(f/.09,0,1)[...,None]
        c=st*(.38+.62*rand)*np.array((.9,.9,.9)); licht=((f>0)&(f<.022))[...,None]; c=np.where(licht,np.array((.74,.71,.64)),c); X,Y=i%2*512,i//2*512; al&=(abs(x)<.98)&(abs(y)<.98); S[Y:Y+512,X:X+512]=np.dstack([c,al])
    Image.fromarray((S*255).astype('u1')).save(f'{O}/{k}.png'); print(k)
F=lambda s,b=True:ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf'%('-Bold' if b else ''),s)
def papier(k):   # 2x2 vellen: status, grafiek, brief, formulier
    im=Image.new('RGBA',(1024,1024),(0,0,0,0)); d=ImageDraw.Draw(im); r=np.random.default_rng(4)
    for i,t in enumerate(('PATIENTENKAART','TEMPERATUUR','ONTSLAGBRIEF','MEDICATIE')):
        X,Y=i%2*512+70,i//2*512+14; w,h=372,484; c=((222,214,190),(228,224,206),(214,204,176),(224,216,196))[i]; d.polygon([(X,Y+4),(X+w-34,Y),(X+w,Y+36),(X+w-3,Y+h),(X+5,Y+h-4)],fill=c+(255,)); d.text((X+26,Y+26),t,font=F(28),fill=(60,58,60,255))
        for j in range(13):
            q=Y+84+j*28
            if i==1 and 1<j<11: d.line([(X+26,q),(X+w-26,q)],fill=(160,170,190,255),width=2)
            elif i==3 and j%2: [d.rectangle([X+26,q,X+44,q+16],outline=(80,80,90,255),width=3),d.line([(X+60,q+10),(X+60+r.integers(120,250),q+10)],fill=(90,90,100,255),width=5)]
            elif i!=3: d.line([(X+26,q),(X+26+r.integers(150,310),q)],fill=(96,96,104,255),width=5)
        if i==1: d.line([(X+30+j*30,Y+230+int(70*np.sin(j*1.3))+r.integers(-20,20)) for j in range(11)],fill=(170,50,40,255),width=6)
    a=np.asarray(im).astype('f4')/255; v=vuil(a[...,:3],71,.6); Image.fromarray((np.dstack([v,a[...,3]]).clip(0,1)*255).astype('u1')).save(f'{O}/{k}.png'); print(k)
BORD=dict(a='ZAAL A',b='ZAAL B  KINDEREN',ok='OPERATIEKAMERS',rontgen='RÖNTGEN',lab='LABORATORIUM',kantine='KANTINE',kapel='KAPEL',kelder='KELDER  MORTUARIUM',archief='ARCHIEF',receptie='RECEPTIE',gevel='ZIEKENHUIS  ANNO 1936',spoed='SPOEDEISENDE HULP',wc='TOILETTEN  DOUCHES')
def borden(k):
    for i,(n,t) in enumerate(BORD.items()):
        W_,H=(2048,192) if n=='gevel' else (1024,160); g=n=='spoed'; im=Image.new('RGB',(W_,H),(150,40,34) if g else (196,186,160) if n=='gevel' else (44,74,66)); d=ImageDraw.Draw(im); f=F(int(H*.56)); b=d.textbbox((0,0),t,font=f)
        if b[2]-b[0]>W_*.92: f=F(int(H*.56*W_*.92/(b[2]-b[0]))); b=d.textbbox((0,0),t,font=f)
        d.text(((W_-b[2]-b[0])/2,(H-b[3]-b[1])/2),t,font=f,fill=(52,50,46) if n=='gevel' else (226,220,202)); a=np.asarray(im).astype('f4')/255
        q=np.tile(ruis(80+i,5),(1,2))[:H,:W_]; z=np.tile(ruis(90+i,24),(1,2))[:H,:W_]; m=np.clip((q*.5+z*.5-.63)*12,0,.85)[...,None]; a=a*(1-m)+np.array((.36,.30,.24))*m
        Image.fromarray((a*(.72+.4*z[...,None])*255).clip(0,255).astype('u1')).resize((W_//2,H//2),Image.LANCZOS).save(f'{O}/art_zh_{n}.png')
    print(k,len(BORD))
B.update(zh_plafond=plafond,zh_gat=gat,zh_papier=papier,borden=borden)
for k,f in B.items():
    if not ALLEEN or k in ALLEEN: f(k)
