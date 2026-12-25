"""Modellen voor de map Ziekenhuis (bedden, rolstoelen, puin, klimop, gaten in de muur). Zelfde vorm en assen als models.py.
python3 models_ziekenhuis.py <FFModels-map>"""
import os,sys
_s=open(os.path.dirname(os.path.abspath(__file__))+'/models.py').read(); exec(_s[:_s.index('# ---------------------------------------------------------------- stoelen')])
exec(_s[_s.index('def leafcards('):_s.index('def tree(')])
TILE.update(zh_metaal=1.2,zh_roest=1.2,zh_puin=1.2,zh_plank=1.5,zh_beton=2.0,zh_plafond=1.2,sandbag=.5,fabric_green=.5,bigbag=.5)
R=random.Random; pp=lambda *a:[V(p) for p in a]; ME='zh_metaal'; RXh=RX(pi/2)
def wiel(m,x,y,z,r=.05,mat='black'): m.lathe(mat,[(0,-.014),(r*.8,-.014),(r,-.008),(r,.008),(r*.8,.014),(0,.014)],(x,y,z),12,RZ(pi/2))
def matras(m,mat,w,l,y,h=.13,seed=1,kuil=.05,rot=None,c=(0,0,0)):
    """doorgezakt matras of laken als dichte vorm"""
    r=R(seed); f=[r.uniform(0,6) for _ in range(4)]; bm=bmesh.new(); bmesh.ops.create_cube(bm,size=2); bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=5,use_grid_fill=True)
    for v in bm.verts:
        x,yy,z=v.co; e=(abs(x)**8+abs(z)**8)**.125; k=max(abs(x),abs(z))/e if e else 1; d=-kuil*(1-x*x)*(1-(z*.8)**2)+.012*math.sin(z*7+f[0]+x*3)+.010*math.sin(x*6+f[1])
        v.co=V((x*k*w/2*(1-.03*(abs(yy)>.9)),y+yy*h/2+d,z*k*l/2*(1-.015*(abs(yy)>.9))))
    if rot: bm.transform(rot.to_4x4())
    bm.transform(Matrix.Translation(c)); m.add(mat,bm,70)
def bed(naam,soort):
    m=M(naam); w,l=.9,2.0
    for s,h in((-1,1.05),(1,.82)):   # hoofdeind op -z
        z=s*l/2; m.tube(ME,smooth([(-w/2,.06,z),(-w/2,h-.12,z),(-w/2+.12,h,z),(w/2-.12,h,z),(w/2,h-.12,z),(w/2,.06,z)],4),.019,8)
        m.tube(ME,[(-w/2,.52,z),(w/2,.52,z)],.014,6)
        for i in range(1,6): m.tube(ME,[(-w/2+w*i/6,.52,z),(-w/2+w*i/6,h-.01,z)],.008,5,cap=False)
        for x in(-w/2,w/2): wiel(m,x,.05,z)
    for x in(-w/2+.02,w/2-.02): m.box(ME,(x,.45,0),(.03,.06,l),.004,1)
    for i in range(9 if soort!='kaal' else 15): m.box('metal' if soort=='kaal' else ME,(0,.465,-l/2+l*(i+.5)/(9 if soort!='kaal' else 15)),(w-.05,.012,.03 if soort=='kaal' else .05),0)
    if soort=='kaal':
        for x in(-.25,0,.25): m.box('metal',(x,.475,0),(.02,.008,l-.06),0)
    else:
        matras(m,'zh_matras',w-.04,l-.06,.56,.15,2 if soort=='a' else 5,.05)
        matras(m,'bigbag',.56,.36,.70,.12,8,.03,RY(.25 if soort=='b' else -.08),(0,0,-.74))
        if soort=='a':   # half afgetrokken laken dat naast het bed hangt
            m.sheet('zh_laken',lambda u,v:(-.30+.80*min(1,u*1.35)+.03*math.sin(v*9),.655+.03*math.sin(v*11+u*5)+.02*math.sin(u*13)-max(0,u-.74)*2.1,-.15+v*.95+.12*u*math.sin(u*4)),12,10,.014,80)
    return m
def nachtkast():
    m=M('zh_nachtkast'); m.box(ME,(0,.44,0),(.42,.66,.40),.012); m.box(ME,(0,.785,0),(.46,.025,.44),.008); m.box(ME,(0,.655,.205),(.37,.15,.02),.005); m.box(ME,(.06,.34,.235),(.37,.40,.02),.005,rot=RY(-.35))
    for y in(.655,.36): m.tube('chrome',[(-.05,y,.225),(-.05,y,.25),(.05,y,.25),(.05,y,.225)],.006,5)
    for x in(-.17,.17):
        for z in(-.16,.16): wiel(m,x,.04,z,.04); m.box(ME,(x,.09,z),(.03,.06,.03),0)
    m.lathe('ceramic',[(0,.80),(.032,.80),(.038,.88),(.034,.88),(.03,.81),(0,.81)],(-.10,0,.04),10); return m
def infuus():
    m=M('zh_infuus')
    for i in range(5):
        a=i*2*pi/5; m.tube('chrome',[(0,.10,0),(.27*math.cos(a),.07,.27*math.sin(a))],.011,5); wiel(m,.27*math.cos(a),.035,.27*math.sin(a),.035)
    m.tube('chrome',[(0,.08,0),(0,1.95,0)],.012,8); m.tube('chrome',[(-.16,1.99,0),(-.13,1.94,0),(.13,1.94,0),(.16,1.99,0)],.007,5)
    m.sheet('bottle_clear',lambda u,v:(.13+(u-.5)*.13,1.90-v*.24,.022*math.sin(pi*u)*math.sin(pi*v)),4,4,.03); m.tube('bottle_clear',smooth([(.13,1.66,0),(.14,1.35,.05),(.05,1.05,.06),(.02,.75,.02)],4),.005,4); return m
def rolstoel():
    m=M('zh_rolstoel')
    for s in(-1,1):
        x=s*.29; ring=lambda r,q,n=22:[(q,.31+r*math.cos(2*pi*i/n),-.10+r*math.sin(2*pi*i/n)) for i in range(n)]
        m.tube('black',ring(.29,x),.017,5,True); m.tube('chrome',ring(.255,x+s*.035),.008,4,True); m.lathe('metal',[(0,-.03),(.03,-.03),(.03,.03),(0,.03)],(x,.31,-.10),8,RZ(pi/2))
        for i in range(8): a=i*pi/4; m.tube('chrome',[(x,.31,-.10),(x,.31+.28*math.cos(a),-.10+.28*math.sin(a))],.0035,3,cap=False)
        X=s*.235; m.tube('zh_metaal',smooth([(X,.13,.40),(X,.44,.30),(X,.48,.20),(X,.48,-.20)],3),.013,6); m.tube('zh_metaal',smooth([(X,.20,-.22),(X,.90,-.24),(X,.97,-.28),(X,.97,-.38)],3),.013,6); m.tube('black',[(X,.97,-.30),(X,.97,-.40)],.018,7)
        m.tube('zh_metaal',smooth([(X,.48,.24),(X,.68,.22),(X,.70,.12),(X,.70,-.23)],3),.011,6); m.box('leather',(X,.715,-.03),(.045,.03,.27),.01); m.tube('zh_metaal',[(X,.44,.24),(X,.12,.24)],.012,5); wiel(m,X,.075,.24,.075); m.box('zh_metaal',(s*.12,.12,.44),(.17,.012,.13),.004,rot=RX(-.25))
    m.sheet('leather',lambda u,v:((u-.5)*.46,.485-.045*math.sin(pi*u),.20-v*.40),6,4,.012); m.sheet('leather',lambda u,v:((u-.5)*.46,.54+v*.38,-.225-.035*v-.05*math.sin(pi*u)),6,4,.012)
    m.tube('zh_metaal',[(-.235,.2,.2),(.235,.44,-.2)],.009,5); m.tube('zh_metaal',[(.235,.2,.2),(-.235,.44,-.2)],.009,5); return m
def brancard():
    m=M('zh_brancard'); m.tube('chrome',smooth([(-.31,.78,-1.0),(-.31,.78,1.0),(.31,.78,1.0),(.31,.78,-1.0),(-.31,.78,-1.0)],2),.016,7); matras(m,'leather',.58,1.94,.83,.09,3,.02); m.sheet('zh_laken',lambda u,v:(-.36+u*.72,.895-.16*max(0,abs(u-.5)*2-.82)*5+.015*math.sin(v*13+u*4),-.2+v*1.05),10,8,.012,80)
    for z in(-.72,.72):
        for s in(-1,1): m.tube(ME,[(s*.27,.77,z),(s*.27,.12,z)],.015,6); wiel(m,s*.27,.075,z,.075)
        m.tube(ME,[(-.27,.25,z),(.27,.25,z)],.012,5)
    for s in(-1,1): m.tube(ME,[(s*.27,.25,-.72),(s*.27,.25,.72)],.012,5)
    m.box(ME,(0,.27,0),(.50,.015,1.35),.003); return m
def oklamp():   # hangt aan het plafond: y=0 is het plafond
    m=M('zh_oklamp'); m.lathe(ME,[(0,0),(.11,0),(.11,-.05),(.04,-.09),(0,-.09)],n=16); m.tube(ME,[(0,-.05,0),(0,-.45,0)],.03,9); m.tube(ME,smooth([(0,-.45,0),(.35,-.5,0),(.62,-.62,.1),(.62,-.80,.1)],3),.024,8)
    k=RX(.35); c=(.62,-.95,.1); m.lathe(ME,[(0,.16),(.14,.15),(.36,.07),(.42,-.01),(.41,-.04),(.38,-.03),(0,.0)],c,26,k)
    for i in range(7):
        a=i*pi/3; q=k@V((0 if i==6 else .24*math.cos(a),-.012,0 if i==6 else .24*math.sin(a))); m.lathe('lamp_off' if i!=2 else 'black',[(0,-.022),(.07,-.016),(.085,.01),(0,.01)],tuple(V(c)+q),12,k)
    return m
def oktafel():
    m=M('zh_oktafel'); m.box(ME,(0,.05,0),(.52,.10,.95),.03); m.lathe(ME,[(0,.1),(.16,.1),(.13,.2),(.12,.62),(.2,.70),(0,.70)],n=16); m.box('metal',(0,.74,0),(.50,.05,1.9),.01)
    for z,l in((-.72,.42),(-.12,.72),(.62,.70)): m.box('leather',(0,.80,z),(.52,.075,l),.025,3)
    for s in(-1,1): m.box('leather',(s*.50,.80,-.25),(.42,.05,.13),.018,2,rot=RY(s*.25)); m.box('chrome',(s*.27,.74,.1),(.02,.035,1.2),.004,1)
    return m
def kinderbed():
    m=M('zh_kinderbed'); w,l=.62,1.2
    for x in(-w/2,w/2):
        for z in(-l/2,l/2): m.tube(ME,[(x,.05,z),(x,1.12,z)],.017,7); wiel(m,x,.04,z,.04)
        zak=.30 if x>0 else 0   # een kant naar beneden
        for y in(.50,1.08): m.tube(ME,[(x,y-zak,-l/2),(x,y-zak,l/2)],.011,6)
        for i in range(1,11): m.tube(ME,[(x,.50-zak,-l/2+l*i/11),(x,1.08-zak,-l/2+l*i/11)],.006,4,cap=False)
    for z in(-l/2,l/2):
        for y in(.45,1.10): m.tube(ME,[(-w/2,y,z),(w/2,y,z)],.012,6)
        for i in range(1,6): m.tube(ME,[(-w/2+w*i/6,.45,z),(-w/2+w*i/6,1.10,z)],.006,4,cap=False)
    m.box(ME,(0,.44,0),(w,.02,l),0); matras(m,'zh_matras',w-.05,l-.05,.50,.10,7,.03); matras(m,'zh_laken',.4,.5,.58,.07,9,.02,RY(.5),(0,0,.2)); return m
def gordijn(naam,breed,seed):   # hangt aan een rail op 2,2 m, langs x
    r=R(seed); m=M(naam); f=[r.uniform(0,6) for _ in range(3)]; n=int(breed*13)
    m.sheet('zh_gordijn',lambda u,v:(-breed/2+u*breed+.03*math.sin(v*3+f[0]),2.17-v*(1.82+.10*math.sin(u*7+f[1])+.05*math.sin(u*17)),(.05+.035*v)*math.sin(u*breed*15+f[2])+.03*math.sin(v*4+u*3)),n,5,.008,80)
    for i in range(int(breed*4)+1): m.tube('chrome',[(-breed/2+i/4,2.20,0),(-breed/2+i/4,2.15,0)],.005,4,cap=False)
    return m
def steen(m,mat,c,s,r,plat=.6):
    bm=bmesh.new(); bmesh.ops.create_icosphere(bm,subdivisions=1,radius=1); q=[r.uniform(.72,1.15) for _ in bm.verts]
    for v,k in zip(bm.verts,q): v.co=V((v.co.x*s*k,v.co.y*s*k*plat,v.co.z*s*k))
    bm.transform((RY(r.uniform(0,6))@RX(r.uniform(-.4,.4))).to_4x4()); bm.transform(Matrix.Translation(c)); m.add(mat,bm,25)
def puin(naam,seed,straal,hoog,balken):
    r=R(seed); m=M(naam); n=18; f=[r.uniform(0,6) for _ in range(4)]; bm=bmesh.new(); g=[]
    H=lambda x,z:max(-.02,hoog*(max(0,1-math.hypot(x,z)/straal)**.85)*(1+.25*math.sin(x*4+f[0])+.2*math.sin(z*5+f[1]))-.02)
    for i in range(6):
        k=i/5; g.append([bm.verts.new((straal*k*math.cos(2*pi*j/n)*(1+.13*math.sin(j*1.7+f[2])),H(straal*k*math.cos(2*pi*j/n),straal*k*math.sin(2*pi*j/n)) if i<5 else -.02,straal*k*math.sin(2*pi*j/n)*(1+.13*math.sin(j*1.7+f[2])))) for j in range(n)] if i else [bm.verts.new((0,H(0,0),0))])
    for i in range(5):
        for j in range(n): q=[g[i][j%len(g[i])],g[i][(j+1)%len(g[i])],g[i+1][(j+1)%n],g[i+1][j]]; bm.faces.new(list(dict.fromkeys(q)))
    bmesh.ops.reverse_faces(bm,faces=[a for a in bm.faces if a.calc_center_median() and (a.normal_update() or a.normal.y<0)]); m.add('zh_puin',bm,-1 if False else 50)
    for i in range(int(20*straal)):
        a=r.uniform(0,2*pi); d=straal*r.uniform(.1,1.15); x,z=d*math.cos(a),d*math.sin(a); y=H(x,z)
        if r.random()<.5: m.box('brick' if r.random()<.65 else 'zh_puin',(x,y+.03,z),(.21,.07,.10) if r.random()<.6 else (.12,.07,.1),.008,1,rot=RY(r.uniform(0,3))@RX(r.uniform(-.5,.5)))
        else: steen(m,'zh_puin',(x,y+.02,z),r.uniform(.05,.15),r)
    for i in range(balken): a=r.uniform(0,pi); m.box('zh_plank' if i%2 else 'zh_beton',(r.uniform(-.25,.25),hoog*.62+i*.05,r.uniform(-.25,.25)),(straal*1.5,.05 if i%2 else .09,.12 if i%2 else .30),.01,1,rot=RY(a)@RZ(r.uniform(.15,.38)))
    return m
def tl(naam,los):   # TL-bak, y=0 is het plafond; los = aan een kant naar beneden
    m=M(naam); k=RZ(los); o=V((-.62,-.02,0)); T=lambda p:tuple(o+k@(V(p)-o)); m.box(ME,T((0,-.045,0)),(1.24,.07,.20),.01,1,rot=k)
    for z in(-.05,.05): m.lathe('lamp_off' if los or z>0 else 'plastic_white',[(0,-.58),(.014,-.58),(.014,.58),(0,.58)],T((0,-.10,z)),8,k@RZ(pi/2))
    if los: m.tube('black',smooth([(.5,0,0),(.52,-.25,.05),T((.55,-.02,0))],4),.006,4)
    return m
def wachtstoelen():
    m=M('zh_wachtstoelen'); m.box('metal',(0,.36,0),(2.2,.05,.05),.005)
    for x in(-.85,.85): m.box('metal',(x,.18,0),(.05,.36,.05),.004); m.box('metal',(x,.02,0),(.05,.03,.5),.008)
    for i in range(4):
        X=-.81+i*.54
        if i==2: continue   # deze is eruit gesloopt
        m.sheet('zh_kuip',lambda u,v:(X+(u-.5)*.46*(1-.12*max(0,v-.8)),.42+.03*(abs(u-.5)*2)**2+(0 if v<.5 else .02+(v-.5)*.82),.22-v*.8 if v<.5 else -.18-(v-.5)*.22),6,10,.014)
    return m
def ketel():
    m=M('zh_ketel'); m.lathe('zh_roest',[(0,-1.45),(.55,-1.45),(.74,-1.36),(.80,-1.2),(.80,-.62),(.815,-.6),(.815,-.54),(.80,-.52),(.80,.52),(.815,.54),(.815,.6),(.80,.62),(.80,1.2),(.74,1.36),(.55,1.45),(0,1.45)],(0,1.05,0),26,RXh)
    for z in(-.9,.9): m.box('zh_beton',(0,.16,z),(1.3,.32,.35),.02)
    m.lathe('zh_metaal',[(0,0),(.42,0),(.42,.05),(.36,.08),(0,.10)],(0,.98,1.42),20,RXh); m.lathe('black',[(0,0),(.07,0),(.07,.02),(0,.03)],(0,1.0,1.52),12,RXh)
    for a in range(8): m.lathe('metal',[(0,0),(.022,0),(.018,.02),(0,.02)],(.39*math.cos(a*pi/4),.98+.39*math.sin(a*pi/4),1.47),6,RXh)
    for x in(-.35,.35): m.lathe('plastic_white',[(0,0),(.09,0),(.09,.03),(0,.03)],(x,1.55,1.40),14,RXh); m.lathe('chrome',[(.085,.0),(.1,.0),(.1,.04),(.085,.04)],(x,1.55,1.40),14,RXh)
    m.tube('zh_roest',smooth([(0,1.75,-.6),(0,2.3,-.6),(0,3.1,-.6)],3),.16,12); m.tube('zh_roest',smooth([(.3,1.72,.5),(.3,2.35,.5),(.45,2.6,.5),(1.2,2.6,.5)],3),.06,9); m.lathe('red',[(.10,-.012),(.12,0),(.10,.012),(.085,0),(.10,-.012)],(.3,2.05,.62),12,RXh); m.tube('metal',[(.3,2.05,.5),(.3,2.05,.62)],.014,5); return m
def sectietafel():
    m=M('zh_sectietafel'); m.box('zh_beton',(0,.38,0),(.55,.76,1.3),.04)
    m.sheet('ceramic',lambda u,v:((u-.5)*.80,.80+.07*max(0,abs(u-.5)*2-.75)*4+.07*max(0,abs(v-.5)*2-.9)*10-.02*(1-abs(u-.5)*2),(v-.5)*2.1),10,14,.05,50); m.tube('chrome',smooth([(0,.80,-.98),(0,1.18,-.98),(0,1.24,-.90),(0,1.16,-.82)],3),.014,7); m.lathe('black',[(0,0),(.035,0),(.035,.006),(0,.006)],(0,.812,.6),10); return m
def kerkbank():
    m=M('zh_kerkbank')
    for x in(-1.15,0,1.15): m.box('wood_dark',(x,.44,-.12),(.045,.88,.10),.006); m.box('wood_dark',(x,.21,.05),(.045,.42,.42),.01)
    m.box('wood_dark',(0,.44,.06),(2.4,.035,.42),.01); m.box('wood_dark',(0,.72,-.17),(2.4,.34,.028),.008,rot=RX(-.12)); m.box('wood_dark',(0,.90,-.19),(2.4,.035,.09),.01); m.box('wood_dark',(0,.18,-.28),(2.3,.03,.16),.008); return m
def archiefkast():
    m=M('zh_archiefkast'); m.box(ME,(0,.66,0),(.46,1.32,.60),.008)
    for i in range(4):
        o=.34 if i==1 else 0; y=.17+i*.32
        if o: m.box(ME,(0,y,.30+o/2),(.40,.24,o),.004); m.box('paper',(0,y+.125,.29+o/2),(.34,.02,o-.05),0)
        m.box(ME,(0,y,.305+o),(.43,.29,.018),.005); m.box('chrome',(0,y+.03,.322+o),(.12,.02,.018),.004); m.box('paper',(0,y+.085,.317+o),(.09,.04,.004),0)
    return m
def rontgen():
    m=M('zh_rontgen'); m.box(ME,(0,.40,0),(.70,.62,1.5),.03); m.box('plastic',(0,.74,0),(.78,.05,2.15),.015); m.box(ME,(-.68,1.12,-.3),(.18,2.2,.22),.02); m.box(ME,(-.68,.03,0),(.30,.06,2.0),.01); m.box(ME,(-.32,1.72,-.3),(.72,.13,.13),.02); m.lathe(ME,[(0,-.3),(.12,-.3),(.15,-.26),(.15,.26),(.12,.3),(0,.3)],(.02,1.72,-.3),16,RXh); m.lathe('black',[(.09,0),(.16,-.24),(.145,-.24),(0,-.02)],(.02,1.60,-.3),14); m.tube('black',smooth([(-.68,2.2,-.3),(-.5,2.45,-.1),(-.1,2.3,-.1),(.02,1.9,-.3)],5),.022,6); return m
def lade():   # open lade van de lijkenkoeling met laken, lade loopt naar +z
    m=M('zh_lade'); m.box('metal',(0,0,.85),(.60,.04,1.9),.01); matras(m,'zh_laken',.50,1.75,.09,.14,12,-.05,None,(0,0,.85))
    for s in(-1,1): m.box('chrome',(s*.31,-.02,.85),(.02,.05,1.9),.004,1)
    return m
def klimop(naam,seed,w,h):   # tegen een muur (z=0), hangt en klimt
    r=R(seed); m=M(naam); cs=[]
    for i in range(7):
        x=r.uniform(-w/2,w/2)*.8; p=[(x,0,.03)]; y=0
        while y<h*r.uniform(.7,1): y+=.35; x+=r.uniform(-.2,.2); p.append((x,y,.03))
        m.tube('bark',p,[.022*(1-.8*k/len(p)) for k in range(len(p))],4,cap=False)
        for q in p:
            for _ in range(3): cs.append((q[0]+r.gauss(0,.24),q[1]+r.gauss(0,.18),r.uniform(.05,.16)))
    m.cards('leafcard',leafcards(cs,.62,r,(3,9,.35),(0,h/2,-.6),Q,.28)); return m
def gat(naam,i,w,h):
    U,Vv=(i%2)/2,1-(i//2+1)/2; m=M(naam); m.cards('zh_gat',[(pp((-w/2,-h/2,.006),(w/2,-h/2,.006),(w/2,h/2,.006),(-w/2,h/2,.006)),[(U,Vv),(U+.5,Vv),(U+.5,Vv+.5),(U,Vv+.5)],[V((0,0,1))]*4)]); return m
def papieren(naam,seed,n,spreid):
    r=R(seed); m=M(naam); o=[]
    for i in range(n):
        c=V((r.gauss(0,spreid),.018+i*.0012,r.gauss(0,spreid))); k=RY(r.uniform(0,6.3)); j=r.randrange(4); U,Vv=(j%2)/2,(j//2)/2; q=r.uniform(-.0,.03); o.append(([c+k@V(p) for p in((-.145,0,.145),(.145,0,.145),(.145,q,-.145),(-.145,q*.3,-.145))],[(U,Vv),(U+.5,Vv),(U+.5,Vv+.5),(U,Vv+.5)],[V((0,1,0))]*4))
    m.cards('zh_papier',o); return m
def platen(naam,seed):   # gevallen plafondplaten
    r=R(seed); m=M(naam)
    for i in range(6): m.box('zh_plafond',(r.gauss(0,.45),.022+i*.017,r.gauss(0,.45)),(r.choice([.6,.6,.33]),.018,r.choice([.6,.42])),.004,1,rot=RY(r.uniform(0,3))@RZ(r.uniform(-.06,.06)))
    for i in range(12): steen(m,'zh_puin',(r.gauss(0,.6),.02,r.gauss(0,.6)),r.uniform(.02,.06),r)
    return m
for a in((bed,'zh_bed_a','a'),(bed,'zh_bed_b','b'),(bed,'zh_bed_kaal','kaal'),(gordijn,'zh_gordijn_a',1.7,1),(gordijn,'zh_gordijn_b',.9,2),(puin,'zh_puin_a',3,1.15,.75,3),(puin,'zh_puin_b',5,.8,.38,1),(puin,'zh_puin_c',8,1.9,1.35,5),(tl,'zh_tl',0),(tl,'zh_tl_los',-.55),(klimop,'zh_klimop_a',3,2.4,3.4),(klimop,'zh_klimop_b',7,1.6,2.4),(papieren,'zh_papier_a',2,9,.38),(papieren,'zh_papier_b',6,5,.25),(platen,'zh_platen',4)): a[0](*a[1:]).save()
def scherven():   # restjes glas in een raamvak van 1 x 1 m (midden = 0), aan twee kanten zichtbaar
    r=R(14); m=M('zh_scherven'); o=[]
    for i in range(15):
        a=r.uniform(0,2*pi); k=max(abs(math.cos(a)),abs(math.sin(a))); b=V((math.cos(a)/k*.5,math.sin(a)/k*.5,0)); t=V((0,1,0)) if abs(abs(b.x)-.5)<1e-6 else V((1,0,0)); w=r.uniform(.05,.14); p=[b-t*w,b+t*w,b*(1-r.uniform(.2,.75))+t*r.uniform(-.1,.1)]
        for q in p: q.x=max(-.5,min(.5,q.x)); q.y=max(-.5,min(.5,q.y))
        for n,z in((p,1),(p[::-1],-1)): o.append((n+[n[2]],[(0,0),(1,0),(1,1),(1,1)],[V((0,0,z))]*4))
    m.cards('zh_ruit',o); return m
scherven().save()
for i,(w,h) in enumerate(((1.1,1.1),(1.5,1.2),(1.0,1.3),(1.7,1.1))): gat('zh_gat%d'%i,i,w,h).save()
for f in(nachtkast,infuus,rolstoel,brancard,oklamp,oktafel,kinderbed,wachtstoelen,ketel,sectietafel,kerkbank,archiefkast,rontgen,lade): f().save()
