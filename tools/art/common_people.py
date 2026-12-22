"""Shared figure kit for Solderline's art: heads, faces, hair, bodies, Pip and the tutorial glove.

Everything returns lists of sdf.Part, so scenes can add them to their own parts:

    from common_people import *
    parts += place(pip('wave'), x=-.4, y=.3, s=.5, ry=20)          # Pip, whole body, feet at y = -.92
    parts += place(bust(skin=SKIN[4], hair='bob', hair_col='#2A1E22', shirt='#2FA79A'), s=.6)
    parts += place(figure(skin=SKIN[2], hair='crop', shirt='#FF8A4C', arms='up'), x=.8, s=.7)   # feet at y = 0

Faces look towards +Z. Lengths follow the approved sample head (centre y .3, about .36 wide).
"""
from __future__ import annotations
from sdf import *

# Seven skin steps, very light to very deep (base colours; the light lifts them a little).
SKIN = ['#E9AF93', '#DD9977', '#CF8E66', '#B4754D', '#8F5A3A', '#774832', '#573428']
YEL, RUB, LCD, INK = '#FFB413', '#8A4E1A', '#A9EDB8', '#16333A'


# ---- operations
def smax(k, *fs):
    """Smooth intersection: rounds the edge where the shapes meet."""
    def f(p):
        d = fs[0](p)
        for g in fs[1:]:
            e = g(p); h = np.maximum(k - np.abs(d - e), 0) / k; d = np.maximum(d, e) + h * h * k * .25
        return d
    return f
def neg(f): return lambda p: -f(p)
def carve(k, f, *gs): return smax(k, f, *[neg(g) for g in gs])
def grow(f, t): return lambda p: f(p) - F(t)
def bound(f, c, r, m=.36):
    """Skip an expensive shape where it is far away; the shape must lie inside the ball (c, r)."""
    c = V(*c)
    def g(p):
        d = length(p - c) - F(r); k = d < m; out = d.copy()
        if k.any(): out[k] = f(p[k])
        return out
    return g
def surf(f, x, y, z=1.2):
    """z of the first surface met when looking along -Z at (x, y)."""
    for _ in range(80):
        d = float(f(np.array([[x, y, z]], F))[0]); z -= d * .9
        if d < .0008: break
    return z
def on(f, pts, r, lift=0., r2=None):
    """A rounded stroke that follows the surface of f through [(x, y), ...]; r2 is the radius at both ends."""
    P = [(x, y, surf(f, x, y) + lift) for x, y in pts]; n = len(P) - 1; r2 = r if r2 is None else r2
    rad = [r2 + (r - r2) * np.sin(np.pi * i / n) for i in range(n + 1)]
    return union(*[capsule(P[i], P[i + 1], rad[i], rad[i + 1]) for i in range(n)])
def dot(f, x, y, rx, ry, rz=.025, lift=0.): return at(ellipsoid(rx, ry, rz), x, y, surf(f, x, y) + lift)
def curve(x0, x1, fn, n=7): return [(float(x), float(fn(x))) for x in np.linspace(x0, x1, n)]
def poly(P, z=1., e=.02): return at(prism(P, 1., e), 0, 0, z)
def layer(f, t, reg, k=.02):
    """A raised layer of cloth: f grown by t, only inside the region."""
    return smax(k, grow(f, t), reg)
def bezier(a, b, c, d, n=9):
    a, b, c, d = map(lambda q: np.array(q, float), (a, b, c, d))
    return [tuple((1 - t) ** 3 * a + 3 * (1 - t) ** 2 * t * b + 3 * (1 - t) * t * t * c + t ** 3 * d) for t in np.linspace(0, 1, n)]
def star_poly(R=1., r=.5, n=5, a0=90):
    return [((R if i % 2 == 0 else r) * np.cos(np.radians(a0 + i * 180 / n)), (R if i % 2 == 0 else r) * np.sin(np.radians(a0 + i * 180 / n))) for i in range(2 * n)]
def star(R=.2, h=.045): return prism(star_poly(R, R * .55), h, min(h, R) * .45)
def direction(v): v = np.array(v, float); return v / np.linalg.norm(v)

def place(parts, x=0, y=0, z=0, s=1., rx=0, ry=0, rz=0):
    """Scale, turn (X, then Y, then Z, degrees) and move a list of Parts. Painted materials move along."""
    a, b, c = np.radians([rx, ry, rz])
    X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]]); Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]]); M = (Z @ Y @ X).astype(F); o = V(x, y, z); out = []
    for q in parts:
        def f(p, g=q.f): return g(((p - o) @ M) / F(s)) * F(s)
        m = q.m
        if m.paint is not None:
            m = Mat('#000000', m.rough, m.metal, m.glow, m.spec, lambda p, N, col, h=q.m.paint: h(((p - o) @ M) / F(s), N @ M, col)); m.color = q.m.color
        out.append(Part(f, m))
    return out


# ---- the head
def skull(jaw=1.):
    return smooth(.12, at(ellipsoid(.36, .41, .36), 0, .3, 0), at(ellipsoid(.27 * jaw, .2 * (1 + (jaw - 1) * .6), .27), 0, .06, .05))

def _mix(a, b, w): return a * (1 - w[:, None]) + b * w[:, None]
def _polyline(p, P):
    d = np.full(len(p), 9, F)
    for a, b in zip(P, P[1:]):
        a, b = V(*a), V(*b); e = b - a; w = p[:, :2] - a; h = np.clip((w @ e) / (e @ e), 0, 1); d = np.minimum(d, np.hypot(w[:, 0] - h * e[0], w[:, 1] - h * e[1]))
    return d
def _age_lines(age):
    L = [[(s * .118, .185), (s * .143, .155), (s * .152, .12), (s * .146, .085)] for s in (-1, 1)]
    if age > 1: L += [[(s * .085, .226), (s * .12, .213), (s * .155, .212), (s * .19, .224)] for s in (-1, 1)] + [[(-.1, .5), (-.04, .51), (.04, .51), (.1, .5)]]
    return L
def skin_paint(skin, blush=.4, freckles=False, ruddy=0., age=0):
    base = srgb(skin); lum = float(base.mean()); rosy = base * .45 + srgb('#E2483C') * (.55 if lum > .12 else .32); dark = base * V(.55, .42, .4)
    fr = [(-.23, .2), (-.18, .165), (-.25, .15), (-.15, .205), (-.2, .23), (.23, .2), (.18, .165), (.25, .15), (.15, .205), (.2, .23), (-.05, .285), (.055, .275), (0, .3)]
    def paint(p, N, c):
        out = np.repeat(c[None], len(p), 0); w = np.zeros(len(p), F)
        for s in (-1, 1): w = np.maximum(w, np.exp(-(((p[:, 0] - s * .225) / .085) ** 2 + ((p[:, 1] - .165) / .062) ** 2)))
        w = w * blush
        nose = np.exp(-(((p[:, 0]) / .07) ** 2 + ((p[:, 1] - .24) / .06) ** 2)) * (.22 + ruddy)
        ear = np.clip((np.abs(p[:, 0]) - .33) / .06, 0, 1) * ((p[:, 1] < .4) & (p[:, 1] > .1)) * (.2 + ruddy * 1.4)
        w = np.where(p[:, 2] > 0, np.maximum(w, nose), 0); w = np.maximum(w, ear); w = np.maximum(w, ruddy * .45 * (p[:, 1] > -.05))
        out = _mix(out, rosy, np.clip(w, 0, .9))
        if age:
            for q in _age_lines(age): out = _mix(out, base * V(.62, .47, .43), .62 * np.clip((.0125 - _polyline(p, q)) / .009, 0, 1) * (p[:, 2] > .1))
        if freckles:
            for x, y in fr: out = _mix(out, dark, .75 * np.clip((.0135 - np.hypot(p[:, 0] - x, p[:, 1] - y)) / .004, 0, 1) * (p[:, 2] > .1))
        return out.astype(F)
    return paint

def _half_moon(a, b, yt):
    """Mouth opening: width 2a, depth b, straight upper edge at yt."""
    def f(p):
        y = p[:, 1] - yt; d = (np.hypot(p[:, 0] / a, np.minimum(y, 0) / b) - 1) * min(a, b)
        return np.maximum(d, y)
    return f
def _oval(a, b, x0, y0): return lambda p: (np.hypot((p[:, 0] - x0) / a, (p[:, 1] - y0) / b) - 1) * min(a, b)

def head(skin=SKIN[1], eyes='open', brows='calm', mouth='smile', brow_col='#3A2A2A', lashes=False, age=0, freckles=False, blush=.4,
         ruddy=0., jaw=1., lip='#9A3F3C', nose=1., brow_r=.02, neck=True, look=0.):
    """Skin, eyes, brows and mouth.
    eyes: open, happy, closed, narrow, wide. brows: calm, up, cross, one_up, one_down, sad, sly.
    mouth: smile, small, flat, grin, laugh, shout, purse, puff, sly, bite, cool, oh, frown. age 0-2 adds soft lines."""
    sk = skull(jaw); face = smooth(.05, sk, at(ellipsoid(.055 * nose, .055 * nose, .07 * nose), 0, .235, .365))
    if mouth == 'puff': face = smooth(.08, face, *[at(ellipsoid(.12, .11, .1), s * .19, .11, .22) for s in (-1, 1)])
    ears = union(*[at(ellipsoid(.05, .085, .07), s * .365, .26, -.01) for s in (-1, 1)]); extra = []; P = []
    if neck: ears = union(ears, at(cyl(.135, .22, .03), 0, -.12, -.01))
    lipm = mat(lip, rough=.4); lids = []; opening = None; yl = .105
    line = lambda pts, r, e: extra.append((on(sk, pts, r, 0, e), lipm))
    if mouth == 'smile': line(curve(-.095, .095, lambda x: yl - .012 + .045 * (x / .095) ** 2), .023, .015)
    elif mouth == 'small': line(curve(-.065, .065, lambda x: yl + .025 * (x / .065) ** 2), .0225, .015)
    elif mouth == 'cool': line(curve(-.065, .065, lambda x: yl + .008 + .008 * (x / .065) ** 2), .0235, .013)
    elif mouth == 'flat': line(curve(-.075, .075, lambda x: yl + .008), .0225, .016)
    elif mouth == 'frown': line(curve(-.08, .08, lambda x: yl + .025 - .04 * (x / .08) ** 2), .0225, .015)
    elif mouth == 'sly': line([(-.07, .1), (-.035, .094), (0, .094), (.04, .103), (.08, .127), (.105, .155)], .0225, .014)
    elif mouth == 'purse': extra.append((smooth(.02, dot(sk, -.018, .115, .034, .026, .03), dot(sk, .018, .115, .034, .026, .03), dot(sk, 0, .092, .034, .022, .03)), lipm))
    elif mouth == 'puff': extra.append((dot(sk, 0, .105, .034, .022, .024, .02), lipm))
    elif mouth == 'oh': opening = (_oval(.05, .06, 0, .1), 0, 0)
    elif mouth == 'grin': opening = (_half_moon(.125, .088, .148), .148, .05)
    elif mouth == 'laugh': opening = (_half_moon(.13, .125, .158), .158, .04)
    elif mouth == 'shout': opening = (smax(.03, _oval(.115, .1, 0, .085), lambda p: p[:, 1] - .15), .15, .035)
    elif mouth == 'bite': opening = (_half_moon(.095, .045, .13), .13, .1)
    if opening is not None:
        reg, top, teeth = opening; whole = face; face = carve(.012, whole, lambda p: np.maximum(reg(p), -p[:, 2]))
        def pm(p, N, c):
            out = np.repeat(srgb('#5E1420')[None], len(p), 0)
            if 0 < teeth < .06: out = np.where((np.hypot(p[:, 0] / .075, (p[:, 1] - (top - .125)) / .045) < 1)[:, None], srgb('#E0606A'), out)
            if teeth: out = np.where((p[:, 1] > top - teeth)[:, None], srgb('#FFF6EA'), out)
            return out.astype(F)
        extra.append((lambda p: np.maximum(np.maximum(whole(p) + F(.028), reg(p) - F(.012)), -p[:, 2]), mat('#5E1420', rough=.4, glow=.32, paint=pm)))
        if mouth == 'bite': line(curve(-.09, .09, lambda x: .072 + .03 * (x / .09) ** 2), .02, .012)
    P.append(Part(union(face, ears), mat(skin, rough=.55, paint=skin_paint(skin, blush, freckles, ruddy, age))))
    shade_m = mat(skin, rough=.6); shade_m.color = (srgb(skin) * V(.72, .6, .56)).astype(F)
    # eyes
    ey = .3; ex = .14; E = []; G = []
    if eyes in ('open', 'wide', 'narrow'):
        rx, ry = dict(open=(.045, .06), wide=(.052, .07), narrow=(.046, .034))[eyes]
        for s in (-1, 1):
            z = surf(sk, s * ex, ey); E.append(at(ellipsoid(rx, ry, .03), s * ex + look, ey, z)); G.append(at(ellipsoid(.0145, .0165, .012), s * ex + look - .014, ey + ry * .4, z + .0235))
            if eyes == 'narrow': lids.append(on(sk, [(s * (ex - .065), ey + .022), (s * ex, ey + .034), (s * (ex + .065), ey + .036)], .017, .012, .012))
    elif eyes == 'happy': E += [on(sk, curve(s * ex - .055, s * ex + .055, lambda x: ey + .025 - .05 * ((x - s * ex) / .055) ** 2), .024, 0, .017) for s in (-1, 1)]
    elif eyes == 'closed': E += [on(sk, curve(s * ex - .05, s * ex + .05, lambda x: ey - .015 + .035 * ((x - s * ex) / .05) ** 2), .017, 0, .013) for s in (-1, 1)]
    if lashes and eyes != 'happy':
        for s in (-1, 1): E += [on(sk, [(s * (ex + .03), ey + .04), (s * (ex + .062), ey + .064)], .0105, .006), on(sk, [(s * (ex + .038), ey + .018), (s * (ex + .074), ey + .032)], .0095, .006)]
    P.append(Part(union(*E), mat('#1D1A22', rough=.12)))
    if G: P.append(Part(union(*G), mat('#FFFFFF', rough=.3, glow=.6)))
    # brows: (inner y, middle y, outer y) for left, right
    b = dict(calm=((.405, .422, .405),) * 2, up=((.435, .458, .435),) * 2, cross=((.375, .41, .43),) * 2, one_up=((.4, .412, .4), (.43, .465, .44)),
             one_down=((.415, .428, .41), (.365, .385, .41)), sad=((.45, .43, .4),) * 2, sly=((.395, .405, .395), (.415, .45, .445)))[brows]
    if brow_r: P.append(Part(union(*[on(sk, [(s * .072, q[0]), (s * .1, (q[0] + q[1]) / 2 + .003), (s * .14, q[1]), (s * .18, (q[1] + q[2]) / 2 + .004), (s * .205, q[2])], brow_r, .002, brow_r * .7) for s, q in zip((-1, 1), b)]), mat(brow_col, rough=.6)))
    for f, m in extra: P.append(Part(f, m))
    if lids: P.append(Part(union(*lids), shade_m))
    return P


# ---- hair (one shape for one hair colour)
def _cap(line=.0, t=0., back=0.):
    """Scalp cap open at the face. line lifts the hairline, t makes it thicker, back moves the side edge back."""
    return carve(.05, at(ellipsoid(.4 + t, .43 + t, .41 + t), 0, .36, -.04), at(rot(rbox((.7, .4, .42), .1), -14, 0, 0), 0, .13 + line, .38 - back))
def _balls(rows, r, k=.03):
    C = np.array(rows, F)[:, :3]; c = C.mean(0); R = float(np.max(np.sqrt(((C - c) ** 2).sum(-1)))) + r * 1.4
    return bound(smooth(k, *[at(sphere(r * q[3]), *q[:3]) for q in rows]), c, R)
def _curl_points(n, sx, sy, sz, cy, cz, seed, keep):
    out = []; rng = np.random.default_rng(seed)
    for i in range(n):
        y = 1 - 2 * (i + .5) / n; r = np.sqrt(1 - y * y); a = i * 2.39996; q = (np.cos(a) * r * sx, cy + y * sy, cz + np.sin(a) * r * sz)
        if keep(*q): out.append((*q, float(rng.uniform(.88, 1.12))))
    return out
def comb(f, u, amp=.011, freq=46):
    """Soft grooves so hair reads as hair and not as a hat; u is the direction across the strands."""
    u = V(*u); u = u / length(u); return lambda p: f(p) + F(amp) * np.abs(np.sin((p @ u) * F(freq * .5))) * F(1.4)
def _burns(y=.37): return [at(ellipsoid(.03, .1, .065), s * .358, y, .045) for s in (-1, 1)]
def _window(w, top, bottom, z=.62, e=.12): return at(rbox((w, (top - bottom) / 2, .6), e), 0, (top + bottom) / 2, z)

def hair(style):
    """crop, side, quiff, bob, bun, waves, long, curls_short, curls_big, fade, plait, pixie, ring (bald on top)."""
    cap = _cap(); E = lambda rx, ry, rz, a, b, c, x, y, z: at(rot(ellipsoid(rx, ry, rz), a, b, c), x, y, z)
    if style == 'crop': return comb(smooth(.06, _cap(.02), at(ellipsoid(.3, .15, .22), .07, .69, .13), *_burns()), (1, .3, 0))
    if style == 'quiff': return comb(smooth(.06, _cap(.035), E(.13, .15, .2, -30, 0, 14, .15, .77, .13), E(.13, .17, .2, -30, 0, 4, 0, .79, .14), E(.12, .13, .18, -30, 0, -14, -.16, .74, .12), *_burns()), (1, .15, 0), .013)
    if style == 'side': return comb(smooth(.03, _cap(.035), E(.29, .13, .3, 8, 0, -18, .1, .69, .02), E(.12, .1, .26, 6, 0, 30, -.25, .64, .0), *_burns()), (.45, 1, .2), .012)
    if style == 'fade': 
        f = smooth(.03, carve(.035, at(ellipsoid(.375, .43, .385), 0, .325, -.02), at(rot(rbox((.7, .4, .42), .07), -10, 0, 0), 0, .175, .4)), *[at(ellipsoid(.02, .1, .06), s * .352, .37, .05) for s in (-1, 1)])
        return lambda p: f(p) + F(.0075) * np.sin(p[:, 0] * 62) * np.sin(p[:, 1] * 62) * np.sin(p[:, 2] * 62 + 1)
    if style == 'pixie': return comb(smooth(.035, cap, E(.3, .12, .2, 0, 20, -14, .06, .69, .17), E(.16, .08, .13, 10, 0, 22, -.2, .62, .2), at(ellipsoid(.05, .12, .09), -.365, .38, .06), at(ellipsoid(.05, .12, .09), .365, .38, .06), at(ellipsoid(.22, .1, .2), .04, .78, -.1)), (.5, 1, .1), .013)
    if style == 'bun': return union(comb(smooth(.05, _cap(.03), *_burns(.38)), (1, 0, 0), .011, 52), comb(at(sphere(.15), 0, .81, -.12), (.6, 1, 0), .011, 60), at(rot(torus(.1, .035), -12, 0, 0), 0, .715, -.09))
    if style == 'bob': return comb(carve(.05, smax(.06, at(ellipsoid(.475, .52, .44), 0, .3, -.05), lambda p: -.03 - p[:, 1]), _window(.285, .475, -.6)), (1, 0, 0), .007, 40)
    if style in ('waves', 'long'):
        amp = .018 if style == 'waves' else 0.; base = smooth(.12, at(ellipsoid(.45, .47, .43), 0, .34, -.06), at(ellipsoid(.47, .4, .3), 0, -.03, -.12))
        g = lambda p: base(p) + F(amp) * np.sin(p[:, 1] * 24 + np.abs(p[:, 0]) * 9)
        h = carve(.05, smax(.07, g, lambda p: -.36 - p[:, 1]), _window(.28, .44, -.9))
        return comb(smooth(.05, h, E(.25, .1, .16, 0, 0, -18, .1, .62, .2), E(.12, .09, .13, 0, 0, 30, -.21, .59, .18)), (1, .5, 0), .008, 44)
    if style == 'curls_short':
        return smooth(.03, _cap(.03, -.02), _balls(_curl_points(86, .37, .41, .38, .37, -.04, 1, lambda x, y, z: y > .28 and not (z > .02 and y < .58)), .085))
    if style == 'curls_big':
        return smooth(.03, _cap(.03), _balls(_curl_points(78, .43, .4, .4, .44, -.06, 3, lambda x, y, z: y > .2 and not (z > .0 and y < .6)), .115, .035))
    if style == 'plait':
        beads = [(.33 + .02 * i - .012 * i * i, .1 - .115 * i, .2 + .055 * i) for i in range(6)]
        pl = smooth(.025, *[E(.085 - .004 * i, .075, .07, 0, 0, 24 if i % 2 else -24, *q) for i, q in enumerate(beads)], at(ellipsoid(.05, .08, .045), .15, -.56, .5))
        return smooth(.03, comb(smooth(.03, _cap(.04), *[E(.2, .1, .26, 4, 0, s * -26, s * .17, .66, -.02) for s in (-1, 1)], *_burns(), E(.09, .2, .15, 0, 0, 8, .35, .26, .03)), (.9, .5, 0), .012), bound(pl, (.25, -.2, .35), .6))
    if style == 'ring': return carve(.04, at(ellipsoid(.4, .3, .4), 0, .25, -.05), at(rbox((.7, .6, .5), .05), 0, .2, .42), at(rbox((1, .4, 1), .05), 0, .8, 0))
    raise KeyError(style)

def beard(kind='full', jaw=1.):
    """full, short or moustache."""
    sk = skull(jaw); mo = union(*[on(sk, [(s * .012, .165), (s * .05, .168), (s * .095, .148), (s * .135, .128)], .037, .0, .018) for s in (-1, 1)])
    if kind == 'moustache': return mo
    top = lambda p: p[:, 1] - (.13 + np.minimum(np.clip(np.abs(p[:, 0]) - .17, 0, 1) * 1.15, .15)); t = .055 if kind == 'full' else .026; b = smax(.04, lambda p: sk(p) - F(t) * (1 - .8 * np.clip((p[:, 1] - .08) / .16, 0, 1)), top, lambda p: .02 - p[:, 2])
    if kind == 'full': b = smooth(.08, b, smax(.03, at(ellipsoid(.17, .15, .13), 0, -.1, .2), top))
    return smooth(.03, carve(.02, b, lambda p: np.maximum(_oval(.085, .04, 0, .098)(p), -p[:, 2])), mo)

def glasses(kind='round'):
    """round, small, square or cat."""
    z = surf(skull(), .14, .3) + .06; r = dict(round=.105, small=.085).get(kind, .105)
    if kind in ('round', 'small'): rims = [at(rot(torus(r, .017), 90, 0, 0), s * .14, .3, z) for s in (-1, 1)]
    else:
        w, h = (.108, .088) if kind == 'square' else (.112, .07); sq = carve(.008, rbox((w, h, .018), .015), rbox((w - .026, h - .026, .1), .03))
        rims = [at(rot(sq, 0, 0, 0 if kind == 'square' else s * 8), s * .14, .3, z) for s in (-1, 1)]
    return union(*rims, capsule((-.14 + r - .005, .315, z), (.14 - r + .005, .315, z), .015), *[capsule((s * (.14 + r), .315, z - .005), (s * .372, .3, .02), .014) for s in (-1, 1)])


# ---- bodies
def torso(w=1.):
    """Shoulders and chest for a bust; w widens them."""
    return smooth(.15, at(ellipsoid(.6 * w, .46, .34 * (1 + (w - 1) * .6)), 0, -.74, 0), at(ellipsoid(.34, .29, .25), 0, -.41, 0))
def crew(r=.034): return at(rot(torus(.185, r), 14, 0, 0), 0, -.215, .03)
def bust(skin=SKIN[1], hair='crop', hair_col='#3A2A2A', shirt='#2FA79A', w=1., specs=None, specs_col='#22252E', beard_kind=None, collar=None, extra=(), paint=None, hair_rough=.5, shirt_rough=.7, brow_col=None, jaw=1., body=None, hair_paint=None, **face):
    """Head and shoulders. hair is a style name, a shape or None; body replaces the torso; further keywords go to head()."""
    P = head(skin, brow_col=brow_col or hair_col, jaw=jaw, **face); P.append(Part(body or torso(w), mat(shirt, rough=shirt_rough, paint=paint))); hs = []
    if hair: hs.append(globals()['hair'](hair) if isinstance(hair, str) else hair)
    if beard_kind: hs.append(beard(beard_kind, jaw))
    if hs: P.append(Part(union(*hs), mat(hair_col, rough=hair_rough, paint=hair_paint)))
    if specs: P.append(Part(glasses(specs), mat(specs_col, rough=.2)))
    if collar: P.append(Part(crew(), mat(collar, rough=.6)))
    return P + list(extra)

def figure(skin=SKIN[1], hair='crop', hair_col='#3A2A2A', shirt='#2FA79A', pants='#3B4668', shoes='#2B2E3A', arms='down', sit=False, lean=0, **k):
    """Small whole person for scenes: feet at y = 0, about 1.75 tall, big toy head.
    arms: down, up, wave, forward, or ((x, y, z), (x, y, z)) hand positions for left and right. k: see bust()."""
    body = smooth(.1, at(ellipsoid(.27, .32, .2), 0, .75, 0), at(ellipsoid(.2, .16, .16), 0, .98, 0)); s = .72; y = 1.13
    P = place(bust(skin, hair, hair_col, shirt, neck=False, body=lambda p: body(p * F(s) + V(0, y, 0)) / F(s), **k), y=y, s=s)
    poses = dict(down=((-.4, .55, .1), (.4, .55, .1)), up=((-.46, 1.45, .05), (.46, 1.45, .05)), wave=((-.4, .55, .1), (.5, 1.4, .08)), forward=((-.2, .78, .42), (.2, .78, .42)))
    sl, hd = [], []
    for e, q in zip((-1, 1), poses[arms] if isinstance(arms, str) else arms):
        a = np.array((e * .2, .93, 0)); b = np.array(q, float); m = (a + b) / 2 + np.array((e * .1, -.05, 0)); sl += [capsule(a, m, .085, .075), capsule(m, b, .075, .065)]; hd.append(at(sphere(.085), *q))
    P += [Part(smooth(.03, *sl), mat(shirt, rough=.7)), Part(union(*hd), mat(skin, rough=.55))]
    if sit: legs = [capsule((e * .12, .5, 0), (e * .15, .5, .38), .11, .1) for e in (-1, 1)] + [capsule((e * .15, .5, .38), (e * .15, .12, .4), .1, .09) for e in (-1, 1)]; fz = .46
    else: legs = [capsule((e * .12, .5, 0), (e * .14, .12, 0), .12, .1) for e in (-1, 1)]; fz = .06
    P += [Part(smooth(.05, *legs), mat(pants, rough=.7)), Part(union(*[at(ellipsoid(.12, .08, .17), e * .15, .08, fz) for e in (-1, 1)]), mat(shoes, rough=.5))]
    return place(P, rz=lean) if lean else P


# ---- Pip, the multimeter
def _lcd_face(eyes, mouth):
    """Dark LCD blocks on the plane z = 0, centre of the screen at the origin (half size .33 x .2)."""
    b = lambda x, y, w, h, a=0: at(rot(rbox((w, h, .016), .012), 0, 0, a), x, y, 0); E, G = [], []
    for s in (-1, 1):
        x = s * .165; y = .045
        if eyes == 'open': E.append(b(x, y, .052, .078)); G.append(b(x - .018, y + .036, .017, .02))
        elif eyes == 'up': E.append(b(x + .02, y + .03, .052, .07)); G.append(b(x + .038, y + .068, .02, .02))
        elif eyes == 'left': E.append(b(x - .025, y, .052, .078)); G.append(b(x - .05, y + .036, .017, .02))
        elif eyes == 'happy': E += [b(x, y + .042, .03, .02), b(x - .045, y + .008, .02, .032), b(x + .045, y + .008, .02, .032)]
        elif eyes == 'closed': E += [b(x, y - .02, .034, .019), b(x - .052, y + .008, .018, .019), b(x + .052, y + .008, .018, .019)]
        elif eyes == 'sad': E += [b(x, y - .012, .046, .052), b(x, y + .078, .066, .015, -s * 20)]; G.append(b(x - .014, y + .012, .014, .014))
        elif eyes == 'round': E.append(at(rot(cyl(.088, .016, .01), 90, 0, 0), x, y + .015, 0)); G.append(b(x - .028, y + .05, .023, .023))
        elif eyes == 'worry': E += [b(x, y - .005, .042, .06), b(x, y + .095, .055, .015, -s * 16)]; G.append(b(x - .013, y + .022, .014, .016))
        elif eyes == 'focus': E += [b(x, y - .012, .05, .045), b(x, y + .06, .068, .017, s * 12)]; G.append(b(x - .016, y + .006, .015, .014))
    m = -.115; w = .024; bars = lambda *q: [b(x, m + y, w, .018) for x, y in q]
    if mouth == 'smile': M = bars((-.104, .034), (-.052, 0), (0, -.012), (.052, 0), (.104, .034))
    elif mouth == 'small': M = bars((-.052, .02), (0, 0), (.052, .02))
    elif mouth == 'open': M = [b(0, m + .012, .125, .019), b(0, m - .018, .098, .02), b(0, m - .044, .06, .02)]
    elif mouth == 'flat': M = bars((-.052, 0), (0, 0), (.052, 0))
    elif mouth == 'side': M = bars((-.01, 0), (.042, 0), (.094, .02))
    elif mouth == 'wavy': M = bars(*[(x, .016 if i % 2 else -.016) for i, x in enumerate((-.13, -.078, -.026, .026, .078, .13))])
    elif mouth == 'sad': M = bars((-.104, -.034), (-.052, 0), (0, .012), (.052, 0), (.104, -.034))
    elif mouth == 'oh': M = [carve(.004, b(0, m - .005, .055, .052), at(rbox((.024, .022, .2), .008), 0, m - .005, 0))]
    elif mouth == 'sleep': M = [b(0, m, .03, .022)]
    bd = lambda fs: bound(union(*fs), (0, 0, 0), .34)
    return bd(E + M), (bd(G) if G else None)

POSES = {
    # eyes, mouth, L: red hand on the viewer's left (position, tip direction), R: dark hand on the right, extras
    'wave': dict(eyes='open', mouth='smile', L=((-.68, -.3, .2), (-.35, -1, .2)), R=((.74, .6, .12), (.3, 1, 0))),
    'point': dict(eyes='left', mouth='smile', L=((-.69, .1, .3), (-1, .12, .1)), R=((.6, -.26, .3), (-.6, -.6, .5))),
    'think': dict(eyes='up', mouth='side', L=((-.2, -.36, .46), (.75, .45, .1)), R=((.68, .02, .24), (-.35, 1, .3)), tilt=5),
    'happy': dict(eyes='open', mouth='small', L=((-.71, .05, .2), (-1, .55, .2)), R=((.74, .05, .2), (1, .45, .2))),
    'cheer': dict(eyes='happy', mouth='open', L=((-.68, .56, .12), (-.4, 1, 0)), R=((.68, .56, .12), (.4, 1, 0)), jump=1),
    'worried': dict(eyes='worry', mouth='wavy', L=((-.2, -.2, .44), (.8, .5, .15)), R=((.2, -.27, .46), (-.8, .5, .15)), sweat=1),
    'sad': dict(eyes='sad', mouth='sad', L=((-.6, -.5, .14), (-.05, -1, .1)), R=((.6, -.5, .14), (.05, -1, .1)), dim=1, nod=13),
    'wow': dict(eyes='round', mouth='oh', L=((-.56, .06, .28), (.15, 1, .1)), R=((.56, .06, .28), (-.15, 1, .1))),
    'work': dict(eyes='focus', mouth='smile', L=((-.52, .06, .4), (-.6, -.5, .3)), R=((.62, -.3, .2), (.2, -1, .2)), iron=1, mask=1),
    'sleep': dict(eyes='closed', mouth='sleep', L=((-.58, -.5, .16), (-.05, -1, .2)), R=((.58, -.5, .16), (.05, -1, .2)), dim=.5, tilt=-9, bubbles=1),
    'stand': dict(eyes='open', mouth='smile', L=((-.62, -.4, .16), (-.15, -1, .1)), R=((.62, -.4, .16), (.15, -1, .1))),
}

def pip(pose='stand', **over):
    """Pip, whole body: feet at y = -.92, top of the case at y = .7, hands within x +-.9. Poses: see POSES; keywords change one."""
    o = {**POSES[pose], **over}; P = []; M = lambda c, r=.4, **k: mat(c, rough=r, **k)
    chip = union(at(rot(rbox((.2, .09, .5), .015), 0, 12, -38), .53, .73, 0), at(rot(rbox((.09, .1, .5), .015), 8, 0, 20), .585, .55, .05))
    corners = union(*[at(rbox((.17, .19, .6), .06), a * .47, .06 + b * .56, 0) for a in (-1, 1) for b in (-1, 1)])
    P += [Part(at(rbox((.47, .6, .2), .1), 0, .06, 0), M(YEL, .38)), Part(carve(.012, smax(.05, at(rbox((.515, .645, .245), .14), 0, .06, 0), corners), chip), M(RUB, .6))]
    dim = o.get('dim', 0); lcd = {0: LCD, .5: '#79BFA0', 1: '#5E8F7E'}[dim]
    P += [Part(at(rbox((.39, .265, .05), .05), 0, .29, .185), M('#2F3547', .35)), Part(at(rbox((.335, .21, .05), .04), 0, .29, .2), M(lcd, .25, glow=.32 * (1 - dim)))]
    d, g = _lcd_face(o['eyes'], o['mouth']); P.append(Part(at(d, 0, .29, .252), M(INK, .3)))
    if g is not None: P.append(Part(at(g, 0, .29, .266), M('#F4FFF4', .3, glow=.5)))
    # dial
    dsk = lambda r, h, e, z: at(rot(cyl(r, h, e), 90, 0, 0), 0, -.255, z)
    ptr = at(rot(at(rbox((.026, .075, .02), .018), 0, .055, 0), 0, 0, o.get('dial', -35)), 0, -.255, .312)
    ticks = union(*[at(sphere(.02), .183 * np.sin(a), -.255 + .183 * np.cos(a), .229) for a in np.radians([-120, -80, -40, 0, 40, 80, 120])])
    P += [Part(dsk(.215, .03, .02, .2), M('#FFF1D0', .45)), Part(dsk(.15, .06, .035, .25), M('#3A4058', .35)), Part(union(ptr, bound(ticks, (0, -.255, .229), .22)), M('#FF5A4E', .35, glow=.15))]
    # legs
    j = o.get('jump', 0); feet = [((-.26, -.72, .16), 28), ((.27, -.74, -.04), -10)] if j else [((-.23, -.82, .07), 0), ((.23, -.82, .07), 0)]
    P.append(Part(union(*[capsule((np.sign(q[0]) * .22, -.5, 0), (q[0], q[1] + .05, q[2] - .07), .075) for q, _ in feet]), M('#3A3F55', .6)))
    P.append(Part(union(*[at(rot(smax(.03, ellipsoid(.175, .15, .22), lambda p: -.1 - p[:, 1]), a, 0, 0), *q) for q, a in feet]), M(RUB, .6)))
    # arms
    for s, key, arm, mitt in ((-1, 'L', '#F0402F', '#FF5A4A'), (1, 'R', '#3E4560', '#4E5674')):
        hand, tip = o[key]; hand = np.array(hand, float); t = direction(tip); sh = np.array((s * .47, .02, 0.)); el = np.array((s * .3, -.1, .05))
        pts = bezier(sh, sh + el, hand - t * .28, hand - t * .1); P.append(Part(smooth(.02, *[capsule(a, b, .052) for a, b in zip(pts, pts[1:])]), M(arm)))
        th = np.cross(t, (0, 0, 1.)); th = th / max(np.linalg.norm(th), 1e-6) * (-s if t[1] >= 0 else s)
        P.append(Part(smooth(.05, at(sphere(.125), *hand), capsule(hand + th * .06, hand + th * .135 + t * .06, .05)), M(mitt, .45)))
        P.append(Part(capsule(hand - t * .125, hand - t * .1, .085), M('#FFF1D0', .5)))
        if not (o.get('iron') and key == 'L'): P.append(Part(capsule(hand + t * .11, hand + t * .215, .036, .024), M('#E9EDF5', .22, metal=.6)))
        else:
            t = direction((-.45, -.8, .25)); q = hand + t * .4
            P += [Part(capsule(hand - t * .17, hand + t * .15, .06, .05), M('#2FA7E0')), Part(capsule(hand + t * .15, hand + t * .3, .04, .036), M('#E9EDF5', .25, metal=.6)), Part(capsule(hand + t * .3, q, .026, .01), M('#FF9A3C', .3, glow=.7)),
                  Part(at(rot(star(.15, .03), 0, 0, 12), *(q + t * .04)), M('#FFE66B', glow=.85))]
    # extras
    if o.get('mask'):
        T = lambda f: at(rot(f, -52, 0, 0), 0, .71, .12); m = carve(.02, at(rbox((.44, .25, .13), .1), 0, 0, 0), at(rbox((.4, .22, .13), .08), 0, -.03, -.08))
        P += [Part(T(m), M('#5C6C94', .45)), Part(T(at(rbox((.27, .1, .03), .025), 0, .02, .125)), M('#22314A', .1, spec=1)), Part(union(*[at(rot(cyl(.075, .035, .02), 0, 0, 90), s * .5, .63, .02) for s in (-1, 1)]), M('#FF6B9A'))]
    if o.get('sweat'): P.append(Part(at(rot(smooth(.05, sphere(.075), capsule((0, 0, 0), (0, .15, 0), .055, .012)), 0, 0, -14), .68, .5, .22), M('#58C4FF', .12, spec=1, glow=.2)))
    if j: P = place(P, y=.04)
    if o.get('nod') or o.get('tilt'): P = place(place(P, y=.92), rx=o.get('nod', 0), rz=o.get('tilt', 0), y=-.92)
    if j: P.append(Part(union(*[at(rot(star(r, .045), 0, 0, a), x, y, .1) for x, y, r, a in ((-.84, .1, .12, 10), (.84, -.02, .14, -14), (.3, .87, .09, 12), (-.26, .9, .075, -8))]), M('#FFE04A', .35, glow=.35)))
    if o.get('bubbles'): P.append(Part(union(at(sphere(.075), .6, .6, .15), at(sphere(.115), .76, .78, .15)), M('#9AD8FF', .1, spec=1, glow=.25)))
    return P


# ---- the tutorial glove (in the XY plane, fingertip at the origin, hand below and to the right)
def glove(kind='tap', col='#FFE9C4', cuff='#FFA51F', tilt=21):
    """kind 'tap': index finger out. 'drag': thumb and finger pinch at the origin."""
    R = lambda f: rot(f, 0, 0, tilt)
    if kind == 'tap':
        curled = union(*[at(ellipsoid(.13, .2, .17), x, y, .06) for x, y in ((.27, -.92), (.51, -.98), (.73, -1.08))])
        hand = smooth(.05, smooth(.1, capsule((0, -.15, 0), (0, -.85, 0), .15, .165), at(rbox((.42, .38, .16), .15), .3, -1.22, 0)), curled, capsule((-.27, -.98, .1), (.02, -1.3, .1), .12, .15))
    else:
        index = tube([(-.0, -.15, .06), (.1, -.38, .16), (.16, -.66, .14), (.14, -.95, .04)], .135); thumb = tube([(-.06, -.17, .1), (-.24, -.44, .16), (-.2, -.78, .12), (.02, -1.12, .06)], .125)
        hand = smooth(.07, index, thumb, *[capsule((x, y, .08), (x - .04, y - .4, .02), .135) for x, y in ((.4, -.52), (.62, -.68), (.82, -.88))], at(rbox((.44, .36, .16), .15), .36, -1.2, 0))
    return [Part(R(hand), mat(col, rough=.6)), Part(R(at(rbox((.4, .14, .21), .1), .31, -1.6, 0)), mat(cuff, rough=.5)), Part(R(at(rbox((.33, .2, .17), .12), .32, -1.84, 0)), mat('#7B4FD0', rough=.6))]
