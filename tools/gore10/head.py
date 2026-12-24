# stand-in head (about game density) for testing the cut: y up, faces +z, skull base at origin-ish
import numpy as np, sys
from skimage import measure
sys.path.insert(0,'/home/claude/gore10')
def ell(P,c,r):
    q=(P-np.array(c))/np.array(r); k=np.linalg.norm(q,axis=-1); return (k-1)*min(r)
def smin(a,b,k): h=np.clip(.5+.5*(b-a)/k,0,1); return b*(1-h)+a*h-k*h*(1-h)
def smax(a,b,k): return -smin(-a,-b,k)
def sdf(P):
    X=P.copy(); X[...,0]=np.abs(X[...,0])
    d=ell(P,(0,.115,-.008),(.077,.092,.098)); d=smin(d,ell(P,(0,.05,.035),(.058,.075,.062)),.03); d=smin(d,ell(P,(0,-.012,.068),(.027,.02,.022)),.025)
    d=smin(d,ell(X,(.043,.055,.055),(.024,.02,.026)),.02); d=smin(d,ell(X,(.028,.103,.079),(.03,.009,.013)),.014)
    d=smax(d,-ell(X,(.033,.083,.1),(.017,.012,.016)),.012); d=smin(d,ell(X,(.033,.083,.077),(.0135,.0125,.0125)),.003)
    d=smin(d,ell(P,(0,.068,.099),(.009,.028,.013)),.01); d=smin(d,ell(P,(0,.049,.108),(.013,.009,.012)),.007); d=smin(d,ell(X,(.013,.046,.1),(.007,.006,.009)),.005)
    d=smin(d,ell(P,(0,.021,.088),(.024,.0055,.011)),.004); d=smin(d,ell(P,(0,.011,.087),(.02,.006,.011)),.004)
    e=ell(X,(.081,.075,-.012),(.007,.031,.019)); e=smax(e,-ell(X,(.092,.077,-.006),(.012,.02,.011)),.004); d=smin(d,e,.006)
    n=np.maximum(np.hypot(P[...,0],P[...,2]+.02+.15*(P[...,1]+.05))-.056,np.abs(P[...,1]+.045)-.055); return smin(d,n,.025)
def make(n=4200):
    s=.0035; g=[np.arange(a,b,s) for a,b in((-.1,.1),(-.12,.22),(-.12,.13))]; P=np.stack(np.meshgrid(*g,indexing='ij'),-1)
    v,f,_,_=measure.marching_cubes(sdf(P),0,spacing=(s,)*3); v+=[g[0][0],g[1][0],g[2][0]]
    # cluster decimate to game density
    q=np.round(v/.0068+.37).astype(int); _,ix=np.unique(q,axis=0,return_inverse=True); ix=ix.ravel(); m=ix.max()+1; c=np.zeros((m,3)); w=np.bincount(ix,minlength=m); np.add.at(c,ix,v); c/=w[:,None]
    f=ix[f]; f=f[(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,0]!=f[:,2])]; _,k=np.unique(np.sort(f,1),axis=0,return_index=True); f=f[np.sort(k)]
    # snap to surface
    for _ in range(3):
        e=1e-3; g0=sdf(c); G=np.stack([sdf(c+np.eye(3)[i]*e)-g0 for i in range(3)],1)/e; c-=G*g0[:,None]*.8
    # outward winding
    if np.einsum('ij,ij->i',np.cross(c[f[:,1]]-c[f[:,0]],c[f[:,2]]-c[f[:,0]]),c[f].mean(1)-[0,.08,0]).sum()<0: f=f[:,::-1]
    return c.astype(np.float32),f.astype(np.int32)
def skin(v):
    """512 skin texture mapped by simple cylindrical uv"""
    import cv2
    u=np.arctan2(v[:,0],v[:,2]+.02)/(2*np.pi)+.5; t=(v[:,1]+.12)/.36; H=1024; rng=np.random.default_rng(1)
    uu,tt=np.meshgrid((np.arange(H)+.5)/H,1-(np.arange(H)+.5)/H); a=(uu-.5)*2*np.pi; y=tt*.36-.12
    im=np.ones((H,H,3))*[.70,.50,.39]; nz=lambda s:cv2.GaussianBlur(rng.normal(size=(H,H)),(0,0),s)*s*2.2
    im*=(1+.05*nz(25)+.03*nz(3))[...,None]
    def blob(ac,yc,ra,ry): return np.exp(-(((a-ac)/ra)**2+((y-yc)/ry)**2))
    im-=(blob(0,.016,.23,.010))[...,None]*[.10,.20,.16]
    for s in(-1,1): im-=(blob(s*.33,.083,.16,.012))[...,None]*[.10,.12,.1]; im-=np.clip(blob(s*.32,.107,.2,.006)*1.6,0,1)[...,None]*[.45,.36,.28]
    hair=1/(1+np.exp(-((y-.125-.035*np.cos(a*1.1)*(np.abs(a)<1.4)+.055*(np.abs(a)>1.5)+.004*nz(4))/.004))); hair*=1; h=np.array([.10,.065,.045])[None,None]*(1+.5*nz(1.5))[...,None]; im=im*(1-hair[...,None])+h*hair[...,None]
    beard=np.clip(1/(1+np.exp((y-.028+.0*a)/.006))*(np.abs(a)<1.6)*(y>-.03)*.35,0,1); im*=(1-.45*beard)[...,None]
    return np.stack([u,t],1).astype(np.float32),np.ascontiguousarray((np.clip(im,0,1)*255).astype(np.uint8))
def head(off=(0,1.79,-.02)):
    from view import norms
    v,f=make(); u,t=skin(v)
    # seam: duplicate verts for triangles crossing u wrap
    tu=u[f][:,:,0]; bad=np.where(np.ptp(tu,axis=1)>.5)[0]; V=[v];U=[u]; n=len(v); mp={}; f=f.copy(); ev=[];eu=[]
    for k in bad:
        for j in range(3):
            i=f[k,j]
            if u[i,0]<.5:
                if i not in mp: mp[i]=n+len(ev); ev.append(v[i]); eu.append([u[i,0]+1,u[i,1]])
                f[k,j]=mp[i]
    N=norms(v,make.__globals__['np'].array(f)*0+0) if False else None
    N0=np.zeros_like(v); orig=np.concatenate([np.arange(n),np.array(list(mp.keys()),int)]); fo=orig[f]; N0=norms(v,fo)
    V=np.vstack([v]+([np.array(ev)] if ev else [])); U=np.vstack([u]+([np.array(eu)] if eu else []))
    return dict(V=(V+np.array(off)).astype(np.float32),N=N0[orig],U=U.astype(np.float32),T=f,tex=t,spec=.12,gloss=14.)
if __name__=='__main__':
    from view import *
    h=head(); print(len(h['V']),len(h['T'])); b,_=body(); keep=b['V'][b['T']][:,:,1].max(1)<1.86; b['T']=b['T'][keep]
    s=Image.new('RGB',(1400,700)); s.paste(shot([b,h],(.35,1.93,1.0),(0,1.86,0),fov=28),(0,0)); s.paste(shot([b,h],(-1.0,1.95,.35),(0,1.86,0),fov=28),(700,0)); s.save('/home/claude/gore10/a.png')
