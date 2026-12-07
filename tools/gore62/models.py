import numpy as np, sys, os
from PIL import Image, ImageFilter
OUT=sys.argv[1]; TEX=sys.argv[2]
def icosphere(n):
    t=(1+5**0.5)/2
    v=[(-1,t,0),(1,t,0),(-1,-t,0),(1,-t,0),(0,-1,t),(0,1,t),(0,-1,-t),(0,1,-t),(t,0,-1),(t,0,1),(-t,0,-1),(-t,0,1)]
    f=[(0,11,5),(0,5,1),(0,1,7),(0,7,10),(0,10,11),(1,5,9),(5,11,4),(11,10,2),(10,7,6),(7,1,8),(3,9,4),(3,4,2),(3,2,6),(3,6,8),(3,8,9),(4,9,5),(2,4,11),(6,2,10),(8,6,7),(9,8,1)]
    v=[np.array(x,float)/np.linalg.norm(x) for x in v]
    for _ in range(n):
        cache={}; nf=[]
        def mid(a,b):
            k=(min(a,b),max(a,b))
            if k not in cache:
                m=(v[a]+v[b]); v.append(m/np.linalg.norm(m)); cache[k]=len(v)-1
            return cache[k]
        for a,b,c in f:
            ab,bc,ca=mid(a,b),mid(b,c),mid(c,a); nf+= [(a,ab,ca),(b,bc,ab),(c,ca,bc),(ab,bc,ca)]
        f=nf
    return np.array(v),np.array(f)
def fbm(p,seed,oct=4):
    r=np.random.default_rng(seed); out=np.zeros(len(p)); amp=1
    for o in range(oct):
        for _ in range(6):
            d=r.normal(size=3); d/=np.linalg.norm(d)
            out+=amp*np.sin(p@d*(2.2*2**o)+r.uniform(0,6.28))/6
        amp*=0.5
    return out
def write(name,v,f,uv):
    with open(os.path.join(OUT,name+'.obj'),'w') as o:
        o.write(f'# {name} - Rage Engine\n')
        for x in v: o.write(f'v {x[0]:.5f} {x[1]:.5f} {x[2]:.5f}\n')
        for x in uv: o.write(f'vt {x[0]:.4f} {x[1]:.4f}\n')
        for a,b,c in f: o.write(f'f {a+1}/{a+1} {b+1}/{b+1} {c+1}/{c+1}\n')
V0,F=icosphere(3)
meshes={}
# ---- flesh chunks: torn meat, a flat skin side on top with a fat layer under it
for i in range(1,6):
    p=V0.copy()
    sc=np.array([np.random.default_rng(i).uniform(0.9,1.4),0.75,np.random.default_rng(i+9).uniform(0.8,1.2)])
    d=1+0.32*fbm(p,i)+0.12*fbm(p*3,i+20,2)
    q=p*d[:,None]*sc
    top=q[:,1]>0.38; q[top,1]=0.38+(q[top,1]-0.38)*0.12          # skin side, flat
    q*=0.024*np.random.default_rng(i+3).uniform(0.85,1.15)
    # uv: v by height (skin band at top of texture), u by angle
    h=(p[:,1]+1)/2
    u=(np.arctan2(p[:,2],p[:,0])/(2*np.pi)+0.5)
    ext=np.abs(q[:,[0,2]]).max()+1e-6
    u=np.where(top,0.5+0.45*q[:,0]/ext,u)
    vv=np.where(top,0.935+0.055*(q[:,2]/ext), 0.05+0.8*h)
    write(f'RE_FleshChunk_{i}',q,F,np.c_[u,vv]); meshes[f'RE_FleshChunk_{i}']=(q,F,np.c_[u,vv])
# ---- bone chips: long, sharp shards with marrow at one end
for i in range(1,5):
    p=V0.copy(); r=np.random.default_rng(50+i)
    d=1+0.13*fbm(p,50+i)+0.05*fbm(p*4,60+i,2)
    q=p*d[:,None]*np.array([1.0, r.uniform(0.26,0.34), r.uniform(0.18,0.24)])
    q[:,1]*=1-0.55*np.clip(q[:,0],0,None)                              # tapers to a splintered point
    q[:,2]*=1-0.55*np.clip(q[:,0],0,None)
    q[:,0]*=1.3
    for _ in range(4):                                                  # flat, sharp break faces
        nrm=r.normal(size=3); nrm/=np.linalg.norm(nrm); off=r.uniform(0.12,0.22)*np.abs(q@nrm).max()/0.25
        dd=q@nrm-off; q[dd>0]-=np.outer(dd[dd>0],nrm)
    q*=0.018*r.uniform(0.8,1.3)
    u=(p[:,0]+1)/2; vv=(np.arctan2(p[:,2],p[:,1])/(2*np.pi)+0.5)
    write(f'RE_BoneChip_{i}',q,F,np.c_[u,vv]); meshes[f'RE_BoneChip_{i}']=(q,F,np.c_[u,vv])
# ---- textures
S=512
def vn(scale,seed,oct=5):
    r=np.random.default_rng(seed); out=np.zeros((S,S),np.float32); amp=1; t=0
    for o in range(oct):
        n=int(scale*2**o)+2; g=r.random((n,n)).astype(np.float32)
        out+=np.asarray(Image.fromarray((g*255).astype(np.uint8)).resize((S,S),Image.BICUBIC),np.float32)/255*amp; t+=amp; amp*=0.5
    return out/t
yy,xx=np.mgrid[0:S,0:S]/S
n1=vn(5,1); n2=vn(14,2); fib=0.9+0.1*np.sin((xx*3+yy*0.6)*140+vn(3,5)*40)*vn(20,6)
meat=np.stack([0.55+0.2*n2,0.06+0.05*n2,0.07+0.05*n2],-1)*fib[...,None]
fatm=(vn(9,3)>0.62).astype(np.float32); fatm=np.asarray(Image.fromarray((fatm*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2)),np.float32)/255
fat=np.stack([0.9,0.78,0.5],-1)*(0.85+0.2*n1[...,None])
img=meat*(1-fatm[...,None]*0.8)+fat*fatm[...,None]*0.8
# v (image row from bottom): skin band at top rows (v>0.9), a yellow fat layer just under it
v=1-yy
skin=np.stack([0.78,0.56,0.47],-1)*(0.9+0.15*n2[...,None])
fl=((v>0.86)&(v<=0.91))[...,None]
img=np.where(fl, fat*(0.95+0.1*n1[...,None]), img)
img=np.where((v>0.91)[...,None], skin, img)
dark=(vn(30,9)>0.75)[...,None]; img=img*np.where(dark,0.7,1.0)
Image.fromarray((np.clip(img,0,1)*255).astype(np.uint8)).save(os.path.join(TEX,'RE_FleshChunk.png'))
bone=np.stack([0.9,0.86,0.74],-1)*(0.82+0.2*vn(10,11)[...,None])
pores=(vn(40,12)>0.7)[...,None]; bone=bone*np.where(pores,0.88,1)
marrow=np.stack([0.55,0.12,0.1],-1)*(0.7+0.4*vn(20,13)[...,None])
u=xx
end=np.clip((0.22-u)/0.1,0,1)[...,None]                               # the broken end: red marrow, blood
bone=bone*(1-end)+marrow*end
blood=(vn(8,14)>0.66)[...,None]*0.5; bone=bone*(1-blood)+np.array([0.4,0.03,0.04])*blood
Image.fromarray((np.clip(bone,0,1)*255).astype(np.uint8)).save(os.path.join(TEX,'RE_BoneChip.png'))
np.save(os.path.join(OUT,'_preview.npy'),np.array([0]))
import pickle; pickle.dump(meshes,open('/tmp/meshes62.pkl','wb'))
print('ok')
