"""Maakt de losse modellen (meubels, auto's, planten) voor Frontline Forge.
Draaien: python3 models.py <uitvoermap>     (nodig: pip install bpy scipy)
Uitvoer per model <naam>.bytes: int aantal delen; per deel: int lengte + materiaalnaam,
int aantal punten, dan positie(3f) normaal(3f) uv(2f) per punt, 3 punten per driehoek.
Assen: x = rechts, y = omhoog, z = voorkant (plattegrond-ruimte van MapKit)."""
import bpy,bmesh,sys,os,struct,math,random
import numpy as np
from mathutils import Vector,Matrix
from scipy.interpolate import PchipInterpolator as PC
OUT=sys.argv[1]; os.makedirs(OUT,exist_ok=True)
V=Vector; pi=math.pi
TILE=dict(brick=1.4,concrete=3.0,wood=1.0,wood_dark=1.0,bark=.6,leather=.5,metal=1.0,granite=1.0)
class M:
    def __init__(s,name): s.name=name; s.parts=[]   # (mat, verts, faces, uvs|None, smoothangle, normals|None)
    def add(s,mat,bm,ang=40,uv=None):
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces) if ang>=0 else None
        s.parts.append((mat,bm,ang,uv)); return bm
    def box(s,mat,c,size,bev=.008,seg=2,rot=None,ang=50):
        bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); 
        for v in bm.verts: v.co=V((v.co.x*size[0],v.co.y*size[1],v.co.z*size[2]))
        b=min(bev,min(size)*.45)
        if b>0: bmesh.ops.bevel(bm,geom=bm.edges[:],offset=b,segments=seg,profile=.5,affect='EDGES')
        if rot: bm.transform(rot.to_4x4())
        bm.transform(Matrix.Translation(c)); return s.add(mat,bm,ang)
    def lathe(s,mat,prof,c=(0,0,0),n=16,rot=None,ang=45):
        n=max(5,round(n*.72))
        bm=bmesh.new(); rings=[]
        for r,y in prof:
            rings.append([bm.verts.new((0,y,0))] if r<1e-5 else [bm.verts.new((r*math.cos(2*pi*i/n),y,r*math.sin(2*pi*i/n))) for i in range(n)])
        for a,b in zip(rings,rings[1:]):
            for i in range(n):
                j=(i+1)%n; q=[a[i%len(a)],a[j%len(a)],b[j%len(b)],b[i%len(b)]]; q=list(dict.fromkeys(q))
                if len(q)>2: bm.faces.new(q)
        if rot: bm.transform(rot.to_4x4())
        bm.transform(Matrix.Translation(c)); return s.add(mat,bm,ang)
    def tube(s,mat,pts,r,n=8,closed=False,cap=True):
        n=max(4,round(n*.7)) if n>3 else 3
        pts=[V(p) for p in pts]; bm=bmesh.new(); rings=[]; N=len(pts); up=None
        for i,p in enumerate(pts):
            a=pts[(i-1)%N] if closed or i>0 else p; b=pts[(i+1)%N] if closed or i<N-1 else p
            t=(b-a).normalized(); 
            if up is None: up=t.orthogonal().normalized()
            up=(up-t*up.dot(t)).normalized(); w=t.cross(up); rr=r[i] if hasattr(r,'__len__') else r
            rings.append([bm.verts.new(p+(up*math.cos(2*pi*k/n)+w*math.sin(2*pi*k/n))*rr) for k in range(n)])
        for i in range(N if closed else N-1):
            a,b=rings[i],rings[(i+1)%N]
            for k in range(n): bm.faces.new([a[k],a[(k+1)%n],b[(k+1)%n],b[k]])
        if cap and not closed: bm.faces.new(rings[0]); bm.faces.new(rings[-1])
        return s.add(mat,bm,50)
    def sheet(s,mat,f,nu,nv,th=.012,ang=60):
        """gebogen plaat f(u,v)->punt, met dikte"""
        bm=bmesh.new(); g=[[V(f(i/nu,j/nv)) for j in range(nv+1)] for i in range(nu+1)]
        def nrm(i,j):
            a=g[min(i+1,nu)][j]-g[max(i-1,0)][j]; b=g[i][min(j+1,nv)]-g[i][max(j-1,0)]; return a.cross(b).normalized()
        T=[[bm.verts.new(g[i][j]+nrm(i,j)*th/2) for j in range(nv+1)] for i in range(nu+1)]
        B=[[bm.verts.new(g[i][j]-nrm(i,j)*th/2) for j in range(nv+1)] for i in range(nu+1)]
        for i in range(nu):
            for j in range(nv):
                bm.faces.new([T[i][j],T[i+1][j],T[i+1][j+1],T[i][j+1]]); bm.faces.new([B[i][j+1],B[i+1][j+1],B[i+1][j],B[i][j]])
        for i in range(nu):
            for j in (0,nv): bm.faces.new([T[i][j],B[i][j],B[i+1][j],T[i+1][j]])
        for j in range(nv):
            for i in (0,nu): bm.faces.new([T[i][j],T[i][j+1],B[i][j+1],B[i][j]])
        return s.add(mat,bm,ang)
    def cards(s,mat,quads):
        """losse kaartjes met alfa: (4 punten, 4 uv, 4 normalen)"""
        s.parts.append((mat,quads,-2,None))
    def save(s):
        out={}
        for mat,bm,ang,_ in s.parts:
            L=out.setdefault(mat,[])
            if ang==-2:
                for p,u,n in bm:
                    for i in (0,1,2,0,2,3): L.append((*p[i],*n[i],*u[i]))
                continue
            bm.normal_update(); bmesh.ops.triangulate(bm,faces=bm.faces[:]); bm.normal_update()
            c=math.cos(math.radians(ang)); t=TILE.get(mat,.5)
            for f in bm.faces:
                fn=f.normal; ax=max(range(3),key=lambda i:abs(fn[i])); ui=[(2,1),(0,2),(0,1)][ax]
                for v in f.verts:
                    n=V((0,0,0))
                    for g in v.link_faces:
                        if g.normal.dot(fn)>=c: n+=g.normal*g.calc_area()
                    n=n.normalized() if n.length>1e-9 else fn
                    L.append((*v.co,*n,v.co[ui[0]]/t,v.co[ui[1]]/t))
            bm.free()
        b=struct.pack('<i',len(out)); tot=0
        for mat,L in out.items():
            m=mat.encode(); b+=struct.pack('<i',len(m))+m+struct.pack('<i',len(L))+np.array(L,'<f4').tobytes(); tot+=len(L)//3
        open(f'{OUT}/{s.name}.bytes','wb').write(b); print(s.name,tot,'driehoeken')
RX=lambda a:Matrix.Rotation(a,3,'X'); RY=lambda a:Matrix.Rotation(a,3,'Y'); RZ=lambda a:Matrix.Rotation(a,3,'Z')
def smooth(pts,k=4):
    k=max(2,k-1)
    """Catmull-Rom door de punten"""
    P=[V(p) for p in pts]; o=[]
    for i in range(len(P)-1):
        a,b,c,d=P[max(i-1,0)],P[i],P[i+1],P[min(i+2,len(P)-1)]
        for j in range(k):
            t=j/k; o.append(.5*((2*b)+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3))
    return o+[P[-1]]

# ---------------------------------------------------------------- stoelen
def chair():
    m=M('chair')
    for sx in(-1,1):   # sledeframe van stalen buis
        x=sx*.2
        m.tube('chrome',smooth([(x,.44,.17),(x*1.03,.40,.19),(x*1.08,.03,.21),(x*1.08,.012,.17),(x*1.08,.012,-.19),(x*1.08,.03,-.22),(x,.43,-.17),(x*.98,.60,-.205),(x*.95,.80,-.245)],3),.0105,7)
    m.tube('chrome',[(-.2,.425,.12),(.2,.425,.12)],.009,6); m.tube('chrome',[(-.2,.425,-.13),(.2,.425,-.13)],.009,6)
    def seat(u,v):
        x=(u-.5)*.43; z=.21-v*.41; y=.452+.05*max(0,(abs(u-.5)*2))**3*.35-.012*math.sin(pi*v)*(1-(2*u-1)**2)-(.05*max(0,.18-v)/.18*max(0,.18-v)/.18*.7)
        w=1-.10*max(0,(v-.6)/.4)**2-.06*max(0,(.15-v)/.15)**2
        return (x*w,y,z)
    m.sheet('SEAT',seat,8,8,.013)
    def back(u,v):
        x=(u-.5)*.42; y=.62+v*.24; b=.045*(1-(2*u-1)**2); e=1-.12*abs(2*v-1)**3
        return (x*e,y,-.195-.17*v*.24-b)
    m.sheet('SEAT',back,8,5,.012); return m
def office():
    m=M('officechair')
    for i in range(5):
        a=2*pi*i/5; d=V((math.sin(a),0,math.cos(a)))
        m.tube('plastic',[d*.03+V((0,.105,0)),d*.16+V((0,.095,0)),d*.31+V((0,.07,0))],[.028,.02,.015],6)
        q=RY(a)@RZ(pi/2)
        for o in(-.016,.016): m.lathe('black',[(0,-.01),(.022,-.01),(.027,-.004),(.027,.004),(.022,.01),(0,.01)],d*.31+V((math.cos(a)*o,.028,-math.sin(a)*o)),10,q)
    m.lathe('plastic',[(.032,.07),(.032,.24),(.03,.25)],n=10); m.lathe('chrome',[(.016,.24),(.016,.42)],n=8)
    m.box('plastic',(0,.425,0),(.22,.035,.26),.01)
    def seat(u,v):
        a=2*u-1;b=2*v-1; k=max(abs(a),abs(b)); return None
    def pad(cx,cy,cz,w,h,d,rot=None,bul=.02):
        bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=3,use_grid_fill=True)
        for v in bm.verts:
            x,y,z=v.co*2; r=(abs(x)**5+abs(z)**5)**(1/5) if max(abs(x),abs(z))>0 else 1; kk=max(abs(x),abs(z))/r if r>0 else 1
            e=max(abs(x*kk),abs(z*kk)); sh=1-.10*abs(y)**2
            v.co=V((x*kk*w/2*sh,(y*h/2)*(1-.45*e**6)+bul*(1-e*e)*(1 if y>0 else .3),z*kk*d/2*sh))
        if rot: bm.transform(rot.to_4x4())
        bm.transform(Matrix.Translation((cx,cy,cz))); m.add('fabric_grey',bm,75)
    pad(0,.485,.0,.50,.085,.48)
    pad(0,.84,-.235,.45,.07,.54,RX(pi/2-.12),.018)
    m.tube('plastic',smooth([(0,.42,-.08),(0,.43,-.24),(0,.50,-.30),(0,.72,-.275)],3),.022,6)
    for sx in(-1,1):
        m.tube('plastic',smooth([(sx*.2,.43,.0),(sx*.285,.45,.0),(sx*.29,.60,-.02),(sx*.285,.67,-.02)],3),.014,6); m.box('plastic',(sx*.285,.685,.0),(.065,.03,.26),.014)
    return m
def stool():
    m=M('stool')
    m.lathe('leather',[(0,.79),(.12,.79),(.165,.78),(.183,.755),(.18,.725),(.165,.712),(0,.712)],n=20)
    m.lathe('chrome',[(.168,.712),(.172,.70),(.165,.69),(.04,.685),(.026,.66),(.026,.05),(.05,.035),(.18,.018),(.205,.01),(.205,0)],n=20,ang=35)
    m.tube('chrome',[(.15*math.cos(2*pi*i/16),.28,.15*math.sin(2*pi*i/16)) for i in range(16)],.010,6,True)
    for i in range(3): a=2*pi*i/3; m.tube('chrome',[(.02*math.cos(a),.28,.02*math.sin(a)),(.15*math.cos(a),.28,.15*math.sin(a))],.007,5)
    return m
# ---------------------------------------------------------------- werkplek
def pc():
    m=M('pcset')
    m.box('black',(0,1.02,-.17),(.58,.35,.028),.008); m.box('screen',(0,1.028,-.1545),(.552,.312,.002),0,1)
    m.box('black',(0,.93,-.205),(.07,.22,.02),.006); m.box('black',(0,.756,-.19),(.24,.012,.17),.005)
    m.box('plastic',(0,.757,.09),(.44,.014,.135),.005)
    for r in range(5):
        n=[15,15,14,13,8][r]; x=-.21
        for i in range(n):
            w=.42/n if r<4 else [.03,.03,.03,.2,.03,.03,.03,.03][i]; m.box('black',(x+w/2,.768,.04+r*.0245),(w-.004,.009,.0205),0); x+=w
    m.box('plastic',(.31,.765,.1),(.058,.03,.1),.012); m.box('black',(.29,.7525,.1),(.22,.003,.2),0)
    m.tube('black',smooth([(.31,.757,.05),(.30,.754,-.05),(.22,.754,-.14),(.1,.754,-.2)],3),.0018,4)
    m.lathe('ceramic',[(0,.755),(.034,.755),(.038,.76),(.04,.845),(.037,.845),(.034,.77),(0,.768)],(-.36,0,.02),14)
    m.tube('ceramic',smooth([(-.40,.825,.02),(-.425,.82,.02),(-.425,.785,.02),(-.398,.775,.02)],3),.005,5)
    m.box('paper',(-.42,.7535,.17),(.21,.006,.297),0,rot=RY(.2)); m.box('paper',(-.40,.758,.18),(.21,.002,.297),0,rot=RY(-.08))
    return m
def pctower():
    m=M('pctower'); m.box('black',(0,.22,0),(.19,.43,.44),.008); m.box('plastic',(0,.22,.222),(.17,.40,.012),.005)
    m.box('chrome',(.05,.39,.229),(.018,.018,.004),.002)
    for i in range(9): m.box('black',(0,.06+i*.018,.229),(.13,.006,.003),0)
    m.box('black',(0,.33,.229),(.146,.04,.003),.001); return m
def radiator(w=1.2,name='radiator'):
    m=M(name); n=round(w/.05)
    for zf in(.045,.115):
        bm=bmesh.new(); P=[]
        for i in range(n*4+1):
            x=-w/2+w*i/(n*4); z=zf+[0,.009,.009,0][i%4]*(1 if zf>.1 else -1); P.append((x,z))
        a=[[bm.verts.new((x,y,z)) for x,z in P] for y in(.17,.68)]
        for i in range(len(P)-1): bm.faces.new([a[0][i],a[0][i+1],a[1][i+1],a[1][i]])
        if zf<.1: bmesh.ops.reverse_faces(bm,faces=bm.faces)
        m.parts.append(('plastic_white',bm,30,None))
    m.box('plastic_white',(0,.688,.08),(w,.012,.10),.004)
    for i in range(int(w/.028)): m.box('black',(-w/2+.02+i*.028,.6945,.08),(.012,.002,.07),0)
    for sx in(-1,1): m.box('plastic_white',(sx*w/2,.425,.08),(.012,.52,.10),.004)
    m.tube('chrome',[(w/2+.045,0,.08),(w/2+.045,.20,.08),(w/2,.20,.08)],.009,6); m.tube('chrome',[(w/2+.085,0,.08),(w/2+.085,.62,.08),(w/2,.62,.08)],.009,6)
    m.lathe('plastic_white',[(0,0),(.02,0),(.022,.01),(.02,.055),(0,.06)],(w/2+.05,.62,.08),10,RZ(-pi/2)); return m
# ---------------------------------------------------------------- sanitair
def toilet():
    m=M('toilet'); bm=bmesh.new(); rings=[]
    prof=[(.02,.10,.13,-.05),(.05,.105,.15,-.04),(.2,.11,.16,-.03),(.3,.15,.2,-.005),(.37,.182,.235,.02),(.40,.188,.243,.025),(.41,.18,.235,.025),(.405,.135,.185,.035),(.33,.11,.15,.04),(.26,.06,.08,.03)]
    n=20
    for y,rx,rz,cz in prof: rings.append([bm.verts.new((rx*math.cos(2*pi*i/n),y,cz+rz*math.sin(2*pi*i/n)*(1 if math.sin(2*pi*i/n)>0 else .8))) for i in range(n)])
    for a,b in zip(rings,rings[1:]):
        for i in range(n): bm.faces.new([a[i],a[(i+1)%n],b[(i+1)%n],b[i]])
    bm.faces.new(rings[-1]); m.add('ceramic',bm,60)
    bm=bmesh.new(); a=[];b=[]
    for i in range(n):
        s,c=math.sin(2*pi*i/n),math.cos(2*pi*i/n); a.append(bm.verts.new((.192*c,.432,.025+.246*s*(1 if s>0 else .8)))); b.append(bm.verts.new((.192*c,.413,.025+.246*s*(1 if s>0 else .8))))
    bm.faces.new(a); [bm.faces.new([a[i],b[i],b[(i+1)%n],a[(i+1)%n]]) for i in range(n)]; m.add('plastic_white',bm,30)
    m.box('ceramic',(0,.60,-.27),(.38,.36,.165),.03,3); m.box('ceramic',(0,.795,-.27),(.40,.035,.18),.012); m.box('ceramic',(0,.36,-.21),(.2,.12,.15),.02)
    m.lathe('chrome',[(0,.012),(.022,.012),(.026,0)],(0,.813,-.27),12); m.tube('chrome',[(.17,.15,-.345),(.17,.4,-.33),(.15,.44,-.29)],.006,5)
    m.lathe('plastic_white',[(0,-.05),(.055,-.05),(.055,.05),(0,.05)],(.42,.72,-.25),14,RZ(pi/2)); m.box('chrome',(.42,.785,-.29),(.13,.012,.11),.004)
    m.lathe('plastic_white',[(0,0),(.05,0),(.055,.1),(.02,.12),(.012,.38),(0,.38)],(-.32,0,-.25),10); return m
def sink():
    m=M('sink'); bm=bmesh.new(); n=24; rings=[]
    def sq(rx,rz,y,cz): return [bm.verts.new((rx*np.sign(math.cos(a))*abs(math.cos(a))**.6,y,cz+rz*np.sign(math.sin(a))*abs(math.sin(a))**.6)) for a in [2*pi*i/n for i in range(n)]]
    for r in [(.08,.08,.70,-.08),(.19,.15,.74,-.05),(.25,.205,.82,-.045),(.258,.212,.86,-.045),(.25,.204,.87,-.045),(.21,.15,.865,-.02),(.19,.13,.80,-.02),(.10,.07,.76,-.03)]: rings.append(sq(*r))
    for a,b in zip(rings,rings[1:]):
        for i in range(n): bm.faces.new([a[i],a[(i+1)%n],b[(i+1)%n],b[i]])
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1]); m.add('ceramic',bm,55)
    m.lathe('chrome',[(0,.003),(.018,.003),(.02,0)],(0,.762,-.03),12)
    m.tube('chrome',smooth([(0,.86,-.2),(0,.97,-.2),(0,1.0,-.175),(0,.995,-.11),(0,.97,-.09)],3),.011,8); m.lathe('chrome',[(.022,0),(.022,.03),(.016,.05)],(0,.865,-.2),12); m.box('chrome',(0,1.015,-.2),(.018,.008,.07),.003)
    m.tube('chrome',smooth([(0,.72,-.05),(0,.58,-.05),(0,.53,-.09),(0,.56,-.15),(0,.60,-.2),(0,.60,-.25)],3),.016,7)
    m.box('chrome',(0,1.45,-.243),(.56,.71,.008),.002); m.box('mirror',(0,1.45,-.2385),(.54,.69,.002),0)
    m.box('plastic_white',(.38,1.2,-.20),(.11,.2,.09),.015); m.box('black',(.38,1.12,-.158),(.05,.03,.012),.004)
    m.box('plastic_white',(-.42,1.25,-.18),(.26,.34,.12),.015); m.box('paper',(-.42,1.07,-.17),(.2,.05,.012),0); return m
# ---------------------------------------------------------------- klein spul
def extinguisher():
    m=M('extinguisher'); z=.1
    m.lathe('red',[(0,.29),(.06,.29),(.074,.30),(.078,.32),(.078,.70),(.07,.745),(.045,.775),(.024,.785)],(0,0,z),16)
    m.lathe('black',[(.079,.29),(.081,.30),(.079,.315)],(0,0,z),16); m.lathe('metal',[(.024,.78),(.024,.815),(0,.815)],(0,0,z),10)
    m.box('black',(0,.85,z+.02),(.022,.018,.14),.004,rot=RX(-.18)); m.box('black',(0,.82,z+.02),(.022,.014,.13),.004); m.lathe('plastic_white',[(0,0),(.016,0),(.016,.012),(0,.012)],(0,.80,z+.025),10,RX(pi/2))
    m.tube('black',smooth([(.02,.80,z),(.085,.79,z+.02),(.105,.70,z+.02),(.10,.50,z+.02),(.095,.40,z+.02)],4),.009,6); m.lathe('black',[(.011,0),(.02,-.09),(.016,-.09)],(.095,.40,z+.02),8)
    m.box('paper',(0,.52,z+.0775),(.085,.15,.002),0); m.box('metal',(0,.6,.012),(.05,.4,.02),.003)
    m.box('red',(0,1.25,.006),(.2,.2,.006),.001); m.box('paper',(0,1.25,.0095),(.015,.11,.001),0); m.box('paper',(.03,1.25,.0095),(.05,.10,.001),0); return m
def bottle(name,mat):
    m=M(name); m.lathe(mat,[(0,.004),(.028,0),(.034,.006),(.0345,.12),(.032,.15),(.018,.195),(.0135,.215),(.0135,.275),(.016,.277),(.016,.292),(0,.293)],n=12); m.lathe('paper',[(.0352,.045),(.0352,.115)],n=12)
    m.lathe('chrome',[(.0145,.245),(.0165,.277),(.0165,.294),(0,.295)],n=10); return m
def pendant():
    m=M('pendant'); m.lathe('black',[(.03,.03),(.035,0),(.06,-.02),(.13,-.07),(.18,-.13),(.20,-.19),(.197,-.19),(.175,-.13),(.12,-.075),(.03,-.03)],n=20,ang=60); m.lathe('lamp',[(0,-.05),(.03,-.07),(.045,-.11),(.03,-.145),(0,-.155)],n=10); return m
def keg():
    m=M('keg'); m.lathe('metal',[(.15,.03),(.19,.0),(.2,.01),(.2,.06),(.187,.075),(.187,.18),(.197,.2),(.187,.22),(.187,.36),(.197,.38),(.187,.40),(.187,.52),(.2,.54),(.2,.595),(.19,.6),(.185,.56),(.16,.53),(.05,.55),(0,.55)],n=20,ang=50); m.lathe('chrome',[(.03,.55),(.03,.575),(0,.575)],n=10); return m
def lamppost():
    m=M('lamppost'); m.lathe('trim',[(.11,0),(.11,.02),(.075,.06),(.07,.5),(.055,.55),(.04,3.9),(.05,3.92),(.05,4.0),(.03,4.03)],n=12)
    m.lathe('trim',[(.05,4.0),(.24,4.10),(.27,4.14),(.27,4.17),(.2,4.21),(0,4.23)],n=18); m.lathe('lamp',[(0,4.085),(.2,4.095),(.22,4.12)],n=16); m.box('metal',(0,.35,.071),(.07,.16,.006),.002); return m
def bench():
    m=M('parkbench')
    for z,y,a in[(.19,.445,-.05),(.09,.45,0),(-.01,.448,.02),(-.11,.44,.06)]: m.box('wood',(0,y,z),(1.6,.035,.085),.008,rot=RX(a))
    for y,z in[(.57,-.205),(.68,-.235),(.79,-.265)]: m.box('wood',(0,y,z),(1.6,.085,.032),.008,rot=RX(-.27))
    for sx in(-.68,.68):
        m.tube('trim',smooth([(sx,0,.22),(sx,.2,.17),(sx,.41,.2),(sx,.425,.05),(sx,.415,-.12),(sx,.52,-.215),(sx,.84,-.305)],3),.02,6); m.tube('trim',smooth([(sx,0,-.28),(sx,.2,-.2),(sx,.41,-.12)],3),.02,6); m.tube('trim',smooth([(sx,.43,.2),(sx,.62,.2),(sx,.65,.12),(sx,.64,-.24)],3),.016,6)
    return m
def handle():   # deurkruk op rozet, x = naar de vrije kant, z = uit het deurblad
    m=M('doorhandle')
    for s in(1,-1):
        m.box('chrome',(0,0,s*.024),(.04,.17,.007),.003); m.tube('chrome',smooth([(0,.03,s*.026),(0,.03,s*.065),(-.02,.03,s*.075),(-.115,.03,s*.075)],3),.009,7); m.lathe('black',[(0,0),(.008,0)],(0,-.045,s*.0285),8,RX(pi/2 if s>0 else -pi/2))
    return m
def wallbits():
    m=M('lightswitch'); m.box('plastic_white',(0,0,.005),(.083,.083,.01),.003); m.box('plastic_white',(0,0,.012),(.055,.055,.008),.002,rot=RX(.06)); m.save()
    m=M('socket')
    for x in(-.041,.041): m.box('plastic_white',(x,0,.005),(.081,.083,.01),.003); m.lathe('black',[(0,.0),(.019,.0)],(x,0,.0105),14,RX(pi/2)); m.lathe('plastic_white',[(.019,0),(.022,.003),(.024,0)],(x,0,.010),14,RX(pi/2))
    return m
def bike(name,paint):
    m=M(name); R=.335
    def wheel(z):
        m.tube('black',[(0,R+(R-.015)*math.sin(2*pi*i/22),z+(R-.015)*math.cos(2*pi*i/22)) for i in range(22)],.017,6,True)
        m.tube('chrome',[(0,R+(R-.04)*math.sin(2*pi*i/22),z+(R-.04)*math.cos(2*pi*i/22)) for i in range(22)],.009,4,True)
        for i in range(12): a=2*pi*i/12+.1; m.tube('chrome',[(.02*(-1)**i,R,z),(0,R+(R-.045)*math.sin(a),z+(R-.045)*math.cos(a))],.0016,3,cap=False)
        m.lathe('metal',[(0,-.05),(.02,-.045),(.02,.045),(0,.05)],(0,R,z),8,RZ(pi/2))
    F,B=.56,-.52; wheel(F); wheel(B); bb=(0,.29,-.05); st=(0,.80,-.22); hd=(0,.86,.36); hb=(0,.70,.41)
    for a,b,r in[(bb,(0,.72,-.195),.016),(bb,hb,.017),((0,.42,-.095),hd,.014),(hd,hb,.018)]: m.tube(paint,[a,b],r,7)
    for sx in(-1,1):
        m.tube(paint,[(sx*.02,.29,-.07),(sx*.05,R,B)],.009,5); m.tube(paint,[(sx*.015,.66,-.18),(sx*.05,R,B)],.008,5); m.tube(paint,smooth([(sx*.03,.70,.41),(sx*.045,.55,.455),(sx*.05,R,F)],2),.011,5)
        m.tube('chrome',smooth([(0,1.05,.33),(sx*.12,1.07,.33),(sx*.24,1.06,.25),(sx*.28,1.05,.12)],3),.011,6); m.tube('black',[(sx*.265,1.05,.17),(sx*.285,1.05,.05)],.016,6)
    m.tube('chrome',[(0,.70,-.19),(0,.90,-.25)],.012,6); m.tube('chrome',[(0,.86,.36),(0,1.05,.32)],.012,6)
    m.box('black',(0,.93,-.27),(.17,.05,.24),.024,3); m.box('black',(.045,.31,-.28),(.02,.09,.52),.01)
    for a0,a1,z in[(.3,2.9,F),(.2,2.75,B)]: 
        for k in range(8):
            a,b=a0+(a1-a0)*k/8,a0+(a1-a0)*(k+1)/8; r=R+.03; p=lambda t,x:(x,R+r*math.sin(t),z+r*math.cos(t)); bm=bmesh.new(); bm.faces.new([bm.verts.new(p(a,-.026)),bm.verts.new(p(a,.026)),bm.verts.new(p(b,.026)),bm.verts.new(p(b,-.026))]); m.add('black',bm)
    m.box('black',(0,.74,B),(.14,.012,.36),.004); m.lathe('chrome',[(0,0),(.09,0)],(.05,.29,-.05),14,RZ(-pi/2)); m.lathe('lamp',[(0,.03),(.03,.02),(.035,0)],(0,.80,.45),10,RX(pi/2)); m.box('red',(0,.70,B-.2),(.07,.04,.02),.006); return m
# ---------------------------------------------------------------- auto's
def vehicle(name,st,cab,wheels,paint='PAINT',van=False,hw=.33):
    m=M(name); Z=[s[0] for s in st][::-1]; F=[PC(Z,[s[i] for s in st][::-1]) for i in range(1,6)]
    zf,zr=st[0][0],st[-1][0]; zs=set([s[0] for s in st]+[z for c in cab for z in c[1:3]])
    zs|=set(np.linspace(zr,zf,26)); zs=sorted(zs); o=[zs[0]]
    for z in zs[1:]:
        if z-o[-1]>.012: o.append(z)
    zs=o; rows=[]; bm=bmesh.new()
    def sect(z):
        w,yb,ys,yt,wt=[float(f(z)) for f in F]; ym=(yb+ys)/2
        p=[(0,yb),(w*.86,yb),(w*.955,yb+.05),(w,ym),(w*.995,ys-.10),(w*.965,ys-.02),(w*.93,ys)]
        ww=w*.93; h=yt-ys; e=min(1,h/.25)
        p+=[(ww+(wt-ww)*.5+.018*e,ys+h*.5),(wt+.02*e,yt-h*.10),(wt-.03,yt-h*.02),(wt*.6,yt+.012),(0,yt+.022)]
        return p
    for z in zs:
        s=sect(z); L=[bm.verts.new((x,y,z)) for x,y in s]; R=[L[0]]+[bm.verts.new((-x,y,z)) for x,y in s[1:-1]]+[L[-1]]; rows.append((L,R))
    faces={}
    for i in range(len(zs)-1):
        zc=(zs[i]+zs[i+1])/2
        for side in(0,1):
            a,b=rows[i][side],rows[i+1][side]
            for j in range(len(a)-1):
                q=[a[j],a[j+1],b[j+1],b[j]]; f=bm.faces.new(q if side else q[::-1]); mt=0
                if j in(0,1): mt=2
                for kind,z0,z1 in cab:
                    if z0-1e-6<=zc<=z1+1e-6:
                        if kind=='side' and j in(6,7): mt=1
                        if kind=='front' and j in(8,9,10): mt=1
                        if kind=='pillar' and j in(6,7): mt=2
                f.material_index=mt
    for r in(rows[0],rows[-1]):
        vs=r[0]+r[1][1:-1][::-1]; f=bm.faces.new(vs)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
    me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for i in range(3): me.materials.append(bpy.data.materials.new('x%d'%i))
    ob=bpy.data.objects.new(name,me); bpy.context.scene.collection.objects.link(ob)
    W=float(max(s[1] for s in st))
    for wz in wheels:
        for sx in(-1,1):
            c=bmesh.new(); bmesh.ops.create_cone(c,cap_ends=True,segments=28,radius1=hw+.055,radius2=hw+.055,depth=.62)
            c.transform(Matrix.Translation((sx*(W+.06),hw+.01,wz))@Matrix.Rotation(pi/2,4,'Y')); cm=bpy.data.meshes.new('c')
            for f in c.faces: f.material_index=2
            c.to_mesh(cm); c.free()
            for i in range(3): cm.materials.append(me.materials[i])
            co=bpy.data.objects.new('c',cm); bpy.context.scene.collection.objects.link(co)
            md=ob.modifiers.new('b','BOOLEAN'); md.object=co; md.operation='DIFFERENCE'; md.solver='EXACT'
    dg=bpy.context.evaluated_depsgraph_get(); ev=ob.evaluated_get(dg).to_mesh(); 
    for k,mn in enumerate([paint,'car_glass','black']):
        b=bmesh.new(); b.from_mesh(ev); bmesh.ops.delete(b,geom=[f for f in b.faces if f.material_index!=k],context='FACES'); m.parts.append((mn,b,38,None))
    for wz in wheels:
        for sx in(-1,1):
            c=(sx*(W-.115),hw,wz); q=RZ(-pi/2*sx)
            m.lathe('black',[(hw*.62,.09),(hw*.9,.105),(hw*.985,.085),(hw,.05),(hw,-.08),(hw*.9,-.1)],c,24,q,35)
            m.lathe('chrome',[(hw*.63,.092),(hw*.60,.09),(hw*.56,.045)],c,20,q); m.lathe('black',[(hw*.6,.02),(0,.02)],c,16,q)
            for i in range(5):
                a=2*pi*i/5; d=V((0,math.sin(a),math.cos(a))); m.box('chrome',V(c)+d*hw*.31+V((sx*.06,0,0)),(.022,hw*.56,.055),.008,1,RX(-a+pi/2) if False else Matrix.Rotation(pi/2-a,3,'X'))
            m.lathe('chrome',[(hw*.16,.05),(hw*.14,.075),(0,.08)],c,10,q)
    def fw(z): return float(F[0](z))
    ysf=float(F[2](zf-.12))
    for sx in(-1,1):
        x=sx*(fw(zf-.06)-.19); m.box('lamp_off',(x,ysf-.10,zf-.035),(.30,.12,.09),.035,3,RY(sx*.30)); m.box('red_glass',(sx*(fw(zr+.05)-(.07 if van else .13)),(1.0 if van else .83),zr+.03),((.10 if van else .22),(.42 if van else .13),.09),.025,2,RY(-sx*.2))
        zm=[c for c in cab if c[0]=='side'][-1][2]-(.28 if not van else .3); ys=float(F[2](zm)); m.box(paint if not van else 'black',(sx*(fw(zm)+.075),ys+.07,zm),(.17,.125,.075),.03,3); m.box('mirror',(sx*(fw(zm)+.075),ys+.07,zm-.038),(.14,.095,.004),.001)
        for zh in([.02,-.95] if not van else [.95]): 
            y=float(F[2](zh))-.085; m.box(paint if not van else 'black',(sx*(fw(zh)+.012),y,zh),(.022,.024,.16),.008)
        lines=[1.02,-.30,-1.12] if not van else [1.35,.52,-.75]
        for zl in lines:
            pts=[]; s=sect(zl)
            for x,y in s[2:7]: pts.append((sx*(x+.0008),y,zl))
            m.tube('black',pts,.0035,4)
    m.box('black',(0,ysf-.13,zf-.01),(.62,.07,.05),.015); m.box('black',(0,.33,zf-.02),(1.1,.13,.07),.02); m.box('black',(0,.33,zr+.02),(1.2,.12,.07),.02)
    m.box('plate',(0,.46,zf+.018),(.52,.11,.012),.002); m.box('plate',(0,(.62 if not van else .55),zr-.012),(.52,.11,.012),.002)
    return m
car=[(2.06,.62,.32,.60,.63,.52),(1.98,.76,.24,.68,.735,.62),(1.75,.835,.2,.745,.81,.68),(1.35,.875,.19,.81,.885,.70),(.98,.885,.19,.86,.95,.71),(.60,.89,.19,.885,1.17,.65),(.22,.89,.19,.90,1.385,.585),(-.10,.89,.19,.91,1.445,.57),(-.7,.89,.19,.925,1.46,.565),(-1.25,.885,.19,.94,1.42,.56),(-1.62,.87,.2,.95,1.31,.56),(-1.92,.83,.24,.94,1.05,.60),(-2.04,.77,.3,.86,.92,.60),(-2.08,.66,.36,.72,.76,.52)]
carcab=[('front',.24,.96),('side',-.30,.80),('pillar',-.40,-.30),('side',-1.10,-.40),('pillar',-1.2,-1.10),('side',-1.52,-1.2),('front',-1.88,-1.36)]
carcab=[c for c in carcab if c[0]!='side']+[('side',-1.52,-1.2),('side',-1.10,-.40),('side',-.30,.80)]
van=[(2.50,.74,.34,.72,.76,.62),(2.42,.86,.26,.86,.92,.72),(2.2,.93,.24,.98,1.06,.78),(1.85,.96,.22,1.08,1.18,.80),(1.45,.97,.22,1.13,1.62,.80),(1.12,.975,.22,1.15,1.95,.79),(.8,.98,.22,1.16,2.08,.80),(0,.98,.22,1.17,2.13,.81),(-1.5,.98,.22,1.17,2.13,.81),(-2.3,.975,.22,1.17,2.11,.81),(-2.44,.95,.26,1.16,2.06,.80),(-2.5,.90,.32,1.12,1.98,.76)]
vancab=[('front',1.14,1.84),('side',.62,1.62)]
# ---------------------------------------------------------------- groen
def leafcards(cs,size,rng,ell,center,uvs,tilt=.6):
    out=[]
    for c in cs:
        c=V(c); n0=V(((c.x-center[0])/ell[0]**2,(c.y-center[1])/ell[1]**2,(c.z-center[2])/ell[2]**2)).normalized()
        d=(n0+V((rng.gauss(0,1),rng.gauss(0,1),rng.gauss(0,1)))*tilt).normalized(); u=d.orthogonal().normalized(); u=Matrix.Rotation(rng.uniform(0,2*pi),3,d)@u; w=d.cross(u); s=size*rng.uniform(.75,1.25)/2
        U=rng.choice(uvs); p=[c-u*s-w*s,c+u*s-w*s,c+u*s+w*s,c-u*s+w*s]; ns=[]
        for q in p: ns.append((n0*.8+(q-V(center)).normalized()*.6+V((0,.25,0))).normalized())
        out.append((p,[(U[0],U[1]),(U[2],U[1]),(U[2],U[3]),(U[0],U[3])],ns))
    return out
Q=[(0,0,.5,.5),(.5,0,1,.5),(0,.5,.5,1),(.5,.5,1,1)]
def tree(name,seed,h=6.):
    r=random.Random(seed); m=M(name); tips=[]
    trunk=[(0,-.05,0)]; x=z=0
    for i in range(1,7): x+=r.uniform(-.07,.07);z+=r.uniform(-.07,.07); trunk.append((x,h*.72*i/6,z))
    m.tube('bark',[(0,-.05,0)]+trunk[1:],[.21,.15,.13,.115,.09,.065,.035],9)
    for k in range(9):
        t=.50+.47*k/9; i=int(t*6); f=t*6-i; b=V(trunk[i]).lerp(V(trunk[min(i+1,6)]),f); a=k*2.4+r.uniform(-.3,.3); L=h*(.30-.14*abs(t-.55))*r.uniform(.9,1.1)
        d=V((math.cos(a),r.uniform(.45,.8),math.sin(a))); e=b+d*L*.75; mid=b.lerp(e,.5)+V((0,-.08,0)); m.tube('bark',[b,mid,e],[.05,.034,.014],5); tips+=[(e,.95),(mid.lerp(e,.5),.7)]
        for q in(-.7,.7): dd=Matrix.Rotation(q,3,'Y')@d; e2=mid+dd*L*.42; m.tube('bark',[mid,e2],[.022,.008],4); tips.append((e2,.8))
    tips.append((V(trunk[-1])+V((0,h*.1,0)),1.0)); C=(0,h*.66,0); E=(h*.32,h*.32,h*.32); cs=[]
    for p,s in tips:
        for _ in range(7): cs.append(p+V((r.gauss(0,.33),r.gauss(0,.26),r.gauss(0,.33)))*s*h/6)
    # niets lager dan 2,1 m, anders hangen er takjes op ooghoogte in beeld
    m.cards('leafcard',[c for c in leafcards(cs,1.05*h/6,r,E,C,Q) if min(q[1] for q in c[0])>2.1]); return m
def bush(name,seed):
    r=random.Random(seed); m=M(name); bm=bmesh.new(); bmesh.ops.create_icosphere(bm,subdivisions=2,radius=1)
    for v in bm.verts: 
        k=1+.12*math.sin(v.co.x*5+seed)*math.cos(v.co.z*4+seed); v.co=V((v.co.x*.70*k,.66+v.co.y*.60*k,v.co.z*.70*k))
    m.add('leaves_core',bm,80); cs=[]
    for i in range(110):
        a=r.uniform(0,2*pi); y=r.uniform(-.75,1); q=math.sqrt(max(0,1-y*y)); k=r.uniform(.88,1.08); cs.append((math.cos(a)*q*.84*k,.68+y*.68*k,math.sin(a)*q*.84*k))
    m.cards('leafcard',leafcards(cs,.52,r,(1,.8,1),(0,.6,0),Q,.45)); return m
def grass(name,seed,n=9,R=.45):
    r=random.Random(seed); m=M(name); o=[]
    for i in range(n):
        a=r.uniform(0,2*pi); rr=R*math.sqrt(r.random()); c=V((math.cos(a)*rr,0,math.sin(a)*rr)); t=r.uniform(0,pi); u=V((math.cos(t),0,math.sin(t)))*r.uniform(.13,.2); h=V((r.uniform(-.05,.05),r.uniform(.16,.30),r.uniform(-.05,.05)))
        o.append(([c-u,c+u,c+u+h,c-u+h],[(0,.02),(1,.02),(1,.98),(0,.98)],[V((0,1,0))]*4))
    m.cards('grasscard',o); return m
def plant():
    r=random.Random(5); m=M('plant'); m.lathe('ceramic_grey',[(.13,0),(.15,.01),(.195,.36),(.2,.38),(.185,.38),(.18,.33),(0,.33)],n=20); m.lathe('soil',[(.182,.335),(0,.35)],n=14)
    o=[]
    for i in range(22):   # lange overhangende bladeren
        a=i*2.4; t=i/22; tall=.95-.5*t; out=.12+.42*t; d=V((math.cos(a),0,math.sin(a))); s=V((-d.z,0,d.x)); w=.05+.015*r.random(); P=smooth([d*.02+V((0,.33,0)),d*out*.35+V((0,.33+tall*.62,0)),d*out*.8+V((0,.33+tall*.86,0)),d*out*1.25+V((0,.33+tall*.66,0))],3)
        for k in range(len(P)-1):
            f0,f1=k/(len(P)-1),(k+1)/(len(P)-1); n=((P[k+1]-P[k]).cross(s)).normalized(); n=n if n.y>0 else -n; n=(n+V((0,.4,0))).normalized()
            o.append(([P[k]-s*w,P[k]+s*w,P[k+1]+s*w,P[k+1]-s*w],[(0,f0),(1,f0),(1,f1),(0,f1)],[n]*4))
    m.cards('plantcard',o); return m
# ---------------------------------------------------------------- dekking (Testarena)
def bag(m,c,size,yaw,r,mat='sandbag'):
    """gevulde zandzak: platgedrukt kussen met slappe hoeken"""
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=2); bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=2,use_grid_fill=True)
    a,b,d=(q/2 for q in size); ph=r.uniform(0,6)
    for v in bm.verts:
        x,y,z=v.co; e=(abs(x)**4+abs(y)**2.6+abs(z)**4)**.25 or 1; k=1/e if max(abs(x),abs(y),abs(z))>.99 else 1
        x,y,z=x*k,y*k,z*k; w=1+.05*math.sin(x*3+ph)*math.cos(z*3-ph); v.co=V((x*a*w,y*b*(1-.16*x*x)-.012*x*x,z*d*w))
    bm.transform(RY(yaw).to_4x4()); bm.transform(Matrix.Translation(c)); m.add(mat,bm,75)
def bagwall(name,rows,L=2.4,arc=0,seed=1):
    """muur van zandzakken; arc = hoek in radialen (0 = recht). Uiteinden lopen trapsgewijs af."""
    r=random.Random(seed); m=M(name); bw=.5; R=L/arc if arc else 0
    for j in range(rows):
        inset=max(0,j-(rows-3))*.16; LL=L-2*inset; n=max(1,round(LL/bw-(.5 if j%2 else 0))); w=LL/n
        for i in range(n):
            u=-LL/2+w*(i+.5)
            if arc: a=u/R; p=(R*math.sin(a),0,R*math.cos(a)-R); yaw=a
            else: p=(u,0,0); yaw=0
            bag(m,(p[0]+r.uniform(-.01,.01),.078+j*.143,p[2]+r.uniform(-.018,.018)),(w*1.07,.178,.40-.008*j),yaw+r.uniform(-.05,.05),r)
    return m
def twall():
    """betonnen keerwand, 1,2 m breed en 2,4 m hoog, met afgeronde voet"""
    m=M('twall'); half=[(.46,0),(.46,.12),(.43,.17),(.30,.22),(.19,.30),(.135,.42),(.115,.6),(.107,1.0),(.10,1.4),(.092,1.8),(.085,2.2),(.08,2.34),(.055,2.39),(0,2.4)]
    prof=half+[(-z,y) for z,y in half[-2::-1]]; xs=[-.596,-.58,-.2,.2,.58,.596]; bm=bmesh.new()
    rows=[[bm.verts.new((x,y-(0 if 0<i<5 else .012)*(y>.05),z*(1 if 0<i<5 else .93))) for z,y in prof] for i,x in enumerate(xs)]
    for a,b in zip(rows,rows[1:]):
        for i in range(len(prof)-1): bm.faces.new([a[i],b[i],b[i+1],a[i+1]])
    for q in(rows[0],rows[-1]):
        N=len(q)
        for i in range(N//2): f=[q[i],q[i+1],q[N-2-i],q[N-1-i]]; f=list(dict.fromkeys(f)); bm.faces.new(f)
    m.add('concrete',bm,35)
    for x in(-.34,.34): m.tube('metal',smooth([(x-.05,2.36,0),(x-.045,2.45,0),(x,2.48,0),(x+.045,2.45,0),(x+.05,2.36,0)],3),.011,6)
    return m
def pipe():
    """betonnen rioolbuis, langs x, binnen 1,3 m"""
    m=M('pipe'); ro,ri=.8,.66; n=28; P=[(-1.2,ri+.01),(-1.2,ro-.02),(-1.18,ro),(-.6,ro),(0,ro),(.6,ro),(.88,ro),(.92,ro+.07),(1.18,ro+.07),(1.2,ro+.05),(1.2,ri+.06),(1.1,ri+.05),(1.08,ri),(.4,ri),(-.4,ri),(-1.18,ri)]
    bm=bmesh.new(); g=[[bm.verts.new((x,.8+q*math.cos(2*pi*i/n),q*math.sin(2*pi*i/n))) for x,q in P] for i in range(n)]
    for i in range(n):
        a,b=g[i],g[(i+1)%n]
        for k in range(len(P)): bm.faces.new([a[k],a[(k+1)%len(P)],b[(k+1)%len(P)],b[k]])
    m.add('concrete',bm,40)
    for s in(-1,1):
        for x in(-.8,.6): m.box('wood_dark',(x,.07,s*.42),(.12,.14,.34),.012,rot=RX(s*-.35))
    return m
def reel():
    """houten kabelhaspel, as langs z, 1,5 m hoog"""
    m=M('reel'); RXh=RX(pi/2); r=random.Random(4)
    for s in(-1,1):
        z=s*.40; m.lathe('wood',[(0,-.03),(.735,-.03),(.75,-.02),(.75,.02),(.735,.03),(0,.03)],(0,.75,z),34,RXh)
        for k in range(-5,6):   # planken op de zijkant
            y=k*.135; w=2*math.sqrt(max(0,.70**2-(abs(y)+.05)**2))
            if w>.2: m.box('wood',(0,.75+y,z+s*.034),(w,.122,.018),.005)
        m.lathe('metal',[(0,0),(.11,0),(.11,.012),(0,.012)],(0,.75,z+s*.045),16,RXh if s>0 else RX(-pi/2)); 
        for a in range(6): m.lathe('metal',[(.022,0),(.02,.02),(0,.024)],(.42*math.cos(a*pi/3+.3),.75+.42*math.sin(a*pi/3+.3),z+s*.043),7,RXh if s>0 else RX(-pi/2))
    pr=[(.0,-.36)]
    for i in range(9): q=-.36+i*.08; pr+=[(.46,q+.004),(.485,q+.04),(.46,q+.076)]
    m.lathe('black',pr+[(0,.36)],(0,.75,0),26,RXh); 
    for s in(-1,1): m.box('wood_dark',(s*.42,.05,.0),(.16,.1,.95),.012,rot=RZ(s*.25))
    return m
def drum(name,mat):
    m=M(name); m.lathe(mat,[(0,.02),(.27,.02),(.285,0),(.295,.012),(.288,.03),(.288,.27),(.299,.285),(.299,.30),(.288,.315),(.288,.57),(.299,.585),(.299,.60),(.288,.615),(.288,.85),(.296,.868),(.286,.882),(.274,.875),(.27,.855),(0,.855)],n=28,ang=45)
    m.lathe('metal',[(.035,.855),(.035,.872),(0,.874)],(.17,0,.06),9); m.lathe('metal',[(.02,.855),(.02,.868),(0,.87)],(-.19,0,-.05),8); return m
def bigbag():
    """volle bouwzak met vier lussen"""
    r=random.Random(9); m=M('bigbag'); bm=bmesh.new(); bmesh.ops.create_cube(bm,size=2); bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=6,use_grid_fill=True)
    for v in bm.verts:
        x,y,z=v.co; e=(abs(x)**5+abs(z)**5)**.2; k=max(abs(x),abs(z))/e if e>0 else 1; x*=k;z*=k; bul=1+.10*(1-y*y)-.03*(y>.9)
        wr=.018*math.sin(y*9+x*4)*math.sin(x*7+z*6+2); top=.06*(1-x*x)*(1-z*z)*(y>.9)+.02*math.sin(x*5)*math.cos(z*6)*(y>.9)
        v.co=V((x*.44*bul+wr*(abs(x)>.7)*(1 if x>0 else -1),.52+y*.51+top,z*.44*bul+wr*(abs(z)>.7)*(1 if z>0 else -1)))
    m.add('bigbag',bm,70)
    for sx in(-1,1):
        for sz in(-1,1):
            p=[(sx*.43,.70,sz*.30),(sx*.42,.98,sz*.36),(sx*.36,1.17+r.uniform(-.03,.03),sz*.40),(sx*.30,1.0,sz*.42),(sx*.30,.70,sz*.435)]; P=smooth(p,3); m.tube('sandbag',P,.017,5)
    return m
def brickwall():
    """oude bakstenen muur, langs x, 6 m, met kijkgat en afgebrokkelde kanten. Raster van halve stenen."""
    r=random.Random(21); m=M('ruinwall'); cw,ch=.2,.14; nx,ny=30,17; T=.18
    top=[]
    for i in range(nx):
        x=(i+.5)*cw-3; d=3-abs(x); h=17 if d>1.0 else 6+int(d*10.5)
        if x>1.0: h=min(h,14)
        top.append(max(5,min(17,h-r.choice([0,0,0,1]))))
    def solid(i,j):
        if not(0<=i<nx and 0<=j<top[i]): return False
        return not(10<=i<=14 and 8<=j<=12)      # kijkgat op ooghoogte
    bm=bmesh.new(); vs={}
    def vt(i,j,k,s=0):
        q=(i,j,k)
        if q not in vs: e=.012; vs[q]=bm.verts.new((i*cw-3+math.sin(i*7.1+j*3.3)*.006,j*ch+(math.sin(i*5+j)*.006 if j else 0),k*T+math.sin(i*2.3+j*4.1)*.004))
        return vs[q]
    for i in range(nx):
        for j in range(ny):
            if not solid(i,j): continue
            for s in(-1,1): bm.faces.new([vt(i,j,s),vt(i+1,j,s),vt(i+1,j+1,s),vt(i,j+1,s)][::s])
            for di,dj,a,b in((-1,0,(i,j),(i,j+1)),(1,0,(i+1,j),(i+1,j+1)),(0,1,(i,j+1),(i+1,j+1))):
                if not solid(i+di,j+dj):
                    for z0,z1 in((-1,0),(0,1)): bm.faces.new([vt(*a,z0),vt(*b,z0),vt(*b,z1),vt(*a,z1)])
            if j>0 and not solid(i,j-1):
                for z0,z1 in((-1,0),(0,1)): bm.faces.new([vt(i,j,z0),vt(i+1,j,z0),vt(i+1,j,z1),vt(i,j,z1)])
    m.add('brick',bm,35)
    m.box('concrete',(-.5,8*ch-.02,0),(1.16,.07,.46),.015); m.box('concrete',(-.5,13*ch+.05,0),(1.4,.12,.40),.015)   # raamdorpel en latei
    m.box('concrete',(-.62,17*ch+.02,0),(2.5,.09,.46),.02)
    for k in range(16):   # losse stenen bij de uiteinden
        s=r.choice((-1,1)); m.box('brick',(s*r.uniform(2.3,3.25),.034+.0*k,r.choice((-1,1))*r.uniform(.26,.7)),(.2,.066,.1),.008,1,rot=RY(r.uniform(0,3)))
    return m
bagwall('bags_low',7,2.4,0,1).save(); bagwall('bags_arc',10,3.4,1.9,2).save(); bagwall('bags_high',14,2.4,0,3).save()
for f in(twall,pipe,reel,bigbag,brickwall): f().save()
drum('drum_a','container_blue').save(); drum('drum_b','container_red').save()
for f in(chair,office,stool,pc,pctower,toilet,sink,extinguisher,pendant,keg,lamppost,bench,handle,wallbits,plant): f().save()
for w in(8,12): radiator(w/10,'radiator%d'%w).save()
for n,mt in(('bottle_g','bottle_green'),('bottle_b','bottle_brown'),('bottle_c','bottle_clear')): bottle(n,mt).save()
for n,p in(('bike_a','car_black'),('bike_b','locker'),('bike_c','car_red')): bike(n,p).save()
vehicle('car',car,carcab,(1.28,-1.27)).save(); vehicle('van',van,vancab,(1.62,-1.55),van=True,hw=.35).save()
for i in range(3): tree('tree%d'%i,11+i).save(); bush('bush%d'%i,3+i).save(); grass('grass%d'%i,i).save()
