import numpy as np, math, sys, os
from PIL import Image, ImageDraw, ImageFont
MOD='/home/claude/rageengine/mod/RageEngine/'
TEX={}
def tex(n):
    if n not in TEX:
        p=MOD+'Textures/Map/'+n+'.png'
        TEX[n]=np.asarray(Image.open(p).convert('RGB').resize((128,128)),np.float32)/255 if os.path.exists(p) else np.full((4,4,3),0.5,np.float32)
    return TEX[n]
def loadobj(name):
    V=[];UV=[];F=[]
    for l in open(MOD+'Models/'+name+'.obj'):
        p=l.split()
        if not p: continue
        if p[0]=='v': V.append(list(map(float,p[1:4])))
        elif p[0]=='vt': UV.append(list(map(float,p[1:3])))
        elif p[0]=='f': F.append([int(x.split('/')[0])-1 for x in p[1:4]])
    return np.array(V),np.array(UV),np.array(F)
tris=[]   # (P3x3, UV3x2, texname, glow, alpha)
def addbox(mat,mn,mx,uvs,alpha=1.0):
    x0,y0,z0=mn; x1,y1,z1=mx
    faces=[((x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0),'xy'),((x1,y0,z1),(x0,y0,z1),(x0,y1,z1),(x1,y1,z1),'xy'),
           ((x0,y0,z1),(x0,y0,z0),(x0,y1,z0),(x0,y1,z1),'zy'),((x1,y0,z0),(x1,y0,z1),(x1,y1,z1),(x1,y1,z0),'zy'),
           ((x0,y1,z0),(x1,y1,z0),(x1,y1,z1),(x0,y1,z1),'xz'),((x0,y0,z1),(x1,y0,z1),(x1,y0,z0),(x0,y0,z0),'xz')]
    s=max(uvs,0.05)
    for a,b,c,d,pl in faces:
        P=np.array([a,b,c,d],float)
        if pl=='xy': uv=P[:,[0,1]]*s
        elif pl=='zy': uv=P[:,[2,1]]*s
        else: uv=P[:,[0,2]]*s
        tris.append((P[[0,1,2]],uv[[0,1,2]],mat,0,alpha)); tris.append((P[[0,2,3]],uv[[0,2,3]],mat,0,alpha))
def addmesh(name,texn,pos,yaw,sc,glow):
    V,UV,F=loadobj(name); c,s_=math.cos(math.radians(yaw)),math.sin(math.radians(yaw))
    R=np.array([[c,0,s_],[0,1,0],[-s_,0,c]]); P=(V*sc)@R.T+np.array(pos)
    for f in F: tris.append((P[f],UV[f],texn,glow,1.0))
props={'stool':[('steel',(-0.18,0,-0.18),(0.18,0.75,0.18))],'table':[('table_top',(-0.45,0.72,-0.45),(0.45,0.76,0.45)),('steel',(-0.05,0,-0.05),(0.05,0.72,0.05))],
       'chair':[('leather',(-0.22,0.42,-0.22),(0.22,0.47,0.22)),('leather',(-0.22,0.47,0.18),(0.22,0.95,0.22))],'trash':[('trash_gray',(-0.2,0,-0.2),(0.2,0.7,0.2))],'crate':[('crate_wood',(-0.3,0,-0.3),(0.3,0.6,0.3))]}
lights=[]
for l in open(MOD+'Maps/Skybar.txt'):
    p=l.split()
    if not p or p[0].startswith('#'): continue
    try:
        if p[0]=='B' and p[1]!='none': addbox(p[1],tuple(map(float,p[2:5])),tuple(map(float,p[5:8])),float(p[8]))
        elif p[0]=='G': addbox('glass',tuple(map(float,p[1:4])),tuple(map(float,p[4:7])),1,0.25)
        elif p[0]=='M': addmesh(p[1],p[2],tuple(map(float,p[3:6])),float(p[6]),float(p[7]),float(p[8]))
        elif p[0]=='P':
            x,y,z,yaw=map(float,p[2:6])
            for mat,a,b in props.get(p[1],[('steel',(-0.2,0,-0.2),(0.2,0.8,0.2))]): addbox(mat,(x+a[0],y+a[1],z+a[2]),(x+b[0],y+b[1],z+b[2]),2)
        elif p[0]=='L': lights.append((np.array(list(map(float,p[1:4]))),np.array(list(map(float,p[4:7]))),float(p[7]),float(p[8])))
    except Exception as e: pass
print(len(tris),'tris',len(lights),'lights')
def render(name,eye,target,fov=70,W=960,H=600,title=''):
    eye=np.array(eye,float); fw=np.array(target,float)-eye; fw/=np.linalg.norm(fw)
    rt=np.cross([0,1,0],fw); rt/=np.linalg.norm(rt); up=np.cross(fw,rt)
    f=(W/2)/math.tan(math.radians(fov/2))
    img=np.zeros((H,W,3),np.float32); yy=np.linspace(0,1,H)[:,None]
    img[:]=(np.array([0.42,0.58,0.78])*(1-yy)+np.array([0.75,0.8,0.85])*yy)[:,None,:]   # the game's day sky (Arena)
    Z=np.full((H,W),1e9); L=np.array([0.4,0.8,0.3]); L/=np.linalg.norm(L)
    order=[]
    for P,UV,tn,glow,alpha in tris:
        rel=(P-eye)@np.stack([rt,up,fw],1)
        if (rel[:,2]<0.1).all(): continue
        if (rel[:,2]<0.1).any():   # clip against the near plane
            poly=[(rel[i],UV[i]) for i in range(3)]; out=[]
            for i in range(3):
                (a,ua),(b,ub)=poly[i],poly[(i+1)%3]
                ain,bin_=a[2]>=0.1,b[2]>=0.1
                if ain: out.append((a,ua))
                if ain!=bin_:
                    t=(0.1-a[2])/(b[2]-a[2]); out.append((a+(b-a)*t, ua+(ub-ua)*t))
            for k in range(1,len(out)-1):
                order.append((np.array([out[0][0],out[k][0],out[k+1][0]]),P,np.array([out[0][1],out[k][1],out[k+1][1]]),tn,glow,alpha))
            continue
        order.append((rel,P,UV,tn,glow,alpha))
    order.sort(key=lambda t: t[5]<1)   # opaque first
    for rel,P,UV,tn,glow,alpha in order:
        sx=W/2+f*rel[:,0]/rel[:,2]; sy=H/2-f*rel[:,1]/rel[:,2]
        if sx.max()<0 or sx.min()>=W or sy.max()<0 or sy.min()>=H: continue
        x0,x1=int(max(0,math.floor(sx.min()))),int(min(W-1,math.ceil(sx.max()))); y0,y1=int(max(0,math.floor(sy.min()))),int(min(H-1,math.ceil(sy.max())))
        if (x1-x0)*(y1-y0)>W*H*2: continue
        ys,xs=np.mgrid[y0:y1+1,x0:x1+1]
        d=(sy[1]-sy[2])*(sx[0]-sx[2])+(sx[2]-sx[1])*(sy[0]-sy[2])
        if abs(d)<1e-9: continue
        l0=((sy[1]-sy[2])*(xs-sx[2])+(sx[2]-sx[1])*(ys-sy[2]))/d; l1=((sy[2]-sy[0])*(xs-sx[2])+(sx[0]-sx[2])*(ys-sy[2]))/d; l2=1-l0-l1
        m=(l0>=0)&(l1>=0)&(l2>=0)
        if not m.any(): continue
        iz=l0/rel[0,2]+l1/rel[1,2]+l2/rel[2,2]; z=1/iz
        u=(l0*UV[0,0]/rel[0,2]+l1*UV[1,0]/rel[1,2]+l2*UV[2,0]/rel[2,2])*z; v=(l0*UV[0,1]/rel[0,2]+l1*UV[1,1]/rel[1,2]+l2*UV[2,1]/rel[2,2])*z
        T=tex(tn); tx=((u%1)*(T.shape[1]-1)).astype(int); ty=((1-(v%1))*(T.shape[0]-1)).astype(int)
        col=T[ty,tx]
        n=np.cross(P[1]-P[0],P[2]-P[0]); nn=np.linalg.norm(n); n=n/nn if nn else n
        sh=0.45+0.55*abs(n@L)
        # nearby map lights (warm pools)
        cen=P.mean(0); add=np.zeros(3)
        for lp,lc,rng,inten in lights:
            dd=np.linalg.norm(cen-lp)
            if dd<rng: add+=lc*inten*0.35*(1-dd/rng)**2
        col=col*(sh+add)+col*glow*0.4
        sel=m&(z<Z[ys,xs])
        if alpha<1: img[ys[sel],xs[sel]]=img[ys[sel],xs[sel]]*(1-alpha)+col[sel]*alpha
        else: Z[ys[sel],xs[sel]]=z[sel]; img[ys[sel],xs[sel]]=col[sel]
    im=Image.fromarray((np.clip(img,0,1)*255).astype(np.uint8))
    d=ImageDraw.Draw(im); F=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',26)
    d.rectangle([0,0,W,46],fill=(0,0,0)); d.text((16,9),title,font=F,fill=(240,240,240))
    im.save(name); print('saved',name)
views=[
 ('01_overhead.png',(15,45,12),(15,0,12.01),60,'Overhead - the whole rooftop'),
 ('02_exterior_SW.png',(-18,14,-18),(15,1,12),60,'Outside - south-west corner'),
 ('03_exterior_SE.png',(52,14,-16),(15,1,12),60,'Outside - south-east, terrace side'),
 ('04_exterior_NE.png',(50,16,44),(15,1,12),60,'Outside - north-east'),
 ('05_exterior_NW.png',(-20,16,44),(15,1,12),60,'Outside - north-west'),
 ('06_start_view.png',(5,1.7,20.5),(5,1.5,10),75,'Where you start - looking into the bar'),
 ('07_bar_counter.png',(14,1.7,11),(6,1.2,5.5),75,'The bar counter and stools'),
 ('08_lounge_south_windows.png',(15,1.7,14),(15,1.2,0),80,'The lounge - south windows'),
 ('09_lounge_west.png',(22,1.7,10),(0,1.4,10),80,'The lounge - west side'),
 ('10_pool_corner.png',(16,1.7,6),(23,1,11),75,'Pool table corner'),
 ('11_back_area.png',(15,1.7,8),(15,1.4,23),80,'Back of the room - entrance, elevators, restrooms'),
 ('12_terrace.png',(31,1.7,15.5),(34,0.8,3),75,'The terrace'),
 ('13_terrace_out.png',(33,1.7,9),(60,0,-40),75,'From the terrace - the skyline'),
 ('14_roof_helipad.png',(4,5.4,2),(12,3.7,10),75,'The roof and helipad'),
 ('15_skyline_south.png',(15,1.7,1),(15,30,-400),75,'Out the south windows - the skyline'),
 ('16_skyline_west.png',(1,1.7,10),(-400,40,-60),75,'Out the west windows - the skyline'),
]
for v in views: render(v[0],v[1],v[2],v[3],title=v[4])
