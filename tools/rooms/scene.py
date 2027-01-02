# The dressing room behind a team meeting, the press room, the inside of a locker and a chair (plugin/Outlier/MatchRooms.cs), seen with clothes and walls of a given whiteness: export.py says how.
import os,sys,math,random
HERE=os.path.dirname(os.path.abspath(__file__))
room,K1,K2,W,H,SPP,out=sys.argv[1:8]; W,H,SPP=int(W),int(H),int(SPP)
src=open(os.path.join(HERE,'..','tunnel','scene.py')).read(); av=sys.argv
sys.argv=['x','day','0,0',str(W),str(H),str(SPP),out]; exec(src[:src.index('HW,HT,Y0,Y1=')]); random.seed(5)
A,B=(float(K1),)*3,(float(K2),)*3
def setc(m,c): m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(*c,1); return m
CL=setc(mat('a',A,.45,coat=.12),A); CLC=mat('cloth',A,.85,bump=.25,bs=260); CLL=mat('seat',A,.42,bump=.12,bs=220,coat=.05); CL2=mat('b',B,.5,coat=.1); CL2C=mat('b2',B,.85,bump=.2,bs=260)
def wood(n,c,sc=1):
    m=bpy.data.materials.new(n); m.use_nodes=True; N=m.node_tree.nodes; L=m.node_tree.links; b=N['Principled BSDF']; t=N.new('ShaderNodeTexCoord'); g=N.new('ShaderNodeMapping'); g.inputs['Scale'].default_value=(9*sc,9*sc,.7*sc); L.new(t.outputs['Object'],g.inputs[0]); z=N.new('ShaderNodeTexNoise'); z.inputs['Scale'].default_value=2.2; z.inputs['Detail'].default_value=9; z.inputs['Distortion'].default_value=1.4; L.new(g.outputs[0],z.inputs['Vector']); r=N.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position=.32; r.color_ramp.elements[1].position=.7; r.color_ramp.elements[0].color=(*[x*.45 for x in c],1); r.color_ramp.elements[1].color=(*c,1); L.new(z.outputs[0],r.inputs[0]); L.new(r.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=.38; bp=N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.12; bp.inputs['Distance'].default_value=.004; L.new(z.outputs[0],bp.inputs['Height']); L.new(bp.outputs[0],b.inputs['Normal']); return m
OAK=wood('oak',(.27,.155,.075)); WAL=wood('wal',(.10,.052,.028)); CARP=mat('carpet',(.028,.031,.038),.95,bump=.9,bs=420,var=.05); WARM=mat('warm',(1,.80,.56),emit=7); COOL=mat('cool',(.90,.95,1),emit=9); CEIL=mat('ceil',(.10,.105,.115),.9); PLA=mat('plaster',(.10,.108,.125),.85,bump=.15,bs=60); PAP=mat('paper',(.75,.75,.73),.8); GRILL=mat('grill',(.03,.03,.034),.6,bump=.8,bs=700)
def area(loc,to,size,en,col,sy=None,cam=False):
    l=bpy.data.lights.new('a','AREA'); l.energy=en; l.size=size; l.color=col
    if sy: l.shape='RECTANGLE'; l.size_y=sy
    o=bpy.data.objects.new('a',l); C.objects.link(o); o.location=loc; o.rotation_euler=(Vector(to)-Vector(loc)).to_track_quat('-Z','Y').to_euler(); o.visible_camera=False; o.visible_glossy=cam; return o
def empty(loc,rz=0): e=bpy.data.objects.new('e',None); C.objects.link(e); e.location=loc; e.rotation_euler=(0,0,rz); return e
def shirt(par,x,y,z,m,trim,seed,k=1.):
    # a shirt on a hanger, its folds from noise, seen from the back
    from mathutils import noise; out=[(-.10,0),(-.24,-.045),(-.40,-.27),(-.29,-.345),(-.225,-.235),(-.235,-.70),(.235,-.70),(.225,-.235),(.29,-.345),(.40,-.27),(.24,-.045),(.10,0),(.05,-.018),(-.05,-.018)]
    def inside(px,pz):
        c=False; j=len(out)-1
        for i in range(len(out)):
            (xi,zi),(xj,zj)=out[i],out[j]
            if (zi>pz)!=(zj>pz) and px<(xj-xi)*(pz-zi)/(zj-zi)+xi: c=not c
            j=i
        return c
    import bmesh; bm=bmesh.new(); vs=[bm.verts.new((a*k,0,b*k)) for a,b in out]; bm.faces.new(vs); bmesh.ops.triangulate(bm,faces=bm.faces[:])
    for _ in range(5): 
        es=[e for e in bm.edges if e.calc_length()>.028*k]
        if es: bmesh.ops.subdivide_edges(bm,edges=es,cuts=1); bmesh.ops.triangulate(bm,faces=bm.faces[:])
    bmesh.ops.beautify_fill(bm,faces=bm.faces[:],edges=bm.edges[:])
    for v in bm.verts:
        a,b=v.co.x/k,v.co.z/k; f=min(1,-b/.25); d=-.055*max(0,1-(abs(a)/.27)**2)*(.6+.4*f); g=min(1,max(0,-b-.03)/.10); n=(noise.noise(Vector((a*9+seed*7,b*1.7,seed)))*.040*f+noise.noise(Vector((a*22,b*6+a*9,seed*3)))*.014)*g; v.co.y=(d+n)*k; v.co.x*=1-.05*f*abs(noise.noise(Vector((seed,b*3,0))))
    for a_ in range(14):
        q=(a_-6.5)/6.5; cyl((x+q*.098*k,y-.036*k*(1-q*q)-.004,z-.012*k-.030*k*(1-q*q)),(x+(q+.16)*.098*k,y-.036*k*(1-(q+.16)**2)-.004,z-.012*k-.030*k*(1-(q+.16)**2)),.011*k,trim or m,par=par,n=10)
    me=bpy.data.meshes.new('s'); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new('s',me); C.objects.link(o); me.materials.append(m)
    for f in me.polygons: f.use_smooth=True
    s=o.modifiers.new('t','SOLIDIFY'); s.thickness=.006; o.location=(x,y,z); o.parent=par; cyl((x-.17*k,y+.01,z-.03*k),(x,y+.01,z+.035*k),.007,BLK,par=par,n=10); cyl((x+.17*k,y+.01,z-.03*k),(x,y+.01,z+.035*k),.007,BLK,par=par,n=10); cyl((x,y+.01,z+.03*k),(x,y+.01,z+.10*k),.004,MET,par=par,n=8)
    return o
cd=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cd); C.objects.link(co); S.camera=co; cd.sensor_width=36; cd.lens=21; cd.clip_end=100; co.rotation_euler=(math.pi/2,0,0)
U=36/21/2; ASP=H/W
def eye(x,y,z,hor): co.location=(x,y,z); cd.shift_y=-(.5-hor)*ASP      # hor: how far down the picture eye level is, 0 to 1
w=bpy.data.worlds.new('w'); S.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.5,.6,.8,1); w.node_tree.nodes['Background'].inputs[1].default_value=.02
exec(open(os.path.join(HERE,room+'.py')).read())
S.render.engine='CYCLES'; cy=S.cycles; cy.device='CPU'; cy.samples=SPP; cy.use_denoising=True; cy.denoiser='OPENIMAGEDENOISE'; cy.max_bounces=7; cy.sample_clamp_indirect=6; cy.caustics_reflective=cy.caustics_refractive=False; cy.use_adaptive_sampling=True; cy.adaptive_threshold=.02
S.render.resolution_x=W; S.render.resolution_y=H; S.render.image_settings.file_format='OPEN_EXR'; S.render.image_settings.color_depth='16'; S.render.filepath=out; S.view_settings.view_transform='Raw'
bpy.ops.render.render(write_still=True)
im=bpy.data.images.load(out); import numpy as np; p=np.empty(W*H*4,np.float32); im.pixels.foreach_get(p); x=p.reshape(H,W,4)[::-1,:,:3].astype(np.float32)
np.save(out.replace('.exr','.npy'),np.dstack([x,p.reshape(H,W,4)[::-1,:,3]]).astype(np.float16))
