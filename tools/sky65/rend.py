import numpy as np
from PIL import Image
def load(name):
    V=[];UV=[];F=[]
    for l in open(f'm/{name}.obj'):
        p=l.split()
        if not p: continue
        if p[0]=='v': V.append(list(map(float,p[1:4])))
        elif p[0]=='vt': UV.append(list(map(float,p[1:3])))
        elif p[0]=='f': F.append([int(x.split('/')[0])-1 for x in p[1:4]])
    return np.array(V),np.array(UV),np.array(F)
def tex(n): return np.asarray(Image.open(f't/{n}.png').convert('RGB'),np.float32)/255
W,H=1400,900
img=np.zeros((H,W,3),np.float32)
yy=np.linspace(0,1,H)[:,None,None]; img+=np.array([0.02,0.025,0.05])*(1-yy)+np.array([0.08,0.06,0.07])*yy
Z=np.full((H,W),1e9)
cam=np.array([0,25,-260.0]); f=900
def draw(name,texn,pos,scale,glow=1.0,tile=(1,1),yaw=0):
    V,UV,F=load(name); T=tex(texn)
    c,s=np.cos(yaw),np.sin(yaw); R=np.array([[c,0,s],[0,1,0],[-s,0,c]])
    P=(V*scale)@R.T+np.array(pos)
    L=np.array([0.3,0.5,-0.8]); L/=np.linalg.norm(L)
    for tri in F:
        p=P[tri]; n=np.cross(p[1]-p[0],p[2]-p[0]); nn=np.linalg.norm(n)
        if nn==0: continue
        n/=nn
        rel=p-cam
        if (rel[:,2]<=1).any(): continue
        sx=W/2+f*rel[:,0]/rel[:,2]; sy=H*0.62-f*rel[:,1]/rel[:,2]
        x0,x1=int(max(0,np.floor(sx.min()))),int(min(W-1,np.ceil(sx.max()))); y0,y1=int(max(0,np.floor(sy.min()))),int(min(H-1,np.ceil(sy.max())))
        if x1<x0 or y1<y0: continue
        ys,xs=np.mgrid[y0:y1+1,x0:x1+1]
        d=(sy[1]-sy[2])*(sx[0]-sx[2])+(sx[2]-sx[1])*(sy[0]-sy[2])
        if abs(d)<1e-9: continue
        l0=((sy[1]-sy[2])*(xs-sx[2])+(sx[2]-sx[1])*(ys-sy[2]))/d; l1=((sy[2]-sy[0])*(xs-sx[2])+(sx[0]-sx[2])*(ys-sy[2]))/d; l2=1-l0-l1
        m=(l0>=0)&(l1>=0)&(l2>=0)
        if not m.any(): continue
        z=l0*rel[0,2]+l1*rel[1,2]+l2*rel[2,2]
        uv=UV[tri]; u=(l0*uv[0,0]+l1*uv[1,0]+l2*uv[2,0])*tile[0]; v=(l0*uv[0,1]+l1*uv[1,1]+l2*uv[2,1])*tile[1]
        tx=((u%1)*(T.shape[1]-1)).astype(int); ty=((1-(v%1))*(T.shape[0]-1)).astype(int)
        col=T[ty,tx]
        sh=0.35+0.45*abs(n@L)
        col=col*sh*0.6+col*glow*0.55
        sel=m&(z<Z[ys,xs]); Z[ys[sel],xs[sel]]=z[sel]; img[ys[sel],xs[sel]]=col[sel]
# skyline
draw('RE_Sky_Spire','tower_spire',(0,-20,120),2.6,1.0)
draw('RE_Sky_Bands','tower_bands',(-95,-20,60),1.6,1.2)
draw('RE_Sky_Curve','tower_curve',(110,-20,90),1.5,1.0)
draw('RE_Sky_Block','tower_night2',(60,-20,20),1.6,1.0)
draw('RE_Sky_Block','tower_night',(-150,-20,140),2.0,1.0,yaw=0.5)
draw('RE_Sky_Dome','dome_red',(-55,-20,10),1.6,1.3)
draw('RE_Tree_Frangipani','bark_grey',(-14,-2,-200),5,0.3)
draw('RE_Tree_FrangipaniLeaves','leaf_frangipani',(-14,-2,-200),5,0.5)
draw('RE_Tree_Frangipani','bark_grey',(16,-2,-195),5,0.3,yaw=1.3)
draw('RE_Tree_FrangipaniLeaves','leaf_frangipani',(16,-2,-195),5,0.5,yaw=1.3)
Image.fromarray((np.clip(img,0,1)*255).astype(np.uint8)).save('skyline_preview.png')
