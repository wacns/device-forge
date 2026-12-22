"""Package (b) of the art: 60 icons, 192 x 192, drawn by our own ray marcher (sdf.py).

    python art_icons.py                       all icons, final quality
    python art_icons.py star cash             only these
    python art_icons.py --draft --sheet P     small and fast into P_draft/, plus contact sheets P_1.png ...
    python art_icons.py --sheet-only P        contact sheets of the finished files

Every icon is one function named like its file; it returns a list of Parts. The camera is fitted to the
object by itself: 88% of the frame, centred.
"""
import os, sys
os.environ.setdefault('OMP_NUM_THREADS', '1'); os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
from pathlib import Path
from concurrent.futures import ProcessPoolExecutor
sys.path.insert(0, str(Path(__file__).resolve().parent))
from sdf import *

OUT = Path(__file__).resolve().parents[2] / 'Client.Unity/Assets/DeviceForge/Art/Resources/DFArt/icons'
YAW, PITCH, FILL, SIZE = 25, 18, .88, 192

# ---- colours (as they should look when lit; M darkens them because the key light brightens)
AMBER, GOLD, CORAL, BLUE, VIOLET, LIME = '#FFB02E', '#FFC23E', '#FF6A4D', '#3F92FF', '#A47CFF', '#9BD94C'
RED, PINK, WHITE, INK, CARD, STEEL, TEAL = '#FF4F45', '#FF6B9A', '#F4F6FC', '#2C3047', '#DFA162', '#C9D3E6', '#2FD3C0'
SKIN = ('#F3B78F', '#9A623F', '#D99467', '#6E4430')


def lin(c, k=.66): return srgb(c) * F(k)
def M(c, rough=.42, dark=.66, **k): m = mat(c, rough=rough, **k); m.color = m.color * F(dark); return m
def P(f, c, rough=.42, **k): return Part(f, M(c, rough, **k))
def gold(f, c=GOLD): return P(f, c, .3, metal=.35, dark=.85, glow=.06)
def painted(f, fn, rough=.42, **k): return Part(f, M('#FFFFFF', rough, paint=fn, **k))


# ---- flat shapes: functions of q (n, 2), made solid by slab()
def circle2(r, x=0, y=0): return lambda q: np.hypot(q[:, 0] - x, q[:, 1] - y) - r
def box2(w, h, r=.05, x=0, y=0):
    def f(q):
        a = np.abs(q[:, 0] - x) - w + r; b = np.abs(q[:, 1] - y) - h + r
        return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r
    return f
def poly2(pts, r=.05):
    """Polygon grown by r, so its corners are round."""
    A = np.array(pts, F)
    def f(q):
        d = ((q - A[0]) ** 2).sum(-1); s = np.ones(len(q), F); j = len(A) - 1
        for i in range(len(A)):
            E = A[j] - A[i]; w = q - A[i]; b = w - E * np.clip((w @ E) / (E @ E), 0, 1)[:, None]; d = np.minimum(d, (b * b).sum(-1))
            c1 = q[:, 1] >= A[i][1]; c2 = q[:, 1] < A[j][1]; c3 = E[0] * w[:, 1] > E[1] * w[:, 0]
            s = np.where((c1 & c2 & c3) | (~c1 & ~c2 & ~c3), -s, s); j = i
        return s * np.sqrt(d) - r
    return f
def star2(n, R, r, rnd=.05):
    a = np.arange(2 * n) * np.pi / n + np.pi / 2; k = np.where(np.arange(2 * n) % 2 == 0, R, r)
    return poly2(np.stack([np.cos(a) * k, np.sin(a) * k], -1), rnd)
def ngon2(n, R, rnd=.05, turn=0):
    a = np.arange(n) * 2 * np.pi / n + np.radians(turn); return poly2(np.stack([np.cos(a) * R, np.sin(a) * R], -1), rnd)
def heart2(s=1.):
    def f(q):
        x = np.abs(q[:, 0]) / s; y = q[:, 1] / s + .56; m = np.maximum(x + y, 0) * .5
        a = np.hypot(x - .25, y - .75) - .35355; b = np.sqrt(np.minimum(x * x + (y - 1) ** 2, (x - m) ** 2 + (y - m) ** 2)) * np.sign(x - y)
        return (np.where(y + x > 1, a, b) - .06) * s
    return f
def gear2(n, R, tooth=.2, w=.17, hole=0.):
    def f(q):
        k = 2 * np.pi / n; a = (np.arctan2(q[:, 0], q[:, 1]) + k / 2) % k - k / 2; l = np.hypot(q[:, 0], q[:, 1])
        t = box2(w, tooth, .07, 0, R)(np.stack([l * np.sin(a), l * np.cos(a)], -1)); d = np.minimum(l - R, t); return np.maximum(d, hole - l) if hole else d
    return f
def arc2(R, w, a0, a1):
    """Fat arc from angle a0 to a1 (degrees, anticlockwise from +X), round ends."""
    m, hf = np.radians((a0 + a1) / 2), np.radians((a1 - a0) / 2); e = [(R * np.cos(np.radians(a)), R * np.sin(np.radians(a))) for a in (a0, a1)]
    def f(q):
        a = np.arctan2(q[:, 1], q[:, 0]) - m; a = (a + np.pi) % (2 * np.pi) - np.pi; l = np.hypot(q[:, 0], q[:, 1])
        ends = np.minimum(*[np.hypot(q[:, 0] - x, q[:, 1] - y) for x, y in e]); return np.where(np.abs(a) < hf, np.abs(l - R), ends) - w
    return f
def wedge2(R, a0, a1):
    m, hf = np.radians((a0 + a1) / 2), np.radians((a1 - a0) / 2); s, c = np.sin(hf), np.cos(hf)
    def f(q):
        x = q[:, 0] * np.cos(m) + q[:, 1] * np.sin(m); y = np.abs(q[:, 1] * np.cos(m) - q[:, 0] * np.sin(m)); t = np.clip(x * c + y * s, 0, R); e = y * c - x * s
        return np.maximum(np.hypot(x, y) - R, np.where(e > 0, np.hypot(x - t * c, y - t * s), e))
    return f
def line2(pts, w):
    A = [np.array(a, F) for a in pts]
    def f(q):
        d = np.full(len(q), 9, F)
        for a, b in zip(A, A[1:]): h = np.clip(((q - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1); d = np.minimum(d, length(q - a - h[:, None] * (b - a)))
        return d - w
    return f
def u2(*fs): return lambda q: np.minimum.reduce([f(q) for f in fs])
def minus2(f, *gs): return lambda q: np.maximum.reduce([f(q)] + [-g(q) for g in gs])
def plus2(s=.3, w=.115): return u2(line2([(-s, 0), (s, 0)], w), line2([(0, -s), (0, s)], w))


# ---- solids and groups
def slab(f2, h, e=.05):
    """Solid of half depth h, facing +Z, edges rounded by e."""
    def f(p):
        a = np.stack([f2(p[:, :2]) + e, np.abs(p[:, 2]) - h + e], -1); return np.minimum(a.max(-1), 0) + length(np.maximum(a, 0)) - e
    return f
def ring(R, r): return rot(torus(R, r), 90, 0, 0)               # ring that faces +Z
def raised(f2, z, c, h=.07, **k): return P(at(slab(f2, h, min(.045, h * .7)), 0, 0, z), c, .35, **k)
def turn(parts, x=0, y=0, z=0, dx=0, dy=0, dz=0, s=1.):
    """Move a whole group: rotate, scale, then shift. Painted colours move with it."""
    a, b, c = np.radians([x, y, z]); X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]]); Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]]); R = (Z @ Y @ X).astype(F); o = V(dx, dy, dz); s = F(s); out = []
    for q in parts:
        m = Mat.__new__(Mat); m.__dict__.update(q.m.__dict__); pt = q.m.paint
        if pt is not None: m.paint = lambda p, N, c, pt=pt: pt((p - o) @ R / s, N @ R, c)
        out.append(Part(lambda p, f=q.f: f((p - o) @ R / s) * s, m))
    return out


# ---- objects that several icons share
BOLT = [(.12, .62), (-.36, -.08), (-.05, -.08), (-.14, -.62), (.36, .12), (.06, .12)]
TICK = [(-.36, .0), (-.1, -.27), (.38, .3)]
def bolt(s=1., r=.03): return poly2([(x * s, y * s) for x, y in BOLT], r)
def spark(x, y, z, r, c='#FFF1A8'): return P(at(slab(star2(4, r, r * .32, .02), .05, .03), x, y, z), c, .3, glow=.6)
def coin(r=.6, h=.12):
    """Gold coin facing +Z: raised ring and dot."""
    return [gold(slab(circle2(r), h, .05)), P(union(at(ring(r * .84, .06), 0, 0, h), at(ellipsoid(r * .34, r * .34, .09), 0, 0, h)), '#FFE07A', .28, metal=.2, dark=.9, glow=.1),
            P(at(slab(circle2(r * .74), .02, .01), 0, 0, h), '#F7A41F', .45, metal=.1, dark=.78, glow=.06)]
def box(w=.62, h=.48, d=.5):
    tape = union(at(rbox((.15, .03, d + .015), .02), 0, h - .005, 0), at(rbox((.15, .17, .03), .02), 0, h - .15, d - .005)); return [P(rbox((w, h, d), .06), CARD, .65), P(tape, PINK, .35)]
def openbox(w=.62, h=.42, d=.5, flap=.24, a=38):
    top = h - .03
    fl = union(at(rot(at(rbox((w - .04, .04, flap), .03), 0, 0, flap), a, 0, 0), 0, top, d - .04), at(rot(at(rbox((w - .04, .04, flap), .03), 0, 0, -flap), -a, 0, 0), 0, top, -d + .04),
               at(rot(at(rbox((flap, .04, d - .04), .03), flap, 0, 0), 0, 0, -a), w - .04, top, 0), at(rot(at(rbox((flap, .04, d - .04), .03), -flap, 0, 0), 0, 0, a), -w + .04, top, 0))
    inside = lambda p, N, c: np.where(((np.abs(p[:, 0]) < w - .06) & (np.abs(p[:, 2]) < d - .06))[:, None], lin('#8A5530', .55), lin(CARD))
    return [painted(cut(rbox((w, h, d), .05), at(rbox((w - .08, h, d - .08), .03), 0, .1, 0)), inside, .65), P(fl, '#F0BC80', .65)]
def phone(c, w=.4, h=.78, d=.13, glass='#BFF3C8', keys='#FFF1D8'):
    """Small pocket phone facing +Z."""
    return [P(union(rbox((w, h, d), .12), capsule((w * .62, h - .1, 0), (w * .62, h + .2, 0), .075)), c, .38), P(at(rbox((w * .78, h * .36, .05), .045), 0, h * .4, d - .01), INK, .3), P(at(rbox((w * .62, h * .26, .05), .03), 0, h * .4, d + .025), glass, .2, glow=.35),
            P(union(*[at(rbox((.085, .06, .05), .04), x * w * .54, y * h * .2 - h * .33, d + .01) for x in (-1, 0, 1) for y in (-1.15, 0, 1.15)]), keys, .5)]
def chip(c='#7C89AD', n=3):
    a = [(i - (n - 1) / 2) * 1.05 / n for i in range(n)]
    pins = union(*[at(rbox((.09, .16, .07), .035), t, s * .68, 0) for t in a for s in (-1, 1)], *[at(rbox((.16, .09, .07), .035), s * .68, t, 0) for t in a for s in (-1, 1)])
    return [gold(pins), P(rbox((.62, .62, .14), .07), c, .4), P(at(rbox((.42, .42, .05), .03), 0, 0, .13), '#48537A', .4)]
def person(skin, hair, shirt, bun=False):
    """Tiny friendly head and shoulders."""
    head = at(ellipsoid(.36, .38, .35), 0, .36, 0); face = at(ellipsoid(.4, .36, .42), 0, .2, .3)
    cap = lambda p: np.maximum(at(ellipsoid(.42, .43, .42), 0, .42, -.05)(p), .03 - face(p)) - .02; cap = smooth(.07, cap, at(rot(ellipsoid(.27, .12, .15), 0, 0, -14), .07, .7, .2))
    if bun: cap = smooth(.08, cap, at(sphere(.19), 0, .86, -.06))
    return [P(union(head, at(sphere(.09), -.36, .33, 0), at(sphere(.09), .36, .33, 0), at(sphere(.045), 0, .3, .345)), skin, .55, glow=.12), P(lambda p: np.maximum(smooth(.18, at(ellipsoid(.62, .5, .36), 0, -.62, 0), at(cyl(.17, .25, .05), 0, -.12, 0))(p), -.72 - p[:, 1] + .04) - .04, shirt, .6),
            P(cap, hair, .45), P(union(*[at(ellipsoid(.05, .068, .04), s * .14, .37, .33) for s in (-1, 1)]), '#1D1A22', .15), P(at(rot(arc(.1, .022, 50), 180, 0, 0), 0, .27, .338), '#6B2A24')]
def bubble(c=WHITE, w=.62, h=.46): return P(slab(u2(box2(w, h, .26), poly2([(-w * .55, -h + .1), (-w * .1, -h + .1), (-w * .68, -h - .22)], .05)), .17, .09), c, .4)
def cup(c, base):
    """Trophy cup; the rim is at y = .3."""
    bowl = cut(smooth(.06, at(cone(.2, .5, .32, .05), 0, 0, 0), at(cyl(.52, .05, .04), 0, .28, 0)), at(cone(.1, .4, .3, .03), 0, .12, 0))
    han = union(*[at(ring(.2, .075), s * .54, .02, 0) for s in (-1, 1)]); foot = smooth(.08, at(cyl(.12, .12, .03), 0, -.38, 0), at(cyl(.3, .05, .04), 0, -.48, 0))
    return [P(union(bowl, han, foot), c, .25, metal=.35, dark=.85, glow=.06), P(at(rbox((.42, .12, .34), .06), 0, -.63, 0), base, .45), P(at(slab(star2(5, .17, .085, .03), .05, .03), .04, .02, .38), WHITE, .3, glow=.2)]
def arrow(c, a0, a1, R=.5, w=.13, h=.12, head=.3):
    """Round arrow in the XY plane from a0 to a1 degrees, its head at a1."""
    a = np.radians(a1); nx, ny = np.cos(a), np.sin(a); x, y = R * nx, R * ny
    pts = [(x + nx * head, y + ny * head), (x - ny * head * 1.35, y + nx * head * 1.35), (x - nx * head, y - ny * head)]; return P(slab(u2(arc2(R, w, a0, a1), poly2(pts, .05)), h, .07), c, .35)
def waves(c, rs, half=36, w=.075): return [P(union(*[rot(arc(r, w, half), 0, 0, -90) for r in rs]), c, .3, glow=.3)]


# ---- navigation
def nav_home():
    return [P(at(rbox((.72, .46, .56), .06), 0, -.34, 0), '#FFE3BC', .55), P(slab(poly2([(-.86, .16), (0, .82), (.86, .16), (.86, .1), (-.86, .1)], .07), .68, .07), CORAL, .45), P(at(rbox((.13, .24, .13), .04), -.44, .66, -.2), '#C94A3A'),
            P(at(rbox((.5, .4, .06), .05), 0, -.4, .55), '#8A4B2F', .5), P(union(*[at(rbox((.42, .092, .06), .035), 0, -.14 - i * .205, .6) for i in range(4)]), '#FFC04A', .4, glow=.55), P(at(slab(circle2(.13), .05, .03), 0, .36, .68), '#FFE08A', .3, glow=.6)]
def nav_bench():
    lines = [[(-.62, .4), (-.62, .0), (-.35, -.25)], [(-.35, .42), (-.1, .42), (.12, .2)], [(-.6, -.42), (.1, -.42)], [(.65, -.1), (.65, -.42)]]
    b = [P(rbox((.86, .62, .08), .07), '#35A06F', .5), gold(union(*[at(slab(line2(l, .045), .04, .02), 0, 0, .075) for l in lines], *[at(sphere(.075), x, y, .09) for x, y in ((-.62, .42), (.65, .42), (.1, -.42), (.65, -.42))])),
         P(at(rbox((.22, .17, .09), .04), -.12, -.05, .1), '#48537A')]
    d = V(.74, .72, .12); d = d / length(d); s = V(.0, -.16, .24); q = lambda t: tuple(s + d * F(t))
    return turn(b, -8, 0, 6, -.12, -.12, 0, .92) + [P(capsule(q(.1), q(.7), .06), STEEL, .25, metal=.5), P(capsule(q(.0), q(.12), .035, .055), '#FFD27A', .3, glow=.5), P(capsule(q(.72), q(1.55), .165, .135), CORAL, .4), P(capsule(q(.66), q(.72), .2), GOLD, .4), spark(*(s + V(-.04, -.04, .05)), .2)]
def nav_research():
    f = smooth(.12, at(cone(.66, .2, .46, .1), 0, -.3, 0), at(cyl(.19, .34, .03), 0, .34, 0))
    def pt(p, N, c):
        w = -.1 + .035 * np.sin(p[:, 0] * 9); return np.where((p[:, 1] < w)[:, None], lin('#8A4DFF', .8), np.where((p[:, 1] < w + .06)[:, None], lin('#C9A8FF', .9), lin('#E9E4FF', .7)))
    return [painted(f, pt, .14, spec=1, glow=.12), P(at(torus(.21, .075), 0, .7, 0), WHITE, .2), P(union(at(sphere(.11), -.12, .98, 0), at(sphere(.075), .13, 1.13, .05)), '#B48CFF', .15, glow=.3),
            P(union(at(sphere(.08), .02, -.42, .5), at(sphere(.055), .22, -.28, .4), at(sphere(.05), -.02, -.24, .4)), '#E4D2FF', .2, glow=.35), P(rot(at(ellipsoid(.05, .17, .03), -.16, -.45, .53), 0, 0, -10), WHITE, .2, glow=.4)]
def nav_market():
    w = .36; s = lambda i: at(rot(union(rbox((w / 2, .07, .46), .05), at(slab(circle2(w / 2), .07, .04), 0, -.06, .42)), 24, 0, 0), (i - 2) * w, .52, .2); ball = lambda x, z: at(sphere(.15), x, -.05, z)
    return [P(at(rbox((.84, .3, .38), .05), 0, -.52, .05), '#2F7DEB', .45), P(at(rbox((.92, .06, .46), .04), 0, -.2, .06), '#FFE3BC', .5), P(union(*[capsule((x, -.7, -.25), (x, .6, -.25), .065) for x in (-.8, .8)]), WHITE),
            P(union(s(0), s(2), s(4)), '#2F86FF', .42), P(union(s(1), s(3)), WHITE, .42), P(union(ball(-.5, .2), ball(-.18, .25)), CORAL, .3, glow=.25), P(ball(.16, .25), AMBER, .3, glow=.25), P(ball(.5, .2), LIME, .3, glow=.25)]
def nav_products(): return turn(phone('#FF7A2E', .34, .66, .13), 0, 0, -6, 0, .32, -.02) + turn(openbox(.66, .38, .46, .2, 40), 0, 0, 0, 0, -.52, 0) + [P(at(rbox((.14, .2, .03), .02), 0, -.66, .465), PINK)]
def nav_deals():
    h = [P(smooth(.12, arc(.62, .15, 52), *[at(rot(cyl(.23, .13, .06), 0, 0, -s * 22), s * .53, .2, 0) for s in (-1, 1)]), '#FF4F93', .35), P(union(*[at(rot(cyl(.17, .05, .03), 0, 0, -s * 22), s * .585, .07, 0) for s in (-1, 1)]), '#8E2A5C', .5)]
    return turn(h, 0, 0, 138, .1, .06, 0, 1.25) + turn([bubble(WHITE, .46, .34), P(union(*[at(sphere(.095), x, 0, .15) for x in (-.24, 0, .24)]), '#FF4F93', .4)], dx=.36, dy=.46, dz=.05)
def nav_company():
    return turn(person(SKIN[1], '#2A1F26', '#3DA84C', True), dx=-.55, dy=.08, dz=-.35, s=.82) + turn(person(SKIN[2], '#C9682E', '#3DA84C'), dx=.55, dy=.08, dz=-.35, s=.82) + turn(person(SKIN[0], '#4A2E22', '#6FD04A'), dy=-.14, dz=.25)
def nav_money():
    legs = [at(cyl(.12, .2, .05), x, -.46, z) for x in (.33, -.33) for z in (.24, -.24)]; b = smooth(.1, ellipsoid(.66, .52, .5), *legs, at(ellipsoid(.36, .36, .36), .46, .08, 0))
    pig = [P(union(b, *[at(ellipsoid(.09, .2, .13), .4, .46, s * .24) for s in (-1, 1)]), '#FFB52E', .3, dark=.8, glow=.05), P(at(rot(cyl(.18, .09, .05), 0, 0, 90), .84, .06, 0), '#FF9A3C', .4), P(union(*[at(ellipsoid(.04, .06, .04), .925, .07, s * .075) for s in (-1, 1)]), '#8A3E10'),
           P(union(*[at(ellipsoid(.05, .075, .055), .7, .25, s * .2) for s in (-1, 1)]), '#2A1A18', .15), P(at(rbox((.24, .06, .06), .03), -.08, .505, 0), '#8A4A10'), P(tube([(-.62, .1, 0), (-.76, .2, .04), (-.8, .08, .06), (-.72, .04, .04)], .05), '#E88A12')]
    return turn(pig, 0, -32, 0) + turn(coin(.27, .07), 0, 0, 12, -.06, .86, 0)

# ---- top bar
def cash(): return turn([q for x, y in ((0, -.3), (.1, -.02), (-.05, .26)) for q in turn(coin(.62, .13), -90, 0, 0, x, y, 0)], 24, 0, 0)
def rp():
    def pt(p, N, c): t = np.clip((p[:, 1] + .8) / 1.5, 0, 1)[:, None]; return lin('#6A2BFF', .85) * (1 - t) + lin('#CFA6FF', .95) * t
    return [painted(smooth(.16, at(sphere(.56), 0, -.3, 0), capsule((0, 0, 0), (0, .68, 0), .36, .05)), pt, .12, spec=1, glow=.38), P(rot(at(ellipsoid(.07, .19, .04), -.16, -.2, .53), 0, 8, -12), WHITE, .2, glow=.8), P(at(sphere(.06), -.12, -.56, .49), WHITE, .2, glow=.7), spark(.56, .42, .1, .24, '#F1E2FF')]
def news():
    def pt(p, N, c):
        a = np.arctan2(p[:, 2], -p[:, 1]); x = p[:, 0]; k = np.zeros(len(p), bool)
        for i, (x0, x1) in enumerate(((-.78, -.3), (-.78, -.38), (-.78, -.3), (.34, .8), (.34, .7), (.34, .8))): k |= (x > x0) & (x < x1) & (np.abs(a - (1.15 + i % 3 * .52)) < .13)
        return np.where((k & (np.abs(N[:, 0]) < .5))[:, None], lin('#6D7796'), lin('#FFF6E4', .74))
    end = union(*[at(rot(torus(r, .035), 0, 0, 90), .94, 0, 0) for r in (.27, .13)])
    return turn([painted(rot(cyl(.37, .95, .05), 0, 0, 90), pt, .7), P(end, '#A9B1C6', .6), P(rot(cyl(.4, .17, .03), 0, 0, 90), CORAL, .4), P(at(rbox((.1, .13, .05), .04), 0, .0, .4), '#FFD9CF')], 0, -22, 24)
def calendar():
    pos = lambda x, y: (-.48 + x * .32, .06 - y * .29, .17)
    return [P(at(rbox((.76, .72, .15), .1), 0, -.06, 0), '#FFFDF6', .55), P(at(rbox((.77, .2, .17), .09), 0, .5, 0), RED, .4), P(union(*[capsule((x, .52, .16), (x, .84, .02), .07) for x in (-.4, .4)]), STEEL, .3, metal=.3),
            P(union(*[at(slab(box2(.095, .085, .04), .04, .025), *pos(x, y)) for y in range(3) for x in range(4) if (x, y) != (2, 1)]), '#8FA0C8'), P(at(slab(circle2(.15), .05, .03), *pos(2, 1)), AMBER, .35, glow=.2)]
def wait():
    b = smooth(.05, at(cone(.4, .09, .3, .06), 0, -.33, 0), at(cone(.09, .4, .3, .06), 0, .33, 0))
    def pt(p, N, c): y = p[:, 1]; s = (y < -.22 - .25 * np.hypot(p[:, 0], p[:, 2])) | ((y > .02) & (y < .3)) | (np.abs(y) < .06); return np.where(s[:, None], lin('#FFB21E', .85), lin('#D6ECFF', .75))
    return turn([painted(b, pt, .14, spec=1, glow=.12), P(union(at(cyl(.54, .1, .06), 0, .72, 0), at(cyl(.54, .1, .06), 0, -.72, 0)), VIOLET, .4), P(union(*[capsule((.44 * np.cos(a), -.7, .44 * np.sin(a)), (.44 * np.cos(a), .7, .44 * np.sin(a)), .055) for a in np.radians([-155, -35, 145])]), '#C7ABFF')], 6, 0, -8)

# ---- the five axes
def axis_perf(): return turn(chip(), dz=-.1) + [P(at(slab(bolt(1.18, .045), .13, .07), 0, 0, .3), '#FFB521', .3, dark=.85, glow=.2)]
def axis_screen():
    def pt(p, N, c): s = p[:, 0] - p[:, 1] * .55; k = ((s > -.42) & (s < -.12)) | ((s > .0) & (s < .11)); g = np.clip(p[:, 1] + .5, 0, 1)[:, None]; return np.where(k[:, None], lin('#D9FFF6', .85), lin('#12A79B', .8) * (1 - g) + lin('#38E3CF', .8) * g)
    return [P(rbox((.92, .7, .15), .15), '#EDF3FA', .4), painted(at(rbox((.76, .54, .06), .055), 0, 0, .13), pt, .15, glow=.35)]
def axis_stamina():
    return turn([P(cyl(.46, .7, .08), '#46527C', .38), P(cyl(.485, .47, .05), BLUE, .32), P(at(cyl(.22, .1, .05), 0, .76, 0), STEEL, .28, metal=.4), P(rot(at(slab(bolt(.66, .03), .07, .04), 0, 0, .47), 0, 22, 0), '#FFF6D8', .4, glow=.15)], 0, 0, -12)
def gem(c):
    """Cut stone: crown, girdle, point."""
    a = np.arange(8) * np.pi / 4 + np.pi / 8
    def f(p):
        d = p[:, 1] - .3
        for t in a: x = p[:, 0] * np.cos(t) + p[:, 2] * np.sin(t); d = np.maximum.reduce([d, x * .643 - p[:, 1] * .766 - .386, x * .6 + p[:, 1] * .8 - .46])
        return d - .02
    def pt(p, N, col): k = np.round(np.arctan2(p[:, 2], p[:, 0]) / (np.pi / 4) - .5) % 2 < .5; b = np.where(k, 1., .62) * np.where(p[:, 1] > .06, 1.1, .8); return np.where((p[:, 1] > .29)[:, None], lin('#E6FBFF', .95), lin(c, .9) * b[:, None].astype(F))
    return painted(f, pt, .18, spec=1, glow=.2)
def axis_build():
    body = [P(rbox((.46, .84, .17), .15), '#8D5CF5', .35), P(at(rbox((.35, .3, .05), .045), 0, .38, .15), '#5A35B8', .3), P(union(*[at(rbox((.09, .05, .04), .035), x * .23, y * .17 - .42, .17) for x in (-1, 0, 1) for y in (-1, 0, 1)]), '#C9AEFF')]
    return turn(body, 0, 0, 7, -.12, .06, 0) + turn([gem('#45D6FF')], -4, 12, -10, .36, -.34, .5, .82)
def axis_features(): return turn([P(slab(minus2(u2(box2(.56, .56, .1), circle2(.21, .66, .0), circle2(.21, 0, .66)), circle2(.21, -.46, 0), circle2(.21, 0, -.46)), .19, .08), '#8FD93A', .38)], 0, 0, -8)

# ---- numbers
def stat_score():
    seg = lambda a, b, c: P(at(slab(arc2(.56, .125, a, b), .07, .05), 0, -.3, .13), c, .35, glow=.12); a = np.radians(38)
    return [P(slab(lambda q: np.maximum(circle2(.92, 0, -.3)(q), -(q[:, 1] + .56)), .15, .08), '#F1F4FB', .4), seg(146, 172, RED), seg(80, 118, '#FFC531'), seg(8, 48, '#86D63A'),
            P(union(capsule((0, -.3, .3), (.6 * np.cos(a), -.3 + .6 * np.sin(a), .3), .075, .035), at(slab(circle2(.16), .13, .05), 0, -.3, .22)), '#3C4568', .35)]
def stat_cost():
    f = u2(line2([(0, -.6), (0, .5)], .105), minus2(circle2(.27, 0, .62), box2(.105, .24, .03, 0, .82)), minus2(circle2(.22, 0, -.66), circle2(.1, 0, -.66)))
    return turn(coin(.74, .14), 0, 0, 0, -.1, .1, -.1) + turn([P(slab(f, .1, .05), '#C6D4F2', .28, metal=.3)], 0, 0, -45, .22, -.24, .28, .92)
def stat_price():
    f = minus2(poly2([(-.44, -.72), (.44, -.72), (.44, .3), (.16, .62), (-.16, .62), (-.44, .3)], .1), circle2(.12, 0, .4)); bar = lambda x, y, w: at(rbox((w, .06, .04), .035), x, y, .125)
    s = tube([(0, .4, .0), (.02, .62, .16), (.12, .86, .12), (.3, 1.0, .0), (.4, .86, -.1), (.22, .7, -.16), (0, .4, -.05)], .045)
    return turn([P(slab(f, .13, .07), '#FFAA1F', .4, dark=.8), P(at(ring(.15, .05), 0, .4, .12), '#FFF1D8', .35), P(s, WHITE, .6), P(union(bar(0, -.1, .3), bar(0, -.34, .3), bar(-.12, -.58, .18)), '#B5650A')], 0, 0, -32)
def stat_heat():
    return turn([P(smooth(.08, capsule((0, -.5, 0), (0, .72, 0), .22), at(sphere(.36), 0, -.58, 0)), '#F2F6FF', .3), P(union(at(sphere(.27), 0, -.58, .14), capsule((0, -.55, .16), (0, .34, .16), .1)), '#FF3B30', .2, glow=.25), P(capsule((0, .4, .14), (0, .7, .14), .1), '#B9C6E6', .3),
                 P(union(*[capsule((.15, y, .15), (.28, y, .1), .04) for y in (.0, .25, .5)]), '#4A5680'), P(at(ellipsoid(.05, .08, .03), -.1, -.5, .39), WHITE, .2, glow=.8)], 0, 0, -14)
def stat_space():
    c = lambda x, y: at(rbox((.33, .33, .17), .09), x, y, 0)
    return [P(union(c(-.37, .37), c(-.37, -.37), c(.37, -.37)), BLUE, .38), P(at(rbox((.33, .33, .04), .035), .37, .37, -.12), '#2C5FAE', .5)] + turn([P(rbox((.33, .33, .17), .09), AMBER, .35, glow=.1)], 0, 0, -14, .6, .68, .4)
def stat_weight():
    body = smooth(.08, at(cone(.8, .52, .42, .12), 0, -.42, 0), at(cyl(.24, .08, .04), 0, .04, 0)); loop = lambda p: rot(torus(.27, .11), 90, 0, 0)((p - V(0, .3, 0)) * V(.85, 1, 1))
    return [P(union(body, loop), '#7C8DC4', .3, metal=.15), P(at(cone(.8, .75, .07, .06), 0, -.77, 0), '#B4C2EA', .35)]
def stat_stock(): return box(.7, .56, .56)
def stat_delivery():
    wheel = lambda r, h, z: union(*[at(slab(circle2(r), h, h * .6), x, -.38, z) for x in (-.45, .5)])
    return turn([P(at(rbox((.62, .46, .4), .13), -.26, .12, 0), '#FFF4E2', .42), P(smooth(.08, at(rbox((.34, .2, .38), .11), .56, -.14, 0), at(rbox((.24, .3, .37), .12), .46, .06, 0)), CORAL, .38), P(at(rbox((.9, .07, .38), .05), .0, -.32, 0), '#C2412F', .45),
                 P(at(rbox((.17, .13, .35), .05), .58, .12, .04), '#9BE2FF', .12, glow=.2), P(at(rbox((.17, .17, .05), .03), -.28, .2, .39), CARD, .55), P(union(at(rbox((.6, .07, .02), .015), -.26, -.1, .4), at(rbox((.05, .17, .06), .02), -.28, .2, .39)), PINK),
                 P(wheel(.215, .1, .34), '#39415F', .6), P(wheel(.1, .05, .44), '#E6ECF8', .35), P(at(sphere(.075), .87, -.16, .24), '#FFE08A', .3, glow=.7)], 0, -8, 0)
UP = u2(poly2([(-.3, -.12), (0, .2), (.3, -.12)], .05), box2(.1, .24, .05, 0, -.32))
def stat_sales():
    return [P(slab(poly2([(-.52, -.78), (.52, -.78), (.44, .3), (-.44, .3)], .1), .32, .08), '#22B28A', .45), P(union(*[at(arc(.24, .055, 95), 0, .4, z) for z in (.2, -.2)]), '#A6F2DA', .45), raised(UP, .33, WHITE, glow=.15)]
def stat_share(): return turn([P(slab(minus2(circle2(.78), wedge2(2, 5, 85)), .2, .07), BLUE, .38), P(at(slab(wedge2(.74, 10, 80), .2, .07), .16, .16, .1), AMBER, .35, dark=.8, glow=.1)], -14, 0, 0)
def stat_buyers():
    arm = [P(capsule((.5, -.5, .12), (.84, .06, .2), .125), '#FF8A3C', .6), P(union(at(sphere(.15), .87, .24, .22), *[capsule((.87, .24, .22), (.87 + .2 * np.sin(a), .24 + .25 * np.cos(a), .22), .05) for a in (-.75, -.15, .4, 1.0)]), SKIN[0], .55)]
    return turn(person(SKIN[3], '#1B1720', BLUE, True), dx=-.52, dy=.02, dz=-.25, s=.95) + turn(person(SKIN[0], '#B5502A', '#FF8A3C') + arm, dx=.36, dy=-.1, dz=.22)
def stat_reach():
    side = lambda f, x: at(rot(f, 0, 0, 90), x, 0, 0)
    i = [P(rot(cut(cone(.17, .5, .44, .04), at(cone(.05, .42, .38, .02), 0, .14, 0)), 0, 0, -90), '#FF5B4A', .38), P(union(side(cyl(.2, .13, .05), -.5), side(torus(.5, .06), .43), capsule((-.24, -.2, 0), (-.34, -.62, 0), .1)), WHITE, .4), P(at(sphere(.13), .2, 0, 0), '#FFD166', .4, glow=.4)]
    return turn(turn(i, 0, -16, 0) + turn(waves(TEAL, (.88, 1.16)), dx=-.06), 0, 0, 20)
def stat_appeal(): return [P(slab(heart2(1.25), .28, .22), '#FF5148', .22), P(at(rot(ellipsoid(.075, .19, .05), 0, 0, -38), -.42, .4, .24), WHITE, .2, glow=.75), P(at(sphere(.055), -.58, .14, .22), WHITE, .2, glow=.75)]
def stat_profit(): return [P(union(*[at(rbox((.27, h, .32), .07), x, h - .85, 0) for x, h in ((-.56, .2), (0, .4), (.56, .62))]), '#7CCB35', .42)] + turn(coin(.33, .09), dx=.56, dy=.74)
def stat_time():
    c = lambda t: (.47 * np.cos(np.radians(t)), .47 * np.sin(np.radians(t)), .21)
    return [P(slab(circle2(.8), .18, .09), '#4C8DFF', .35), P(at(slab(circle2(.62), .04, .03), 0, 0, .17), '#FFFBF0', .5), P(union(*[at(slab(circle2(.065), .03, .02), *c(t)) for t in (0, 90, 180, 270)]), '#8FA0C8'),
            P(union(capsule((0, 0, .25), (0, .4, .25), .06), capsule((0, 0, .25), (.27, -.16, .25), .065)), '#2C3358', .35), P(at(sphere(.1), 0, 0, .25), CORAL, .35), P(union(*[rot(at(ellipsoid(.23, .15, .15), 0, .92, 0), 0, 0, s * 34) for s in (-1, 1)]), '#8FB8FF', .35)]

# ---- effects
def fx_loyalty():
    left = smooth(.05, at(ellipsoid(.23, .17, .13), -.09, .06, .3), capsule((-.4, -.04, .28), (-.15, .04, .3), .12), capsule((-.1, .15, .36), (.07, .27, .36), .065))
    right = union(smooth(.05, at(ellipsoid(.2, .16, .12), .16, .05, .28), capsule((.42, -.04, .28), (.2, .04, .28), .12)), *[capsule((.17 - i * .085, .14 - i * .045, .36), (-.02 - i * .07, -.03 - i * .035, .43), .058) for i in range(4)])
    return [P(slab(heart2(1.4), .16, .12), '#FF4F7B', .35), P(left, '#FFD0A8', .55), P(right, '#9A5C38', .55), P(capsule((-.62, -.14, .27), (-.42, -.06, .28), .17), TEAL, .5), P(capsule((.62, -.14, .27), (.42, -.06, .28), .17), GOLD, .5)]
def fx_morale():
    pair = lambda f, x, y, z: union(*[at(f, s * x, y, z) for s in (-1, 1)])
    return [P(ellipsoid(.6, .6, .36), '#FFC22B', .4, dark=.85, glow=.12), P(union(*[rot(at(rbox((.105, .17, .1), .08), 0, .8, 0), 0, 0, i * 36) for i in range(10)]), '#FF9A2E', .4, dark=.8, glow=.12), P(pair(ellipsoid(.07, .105, .05), .2, .12, .335), '#5A2A10', .2),
            P(at(rot(arc(.24, .05, 60), 180, 0, 0), 0, .02, .34), '#8A3312'), P(pair(ellipsoid(.09, .06, .04), .37, -.08, .27), '#FF7A4A')]
def fx_skill():
    cap = [P(rot(rbox((.62, .055, .62), .05), 0, 45, 0), '#6A5BFF', .42), P(at(cone(.36, .4, .16, .05), 0, -.2, 0), '#4A3BD6', .45), gold(union(at(sphere(.08), 0, .08, 0), tube([(0, .09, 0), (.4, .08, .28), (.64, .02, .3)], .04), capsule((.64, .02, .3), (.64, -.26, .3), .045, .085)))]
    return turn([P(slab(gear2(8, .5, .19, .13, .2), .15, .06), '#FFAE2B', .35, dark=.8, metal=.15)], dy=-.3) + turn(cap, 20, 6, -4, 0, .42, .1)
def fx_reputation():
    scallop = lambda q: (np.hypot(q[:, 0], q[:, 1]) - .58 - .055 * np.cos(np.arctan2(q[:, 1], q[:, 0]) * 12)) * .8
    tail = lambda s: rot(at(slab(poly2([(-.17, 0), (.17, 0), (.17, -.85), (0, -.68), (-.17, -.85)], .03), .06, .04), 0, -.3, -.12), 0, 0, s * 20)
    return [P(union(tail(1), tail(-1)), '#2C6FE0', .5), P(slab(scallop, .13, .07), '#4C9BFF', .4), P(at(slab(circle2(.41), .06, .04), 0, 0, .14), WHITE, .4), gold(at(slab(star2(5, .29, .14, .04), .07, .045), 0, .0, .22))]
def fx_nothing():
    c = smooth(.1, at(sphere(.44), -.06, .16, 0), at(sphere(.33), -.54, -.1, .02), at(sphere(.35), .48, -.06, .02), at(rbox((.62, .24, .28), .24), -.03, -.2, .02))
    return [P(c, '#B7AEDB', .7), P(union(*[at(rot(arc(.105, .045, 62), 180, 0, 0), x, .24, z) for x, z in ((-.17, .43), (.17, .385))], at(rot(arc(.07, .035, 60), 180, 0, 0), .02, .1, .44)), '#54487F')]

# ---- states
def state_ok(): return [P(slab(circle2(.8), .2, .1), '#7CCB2B', .36), raised(line2(TICK, .115), .2, WHITE, .1, glow=.2)]
def state_warn(): return [P(slab(poly2([(-.62, -.42), (.62, -.42), (0, .62)], .22), .18, .09), '#FFC21F', .36, dark=.82), raised(u2(line2([(0, .34), (0, -.02)], .1), circle2(.105, 0, -.32)), .17, '#4A2A08', .1)]
def state_bad(): return [P(slab(ngon2(8, .78, .06, 22.5), .2, .09), '#F2382E', .36), raised(u2(line2([(-.27, -.27), (.27, .27)], .115), line2([(-.27, .27), (.27, -.27)], .115)), .2, WHITE, .1, glow=.2)]
def state_lock():
    return [P(union(at(arc(.34, .1, 90), 0, .3, 0), *[capsule((s * .34, .3, 0), (s * .34, .0, 0), .1) for s in (-1, 1)]), '#D5DEF0', .28, metal=.3), P(at(rbox((.62, .5, .26), .13), 0, -.36, 0), '#F0A526', .32, metal=.25, dark=.82, glow=.05),
            raised(u2(circle2(.13, 0, -.28), line2([(0, -.3), (0, -.55)], .065)), .25, '#5A300A', .05)]
def state_new(): return [P(slab(star2(12, .84, .62, .05), .17, .08), '#FF9F1C', .36, dark=.82), raised(star2(5, .42, .2, .06), .18, '#FFF6D8', .09, glow=.25)]
def state_soldout(): return turn(openbox(.62, .46, .5, .19, 8), 84, 0, 0)

# ---- actions
def act_auto():
    return turn([P(capsule((0, -.95, 0), (0, .12, 0), .1), '#7A5BFF', .35), P(union(capsule((0, -.98, 0), (0, -.8, 0), .115), capsule((0, .02, 0), (0, .16, 0), .115)), WHITE, .35), P(at(slab(star2(5, .5, .24, .07), .13, .1), 0, .5, 0), '#FFBE2B', .3, dark=.85, glow=.15)], 0, 0, -38) + [spark(-.42, .62, 0, .22), spark(.66, -.28, 0, .18)]
def act_undo(): return [arrow('#38C8FF', -60, 170, .5, .14, .15, .34)]
def act_compare(): return turn(phone('#FF7A2E', .36, .72), 0, 6, 7, -.42, -.03, .1) + turn(phone('#AEB6CF', .36, .72, .13, '#8E97B5', '#D8DDEC'), 0, 6, -7, .44, .0, -.18)
def act_rotate(): return turn(chip('#8492BD'), 0, 0, 12, s=.62) + [arrow('#38C8FF', a, a + 140, .8, .1, .1, .22) for a in (20, 200)]
def act_remove():
    b = cut(at(cone(.4, .52, .5, .06), 0, -.3, 0), at(cone(.32, .44, .48, .03), 0, -.18, 0)); ribs = [capsule((.43 * np.sin(a), -.62, .43 * np.cos(a)), (.5 * np.sin(a), .02, .5 * np.cos(a)), .045) for a in np.radians([-35, 0, 35, 70])]
    return [P(b, '#F4483D', .42), P(union(*ribs, at(torus(.52, .06), 0, .18, 0)), '#FFB3A8', .42)] + turn([P(union(cyl(.58, .06, .05), at(arc(.14, .05, 90), 0, .07, 0)), '#FF8A7D', .4)], 8, 0, 30, -.14, .56, 0)
def act_copy():
    def sheet(c, l):
        draw = u2(minus2(box2(.24, .38, .09, -.1, -.04), box2(.17, .31, .04, -.1, -.04)), box2(.1, .085, .02, -.1, .12), line2([(.06, .36), (.06, .54)], .045), *[circle2(.045, x, y) for x in (-.18, -.02) for y in (-.12, -.25)], *[line2([(.27, y), (.42, y)], .04) for y in (.3, .1, -.1)])
        return [P(slab(box2(.6, .74, .07), .06, .035), c, .5), raised(draw, .06, l, .03, glow=.15)]
    return turn(sheet('#7FB4FF', '#CFE3FF'), 0, 0, 10, -.26, .2, -.22) + turn(sheet('#2F6FE6', WHITE), 0, 0, -6, .2, -.14, .14)
def act_restock(): return box(.7, .54, .5) + turn([P(slab(circle2(.44), .1, .06), WHITE, .4), raised(plus2(.21, .1), .1, '#5DB51E', .08, glow=.1)], dx=.3, dy=-.24, dz=.6)
def act_ask(): return [bubble('#FFF6EC', .82, .6)] + turn(coin(.4, .1), dz=.22)
def act_settings(): return [P(slab(gear2(8, .6, .2, .16, .25), .2, .08), '#A79BFF', .36), P(at(ring(.36, .06), 0, 0, .19), '#D9D3FF', .35)]
def act_save():
    return [P(slab(poly2([(-.68, -.68), (.68, -.68), (.68, .42), (.42, .68), (-.68, .68)], .1), .14, .07), '#4A7BFF', .4), P(at(rbox((.4, .24, .05), .03), -.06, .54, .13), '#D7DFEF', .3, metal=.2), P(at(rbox((.085, .15, .05), .02), .14, .54, .16), '#3A4670'),
            P(at(rbox((.52, .36, .05), .04), 0, -.36, .13), '#FFF8EC', .55), P(union(*[at(rbox((.38, .05, .04), .03), 0, y, .165) for y in (-.24, -.44)]), CORAL)]
def act_sound():
    horn = rot(cut(cone(.2, .62, .3, .05), at(cone(.05, .52, .26, .03), 0, .12, 0)), 0, 0, -90)
    return turn([P(horn, '#FF9A3C', .4), P(at(rbox((.2, .25, .25), .08), -.42, 0, 0), '#5E6C9C', .4), P(at(sphere(.2), .14, 0, 0), '#FFE3A8', .35, glow=.35)], 0, -12, 0) + turn(waves(TEAL, (.72, 1.0), 38, .085), dx=.06)

# ---- prizes
def star(): return [P(slab(star2(5, .82, .42, .11), .24, .2), '#FFBC22', .28, dark=.85, glow=.1), P(at(rot(ellipsoid(.05, .14, .03), 0, 0, -30), -.14, .3, .235), WHITE, .2, glow=.7)]
def trophy_device(): return cup('#FFB92A', '#8A3E2A') + turn(phone('#38C8FF', .27, .4, .1), 0, 0, -6, 0, .52, .02)
def trophy_value(): return cup('#C8D4EC', '#3F5C9C') + turn(coin(.35, .09), dy=.58)
def trophy_innovator():
    return cup('#9A66FF', '#4A2F8E') + [P(smooth(.1, at(sphere(.29), 0, .74, 0), at(cyl(.14, .12, .03), 0, .45, 0)), '#FFE36A', .15, glow=.45, spec=1), P(union(*[at(torus(.13, .045), 0, y, 0) for y in (.36, .27)]), STEEL, .3, metal=.3),
                                       P(rot(at(ellipsoid(.04, .1, .03), -.08, .82, .27), 0, 0, -8), WHITE, .2, glow=.8)]
def goal():
    def pt(p, N, c): k = (np.floor((p[:, 0] + .28) / .25) + np.floor((p[:, 1] - .08) / .25)) % 2 < .5; return np.where(k[:, None], lin('#3A4166', .7), lin('#FFFFFF', .7))
    bent = lambda p: np.stack([p[:, 0], p[:, 1] + .05 * np.sin(p[:, 0] * 5), p[:, 2] - .09 * np.sin(p[:, 0] * 6)], -1); cloth = slab(box2(.5, .375, .05, .22, .455), .06, .04)
    hill = lambda p: np.maximum(at(ellipsoid(.85, .5, .6), 0, -.95, 0)(p), -.98 - p[:, 1]) - .03
    return [P(hill, '#6CC23A', .6), P(union(capsule((-.32, -.55, 0), (-.32, .9, 0), .065), at(sphere(.1), -.32, .95, 0)), GOLD, .35, dark=.85), painted(lambda p: cloth(bent(p)) * .8, lambda p, N, c: pt(bent(p), N, c), .5)]


NAMES = '''nav_home nav_bench nav_research nav_market nav_products nav_deals nav_company nav_money cash rp news calendar wait axis_perf axis_screen axis_stamina axis_build axis_features
stat_score stat_cost stat_price stat_heat stat_space stat_weight stat_stock stat_delivery stat_sales stat_share stat_buyers stat_reach stat_appeal stat_profit stat_time fx_loyalty fx_morale fx_skill fx_reputation fx_nothing
state_ok state_warn state_bad state_lock state_new state_soldout act_auto act_undo act_compare act_rotate act_remove act_copy act_restock act_ask act_settings act_save act_sound star trophy_device trophy_value trophy_innovator goal'''.split()


def fit(parts, n=120, z=1.9):
    """Camera centre and zoom so that the silhouette fills FILL of the frame."""
    a, b = np.radians(YAW), np.radians(PITCH); fw = -V(np.sin(a) * np.cos(b), np.sin(b), np.cos(a) * np.cos(b)); r = np.cross(fw, V(0, 1, 0)); r = r / length(r); u = np.cross(r, fw)
    ys, xs = np.nonzero(shade(parts, n, n, yaw=YAW, pitch=PITCH, zoom=z)[..., 3] > 0); f = lambda i: (2 * i / n - 1) * z; x0, x1, y0, y1 = f(xs.min()), f(xs.max() + 1), -f(ys.max() + 1), -f(ys.min())
    return dict(yaw=YAW, pitch=PITCH, zoom=max(x1 - x0, y1 - y0) / 2 / FILL, center=tuple(r * F((x0 + x1) / 2) + u * F((y0 + y1) / 2)))
def solid(im):
    """Close single see-through pixels left where two shapes meet."""
    a = np.asarray(im).copy(); p = np.pad(a[..., 3], 1); n = np.minimum.reduce([p[:-2, 1:-1], p[2:, 1:-1], p[1:-1, :-2], p[1:-1, 2:]]); a[..., 3] = np.where(n > 250, 255, a[..., 3]); return Image.fromarray(a, 'RGBA')
def make(job):
    name, folder, size, ss = job; parts = globals()[name](); solid(render(parts, size=size, ss=ss, **fit(parts))).save(Path(folder) / f'{name}.png', optimize=True); return name


def sheets(folder, prefix, names):
    """Each icon large on its card colour, then 64, 44, 28 and 24 px on dark and coloured grounds."""
    from PIL import ImageDraw
    bgs = ['#4A2B52', '#17505A', '#46308C', '#24478C', '#7A3F2A', '#74305C', '#2F5F3C', '#5E4A1C', '#343368']; out = []
    for s in range(0, len(names), 20):
        sh = Image.new('RGB', (1500, 920), '#0E0C1C'); d = ImageDraw.Draw(sh)
        for i, n in enumerate(names[s:s + 20]):
            x, y = i % 5 * 300, i // 5 * 230; im = Image.open(Path(folder) / f'{n}.png').convert('RGBA').resize((192, 192), Image.LANCZOS); c = bgs[(s + i) % 9]
            d.rectangle((x + 2, y + 2, x + 197, y + 197), fill=c); sh.paste(im, (x + 4, y + 4), im); d.text((x + 6, y + 202), n, fill='#FFFFFF')
            for px, bg, yy in ((64, '#17122E', 2), (44, c, 72), (28, '#17122E', 122), (24, c, 156)):
                d.rectangle((x + 204, y + yy, x + 210 + px, y + yy + px + 4), fill=bg); t = im.resize((px, px), Image.LANCZOS); sh.paste(t, (x + 207, y + yy + 2), t)
        p = f'{prefix}_{s // 20 + 1}.png'; sh.save(p); out.append(p)
    return out


if __name__ == '__main__':
    a = sys.argv[1:]; draft = '--draft' in a; only = '--sheet-only' in a; pre = None
    for k in ('--sheet', '--sheet-only'):
        if k in a: i = a.index(k); pre = a[i + 1]; del a[i:i + 2]
    names = [n for n in a if not n.startswith('--')] or NAMES; bad = [n for n in names if n not in NAMES]
    if bad: sys.exit('unknown: ' + ' '.join(bad))
    if draft and not pre: sys.exit('--draft needs --sheet <prefix>')
    folder = Path(f'{pre}_draft') if draft else OUT; folder.mkdir(parents=True, exist_ok=True)
    if not only:
        with ProcessPoolExecutor(min(4, len(names))) as ex:
            for n in ex.map(make, [(n, str(folder), 128 if draft else SIZE, 1 if draft else 2) for n in names]): print(n, flush=True)
    if pre: print(*sheets(folder, pre, names), sep='\n')
