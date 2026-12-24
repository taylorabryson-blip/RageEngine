# Minimal binary FBX (7.x) reader: skeleton + animation -> world joint positions per frame.
import struct, zlib, math, sys, json, re
import numpy as np

def parse(path):
    d = open(path, 'rb').read()
    ver = struct.unpack_from('<I', d, 23)[0]
    big = ver >= 7500
    def prop(o):
        t = chr(d[o]); o += 1
        if t == 'Y': return struct.unpack_from('<h', d, o)[0], o + 2
        if t == 'C': return d[o] != 0, o + 1
        if t == 'I': return struct.unpack_from('<i', d, o)[0], o + 4
        if t == 'F': return struct.unpack_from('<f', d, o)[0], o + 4
        if t == 'D': return struct.unpack_from('<d', d, o)[0], o + 8
        if t == 'L': return struct.unpack_from('<q', d, o)[0], o + 8
        if t in 'SR':
            n = struct.unpack_from('<I', d, o)[0]; o += 4; b = d[o:o + n]
            return (b.decode('utf8', 'replace') if t == 'S' else b), o + n
        if t in 'fdlib':
            n, enc, cl = struct.unpack_from('<III', d, o); o += 12; raw = d[o:o + cl]; o += cl
            if enc == 1: raw = zlib.decompress(raw)
            dt = {'f': '<f4', 'd': '<f8', 'l': '<i8', 'i': '<i4', 'b': 'u1'}[t]
            return np.frombuffer(raw, dt, n), o
        raise ValueError(t)
    def node(o):
        if big: end, np_, pl = struct.unpack_from('<QQQ', d, o); o += 24
        else: end, np_, pl = struct.unpack_from('<III', d, o); o += 12
        nl = d[o]; o += 1; name = d[o:o + nl].decode(); o += nl
        if end == 0: return None, o
        props = []
        for _ in range(np_):
            v, o = prop(o); props.append(v)
        kids = []
        while o < end:
            k, o2 = node(o)
            if k is None: o = o2; break
            kids.append(k); o = o2
        return (name, props, kids), end
    o = 27; top = []
    while o < len(d) - 13:
        n, o2 = node(o)
        if n is None: break
        top.append(n); o = o2
    return top

def child(n, name): return [k for k in n[2] if k[0] == name]

def props70(n):
    out = {}
    for p in child(n, 'Properties70'):
        for q in p[2]:
            v = q[1]; out[v[0]] = v[4:]
    return out

def euler(r, order=0):
    x, y, z = [math.radians(a) for a in r]
    Rx = np.array([[1, 0, 0], [0, math.cos(x), -math.sin(x)], [0, math.sin(x), math.cos(x)]])
    Ry = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]])
    Rz = np.array([[math.cos(z), -math.sin(z), 0], [math.sin(z), math.cos(z), 0], [0, 0, 1]])
    assert order == 0
    return Rz @ Ry @ Rx

def load(path):
    top = parse(path)
    objs = {}; conns = []
    gs = [n for n in top if n[0] == 'GlobalSettings']
    fps = 30.0
    if gs:
        p = props70(gs[0])
        tm = p.get('TimeMode', [None])[0]
        fps = {6: 30.0, 3: 60.0, 10: 24.0, 11: 25.0, 14: 30.0}.get(tm, 30.0) if tm is not None else 30.0
        if 'CustomFrameRate' in p and tm == 14: fps = p['CustomFrameRate'][0]
    for n in top:
        if n[0] == 'Objects':
            for o in n[2]: objs[o[1][0]] = o
        if n[0] == 'Connections':
            for c in n[2]: conns.append(c[1])
    models = {i: o for i, o in objs.items() if o[0] == 'Model'}
    parent = {}; curvenodes = {}  # model id -> {'Lcl Translation': cn id}
    cn_curves = {}
    for c in conns:
        kind, a, b = c[0], c[1], c[2]
        if kind == 'OO' and a in models and (b in models): parent[a] = b
        if kind == 'OP' and a in objs and objs[a][0] == 'AnimationCurveNode' and b in models:
            curvenodes.setdefault(b, {})[c[3]] = a
        if kind == 'OP' and a in objs and objs[a][0] == 'AnimationCurve' and b in objs and objs[b][0] == 'AnimationCurveNode':
            cn_curves.setdefault(b, {})[c[3]] = a
    TICK = 46186158000
    def curve(cid):
        o = objs[cid]
        t = [k for k in o[2] if k[0] == 'KeyTime'][0][1][0] / TICK
        v = [k for k in o[2] if k[0] == 'KeyValueFloat'][0][1][0].astype(float)
        return t, v
    bones = {}
    tmax = 0
    for mid, m in models.items():
        nm = m[1][1].split('\x00')[0].split(':')[-1]
        p = props70(m)
        base = {'T': list(p.get('Lcl Translation', [0, 0, 0])), 'R': list(p.get('Lcl Rotation', [0, 0, 0])),
                'pre': list(p.get('PreRotation', [0, 0, 0])), 'post': list(p.get('PostRotation', [0, 0, 0])),
                'S': list(p.get('Lcl Scaling', [1, 1, 1])), 'order': p.get('RotationOrder', [0])[0]}
        anim = {}
        for key, cn in curvenodes.get(mid, {}).items():
            cv = cn_curves.get(cn, {})
            chans = []
            for ax in ('d|X', 'd|Y', 'd|Z'):
                chans.append(curve(cv[ax]) if ax in cv else None)
                if ax in cv: tmax = max(tmax, chans[-1][0][-1])
            anim[key] = chans
        bones[mid] = dict(name=nm, base=base, anim=anim, parent=parent.get(mid))
    return bones, tmax, fps

def sample(bones, t):
    def val(b, key, default):
        a = b['anim'].get(key)
        out = list(default)
        if a:
            for i in range(3):
                if a[i] is not None:
                    tt, vv = a[i]; out[i] = float(np.interp(t, tt, vv))
        return out
    cache = {}
    def world(mid):
        if mid in cache: return cache[mid]
        b = bones[mid]
        T = val(b, 'Lcl Translation', b['base']['T']); R = val(b, 'Lcl Rotation', b['base']['R'])
        M = np.eye(4)
        M[:3, :3] = euler(b['base']['pre']) @ euler(R) @ np.linalg.inv(euler(b['base']['post']))
        S = val(b, 'Lcl Scaling', b['base']['S']); M[:3, :3] = M[:3, :3] @ np.diag(S)
        M[:3, 3] = T
        if b['parent'] is not None and b['parent'] in bones: M = world(b['parent']) @ M
        cache[mid] = M; return M
    return {bones[m]['name']: world(m) for m in bones}

if __name__ == '__main__':
    out = {}
    for f in sys.argv[2:]:
        k = re.sub(r'^[0-9a-f]{8}-', '', f.split('/')[-1])[:-4]
        bones, tmax, fps = load(f)
        n = max(2, min(90, round(tmax / 0.05)))
        fr = []
        for i in range(n + 1):
            W = sample(bones, tmax * i / n)
            d = {nm: list(M[:3, 3]) for nm, M in W.items()}
            fr.append(d)
        out[k] = dict(len=tmax, frames=fr)
        h = fr[0]
        print('OK', k, '%.2fs' % tmax, n, 'hips', [round(x, 1) for x in h.get('Hips', [0])], 'head', [round(x, 1) for x in h.get('Head', [0])], 'bones', len(h))
    json.dump(out, open(sys.argv[1], 'w'))
