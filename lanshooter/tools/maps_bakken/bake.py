# bake.py <map.bin> <uitvoer-prefix> x <resolutie> <stralen per pixel> <stralen per hoekpunt>
# Lichtkaart (muren, vloeren) en licht per hoekpunt (rest) met Blender Cycles, voor Godot. LAMP = sterkte van de binnenlampen.
import time; T0=time.time()
exec(open(__import__('os').path.dirname(__import__('os').path.abspath(__file__))+'/scene_laden.py').read())
RES=int(sys.argv[4]); SPP=int(sys.argv[5]); VSPP=int(sys.argv[6])
CUT={'leafcard','grasscard','plantcard'}; GL={'glass'}
L=[];Vx=[];G=[]
for ob in list(sc.collection.objects):
    if ob.type!='MESH': continue
    m=ob.data.materials[0].name
    (G if m in GL else L if ob['tier']==0 and m not in CUT and m not in('bark','lamp') else Vx).append(ob)
# ---- tier 0: vlakken -> rechthoeken in de atlas. Tegen elkaar liggende (onzichtbare) vlakken weg.
import collections
quads=[]; 
for ob in L:
    me=ob.data; n=len(me.vertices); co=np.empty(n*3,'f4'); me.vertices.foreach_get('co',co); co=co.reshape(-1,3); F=np.array([p.vertices[:] for p in me.polygons]); par=list(range(n))
    def fd(a):
        while par[a]!=a: par[a]=par[par[a]]; a=par[a]
        return a
    for a,b,c in F: par[fd(a)]=fd(b); par[fd(b)]=fd(c)
    g=collections.defaultdict(list)
    for i,f in enumerate(F): g[fd(f[0])].append(i)
    for fs in g.values():
        vs=np.unique(F[fs]); p=co[vs]; t=F[fs[0]]; nn=np.cross(co[t[1]]-co[t[0]],co[t[2]]-co[t[0]]); nn/=np.linalg.norm(nn)+1e-12
        quads.append((ob,fs,vs,p,nn))
def key(p,nn): k=int(abs(nn).argmax()); return (k,tuple(np.round(np.r_[p.min(0),p.max(0)],2)))
S=collections.defaultdict(set)
for o,fs,vs,p,nn in quads: S[key(p,nn)].add(int(np.sign(nn[abs(nn).argmax()])))
dead=collections.defaultdict(list); keep=[]
for q in quads:
    if len(S[key(q[3],q[4])])==2 and len(q[1])==2: dead[q[0].name]+=q[1]
    else: keep.append(q)
print('vlakken',len(quads),'weg',len(quads)-len(keep))
inside=(lambda p:abs(p[0])<30.9 and abs(p[1])<30.9) if 'arena' in binf else lambda p:(-25.75<p[0]<25.75 and -10.35<p[1]<10.35 and p[2]<3.05)
R=[]
for q in keep:
    p,nn=q[3],q[4]; k=int(abs(nn).argmax())
    if abs(nn[k])>.99: ax=[i for i in range(3) if i!=k]; u=np.eye(3)[ax[0]]; v=np.eye(3)[ax[1]]
    else: u=np.cross([0,0,1],nn); u/=np.linalg.norm(u); v=np.cross(nn,u)
    a,b=p@u,p@v; R.append([a.max()-a.min(),b.max()-b.min(),a-a.min(),b-b.min(),inside(p.mean(0))])
def pack(d):
    it=[]
    for i,(w,h,_,_,ins) in enumerate(R):
        s=d if ins else d*.42; W_,H_=max(2,min(RES-4,math.ceil(w*s)+1)),max(2,min(RES-4,math.ceil(h*s)+1))
        if max(w,h)>120: W_=H_=8   # grasland tot de horizon: grove lichtkaart is genoeg
        it.append((i,W_,H_))
    it.sort(key=lambda t:(-min(t[1:]),-max(t[1:]))); x=y=sh=1; pos={}
    for i,w,h in it:
        rot=h>w; w,h=(h,w) if rot else (w,h)
        if x+w+2>RES: x=1; y+=sh+2; sh=0
        if y+h+2>RES: return None
        pos[i]=(x,y,w,h,rot); x+=w+2; sh=max(sh,h)
    return pos
lo,hi=2.,60.
for _ in range(14):
    m=(lo+hi)/2; r=pack(m)
    if r: lo,best=m,r
    else: hi=m
print('dichtheid',round(lo,1),'texels/m',time.time()-T0)
uvs={ob.name:np.zeros((len(ob.data.vertices),2),'f4') for ob in L}
for i,(q,r) in enumerate(zip(keep,R)):
    x,y,w,h,rot=best[i]; a=r[2]/max(r[0],1e-6); b=r[3]/max(r[1],1e-6); a,b=(b,a) if rot else (a,b)
    uvs[q[0].name][q[2]]=np.c_[(x+.5+a*(w-1))/RES,(y+.5+b*(h-1))/RES]
im=bpy.data.images.new('lm',RES,RES,float_buffer=True); im.colorspace_settings.name='Non-Color'
for ob in L:
    me=ob.data; u=me.uv_layers.new(name='LM'); fl=np.empty(len(me.loops),'i4'); me.loops.foreach_get('vertex_index',fl); u.data.foreach_set('uv',uvs[ob.name][fl].ravel()); me.uv_layers.active=u
    if dead[ob.name]:
        bm=__import__('bmesh').new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); __import__('bmesh').ops.delete(bm,geom=[bm.faces[i] for i in dead[ob.name]],context='FACES'); bm.to_mesh(me); bm.free()
    nt=me.materials[0].node_tree; 
    if 'bk' not in nt.nodes: t=nt.nodes.new('ShaderNodeTexImage'); t.name='bk'; t.image=im
    nt.nodes.active=nt.nodes['bk']
    for t in nt.nodes:   # gewone texturen blijven de eerste uv gebruiken
        if t.type=='TEX_IMAGE' and t.name!='bk' and not t.inputs[0].is_linked:
            uvn=nt.nodes.get('uv0') or nt.nodes.new('ShaderNodeUVMap'); uvn.name='uv0'; uvn.uv_map=me.uv_layers[0].name; nt.links.new(uvn.outputs[0],t.inputs[0])
for o in G: o.hide_render=True
sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.max_bounces=5; sc.cycles.diffuse_bounces=4; sc.cycles.transparent_max_bounces=8; sc.cycles.sample_clamp_indirect=2; sc.cycles.use_adaptive_sampling=False
sc.render.bake.use_pass_direct=True; sc.render.bake.use_pass_indirect=True; sc.render.bake.use_pass_color=False; sc.render.bake.margin=2
if bpy.data.worlds: sc.world.light_settings.distance=1
def sel(obs):
    for o in bpy.context.view_layer.objects: o.select_set(False)
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0]
def join(obs):
    for o in obs: a=o.data.attributes.new('tier','INT','FACE'); a.data.foreach_set('value',np.full(len(o.data.polygons),o['tier'],'i4'))
    sel(obs); bpy.ops.object.join(); return bpy.context.view_layer.objects.active
A=join(L); B=join(Vx)
WAT=os.environ.get('WAT','ab')
if 'b' in WAT:
    # Licht per hoekpunt: een piepklein driehoekje per punt (iets naar het midden van het vlak en los van het oppervlak),
    # gebakken naar 1 pixel. Zo worden punten in hoeken en naden niet zwart. De driehoekjes zelf zijn onzichtbaar voor stralen.
    me=B.data; n=len(me.polygons); ix=np.empty(n*3,'i4'); me.loops.foreach_get('vertex_index',ix); co=np.empty(len(me.vertices)*3,'f4'); me.vertices.foreach_get('co',co); co=co.reshape(-1,3); nr=np.empty(n*9,'f4'); me.corner_normals.foreach_get('vector',nr); nr=nr.reshape(-1,3); mi=np.empty(n,'i4'); me.polygons.foreach_get('material_index',mi)
    cm=np.array([defs.get(m.name,{}).get('cut',False) for m in me.materials])[mi].repeat(3)
    T_=co[ix].reshape(-1,3,3); c=T_.mean(1).repeat(3,0); e=c-co[ix]; ln=np.linalg.norm(e,axis=1,keepdims=True)+1e-9; p=co[ix]+e*np.minimum(.25,.03/ln)+nr*np.where(cm[:,None],.03,.012)
    _,first,inv=np.unique(np.round(np.c_[p/.03,nr*3]).astype('i4'),axis=0,return_index=True,return_inverse=True); inv=inv.ravel(); P=p[first]; N=nr[first]; K=len(P); S=int(math.ceil(math.sqrt(K))); print('punten',K,S)
    u=np.cross(N,np.where(abs(N[:,2:])<.9,[[0,0,1]],[[1,0,0]])); u/=np.linalg.norm(u,axis=1,keepdims=True)+1e-9; w=np.cross(N,u); s=.004
    vv=np.stack([P-u*s-w*s,P+u*s-w*s,P+w*s],1).reshape(-1,3); pm=bpy.data.meshes.new('punten'); pm.from_pydata(vv,[],np.arange(K*3).reshape(-1,3).tolist()); px_=np.arange(K)%S; py_=np.arange(K)//S
    uv=np.stack([np.c_[px_+.05,py_+.05],np.c_[px_+.95,py_+.05],np.c_[px_+.5,py_+.95]],1).reshape(-1,2)/S; pm.uv_layers.new().data.foreach_set('uv',uv.astype('f4').ravel())
    wm=bpy.data.materials.new('wit'); wm.use_nodes=True; vi=bpy.data.images.new('vb',S,S,float_buffer=True); vi.colorspace_settings.name='Non-Color'; t=wm.node_tree.nodes.new('ShaderNodeTexImage'); t.image=vi; wm.node_tree.nodes.active=t; pm.materials.append(wm)
    po=bpy.data.objects.new('punten',pm); sc.collection.objects.link(po)
    for k in ('camera','diffuse','glossy','transmission','volume_scatter','shadow'): setattr(po,'visible_'+k,False)
    sc.cycles.samples=VSPP; sc.render.bake.margin=0; sel([po]); bpy.ops.object.bake(type='DIFFUSE'); a_=np.empty(S*S*4,'f4'); vi.pixels.foreach_get(a_); GI=a_.reshape(-1,4)[:K,:3][inv]; po.hide_render=True; print('hoekpunten',time.time()-T0,'nul',(GI.sum(1)<1e-4).mean(),flush=True)
if 'a' in WAT: sc.cycles.samples=SPP; sc.render.bake.margin=2; sel([A]); bpy.ops.object.bake(type='DIFFUSE'); print('lightmap',time.time()-T0,flush=True)
if 'a' in WAT: px=np.empty(RES*RES*4,'f4'); im.pixels.foreach_get(px); np.save(out+'_lm.npy',px.reshape(RES,RES,4)[...,:3])
def dump(ob,lmuv):
    me=ob.data; n=len(me.polygons); ix=np.empty(n*3,'i4'); me.polygons.foreach_get('vertices',ix) if False else me.loops.foreach_get('vertex_index',ix); co=np.empty(len(me.vertices)*3,'f4'); me.vertices.foreach_get('co',co); nr=np.empty(n*9,'f4'); me.corner_normals.foreach_get('vector',nr); mi=np.empty(n,'i4'); me.polygons.foreach_get('material_index',mi)
    d=dict(ix=ix,co=co.reshape(-1,3),nr=nr.reshape(-1,3),mi=mi,mats=np.array([m.name for m in me.materials]))
    u=np.empty(n*6,'f4'); me.uv_layers[0].data.foreach_get('uv',u); d['uv']=u.reshape(-1,2)
    tt=np.empty(n,'i4'); me.attributes['tier'].data.foreach_get('value',tt); d['tier']=tt
    if lmuv: u=np.empty(n*6,'f4'); me.uv_layers['LM'].data.foreach_get('uv',u); d['uv2']=u.reshape(-1,2)
    return d
np.savez(out+'_a.npz',**dump(A,1)); np.savez(out+'_b.npz',**dump(B,0),**({'gi':GI} if 'b' in WAT else {}))
for o in G: o.hide_render=False
if G: np.savez(out+'_g.npz',**dump(join(G),0))
__import__('json').dump(defs,open(out+'_mats.json','w'))
# weerspiegeling: panorama binnen en buiten
cam=bpy.data.cameras.new('c'); cam.type='PANO'; cam.panorama_type='EQUIRECTANGULAR'; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co; sc.render.resolution_x=512; sc.render.resolution_y=256; sc.cycles.samples=48; sc.cycles.use_denoising=True; sc.render.image_settings.file_format='HDR'
for nm,p in ((('buiten',(0,0,1.7)),) if 'arena' in binf else (('binnen',(-8,0.2,1.5)),('bar',(16,-4.5,1.7)),('buiten',(0,-15.5,1.7)))):
    co.location=p; co.rotation_euler=(math.pi/2,0,0); sc.render.filepath=f'{out}_{nm}.hdr'; bpy.ops.render.render(write_still=True)
print('klaar',time.time()-T0)
