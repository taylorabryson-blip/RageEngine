import struct,sys; sys.path.insert(0,'/home/claude/gore10')
from try1 import *
d=open('/tmp/crater.bin','rb').read(); o=0
def rd(t,n,s): 
    global o; a=np.frombuffer(d,t,n,o).reshape(s); o+=a.nbytes; return a.copy()
h=head(); b=torso(); im=Image.new('RGB',(1800,1200)); names=['RE_CraterHead']*3+['RE_CraterJaw']+['RE_CraterJaw']*2; off=np.array([0,1.79,-.02])
cs=[((.05,.175,.045),(.55,.75,.45)),((-.074,.115,.0),(-1,.15,.1)),((0,.12,-.105),(0,.1,-1)),((.03,.083,.08),(.35,0,1)),((.05,0,.06),(.8,-.2,.6)),((0,.05,.1),(0,0,1))]
for i in range(6):
    if not rd('<i4',1,1)[0]: continue
    n=rd('<i4',1,1)[0]; V=rd('<f4',n*3,(n,3)); U=rd('<f4',n*2,(n,2)); k=rd('<i4',1,1)[0]; K=rd('<i4',k,(k//3,3)); g=rd('<i4',1,1)[0]; rd('<i4',g,(g,)); m=rd('<i4',1,1)[0]; CV=rd('<f4',m*3,(m,3)); CU=rd('<f4',m*2,(m,2)); t=rd('<i4',1,1)[0]; CT=rd('<i4',t,(t//3,3))
    P=np.array(cs[i][0])+off; q=np.array(cs[i][1],float); q/=np.linalg.norm(q)
    kk=dict(h,V=V,N=norms(V,K),U=U,T=K); im.paste(shot([b,kk,capmesh(dict(V=CV,U=CU,T=CT),names[i])],P+q*.36+np.array([.06,.05,.03]),P*.75+(off+[0,.09,0])*.25,600,600,32),(600*(i%3),600*(i//3)))
im.save('/home/claude/gore10/ci.png')
