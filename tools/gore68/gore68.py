# Rage Engine 0.68 gore pack: ~50 new pieces, numpy, OBJ (v/vt/f) + textures.
import numpy as np, os, sys
from PIL import Image, ImageFilter
OUTM, OUTT = sys.argv[1], sys.argv[2]
def icosphere(n):
    t=(1+5**0.5)/2
    v=[(-1,t,0),(1,t,0),(-1,-t,0),(1,-t,0),(0,-1,t),(0,1,t),(0,-1,-t),(0,1,-t),(t,0,-1),(t,0,1),(-t,0,-1),(-t,0,1)]
    f=[(0,11,5),(0,5,1),(0,1,7),(0,7,10),(0,10,11),(1,5,9),(5,11,4),(11,10,2),(10,7,6),(7,1,8),(3,9,4),(3,4,2),(3,2,6),(3,6,8),(3,8,9),(4,9,5),(2,4,11),(6,2,10),(8,6,7),(9,8,1)]
    v=[np.array(x,float)/np.linalg.norm(x) for x in v]
    for _ in range(n):
        cache={}; nf=[]
        def mid(a,b):
            k=(min(a,b),max(a,b))
            if k not in cache: m=v[a]+v[b]; v.append(m/np.linalg.norm(m)); cache[k]=len(v)-1
            return cache[k]
        for a,b,c in f:
            ab,bc,ca=mid(a,b),mid(b,c),mid(c,a); nf+=[(a,ab,ca),(b,bc,ab),(c,ca,bc),(ab,bc,ca)]
        f=nf
    return np.array(v),f
def fbm(p,seed,oct=4):
    r=np.random.default_rng(seed); out=np.zeros(len(p)); amp=1
    for o in range(oct):
        for _ in range(6):
            d=r.normal(size=3); d/=np.linalg.norm(d); out+=amp*np.sin(p@d*(2.2*2**o)+r.uniform(0,6.28))/6
        amp*=0.5
    return out
def write(name,v,f,uv):
    with open(os.path.join(OUTM,name+'.obj'),'w') as o:
        o.write(f'# {name} - Rage Engine gore\n')
        for x in v: o.write(f'v {x[0]:.5f} {x[1]:.5f} {x[2]:.5f}\n')
        for x in uv: o.write(f'vt {x[0]:.4f} {x[1]:.4f}\n')
        for a,b,c in f: o.write(f'f {a+1}/{a+1} {b+1}/{b+1} {c+1}/{c+1}\n')
V0,F0=icosphere(3); V1,F1=icosphere(2)
made=[]
def sph_uv(p): return np.c_[np.arctan2(p[:,2],p[:,0])/(2*np.pi)+0.5,(p[:,1]+1)/2]
# ---- more flesh chunks (6..20)
for i in range(6,21):
    r=np.random.default_rng(100+i); p=V0.copy()
    sc=np.array([r.uniform(0.8,1.6),r.uniform(0.5,0.9),r.uniform(0.7,1.3)])
    d=1+r.uniform(0.2,0.45)*fbm(p,100+i)+0.12*fbm(p*3,200+i,2)
    q=p*d[:,None]*sc
    skin=r.random()<0.4
    top=(q[:,1]>0.3*sc[1]) if skin else np.zeros(len(q),bool)
    q[top,1]=0.3*sc[1]+(q[top,1]-0.3*sc[1])*0.12
    if not skin: q*= (1+0.18*np.sign(fbm(p*5,400+i,2)))[:,None]**0.5   # torn, lumpy all round
    q*=0.02*r.uniform(0.7,1.5)
    ext=np.abs(q[:,[0,2]]).max()+1e-6; u=sph_uv(p)[:,0]
    u=np.where(top,0.5+0.45*q[:,0]/ext,u); v=np.where(top,0.935+0.055*q[:,2]/ext,0.05+0.8*(p[:,1]+1)/2)
    write(f'RE_FleshChunk_{i}',q,F0,np.c_[u,v]); made.append(f'RE_FleshChunk_{i}')
# ---- more bone chips (5..14)
for i in range(5,15):
    r=np.random.default_rng(300+i); p=V1.copy()
    d=1+0.13*fbm(p,300+i)
    q=p*d[:,None]*np.array([1.0,r.uniform(0.2,0.38),r.uniform(0.15,0.26)])
    taper=np.clip(q[:,0],0,None); q[:,1]*=1-0.55*taper; q[:,2]*=1-0.55*taper; q[:,0]*=r.uniform(1.1,1.8)
    for _ in range(r.integers(3,6)):
        n=r.normal(size=3); n/=np.linalg.norm(n); off=r.uniform(0.1,0.22)*np.abs(q@n).max()/0.25
        dd=q@n-off; q[dd>0]-=np.outer(dd[dd>0],n)
    q*=0.016*r.uniform(0.8,1.5)
    write(f'RE_BoneChip_{i}',q,F1,np.c_[(p[:,0]+1)/2,np.arctan2(p[:,2],p[:,1])/(2*np.pi)+0.5]); made.append(f'RE_BoneChip_{i}')
# ---- tubes (tendons, muscle strips, gristle strands)
def tube(path,radii,seg=6,flat=1.0):
    path=np.array(path); V=[];UV=[];F=[]; a=None
    for i,(p,r) in enumerate(zip(path,radii)):
        t=path[min(i+1,len(path)-1)]-path[max(i-1,0)]; t/=np.linalg.norm(t)+1e-9
        if a is None: a=np.cross(t,[0.3,0.2,1.0]); a/=np.linalg.norm(a)
        a=a-t*(a@t); a/=np.linalg.norm(a)            # parallel transport: no twisting
        b=np.cross(t,a)
        for k in range(seg+1):
            th=2*np.pi*k/seg; V.append(p+(a*np.cos(th)*r+b*np.sin(th)*r*flat)); UV.append((k/seg,i/(len(path)-1)))
    n=seg+1
    for i in range(len(path)-1):
        for k in range(seg):
            a0=i*n+k; F+=[(a0,a0+n,a0+1),(a0+1,a0+n,a0+n+1),(a0,a0+1,a0+n),(a0+1,a0+n+1,a0+n)]   # both sides
    return np.array(V),F,np.array(UV)
def hang(r,L,curl,steps=20,wob=0.0):
    # a strand hanging under its own weight: a smooth sag with a gentle side curve
    pts=[]; side=r.normal(0,1,3); side[1]=0; side/=np.linalg.norm(side)
    bend=r.uniform(-1,1)*curl*3; sag=r.uniform(0.2,0.6)
    for k in range(steps):
        t=k/(steps-1)
        pts.append(np.array([0,0,0])+side*(np.sin(t*np.pi*0.8)*bend*L*0.3+t*sag*L*0.4)+np.array([0,-1,0])*t*L)
    return pts
for i in range(1,9):     # tendons: thin pale strands hanging from a cut, frayed tips
    r=np.random.default_rng(500+i); pts=hang(r,r.uniform(0.05,0.12),0.35)
    rad=[0.0022*(1-0.6*(k/len(pts)))*r.uniform(0.8,1.3) for k in range(len(pts))]
    V,F,UV=tube(pts,rad,5,0.6); write(f'RE_Tendon_{i}',V,F,UV); made.append(f'RE_Tendon_{i}')
for i in range(1,7):     # muscle strips: wider, flattened red strands
    r=np.random.default_rng(600+i); pts=hang(r,r.uniform(0.06,0.14),0.25)
    rad=[0.007*(1-0.5*(k/len(pts)))*r.uniform(0.8,1.3) for k in range(len(pts))]
    V,F,UV=tube(pts,rad,7,0.35); write(f'RE_MuscleStrip_{i}',V,F,UV); made.append(f'RE_MuscleStrip_{i}')
for i in range(1,5):     # blood vessels: dark red hollow-looking tubes
    r=np.random.default_rng(650+i); pts=hang(r,r.uniform(0.04,0.08),0.3,10)
    V,F,UV=tube(pts,[0.0035]*len(pts),8,1.0); write(f'RE_Vessel_{i}',V,F,UV); made.append(f'RE_Vessel_{i}')
# ---- skin flaps: thin curled sheets, skin one side
for i in range(1,7):
    r=np.random.default_rng(700+i); N=10; V=[];UV=[];F=[]
    W=r.uniform(0.03,0.06); L=r.uniform(0.03,0.07); curl=r.uniform(0.5,2.2)
    for a in range(N+1):
        for b in range(N+1):
            u=a/N; v=b/N; edge=0.008*np.sin(u*np.pi*r.integers(3,7))*(v>0.85)
            ang=v*curl; x=(u-0.5)*W*(1-0.25*v); y=-np.sin(ang)*L/curl*1.0; z=(1-np.cos(ang))*L/curl+edge
            V.append((x+r.normal(0,0.0007),y,z)); UV.append((u, 0.55+0.4*v))
    for a in range(N):
        for b in range(N):
            i0=a*(N+1)+b; F+=[(i0,i0+N+1,i0+1),(i0+1,i0+N+1,i0+N+2),(i0,i0+1,i0+N+1),(i0+1,i0+N+2,i0+N+1)]
    write(f'RE_SkinFlap_{i}',np.array(V),F,np.array(UV)); made.append(f'RE_SkinFlap_{i}')
# ---- fat globs and gristle
for i in range(1,5):
    r=np.random.default_rng(800+i); p=V1.copy(); q=p*(1+0.25*fbm(p,800+i))[:,None]*np.array([1,0.7,0.9])*0.012*r.uniform(0.8,1.5)
    write(f'RE_FatGlob_{i}',q,F1,sph_uv(p)); made.append(f'RE_FatGlob_{i}')
for i in range(1,5):
    r=np.random.default_rng(850+i); p=V1.copy(); q=p*(1+0.35*fbm(p,850+i))[:,None]*np.array([1.6,0.45,0.7])*0.01*r.uniform(0.8,1.4)
    write(f'RE_Gristle_{i}',q,F1,sph_uv(p)); made.append(f'RE_Gristle_{i}')
# ---- textures
S=512
def vn(scale,seed,oct=5):
    r=np.random.default_rng(seed); out=np.zeros((S,S),np.float32); amp=1; t=0
    for o in range(oct):
        n=int(scale*2**o)+2; g=r.random((n,n)).astype(np.float32)
        out+=np.asarray(Image.fromarray((g*255).astype(np.uint8)).resize((S,S),Image.BICUBIC),np.float32)/255*amp; t+=amp; amp*=0.5
    return out/t
def save(n,a): Image.fromarray((np.clip(a,0,1)*255).astype(np.uint8)).save(os.path.join(OUTT,n+'.png'))
yy,xx=np.mgrid[0:S,0:S]/S
n1=vn(6,1); n2=vn(24,2)
fib=0.8+0.2*np.abs(np.sin(xx*220+n1*8))
save('RE_Tendon',np.stack([0.86+0.08*n2,0.74+0.08*n2,0.68+0.08*n2],-1)*fib[...,None]*np.where((vn(14,3)>0.7)[...,None],np.array([1,0.6,0.6]),1))
save('RE_MuscleStrip',np.stack([0.5+0.2*n2,0.05+0.04*n2,0.06+0.04*n2],-1)*(0.75+0.25*np.abs(np.sin(xx*160+n1*5)))[...,None])
save('RE_Vessel',np.stack([0.35+0.15*n2,0.03+0.02*n2,0.06+0.03*n2],-1))
skin=np.stack([0.78,0.57,0.48],-1)*(0.9+0.15*n2[...,None]); raw=np.stack([0.6+0.2*n2,0.08+0.05*n2,0.09+0.05*n2],-1)
v=1-yy; save('RE_SkinFlap',np.where((xx>0.5)[...,None],skin,raw)*np.where((np.abs(xx-0.5)<0.02)[...,None],np.array([0.95,0.85,0.55]),1))
save('RE_FatGlob',np.stack([0.95,0.82,0.5],-1)*(0.85+0.2*vn(10,5)[...,None]))
save('RE_Gristle',np.stack([0.9,0.84,0.8],-1)*(0.8+0.25*vn(18,6)[...,None])*np.where((vn(9,7)>0.65)[...,None],np.array([0.9,0.5,0.5]),1))
print(len(made),'new models')
import json; json.dump(made,open('/tmp/gore68_made.json','w'))
