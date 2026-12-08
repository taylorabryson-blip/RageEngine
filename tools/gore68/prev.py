import numpy as np, json, math
from PIL import Image, ImageDraw, ImageFont
made=json.load(open('/tmp/gore68_made.json'))
texmap={'RE_FleshChunk':'/home/claude/rageengine/mod/RageEngine/Textures/RE_FleshChunk.png','RE_BoneChip':'/home/claude/rageengine/mod/RageEngine/Textures/RE_BoneChip.png'}
def tx(name):
    k=name.rsplit('_',1)[0]; p=texmap.get(k,f't/{k}.png'); return np.asarray(Image.open(p).convert('RGB'),np.float32)/255
def load(n):
    V=[];UV=[];F=[]
    for l in open(f'm/{n}.obj'):
        p=l.split()
        if not p: continue
        if p[0]=='v': V.append(list(map(float,p[1:4])))
        elif p[0]=='vt': UV.append(list(map(float,p[1:3])))
        elif p[0]=='f': F.append([int(x.split('/')[0])-1 for x in p[1:4]])
    return np.array(V),np.array(UV),F
def render(n,W=200):
    V,UV,F=load(n); T=tx(n); a,b=0.6,0.7
    R=np.array([[math.cos(b),0,math.sin(b)],[0,1,0],[-math.sin(b),0,math.cos(b)]])@np.array([[1,0,0],[0,math.cos(a),-math.sin(a)],[0,math.sin(a),math.cos(a)]])
    P=(V-V.mean(0))@R.T; sc=0.8*W/(2*np.abs(P[:,:2]).max()+1e-9)
    img=np.zeros((W,W,3),np.float32)+0.16; Z=np.full((W,W),-1e9); L=np.array([0.4,0.7,0.6]); L/=np.linalg.norm(L); H=(L+np.array([0,0,1])); H/=np.linalg.norm(H)
    for tri in F:
        p=P[tri]; nrm=np.cross(p[1]-p[0],p[2]-p[0]); nn=np.linalg.norm(nrm)
        if nn==0: continue
        nrm/=nn; sh=0.3+0.7*abs(nrm@L); spec=abs(nrm@H)**25*0.4
        sx=p[:,0]*sc+W/2; sy=-p[:,1]*sc+W/2
        x0,x1=int(max(0,sx.min())),int(min(W-1,sx.max()+1)); y0,y1=int(max(0,sy.min())),int(min(W-1,sy.max()+1))
        ys,xs=np.mgrid[y0:y1+1,x0:x1+1]; d=(sy[1]-sy[2])*(sx[0]-sx[2])+(sx[2]-sx[1])*(sy[0]-sy[2])
        if abs(d)<1e-9: continue
        l0=((sy[1]-sy[2])*(xs-sx[2])+(sx[2]-sx[1])*(ys-sy[2]))/d; l1=((sy[2]-sy[0])*(xs-sx[2])+(sx[0]-sx[2])*(ys-sy[2]))/d; l2=1-l0-l1
        m=(l0>=0)&(l1>=0)&(l2>=0); z=l0*p[0,2]+l1*p[1,2]+l2*p[2,2]; uv=UV[tri]
        u=l0*uv[0,0]+l1*uv[1,0]+l2*uv[2,0]; v=l0*uv[0,1]+l1*uv[1,1]+l2*uv[2,1]
        c=T[np.clip(((1-v%1)*(T.shape[0]-1)).astype(int),0,T.shape[0]-1),np.clip(((u%1)*(T.shape[1]-1)).astype(int),0,T.shape[1]-1)]*sh+spec
        sel=m&(z>Z[ys,xs]); Z[ys[sel],xs[sel]]=z[sel]; img[ys[sel],xs[sel]]=c[sel]
    return Image.fromarray((np.clip(img,0,1)*255).astype(np.uint8))
cols=10; W=200
sheet=Image.new('RGB',(cols*(W+8)+8,((len(made)+cols-1)//cols)*(W+8)+8+60),(26,27,30))
d=ImageDraw.Draw(sheet); F=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',30)
d.text((10,14),f'Rage Engine 0.68 gore pack - {len(made)} new pieces',font=F,fill=(235,235,235))
for i,n in enumerate(made): sheet.paste(render(n),(8+(i%cols)*(W+8),68+(i//cols)*(W+8)))
sheet.save('/mnt/user-data/outputs/gore_pack_068.png')
