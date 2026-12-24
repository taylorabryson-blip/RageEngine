# neck stump (meat) and the spine that stands out of it. Local axes: +y out of the neck, +z = front of him. Unit: metres, neck radius .055
import numpy as np, sys
sys.path.insert(0,'/home/claude/gore10'); from head import ell,smin,smax; from crater import vnoise; from skimage import measure
MD='/home/claude/rageengine/mod/RageEngine/Models/'
def save(n,V,U,T):
    with open(MD+n+'.obj','w') as f:
        for v in V: f.write('v %.5f %.5f %.5f\n'%tuple(v))
        for u in U: f.write('vt %.4f %.4f\n'%tuple(u))
        for a,b,c in T+1: f.write(f'f {a}/{a} {b}/{b} {c}/{c}\n')
def stump(R=.055,n=56):
    rows=[(0,1.03,-.016),(.03,1.0,-.004),(.07,.94,.0025),(.13,.87,.0035),(.22,.78,.005),(.34,.66,.007),(.48,.52,.008),(.62,.38,.007),(.76,.24,.006),(.88,.12,.005),(1,0,.005)]
    V=[];U=[];T=[]
    for v,r,y in rows:
        for i in range(n+1):
            a=2*np.pi*(i%n)/n; c,s=np.cos(a),np.sin(a); k=vnoise(np.array([c*2.6+9,s*2.6,1.]),4)
            tear=(.006*k+.003*vnoise(np.array([c*7,s*7,2.]),6)) if .02<v<.2 else 0
            x,z=c*r*R,s*r*R; yy=y+tear+(.0045*vnoise(np.array([x*70+3,.2,z*70]),8) if .1<v<1 else 0)
            d=np.hypot(x/1.,(z-.47*R)/.8)/R
            if d<.24: yy+=.007*np.exp(-((d-.2)/.04)**2)-(.02*(1-d/.16) if d<.16 else 0)         # windpipe: a raised ring round a hole
            V.append((x,yy,z)); U.append((i/n,min(max(1-r/1.0,0),1) if v>.03 else v))
    r=n+1
    for j in range(len(rows)-1):
        for i in range(n):
            p=j*r+i; T.append((p,p+r+1,p+1)); 
            if j<len(rows)-2: T.append((p,p+r,p+r+1))
    return np.array(V,np.float32),np.array(U,np.float32),np.array(T,np.int32)
def spine():
    s=.0011; g=[np.arange(-.032,.032,s),np.arange(-.022,.052,s),np.arange(-.036,.022,s)]; P=np.stack(np.meshgrid(*g,indexing='ij'),-1); d=np.full(P.shape[:3],9.)
    for y0,sc,rot in((.002,1.,0.),(.0205,.97,.25)):
        Q=P-np.array([0,y0,0]); c,s_=np.cos(rot*.4),np.sin(rot*.4); Q=np.stack([Q[...,0]*c-Q[...,2]*s_,Q[...,1],Q[...,0]*s_+Q[...,2]*c],-1); X=Q.copy(); X[...,0]=np.abs(X[...,0])
        waist=1-.13*np.cos(np.clip(Q[...,1]/.0075,-1,1)*np.pi/2); b=smax((np.hypot(Q[...,0]/(.0125*waist),(Q[...,2]-.004)/(.0085*waist))-1)*.0085,np.abs(Q[...,1])-.0068,.0025)
        arch=np.hypot(np.hypot(Q[...,0],Q[...,2]+.011)-.0095,Q[...,1]*.55)-.0026; b=smin(b,arch,.002)
        b=smin(b,ell(X,(.0175,0,-.006),(.0075,.0036,.0036)),.003); b=smin(b,ell(Q,(0,-.002,-.0255),(.003,.0042,.0085)),.003)
        cut=(Q[...,1]-(.0035+.004*np.sin(Q[...,0]*300)+.003*np.cos(Q[...,2]*420))) if rot else None                    # the top one is snapped
        d=np.minimum(d,smax(b,cut,.0006) if rot else b)
    disc=(np.hypot(P[...,0]/.0118,(P[...,2]-.004)/.008)-1)*.008; d=smin(d,np.maximum(disc,np.abs(P[...,1]-.0112)-.003),.001)
    def mesh(d,cl,uvs):
        v,f,_,_=measure.marching_cubes(d,0,spacing=(s,)*3); v+=[g[0][0],g[1][0],g[2][0]]; q=np.round(v/cl).astype(int); _,ix=np.unique(q,axis=0,return_inverse=True); ix=ix.ravel(); m=ix.max()+1; c=np.zeros((m,3)); w=np.bincount(ix,minlength=m); np.add.at(c,ix,v); c/=w[:,None]; f=ix[f]; f=f[(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,0]!=f[:,2])]
        if np.einsum('ij,ij->i',np.cross(c[f[:,1]]-c[f[:,0]],c[f[:,2]]-c[f[:,0]]),c[f].mean(1)-c.mean(0)).sum()<0: f=f[:,::-1]
        return c.astype(np.float32),np.stack([c[:,0]*uvs+c[:,2]*uvs*.6,c[:,1]*uvs+c[:,2]*uvs*.5],1).astype(np.float32),f.astype(np.int32)
    bone=mesh(d,.0019,16.)
    yy=np.clip(P[...,1],-.015,.036); bx=.006*np.clip((yy-.022)/.02,0,1)**2; cord=np.sqrt((P[...,0]-bx)**2+(P[...,1]-yy)**2+(P[...,2]+.011+bx*.9)**2)-.0029+.0004*np.sin(P[...,1]*900)
    cd=mesh(cord,.0017,20.)
    for q in(bone,cd): q[0][:,1]+=.0125; q[0][:,2]+=.004
    return bone,cd
def flipz(V,T): return V,T
if __name__=='__main__':
    from try1 import *; gtex.make()
    A=stump(); B,Cc=spine(); save('RE_NeckStump',*A); save('RE_NeckSpine',*B); save('RE_NeckCord',*Cc); print(len(A[0]),len(B[0]),len(Cc[0]))
    h=head(); b=torso(); off=np.array([0,1.79,-.02]); y=1.79-.045; h2=dict(h,T=h['T'][h['V'][h['T']][:,:,1].max(1)<y+.004]); s=Image.new('RGB',(1800,1200)); C0=np.array([0,y-.002,-.04],np.float32)
    from gtex import S
    mk=lambda M,t,sp=.25,gl=25.:dict(V=M[0]+C0,N=norms(*M[::2]),U=M[1],T=M[2],tex=tex(TX+t+'.png'),spec=sp,gloss=gl)
    neckm=[b,h2,mk(A,'RE_NeckStump',.4,35.),mk(B,'RE_Bone',.2),mk(Cc,'RE_Tendon',.4)]
    s.paste(shot(neckm,C0+[.18,.24,.42],C0-[0,.03,0],600,600,34),(0,0)); s.paste(shot(neckm,C0+[-.2,.17,-.16],C0,600,600,32),(600,0))
    # the piece that came off
    P=np.array([0,.12,-.105])+off; r=crater.cut(h,P,(0,.1,-1),.055,.045,seed=5); k,g,c=r
    cm=capmesh(c,'RE_CraterHead'); pc=dict(h,V=k['V'],N=k['N'],U=k['U'],T=g); s.paste(shot([pc,cm],P+[.12,.03,.18],P,600,600,34),(1200,0))
    # jaw, torso blast, thigh
    P=np.array([.052,.0,.055])+off; r=crater.cut(h,P,(.8,-.2,.6),.035,.028,seed=7); s.paste(shot([b,dict(h,**r[0]),capmesh(r[2],'RE_CraterJaw')],P+[.3,.05,.25],P,600,600,30),(0,600))
    for j,(P,o,R,D,t) in enumerate((((.05,1.42,.14),(.1,.1,1),.05,.045,'RE_CraterBody'),((.2,1.5,.05),(.3,.3,1),.04,.03,'RE_CraterLimb'))):
        o=np.array(o)/np.linalg.norm(o); V=b['V'];T=b['T']; e1=V[T[:,1]]-V[T[:,0]];e2=V[T[:,2]]-V[T[:,0]]; st=np.array(P)+o*.5; q=np.cross(-o,e2); dt=(e1*q).sum(1)+1e-12; tv=st-V[T[:,0]]; u=(tv*q).sum(1)/dt; qq=np.cross(tv,e1); w=(qq*-o).sum(1)/dt; tt=(e2*qq).sum(1)/dt; ok=(u>=0)&(w>=0)&(u+w<=1)&(tt>0); P=st-o*tt[ok].min()
        r=crater.cut(b,P,o,R,D,seed=11+j,shelf=False); print('body',None if r is None else len(r[1]))
        ms=[dict(b,**r[0]),capmesh(r[2],t),h] if r else [b,h]; s.paste(shot(ms,P+o*.42+[.08,.08,0],P,600,600,32),(600+600*j,600))
    s.save('/home/claude/gore10/a.png')
