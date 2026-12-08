import numpy as np, os, sys
from PIL import Image, ImageFilter
OUTM=sys.argv[1]; OUTT=sys.argv[2]
rng=np.random.default_rng(65)
# ---------------------------------------------------------------- textures (facades, 512)
S=512
def vn(scale,seed,oct=4,W=None,H=None):
    W=W or S; H=H or S
    r=np.random.default_rng(seed); out=np.zeros((H,W),np.float32); amp=1; t=0
    for o in range(oct):
        n=int(scale*2**o)+2; g=r.random((n,n)).astype(np.float32)
        out+=np.asarray(Image.fromarray((g*255).astype(np.uint8)).resize((W,H),Image.BICUBIC),np.float32)/255*amp; t+=amp; amp*=0.5
    return out/t
def save(name,a): Image.fromarray((np.clip(a,0,1)*255).astype(np.uint8)).save(os.path.join(OUTT,name+'.png'))
def facade(name, cols, rows, lit, warm, glass, mull, seed, band=None):
    r=np.random.default_rng(seed)
    img=np.zeros((S,S,3),np.float32)+np.array(glass)
    refl=vn(3,seed,W=S,H=S)[...,None]*0.08; img+=refl
    cw=S/cols; rh=S/rows
    for j in range(rows):
        for i in range(cols):
            x0=int(i*cw+cw*0.12); x1=int((i+1)*cw-cw*0.12); y0=int(j*rh+rh*0.18); y1=int((j+1)*rh-rh*0.14)
            if r.random()<lit:
                c=np.array(warm[r.integers(len(warm))])*r.uniform(0.6,1.0)
                img[y0:y1,x0:x1]=c
                # blinds / interior falloff
                img[y0:y0+max(1,(y1-y0)//5),x0:x1]*=0.7
            else:
                img[y0:y1,x0:x1]*=r.uniform(0.7,1.1)
    # mullions & slab lines
    for j in range(rows+1): y=int(j*rh); img[max(0,y-2):y+2]=mull
    for i in range(cols+1): x=int(i*cw); img[:,max(0,x-1):x+1]=np.array(mull)*0.8
    if band is not None:
        for j in range(rows):
            y=int(j*rh+rh*0.5); img[y-2:y+2]=band
    save(name,img)
warm=[(1.0,0.82,0.55),(1.0,0.9,0.7),(0.95,0.75,0.45),(0.85,0.9,1.0)]
facade('tower_night',8,10,0.22,warm,(0.05,0.06,0.08),(0.02,0.02,0.025),1)
S=1024
facade('tower_night',16,20,0.2,warm,(0.05,0.06,0.08),(0.02,0.02,0.025),11)
facade('tower_night2',12,16,0.3,warm,(0.07,0.08,0.1),(0.12,0.12,0.13),12)
S=512
facade('tower_spire',10,12,0.15,[(0.95,0.95,0.95),(1,0.92,0.8)],(0.32,0.34,0.38),(0.55,0.56,0.6),3)   # pale stone/glass, sparse
# LED band tower: dark glass, bright white horizontal bands
img=np.zeros((S,S,3),np.float32)+np.array([0.03,0.035,0.045])+vn(4,7)[...,None]*0.04
for j in range(6):
    y=int(j*S/6+S/12); img[y-4:y+4]=np.array([1,0.97,0.9])*(0.85+0.15*np.random.default_rng(j).random())
    # broken bits of band
    for k in range(3):
        x=np.random.default_rng(j*7+k).integers(0,S); img[y-3:y+3,x:x+np.random.default_rng(j+k).integers(4,30)]*=0.25
save('tower_bands',img)
# red lattice dome
yy,xx=np.mgrid[0:S,0:S]/S
g1=np.abs(((xx+yy)*14)%1-0.5)<0.07; g2=np.abs(((xx-yy)*14)%1-0.5)<0.07
img=np.zeros((S,S,3),np.float32)+np.array([0.08,0.01,0.015])
lat=(g1|g2)[...,None]; img=np.where(lat,np.array([1.0,0.12,0.15])*(0.8+0.2*vn(6,9)[...,None]),img)
save('dome_red',img)
# curved tower: dark blue-grey glass, many lit windows, coloured crown handled by mesh uv
facade('tower_curve',12,14,0.4,warm+[(0.7,0.8,1.0)],(0.06,0.08,0.11),(0.18,0.2,0.23),4)
# crown lights texture: blue/red strips
img=np.zeros((S,S,3),np.float32)+np.array([0.08,0.12,0.18])
for j,c in enumerate([(0.2,0.4,1.0),(1.0,0.25,0.2),(0.2,0.4,1.0),(0.6,0.4,1.0),(0.9,0.95,1.0)]):
    y=int((j+0.5)*S/5); img[y-6:y+6]=c
save('crown_lights',img)
# frangipani leaves + bark + planter
n=vn(12,20); img=np.stack([0.18+0.15*n,0.38+0.25*n,0.12+0.08*n],-1)
vein=(np.abs(np.sin(yy*60+n*3))>0.97)[...,None]; img=np.where(vein,img*1.3,img)
save('leaf_frangipani',img)
n=vn(20,21); img=np.stack([0.42+0.2*n,0.38+0.18*n,0.32+0.15*n],-1)
save('bark_grey',img)
n=vn(10,22); img=np.stack([0.11+0.04*n,0.11+0.04*n,0.12+0.04*n],-1)
save('planter_dark',img)
# flowers
n=vn(16,23); img=np.stack([0.98+0*n,0.95-0.05*n,0.85-0.1*n],-1); c=(np.sqrt((xx-0.5)**2+(yy-0.5)**2)<0.12)[...,None]; img=np.where(c,np.array([1,0.85,0.3]),img)
save('flower_white',img)

# ---------------------------------------------------------------- meshes
def write(name,V,F,UV):
    with open(os.path.join(OUTM,name+'.obj'),'w') as o:
        o.write(f'# {name} - Rage Engine skyline\n')
        for x in V: o.write(f'v {x[0]:.4f} {x[1]:.4f} {x[2]:.4f}\n')
        for x in UV: o.write(f'vt {x[0]:.4f} {x[1]:.4f}\n')
        for a,b,c in F: o.write(f'f {a+1}/{a+1} {b+1}/{b+1} {c+1}/{c+1}\n')
class M:
    def __init__(s): s.V=[];s.F=[];s.UV=[]
    def ring_strip(s, prof, seg, rfun, vscale, uscale=1.0, cap=True):
        # prof: list of (y, r) ; rfun(theta)->multiplier ; uv u around (scaled by circumference), v by height
        base=len(s.V); n=seg+1
        for (y,r) in prof:
            for k in range(n):
                th=2*np.pi*k/seg; m=rfun(th)
                s.V.append((np.cos(th)*r*m, y, np.sin(th)*r*m)); s.UV.append((k/seg*uscale*max(r,0.01)*2*np.pi/ (2*np.pi*prof[0][1]), y*vscale))
        for i in range(len(prof)-1):
            for k in range(seg):
                a=base+i*n+k; b=a+1; c=a+n; d=c+1
                s.F+= [(a,c,b),(b,c,d)]
        if cap:
            y,r=prof[-1]; ci=len(s.V); s.V.append((0,y,0)); s.UV.append((0.5,0.99))
            top=base+(len(prof)-1)*n
            for k in range(seg): s.F.append((top+k,ci,top+k+1))
    def add(s,o):
        b=len(s.V); s.V+=o.V; s.UV+=o.UV; s.F+=[(a+b,c+b,d+b) for a,c,d in o.F]
def trilobe(th): return 0.78+0.22*np.cos(3*th)**2
# 1 spire supertall (height ~ 1.0 = 828 m scaled later); setbacks
sp=M(); prof=[]
tiers=[(0,1.0),(0.18,0.95),(0.18,0.85),(0.3,0.8),(0.3,0.7),(0.42,0.65),(0.42,0.55),(0.52,0.5),(0.52,0.42),(0.6,0.38),(0.6,0.3),(0.66,0.27),(0.66,0.2),(0.71,0.18),(0.71,0.13),(0.75,0.11)]
sp.ring_strip([(y*100,r*9) for y,r in tiers],30,trilobe,0.3,uscale=5)
sp2=M(); sp2.ring_strip([(75,1.0),(86,0.55),(95,0.25),(100,0.05)],12,lambda t:1,0.06)
sp.add(sp2); write('RE_Sky_Spire',np.array(sp.V),sp.F,sp.UV)
# 2 LED band tower: cylinder, slightly rounded top
bt=M(); bt.ring_strip([(0,7),(64,7),(65,6.7),(65.6,5.8),(66,0.1)],32,lambda t:1,1/8.0,uscale=2); write('RE_Sky_Bands',np.array(bt.V),bt.F,bt.UV)
# 3 curved tower: tapering, leaning crown with mast
ct=M(); prof=[(y, 7*(1-0.3*(y/80)**2)) for y in np.linspace(0,78,14)]+[(80,4.2),(81,2.5),(82,0.2)]
ct.ring_strip(prof,24,lambda t:1.0+0.35*np.cos(t)**2,1/5.0,uscale=3)
mast=M(); mast.ring_strip([(80,0.5),(98,0.08),(99,0.02)],8,lambda t:1,0.1); ct.add(mast)
V=np.array(ct.V); V[:,0]+= (np.clip(V[:,1]-50,0,None)/30)**2*1.5   # crown curves over
write('RE_Sky_Curve',V,ct.F,ct.UV)
# 4 red lattice dome: half ellipsoid
dm=M(); dm.ring_strip([(np.sin(a)*9, np.cos(a)*14) for a in np.linspace(0,np.pi/2*0.98,12)],32,lambda t:1+0.2*np.cos(t)**2,1/6.0)
write('RE_Sky_Dome',np.array(dm.V),dm.F,dm.UV)
# 4b block tower with setbacks and a lit crown band (like the dark glass block in the photo)
bk=M()
def box(o,x0,y0,z0,x1,y1,z1,ts=0.06):
    for (a,b,c,d,ax) in [((x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0),0),((x1,y0,z1),(x0,y0,z1),(x0,y1,z1),(x1,y1,z1),0),((x0,y0,z1),(x0,y0,z0),(x0,y1,z0),(x0,y1,z1),2),((x1,y0,z0),(x1,y0,z1),(x1,y1,z1),(x1,y1,z0),2),((x0,y1,z0),(x1,y1,z0),(x1,y1,z1),(x0,y1,z1),1)]:
        b0=len(o.V); o.V+=[a,b,c,d]
        w=abs((b[0]-a[0]) if ax!=2 else (b[2]-a[2])); h=abs(c[1]-b[1]) if ax!=1 else abs(z1-z0)
        o.UV+=[(0,0),(w*ts,0),(w*ts,h*ts),(0,h*ts)]
        o.F+=[(b0,b0+2,b0+1),(b0,b0+3,b0+2)]
box(bk,-9,0,-9,9,52,9); box(bk,-8,52,-8,8,60,8); box(bk,-9.6,60,-9.6,9.6,61.2,9.6); box(bk,-6,61.2,-6,6,64,6)
write('RE_Sky_Block',np.array(bk.V),bk.F,bk.UV)
# 5 frangipani tree: forked trunk + leaf rosettes at branch tips
tr=M(); lf=M()
def cyl(o,p0,p1,r0,r1,seg=7):
    p0=np.array(p0,float); p1=np.array(p1,float); d=p1-p0; L=np.linalg.norm(d); d/=L
    a=np.cross(d,[0,0,1]); a=a/np.linalg.norm(a) if np.linalg.norm(a)>1e-3 else np.array([1,0,0]); b=np.cross(d,a)
    base=len(o.V)
    for j,(p,r) in enumerate([(p0,r0),(p1,r1)]):
        for k in range(seg+1):
            th=2*np.pi*k/seg; o.V.append(tuple(p+(a*np.cos(th)+b*np.sin(th))*r)); o.UV.append((k/seg, j*L*1.5))
    for k in range(seg):
        a0=base+k; o.F+=[(a0,a0+seg+1,a0+1),(a0+1,a0+seg+1,a0+seg+2)]
r=np.random.default_rng(5)
tips=[]
def branch(p,d,r0,depth):
    L=r.uniform(0.35,0.6)*(2.2 if depth==0 else 1)
    q=np.array(p)+np.array(d)*L
    cyl(tr,p,q,r0,r0*0.75)
    if depth<4:
        for _ in range(2 if depth<3 else 3):
            nd=np.array(d)+r.normal(0,0.5,3); nd[1]=abs(nd[1])+0.4; nd/=np.linalg.norm(nd)
            branch(q,nd,r0*0.72,depth+1)
    else: tips.append(q)
branch((0,0,0),(0,1,0),0.09,0)
for t in tips:
    for k in range(9):          # leaf blades in a rosette
        ang=2*np.pi*k/7+r.uniform(-0.2,0.2); dirv=np.array([np.cos(ang),0.35,np.sin(ang)]); dirv/=np.linalg.norm(dirv)
        side=np.cross(dirv,[0,1,0]); side/=np.linalg.norm(side)
        L=r.uniform(0.38,0.55); W=L*0.32
        p0=t; p1=t+dirv*L*0.5+side*W*0.5; p2=t+dirv*L; p3=t+dirv*L*0.5-side*W*0.5
        b=len(lf.V); lf.V+= [tuple(p0),tuple(p1),tuple(p2),tuple(p3)]; lf.UV+=[(0.5,0),(1,0.5),(0.5,1),(0,0.5)]
        lf.F+=[(b,b+1,b+2),(b,b+2,b+3),(b,b+2,b+1),(b,b+3,b+2)]
write('RE_Tree_Frangipani',np.array(tr.V),tr.F+[(a,c,b) for a,b,c in tr.F],tr.UV)
write('RE_Tree_FrangipaniLeaves',np.array(lf.V),lf.F,lf.UV)
import pickle; pickle.dump({'spire':sp,'bands':bt,'curve':(V,ct.F,ct.UV),'dome':dm,'tree':tr,'leaves':lf},open('/tmp/sky65.pkl','wb'))
print('ok', len(sp.V), len(bt.V), len(V), len(dm.V), len(tr.V), len(lf.V))
