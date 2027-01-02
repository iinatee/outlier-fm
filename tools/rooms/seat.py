# What a journalist has: kind 0 the chair behind him, 1 to 3 what stands before him on the desk. Square on, nothing behind it
import os
KIND=int(os.environ.get('KIND','0')); EXP=1.2; S.render.film_transparent=True; cd.type='ORTHO'; cd.ortho_scale=.80; h=.80*H/W; cd.dof.use_dof=False; co.location=(0,-3,h/2)
LEA=mat('lea',(.060,.064,.074),.42,bump=.25,bs=160,coat=.12); LID=mat('lid',(.30,.31,.33),.42,.0); LID2=mat('lid2',(.06,.063,.07),.4,0)
def soft(x0,x1,y0,y1,z0,z1,m,r=.05):
    o=box(x0,x1,y0,y1,z0,z1,m,r); o.modifiers['b'].segments=8
    for q in o.data.polygons: q.use_smooth=True
    return o
if KIND==0:
    soft(-.27,.27,0,.11,-.1,h-.05,LEA,.055); soft(-.20,.20,-.035,.05,h-.19,h-.075,LEA,.035); soft(-.215,.215,-.03,.05,-.1,h-.215,LEA,.03)
elif KIND<3:
    m=LID if KIND==1 else LID2; o=box(-.185,.185,-.006,.006,0,.235,m,.005); o.rotation_euler=(-.20,0,0); bpy.ops.mesh.primitive_cylinder_add(vertices=40,radius=.016,depth=.004,location=(0,-.032,.128)); q=bpy.context.object; q.rotation_euler=(math.pi/2-.20,0,0); q.data.materials.append(MET if KIND==2 else LID2); box(-.19,.19,-.02,.24,-.012,.002,m,.005)
else:
    o=box(-.11,.11,-.004,.004,0,.16,LID2,.006); o.rotation_euler=(-.3,0,0); cyl((.235,0,0),(.235,0,.15),.027,mat('bottle',(.35,.5,.6),.1,coat=.8),n=28); cyl((.235,0,.15),(.235,0,.172),.016,WH,n=18); cyl((-.20,-.02,0),(-.20,-.02,.02),.045,BLKM); cyl((-.20,-.02,.02),(-.19,-.03,.13),.005,BLK,n=10); cyl((-.19,-.03,.12),(-.187,-.045,.19),.017,GRILL,n=24)
area((-.9,-1.4,1.5),(0,0,.1),.9,22,(1,.95,.88)); area((1.1,-1.2,.9),(0,0,.1),1,9,(.85,.92,1)); area((0,.9,1.1),(0,0,.2),1,16,(1,.95,.88),.3)
