"""Maakt van een Poly Haven-lucht (CC0) onze lucht.hdr: zon op de plek van de spelzon, felle zonneschijf afgetopt
(de zon zelf is een lamp in de map). python3 sky.py <in.hdr> <uit.hdr>"""
import bpy,sys,math,numpy as np
i=bpy.data.images.load(sys.argv[1]); i.colorspace_settings.name='Non-Color'; w,h=i.size; a=np.empty(w*h*4,'f4'); i.pixels.foreach_get(a); a=a.reshape(h,w,4)
l=a[...,:3].sum(2); y,x=np.unravel_index(l.argmax(),l.shape); el=(y+.5)/h*180-90; print('zon op u',x/w,'hoogte',el)
to=.653; a=np.roll(a,round(to*w)-x,1)   # u van de spelzon (richting -35 graden) bij Skybox/Panoramic
a[...,:3]=np.minimum(a[...,:3],np.percentile(a[h//2:,:,:3],97)*1.6); a[:h//2,:,:3]=a[:h//2,:,:3]*.35+np.array([.20,.19,.17])*.65   # onderkant: grondkleur
print('gemiddeld',a[h//2:,:,:3].mean((0,1)))
o=bpy.data.images.new('o',w,h,float_buffer=True); o.colorspace_settings.name='Non-Color'; o.pixels.foreach_set(a.ravel()); o.filepath_raw=sys.argv[2]; o.file_format='HDR'; o.save()
