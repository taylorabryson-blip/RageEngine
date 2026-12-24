import ctypes, numpy as np, json
from PIL import Image
L=ctypes.CDLL('/home/claude/gore10/ras.so'); P=ctypes.c_void_p; F=ctypes.c_float; I=ctypes.c_int
L.draw.argtypes=[I,I,F,P,P,I,P,P,P,P,P,I,I,F,F,I]
D='/mnt/user-data/uploads/Documents/NomadHumanBehaviorOverhaul/deadeye/rdr/'
def tex(p): return np.ascontiguousarray(np.asarray(Image.open(p).convert('RGB'),np.uint8))
def body(n='drifter'):
    g=json.load(open(D+f'HumanMale_{n}.json')); a=g['garments'][0]
    return dict(V=np.array(a['verts'],np.float32),N=np.array(a['normals'],np.float32),U=np.array(a['uvs'],np.float32),T=np.array(a['tris'],np.int32),tex=tex(D+a['albedo']),spec=.06,gloss=16.),g['bones']
def norms(V,T):
    n=np.zeros_like(V); f=np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]])
    for k in range(3): np.add.at(n,T[:,k],f)
    return (n/(np.linalg.norm(n,axis=1)[:,None]+1e-12)).astype(np.float32)
def shot(meshes,eye,at,W=700,H=700,fov=30,ss=2,bg=(.028,.024,.026)):
    W*=ss;H*=ss; eye=np.array(eye,float);at=np.array(at,float); f=at-eye;f/=np.linalg.norm(f); r=np.cross([0,1,0],f);r/=np.linalg.norm(r);u=np.cross(f,r); R=np.array([r,u,f],np.float32)
    zb=np.full((H,W),1e9,np.float32); c=np.zeros((H,W,3),np.float32)+np.array(bg,np.float32); fl=H/2/np.tan(np.radians(fov/2))
    for m in meshes:
        V=np.ascontiguousarray((m['V']-eye).astype(np.float32)@R.T); N=np.ascontiguousarray(m['N'].astype(np.float32)@R.T); U=np.ascontiguousarray(m['U'],np.float32);T=np.ascontiguousarray(m['T'],np.int32);t=m['tex']
        L.draw(W,H,fl,zb.ctypes.data,c.ctypes.data,len(T),T.ctypes.data,V.ctypes.data,N.ctypes.data,U.ctypes.data,t.ctypes.data,t.shape[1],t.shape[0],m.get('spec',.1),m.get('gloss',20.),1)
    c=c.reshape(H//ss,ss,W//ss,ss,3).mean((1,3)); c=c*(1+c/6)/(1+c); 
    return Image.fromarray((np.clip(c*1.25,0,1)**(1/2.2)*255).astype(np.uint8))
