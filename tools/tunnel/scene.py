import bpy,sys,math,random
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else sys.argv[1:]
mode,clubs,W,H,SPP,out=a[0],a[1],int(a[2]),int(a[3]),int(a[4]),a[5]; night=mode=='night'; club,club2=[float(x) for x in clubs.split(',')]
random.seed(7)
bpy.ops.wm.read_factory_settings(use_empty=True); S=bpy.context.scene; C=S.collection
def mat(n,col,rough=.5,metal=0,emit=0,coat=0,bump=0,bs=40,var=0,trans=0):
    m=bpy.data.materials.new(n); m.use_nodes=True; N=m.node_tree.nodes; L=m.node_tree.links; b=N['Principled BSDF']
    b.inputs['Base Color'].default_value=(*col,1); b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metal
    if coat: b.inputs['Coat Weight'].default_value=coat; b.inputs['Coat Roughness'].default_value=.12
    if emit: b.inputs['Emission Color'].default_value=(*col,1); b.inputs['Emission Strength'].default_value=emit
    if bump or var:
        t=N.new('ShaderNodeTexCoord'); n1=N.new('ShaderNodeTexNoise'); n1.inputs['Scale'].default_value=bs; n1.inputs['Detail'].default_value=6; L.new(t.outputs['Object'],n1.inputs['Vector'])
        if bump: bp=N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=bump; bp.inputs['Distance'].default_value=.01; L.new(n1.outputs[0],bp.inputs['Height']); L.new(bp.outputs[0],b.inputs['Normal'])
        if var:
            r=N.new('ShaderNodeMapRange'); n2=N.new('ShaderNodeTexNoise'); n2.inputs['Scale'].default_value=1.7; n2.inputs['Detail'].default_value=8; L.new(t.outputs['Object'],n2.inputs['Vector']); L.new(n2.outputs[0],r.inputs[0]); r.inputs[1].default_value=.3; r.inputs[2].default_value=.7; r.inputs[3].default_value=max(.05,rough-var); r.inputs[4].default_value=rough+var; L.new(r.outputs[0],b.inputs['Roughness'])
    return m
c=(club,)*3
CL=mat('club',c,.5,coat=.12); CL.node_tree.nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value=.22; CLM=mat('clubm',c,.8); CLE=mat('clube',c,.5,emit=(.9 if night else .7) if club else 0)
c2=(club2,)*3; CL2=mat('club2',tuple(club2+k for k in(.022,.025,.030)),.5,coat=.1); CL2.node_tree.nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value=.3; CLM2=mat('clubm2',c2,.8)
DK=mat('dark',(.022,.025,.030),.45,bump=.15,bs=300); WALL=mat('wall',(.05,.055,.065),.6,bump=.3,bs=90,var=.15); CON=mat('con',(.23,.235,.24),.75,bump=.5,bs=25)
FL=mat('floor',(.05,.052,.056),.20,bump=.06,bs=160,var=.11,coat=.3); BLK=mat('blk',(.012,.012,.014),.35); BLKM=mat('blkm',(.02,.02,.022),.7,bump=.2,bs=500); MET=mat('met',(.55,.56,.58),.28,1); ALU=mat('alu',(.35,.36,.38),.4,1)
WH=mat('white',(.8,.8,.8),.5); LED=mat('led',(1,.90,.78),emit=15); LEDc=mat('ledc',(.92,.96,1),emit=7); KEY=mat('key',(1,.9,.76),emit=2); RED=mat('red',(1,.03,.02),emit=12); GRN=mat('grn',(.05,.9,.35),emit=2.5); SCR=mat('scr',(.25,.5,.9),emit=1.2); GL=mat('glass',(.01,.012,.02),.03,coat=1)
def box(x0,x1,y0,y1,z0,z1,m,bev=0,par=None):
    me=bpy.data.meshes.new('b'); v=[(x,y,z) for x in(x0,x1) for y in(y0,y1) for z in(z0,z1)]
    me.from_pydata(v,[],[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]); o=bpy.data.objects.new('b',me); C.objects.link(o); me.materials.append(m)
    if bev: d=o.modifiers.new('b','BEVEL'); d.width=bev; d.segments=3
    if par: o.parent=par
    return o
def cyl(p,q,r,m,r2=None,par=None,n=32):
    p,q=Vector(p),Vector(q); d=q-p; bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=r,radius2=r if r2 is None else r2,depth=d.length,location=(p+q)/2); o=bpy.context.object; o.rotation_mode='QUATERNION'; o.rotation_quaternion=d.to_track_quat('Z','Y'); o.data.materials.append(m)
    for f in o.data.polygons: f.use_smooth=len(f.vertices)==4
    if par: o.parent=par
    return o
HW,HT,Y0,Y1=2.75,2.95,-4,11
# shell
box(-HW-.3,HW+.3,Y0,Y1,-.3,0,FL); box(-HW-.3,HW+.3,Y0,Y1,HT+.25,HT+.5,BLKM); box(-HW-.3,HW+.3,Y0-.3,Y0,0,HT+.5,DK)
for s in(-1,1):
    x=s*HW; box(min(x,x+s*.3),max(x,x+s*.3),Y0,Y1,0,HT+.3,WALL)
    def W_(d,y0,y1,z0,z1,m,bev=.008): box(min(x,x-s*d),max(x,x-s*d),y0,y1,z0,z1,m,bev)
    W_(.03,Y0,Y1,0,.14,BLK); W_(.05,Y0,Y1,.98,1.03,ALU,.004)
    y=Y0; P=2.5
    while y<Y1-.1:
        W_(.05,y+.02,min(y+P,Y1)-.02,.16,.965,CL2,.012)
        W_(.045,y+.02,min(y+P,Y1)-.02,1.045,2.5,CL,.012)
        y+=P
    W_(.13,Y0,Y1,2.56,HT+.3,DK,.01); o=box(min(x-s*.075,x-s*.11),max(x-s*.075,x-s*.11),Y0,Y1,2.545,2.559,LED); W_(.125,Y0,Y1,2.535,2.56,BLK,0) if 0 else None
    cyl((x-s*.12,Y0,2.80),(x-s*.12,Y1,2.80),.035,ALU)
    # handrail
    for k in range(3): cyl((x-s*.05,7+k*1.5,.84),(x-s*.13,7+k*1.5,.9),.012,MET)
    cyl((x-s*.13,6.7,.9),(x-s*.13,10.6,.9),.022,MET)
# ceiling: beams, two lines of light, duct
y=Y0
while y<Y1: box(-HW,HW,y,y+.10,HT+.06,HT+.25,BLKM,.006); y+=.5
for x in(-1.05,1.05):
    y=Y0+.3
    while y<Y1-1: box(x-.07,x+.07,y,y+1.9,HT+.0,HT+.05,ALU,.006); box(x-.05,x+.05,y+.03,y+1.87,HT-.004,HT+.002,LEDc); y+=2.5
cyl((0,Y0,HT+.05),(0,Y1,HT+.12),.10,DK)
# mouth
for s in(-1,1): box(min(s*HW,s*(HW-.16)),max(s*HW,s*(HW-.16)),Y1-.35,Y1,0,HT,BLK,.01)
box(-HW,HW,Y1-.35,Y1,HT-.17,HT+.3,BLK,.01); box(-.24,.24,Y1-.40,Y1-.36,HT-.13,HT-.03,GRN,.005)
# floor: mat and a rim
for k in range(0,8): box(-HW,HW,Y0+k*2-.004,Y0+k*2+.004,-.001,.0015,BLK)
for k in(-1,1): box(k*1.3-.004,k*1.3+.004,Y0,Y1,-.001,.0015,BLK)
# outside
gm=mat('grass',(.05,.16,.03),.9,bump=.6,bs=60); N=gm.node_tree.nodes; L=gm.node_tree.links; t=N.new('ShaderNodeTexCoord'); sx=N.new('ShaderNodeSeparateXYZ'); L.new(t.outputs['Object'],sx.inputs[0]); mm=N.new('ShaderNodeMath'); mm.operation='PINGPONG'; mm.inputs[1].default_value=5.5; L.new(sx.outputs['Y'],mm.inputs[0]); gt=N.new('ShaderNodeMath'); gt.operation='GREATER_THAN'; gt.inputs[1].default_value=2.75; L.new(mm.outputs[0],gt.inputs[0]); mx=N.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.inputs['A'].default_value=(.050,.085,.014,1); mx.inputs['B'].default_value=(.066,.108,.020,1); L.new(gt.outputs[0],mx.inputs['Factor']); L.new(mx.outputs['Result'],N['Principled BSDF'].inputs['Base Color'])
N['Principled BSDF'].inputs['Specular IOR Level'].default_value=.0
box(-90,90,Y1,Y1+3.2,-.3,-.02,CON); box(-90,90,Y1+3.2,110,-.3,-.01,gm)
TY=Y1+5; FY=TY+68
for yy in(TY,FY): box(-52,52,yy-.07,yy+.07,-.01,0,WH)
box(-.07,.07,TY,FY,-.01,0,WH); bpy.ops.mesh.primitive_torus_add(location=(0,TY+34,-.008),major_radius=9.15,minor_radius=.07,major_segments=96); bpy.context.object.data.materials.append(WH)
# boards
k=-60
while k<60: box(k,k+5.98,FY+4,FY+4.15,0,.95,CLE,.0); k+=6
# far stand
rows=10; R0=FY+8
body=[]
for m in [CLM,CLM,CLM,CLM2,CLM2,mat('p1',(.02,.02,.03),.9),mat('p2',(.5,.5,.5),.9),mat('p3',(.05,.07,.15),.9),mat('p4',(.25,.06,.05),.9),mat('p5',(.1,.1,.1),.9)]:
    bpy.ops.mesh.primitive_uv_sphere_add(segments=8,ring_count=6,radius=1); o=bpy.context.object; o.scale=(.23,.16,.36); bpy.ops.object.transform_apply(); o.data.materials.append(m)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=8,ring_count=6,radius=.115,location=(0,0,.45)); h=bpy.context.object; bpy.ops.object.transform_apply(); h.data.materials.append(mat('skin',random.choice([(.55,.32,.22),(.6,.38,.28),(.25,.13,.08)]),.7)); h.select_set(True); o.select_set(True); bpy.context.view_layer.objects.active=o; bpy.ops.object.join(); o.location=(0,-50,-20); body.append(o)
for r in range(rows):
    z=1.3+r*.48; y=R0+r*.8; box(-62,62,y,y+.8,0,z,CON)
    x=-36
    while x<36:
        x+=.52
        if abs((x+36)%12)<.9 or random.random()<.05: continue
        o=bpy.data.objects.new('p',random.choice(body).data); o.location=(x+random.uniform(-.06,.06),y+.4,z+.42+random.uniform(-.05,.25)); o.rotation_euler=(0,0,random.uniform(-.6,.6)); C.objects.link(o)
zt=1.3+rows*.48; yb=R0+rows*.8
box(-62,62,yb,yb+.4,0,zt+3.0,DK); o=box(-62,62,R0-2,yb+1,zt+2.6,zt+3.0,ALU); box(-62,62,R0-2.1,R0-1.9,zt+2.3,zt+3.1,CLM2)
for k in range(-5,6): cyl((k*12,yb-2,0),(k*12,yb-2,zt+2.6),.22,ALU)
if night:
    fl=mat('flood',(.9,.95,1),emit=260)
    for k in range(-9,10): box(k*4-.55,k*4+.55,R0-2.2,R0-2.1,zt+3.2,zt+3.7,fl)
# TV camera on its tripod
def cam(px,py,pz,ang):
    e=bpy.data.objects.new('cam',None); C.objects.link(e); f=dict(par=e)
    box(-.075,.075,-.20,.17,-.10,.12,BLKM,.014,e); box(-.08,.08,-.14,.06,-.06,.07,DK,.01,e); box(-.055,.055,-.33,-.20,-.09,.10,BLK,.012,e)
    box(-.03,.03,-.17,.10,.17,.205,BLKM,.012,e); box(-.025,.025,-.16,-.12,.11,.18,BLK,.006,e); box(-.025,.025,.06,.10,.11,.18,BLK,.006,e)
    cyl((0,.17,0),(0,.22,0),.068,ALU,**f); cyl((0,.22,0),(0,.36,0),.060,BLKM,**f); cyl((0,.25,0),(0,.28,0),.066,BLK,**f); cyl((0,.31,0),(0,.335,0),.068,BLK,**f); cyl((0,.36,0),(0,.42,0),.058,BLKM,.078,**f)
    box(-.11,.11,.42,.50,-.085,.085,BLK,.01,e); box(-.095,.095,.498,.503,-.07,.07,GL,0,e); o=box(-.12,.12,.42,.56,.09,.096,BLKM,0,e); o.rotation_euler=(.22,0,0)
    cyl((-.09,.02,.14),(-.17,.02,.14),.018,BLK,**f); cyl((-.15,-.10,.14),(-.15,.10,.14),.032,BLKM,**f); cyl((-.15,-.17,.14),(-.15,-.10,.14),.045,BLK,.032,**f)
    box(.078,.15,-.10,.03,.04,.13,BLK,.008,e); box(.15,.152,-.09,.02,.05,.12,SCR,0,e)
    cyl((.05,-.02,.24),(.05,.20,.24),.012,BLK,**f); cyl((.05,.05,.24),(.05,.34,.24),.030,BLKM,**f); box(-.01,.01,.085,.10,.135,.15,RED,0,e)
    box(-.06,.06,-.14,.12,-.135,-.10,ALU,.006,e); cyl((0,0,-.23),(0,0,-.135),.065,BLKM,**f); cyl((-.065,0,-.18),(.065,0,-.18),.045,BLK,**f); cyl((.04,-.03,-.17),(.10,-.52,-.28),.010,MET,**f); cyl((.088,-.42,-.257),(.101,-.53,-.282),.017,BLK,**f); cyl((0,0,-.30),(0,0,-.23),.085,BLK,.07,**f)
    for i in range(3):
        t=i*2*math.pi/3+.5; d=Vector((math.cos(t),math.sin(t),0)); n=Vector((-d.y,d.x,0)); top=Vector((0,0,-.30))+d*.07; mid=Vector((0,0,-.95))+d*.33; ft=Vector((0,0,-pz+.02))+d*.58
        for s in(-1,1): cyl(top+n*.022*s,mid+n*.022*s,.0125,BLK,**f)
        cyl(mid-(mid-top)*.15,ft,.012,ALU,**f); box(mid.x-.035,mid.x+.035,mid.y-.035,mid.y+.035,mid.z-.03,mid.z+.03,BLKM,.008,e); cyl(ft,ft-Vector((0,0,.018)),.035,BLK,**f); cyl(mid,Vector((0,0,-1.0)),.008,BLK,**f)
    e.location=(px,py,pz); e.rotation_euler=(-.03,0,ang)
cam(-1.78,2.95,1.60,-2.2)
# light on a stand, soft, with its doors
def light(px,py,pz,ang,w=.52,h=.40):
    e=bpy.data.objects.new('l',None); C.objects.link(e)
    box(-w/2,w/2,-.05,.0,-h/2,h/2,BLKM,.012,e); box(-w/2+.02,w/2-.02,0,.004,-h/2+.02,h/2-.02,KEY,0,e)
    for s in(-1,1):
        o=box(0,.20,-.002,.002,-h/2,h/2,BLKM,0,e); o.location=(s*w/2,0,0); o.rotation_euler=(0,0,1.0 if s>0 else math.pi-1.0)
        o=box(-w/2,w/2,-.002,.002,0,.18,BLKM,0,e); o.location=(0,0,s*h/2); o.rotation_euler=(-.9 if s>0 else .9+math.pi,0,0)
    cyl((-w/2-.03,-.03,0),(-w/2-.03,-.03,-h/2-.06),.01,ALU,par=e); cyl((w/2+.03,-.03,0),(w/2+.03,-.03,-h/2-.06),.01,ALU,par=e); cyl((-w/2-.03,-.03,-h/2-.06),(w/2+.03,-.03,-h/2-.06),.011,ALU,par=e)
    e.location=(px,py,pz); e.rotation_euler=(-.12,0,ang); b=pz-h/2-.07
    cyl((px,py,.5),(px,py,b),.011,MET); cyl((px,py,.3),(px,py,1.25),.016,BLK); cyl((px,py,1.20),(px,py,1.27),.024,BLKM)
    for i in range(3): t=i*2.094+.3; cyl((px,py,.62),(px+.42*math.cos(t),py+.42*math.sin(t),.02),.011,BLK)
light(1.95,4.5,1.95,2.75,.46,.36); 
# cases and a cable
def case(x,y,z,w,d,h,r):
    e=bpy.data.objects.new('c',None); C.objects.link(e); box(-w/2,w/2,-d/2,d/2,0,h,BLKM,.01,e)
    for a_ in(-1,1):
        for b_ in(-1,1): box(a_*w/2-.014,a_*w/2+.014,b_*d/2-.014,b_*d/2+.014,0,h,ALU,.004,e)
        for zz in(0,h,h*.68): box(-w/2,w/2,a_*d/2-.012,a_*d/2+.012,zz-.011,zz+.011,ALU,.003,e); box(a_*w/2-.012,a_*w/2+.012,-d/2,d/2,zz-.011,zz+.011,ALU,.003,e)
        box(a_*w*.25-.03,a_*w*.25+.03,-d/2-.018,-d/2-.01,h*.62,h*.76,MET,.004,e)
    e.location=(x,y,z); e.rotation_euler=(0,0,r)
case(2.25,5.9,0,.6,1.0,.55,.04); case(2.27,6.0,.565,.45,.65,.3,-.12); case(-2.35,5.2,0,.5,.8,.6,0)
cu=bpy.data.curves.new('k','CURVE'); cu.dimensions='3D'; cu.bevel_depth=.008; sp=cu.splines.new('BEZIER'); pts=[(-1.7,2.7,.02),(-1.1,3.3,.02),(-1.9,4.2,.02),(-2.1,5.0,.02)]; sp.bezier_points.add(3)
for b_,p in zip(sp.bezier_points,pts): b_.co=p; b_.handle_left_type=b_.handle_right_type='AUTO'
o=bpy.data.objects.new('k',cu); C.objects.link(o); cu.materials.append(BLK)
# sky and sun
w=bpy.data.worlds.new('w'); S.world=w; w.use_nodes=True; n=w.node_tree; b=n.nodes['Background']
if night: b.inputs[0].default_value=(.012,.02,.045,1); b.inputs[1].default_value=1
else:
    tc=n.nodes.new('ShaderNodeTexCoord'); se=n.nodes.new('ShaderNodeSeparateXYZ'); n.links.new(tc.outputs['Generated'],se.inputs[0]); cr=n.nodes.new('ShaderNodeValToRGB'); n.links.new(se.outputs['Z'],cr.inputs[0]); cr.color_ramp.elements[0].color=(.86,.88,.90,1); cr.color_ramp.elements[1].color=(.34,.46,.66,1); cr.color_ramp.elements[1].position=.5; n.links.new(cr.outputs[0],b.inputs[0]); b.inputs[1].default_value=1.0
def area(loc,to,size,en,col,sy=None):
    l=bpy.data.lights.new('a','AREA'); l.energy=en; l.size=size; l.color=col
    if sy: l.shape='RECTANGLE'; l.size_y=sy
    o=bpy.data.objects.new('a',l); C.objects.link(o); o.location=loc; o.rotation_euler=(Vector(to)-Vector(loc)).to_track_quat('-Z','Y').to_euler(); o.visible_camera=o.visible_glossy=False; return o
if night:
    for x in(-45,45): area((x,Y1+20,28),(0,TY+40,0),8,34000,(.92,.96,1)); 
    area((0,TY+20,30),(0,FY+12,5),14,40000,(.92,.96,1))
else:
    l=bpy.data.lights.new('s','SUN'); l.energy=4.5; l.angle=.02; l.color=(1,.93,.82); o=bpy.data.objects.new('s',l); C.objects.link(o); o.rotation_euler=(-.85,.45,0)
area((0,Y1+.3,1.5),(0,0,1),5,40 if not night else 24,(.85,.93,1) ,2.8)
area((1.9,4.35,1.95),(.2,-1,1.2),.45,40,(1,.86,.7))
area((-.2,4.6,2.7),(-1.75,2.7,1.5),.7,85,(1,.95,.88)); area((-1.2,.2,2.6),(-1.72,2.75,1.5),.5,20,(.75,.86,1))
# our camera
cd=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cd); C.objects.link(co); S.camera=co; co.location=(0,-.6,1.5); co.rotation_euler=(math.pi/2,0,0); cd.sensor_width=36; cd.lens=21; cd.shift_y=-.085; cd.clip_end=400
cd.dof.use_dof=True; cd.dof.focus_distance=3.5; cd.dof.aperture_fstop=1.7; cd.dof.aperture_blades=8
S.render.engine='CYCLES'; cy=S.cycles; cy.device='CPU'; cy.samples=SPP; cy.use_denoising=True; cy.denoiser='OPENIMAGEDENOISE'; cy.max_bounces=7; cy.sample_clamp_indirect=6; cy.caustics_reflective=cy.caustics_refractive=False; cy.use_adaptive_sampling=True; cy.adaptive_threshold=.02
S.render.resolution_x=W; S.render.resolution_y=H; S.render.image_settings.file_format='OPEN_EXR'; S.render.image_settings.color_depth='16'; S.render.filepath=out; S.view_settings.view_transform='Raw'
bpy.ops.render.render(write_still=True)
# what's needed for the picture work afterwards
im=bpy.data.images.load(out); import numpy as np; p=np.empty(W*H*4,np.float32); im.pixels.foreach_get(p); np.save(out.replace('.exr','.npy'),p.reshape(H,W,4)[::-1,:,:3].astype(np.float16))
