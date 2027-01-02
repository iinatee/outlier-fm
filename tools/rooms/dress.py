# The dressing room from where you stand: lockers on three sides, each with its light, a bench before them
eye(0,-.9,1.62,.205); EXP=1.0
X,Y,Z=7.4,6.6,2.95
box(-X-.3,X+.3,-3,Y+.3,-.2,0,CARP); box(-X-.3,X+.3,-3,Y+.3,Z,Z+.2,CEIL); box(-X-.3,-X,-3,Y+.3,0,Z,PLA); box(X,X+.3,-3,Y+.3,0,Z,PLA); box(-X,X,Y,Y+.3,0,Z,PLA); box(-X,X,-3.2,-3,0,Z,PLA)
def run(par,n,w,seed):
    # n lockers side by side from x=0, their backs at y=0, open towards -y
    L_=n*w; D=.50; top=2.12
    box(0,L_,-.02,0,.0,top,WAL,0,par); box(0,L_,-D-.10,0,0,.40,WAL,.006,par); box(0,L_,-D-.16,0,.40,.445,OAK,.01,par); box(0,L_,-D,0,top,top+.05,OAK,.006,par); box(0,L_,-D+.02,0,1.80,1.825,OAK,.003,par)
    box(0,L_,-.12,0,top+.05,Z,CL,0,par); box(0,L_,-.16,-.12,top+.10,top+.115,WARM,0,par)
    for i in range(n+1): box(i*w-.018,i*w+.018,-D,0,.445,top,OAK,.005,par)
    for i in range(n):
        x=i*w+w/2; box(x-w/2+.04,x+w/2-.04,-D+.03,-D+.055,top-.014,top-.001,WARM,0,par); box(x-w/2+.04,x+w/2-.04,-D-.13,-D+.34,.445,.515,CLL,.025,par); box(x-.11,x+.11,-D-.004,-D+.004,top+.008,top+.042,ALU,.002,par)
        cyl((x-w/2+.02,-.22,1.70),(x+w/2-.02,-.22,1.70),.011,MET,par=par,n=12); shirt(par,x+random.uniform(-.03,.03),-.24,1.60,CLC if random.random()<.86 else CL2C,None,seed+i,1.03)
        r=random.random()
        if r<.55: box(x-.17,x+.12,-.36,-.10,1.826,1.826+random.uniform(.06,.13),PAP if r<.3 else CL2C,.02,par)
        if r>.35: b=box(x-.05+.16,x+.05+.16,-.30,-.20,1.826,1.99,BLKM,.03,par)
        for s in(-1,1):  # boots under the bench
            if random.random()<.8: q=x+s*.05+random.uniform(-.1,.1); m=random.choice([WH,BLKM,RED2,CL2C]); box(q-.042,q+.042,-D-.34,-D-.10,0.02,.075,m,.028,par); box(q-.038,q+.038,-D-.20,-D-.10,.05,.125,m,.025,par)
        if random.random()<.35: o=box(x+.05,x+.30,-D-.05,-D+.2,.52,.56,WH,.018,par); o.rotation_euler=(0,0,random.uniform(-.3,.3))
RED2=mat('red2',(.45,.03,.03),.4)
run(empty((-X,Y,0)),18,.8222,1); 
run(empty((-X,-2.2,0),math.pi/2),10,.83,31); run(empty((X,-2.2+8.3,0),-math.pi/2),10,.83,61)
# a ring of light and beams in the ceiling
for a,b,c,d in((-2.3,2.3,1.5,1.62),(-2.3,2.3,4.7,4.82),(-2.3,-2.18,1.5,4.82),(2.18,2.3,1.5,4.82)): box(a,b,c,d,Z-.05,Z-.03,COOL); box(a-.05,b+.05,c-.05,d+.05,Z-.03,Z,BLKM)
# in the middle: a table with the tactics, balls in a bag, bottles in their crate
box(-3.0,-2.0,2.2,2.9,0,.42,BLKM,.03); 
def ball(x,y,z,r=.11):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=20,radius=r,location=(x,y,z)); o=bpy.context.object; o.data.materials.append(WH); o.data.materials.append(BLK); ph=(1+5**.5)/2
    c=[Vector(v).normalized() for a in(-1,1) for b in(-ph,ph) for v in((0,a,b),(a,b,0),(b,0,a))]; rot=Vector((random.random(),random.random(),random.random())); o.rotation_euler=rot*6
    for f in o.data.polygons: f.use_smooth=True; f.material_index=1 if max(f.center.normalized().dot(q) for q in c)>.94 else 0
for p in((2.3,2.5,.11),(2.53,2.52,.11),(2.41,2.72,.11),(2.41,2.58,.29),(2.05,2.3,.11)): ball(*p)
for i in range(3):
    for j in range(2): x=-2.5+i*.16; y=2.35+j*.18; cyl((x,y,.42),(x,y,.60),.036,CL2,n=24); cyl((x,y,.60),(x,y,.645),.020,WH,n=16)
area((0,3.1,Z-.1),(0,3.1,0),4.2,150,(.93,.96,1),3); area((0,5.2,Z-.1),(0,6.6,1.1),12,110,(1,.9,.78),.4); area((-6,2.6,Z-.1),(-7.3,2.6,1.1),6,45,(1,.9,.78),.4); area((6,2.6,Z-.1),(7.3,2.6,1.1),6,45,(1,.9,.78),.4)
cd.dof.use_dof=True; cd.dof.focus_distance=3.6; cd.dof.aperture_fstop=1.9; cd.dof.aperture_blades=8
