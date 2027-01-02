# One locker, square on: wood on both sides, a light at the top, his shirt on the rail at the left
import os
KIND=int(os.environ.get('KIND','0')); EXP=.95; w=.80; h=.80*H/W; D=.46; random.seed(KIND+3)
box(-w/2-.1,w/2+.1,0,.02,-.2,h+.2,WAL)
for s in(-1,1): box(min(s*(w/2-.022),s*(w/2+.1)),max(s*(w/2-.022),s*(w/2+.1)),-D,0,-.2,h+.2,OAK,.006)
box(-w/2,w/2,-D,0,h-.03,h+.1,OAK,.004); box(-w/2+.05,w/2-.05,-D+.05,-D+.075,h-.042,h-.03,WARM); cyl((-w/2,-.20,h-.075),(w/2,-.20,h-.075),.009,MET,n=16)
shirt(None,-.15,-.22,h-.165,CLC,CL2C,KIND+1,.86)
if KIND==1: shirt(None,.19,-.12,h-.165,CLC,CL2C,9,.8)
if KIND==2: cyl((.24,-.2,h-.10),(.24,-.2,h-.5),.004,BLK); 
area((0,-D+.02,h-.06),(0,-.1,0),.62,5.5,(1,.84,.66),.05); area((0,-2,h+.6),(0,0,h/2),1.6,20,(.93,.96,1))
co.location=(0,-3.4,h/2); cd.lens=36*3.4*.0+36*(3.4-D)/w; cd.dof.use_dof=False
