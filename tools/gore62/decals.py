import numpy as np
from PIL import Image, ImageFilter
import sys, os
OUT=sys.argv[1]; S=256
rng=np.random.default_rng(62)
yy,xx=np.mgrid[0:S,0:S].astype(np.float32)
def vnoise(scale, seed, octaves=4):
    r=np.random.default_rng(seed); out=np.zeros((S,S),np.float32); amp=1; tot=0
    for o in range(octaves):
        n=int(scale*2**o)+2
        g=r.random((n,n)).astype(np.float32)
        im=Image.fromarray((g*255).astype(np.uint8)).resize((S,S),Image.BICUBIC)
        out+=np.asarray(im,np.float32)/255*amp; tot+=amp; amp*=0.5
    return out/tot
def save(name, rgb, a):
    a=np.clip(a,0,1); rgb=np.clip(rgb,0,1)
    im=np.dstack([rgb*255, a[...,None]*255]).astype(np.uint8)
    Image.fromarray(im,'RGBA').save(os.path.join(OUT,name+'.png'))
def polar(cx,cy):
    dx=xx-cx; dy=yy-cy; return np.sqrt(dx*dx+dy*dy), np.arctan2(dy,dx)
C=np.array
skin_blood=C([0.42,0.04,0.05]); dark=C([0.08,0.0,0.01]); collar=C([0.45,0.16,0.10]); bruise=C([0.40,0.12,0.18])
fat=C([0.93,0.82,0.48]); muscle=C([0.62,0.07,0.08]); flap=C([0.78,0.38,0.34])
def lerp3(a,b,t): return a*(1-t[...,None])+b*t[...,None]
def smooth(e0,e1,x): t=np.clip((x-e0)/np.maximum(e1-e0,1e-3),0,1); return t*t*(3-2*t)

# ---------- entry wounds
for i in range(1,5):
    seed=100+i; n=vnoise(6,seed); n2=vnoise(14,seed+50)
    ecc=rng.uniform(0,0.35); ang=rng.uniform(0,np.pi)
    cx=cy=S/2
    dx=xx-cx; dy=yy-cy
    # eccentric abrasion collar (bullet came in at an angle)
    ux=np.cos(ang); uy=np.sin(ang)
    along=dx*ux+dy*uy; perp=-dx*uy+dy*ux
    r=np.sqrt((along*(1-ecc*0.5))**2+perp**2)
    th=np.arctan2(dy,dx)
    jag=1+0.22*(vnoise(22,seed+7)-0.5)*2
    hole=S*rng.uniform(0.06,0.075)*jag
    col_w=S*rng.uniform(0.022,0.035)*(1+1.6*ecc*np.clip(along/(S*0.08),-1,1))
    tear=r<hole
    rgb=np.zeros((S,S,3),np.float32); a=np.zeros((S,S),np.float32)
    # contusion halo
    halo=1-smooth(hole+col_w, hole+col_w+S*0.11, r)
    rgb=lerp3(rgb, bruise*(0.85+0.3*n[...,None]), np.ones((S,S))); a=np.maximum(a, halo*0.35*(0.7+0.6*n))
    # abrasion collar: dry red-brown, rough
    cm=1-smooth(hole+col_w*0.85, hole+col_w*1.1, r)
    rgb=lerp3(rgb, collar*(0.75+0.5*n2[...,None]), cm); a=np.maximum(a, cm*0.95)
    # wet blood rim inside collar
    wm=1-smooth(hole*1.0, hole*1.18, r)
    rgb=lerp3(rgb, skin_blood*(0.8+0.4*n[...,None]), wm); a=np.maximum(a,wm)
    # the hole: deep, nearly black, with a red inner wall at the top edge
    hm=1-smooth(hole*0.9, hole*1.0, r)
    inner=C([0.02,0.0,0.0])+ (skin_blood-C([0.02,0,0]))*np.clip(((r/hole)**3)[...,None],0,1)*0.7
    rgb=lerp3(rgb, inner, hm); a=np.maximum(a,hm)
    # powder stippling on some (close range)
    if i in (2,4):
        st=(np.random.default_rng(seed).random((S,S))>0.9975).astype(np.float32)
        st=np.asarray(Image.fromarray((st*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3)),np.float32)/255
        sm=st*(1-smooth(hole+S*0.05,hole+S*0.2,r))*(r>hole+col_w)
        rgb=lerp3(rgb,C([0.12,0.06,0.05]),sm); a=np.maximum(a,sm*0.85)
    # little blood run from the hole
    if i in (1,3):
        w=S*0.012*(1+0.5*n2)
        run=(np.abs(xx-cx-3*np.sin(yy/9))<w)&(yy>cy)&(yy<cy+S*rng.uniform(0.22,0.34))
        rm=np.asarray(Image.fromarray((run*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5)),np.float32)/255
        rgb=lerp3(rgb,skin_blood*0.85,rm); a=np.maximum(a,rm*0.9)
    save(f'gunshot_entry_{i}',rgb,a)

# ---------- exit wounds: stellate, everted, flesh showing
for i in range(1,4):
    seed=200+i; n=vnoise(6,seed); n2=vnoise(16,seed+9)
    r,th=polar(S/2,S/2)
    k=rng.integers(4,8); star=np.ones((S,S),np.float32)
    for j in range(k):
        tj=rng.uniform(-np.pi,np.pi); wj=rng.uniform(0.12,0.35); aj=rng.uniform(0.3,1.1)
        dth=np.angle(np.exp(1j*(th-tj)))
        star+=aj*np.exp(-(dth/wj)**2)
    star*=1+0.18*(vnoise(26,seed+5)-0.5)*2
    R=S*rng.uniform(0.09,0.12)*star
    rgb=np.zeros((S,S,3),np.float32); a=np.zeros((S,S),np.float32)
    # blood spatter around
    sp=(vnoise(20,seed+11)>0.7).astype(np.float32)*(1-smooth(R*1.05,R*1.6,r))
    rgb=lerp3(rgb,skin_blood*0.9,np.ones((S,S))); a=np.maximum(a,sp*0.8)
    smear=1-smooth(R*0.95,R*1.25,r); a=np.maximum(a,smear*0.85)
    # everted skin flaps (pale, pink-red)
    fm=(1-smooth(R*0.88,R*1.0,r))
    rgb=lerp3(rgb,flap*(0.65+0.4*n2[...,None]),fm); a=np.maximum(a,fm)
    # muscle inside
    mm=1-smooth(R*0.7,R*0.9,r)
    mus=muscle*(0.45+0.6*n2[...,None])
    fiber=0.85+0.15*np.sin((xx*np.cos(1.1)+yy*np.sin(1.1))/1.6)[...,None]
    rgb=lerp3(rgb,mus*fiber,mm)
    # fat globules
    fg=(vnoise(18,seed+21)>0.74).astype(np.float32)*mm*(r>R*0.3)
    fg=np.asarray(Image.fromarray((fg*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)),np.float32)/255
    rgb=lerp3(rgb,fat*(0.85+0.2*n[...,None]),fg*0.9)
    # dark wet cavity
    cm=1-smooth(R*0.25,R*0.55,r)
    rgb=lerp3(rgb,dark,cm*0.95)
    # specular wet highlights
    hl=(vnoise(24,seed+31)>0.8).astype(np.float32)*mm
    rgb=rgb+hl[...,None]*0.18
    save(f'gunshot_exit_{i}',rgb,a)

# ---------- graze: a furrow
for i in range(1,3):
    seed=300+i; n=vnoise(8,seed); n2=vnoise(18,seed+1)
    L=S*0.36; W=S*rng.uniform(0.035,0.05)
    d=np.abs(yy-S/2+ (xx-S/2)*0.05)
    along=np.abs(xx-S/2)
    taper=np.clip(1-(along/L)**2,0,1)
    w=W*taper*(1+0.6*(vnoise(30,seed+4)-0.5))
    rgb=np.zeros((S,S,3),np.float32); a=np.zeros((S,S),np.float32)
    ab=(1-smooth(w*1.6,w*2.6+2,d))*(along<L*1.05)
    rgb=lerp3(rgb,collar*(0.8+0.4*n2[...,None]),np.ones((S,S))); a=np.maximum(a,ab*0.9)
    fur=(1-smooth(w*0.5,w*1.05,d))*(along<L)
    rgb=lerp3(rgb,muscle*(0.6+0.5*n2[...,None]),fur); a=np.maximum(a,fur)
    core=(1-smooth(w*0.1,w*0.45,d))*(along<L*0.9)
    rgb=lerp3(rgb,dark*1.5+skin_blood*0.3,core)
    save(f'bullet_graze_{i}',rgb,a)

# ---------- holes in clothes: frayed hole + blood soaking out
for i in range(1,4):
    seed=400+i; n=vnoise(5,seed); n2=vnoise(30,seed+3)
    r,th=polar(S/2,S/2)
    hole=S*0.05*(1+0.25*(vnoise(9,seed+2)-0.5))
    soak=S*rng.uniform(0.18,0.32)*(0.75+0.5*n)
    rgb=np.zeros((S,S,3),np.float32); a=np.zeros((S,S),np.float32)
    sm=1-smooth(soak*0.6,soak,r)
    rgb=lerp3(rgb,C([0.30,0.02,0.03])*(0.8+0.3*n2[...,None]),np.ones((S,S))); a=np.maximum(a,sm*0.82)
    wet=1-smooth(hole*1.2,hole*2.4,r); rgb=lerp3(rgb,C([0.22,0.01,0.02]),wet); a=np.maximum(a,wet*0.95)
    # frayed fibres sticking into the hole
    fib=(np.abs(np.sin(th*rng.integers(18,30)))>0.93)&(r<hole*1.35)&(r>hole*0.7)
    hm=(1-smooth(hole*0.8,hole*1.0,r))
    rgb=lerp3(rgb,C([0.03,0.01,0.01]),hm); a=np.maximum(a,hm)
    fm=fib.astype(np.float32)*0.9
    rgb=lerp3(rgb,C([0.35,0.08,0.07]),fm)
    save(f'bullet_cloth_{i}',rgb,a)
print('ok')
