# Mixamo clips (raw.json from fbxread.py) -> Mocap98Clips.cs
# Per frame: 13 directions (thousandths) in his own facing frame (Unity axes: +Z forward, +X right, +Y up), then
# hips height / leg, hips forward / leg, hips right / leg (from where he started).
import json, math, sys
r = json.load(open('/home/claude/mocap98/raw.json'))
U = lambda v: [-v[0], v[1], v[2]]
sub = lambda a, b: [a[i] - b[i] for i in range(3)]
def nrm(v):
    l = math.sqrt(sum(x * x for x in v)) or 1; return [x / l for x in v]
SEG = [('LeftUpLeg', 'RightUpLeg'), ('Hips', 'Spine2'), ('LeftArm', 'RightArm'), ('Spine2', 'Neck'), ('Neck', 'HeadTop_End'),
       ('LeftArm', 'LeftForeArm'), ('LeftForeArm', 'LeftHand'), ('RightArm', 'RightForeArm'), ('RightForeArm', 'RightHand'),
       ('LeftUpLeg', 'LeftLeg'), ('LeftLeg', 'LeftFoot'), ('RightUpLeg', 'RightLeg'), ('RightLeg', 'RightFoot')]
def yawrot(v, c, s): return [v[0] * c - v[2] * s, v[1], v[0] * s + v[2] * c]
def bake(name, key, t0=0.0, t1=None, step=0.05):
    R = r[key]; F = R['frames']; L = R['len']; t1 = L if t1 is None else min(t1, L)
    def at(t):
        x = t / L * (len(F) - 1); i = min(int(x), len(F) - 2); u = x - i
        return {b: [F[i][b][j] * (1 - u) + F[i + 1][b][j] * u for j in range(3)] for b in F[0]}
    f0 = at(t0)
    right = nrm(U(sub(f0['RightUpLeg'], f0['LeftUpLeg']))); right = nrm([right[0], 0, right[2]])
    fwd = [-right[2], 0, right[0]]      # cross(right, up) with up = +Y  -> (-rz, 0, rx)? check: cross((1,0,0),(0,1,0)) = (0,0,1)
    fwd = [right[1] * 0 - right[2] * 1, 0, right[0] * 1 - right[1] * 0]
    # rotate so fwd -> +Z : angle a with fwd = (sin a, 0, cos a)
    a = math.atan2(fwd[0], fwd[2]); c, s = math.cos(a), math.sin(a)
    leg = math.dist(f0['LeftUpLeg'], f0['LeftLeg']) + math.dist(f0['LeftLeg'], f0['LeftFoot'])
    h0 = U(f0['Hips'])
    n = max(2, int(round((t1 - t0) / step)) + 1); rows = []
    for k in range(n):
        t = t0 + (t1 - t0) * k / (n - 1); f = at(t); o = []
        for p, q in SEG: o += [round(1000 * x) for x in yawrot(nrm(U(sub(f[q], f[p]))), c, s)]
        h = U(f['Hips']); dh = yawrot(sub(h, h0), c, s)
        foot = min(U(f['LeftToe_End'])[1], U(f['RightToe_End'])[1], U(f['LeftFoot'])[1], U(f['RightFoot'])[1])
        ground = min(U(f0['LeftToe_End'])[1], U(f0['RightToe_End'])[1])
        o += [round(1000 * (h[1] - ground) / leg), round(1000 * dh[2] / leg), round(1000 * dh[0] / leg)]
        rows.append(','.join(map(str, o)))
    print(name, '%.2fs' % (t1 - t0), n, 'frames', 'hips start %.2f end %.2f leg' % ((h0[1] - ground) / leg, int(rows[-1].split(',')[-3]) / 1000), 'moved fwd %.2f right %.2f' % (int(rows[-1].split(',')[-2]) / 1000, int(rows[-1].split(',')[-1]) / 1000))
    return f'        internal static readonly Clip98 {name} = new Clip98("{name}", {t1 - t0:.2f}f, "' + ';'.join(rows) + '");\n'
out = ''
out += bake('HitLight', 'Hit_Reaction')
out += bake('HitHeavy', 'Hit_Reaction_2', 0.0, 1.6)
out += bake('DeathFrontHead', 'Death_From_Front_Headshot')
out += bake('DeathBackHead', 'Death_From_Back_Headshot')
out += bake('DeathCrouchHead', 'Death_Crouching_Headshot_Front')
out += bake('DeathForward', 'Standing_Death_Forward_02')
out += bake('DeathLeft', 'Standing_Death_Left_02')
out += bake('Dying', 'Dying_1')
out += bake('KnockedOut', 'Knocked_Out', 0.0, 3.0)
out += bake('BlownBack', 'Rifle_Hit_To_Back')
out += bake('KneelBlownBack', 'Rifle_Kneel_Hit_To_Back')
src = '''// Rage Engine 0.98 - motion capture for the reactions and the deaths, baked from the Mixamo clips the mod's owner
// supplied (tools: fbxread.py + bake98.py). Per frame: 13 bone directions in his own facing frame (thousandths), then
// hips height, forward and sideways travel, in leg lengths.
namespace RageEngine
{
    internal static class Clips98
    {
''' + out + '''    }
}
'''
open('/home/claude/rageengine/src/RageEngine/Clips98.cs', 'w').write(src)
