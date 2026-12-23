"""Bladkaartjes met doorzichtige achtergrond: leafcard (2x2 takjes), grasscard, plantcard."""
import numpy as np,random,math,sys
from PIL import Image,ImageDraw,ImageFilter
O=sys.argv[1]; S=2048
def leaf(d,x,y,a,L,W,c,rng):
    ca,sa=math.cos(a),math.sin(a); P=lambda u,v:(x+ca*u-sa*v,y+sa*u+ca*v); n=14
    f=lambda t:W*math.sin(math.pi*t**.8)*(1-.25*t)
    top=[P(L*t,f(t)) for t in np.linspace(0,1,n)]; bot=[P(L*t,-f(t)) for t in np.linspace(0,1,n)]; mid=[P(L*t,0) for t in np.linspace(0,1,n)]
    k=rng.uniform(.8,1.2); A=tuple(int(min(255,q*k)) for q in c); B=tuple(int(q*k*.78) for q in c); d.polygon(top+mid[::-1],fill=A+(255,)); d.polygon(bot+mid[::-1],fill=B+(255,))
    vn=tuple(int(min(255,q*k*1.25+12)) for q in c)+(255,); d.line([P(0,0),P(L*.95,0)],fill=vn,width=4)
    for t in(.25,.45,.65): 
        for s in(1,-1): d.line([P(L*t,0),P(L*(t+.16),s*f(t+.12)*.8)],fill=vn,width=2)
def sprig(rng):
    im=Image.new('RGBA',(1024,1024),(0,0,0,0)); d=ImageDraw.Draw(im); L=[]
    for b in range(9):
        a=2*math.pi*b/9+rng.uniform(-.3,.3); R=rng.uniform(300,400); ex,ey=512+math.cos(a)*R,512+math.sin(a)*R; d.line([(512,512),(ex,ey)],fill=(70,55,38,255),width=9)
        for i in range(8):
            t=.22+.78*i/7; L.append((rng.random()+t*.4,512+math.cos(a)*R*t,512+math.sin(a)*R*t,a+rng.choice([-1,1])*rng.uniform(.5,1.1)*(1.05-t*.7)))
    L.sort()
    for i,(q,x,y,a) in enumerate(L):
        sh=.55+.45*i/len(L); g=rng.choice([(74,104,38),(86,116,44),(64,94,36),(98,120,50)]); leaf(d,x,y,a,rng.uniform(95,135),rng.uniform(27,38),tuple(q*sh for q in g),rng)
    return im
def bleed(im,sz):   # kleur onder de randen door laten lopen, zodat er geen donkere/witte rand ontstaat
    a=im.resize(sz,Image.LANCZOS); r=np.array(a).astype('f4'); al=r[...,3:]/255; acc=r[...,:3]*al; w=al.copy(); out=r[...,:3].copy(); filled=al[...,0]>.5
    for rad in(2,6,18,60,200):
        p=[np.array(Image.fromarray((r[...,:3]*(al>.5)).astype('u1')[...,k]).filter(ImageFilter.BoxBlur(rad))).astype('f4') for k in range(3)]; m=np.array(Image.fromarray(((al[...,0]>.5)*255).astype('u1')).filter(ImageFilter.BoxBlur(rad))).astype('f4')/255
        ok=(~filled)&(m>.02); 
        for k in range(3): out[...,k][ok]=np.clip(p[k][ok]/m[ok],0,255)
        filled|=ok
    return Image.fromarray(np.dstack([out,r[...,3]]).astype('u1'))
r=random.Random(2); im=Image.new('RGBA',(S,S))
for i in range(4): im.paste(sprig(r),((i%2)*1024,(i//2)*1024))
bleed(im,(1024,1024)).save(O+'/leafcard.png')
im=Image.new('RGBA',(1024,1024)); d=ImageDraw.Draw(im); B=[]
for i in range(120): B.append((r.random(),r.uniform(60,960)))
for q,x in sorted(B):
    h=r.uniform(350,1000)*(.6+.4*math.sin(math.pi*x/1024)); bend=r.uniform(-160,160); w=r.uniform(7,13); g=r.choice([(92,112,48),(76,100,42),(110,122,62),(128,126,74)]); k=.6+.5*q; P=[(x+bend*t*t,1024-h*t,w*(1-t)**.7) for t in np.linspace(0,1,12)]
    for a,b,t in zip(P,P[1:],np.linspace(.55,1.15,11)): d.polygon([(a[0]-a[2],a[1]),(a[0]+a[2],a[1]),(b[0]+b[2],b[1]),(b[0]-b[2],b[1])],fill=tuple(int(min(255,c*k*t)) for c in g)+(255,))
bleed(im,(512,512)).save(O+'/grasscard.png')
im=Image.new('RGBA',(512,2048)); d=ImageDraw.Draw(im); f=lambda t:236*min(1,.18+math.sin(math.pi*min(1,t*.62+.12))**1.2)*(1-t**6)**.8
T=np.linspace(0,1,90)
for a,b in zip(T,T[1:]):
    for s,k in((1,1),(-1,.82)): d.polygon([(256,2048*(1-a)),(256+s*f(a),2048*(1-a)-60),(256+s*f(b),2048*(1-b)-60),(256,2048*(1-b))],fill=tuple(int(c*k*(.75+.35*a)) for c in(58,98,44))+(255,))
for i in range(26): 
    t=.03+i*.036
    for s in(1,-1): d.line([(256,2048*(1-t)),(256+s*f(min(1,t+.06))*.93,2048*(1-t-.06)-20)],fill=(82,126,62,255),width=4)
d.line([(256,2048),(256,60)],fill=(120,155,90,255),width=12); bleed(im,(128,512)).save(O+'/plantcard.png')
