# polar wound textures: u = angle, v = 0 at the skin edge .. 1 at the middle
import numpy as np, cv2
from PIL import Image
S=512; rng=np.random.default_rng(10)
def field(sig,n=1024):
    f=cv2.GaussianBlur(np.tile(rng.normal(size=(n//2,n//2)),(3,3)).astype(np.float32),(0,0),sig)[n//2:n,n//2:n]; return f/f.std()
def samp(f,x,y,sc): n=f.shape[0]; return cv2.remap(f,((x*sc)%1*n).astype(np.float32),((y*sc)%1*n).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_WRAP)
v,u=np.mgrid[0:S,0:S]; v=(v+.5)/S; th=(u+.5)/S*2*np.pi; r=1-v; X=r*np.cos(th)*.5+.5; Y=r*np.sin(th)*.5+.5
f=[field(s) for s in(2,5,12,30)]
ang=lambda k,seed:sum(np.cos(th*i+seed*i*i)/i**.7 for i in range(2,k))/2.2
lerp=lambda a,b,t:a*(1-t[...,None])+b*t[...,None]
ss=lambda a,b,x:np.clip((x-a)/(b-a),0,1)**2*(3-2*np.clip((x-a)/(b-a),0,1))
C=lambda *c:np.ones((S,S,3))*np.array(c)
def flesh(): 
    n=samp(f[1],X,Y,1.)*.5+samp(f[2],X,Y,1.)*.5; m=C(.36,.035,.03)*(1+.28*n)[...,None]; m=lerp(m,C(.62,.13,.10),ss(.7,1.8,samp(f[0],X,Y,1.))*.5); return lerp(m,C(.13,.01,.012),ss(.4,1.9,-samp(f[2],X+.3,Y,1.))*.8)
def rim(m,w=.1):
    j=.018*ang(24,1.3)+.012*samp(f[0],X,Y,1.); fat=ss(.012,.03,v+j*.6)*(1-ss(w*.45,w*.62,v+j)); fatc=C(.62,.33,.16)*(1+.14*samp(f[0],X,Y,2.))[...,None]; fatc=lerp(fatc,C(.5,.09,.06),ss(-.6,.9,samp(f[1],X,Y,1.7))*.92)
    m=lerp(m,fatc,fat); return lerp(m,C(.30,.05,.04),1-ss(.006,.022,v+j*.5))
def head(jaw=False):
    m=rim(flesh(),.12)
    j=.02*ang(20,2.1)+.01*samp(f[0],X,Y,1.)
    bone=C(.74,.62,.47)*(1+.07*samp(f[1],X,Y,1.)+.04*samp(f[3],X,Y,1.))[...,None]
    bone=lerp(bone,C(.36,.035,.03),np.clip(ss(-.75,1.1,samp(f[2],X,Y,1.)+.5*samp(f[1],X,Y,1.))*.9+.55*ss(.24,.12,v)+.35*ss(.34,.42,v),0,.95)); 
    cr=np.exp(-(np.abs(np.sin(th*3.5+2.4*samp(f[3],X,Y,1.)*.5))/.035)**1.1)*ss(.2,.42,v); bone=lerp(bone,C(.12,.02,.02),np.clip(cr,0,1)*.9)
    m=lerp(m,bone,ss(.115,.14,v+j))
    dip=C(.52,.17,.12)*(1+.45*samp(f[0],X,Y,3.))[...,None]; m=lerp(m,dip,ss(.42,.435,v)*(1-ss(.52,.55,v)))
    m=lerp(m,C(.88,.8,.66),(ss(.405,.418,v)*(1-ss(.425,.437,v)))*.8)
    # brain: folded, pink-grey, blood in the folds
    q=samp(f[2],X,Y,1.35)+.5*samp(f[1],X+.4,Y,.8); fold=np.exp(-(np.abs(q)/.33)**1.3); br=C(.60,.27,.24)*(1+.10*samp(f[1],X,Y,1.))[...,None]; br=lerp(br,C(.22,.02,.025),fold*.95); br=lerp(br,C(.42,.04,.04),ss(-.3,1.3,samp(f[3],X,Y,1.3))*.8)
    if jaw: br=flesh()*(1-.5*ss(.6,1,v))[...,None]; br=lerp(br,C(.66,.52,.4),ss(1.1,1.5,samp(f[2],X+.2,Y,1.2)*1.1)*.8)
    m=lerp(m,br,ss(.535,.57,v)); m*=(1-.55*np.exp(-((v-.56)/.045)**2))[...,None]; return m
def bodyw(bone=True):
    m=flesh(); fib=samp(f[0],X*.35+.1*samp(f[3],X,Y,.7),Y*2.6,1.); m*=(1+.22*fib)[...,None]; m=lerp(m,C(.66,.2,.15),ss(.9,2,fib)*.35); m=rim(m,.17); m*=(1-.5*ss(.35,.9,v))[...,None]
    if bone:
        yb=(Y-.5)+.02*samp(f[2],X,Y,1.); b=ss(.115,.095,np.abs(yb))*ss(.42,.36,np.abs(X-.5)+.03*samp(f[1],X,Y,1.)); bc=C(.78,.68,.52)*(1-(np.abs(yb)/.14)**2)[...,None]; bc=lerp(bc,C(.45,.06,.05),ss(0,1.5,samp(f[2],X,Y,1.7))*.8); m=lerp(m,bc,b)
    return m
def stump():
    """seen from above: skin rim, fat, neck muscles round the spine at the back, windpipe in front (+Y = front)"""
    x=(X-.5)*2; y=(Y-.5)*2; m=flesh()
    for a,rr,cx in [(0.9,.23,.56),(2.25,.23,.56),(3.9,.27,.55),(5.5,.27,.55),(4.71,.24,.66),(.1,.17,.66),(3.05,.17,.66)]:
        d=np.hypot(x-cx*np.cos(a),(y-cx*np.sin(a)))/rr+.08*samp(f[2],X,Y,1.); m=lerp(m,C(.47,.06,.05)*(1+.25*samp(f[0],X,Y,2.))[...,None],ss(1.02,.9,d)); m=lerp(m,C(.72,.42,.33),np.exp(-((d-1)/.07)**2)*.65)
    m=rim(m,.14)
    d=np.hypot(x,(y-.47)/.8); m=lerp(m,C(.80,.66,.56),ss(.25,.235,d)); m=lerp(m,C(.10,.01,.012),ss(.175,.155,d)); 
    d=np.hypot(x/1.5,(y-.19)); m=lerp(m,C(.62,.25,.22),ss(.12,.1,d)); m=lerp(m,C(.2,.02,.02),ss(.045,.03,d))
    for s in(-1,1):
        d=np.hypot(x-s*.36,y-.3); m=lerp(m,C(.75,.2,.17),ss(.085,.075,d)); m=lerp(m,C(.09,0,.005),ss(.055,.045,d))
    return m
OUT='/home/claude/rageengine/mod/RageEngine/Textures/'
def make(o=OUT):
    for n,m in (('RE_CraterHead',head()),('RE_CraterJaw',head(True)),('RE_CraterLimb',bodyw(True)),('RE_CraterBody',bodyw(False)),('RE_NeckStump',stump())):
        Image.fromarray((np.clip(m,0,1)[::-1]*255).astype(np.uint8)).save(o+n+'.png')     # v=0 at the bottom row, as Unity reads it
if __name__=='__main__': make()
