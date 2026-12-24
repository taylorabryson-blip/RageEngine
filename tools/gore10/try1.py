import sys,time; sys.path.insert(0,'/home/claude/gore10')
from view import *; from head import head; import crater, gtex
from importlib import reload
TX='/home/claude/rageengine/mod/RageEngine/Textures/'
def capmesh(c,t,flip=False,spec=.35,gloss=30.):
    # weld the angle seam for normals
    q=np.unique(np.round(c['V']*2e4).astype(int),axis=0,return_inverse=True)[1].ravel(); f=np.cross(c['V'][c['T'][:,1]]-c['V'][c['T'][:,0]],c['V'][c['T'][:,2]]-c['V'][c['T'][:,0]]); a=np.zeros((q.max()+1,3),np.float32); [np.add.at(a,q[c['T'][:,k]],f) for k in range(3)]; n=a[q]
    w=c['U'][:,1]==1; n[w]=n[w].sum(0) if False else n[w]
    return dict(V=c['V'],N=n,U=c['U'],T=c['T'],tex=tex(TX+t+'.png'),spec=spec,gloss=gloss)
def torso():
    b,_=body(); b['T']=b['T'][b['V'][b['T']][:,:,1].max(1)<1.86]; return b
if __name__=='__main__':
    gtex.make(); h=head(); b=torso(); off=np.array([0,1.79,-.02]); s=Image.new('RGB',(1800,1200))
    cases=[((.05,.175,.045),(.55,.75,.45),.036,.03),((-.074,.115,.0),(-1,.15,.1),.045,.038),((0,.12,-.105),(0,.1,-1),.055,.045),((.03,.083,.08),(.35,0,1),.032,.03),((.05,0,.06),(.8,-.2,.6),.035,.028),((0,.05,.1),(0,0,1),.04,.035)]
    for i,(p,o,R,D) in enumerate(cases):
        o=np.array(o)/np.linalg.norm(o); P=np.array(p)+off
        # onto the surface: march
        import head as H
        for _ in range(8): P=P-o*float(H.sdf((P-off)[None])[0])/1.0*.9
        t=time.time(); r=crater.cut(h,P,o,R,D,seed=3+i); print(i,'none' if r is None else (len(r[1]),len(r[2]['V']),round(time.time()-t,2)))
        if r is None: continue
        k,g,c=r; k=dict(h,**k); cap=capmesh(c,'RE_CraterHead')
        e=P+o*.55+np.array([.12,.05,.05]); s.paste(shot([b,k,cap],P+o*.34+np.array([.06,.05,.03]),P*.75+(off+[0,.09,0])*.25,600,600,32),(600*(i%3),600*(i//3)))
    s.save('/home/claude/gore10/a.png')
