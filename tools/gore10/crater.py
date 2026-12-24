import numpy as np
# prototype of Crater10.cs - same maths, same order
def h3(i,j,k,s):
    n=(i*374761393+j*668265263+k*2147483647%4294967296+s*1274126177)&0xffffffff; n=((n^(n>>13))*1274126177)&0xffffffff; return ((n^(n>>16))&0xffffff)/16777215*2-1
def vnoise(p,s):
    f=np.floor(p).astype(int); t=p-f; t=t*t*(3-2*t); r=0
    for a in range(2):
        for b in range(2):
            for c in range(2): r+=h3(int(f[0]+a),int(f[1]+b),int(f[2]+c),s)*(t[0] if a else 1-t[0])*(t[1] if b else 1-t[1])*(t[2] if c else 1-t[2])
    return r
nr=lambda v:v/(np.linalg.norm(v)+1e-12)
def cut(m,P,out,R,D,seed=1,shelf=True):
    P=np.array(P,float);out=nr(np.array(out,float)); V=[*m['V'].astype(float)];N=[*m['N'].astype(float)];U=[*m['U'].astype(float)]
    rs=(R*R+D*D)/(2*D); C=P-out*(D-rs)
    def f(x): d=x-C; l=np.linalg.norm(d); q=d/(l+1e-9); return l-rs*(1+.20*vnoise(q*2.1+7,seed)+.10*vnoise(q*5.3+3,seed+5))
    reach=rs*1.3; T=[tuple(t) for t in m['T']]
    def segd(a,b): ab=b-a; t=np.clip(np.dot(C-a,ab)/(np.dot(ab,ab)+1e-12),0,1); return np.linalg.norm(a+ab*t-C)
    def lerp(a,b,t): V.append(V[a]*(1-t)+V[b]*t);N.append(nr(N[a]*(1-t)+N[b]*t));U.append(U[a]*(1-t)+U[b]*t);return len(V)-1
    h=R/4.5
    for _ in range(4):
        mid={}; nt=[]; any_=False
        def sp(a,b):
            k=(min(a,b),max(a,b))
            if k not in mid: mid[k]=lerp(k[0],k[1],.5) if np.linalg.norm(V[a]-V[b])>h and segd(V[a],V[b])<reach else -1
            return mid[k]
        for a,b,c in T:
            if min(np.linalg.norm(V[a]-C),np.linalg.norm(V[b]-C),np.linalg.norm(V[c]-C))>reach+.12: nt.append((a,b,c)); continue
            x,y,z=sp(a,b),sp(b,c),sp(c,a); n=(x>=0)+(y>=0)+(z>=0)
            if n==0: nt.append((a,b,c)); continue
            any_=True
            if n==3: nt+=[(a,x,z),(x,b,y),(z,y,c),(x,y,z)]
            elif n==1:
                if x>=0: nt+=[(a,x,c),(x,b,c)]
                elif y>=0: nt+=[(a,b,y),(a,y,c)]
                else: nt+=[(a,b,z),(z,b,c)]
            else:
                if x<0: a,b,c,x,y,z=c,a,b,z,x,y      # rotate so the unsplit edge is c-a.. (y<0 / z<0 forms)
                if y<0: a,b,c,x,y,z=b,c,a,y,z,x; 
                if x<0: a,b,c,x,y,z=b,c,a,y,z,x
                # now z is unsplit
                nt+=[(x,b,y),(a,x,y),(a,y,c)]
        T=nt
        if not any_: break
    F={}
    def fv(i):
        if i not in F: F[i]=f(V[i]) if np.linalg.norm(V[i]-C)<reach*1.2 else 1.
        return F[i]
    ec={}; keep=[];gone=[];seg=[]
    def x(a,b):
        k=(min(a,b),max(a,b))
        if k not in ec:
            lo,hi=k; tl,th=0.,1.; fl,fh=fv(lo),fv(hi)
            for _ in range(5):
                t=tl+(th-tl)*fl/(fl-fh); g=f(V[lo]*(1-t)+V[hi]*t)
                if (g>0)==(fl>0): tl,fl=t,g
                else: th,fh=t,g
                if abs(g)<1e-5: break
            ec[k]=lerp(lo,hi,min(max(t,.001),.999))
        return ec[k]
    for t in T:
        s=[fv(i)>0 for i in t]
        if all(s): keep.append(t); continue
        if not any(s): gone.append(t); continue
        k=[i for i in range(3) if s[i]!=s[(i+1)%3] and s[i]!=s[(i+2)%3]][0]; a,b,c=t[k],t[(k+1)%3],t[(k+2)%3]; p,q=x(a,b),x(a,c)
        (keep if s[k] else gone).append((a,p,q)); o=(gone if s[k] else keep); o+=[(p,b,c),(p,c,q)]; seg.append((p,q))
    if not gone: return None
    HEAD=[(0,0,0),(.03,.02,.0012),(.075,.055,.0035),(.12,.10,.0048),(.2,.2,.0050),(.3,.31,.0052),(.41,.40,.0054),(.44,.415,.0075),(.5,.43,.012),(.545,.45,.016),(.6,.52,.66),(.7,.64,.84),(.8,.77,.95),(.9,.89,1.),(1,1,1.)]
    BODY=[(0,0,0),(.03,.03,.10),(.08,.08,.24),(.17,.17,.42),(.3,.3,.62),(.45,.45,.8),(.6,.6,.92),(.75,.75,.98),(.88,.88,1),(1,1,1)]
    def cap(pts,main):
        pts=np.array(pts); M=pts.mean(0); ax=np.zeros(3)
        for i in range(len(pts)): ax+=np.cross(pts[i]-M,pts[(i+1)%len(pts)]-M)
        ax=nr(ax); hd=shelf and main
        if np.dot(ax,out)<0: ax=-ax; pts=pts[::-1]
        d=np.linalg.norm(pts-np.roll(pts,1,0),axis=1); d[0]=0; per=d.sum()+np.linalg.norm(pts[0]-pts[-1]); a=np.cumsum(d)/per
        hgt=max(np.dot(P-M,ax),0) if main else 0; hgt=min(hgt,R*.8); n=len(pts); rows=HEAD if hd else BODY; b0=len(CV); DD=D if main else min(D*.4,per*.12)
        for v,rho,dep in rows:
            for i in range(n+1):
                p=pts[i%n]; th=2*np.pi*(a[i] if i<n else 1); c=(np.cos(th),np.sin(th)); r2=rho
                if hd:
                    w=1-min(abs(rho-.4)/.4,1); r2=rho+w*(.16*vnoise(np.array([c[0]*1.6,c[1]*1.6,.5]),seed+9)+.07*vnoise(np.array([c[0]*4.2,c[1]*4.2,.5]),seed+11))
                r2=min(max(r2,0),1); q=p*(1-r2)+M*r2+ax*hgt*(1-(1-r2)**2); dd=dep if (hd and dep<.1) else dep*DD
                if v>0 and v<1: k=vnoise(q*(95 if hd else 70),seed+3); dd+=(.0045 if v>.58 else .0009)*k*min(1,(1-v)*4) if hd else .0045*k*min(1,v*5)*min(1,(1-v)*4)*min(1,DD/.02)
                CV.append(q-ax*dd); CU.append((a[i] if i<n else 1.,v))
        r=n+1
        for j in range(len(rows)-1):
            for i in range(n):
                p=b0+j*r+i; CT.append((p,p+1,p+r+1)) 
                if j<len(rows)-2: CT.append((p,p+r+1,p+r))
    # loops: seam copies of a vertex are welded within 0.15 mm, then chained
    ids={}; wp=[]; ws=[]; W=.00015
    def weld(i):
        p=V[i]; c=np.floor(p/W).astype(int)
        for x_ in(-1,0,1):
            for y_ in(-1,0,1):
                for z_ in(-1,0,1):
                    for k in ids.get((c[0]+x_,c[1]+y_,c[2]+z_),()):
                        if np.linalg.norm(wp[k]-p)<W: return k
        ids.setdefault(tuple(c),[]).append(len(wp)); wp.append(p); ws.append(i); return len(wp)-1
    nb={}; total=0
    for p,q in seg:
        a,b=weld(p),weld(q)
        if a==b or b in nb.get(a,()): continue
        nb.setdefault(a,[]).append(b); nb.setdefault(b,[]).append(a); total+=np.linalg.norm(wp[a]-wp[b])
    # walk each edge once, so a pinch point doesn't stop the walk; a walk that comes back on itself drops a closed loop
    loops=[]; ue=set()
    for s0 in list(nb):
        while True:
            st=[k for k in nb[s0] if (min(s0,k),max(s0,k)) not in ue]
            if not st: break
            lp=[s0]; at={s0:0}
            while True:
                c=lp[-1]; nx=[k for k in nb[c] if (min(c,k),max(c,k)) not in ue]
                if not nx: break
                k=nx[0]; ue.add((min(c,k),max(c,k)))
                if k in at:
                    i=at[k]; ring=lp[i:]
                    if len(ring)>=3: loops.append(ring)
                    for g_ in lp[i+1:]: del at[g_]
                    lp=lp[:i+1]
                else: at[k]=len(lp); lp.append(k)
            if len(lp)>=6 and np.linalg.norm(wp[lp[0]]-wp[lp[-1]])<R*.4: loops.append(lp)
    if not loops: return None
    leng=lambda lp:sum(np.linalg.norm(wp[lp[i]]-wp[lp[i-1]]) for i in range(len(lp)))
    loops.sort(key=leng,reverse=True); capped=sum(map(leng,loops))
    if leng(loops[0])<3.*R or capped<.93*total: return None          # can't be closed cleanly: leave him whole
    CV=[];CU=[];CT=[]
    for li,lp in enumerate(loops[:6]):
        if li and leng(lp)<.006: continue
        cap([np.array(wp[k]) for k in lp],li==0)
    V=np.array(V,np.float32);N=np.array(N,np.float32);U=np.array(U,np.float32)
    return dict(V=V,N=N,U=U,T=np.array(keep,np.int32)),np.array(gone,np.int32),dict(V=np.array(CV,np.float32),U=np.array(CU,np.float32),T=np.array(CT,np.int32))
