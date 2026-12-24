import sys,subprocess,wave,os,random; sys.path.insert(0,'/home/claude/gore10')
exec(open('/home/claude/gore10/ci.py').read().split("im.save(")[0].replace("im.paste(","K_.append((V,U,K,CV,CU,CT,P,q,G)); 0 and im.paste(").replace("rd('<i4',g,(g,))","G=rd('<i4',g,(g//3,3))").replace("for i in range(6):","K_=[]\nfor i in range(6):",1))
from neck import stump,spine
from PIL import ImageDraw,ImageFont
W,H_,FPS=1280,720,30; A=lambda s:ImageFont.truetype('/usr/share/fonts/truetype/google-fonts/ofl/anton/Anton-Regular.ttf',s); F=lambda s:ImageFont.truetype('/usr/share/fonts/truetype/google-fonts/ofl/firasans/FiraSans-SemiBold.ttf',s)
rng=np.random.default_rng(2); flesh=tex(TX+'RE_Flesh.png'); skull=tex(TX+'RE_Bone.png'); br=tex(TX+'RE_Brain.png'); dark=np.full((2,2,3),(120,6,8),np.uint8)
def obj(n):
    V=[];U=[];T=[]
    for l in open(f'/home/claude/rageengine/mod/RageEngine/Models/{n}.obj'):
        p=l.split()
        if p and p[0]=='v':V.append([*map(float,p[1:4])])
        elif p and p[0]=='vt':U.append([*map(float,p[1:3])])
        elif p and p[0]=='f':T.append([int(x.split('/')[0])-1 for x in p[1:4]])
    V=np.array(V,np.float32); return V-V.mean(0),np.array(U[:len(V)] if len(U)>=len(V) else np.zeros((len(V),2)),np.float32),np.array(T,np.int32)
bits=[(obj(f'RE_Skull_Frag_{i}'),skull) for i in(1,3,5)]+[(obj(f'RE_Brain_{i}'),br) for i in(1,4,6)]+[(obj(f'RE_FleshChunk_{i}'),flesh) for i in(1,5,9)]
ico=obj('RE_FleshChunk_2')
def rot(a,t): 
    n=np.linalg.norm(a)+1e-9; k=a/n; th=n*t; K=np.array([[0,-k[2],k[1]],[k[2],0,-k[0]],[-k[1],k[0],0]]); return np.eye(3)+np.sin(th)*K+(1-np.cos(th))*K@K
class Bit:
    def __init__(s,m,t,p,v,sc=1.): s.m,s.t,s.p,s.v,s.sc,s.w=m,t,np.array(p,float),np.array(v,float),sc,rng.normal(size=3)*7
    def at(s,t): R=rot(s.w,t); p=s.p+s.v*t+np.array([0,-4.9*t*t,0]); return dict(V=(s.m[0]*s.sc@R.T+p).astype(np.float32),N=(norms(s.m[0],s.m[2])@R.T).astype(np.float32),U=s.m[1],T=s.m[2],tex=s.t,spec=.3,gloss=25.)
SC=[('SHOT THROUGH','Small hole in, the back of his head comes out',2,'RE_CraterHead'),('EDGE OF THE HEAD','That corner goes. You see his skull',0,'RE_CraterHead'),('CLOSE SHOTGUN','A bigger gun takes a bigger piece',1,'RE_CraterHead'),('BELOW THE EYES','Jaw bone and meat, not brain',4,'RE_CraterJaw'),('POINT BLANK','The whole head bursts and leaves meat, windpipe and spine',-1,'')]
out='/mnt/user-data/outputs/RageEngine-1.0-demo.mp4'; pr=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H_}','-r','30','-i','-','-c:v','libx264','-preset','veryfast','-crf','18','-pix_fmt','yuv420p','/tmp/v10.mp4'],stdin=subprocess.PIPE)
ev=[];fr=0
def put(im,n=1):
    global fr
    x=im.tobytes()
    for _ in range(n): pr.stdin.write(x); fr+=1
def cap(im,t,s):
    d=ImageDraw.Draw(im); d.text((48,26),'RAGE ENGINE 1.0',font=F(22),fill=(205,35,35)); d.text((46,52),t,font=A(56),fill=(242,238,234)); d.text((48,128),s,font=F(26),fill=(196,188,184)); return im
def card(t,sub,ls,secs):
    im=Image.new('RGB',(W,H_),(12,8,8)); d=ImageDraw.Draw(im); d.text((70,70),t,font=A(90),fill=(242,238,234)); d.text((74,190),sub,font=F(30),fill=(205,35,35))
    for i,l in enumerate(ls): d.text((74,262+i*56),l,font=F(27),fill=(205,198,194))
    put(im,int(secs*FPS))
card('RAGE ENGINE 1.0','PROCEDURAL CHUNKS',[],1.8)
neckmod=[stump(),*spine()]; y0=1.79-.045; C0=np.array([0,y0-.002,-.04],np.float32)
for title,sub,ci,tx in SC:
    pop=ci<0
    if pop: P=np.array([0,1.87,.07]);q=np.array([0,0,1.]); eye=C0+[.24,.34,.62]; at=C0+[0,.07,0]
    else:
        V,U,K,CV,CU,CT,P,q,G=K_[ci]; eye=P+q*.44+np.array([.08,.07,.05]); at=P*.6+(off+[0,.09,0])*.4
    r_=np.cross([0,1,0],at-eye); r_=r_/np.linalg.norm(r_); at2=at+0*r_; up=np.array([0,.035,0])
    if pop: after=[b,dict(h,T=h['T'][h['V'][h['T']][:,:,1].max(1)<y0+.004])]+[dict(V=M[0]+C0,N=norms(M[0],M[2]),U=M[1],T=M[2],tex=tex(TX+n+'.png'),spec=.3,gloss=28.) for M,n in zip(neckmod,('RE_NeckStump','RE_Bone','RE_Tendon'))]; B=[]; ctr=np.array([0,1.88,-.02]); D=lambda:rng.normal(size=3)
    else:
        after=[b,dict(h,V=V,N=norms(V,K),U=U,T=K),capmesh(dict(V=CV,U=CU,T=CT),tx)]; mid=V[np.unique(G)].mean(0); GV=np.vstack([V,CV]); used=np.unique(G); 
        B=[Bit((V-mid,U,G),h['tex'],mid,q*1.1+r_*1.5+[0,1.6,0]),Bit((CV-mid,CU,CT),tex(TX+tx+'.png'),mid,[0,0,0])]; B[1].v=B[0].v; B[1].w=B[0].w; ctr=P; D=lambda:q+rng.normal(size=3)*.55
    for _ in range(34 if pop else 9): m,t=bits[rng.integers(len(bits) if tx!='RE_CraterJaw' else 9)] if tx!='RE_CraterJaw' else bits[6+rng.integers(3)]; d=D(); d/=np.linalg.norm(d); B.append(Bit(m,t,ctr+d*.03,d*rng.uniform(1,3.2)+[0,1,0],rng.uniform(.5,1.)))
    for _ in range(110 if pop else 60): d=D(); d/=np.linalg.norm(d); B.append(Bit((ico[0],ico[1],ico[2][::4] if 0 else ico[2]),dark,ctr+d*.02,d*rng.uniform(.8,4.)+[0,.8,0],rng.uniform(.05,.16)))
    base=shot([b,h],eye,at2+up,W,H_,32); base2=shot(after,eye,at2+up,W,H_,32)
    put(cap(base.copy(),title,sub),int(.9*FPS)); ev+=[(fr/FPS,'NRE_Gunshot_%d'%(abs(ci)%3+1),.9),(fr/FPS+.03,'NRE_GoreTear_1',1.),(fr/FPS+.06,'NRE_Squelch_%d'%(abs(ci)%4+1),1.)]+([(fr/FPS+.02,'NRE_HeadCrush_1',1.)] if pop else [])
    for k in range(int(1.0*FPS)): put(cap(shot(after+[y for y in (x.at(k/FPS*.75+.012) for x in B) if np.dot(y['V'].mean(0)-eye,(at-eye)/np.linalg.norm(at-eye))>.27],eye,at2+up,W,H_,32),title,sub))
    put(cap(base2.copy(),title,sub),int(1.5*FPS))
card('PATCH NOTES','VERSION 1.0',['Chunks come off based on the gun, the range and the angle','Same spot: bullet hole, torn hole, then the chunk','Blown-off heads leave spine and windpipe, no mesh in the neck','Leg shots no longer snap or stretch the leg','Only the part you hit goes weak. He takes far more to drop','No more legs forced through the floor','Wound models gone. Bullet holes are decals'],7)
pr.stdin.close();pr.wait(); SR=48000; tot=fr/FPS; SND='/home/claude/rageengine/mod/RageEngine/Sounds/'; mix=np.zeros((int((tot+1)*SR),2),np.float32)
for t,n,v in ev:
    f=[x for x in os.listdir(SND) if x.startswith(n+'.')]
    if not f: print('missing',n); continue
    a=np.frombuffer(subprocess.run(['ffmpeg','-loglevel','error','-i',SND+f[0],'-f','f32le','-ac','2','-ar',str(SR),'-'],capture_output=True).stdout,np.float32).reshape(-1,2)*v; k=int(t*SR); a=a[:len(mix)-k]; mix[k:k+len(a)]+=a
mix*=.89/max(.89,np.abs(mix).max()); w=wave.open('/tmp/a10.wav','wb'); w.setnchannels(2);w.setsampwidth(2);w.setframerate(SR);w.writeframes((mix*32767).astype(np.int16).tobytes());w.close()
subprocess.run(['ffmpeg','-y','-loglevel','error','-i','/tmp/v10.mp4','-i','/tmp/a10.wav','-c:v','copy','-c:a','aac','-b:a','192k','-shortest',out],check=True); print('done',tot)
