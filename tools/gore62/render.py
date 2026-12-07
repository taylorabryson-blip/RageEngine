import numpy as np, pickle
from PIL import Image
meshes=pickle.load(open('/tmp/meshes62.pkl','rb'))
texs={'RE_FleshChunk':np.asarray(Image.open('tex/RE_FleshChunk.png'),np.float32)/255,'RE_BoneChip':np.asarray(Image.open('tex/RE_BoneChip.png'),np.float32)/255}
W,H=300,300
def render(name,rot):
    v,f,uv=meshes[name]; tex=texs[name.rsplit('_',1)[0]]
    v=v-v.mean(0); v=v@rot.T; sc=0.75*W/ (2*np.abs(v[:,:2]).max())
    img=np.zeros((H,W,3),np.float32)+np.array([0.16,0.17,0.19]); z=np.full((H,W),-1e9)
    L=np.array([0.4,0.7,0.6]); L/=np.linalg.norm(L)
    for a,b,c in f:
        p=v[[a,b,c]]; n=np.cross(p[1]-p[0],p[2]-p[0]); nn=np.linalg.norm(n)
        if nn==0 or n[2]<=0: continue
        n/=nn; sh=0.25+0.75*max(0,n@L)
        spec=max(0,n@ (L+np.array([0,0,1]))/np.linalg.norm(L+np.array([0,0,1])))**30*0.35
        P=np.c_[p[:,0]*sc+W/2, -p[:,1]*sc+H/2]
        x0,y0=np.floor(P.min(0)).astype(int); x1,y1=np.ceil(P.max(0)).astype(int)
        x0=max(x0,0);y0=max(y0,0);x1=min(x1,W-1);y1=min(y1,H-1)
        if x1<x0 or y1<y0: continue
        ys,xs=np.mgrid[y0:y1+1,x0:x1+1]
        d=(P[1,1]-P[2,1])*(P[0,0]-P[2,0])+(P[2,0]-P[1,0])*(P[0,1]-P[2,1])
        if abs(d)<1e-9: continue
        l0=((P[1,1]-P[2,1])*(xs-P[2,0])+(P[2,0]-P[1,0])*(ys-P[2,1]))/d
        l1=((P[2,1]-P[0,1])*(xs-P[2,0])+(P[0,0]-P[2,0])*(ys-P[2,1]))/d
        l2=1-l0-l1; m=(l0>=0)&(l1>=0)&(l2>=0)
        if not m.any(): continue
        zz=l0*p[0,2]+l1*p[1,2]+l2*p[2,2]
        t=uv[[a,b,c]]; tu=l0*t[0,0]+l1*t[1,0]+l2*t[2,0]; tv=l0*t[0,1]+l1*t[1,1]+l2*t[2,1]
        tx=np.clip((tu*(tex.shape[1]-1)).astype(int),0,tex.shape[1]-1); ty=np.clip(((1-tv)*(tex.shape[0]-1)).astype(int),0,tex.shape[0]-1)
        col=tex[ty,tx,:3]*sh+spec
        sel=m&(zz>z[ys,xs])
        z[ys[sel],xs[sel]]=zz[sel]; img[ys[sel],xs[sel]]=col[sel]
    return Image.fromarray((np.clip(img,0,1)*255).astype(np.uint8))
def R(ax,ay):
    cx,sx=np.cos(ax),np.sin(ax); cy,sy=np.cos(ay),np.sin(ay)
    return np.array([[cy,0,sy],[0,1,0],[-sy,0,cy]])@np.array([[1,0,0],[0,cx,-sx],[0,sx,cx]])
names=[f'RE_FleshChunk_{i}' for i in range(1,6)]+[f'RE_BoneChip_{i}' for i in range(1,5)]
sheet=Image.new('RGB',(5*310+10,2*310+10),(40,42,46))
for k,n in enumerate(names):
    im=render(n,R(0.6,0.5+k))
    sheet.paste(im,(10+(k%5)*310,10+(k//5)*310))
sheet.save('models_preview.png')
