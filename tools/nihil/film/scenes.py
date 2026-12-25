from sim import *

class Scene:
    name = ''; length = 4.; title = ''; sub = ''
    def __init__(s):
        s.rng = random.Random(hash(s.name) & 0xffff); random.seed(hash(s.name) & 0xffff)
        s.me = Me(); s.bodies = []; s.pf = Puffs(); s.holes = []; s.swords = []; s.snd = []; s.shake = 0.; s.fade_in = .25; s.fade_out = .25
        s.setup()
    def setup(s): pass
    def npc(s, x, z, face=180, **k): b = Body(x, z, face, rng=s.rng, **k); s.bodies.append(b); return b
    def sound(s, t, name, vol=1.): s.snd.append((t, name, vol))
    def update(s, t, dt): pass
    def fx(s, t, o, cam): pass
    view = 'fp'
    def cam(s, t):
        if s.view == 'shoulder':
            me = s.me; j = V(math.sin(t * 61), math.sin(t * 53), 0) * .03 * s.shake
            return look_cam(me.feet + rotY(me.yaw, V(1.0, 2.0, -2.1)) + j, me.feet + rotY(me.yaw, V(.15, 1.2, 3.5)), 60)
        return fp_cam(s.me, s.shake, t)
    def show_me(s): return s.view == 'shoulder'
    def run(s):
        film = Film(s.name); n = int(s.length * FPS); s.t = 0
        for fr in range(n):
            for k in range(SUB):
                t = (fr * SUB + k) * DT; s.t = t
                s.me.tick(DT); s.update(t, DT)
                for b in s.bodies:
                    b.stand_at(t); b.step(DT, s.holes)
                for sw in s.swords:
                    if sw.get('stuck'): continue
                    sw['v'] = sw['v'] + V(0, -9.81 * DT * sw.get('g', 1), 0); sw['p'] = sw['p'] + sw['v'] * DT
                    if sw['p'][1] < .03: sw['p'][1] = .03; sw['v'] *= .3
            t = fr / FPS; s.pf.update(1 / FPS); s.shake *= .8
            cam = s.cam(t); o = []
            s.fx(t, o, cam); s.pf.out(o)
            caps = []
            for b in s.bodies: caps += b.caps()
            for sw in s.swords:
                if not sw.get('gone'): sword(sw['p'], sw['d'] if np.linalg.norm(sw['v']) < 1 else sw['v'], caps)
            caps += s.me.body_caps() if s.show_me() else s.me.arm_caps()
            fade = min(1, (t + 1e-3) / s.fade_in if s.fade_in else 1, (s.length - t) / s.fade_out if s.fade_out else 1)
            film.frame(t, cam, s.holes, caps, o, fade)
        film.close(); return n

def charged_orbs(s, t, o, cam):
    _, R, U, F, _ = cam
    for i in range(2):
        if s.me.fire[i]: orb(o, s.pf, s.me.hw(i), s.me.charge[i], s.me.lvl(i), t, R, U, F, s.rng, 1.8 if s.show_me() else .72)

def move(me, i, a, b, t, t0, d):
    if t0 <= t <= t0 + d + .02: me.hand[i] = lerp(a, b, ss((t - t0) / d))
L0, R0 = V(-.26, -.32, .48), V(.26, -.32, .48); LOW = V(-.32, -.55, .3)

def nearest_part(b, to):
    return min(range(11), key=lambda i: np.linalg.norm(b.p[i] - to))

# ------------------------------------------------------------------ title
class Title(Scene):
    name = 'title'; length = 5.; title = 'NIHIL FORCE 1.0'; sub = 'Darkness for Blade & Sorcery: Nomad'
    def setup(s):
        for x, z in ((-2.5, 6), (1.5, 7), (3.5, 5)): s.npc(x, z)
        s.me.fire = [1, 1]; s.me.charge = [1, 1]; s.me.over = [2, 2]; s.me.hand = [V(-.32, -.22, .42), V(.32, -.22, .42)]
    def show_me(s): return True
    def cam(s, t):
        a = math.radians(200 + t * 9); tgt = V(0, 1.2, .3)
        return look_cam(tgt + V(math.sin(a) * 3.2, .5 - t * .04, math.cos(a) * 3.2), tgt, 55)
    def update(s, t, dt): s.me.hand[0][1] = -.22 + .02 * math.sin(t * 2); s.me.hand[1][1] = -.22 + .02 * math.cos(t * 2)
    def fx(s, t, o, cam):
        charged_orbs(s, t, o, cam)
        for i in range(2):
            if s.rng.random() < .5: s.pf.emit(s.me.feet + V(s.rng.uniform(-1, 1), .02, s.rng.uniform(-1, 1)) * .8, v=UP * .3, life=1.2, s0=.15, s1=.35, a=.5, buoy=.2)

# ------------------------------------------------------------------ charge
class Charge(Scene):
    name = 'charge'; length = 4.; title = 'Charge it'; sub = 'Hold a full charge one more second for the second charge'
    def setup(s):
        for x, z in ((-2, 8), (1.6, 9), (3.5, 7)): s.npc(x, z)
        s.me.hand[0] = LOW.copy(); s.me.pitch = 12
    def update(s, t, dt):
        s.me.fire[1] = t > .3; move(s.me, 1, R0, V(.12, -.2, .4), t, .3, .6)
        if s.me.over[1] >= 1 and not getattr(s, 'lv2', 0): s.lv2 = 1; s.sound(t, 'NF_Ignite', .8); s.shake = .6
    def fx(s, t, o, cam): charged_orbs(s, t, o, cam)

# ------------------------------------------------------------------ Black Vortex + throw
class Vortex(Scene):
    name = 'vortex'; view = 'shoulder'; length = 5.2; title = 'Black Vortex'; sub = 'Hold a charged hand out at someone: they are dragged to your hand'
    def setup(s):
        s.v = s.npc(.6, 7.5); s.npc(-3, 11); s.npc(3.4, 12); s.me.hand[0] = LOW.copy(); s.me.fire[1] = 1; s.me.charge[1] = .8; s.held = None; s.thrown = 0
    def update(s, t, dt):
        me = s.me; move(me, 1, R0, V(.18, -.12, .55), t, .1, .5)
        if t > .9 and s.held is None and not s.thrown:
            if not s.v.rag: s.v.go_rag(); s.sound(t, 'NF_Pull'); s.idx = 2
            s.v.steer = (s.idx, me.hw(1) + rotY(me.yaw, V(0, 0, .12)), 9.)
            if np.linalg.norm(s.v.p[s.idx] - me.hw(1)) < .4: s.held = s.idx; s.v.steer = None; s.sound(t, 'NF_Command', .7); s.shake = .5
        if s.held is not None: s.v.pin = (s.held, me.hw(1) + rotY(me.yaw, V(0, .05, .26)))
        if t > 3.0: move(me, 1, V(.18, -.12, .55), V(.2, -.22, .3), t, 3.0, .25)
        if t > 3.35 and s.held is not None:
            move(me, 1, V(.2, -.22, .3), V(.14, -.1, .72), t, 3.35, .1)
            if t > 3.45: s.v.pin = None; s.held = None; s.thrown = 1; s.v.v[:] = rotY(me.yaw, V(0, .2, 1)) * 18; s.v.v[:, 1] += 3; s.sound(t, 'NF_Dust', .6); s.shake = .8
    def fx(s, t, o, cam):
        _, R, U, F, _ = cam; charged_orbs(s, t, o, cam)
        if s.v.rag and s.held is None and not s.thrown: tether(o, s.me.hw(1), s.v.p[s.idx], t)
        if s.held is not None: choke(o, s.v.p[s.held], t, R, U); body_flames(s.pf, s.v, s.rng, .5)
        if s.thrown: body_flames(s.pf, s.v, s.rng, .6)

# ------------------------------------------------------------------ slam
class Slam(Scene):
    name = 'slam'; view = 'shoulder'; length = 4.; title = 'Swipe down to slam'; sub = 'Holding someone: push to throw, down to slam, sideways or up to toss'
    def setup(s):
        s.v = s.npc(-.4, 5.5); s.npc(2.8, 10); s.me.hand[0] = LOW.copy(); s.me.fire[1] = 1; s.me.charge[1] = 1; s.held = None; s.slam = 0; s.hit = 0; s.me.hand[1] = V(.18, -.08, .55)
    def update(s, t, dt):
        me = s.me
        if t > .2 and s.held is None and not s.slam:
            if not s.v.rag: s.v.go_rag(); s.sound(t, 'NF_Pull'); s.idx = 2
            s.v.steer = (s.idx, me.hw(1), 10.)
            if np.linalg.norm(s.v.p[s.idx] - me.hw(1)) < .4: s.held = s.idx; s.v.steer = None; s.lift = t
        if s.held is not None:
            k = ss((t - s.lift) / .6); s.v.pin = (s.held, me.hw(1) + rotY(me.yaw, V(0, .15 * k + .05, .26)))
        move(me, 1, V(.18, -.08, .55), V(.2, .12, .55), t, 1.4, .5)
        if t > 2.2 and s.held is not None:
            s.v.pin = None; s.held = None; s.slam = 1; s.v.v[:] = rotY(me.yaw, V(0, -22, 2.5)); s.sound(t, 'NF_Command', .8)
        move(me, 1, V(.2, .12, .55), V(.22, -.5, .5), t, 2.15, .12)
        if s.slam and not s.hit and s.v.p[0][1] < .3: s.hit = 1; s.shake = 1.4; s.sound(t, 'NF_Dust', 1.); burst(s.pf, s.v.center() - V(0, .5, 0), 70, 6, s.rng, up=.5)
    def fx(s, t, o, cam):
        _, R, U, F, _ = cam; charged_orbs(s, t, o, cam)
        if s.v.rag and s.held is None and not s.slam: tether(o, s.me.hw(1), s.v.p[s.idx], t)
        if s.held is not None: choke(o, s.v.p[s.held], t, R, U); body_flames(s.pf, s.v, s.rng, .5)

# ------------------------------------------------------------------ swallow
class Swallow(Scene):
    name = 'swallow'; view = 'shoulder'; length = 5.; title = 'Squeeze grip: swallow'; sub = 'Every soul you take is a pale light on your wrist'
    def setup(s):
        s.v = s.npc(.3, 6); s.npc(-3, 12); s.me.hand[0] = LOW.copy(); s.me.fire[1] = 1; s.me.charge[1] = 1; s.held = None; s.eat = None; s.me.hand[1] = V(.16, -.1, .55)
    def update(s, t, dt):
        me = s.me
        if t > .2 and s.held is None and s.eat is None:
            if not s.v.rag: s.v.go_rag(); s.sound(t, 'NF_Pull'); s.idx = 1
            s.v.steer = (s.idx, me.hw(1), 10.)
            if np.linalg.norm(s.v.p[s.idx] - me.hw(1)) < .4: s.held = s.idx; s.v.steer = None
        if s.held is not None: s.v.pin = (s.held, me.hw(1) + rotY(me.yaw, V(0, .05, .26)))
        if t > 2.0 and s.held is not None and s.eat is None: s.eat = t; s.sound(t, 'NF_Rise', .8); s.me.fist[1] = 1
        if s.eat is not None and not s.v.gone:
            k = (t - s.eat) / .9; s.v.dark = min(1, k * 2); s.v.scale = max(.05, 1 - k ** 1.6); s.v.pin = None
            tgt = me.hw(1); s.v.p += (tgt - s.v.p) * min(1, dt * (2 + 10 * k)); s.v.v *= .5
            if k >= 1: s.v.gone = True; me.souls = 1; s.sound(t, 'NF_SightOn', .6); s.shake = .5
        if t > 3.3: move(me, 0, LOW, V(-.1, -.12, .38), t, 3.3, .5); move(me, 1, V(.16, -.1, .55), V(.3, -.4, .4), t, 3.2, .4)
    def fx(s, t, o, cam):
        _, R, U, F, _ = cam; charged_orbs(s, t, o, cam)
        if s.v.rag and s.held is None and s.eat is None: tether(o, s.me.hw(1), s.v.p[s.idx], t)
        if s.held is not None and s.eat is None: choke(o, s.v.p[s.held], t, R, U)
        if s.eat is not None and not s.v.gone:
            for i in range(11):
                if s.rng.random() < .8: s.pf.emit(s.v.p[i], v=(s.me.hw(1) - s.v.p[i]) * 3, life=.3, s0=.12 * s.v.scale + .03, s1=.02, a=.8, drag=0)
        if s.me.souls: wrist(o, s.me, t, s.me.souls, 0)

def wrist(o, me, t, souls, items):
    h = me.hw(0); el = me.head() + rotY(me.yaw, V(-.36, -.62, me.hand[0][2] - .32)); d = nrm(h - el); w = h - d * .17
    side = nrm(np.cross(UP, d)); up = np.cross(d, side)
    for i in range(souls):
        a = i * 1.3 + t * .6; p = w + (side * math.cos(a) + up * math.sin(a)) * .062
        o.append(pk(p, .02, .85, (.85, .87, .92), 1)); o.append(pk(p, .06, .25, (.6, .62, .7), 1))
    for i in range(items):
        a = i * .9 - t * .8; p = w - d * .05 + (side * math.cos(a) + up * math.sin(a)) * .07
        o.append(pk(p, .01, .6, GREY, 1))

# ------------------------------------------------------------------ Black Hole
class Hole(Scene):
    name = 'hole'; length = 7.; title = 'Black Hole'; sub = 'Crouch with a charged hand on the floor. It spreads and swallows everything'
    def setup(s):
        for x, z in ((-2.2, 3), (1.8, 3.6), (-4.5, 6), (4.2, 5.5), (0, 7), (-1.5, -3), (2.8, -2.5), (-6, 1)): s.npc(x, z, face=math.degrees(math.atan2(-x, -z)))
        for x, z in ((-1, 2), (2.5, 1.5), (-3, -1), (3.5, 4.5)): s.swords.append({'p': V(x, .03, z), 'v': V(0, 0, 0), 'd': V(s.rng.uniform(-1, 1), 0, s.rng.uniform(-1, 1)), 'g': 1})
        s.me.fire[1] = 1; s.me.charge[1] = 1; s.r = 0; s.at = None
    def show_me(s): return True
    def cam(s, t):
        a = math.radians(150 - t * 7); tgt = V(0, .2, 1.5)
        return look_cam(tgt + V(math.sin(a) * 7, 3.6 - t * .1, math.cos(a) * 7), tgt, 60)
    def update(s, t, dt):
        me = s.me; me.crouch = ss((t - .2) / .5)
        move(me, 1, R0, V(.25, -.95, .55), t, .3, .5); move(me, 0, L0, V(-.28, -.75, .35), t, .3, .5)
        if t > .85:
            if s.at is None: s.at = me.hw(1); s.sound(t, 'NF_Pull', 1.); s.sound(t + .4, 'NF_Rise', .9); s.shake = 1
            s.r = min(8, s.r + 3.2 * dt); s.holes = [(s.at[0], s.at[2], s.r, 1.)]
            for b in s.bodies:
                if not b.gone and math.hypot(b.p[0][0] - s.at[0], b.p[0][2] - s.at[2]) < s.r - .2:
                    if not b.rag: b.go_rag(); b.v[:] += UP * .5; s.sound(t, 'NF_Dust', .35)
                    b.dark = min(1, b.dark + dt * .8)
                    if b.p[2][1] < -1.6: b.gone = True
            for sw in s.swords:
                d = s.at - sw['p']; d[1] = 0
                if np.linalg.norm(d) < s.r: sw['v'] = nrm(d) * 2 + V(0, -.3, 0); sw['g'] = 0
                if sw['p'][1] < -.6: sw['gone'] = True
        if t > 6.2: s.fade_out = .6
    def fx(s, t, o, cam):
        _, R, U, F, _ = cam; charged_orbs(s, t, o, cam)
        for h in s.holes: hole_fx(o, s.pf, h, t, s.rng, s.bodies)
        for b in s.bodies:
            if b.rag and not b.gone: body_flames(s.pf, b, s.rng, .4)

# ------------------------------------------------------------------ Dark Matter
class Matter(Scene):
    name = 'matter'; length = 5.6; title = 'Dark Matter'; sub = 'Push: everyone near where it lands is crushed into one point'
    def setup(s):
        for x, z in ((-1, 7.5), (.6, 8.3), (1.9, 7.1), (-2.2, 8.9), (.2, 9.7), (2.6, 9.1)): s.npc(x, z)
        s.me.hand[0] = LOW.copy(); s.me.fire[1] = 1; s.me.charge[1] = 1; s.ball = None; s.hit = None; s.pt = V(.2, 1.4, 8.4); s.me.pitch = 4
    def update(s, t, dt):
        me = s.me; move(me, 1, R0, V(.22, -.22, .3), t, .3, .3); move(me, 1, V(.22, -.22, .3), V(.14, -.12, .72), t, .75, .1)
        if t > .82 and s.ball is None and s.hit is None:
            s.ball = me.hw(1).copy(); s.bv = nrm(s.pt - s.ball) * 22; me.fire[1] = 0; s.sound(t, 'NF_Command', .9); s.shake = .5
        if s.ball is not None:
            s.ball = s.ball + s.bv * dt
            if np.linalg.norm(s.ball - s.pt) < .6: s.hit = t; s.ball = None; s.sound(t, 'NF_Pull', 1.); s.sound(t, 'NF_Rise', .7); s.shake = .8
        if s.hit is not None:
            k = t - s.hit
            if k < 1.:
                for b in s.bodies:
                    if not b.rag: b.go_rag()
                    for i in range(11): b.v[i] += ((s.pt - b.p[i]) * 9 - b.v[i]) * min(1, 6 * dt) + UP * 9.81 * dt
                    b.dark = min(.6, b.dark + dt * .6)
            elif not getattr(s, 'boom', 0):
                s.boom = 1; s.sound(t, 'NF_Dust', 1.); s.shake = 2.
                for b in s.bodies:
                    d = b.center() - s.pt; d[1] = 0; d = nrm(d); b.v[:] = d * 7 + UP * 2.2
                burst(s.pf, s.pt, 120, 10, s.rng, size=.35)
    def fx(s, t, o, cam):
        _, R, U, F, _ = cam; charged_orbs(s, t, o, cam)
        if s.ball is not None:
            orb(o, s.pf, s.ball, 1, 2, t, R, U, F, s.rng, 2.2)
            for i in range(3): s.pf.emit(s.ball + rsph(s.rng) * .1, v=-s.bv * .05, life=.5, s0=.15, s1=.35, a=.7, drag=2)
        if s.hit is not None and t - s.hit < 1.:
            k = t - s.hit; r = .25 + .5 * ss(k)
            orb(o, s.pf, s.pt, 1, 2, t * 1.6, R, U, F, s.rng, 2.5 + 9 * ss(k))
            for i in range(10):
                d = rsph(s.rng); s.pf.emit(s.pt + nrm(d) * s.rng.uniform(3, 6), v=-nrm(d) * 9, life=.45, s0=.25, s1=.05, a=.6, drag=0)
                if i % 3 == 0: s.pf.emit(s.pt + nrm(d) * 4, v=-nrm(d) * 9, life=.4, s0=.015, s1=.005, a=.7, col=GREY, add=1, drag=0)
        for b in s.bodies:
            if b.rag and not b.gone: body_flames(s.pf, b, s.rng, .3)

# ------------------------------------------------------------------ Liberation
class Liberation(Scene):
    name = 'liberation'; view = 'shoulder'; length = 5.; title = 'Liberation'; sub = 'Swipe left: everything you swallowed flies back out'
    def setup(s):
        for x, z in ((-2.5, 9), (-.5, 10), (1.6, 9.4), (3.2, 11), (.6, 12.5)): s.npc(x, z)
        s.me.hand[0] = LOW.copy(); s.me.fire[1] = 1; s.me.charge[1] = 1; s.open = None; s.next = 0; s.shot = 0; s.me.items = 12; s.me.hand[1] = V(.32, -.18, .5)
    def update(s, t, dt):
        me = s.me; move(me, 1, V(.32, -.18, .5), V(-.18, -.2, .48), t, .6, .16)
        if t > .76 and s.open is None: s.open = t; s.sound(t, 'NF_Pull', .9); s.shake = .6
        if s.open is not None and t > s.open + .35 and t < s.open + 2.4 and t > s.next:
            s.next = t + .09; at = me.head() + V(.7, -.15, 2.4) + V(s.rng.uniform(-.25, .25), s.rng.uniform(-.2, .2), 0)
            tgt = [b for b in s.bodies if not b.rag] or s.bodies; b = tgt[s.shot % len(tgt)]; s.shot += 1; me.items = max(0, me.items - 1)
            s.swords.append({'p': at, 'v': nrm(b.center() - at) * 30 + V(0, 1.2, 0), 'd': V(0, 0, 1), 'g': .3, 'to': b}); s.sound(t, 'NF_Command', .35)
        for sw in s.swords:
            b = sw.get('to')
            if b is not None and not sw.get('stuck') and np.linalg.norm(sw['p'] - b.center()) < .45:
                if not b.rag: b.go_rag(); s.sound(t, 'NF_Dust', .5)
                b.v[:] += nrm(sw['v']) * 7; sw['stuck'] = 1; sw['d'] = nrm(sw['v']); sw['v'] = V(0, 0, 0); sw['gone'] = s.rng.random() < .5
    def fx(s, t, o, cam):
        _, R, U, F, _ = cam; charged_orbs(s, t, o, cam)
        if s.open is not None:
            k = ss((t - s.open) / .35) * (1 - ss((t - s.open - 2.5) / .4)); at = s.me.head() + V(.7, -.15, 2.4)
            if k > .01:
                orb(o, s.pf, at, 1, 2, t * 1.3, R, U, F, s.rng, 3.6 * k)
        for sw in s.swords:
            if not sw.get('stuck') and np.linalg.norm(sw['v']) > 5:
                s.pf.emit(sw['p'], v=sw['v'] * .05, life=.4, s0=.08, s1=.2, a=.75, st=-sw['v'] * .025, drag=3); o.append(pk(sw['p'], .012, .5, GREY, 1, st=-sw['v'] * .02))
        for b in s.bodies:
            if b.rag: body_flames(s.pf, b, s.rng, .25)
        
# ------------------------------------------------------------------ Rise
class Rise(Scene):
    name = 'rise'; length = 5.; title = 'Rise'; sub = 'Swipe up: a swallowed soul comes back as your risen. Second charge: all of them'
    def setup(s):
        s.me.hand[0] = LOW.copy(); s.me.fire[1] = 1; s.me.charge[1] = 1; s.r = None; s.me.pitch = 9
        for x, z in ((-2, 12), (2.4, 13)): s.npc(x, z)
    def update(s, t, dt):
        me = s.me; move(me, 1, R0, V(.2, -.45, .5), t, .1, .3); move(me, 1, V(.2, -.45, .5), V(.2, .05, .52), t, .55, .14); move(me, 1, V(.2, .05, .52), V(.36, -.42, .32), t, 1.0, .6)
        if t > .7 and s.r is None:
            s.r = s.npc(.3, 2.6, face=0); s.r.dark = 1; s.r.t0 = t; s.sound(t, 'NF_Rise', 1.); s.shake = .6; s.holes = [(.3, 2.6, .01, 1.)]
        if s.r is not None:
            k = t - s.r.t0; up = -1.9 * (1 - ss(k / 1.6)); s.r.base = V(.3, up, 2.6); s.r.face = 180 * (1 - ss((k - 1.8) / .8))
            hr = .9 * ss(k / .3) * (1 - ss((k - 1.6) / .8)); s.holes = [(.3, 2.6, hr, 1.)] if hr > .02 else []
    def fx(s, t, o, cam):
        _, R, U, F, _ = cam; charged_orbs(s, t, o, cam)
        for h in s.holes:
            if h[2] > .1: hole_fx(o, s.pf, h, t, s.rng, [])
        if s.r is not None:
            body_flames(s.pf, s.r, s.rng, 1.); body_flames(s.pf, s.r, s.rng, 1.)
            hd = s.r.p[2]; fwd = rotY(s.r.face, V(0, 0, 1))
            for sx in (-.035, .035): o.append(pk(hd + rotY(s.r.face, V(sx, .02, .09)), .014, .9, (.88, .9, .95), 1)); o.append(pk(hd + rotY(s.r.face, V(sx, .02, .09)), .05, .2, (.7, .7, .8), 1))

# ------------------------------------------------------------------ Yank
class Yank(Scene):
    name = 'yank'; view = 'shoulder'; length = 5.; title = 'Both hands yanked back'; sub = 'Up to six people in front of you land at your feet'
    def setup(s):
        for i, (x, z) in enumerate(((-4.5, 12), (-1.8, 14), (.6, 11), (2.8, 15), (5, 12.5), (-.4, 17))): s.npc(x, z)
        s.me.fire = [1, 1]; s.me.charge = [1, 1]; s.go = None; s.me.pitch = 3
    def update(s, t, dt):
        me = s.me; move(me, 0, L0, V(-.22, -.16, .66), t, .1, .5); move(me, 1, R0, V(.22, -.16, .66), t, .1, .5)
        move(me, 0, V(-.22, -.16, .66), V(-.34, -.3, .2), t, 1.3, .14); move(me, 1, V(.22, -.16, .66), V(.34, -.3, .2), t, 1.3, .14)
        if t > 1.38 and s.go is None:
            s.go = t; s.sound(t, 'NF_Pull', 1.); s.sound(t + .05, 'NF_Command', .8); s.shake = 1.2
            for i, b in enumerate(s.bodies):
                b.go_rag(); spot = V((i - 2.5) * .75, .5, 2.2 + .3 * (i % 2)); d = spot - b.center(); T = .55
                b.v[:] = d / T + UP * 9.81 * T * .5
        if s.go is not None and t - s.go > .5 and not getattr(s, 'land', 0):
            s.land = 1; s.sound(t, 'NF_Dust', .9); s.shake = .8
            for b in s.bodies: b.v[:] *= .08; b.v[:, 1] -= 2
    def fx(s, t, o, cam):
        charged_orbs(s, t, o, cam)
        if s.go is not None and t - s.go < .45:
            for i, b in enumerate(s.bodies): tether(o, s.me.hw(i % 2), b.p[2], t, 1 - (t - s.go) / .45)
        if s.go is not None and 0.45 < t - s.go < .6:
            for b in s.bodies: burst(s.pf, b.center() - V(0, .4, 0), 6, 3, s.rng, up=.3, size=.18)
        for b in s.bodies:
            if b.rag: body_flames(s.pf, b, s.rng, .3)

# ------------------------------------------------------------------ Dark Fist
class Fist(Scene):
    name = 'fist'; length = 4.; title = 'Dark Fist'; sub = 'Not charging? Make a fist. It burns, kills their spell and drags them in'
    def setup(s): s.v = s.npc(.15, 1.25); s.npc(-2.4, 8); s.me.fist[1] = 1; s.hit = None; s.me.hand[0] = LOW.copy(); s.me.pitch = 9
    def update(s, t, dt):
        me = s.me; move(me, 1, R0, V(.16, -.22, .22), t, .3, .5); move(me, 1, V(.16, -.22, .22), V(.06, -.16, .72), t, 1.4, .09)
        move(me, 1, V(.06, -.16, .72), V(.2, -.26, .4), t, 1.9, .5)
        if t > 1.47 and s.hit is None:
            s.hit = t; s.v.go_rag(); s.v.v[:] = V(0, 2, 5.5); s.v.v[1] += V(0, 1, 3); s.sound(t, 'NF_Dust', 1.); s.sound(t, 'NF_Ignite', .6); s.shake = 1.5
            burst(s.pf, me.hw(1) + V(0, 0, .25), 40, 4, s.rng, size=.15)
    def fx(s, t, o, cam):
        h = s.me.hw(1)
        for i in range(2): s.pf.emit(h + rsph(s.rng) * .04, v=UP * .5, life=.28, s0=.032, s1=.012, a=.85, st=(0, .07, 0), buoy=1., drag=2.5)
        if s.rng.random() < .4: s.pf.emit(h + rsph(s.rng) * .07, v=UP * .4, life=.4, s0=.006, s1=.003, a=.6, col=GREY, add=1, drag=0)
        if s.hit is not None: body_flames(s.pf, s.v, s.rng, .9)

# ------------------------------------------------------------------ end
class End(Scene):
    name = 'end'; length = 5.; title = 'NIHIL FORCE 1.0'; sub = 'Still in: Disintegrate  ·  Void Sight  ·  merged moves  ·  the Deity'
    def setup(s):
        s.me.fire = [1, 1]; s.me.charge = [1, 1]; s.me.over = [2, 2]; s.me.hand = [V(-.3, -.18, .4), V(.3, -.18, .4)]; s.fade_out = .8
        s.holes = [(0, 0, 3.2, 1.)]
        for x, z in ((-1.3, 2.4), (1.6, 1.8)):
            b = s.npc(x, z, face=180); b.dark = 1
    def show_me(s): return True
    def cam(s, t):
        a = math.radians(170 + t * 6); tgt = V(0, 1.0, .5)
        return look_cam(tgt + V(math.sin(a) * 5.5, 2.4, math.cos(a) * 5.5), tgt, 55)
    def update(s, t, dt): s.me.feet = V(0, 0, 0)
    def fx(s, t, o, cam):
        charged_orbs(s, t, o, cam)
        for h in s.holes: hole_fx(o, s.pf, h, t, s.rng, [])
        for b in s.bodies:
            body_flames(s.pf, b, s.rng, .8); hd = b.p[2]
            for sx in (-.035, .035): o.append(pk(hd + rotY(b.face, V(sx, .02, .09)), .014, .9, (.88, .9, .95), 1))

ALL = [Title, Charge, Vortex, Slam, Swallow, Hole, Matter, Liberation, Rise, Yank, Fist, End]

if __name__ == '__main__':
    import os; os.makedirs('/home/claude/n3d/out', exist_ok=True)
    only = sys.argv[1:] or [c.name for c in ALL]; meta = []
    for C in ALL:
        if C.name not in only: continue
        s = C(); n = s.run(); meta.append({'name': C.name, 'frames': n, 'title': C.title, 'sub': C.sub, 'snd': s.snd}); print(C.name, n, flush=True)
    json.dump(meta, open('/home/claude/n3d/out/meta_' + ('all' if len(only) > 3 else '_'.join(only)) + '.json', 'w'))
