# The press room from your chair: your table with the microphones, desks in two rows going up, cameras and lights at the back
WDK=wood('wdk',(.085,.047,.025)); OAK=wood('oak2',(.15,.085,.042)); eye(0,0,1.35,.26); EXP=1.0
SCRB=mat('bottle',(.35,.5,.6),.1,coat=.8)
X,Y,Z=5.6,8.6,3.5
box(-X-.3,X+.3,-2,Y+.3,-.2,0,CARP); box(-X-.3,X+.3,-2,Y+.3,Z,Z+.2,BLKM); box(-X,X,Y,Y+.3,0,Z,PLA); box(-X,X,-2.2,-2,0,Z,PLA)
for s in(-1,1):
    x=s*X; box(min(x,x+s*.3),max(x,x+s*.3),-2,Y+.3,0,Z,PLA); y=-2
    while y<Y: box(min(x,x-s*.05),max(x,x-s*.05),y+.03,y+1.27,.12,1.12,CL2,.012); box(min(x,x-s*.05),max(x,x-s*.05),y+.03,y+1.27,1.20,3.1,CL,.012); y+=1.3
    box(min(x,x-s*.06),max(x,x-s*.06),-2,Y,1.135,1.185,ALU,.004); box(min(x-s*.02,x-s*.10),max(x-s*.02,x-s*.10),-2,Y,3.14,3.17,COOL)
x=-X
while x<X: box(x+.03,x+1.37,Y-.05,Y,1.9,3.35,CL,.012); x+=1.4
box(-X,X,Y-.10,Y-.02,1.80,1.84,WARM); box(-X,X,Y-.06,Y,0,1.78,OAK,.01)
# the steps and the desks: the front edge of each desk is where the page has the faces end
def row(y,zt,step,half,n):
    box(-half-.6,half+.6,y-.10,Y if step>.3 else y+1.5,0,step,CARP); box(-half-.6,half+.6,y-.115,y-.10,0,step,OAK); box(-half-.6,half+.6,y-.13,y-.10,step-.03,step-.012,WARM)
    box(-half,half,y,y+.03,step+.04,zt-.03,WDK,.006); box(-half-.03,half+.03,y-.04,y+.50,zt-.03,zt+.012,WAL,.012); box(-half,half,y-.004,y+.0,step+.10,step+.13,ALU,.002)
    for i in range(n):
        x=-half+(i+.5)*2*half/n; 
        for a in(-1,1): box(x+a*half/n-.01,x+a*half/n+.01,y-.006,y+.01,step+.04,zt-.03,BLK)
row(3.95,.865,.12,4.35,7); row(5.55,1.455,.68,4.75,9)
# the back: cameras on a platform, lights on stands
exec(src[src.index('def cam(px'):src.index('cam(-1.78')]); exec(src[src.index('def light('):src.index('light(1.95')])
for x,a in((-3.3,math.pi+.35),(-1.25,math.pi+.12),(1.45,math.pi-.15),(3.5,math.pi-.38)): 
    e0=set(bpy.data.objects); cam(x,7.75,2.18,a)
box(-X,X,7.1,Y,0,.95,BLKM)
for x,a in((-4.6,math.pi+.5),(4.7,math.pi-.5),(.1,math.pi)): light(x,8.0,2.75,a,.62,.46)
# your table: cloth, microphones in a bunch, water
box(-3.4,3.4,.55,2.10,.755,.80,WAL,.012)
def micr(x,y,lean,m,cube=None):
    b=Vector((x,y,.80)); t=b+Vector((lean,-.10,.30)); cyl(b,b+Vector((0,0,.022)),.055,BLKM,n=32); cyl(b,(b+t)/2+Vector((0,.02,0)),.006,BLK,n=12); cyl((b+t)/2+Vector((0,.02,0)),t,.006,BLK,n=12); d=(Vector((0,-.25,1.25))-t).normalized(); cyl(t-d*.05,t+d*.06,.015,BLKM,.019,n=24); bpy.ops.mesh.primitive_uv_sphere_add(segments=28,ring_count=16,radius=.030,location=t+d*.085); o=bpy.context.object; o.scale=(1,1,1.15); o.data.materials.append(GRILL)
    for f in o.data.polygons: f.use_smooth=True
    if m: o=box(-.032,.032,-.032,.032,-.028,.028,m,.006); o.location=t; o.rotation_mode='QUATERNION'; o.rotation_quaternion=d.to_track_quat('Z','Y')
for x,y,l,m in((-1.18,1.92,.05,CL),(-1.07,2.00,.02,WH),(-.96,1.90,.03,CL2),(1.02,1.96,-.03,CL2),(1.13,1.89,-.05,WH),(1.24,2.0,-.04,CL)): micr(x,y,l,m)
for x in(-1.42,1.47): cyl((x,1.85,.80),(x,1.85,.985),.032,SCRB,n=28); cyl((x,1.85,.985),(x,1.85,1.01),.017,CL2,n=18); cyl((x+.12,1.78,.80),(x+.12,1.78,.905),.030,GL,.034,n=28)
# ceiling lights
for x in(-2.6,0,2.6):
    for y in(2.2,4.6,7.0): box(x-.75,x+.75,y-.06,y+.06,Z-.07,Z-.05,COOL); box(x-.8,x+.8,y-.1,y+.1,Z-.05,Z,BLK)
area((0,3.2,Z-.2),(0,3.6,0),7,120,(.95,.97,1),3.2); area((0,6.6,Z-.15),(0,8.6,2.3),9,110,(1,.95,.88),.5); area((0,-.8,2.8),(0,4,.9),4,90,(1,.94,.86),1); area((0,.1,2.3),(0,1,.75),2.6,14,(1,.95,.9),.5)
for s in(-1,1): area((s*3.9,3,Z-.2),(s*5.6,3,1.9),8,60,(.95,.97,1),.4)
cd.dof.use_dof=True; cd.dof.focus_distance=3.2; cd.dof.aperture_fstop=2.4; cd.dof.aperture_blades=8
