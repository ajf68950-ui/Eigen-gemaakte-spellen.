# Bouwt de geëxporteerde map na in Blender (bpy): vormen, materialen uit MatLib.cs, lucht, zon en lampen.
import bpy,struct,re,sys,os,math,numpy as np
from mathutils import Vector
binf,out=sys.argv[1],sys.argv[2]; shots=sys.argv[3].split(','); W=int(sys.argv[4]) if len(sys.argv)>4 else 960
SPP=int(sys.argv[5]) if len(sys.argv)>5 else 40
HIER=os.path.dirname(os.path.abspath(__file__)); ff=os.environ.get('FF',HIER+'/../../../lanshooter-unity/Assets/FrontlineForge'); tex=ff+'/Resources/FFTextures/'
def fx(p):
    return p if os.path.exists(p) else p[:-3]+'jpg'
src=open(ff+'/Scripts/Maps/MatLib.cs').read()
defs={}
for m in re.finditer(r'\["(\w+)"\] = new Def\("(\w*)", ([\d.]+)f?, C\(([^)]*)\)(?: \* [\d.]+f)?, ([\d.]+)f?, ([\d.]+)f?(?:, ([\d.]+)f?)?\)(.*)',src):
    c=[float(x.strip(' f')) for x in m[4].split(',')]
    e=re.search(r'Emission = C\(([^)]*)\)(?: \* ([\d.]+))?',m[8])
    defs[m[1]]=dict(tex=m[2],col=c,rough=float(m[5]),nrm=float(m[6]),metal=float(m[7] or 0),glass='Glass = true' in m[8],cut='Cutout = true' in m[8],
      em=([float(x.strip(' f')) for x in e[1].split(',')],float(e[2] or 1)) if e else None)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene; imgs={}
def img(p,nc=False):
    if p not in imgs:
        i=bpy.data.images.load(p); i.colorspace_settings.name='Non-Color' if nc else 'sRGB'; imgs[p]=i
    return imgs[p]
def lin(c): return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
mats={}
def mat(n):
    if n in mats: return mats[n]
    d=defs.get(n,dict(tex='',col=[1,0,1],rough=.5,nrm=0,metal=0,glass=False,cut=False,em=None))
    m=bpy.data.materials.new(n); m.use_nodes=True; nt=m.node_tree; b=nt.nodes['Principled BSDF']; L=nt.links
    col=[lin(max(0,x)) for x in d['col'][:3]]+[1]
    b.inputs['Roughness'].default_value=d['rough']; b.inputs['Metallic'].default_value=d['metal']
    b.inputs['Base Color'].default_value=col
    if d['tex'] and os.path.exists(fx(tex+d['tex']+'.png')):
        t=nt.nodes.new('ShaderNodeTexImage'); t.image=img(fx(tex+d['tex']+'.png'))
        mx=nt.nodes.new('ShaderNodeVectorMath'); mx.operation='MULTIPLY'; mx.inputs[1].default_value=col[:3]
        L.new(t.outputs['Color'],mx.inputs[0]); L.new(mx.outputs[0],b.inputs['Base Color'])
        if d['cut']: 
            g=nt.nodes.new('ShaderNodeMath'); g.operation='GREATER_THAN'; g.inputs[1].default_value=.4
            L.new(t.outputs['Alpha'],g.inputs[0]); L.new(g.outputs[0],b.inputs['Alpha'])
        np_=fx(tex+d['tex']+'_n.png')
        if d['nrm']>0 and os.path.exists(np_):
            t2=nt.nodes.new('ShaderNodeTexImage'); t2.image=img(np_,True); nm=nt.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value=d['nrm']
            L.new(t2.outputs['Color'],nm.inputs['Color']); L.new(nm.outputs[0],b.inputs['Normal'])
        mp=tex+d['tex']+'_m.png'
        if os.path.exists(mp):
            t3=nt.nodes.new('ShaderNodeTexImage'); t3.image=img(mp,True)
            iv=nt.nodes.new('ShaderNodeMath'); iv.operation='MULTIPLY_ADD'; iv.inputs[1].default_value=-min(1,1.25-.5*d['rough']); iv.inputs[2].default_value=1
            L.new(t3.outputs['Alpha'],iv.inputs[0]); L.new(iv.outputs[0],b.inputs['Roughness'])
    if d['glass']: b.inputs['Alpha'].default_value=d['col'][3]
    if d['em']: b.inputs['Emission Color'].default_value=[*map(lin,d['em'][0]),1]; b.inputs['Emission Strength'].default_value=d['em'][1]*(2.5 if n=='lamp' else 1)
    mats[n]=m; return m
f=open(binf,'rb').read(); o=4; n=struct.unpack_from('i',f)[0]
for _ in range(n):
    l=struct.unpack_from('i',f,o)[0]; nm=f[o+4:o+4+l].decode(); o+=4+l
    c,tc=struct.unpack_from("2i",f,o); o+=8
    v=np.frombuffer(f,'f4',c*3,o).reshape(-1,3)[:,[0,2,1]]; o+=c*12
    nn=np.frombuffer(f,'f4',c*3,o).reshape(-1,3)[:,[0,2,1]]; o+=c*12
    u=np.frombuffer(f,'f4',c*2,o); o+=c*8; ix=np.frombuffer(f,"i4",tc,o).reshape(-1,3)[:,::-1]; o+=tc*4
    ix=ix[(ix[:,0]!=ix[:,1])&(ix[:,1]!=ix[:,2])&(ix[:,0]!=ix[:,2])]   # platgevallen driehoekjes laten Blender vastlopen
    tag=nm; nm=nm.rsplit('_t',1)[0]
    me=bpy.data.meshes.new(nm); me.from_pydata(v,[],ix.tolist()); uv=me.uv_layers.new(); flat=ix.ravel()
    uv.data.foreach_set('uv',u.reshape(-1,2)[flat].ravel()); me.normals_split_custom_set(nn[flat].tolist()); me.materials.append(mat(nm))
    ob_=bpy.data.objects.new(tag,me); sc.collection.objects.link(ob_); ob_['tier']=int(tag[-1])
META=__import__('json').load(open(binf+'.json')) if os.path.exists(binf+'.json') else {}
EIGEN=META.get('id') not in (None,'arena','dagbesteding')   # nieuwere maps: lampen, zon en lucht komen uit de mapcode zelf
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; bg=w.node_tree.nodes['Background']; bg.inputs[0].default_value=(.55,.7,1,1); bg.inputs[1].default_value=1.5
hd=HIER+'/../../maps/common/foto/lucht.hdr'
if EIGEN and os.path.exists(hd[:-4]+'_'+META['id']+'.hdr'): hd=hd[:-4]+'_'+META['id']+'.hdr'
if os.path.exists(hd):
    t=w.node_tree.nodes.new('ShaderNodeTexEnvironment'); t.image=bpy.data.images.load(hd); mp=w.node_tree.nodes.new('ShaderNodeMapping'); tc=w.node_tree.nodes.new('ShaderNodeTexCoord'); mp.inputs['Rotation'].default_value=(0,0,0); w.node_tree.links.new(tc.outputs['Generated'],mp.inputs[0]); w.node_tree.links.new(mp.outputs[0],t.inputs[0]); w.node_tree.links.new(t.outputs[0],bg.inputs[0])
su=bpy.data.lights.new('s','SUN'); su.energy=4*(META['zon']/1.6 if EIGEN else 1); su.color=(1,.9,.75); su.angle=.01; so=bpy.data.objects.new('s',su); sc.collection.objects.link(so)
# Unity Euler(42,-35,0): richting
rx,ry=math.radians(48),math.radians(-35); d=Vector((math.sin(ry)*math.cos(rx),math.cos(ry)*math.cos(rx),-math.sin(rx))); so.rotation_euler=d.to_track_quat('-Z','Y').to_euler()
src=open(ff+'/Scripts/Maps/DagbestedingMap.cs').read() if 'arena' not in binf and not EIGEN else ''
for m in re.finditer(r'^\s+R\(([^)]*)\)',src,re.M):
    a=[x.strip() for x in m[1].split(',')]; ls=[float(x.strip('f')) for x in a[5:]]
    for i in range(0,len(ls),2):
        l=bpy.data.lights.new('l','AREA'); l.energy=float(os.environ.get('LAMP','55')); l.size=.6; l.color=(1,.82,.62); q=bpy.data.objects.new('l',l); q.location=(ls[i]-25.8,10.42-ls[i+1],2.95); sc.collection.objects.link(q)
for q in (META['lampen'] if EIGEN else []):   # [x, hoogte, z] in Unity -> Blender (x, z, hoogte)
    x,y,z=q['pos']; warm=q['kleur'][2]<.6; l=bpy.data.lights.new('l','POINT' if warm else 'AREA'); l.energy=q['sterkte']*float(os.environ.get('LAMP','55'))*(.55 if warm else .6); l.color=[lin(c) for c in q['kleur']]
    if warm: l.shadow_soft_size=.1
    else: l.shape='RECTANGLE'; l.size=.25; l.size_y=1.1; l.spread=math.pi
    o_=bpy.data.objects.new('l',l); o_.location=(x,z,y+(0 if warm else .12)); sc.collection.objects.link(o_)
