# The feedback page laid out whole with FM's layout engine (Yoga, page-sim/engine/drv), from FM's outermost element (#ReportBody)
# down to every box of Outlier's: whole.py DUMP DRV TREES W H
import re,sys,glob,os,subprocess
dump,drv,trees,W,H=sys.argv[1:4]+[float(x) for x in sys.argv[4:6]]
out=[];depth=0;tabs=0
lines=open(dump,encoding='utf8').read().split('\n')
row=re.compile(r'^( *)(\S+) (#\S*).*?\| Flex (\w+) w [\d.]+ h [\d.]+ .*?flex (\w+) \w+ grow (\S+) shrink (\S+) basis (\S+) align (\w+) justify (\w+) self (\w+)')
for l in lines:
    m=row.match(l)
    if not m: continue
    name=m[3]
    if name in('#DefaultLayerSettings','#MainUIDocument-container'): continue
    pos,di,g,s,b,al,ju,se=m.groups()[3:]
    k=f'{depth} dir={di} grow={g} shrink={s} align={al} justify={ju} self={se}'
    if name=='#ReportBody': k=f'0 w={W:g} h={H:g} dir=Column'                     # the page's room beside the side list
    elif pos=='Absolute': k+=' abs=1 a_left=0 a_top=0 a_right=0 a_bottom=0'
    elif float(g)>0: k+=' basis=0'
    if name=='#SpeakToVariables': k+=' h=100%'
    if name=='#TabsContent':
        out.append(f'{depth} h=47.3 shrink=0'); tabs=len(out)-1                     # FM's row of tabs
        fm=k; out.append(k+' none=1'); break
    out.append(k); depth+=1
host=len(out); bad=[]; n=0
base=out+[f'{depth} dir=Column grow=1 shrink=1 basis=0 minh=0 self=Stretch',f'{depth+1} abs=1 a_left=0 a_top=0 a_right=0 a_bottom=0']
def run(L): return [tuple(map(float,x.split())) for x in subprocess.run([drv],input='\n'.join(L)+'\n',text=True,capture_output=True,check=True).stdout.split('\n') if x]
# what FM's own #TabsContent gets, and what Outlier's in its place gets: the same
a=run(out[:-1]+[fm]); b=run(base)
print('FM gives #TabsContent',a[-1],'Outlier\'s page gets',b[host])
if a[-1]!=b[host]: bad.append('the page has other room than FM\'s')
for f in sorted(glob.glob(trees+'/feedback-*.tree')):
    t=[x for x in open(f).read().split('\n') if x][1:]; box=open(f[:-4]+'boxes').read().split('\n')
    L=base+[f"{int(x.split(' ',1)[0])+depth+1} {x.split(' ',1)[1]}" for x in t]
    r=run(L)[len(base):]; up=[(b[host][2],b[host][3],0,False)]
    for x,q,o in zip(t,r,box[1:]):
        d=int(x.split(' ',1)[0]); c=o.split('\t'); n+=1
        want=tuple(map(float,c[2:6])); e=1 if c[6]=='1' else 0
        up=up[:d]; pw,ph,pe,ps=up[-1]
        if max(abs(q[2]-want[2]),abs(q[3]-want[3]))>.6: bad.append(f'{os.path.basename(f)} {c[0]} "{c[12][:40]}" is {q[2]}x{q[3]}, meant {want[2]}x{want[3]}')
        if q[0]<pe-.6 or q[1]<pe-.6 or q[0]+q[2]>pw-pe+.6 or (not ps and q[1]+q[3]>ph-pe+.6): bad.append(f'{os.path.basename(f)} {c[0]} "{c[12][:40]}" stands out of its box')
        up.append((q[2],q[3],e,c[11]=='1'))
print(n,'boxes on',len(glob.glob(trees+'/feedback-*.tree')),'pages;',len(bad),'wrong'); print('\n'.join(bad[:20]))
