import numpy as np, json, sys
sys.path.insert(0,'.')
import pack2deg as P
def mats(src,key):
    z,j=P.load(src,key); M=np.array([m.T for m in z['BP']]); return z,j,M
# body (1.x) bone frames by name
zb,jb,Mb=mats('/tmp/natives','Nativeone__cep1_low.002')
names_b=[P.HASH.get(h) for h in jb['hashes']]
Bb={n:np.linalg.inv(M) for n,M in zip(names_b,Mb) if n}
zc,jc,Mc=mats('/tmp/cowboy','Armor.CowboyCoat.DarkBrown__Coat_1')
names_c=[P.HASH.get(h) for h in jc['hashes']]
# compare rotation part of bone frames for a few bones
for n in ['Hips','Spine1','LeftArm','LeftForeArm','LeftUpLeg','LeftFoot','Head']:
    i=names_c.index(n); Gc=np.linalg.inv(Mc[i])
    print(n,'cowboy rot\n',Gc[:3,:3].round(2),'\nbody rot\n',Bb[n][:3,:3].round(2))
print('---- T_i = body_bone * garment_bindpose (garment mesh -> body mesh through bone i)')
for n in ['Hips','Spine','Spine1','Neck','Head','LeftArm','LeftForeArm','LeftHand','LeftUpLeg','LeftLeg','LeftFoot','RightFoot']:
    if n not in names_c: continue
    i=names_c.index(n); T=Bb[n]@Mc[i]
    print(n.ljust(12),T[:3,:3].round(2).tolist(), T[:3,3].round(3))
