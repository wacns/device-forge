"""Research, facility, venue, market, loan and stock pictures (package c, group "research").

    python art_research.py                    render all 61 finals (256 x 256) into DFArt/research
    python art_research.py bay_idle venue_*   only these
    options: --out DIR  --size N  --ss N  --jobs N (at most 4)  --sheet FILE (contact sheet)  --list

Every scene is a function that returns (parts, options). The camera frames each object by itself: see frame().
"""
from __future__ import annotations
import os
os.environ.setdefault('OMP_NUM_THREADS', '1'); os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import argparse, copy, fnmatch, sys, time
from concurrent.futures import ProcessPoolExecutor, as_completed
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from sdf import *

OUT = Path(__file__).resolve().parents[2] / 'Client.Unity/Assets/DeviceForge/Art/Resources/DFArt/research'

# ---- colours: base colours are darker than they come out, because lit planes gain one to two steps
INK, GRAPH, STEEL, WHITE, CREAM = '#1C1B2B', '#2B303B', '#A9B4C8', '#D9DEEA', '#E8D9BC'
AMBER, GOLD, CORAL, TEAL, BLUE, VIOLET, LIME, PINK, RED = '#F29A14', '#EFA91C', '#F0523A', '#1FA99C', '#2F78E0', '#7D52E0', '#74B52E', '#E84F86', '#D8382E'
GREEN, LEAF, CARD, WOOD, WARM = '#2F8F63', '#3F9A3C', '#BD7C3E', '#9A5B2E', '#FFC95A'
SKINS = ['#E8A987', '#8D5A3C', '#C98A5E', '#F0BC9C', '#6F4630']
HAIRS = ['#3A2A2A', '#17131C', '#8A4A22', '#D9A441', '#5A3324']


# ---- materials
def pl(c, **k): return mat(c, **{**dict(rough=.42), **k})
def mt(c, **k): return mat(c, **{**dict(rough=.28, metal=.7), **k})
def rb(c, **k): return mat(c, **{**dict(rough=.75), **k})
def gl(c, g=.6, **k): return mat(c, **{**dict(rough=.3, glow=g), **k})
def glass(c, **k): return mat(c, **{**dict(rough=.08, spec=1), **k})


# ---- shapes
def B(w, h, d, x=0, y=0, z=0, r=.05): return at(rbox((w, h, d), min(r, .95 * min(w, h, d))), x, y, z)
def C(r, h, x=0, y=0, z=0, e=.03): return at(cyl(r, h, min(e, .9 * h, .9 * r)), x, y, z)
def Cz(r, h, x=0, y=0, z=0, e=.03): return at(rot(cyl(r, h, min(e, .9 * h, .9 * r)), 90, 0, 0), x, y, z)
def Cx(r, h, x=0, y=0, z=0, e=.03): return at(rot(cyl(r, h, min(e, .9 * h, .9 * r)), 0, 0, 90), x, y, z)
def S(r, x=0, y=0, z=0): return at(sphere(r), x, y, z)
def El(a, b, c, x=0, y=0, z=0): return at(ellipsoid(a, b, c), x, y, z)
def Tz(R, r, x=0, y=0, z=0): return at(rot(torus(R, r), 90, 0, 0), x, y, z)
def fat(f, r): return lambda p: f(p) - r
def Pr(poly, h, r=.04):
    """Extruded polygon with rounded outline corners."""
    return fat(prism(poly, max(h - r, .012), .01), r)
def rep(f, n, s):
    """n = (nx, ny, nz) copies, spacing s, centred. For shapes that are symmetric and smaller than the spacing."""
    n = np.array(n, F); s = np.array([q or 1 for q in s], F); c = (n - 1) / 2
    return lambda p: f(p - (np.clip(np.rint(p / s + c), 0, n - 1) - c) * s)
def loop(w, h, r, t):
    """A rounded rectangle bent from a tube of radius t, in the XY plane."""
    def f(p):
        q = np.abs(p[:, :2]) - V(w - r, h - r); d = length(np.maximum(q, 0)) + np.minimum(q.max(-1), 0) - r
        return np.hypot(d, p[:, 2]) - t
    return f
def curve(fn, n, r): return tube([fn(i / n) for i in range(n + 1)], r)
BOLT = [(.08, .34), (-.2, -.04), (-.02, -.04), (-.08, -.34), (.2, .06), (.02, .06)]
def star(R, r, n=5): return [((R if i % 2 == 0 else r) * np.sin(i * np.pi / n), (R if i % 2 == 0 else r) * np.cos(i * np.pi / n)) for i in range(2 * n)]


# ---- groups of parts
def G(parts, pos=(0, 0, 0), r=(0, 0, 0), s=1.):
    """Turn (degrees about X, Y, Z), scale and move a list of parts; painted materials move with them."""
    a, b, c = np.radians(r)
    X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]]); Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]]); M = (Z @ Y @ X).astype(F); o = V(*pos); s = F(s); out = []
    for q in parts:
        m = q.m
        if m.paint is not None:
            m = copy.copy(m); m.paint = lambda p, N, col, g=q.m.paint: g(((p - o) @ M) / s, N @ M, col)
        out.append(Part(lambda p, f=q.f: f(((p - o) @ M) / s) * s, m))
    return out
def T(f, pos=(0, 0, 0), r=(0, 0, 0), s=1.): return G([Part(f, _PLAIN)], pos, r, s)[0].f
_PLAIN = mat('#ffffff')
_g = np.linspace(-2.6, 2.6, 41, dtype=F); _GRID = np.stack(np.meshgrid(_g, _g, _g, indexing='ij'), -1).reshape(-1, 3)
def bounded(f):
    """Same shape, but far away only the distance to its box is computed. This is what makes large scenes quick."""
    near = f(_GRID) < .17
    if not near.any(): return f
    q = _GRID[near]; lo, hi = q.min(0) - .07, q.max(0) + .07; c, h = (lo + hi) / 2, (hi - lo) / 2
    def g(p):
        d = np.abs(p - c) - h; d = length(np.maximum(d, 0)) + np.minimum(d.max(-1), 0); k = d < .4
        if k.all(): return f(p)
        if k.any(): d[k] = f(p[k])
        return d
    return g
def tidy(parts):
    """Bound every shape, then join the shapes that share one plain material."""
    by = {}; out = []
    for q in parts:
        m = q.m; f = bounded(q.f)
        if m.paint is not None: out.append(Part(f, m)); continue
        by.setdefault((tuple(m.color), m.rough, m.metal, m.glow, m.spec), (m, []))[1].append(f)
    return out + [Part(fs[0] if len(fs) == 1 else union(*fs), m) for m, fs in by.values()]


# ---- shared toys
def phone(c=BLUE, scr='#9FE8B4', g=.5, keys=CREAM, ant=True):
    """Our pocket device, front to +Z, half size .3 x .56 x .1."""
    P = [Part(B(.3, .56, .1, r=.09), pl(c)), Part(B(.235, .185, .03, 0, .24, .09, r=.03), pl(INK, rough=.2)), Part(B(.19, .14, .03, 0, .24, .105, r=.02), gl(scr, g)),
         Part(at(rep(B(.053, .036, .035, r=.03), (3, 4, 1), (.155, .115, 0)), 0, -.27, .1), pl(keys))]
    return P + ([Part(capsule((.2, .5, -.01), (.2, .76, -.01), .05), rb(GRAPH))] if ant else [])
def flask(c=VIOLET, g=.35):
    """Lab flask on y = 0, about 1 high; a gap in the glass shows the liquid."""
    return [Part(at(cone(.36, .2, .17, .06), 0, .17, 0), gl(c, g, rough=.15)), Part(at(cone(.17, .1, .06, .02), 0, .43, 0), glass('#C9D6EC')), Part(C(.09, .14, 0, .6, 0), glass('#C9D6EC')),
            Part(at(torus(.105, .035), 0, .75, 0), glass('#E4EAF6')), Part(union(S(.06, -.07, .93, 0), S(.045, .08, 1.05, .03)), gl('#B78CFF', .5))]
def chipset(c=GRAPH, top=AMBER, board=None):
    """Flat chip on y = 0, half size .3."""
    P = [Part(B(.24, .07, .24, 0, .1, 0, r=.03), pl(c, rough=.3)), Part(B(.13, .03, .13, 0, .17, 0, r=.02), mt(top)),
         Part(union(*[at(rep(B(.032, .035, .07, r=.02), (4, 1, 1), (.12, 0, 0)), 0, .05, s * .27) for s in (-1, 1)], *[at(rep(B(.07, .035, .032, r=.02), (1, 1, 4), (0, 0, .12)), s * .27, .05, 0) for s in (-1, 1)]), mt('#E8B050'))]
    return P + ([Part(B(.42, .035, .42, 0, 0, 0, r=.03), pl(board))] if board else [])
def coin(r=.2, h=.045):
    """Coin with its face to +Z."""
    return [Part(union(Cz(r, h, e=.02), Tz(r * .8, r * .11, z=h), Cz(r * .3, h + .02, e=.015)), mt(GOLD, metal=.55, glow=.12))]
def carton(w=.4, h=.33, d=.4, tape=PINK):
    """Cardboard box standing on y = 0."""
    return [Part(B(w, h, d, 0, h, 0, r=.04), rb(CARD)), Part(union(B(w * .2, .012, d + .012, 0, 2 * h, 0, r=.01), B(w * .2, h * .3, .012, 0, h * 1.72, d + .002, r=.01), B(w * .2, h * .3, .012, 0, h * 1.72, -d, r=.01)), pl(tape)),
            Part(union(B(w * .3, h * .07, .012, -w * .45, h * .55, d, r=.008), B(w * .2, h * .07, .012, -w * .55, h * .3, d, r=.008)), rb('#7E4E24'))]
def person(i=0, shirt=TEAL, style=0, arms=0):
    """Small whole figure on y = 0, 1.1 high, looking to +Z. arms: 0 down, 1 forward (holding), 2 one up."""
    sk, ha = SKINS[i % 5], HAIRS[i % 5]; y = .82
    P = [Part(smooth(.1, at(cone(.27, .15, .26, .1), 0, .3, 0), El(.2, .16, .15, 0, .48, 0)), rb(shirt)), Part(union(S(.25, 0, y, 0), S(.055, -.25, y - .02, 0), S(.055, .25, y - .02, 0), S(.038, 0, y - .035, .25)), mat(sk, rough=.55)),
         Part(union(*[El(.032, .045, .022, s * .095, y + .02, .232) for s in (-1, 1)]), mat('#1D1A22', rough=.1)), Part(at(rot(arc(.075, .014, 50), 180, 0, 0), 0, y - .055, .232), mat('#8C3B3B'))]
    cap = cut(S(.285, 0, y + .04, -.025), at(rot(rbox((.4, .3, .3), .1), -14, 0, 0), 0, y - .12, .25))
    if style == 0: cap = smooth(.06, cap, El(.19, .09, .13, .05, y + .25, .1))
    if style == 1: cap = union(cap, S(.13, 0, y + .33, -.06))
    if style == 2: cap = smooth(.08, cap, El(.27, .32, .16, 0, y - .12, -.16))
    if style == 3: cap = union(*[S(.12, .2 * np.cos(a), y + .16 + .03 * np.sin(3 * a), .2 * np.sin(a) - .04) for a in np.arange(0, 6.2, .9)], S(.17, 0, y + .22, -.05), cap)
    a = {0: [((-.2, .5, 0), (-.3, .24, .05)), ((.2, .5, 0), (.3, .24, .05))], 1: [((-.2, .48, .02), (-.27, .32, .16)), ((.2, .48, .02), (.27, .32, .16))], 2: [((-.2, .5, 0), (-.3, .24, .05)), ((.2, .5, 0), (.36, .72, .05))]}[arms]
    hands = union(capsule((-.27, .32, .16), (-.09, .32, .29), .06), capsule((.27, .32, .16), (.09, .32, .29), .06)) if arms == 1 else union(*[S(.07, *q) for _, q in a])
    return P + [Part(cap, mat(ha, rough=.45)), Part(union(*[capsule(p, q, .07) for p, q in a]), rb(shirt)), Part(hands, mat(sk, rough=.55))]
def tree(h=.5, c=LEAF):
    return [Part(C(.05, h * .3, 0, h * .3, 0), rb(WOOD)), Part(smooth(.06, S(h * .38, 0, h * .85, 0), S(h * .27, h * .12, h * 1.16, 0), S(h * .27, -h * .18, h * .72, h * .14)), rb(c))]
def bag(s=1., mark=True):
    """Money bag on y = 0, about .95 high."""
    P = [Part(smooth(.14, El(.38, .36, .34, 0, .33, 0), at(cone(.24, .1, .12, .04), 0, .66, 0), at(cone(.09, .2, .08, .03), 0, .86, 0)), rb('#A9713A')), Part(at(torus(.115, .045), 0, .755, 0), pl(CORAL))]
    return G(P + (G(coin(.17, .05), (0, .34, .33)) if mark else []), s=s)
def lawn(w=.95, d=.8, c='#4C9B45', h=.06): return [Part(B(w, h, d, 0, -h, 0, r=.055), rb(c))]
def board(hw=.4, hd=.4): return [Part(B(hw, .04, hd, r=.03), pl(GREEN)), Part(union(*[capsule((-hw * .8, .04, z), (hw * .8, .04, z), .012) for z in (-hd * .7, hd * .7)]), mt('#E8B050'))]


# ---- Process: silicon wafers
def _hue(h): return np.stack([np.clip(np.abs((np.asarray(h) % 1. * 6 + o) % 6 - 3) - 1, 0, 1) for o in (0, 4, 2)], -1)
def wafer(n, sp, hf, disc, die, clip=None):
    d = rep(B(hf, hf, .035, r=.02), (n, n, 1), (sp, sp, 0)); d = inter(d, Cz(clip, .2)) if clip else d
    return [Part(cut(Cz(.88, .05), S(.09, 0, -.92, 0)), disc), Part(at(d, 0, 0, .05), die)]
def wstand(c=GRAPH): return [Part(union(B(.42, .06, .3, 0, -1.0, -.02), *[capsule((s * .34, -.98, .12), (s * .4, -.74, .16), .06) for s in (-1, 1)], *[capsule((s * .3, -.98, -.2), (s * .34, -.5, -.3), .06) for s in (-1, 1)]), rb(c))]
WK = dict(ground=-1.06, pitch=18)
def process_t1(): return G(wafer(2, .56, .255, mt('#6E7890', metal=.4, rough=.45), pl('#39425A')), r=(-16, 0, 0)) + wstand(), WK
def process_t2(): return G(wafer(3, .385, .165, mt('#B98A4A', metal=.5), mt('#F0A020', metal=.45, glow=.1)), r=(-16, 0, 0)) + wstand(), WK
def process_t3():
    W = wafer(4, .295, .122, mt('#2B7F8C', metal=.45), mt('#25C7B4', metal=.35, glow=.12))
    W[1] = Part(cut(W[1].f, B(.14, .14, .2, .4425, .4425, .1)), W[1].m); W.append(Part(B(.122, .122, .03, .58, .60, .42, r=.02), gl('#4FF0DA', .35)))
    W.append(Part(union(capsule((.5, .66, .44), (.98, 1.22, .62), .045, .06), capsule((.66, .56, .44), (1.12, 1.1, .62), .045, .06), S(.1, 1.07, 1.18, .62)), mt('#C9D2E4')))
    return G(W, r=(-16, 0, 0)) + wstand(), WK
def process_t4():
    rain = lambda p, N, c: np.clip(_hue(.5 + p[:, 0] * .42 + p[:, 1] * .3) * .62 + .1, 0, 1).astype(F)
    W = wafer(11, .137, .054, mat('#ffffff', rough=.2, metal=.4, paint=lambda p, N, c: rain(p, N, c) * F(.3)), mat('#ffffff', rough=.16, metal=.3, glow=.22, paint=rain), clip=.8)
    W += [Part(capsule((.12, .12, .1), (.62, .82, 1.0), .035), gl('#5FF4FF', .9)), Part(S(.1, .12, .12, .1), gl('#E8FFFF', .95)), Part(at(Pr(star(.24, .05, 4), .03, .015), .12, .12, .13), gl('#BFFBFF', .9))]
    W += G([Part(cyl(.17, .24, .05), pl(WHITE)), Part(C(.11, .08, 0, -.27, 0), pl(GRAPH)), Part(at(torus(.172, .03), 0, .05, 0), pl(VIOLET))], (.7, .94, 1.13), (38, 0, -35))
    return G(W, r=(-16, 0, 0)) + wstand('#4A3A86'), {**WK, 'yaw': 24}


# ---- Assembly
def assembly_t1():
    ph = G([Part(B(.36, .62, .07, r=.06), pl(VIOLET)), Part(B(.3, .56, .05, 0, 0, .06, r=.04), pl('#33285C')), Part(B(.2, .16, .04, 0, .28, .1, r=.02), gl('#9FE8B4', .35)), Part(B(.24, .2, .035, 0, -.2, .1, r=.02), pl(GREEN)),
            Part(B(.1, .09, .04, -.06, -.18, .13, r=.02), pl(INK)), Part(union(*[Cz(.045, .02, x, y, .11) for x in (-.24, .24) for y in (-.5, .5)]), mt('#E8B050'))], (0, .02, 0), (-90, 16, 0), 1.65)
    ax = lambda t: (.32 + .34 * t, .2 + 1.25 * t, -.1 - .1 * t)
    sd = [Part(capsule(ax(0), ax(.5), .045), mt('#C9D2E4')), Part(capsule(ax(.5), ax(1.02), .13), pl(AMBER)), Part(capsule(ax(.42), ax(.46), .15), pl(GRAPH)), Part(S(.08, *ax(1.12)), pl('#B8620A'))]
    skin = rb('#E6EAF4', rough=.6); roll = [capsule((-.17, y, .17 - .02 * abs(y) * 5), (.16, y - .02, .2), .078) for y in (.21, .07, -.07, -.2)]
    fist = [Part(smooth(.05, El(.22, .29, .17, .06, 0, -.02), *roll, capsule((.08, .24, .04), (-.12, .33, .16), .08)), skin), Part(T(cyl(.19, .1, .05), (.36, -.03, -.08), (0, 0, 78)), pl(CORAL))]
    fing = [capsule((.08, 0, z), (.5 + d, .02, z * 1.35), .075) for z, d in ((-.21, -.05), (-.07, .04), (.07, .05), (.21, -.02))]
    flat = [Part(smooth(.05, El(.27, .11, .29), capsule((-.08, 0, .22), (.2, 0, .5), .08), *fing), skin), Part(Cx(.21, .09, -.31, 0, 0, e=.05), pl(CORAL))]
    return ph + sd + G(fist, ax(.72), (0, 0, -14), 1.12) + G(flat, (-.66, .27, .3), (0, 12, -4), 1.1), dict(ground=-.1, pitch=38, yaw=20)
def robot(c=AMBER, tip=(.52, .62, .12)):
    """Little lab arm: base at the left back, tool pointing down at tip."""
    a, b, e = (-.5, .2, -.1), (-.42, 1.02, -.08), (tip[0], tip[1] + .42, tip[2])
    return [Part(union(C(.3, .07, -.5, .06, -.1, e=.04), C(.2, .1, -.5, .2, -.1)), pl(GRAPH)), Part(union(capsule(a, b, .13), capsule(b, e, .105)), pl(c)), Part(union(S(.17, *b), S(.14, *e)), pl('#3B4258')),
            Part(union(S(.075, b[0] + .06, b[1] + .02, b[2] + .13), S(.065, e[0] + .05, e[1], e[2] + .11)), pl(WHITE)), Part(C(.075, .13, tip[0], tip[1] + .24, tip[2]), mt(STEEL)),
            Part(union(B(.17, .04, .06, tip[0], tip[1] + .1, tip[2]), *[B(.035, .1, .05, tip[0] + s * .15, tip[1] + .02, tip[2], r=.025) for s in (-1, 1)]), pl(GRAPH))]
def assembly_t2():
    P = [Part(B(.98, .06, .62, 0, -.06, .1), pl('#5A3FA8'))] + robot() + G(board(.42, .4), (.42, .05, .16)) + G(chipset(), (.52, .48, .12), s=.52)
    return P + [Part(B(.13, .012, .13, .52, .1, .12, r=.01), gl('#FFE08A', .8)), Part(union(B(.07, .05, .1, .2, .13, .34, r=.02), B(.1, .05, .06, .66, .13, -.12, r=.02)), pl(INK))], dict(ground=-.12, pitch=24)
def assembly_t3():
    return [Part(union(B(.72, .12, .5), B(.72, .16, .42, 0, 1.36, 0, r=.08)), pl(VIOLET)), Part(union(*[C(.075, .6, s * .56, .7, -.1) for s in (-1, 1)]), mt(STEEL)),
         Part(C(.12, .2, 0, 1.08, 0), mt(STEEL)), Part(B(.42, .09, .34, 0, .82, 0), pl(AMBER)), Part(at(rep(B(.08, .05, .06, r=.03), (3, 1, 3), (.25, 0, .19)), 0, .71, 0), pl(GRAPH)),
         Part(B(.44, .05, .36, 0, .16, .02), pl('#3B3560')), Part(at(rep(B(.09, .05, .065, r=.035), (3, 1, 3), (.25, 0, .2)), 0, .24, .02), pl(CREAM)),
         Part(S(.07, .5, 1.36, .43), gl('#9BF05A', .6)), Part(union(*[B(.07, .035, .02, -.45 + .2 * i, 1.36, .42, r=.015) for i in range(3)]), pl(INK))], dict(ground=-.12, pitch=22)
def assembly_t4():
    half = lambda c: [Part(B(.42, .055, .74, r=.05), pl(c, rough=.25))]
    top = half('#B9A2F5') + [Part(B(.33, .025, .3, 0, .05, -.28, r=.02), glass(INK)), Part(B(.28, .02, .25, 0, .068, -.28, r=.015), gl('#7FE9E0', .5)), Part(at(rep(B(.075, .025, .045, r=.02), (3, 1, 3), (.21, 0, .15)), 0, .055, .36), pl(WHITE))]
    bot = half(VIOLET) + [Part(B(.36, .04, .66, 0, .04, 0, r=.03), pl('#2F2560')), Part(B(.27, .03, .34, 0, .08, .22, r=.025), pl(BLUE)), Part(B(.27, .025, .2, 0, .08, -.38, r=.02), pl(GREEN)), Part(B(.09, .03, .08, .05, .11, -.38, r=.02), pl(INK))]
    ar = [Part(Pr([(0, -.2), (-.17, .02), (-.065, .02), (-.065, .2), (.065, .2), (.065, .02), (.17, .02)], .05, .025), gl(AMBER, .35))]
    return G(top, (0, .62, -.06), (12, 0, 0)) + bot + G(ar, (-.66, .34, .4), (0, 30, 0), 1.1) + G(ar, (.68, .34, .1), (0, 30, 0), 1.1), dict(ground=-.055, pitch=28)
def assembly_t5():
    bot = [Part(B(.36, .62, .06, r=.055), pl('#5B3BC0')), Part(at(rep(B(.075, .055, .035, r=.03), (3, 4, 1), (.215, .15, 0)), 0, -.3, .06), pl(CREAM))]
    top = [Part(B(.36, .5, .07, r=.065), pl('#B9A2F5', rough=.25)), Part(B(.29, .36, .03, 0, .06, .06, r=.02), glass(INK)), Part(B(.25, .32, .025, 0, .06, .075, r=.015), gl('#7FE9E0', .5)), Part(B(.12, .03, .03, 0, -.4, .07, r=.025), pl(WHITE))]
    rail = [Part(union(*[B(.035, .92, .035, s * .3, .28, .02, r=.03) for s in (-1, 1)]), mt('#E8B050'))]
    ar = [Part(Pr([(0, .3), (-.2, .05), (-.075, .05), (-.075, -.3), (.075, -.3), (.075, .05), (.2, .05)], .05, .03), gl(AMBER, .35))]
    P = G(bot, (0, -.05, 0)) + G(rail, (0, 0, .03)) + G(top, (0, .72, .16)) + G(ar, (.66, .55, .12))
    return G(P, r=(-24, 0, 0)) + [Part(B(.6, .06, .34, 0, -.72, .22), pl(GRAPH))], dict(ground=-.78, yaw=24, pitch=16)


# ---- Track badges
HEXA = [(.8 * np.sin(i * np.pi / 3), .8 * np.cos(i * np.pi / 3)) for i in range(6)]
def hexring(R, w, h, e=.05):
    """Upright hexagonal ring with rounded corners and a near exact distance, so that shadows inside it stay clean: middle radius R, half width w, half depth h."""
    n = V(*[np.sin(i * np.pi / 3 + np.pi / 6) for i in range(6)]), V(*[np.cos(i * np.pi / 3 + np.pi / 6) for i in range(6)])
    def f(p):
        d = .045 * np.log(np.exp((p[:, :1] * n[0] + p[:, 1:2] * n[1] - R) / .045).sum(-1)); q = np.stack([np.abs(d) - w + e, np.abs(p[:, 2]) - h + e], -1); return (length(np.maximum(q, 0)) + np.minimum(q.max(-1), 0) - e) * .97
    return f
def badge(rim, face, sym):
    return [Part(hexring(.715, .085, .16), mt(rim, metal=.25, rough=.35)), Part(at(Pr(HEXA, .06, .03), 0, 0, -.03), pl(face))] + G(sym, (0, 0, .06)), dict(yaw=20, pitch=10)
def track_silicon():
    c = [Part(B(.34, .34, .09, 0, 0, .06), pl(GRAPH, rough=.3)), Part(B(.18, .18, .05, 0, 0, .15, r=.03), mt('#FFB02E', glow=.25)),
         Part(union(*[at(rep(B(.045, .075, .05, r=.03), (3, 1, 1), (.2, 0, 0)), 0, s * .4, .04) for s in (-1, 1)], *[at(rep(B(.075, .045, .05, r=.03), (1, 3, 1), (0, .2, 0)), s * .4, 0, .04) for s in (-1, 1)]), mt('#F6D48A'))]
    return badge('#F29A14', '#A85A08', c)
def track_process():
    w = [Part(Cz(.5, .05, z=.05), mt('#D6DCEA', metal=.4)), Part(at(union(*[rep(B(.066, .066, .03, r=.02), (*n, 1), (.166, .166, 0)) for n in ((5, 3), (3, 5))]), 0, 0, .1), mt('#F08A3C', metal=.4, glow=.15))]
    return badge('#C46A35', '#74331A', w)
def track_radio():
    s = [Part(union(capsule((0, -.4, .06), (0, .16, .06), .06), B(.27, .06, .08, 0, -.44, .06, r=.05), capsule((-.15, -.1, .06), (.15, -.1, .06), .045), capsule((-.2, -.25, .06), (.2, -.25, .06), .045)), pl(WHITE)), Part(S(.12, 0, .2, .08), gl('#FFE08A', .5)),
         Part(union(*[at(rot(arc(R, .05, 38), 0, 0, a), 0, .2, .07) for R in (.27, .45) for a in (-90, 90)]), gl('#45E8D6', .5))]
    return badge('#F0523A', '#96281E', s)
def track_display():
    s = [Part(B(.44, .34, .07, 0, .04, .05, r=.06), pl(INK, rough=.25)), Part(B(.36, .26, .03, 0, .04, .12, r=.03), gl('#7FF0E2', .55)), Part(union(T(B(.05, .2, .03, r=.03), (-.12, .05, .14), (0, 0, -28)), T(B(.03, .16, .03, r=.025), (.03, .05, .14), (0, 0, -28))), gl('#FFFFFF', .7)),
         Part(union(B(.06, .09, .05, 0, -.38, .05), B(.22, .045, .07, 0, -.46, .07)), pl(WHITE))]
    return badge('#1FA99C', '#0D5F62', s)
def track_cells():
    s = [Part(B(.27, .4, .1, 0, -.05, .07, r=.09), pl(WHITE)), Part(B(.275, .28, .105, 0, -.1, .07), pl('#3FC2F5')), Part(B(.11, .06, .07, 0, .41, .07, r=.04), mt(STEEL)), Part(at(Pr(BOLT, .05, .025), 0, -.09, .19), gl('#FFE066', .45))]
    return badge('#2F78E0', '#173F94', s)
def track_assembly():
    d = [Part(capsule((0, .02, 0), (0, .36, 0), .145), pl(AMBER)), Part(union(*[B(.025, .16, .02, .09 * i, .2, .14, r=.02) for i in (-1, 0, 1)]), pl('#B8620A')), Part(C(.12, .05, 0, -.12, 0), pl(GRAPH)), Part(union(C(.055, .2, 0, -.32, 0), B(.1, .055, .035, 0, -.52, 0, r=.025)), mt('#D6DCEA'))]
    return badge('#7D52E0', '#42288E', G(d, (.04, .06, .12), (0, 0, -38), 1.0))


# ---- Future blueprints
def blueprint(out, c):
    def grid(p, N, col):
        k = (np.minimum(np.abs((p[:, 0] / .2) % 1 - .5), np.abs((p[:, 1] / .2) % 1 - .5)) < .035)[:, None]
        return np.where(k, srgb('#3D73DA'), srgb('#1D49B0')).astype(F)
    P = [Part(B(.72, .6, .035, 0, .06, 0, r=.03), mat('#1D49B0', rough=.7, paint=grid)), Part(Cx(.15, .82, 0, -.6, .1, e=.04), pl('#2E63D0')), Part(Cx(.09, .845, 0, -.6, .1), pl(WHITE)), Part(Cx(.1, .82, 0, .7, .06, e=.04), pl('#2E63D0')),
         Part(union(*[at(rot(torus(.155, .035), 0, 0, 90), s * .55, -.6, .1) for s in (-1, 1)]), pl(c)), Part(at(union(*out), 0, .08, .06), gl(c, .62))]
    return G(P, r=(-20, 0, 0)), dict(yaw=22, pitch=16, ground=-.84)
def future_silicon(): return blueprint([loop(.27, .27, .06, .042), loop(.12, .12, .03, .035), *[capsule((x, s * .3, 0), (x, s * .42, 0), .036) for x in (-.16, 0, .16) for s in (-1, 1)], *[capsule((s * .3, x, 0), (s * .42, x, 0), .036) for x in (-.16, 0, .16) for s in (-1, 1)]], '#FFB02E')
def future_process(): return blueprint([Tz(.42, .042), inter(union(*[capsule((x, -.42, 0), (x, .42, 0), .03) for x in (-.21, 0, .21)], *[capsule((-.42, x, 0), (.42, x, 0), .03) for x in (-.21, 0, .21)]), Cz(.42, .2))], '#FF9A5C')
def future_radio(): return blueprint([S(.095, 0, -.26, 0)] + [at(arc(R, .045, 46), 0, -.26, 0) for R in (.25, .45, .65)], '#FF7A5C')
def future_display(): return blueprint([loop(.48, .34, .08, .045), capsule((-.24, -.08, 0), (-.06, .16, 0), .035), capsule((-.05, -.12, 0), (.18, .18, 0), .035)], '#3FEBD8')
def future_cells(): return blueprint([at(loop(.26, .34, .08, .045), 0, -.05, 0), at(loop(.09, .05, .03, .035), 0, .37, 0), at(prism([(x * .8, y * .8) for x, y in BOLT], .03, .01), 0, -.05, 0)], '#8CD0FF')
def future_assembly(): return blueprint([loop(.25, .45, .1, .045), at(loop(.14, .12, .03, .032), 0, .2, 0), *[S(.045, x, y, 0) for x in (-.11, 0, .11) for y in (-.1, -.22, -.33)]], '#C9A8FF')


# ---- The research desk
def desk(lamp, top='#D3B48C', body=VIOLET):
    pool = (lambda p, N, c: np.where(((((p[:, 0] + .12) / .58) ** 2 + ((p[:, 2] - .08) / .34) ** 2) < 1)[:, None], srgb('#FFD98A'), c).astype(F)) if lamp else None
    red = CORAL if lamp else '#6B6480'
    return [Part(B(.95, .05, .5, r=.045), mat(top, rough=.5, paint=pool)), Part(union(B(.26, .36, .44, .64, -.4, 0), B(.05, .36, .44, -.86, -.4, 0, r=.045), B(.6, .22, .03, -.2, -.26, -.4)), pl(body)),
         Part(union(B(.2, .13, .03, .64, -.22, .44, r=.03), B(.2, .13, .03, .64, -.55, .44, r=.03)), pl('#9C78F0' if lamp else '#8C84B4')), Part(union(S(.045, .64, -.22, .49), S(.045, .64, -.55, .49)), mt(GOLD)),
         Part(union(C(.17, .035, -.62, .08, -.2), capsule((-.62, .1, -.2), (-.78, .55, -.2), .045), capsule((-.78, .55, -.2), (-.42, .95, -.1), .045), S(.07, -.78, .55, -.2)), pl(red)),
         Part(at(rot(cone(.27, .1, .14, .03), 0, 0, 24), -.32, .88, -.04), pl(red)), Part(S(.14, -.27, .76, -.03), gl('#FFE9A0', .95) if lamp else glass('#8A93A8'))]
DK = dict(ground=-.76, pitch=20, yaw=26)
def bay_idle():
    wc = '#E9ECF8'; c = (-.8, -.07, .4); an = [0, 28, 58, 90]
    ends = [(c[0] + .62 * np.cos(np.radians(a)), c[1] - .56 * np.sin(np.radians(a)), .4) for a in an]
    mix = lambda e, t: tuple(c[i] + (e[i] - c[i]) * t for i in range(3))
    web = union(*[capsule(c, e, .017) for e in ends], *[capsule(mix(a, t), mix(b, t), .015) for t in (.4, .66, .93) for a, b in zip(ends, ends[1:])])
    sp = [Part(capsule((.08, -.05, .42), (.08, -.3, .42), .014), pl(wc)), Part(union(S(.1, .08, -.38, .42), *[capsule((.08, -.38, .42), (.08 + s * .17, -.38 + d, .44), .02) for s in (-1, 1) for d in (.09, 0, -.09)]), pl('#3B3358')),
          Part(union(S(.034, .045, -.36, .505), S(.034, .115, -.36, .505)), gl('#FFFFFF', .5)), Part(union(S(.016, .05, -.365, .535), S(.016, .12, -.365, .535)), pl(INK))]
    return desk(False, '#A79FB8', '#6A5E9C') + [Part(web, gl(wc, .3)), Part(at(torus(.09, .02), .2, .07, .1), rb('#8A7F9E'))] + sp, DK
def bay_busy():
    return desk(True) + G(flask(VIOLET, .45), (.38, .05, .02), s=.98) + [Part(union(S(.08, .3, 1.24, .02), S(.055, .48, 1.36, .02)), gl('#C9A2FF', .55)), Part(B(.17, .02, .13, -.2, .07, .22, r=.015), pl(WHITE)), Part(union(*[B(.1, .012, .012, -.2, .09, .17 + .045 * i, r=.01) for i in range(3)]), pl(BLUE))], DK
def sparkle(x, y, z, s): return Part(T(Pr(star(.2, .055, 4), .045, .02), (x, y, z), (0, 20, 0), s), gl('#FFF0A8', .85))
def bay_done():
    g = [Part(B(.34, .25, .34, 0, .25, 0), gl('#8A55F0', .22)), Part(B(.38, .07, .38, 0, .54, 0), gl('#A274FF', .22)), Part(union(B(.075, .26, .352, 0, .25, 0, r=.02), B(.352, .26, .075, 0, .25, 0, r=.02), B(.08, .08, .392, 0, .545, 0, r=.02), B(.392, .08, .08, 0, .545, 0, r=.02),
         T(torus(.12, .05), (-.13, .72, 0), (70, 0, 28)), T(torus(.12, .05), (.13, .72, 0), (70, 0, -28)), S(.075, 0, .66, 0)), gl(GOLD, .3))]
    return desk(True) + G(g, (.3, .05, .04), (0, 12, 0), 1.08) + [sparkle(.85, .95, .1, 1.05), sparkle(-.12, 1.22, .1, .8), sparkle(.72, 1.3, .0, .65)], DK


def surcharge():
    a = np.radians(17); L = .78; y0 = 1.02; lo, hi = (-L * np.cos(a), y0 - L * np.sin(a)), (L * np.cos(a), y0 + L * np.sin(a)); g = mt('#D6A040', metal=.4)
    P = [Part(union(at(cone(.4, .28, .07, .04), 0, .07, 0), C(.055, .5, 0, .55, 0), capsule((*lo, 0), (*hi, 0), .055)), mt(GOLD, metal=.5)), Part(S(.12, 0, y0, 0), pl(VIOLET))]
    for x, y in (lo, hi): P += [Part(union(*[capsule((x, y, 0), (x + .3 * np.cos(b), y - .42, .3 * np.sin(b)), .02) for b in (.4, 2.5, 4.6)], S(.06, x, y, 0), at(cone(.24, .38, .045, .03), x, y - .45, 0)), g)]
    x, y = lo[0], lo[1] - .4
    for i, c in enumerate((VIOLET, TEAL, CORAL, BLUE, LIME, AMBER)): P.append(Part(T(B(.19, .085, .19, r=.045), (x + (.03, -.03, .04, -.02, .03, -.04)[i], y + .09 + .172 * i, 0), (0, (8, -12, 20, -6, 15, -18)[i], 0)), pl(c)))
    P.append(Part(B(.15, .085, .15, hi[0], hi[1] - .31, 0, r=.045), pl(VIOLET)))
    return P, dict(ground=0, yaw=18, pitch=14)


def ledger():
    """The money table: a clipboard with a list of green and red amounts, and a coin."""
    P = [Part(B(.72, .95, .07, r=.06), pl(VIOLET)), Part(B(.6, .8, .04, 0, -.05, .07, r=.03), pl(CREAM)), Part(B(.26, .1, .08, 0, .85, .08, r=.05), mt(GOLD, metal=.45))]
    for i, (c, w) in enumerate(((LIME, .2), (LIME, .13), (RED, .17), (RED, .1))):
        y = .5 - .33 * i; P += [Part(B(.17, .06, .03, -.33, y, .11, r=.03), pl(GRAPH)), Part(B(w, .085, .04, .46 - w, y, .11, r=.04), gl(c, .15))]
    return P + [Part(Cz(.36, .07, .62, -.72, .24, e=.05), mt(GOLD, metal=.4)), Part(Tz(.25, .04, .62, -.72, .31), mt('#FFD257', metal=.3))], dict(pitch=14, yaw=22)


# ---- Facilities: little dioramas on a base, each bigger and brighter than the last
def facility_1():
    P = lawn(.98, .84) + [Part(union(B(.62, .38, .5, 0, .38, -.06, r=.04), at(prism([(-.6, 0), (0, .42), (.6, 0)], .48, .02), 0, .74, -.06)), pl('#D9A15C')),
        Part(union(T(B(.5, .05, .62), (-.38, .99, -.06), (0, 0, 35)), T(B(.5, .05, .62), (.38, .99, -.06), (0, 0, -35))), rb('#B8392E')),
        Part(B(.42, .29, .03, 0, .3, .43, r=.025), pl(WHITE)), Part(B(.35, .24, .03, 0, .25, .45, r=.02), gl('#FFB84A', .55)), Part(at(rep(B(.36, .038, .035, r=.03), (1, 4, 1), (0, .075, 0)), 0, .425, .47), pl('#7FA9C9')),
        Part(union(B(.17, .05, .02, -.12, .1, .47, r=.015), B(.02, .06, .02, -.24, .06, .47, r=.015), B(.02, .06, .02, 0, .06, .47, r=.015)), pl(WOOD)), Part(B(.05, .03, .02, .0, .17, .48, r=.015), pl(INK)),
        Part(union(Cz(.1, .03, 0, .88, .43), B(.02, .13, .14, .625, .42, -.05, r=.015)), gl(WARM, .5)), Part(B(.42, .02, .2, 0, 0, .62, r=.015), rb('#B9B3A8')), Part(union(S(.13, -.8, .08, .55), S(.1, -.67, .06, .58)), rb(LEAF))]
    return P + G(tree(.5), (.8, 0, .5), s=.8), dict(ground=-.12, pitch=22)
def brick(a, b):
    def f(p, N, c):
        u = np.where(np.abs(N[:, 0]) > np.abs(N[:, 2]), p[:, 2], p[:, 0]); r = np.floor(p[:, 1] / .1); m = ((p[:, 1] / .1) % 1 < .14) | (((u / .22 + .5 * (r % 2)) % 1) < .07)
        return np.where((m & (np.abs(N[:, 1]) < .6))[:, None], srgb(b), srgb(a)).astype(F)
    return mat(a, rough=.7, paint=f)
def facility_2():
    saw = lambda x: Pr([(x - .21, 0), (x - .21, .26), (x + .19, .02), (x + .19, 0)], .5, .03); br = brick('#A8432B', '#D69A7C')
    P = lawn(1.05, .84, '#6E9A46') + [Part(B(.82, .4, .54, 0, .4, -.1, r=.035), br), Part(union(*[at(saw(x), 0, .82, -.1) for x in (-.55, -.05, .45)]), pl('#4A5670')),
        Part(union(*[B(.018, .08, .42, x - .245, .97, -.1, r=.015) for x in (-.55, -.05, .45)]), gl('#BFE8FF', .3)), Part(B(.42, .27, .03, -.3, .42, .44, r=.025), pl(CREAM)), Part(at(rep(B(.085, .1, .03, r=.02), (4, 2, 1), (.195, .23, 0)), -.3, .42, .46), gl(WARM, .55)),
        Part(B(.17, .27, .03, .5, .28, .45, r=.025), pl(TEAL)), Part(S(.03, .6, .27, .49), mt(GOLD)), Part(B(.26, .03, .14, .5, .62, .55, r=.025), pl(AMBER)), Part(at(rep(B(.02, .13, .1, r=.015), (1, 1, 2), (0, 0, .4)), .825, .45, -.1), gl(WARM, .5)),
        Part(C(.12, .55, .58, 1.0, -.38), br), Part(C(.15, .05, .58, 1.55, -.38), pl(CREAM)), Part(union(S(.12, .66, 1.74, -.38), S(.16, .82, 1.92, -.38)), rb(WHITE))]
    return P + G(carton(.12, .1, .12), (-.84, 0, .56)) + G(tree(.46), (.88, 0, .55), s=.85), dict(ground=-.12, pitch=22)
def facility_3():
    gs = glass('#1B8FB0', glow=.25)
    P = lawn(1.05, .88, '#4FA24A') + [Part(union(B(.5, .74, .5, -.32, .74, -.12, r=.06), B(.42, .42, .42, .48, .42, -.12, r=.06)), pl('#D4D9E6')), Part(union(B(.38, .58, .03, -.32, .7, .38, r=.03), B(.3, .2, .03, .5, .5, .3, r=.03), B(.02, .5, .32, .185, .85, -.12, r=.015), B(.02, .2, .28, .905, .5, -.12, r=.015)), gs),
        Part(union(*[B(.018, .58, .02, -.32 + d, .7, .41, r=.015) for d in (-.19, 0, .19)], *[B(.38, .018, .02, -.32, y, .41, r=.015) for y in (.42, .7, .98)]), pl(WHITE)), Part(B(.12, .2, .03, .48, .2, .33, r=.02), gl(WARM, .6)),
        Part(union(B(.44, .035, .44, -.32, 1.5, -.12), B(.36, .03, .36, .48, .86, -.12)), rb(LEAF)), Part(B(.24, .035, .14, .48, .42, .42), pl(VIOLET)), Part(B(.14, .015, .28, .48, 0, .6, r=.01), rb('#CFC6B4'))]
    return P + G(tree(.62, '#3F9A3C'), (-.86, 0, .56)) + G(tree(.5, '#59B04A'), (-.45, 0, .66)) + G(tree(.55, '#3F9A3C'), (.9, 0, .5)), dict(ground=-.12, pitch=22)
def facility_4():
    def fl(p, N, c):
        u = np.where(np.abs(N[:, 0]) > np.abs(N[:, 2]), p[:, 2] + .36, p[:, 0] + 2) / .19; lit = (np.floor(u) * 7 + np.floor(p[:, 1] / .29 + .05) * 5) % 4 < 1
        return np.where(((u % 1) < .12)[:, None], srgb('#BFE4FF'), np.where(lit[:, None], srgb('#FFC24D'), srgb('#1E6FD0'))).astype(F)
    P = lawn(.98, .84, '#4FA24A') + [Part(B(.54, .9, .46, 0, 1.0, -.1), mat('#1E6FD0', rough=.12, spec=1, glow=.22, paint=fl)), Part(at(rep(B(.59, .04, .51, r=.035), (1, 7, 1), (0, .29, 0)), 0, 1.0, -.1), pl('#D4D9E6')),
        Part(B(.62, .1, .56, 0, .1, -.08), pl('#D4D9E6')), Part(B(.18, .13, .03, 0, .14, .48, r=.02), gl(WARM, .7)), Part(B(.28, .03, .14, 0, .3, .56), pl(CORAL)), Part(union(B(.26, .09, .2, -.12, 1.98, -.14), C(.03, .24, .34, 2.1, -.2)), pl('#8E9AB4')), Part(S(.06, .34, 2.38, -.2), gl(RED, .5)), Part(B(.16, .015, .16, 0, 0, .68, r=.01), rb('#CFC6B4'))]
    return P + G(tree(.5), (-.72, 0, .5)) + G(tree(.44, '#59B04A'), (.74, 0, .5)) + G(tree(.4, '#59B04A'), (-.44, 0, .66), s=.8), dict(ground=-.12, pitch=20)
def ring(R, r, h, y): return at(cut(cyl(R, h, .03), cyl(r, h + .5, .03)), 0, y, 0)
def facility_5():
    def g(p, N, c):
        a = np.arctan2(p[:, 2], p[:, 0]) / (2 * np.pi) * 40; return np.where(((a % 1) < .13)[:, None], srgb('#D9F2FF'), np.where((np.floor(a) * 5 % 7 < 2)[:, None], srgb('#FFC24D'), srgb('#1C8FC0'))).astype(F)
    P = [Part(C(1.28, .06, 0, -.06, 0, e=.05), rb('#4FA24A')), Part(ring(1.06, .62, .27, .3), mat('#1C8FC0', rough=.12, spec=1, glow=.25, paint=g)), Part(union(ring(1.12, .57, .045, .05), ring(1.12, .57, .04, .31), ring(1.14, .55, .06, .6), C(.2, .05, 0, .07, 0)), pl('#DCE1EC')), Part(ring(.96, .72, .03, .67), rb('#8A62F0')),
         Part(C(.5, .03, 0, .03, 0), rb('#6CC04E')), Part(C(.15, .05, 0, .09, 0), gl('#5AD4FF', .35)), Part(union(at(cone(.05, .02, .16, .01), 0, .26, 0), S(.07, 0, .45, 0)), gl('#BDF0FF', .5)), Part(B(.17, .19, .04, 0, .2, 1.08, r=.03), gl(WARM, .65)), Part(B(.26, .04, .12, 0, .43, 1.13), pl(AMBER))]
    for a, h, c in ((.6, .4, LEAF), (2.0, .46, '#59B04A'), (3.3, .42, LEAF), (4.7, .5, '#59B04A')): P += G(tree(h, c), (.36 * np.cos(a), .04, .36 * np.sin(a)))
    for a in (.75, 1.25, 1.95, 2.45): P += G(tree(.32, '#59B04A'), (1.18 * np.cos(a), 0, 1.18 * np.sin(a)), s=.85)
    return P, dict(ground=-.12, pitch=36)


# ---- Lab levels
def lab_level_1():
    P = [Part(union(C(.46, .07, 0, .07, 0, e=.05), capsule((-.32, .1, -.1), (-.42, .72, -.12), .06), capsule((-.42, .72, -.12), (-.14, .98, 0), .055), S(.09, -.42, .72, -.12)), pl(VIOLET))]
    P += G([Part(torus(.4, .075), pl(AMBER)), Part(C(.38, .035), glass('#4FA6E8', glow=.2)), Part(T(capsule((-.13, 0, 0), (.08, 0, .0), .035), (-.12, .035, -.12), (0, 35, 0)), gl('#FFFFFF', .8))], (.2, 1.0, .06), (52, 0, -8))
    return P + G(chipset(board=GREEN), (.1, .17, .06), s=.72), dict(ground=0, pitch=18, yaw=20)
def lab_level_2():
    w = lambda t: (-.44 + .88 * t, .22 * np.sin(t * 4 * np.pi) * (.6 + .4 * np.sin(t * 3)), 0)
    return [Part(B(.92, .56, .34, 0, .62, 0, r=.09), pl('#4F7FD0')), Part(B(.85, .49, .04, 0, .62, .33, r=.035), pl(WHITE)), Part(B(.54, .39, .04, -.24, .64, .36, r=.035), pl(INK, rough=.2)), Part(B(.49, .34, .03, -.24, .64, .385, r=.03), gl('#0B3B30', .5)),
         Part(union(*[B(.006, .33, .01, -.24 + d, .64, .412, r=.005) for d in (-.25, 0, .25)], *[B(.48, .006, .01, -.24, .64 + d, .412, r=.005) for d in (-.17, 0, .17)]), gl('#1F7A60', .5)), Part(at(curve(w, 26, .035), -.24, .64, .42), gl('#7CFF6A', .8)),
         Part(union(Cz(.12, .06, .6, .86, .39), Cz(.085, .05, .5, .56, .39), Cz(.085, .05, .72, .56, .39)), pl(GRAPH)), Part(B(.018, .06, .02, .6, .9, .455, r=.015), pl(AMBER)), Part(Cz(.05, .04, .5, .32, .39), pl(CORAL)), Part(Cz(.05, .04, .72, .32, .39), gl(LIME, .4)),
         Part(union(*[C(.08, .05, s * .7, .04, z) for s in (-1, 1) for z in (-.2, .2)]), rb(INK)), Part(at(arc(.4, .05, 80), 0, 1.12, 0), rb(GRAPH))], dict(ground=0, pitch=18, yaw=26)
def lab_level_3():
    w = pl('#DDE2EE')
    P = [Part(union(B(.52, .08, .4, -.08, .08, 0, r=.07), smooth(.1, capsule((-.42, .15, 0), (-.58, .62, 0), .12), capsule((-.58, .62, 0), (-.42, 1.14, 0), .12), capsule((-.42, 1.14, 0), (-.12, 1.2, 0), .11)), capsule((-.4, .5, 0), (-.1, .52, 0), .07)), w), Part(union(Cz(.14, .19, -.52, .5, 0), Cz(.09, .22, -.52, .5, 0)), pl(VIOLET)),
         Part(B(.36, .045, .3, .1, .55, 0), pl(GRAPH)), Part(B(.18, .02, .1, .12, .605, .04, r=.015), gl('#7FF0E2', .4)), Part(C(.1, .1, .12, .3, 0), gl('#FFE08A', .7))]
    P += G([Part(C(.15, .34, 0, .25, 0, e=.04), w), Part(C(.165, .06, 0, .15, 0), pl(VIOLET)), Part(union(C(.17, .09, 0, .64, 0, e=.05), C(.18, .07, 0, -.12, 0, e=.05)), pl(GRAPH)), Part(C(.1, .03, 0, .73, 0), glass('#7FD0FF', glow=.3)), Part(at(cone(.06, .1, .11, .02), 0, -.26, 0), mt(GOLD))], (.06, 1.06, 0), (0, 0, 22))
    return P, dict(ground=0, pitch=14, yaw=16)
def lab_level_4():
    steam = lambda x: curve(lambda t: (x + .06 * np.sin(t * 6.3), 1.38 + t * .34, 0), 8, .04)
    return [Part(B(.84, .6, .56, 0, .68, 0, r=.12), pl('#C93F2E')), Part(B(.56, .43, .04, -.2, .68, .54, r=.035), pl(GRAPH)), Part(B(.48, .35, .04, -.2, .68, .565, r=.03), gl('#FF8A1E', .6)),
         Part(union(*[B(.46, .018, .02, -.2, y, .61, r=.015) for y in (.5, .74)]), pl('#5A2A1C')), Part(union(B(.36, .035, .02, -.2, .55, .615, r=.015), B(.36, .035, .02, -.2, .79, .615, r=.015)), pl('#3FAF6A')), Part(union(*[B(.055, .045, .02, -.2 + x, y, .62, r=.015) for x in (-.2, .02, .2) for y in (.63, .87)]), pl(INK)),
         Part(capsule((-.6, 1.2, .62), (.2, 1.2, .62), .045), mt('#D6DCEA')), Part(union(Cz(.095, .06, .6, .9, .57), Cz(.095, .06, .6, .62, .57)), pl(CREAM)), Part(union(B(.016, .05, .02, .6, .94, .635, r=.012), B(.05, .016, .02, .63, .62, .635, r=.012)), pl(INK)), Part(Cz(.05, .04, .6, .38, .57), gl(LIME, .6)),
         Part(union(*[C(.09, .06, s * .62, .06, z) for s in (-1, 1) for z in (-.35, .35)]), rb(INK)), Part(union(*[steam(x) for x in (-.35, 0, .35)]), gl('#FFB46A', .55))], dict(ground=0, pitch=18, yaw=26)
def lab_level_5():
    ice = union(*[El(a, b, a, x, 1.42 + y, z) for x, y, z, a, b in ((-.55, 0, .3, .26, .09), (-.15, .02, .1, .34, .11), (.4, 0, .28, .28, .1), (.55, .01, -.2, .28, .1), (-.5, .01, -.2, .28, .09))], *[at(cone(.012, .06, h, .01), x, 1.34 - h, .56) for x, h in ((-.6, .16), (-.44, .1), (.38, .14), (.54, .08), (.66, .19))])
    arm = union(capsule((0, 0, 0), (0, .25, 0), .036), capsule((0, .13, 0), (.075, .21, 0), .026), capsule((0, .13, 0), (-.075, .21, 0), .026))
    return [Part(B(.8, .66, .54, 0, .76, 0, r=.14), pl('#4B9BD8')), Part(Tz(.42, .09, -.06, .74, .53), pl('#E2E8F4')), Part(Cz(.4, .03, -.06, .74, .54), gl('#0E3C78', .35)), Part(union(*[Cz(.04, .03, -.06 + .42 * np.cos(a), .74 + .42 * np.sin(a), .6) for a in np.arange(.4, 6.6, np.pi / 3)]), mt('#8E9AB4')),
         Part(ice, gl('#E9F6FF', .35)), Part(Cz(.09, .05, .6, 1.12, .54), pl(CREAM)), Part(B(.014, .05, .012, .6, 1.14, .6, r=.01), pl(RED)), Part(Cz(.05, .04, .6, .86, .54), gl('#7CFF6A', .6)), Part(union(*[C(.1, .06, s * .55, .06, z) for s in (-1, 1) for z in (-.3, .3)]), rb(INK)),
         Part(at(union(*[rot(arm, 0, 0, a) for a in range(0, 360, 60)]), -.06, .74, .6), gl('#DFF6FF', .8))], dict(ground=0, pitch=18, yaw=26)
def lab_level_6():
    dome = union(*[rot(inter(rot(torus(.98, .045), 90, 0, 0), B(2, 1, 2, 0, 1.0, 0)), 0, a, 0) for a in (26, 86, 146)], at(torus(.84, .035), 0, .5, 0))
    P = [Part(C(1.06, .1, 0, -.1, 0, e=.06), pl('#4A3A9A')), Part(union(at(torus(1.0, .05), 0, .0, 0), S(.09, 0, .98, 0)), gl('#4FE8FF', .6)), Part(dome, pl('#DDE4F2'))]
    return P + G(robot('#F29A14', (.36, .3, .1)), (.0, 0, 0), s=.76) + G(board(.34, .3), (.28, .03, .1)) + [Part(C(.04, .1, .275, .17, .076), gl('#7CF4FF', .9)), Part(S(.06, .275, .09, .076), gl('#FFFFFF', .95))], dict(ground=-.2, pitch=20, yaw=26)


# ---- Launch venues
def venue_none():
    P = [Part(union(B(.95, .055, .4, 0, 0, 0), B(.95, .055, .4, 0, 1.38, 0), *[B(.055, .74, .4, s * .92, .69, 0) for s in (-1, 1)]), rb('#A8683A')), Part(B(.92, .72, .04, 0, .69, -.36), rb('#6E3F24'))]
    return P + G(phone(BLUE), (-.02, .56, .02), (-4, 0, 0), .9) + [Part(B(.17, .1, .02, .52, .15, .3, r=.02), pl(CREAM)), Part(union(B(.1, .016, .015, .5, .18, .325, r=.01), B(.07, .016, .015, .47, .12, .325, r=.01)), pl('#8C7A5A'))], dict(ground=-.055, pitch=14, yaw=22)
def stool(c): return [Part(C(.13, .035, 0, .27, 0), pl(c)), Part(union(*[capsule((.08 * np.cos(a), .25, .08 * np.sin(a)), (.11 * np.cos(a), .02, .11 * np.sin(a)), .022) for a in (.5, 2.1, 3.7, 5.2)]), mt(STEEL))]
def venue_garage():
    lit = lambda p, N, c: np.where(((p[:, 0] ** 2 / .3 + (p[:, 1] - .5) ** 2 / .26) < 1)[:, None], np.minimum(c * F(1.9) + srgb('#6B5520'), 1), c).astype(F)
    fl = lambda p, N, c: np.where(((p[:, 0] ** 2 / .3 + (p[:, 2] - .1) ** 2 / .07) < 1)[:, None], srgb('#FFD27A'), c).astype(F)
    P = [Part(B(1.05, .06, .95, 0, -.06, .25), mat('#6A5A7C', rough=.75, paint=fl)), Part(union(B(1.0, .1, .1, 0, 1.36, -.4), *[B(.12, .66, .1, s * .9, .66, -.4) for s in (-1, 1)]), pl('#C0743A')), Part(at(rep(B(.79, .095, .05, r=.045), (1, 6, 1), (0, .205, 0)), 0, .63, -.4), mat('#4F78A0', rough=.45, paint=lit)),
         Part(capsule((-.95, 1.42, -.3), (-.6, 1.5, .1), .045), pl(GRAPH)), Part(B(.17, .13, .13, 0, .13, .02, r=.03), rb(CARD))]
    P += G([Part(cone(.17, .1, .15, .04), pl(GRAPH)), Part(C(.13, .04, 0, -.14, 0), gl('#FFF0B0', .95))], (-.5, 1.42, .18), (36, 0, 28)) + G(phone(CORAL), (0, .53, .02), s=.5)
    for x, z, c in ((-.62, .62, TEAL), (0, .62, AMBER), (.62, .62, PINK), (-.33, .96, VIOLET), (.33, .96, LIME)): P += G(stool(c), (x, 0, z), s=1.05)
    return P, dict(ground=-.12, pitch=26, yaw=20)
def venue_booth():
    P = [Part(B(1.0, .06, .7, 0, -.06, 0), pl('#3E4F9A')), Part(B(.9, .62, .05, 0, .62, -.55), pl('#2FA9C9')), Part(union(*[C(.045, .84, s * .88, .84, z) for s in (-1, 1) for z in (-.5, .5)]), pl(WHITE)), Part(B(.62, .26, .2, 0, .26, .3), pl(CORAL)), Part(B(.68, .04, .25, 0, .55, .3), pl(CREAM)), Part(at(Pr(star(.15, .07), .03, .015), 0, .27, .51), gl(GOLD, .35))]
    st = lambda p, N, c: np.where((np.floor((p[:, 0] + 2) / .22) % 2 < 1)[:, None], srgb(CORAL), srgb('#E6E2DA')).astype(F)
    P += G([Part(B(.99, .045, .42, r=.04), mat(CORAL, rough=.6, paint=st))], (0, 1.84, -.05), (16, 0, 0))
    for i, c in enumerate((AMBER, LIME, PINK, TEAL, VIOLET, AMBER, LIME)): t = (i - 3) / 3.3; P.append(Part(at(Pr([(-.075, .06), (.075, .06), (0, -.13)], .03, .02), t * .85, 1.52 + .1 * t * t, .56), pl(c)))
    P.append(Part(curve(lambda t: (-.88 + 1.76 * t, 1.58 + .1 * (2 * t - 1) ** 2, .54), 10, .022), pl(WHITE)))
    return P + G(phone(AMBER), (-.36, .83, .3), s=.46) + G(phone(TEAL), (.38, .83, .3), s=.46) + G(person(0, VIOLET, 0, 2), (0, .3, -.12), s=.9), dict(ground=-.12, pitch=14, yaw=22)
def seats(n, z, c, y=0, sp=.27): return Part(at(rep(union(B(.1, .15, .035, 0, .17, .07, r=.03), B(.1, .035, .09, 0, .08, -.02, r=.03)), (n, 1, 1), (sp, 0, 0)), 0, y, z), pl(c))
def venue_hall():
    P = [Part(B(1.1, .06, 1.0, 0, -.06, .2), pl('#4A2E7E')), Part(B(1.0, .13, .4, 0, .13, -.4), pl('#C98A3C')), Part(B(1.05, .72, .05, 0, .82, -.78), pl('#34205E')), Part(B(.6, .43, .05, 0, .88, -.68), pl(INK)), Part(B(.55, .38, .04, 0, .88, -.65, r=.03), gl('#3FB8FF', .5)),
         Part(union(*[at(rep(capsule((0, -.55, 0), (0, .55, 0), .075), (3, 1, 1), (.125, 0, 0)), s * .87, .85, -.62) for s in (-1, 1)], B(1.08, .09, .16, 0, 1.5, -.64)), rb('#C22F4E'))]
    return P + G(phone(AMBER, '#FFF3C4', .7), (0, .87, -.6), s=.52) + G(person(2, WHITE, 0, 2), (.52, .26, -.32), s=.55) + [seats(7, z, CORAL) for z in (.22, .56, .9)], dict(ground=-.12, pitch=24, yaw=18)
def venue_arena():
    pal = np.stack([srgb(x) for x in ('#E8A03C', '#7D52E0', '#E84F86', '#2FA0E0', '#D9825A', '#3FB59A', '#F0C9A0')])
    def crowd(R, y, n):
        """n round heads on a circle."""
        w = 2 * np.pi / n; sec = lambda p: np.rint(np.arctan2(p[:, 2], p[:, 0]) / w)
        def f(p): a = np.arctan2(p[:, 2], p[:, 0]); a = a - np.rint(a / w) * w; r = np.hypot(p[:, 0], p[:, 2]); return length(np.stack([r * np.cos(a) - R, p[:, 1] - y, r * np.sin(a)], -1)) - .062
        return Part(f, mat('#ffffff', rough=.6, paint=lambda p, N, c: pal[(np.abs(np.sin(sec(p) * 12.9898 + n) * 43758.5) % 7).astype(int)].astype(F)))
    P = [Part(C(1.3, .08, 0, -.08, 0, e=.05), pl('#2B1F5E')), Part(union(ring(1.27, 1.08, .3, .3), ring(1.1, .91, .19, .19), ring(.93, .74, .08, .08)), pl('#5A3FC0')), crowd(.83, .21, 38), crowd(1.0, .43, 46), crowd(1.17, .65, 54), Part(union(at(torus(1.28, .045), 0, .58, 0), at(torus(1.28, .035), 0, .12, 0)), gl('#4FE8FF', .7)),
         Part(C(.68, .02, 0, .01, 0), pl('#1D1545')), Part(C(.42, .08, 0, .08, 0), gl('#FFC23E', .35)), Part(at(torus(.42, .03), 0, .16, 0), gl('#FFF3C4', .8))]
    P += G(phone(CORAL, '#E8FFFF', .75), (0, .74, 0), s=.98)
    for a, c, d in ((222, '#FFB3DC', 26), (170, '#B5F2FF', -26), (262, '#FFE9A0', -16), (130, '#CDBBFF', 16)):
        x, z = 1.2 * np.sin(np.radians(a)), 1.2 * np.cos(np.radians(a)); P += [Part(T(at(cone(.05, .16, .62, .02), 0, .66, 0), (x, .66, z), (0, 16, -d)), gl(c, .8)), Part(S(.11, x, .66, z), pl(GRAPH))]
    return P, dict(ground=-.16, pitch=30, yaw=16)


# ---- Advertising
def market_none():
    pk = rb('#F08AA6')
    P = [Part(union(smooth(.1, El(.36, .32, .44, 0, .3, -.12), El(.27, .25, .28, 0, .5, .26)), *[Cz(.19, .035, s * .22, .8, .16) for s in (-1, 1)]), rb('#8E93A8')), Part(union(*[Cz(.125, .02, s * .22, .8, .2) for s in (-1, 1)]), pk),
        Part(S(.06, 0, .47, .55), pl('#F0708F')), Part(union(*[El(.045, .06, .03, s * .12, .57, .495) for s in (-1, 1)]), mat('#1D1A22', rough=.1)), Part(union(*[El(.1, .06, .16, s * .2, .05, .22) for s in (-1, 1)], *[El(.08, .07, .08, s * .12, .3, .3) for s in (-1, 1)]), pk),
        Part(curve(lambda t: (-.1 - .62 * t, .1 + .34 * t * t * t, -.5 + .25 * np.sin(t * 3.4)), 14, .045), pk), Part(union(*[capsule((s * .1, .45 + d, .5), (s * .36, .45 + 2.4 * d, .46), .012) for s in (-1, 1) for d in (-.02, .03)], at(rot(arc(.05, .013, 60), 180, 0, 0), 0, .42, .53)), pl(INK))]
    return G(P, (-.3, 0, .1), (0, 12, 0)) + G(phone(BLUE), (.5, .62, -.12), (-6, -8, 0), 1.08), dict(ground=0, pitch=14, yaw=20)
def market_flyers():
    P = []
    for i, c in enumerate((VIOLET, TEAL, AMBER, PINK, BLUE)):
        fl = [Part(B(.36, .54, .03, r=.028), rb(c)), Part(union(B(.12, .2, .025, .0, .2, .045, r=.02), B(.24, .035, .02, 0, -.18, .04, r=.015), B(.16, .035, .02, -.08, -.32, .04, r=.015)), pl(WHITE)), Part(B(.08, .06, .02, 0, .28, .07, r=.015), pl(c))]
        P += G(G(fl, (0, .78, 0)), (0, 0, i * .085), (0, 0, 36 - 18 * i))
    return P, dict(yaw=16, pitch=10)
def market_posters():
    def ps(p, N, c):
        a = np.degrees(np.arctan2(p[:, 0], p[:, 2])) - 14; y = p[:, 1]; out = np.repeat(c[None], len(p), 0); b = np.abs(y - .78) < .5
        out = np.where((b & (np.abs(a) < 52))[:, None], srgb('#F29A14') + (srgb('#E84F86') - srgb('#F29A14')) * np.clip((1.28 - y), 0, 1)[:, None], out)
        out = np.where((b & (np.abs(a - 108) < 46))[:, None], srgb(TEAL), out); return np.where((b & (np.abs(a + 108) < 46))[:, None], srgb(BLUE), out).astype(F)
    P = [Part(union(C(.62, .1, 0, .1, 0, e=.05), C(.62, .06, 0, 1.44, 0, e=.05), at(inter(ellipsoid(.52, .36, .52), B(1, 1, 1, 0, 1, 0)), 0, 1.48, 0), S(.09, 0, 1.9, 0)), pl('#2F6B57')), Part(C(.52, .62, 0, .8, 0), mat(CREAM, rough=.65, paint=ps)), Part(at(torus(.55, .035), 0, 1.36, 0), mt(GOLD))]
    return P + G(G(phone(BLUE), (0, .8, .52), (0, 0, 8), .62), r=(0, 14, 0)) + [Part(union(S(.05, -.2, 1.12, .5), S(.04, .42, .5, .34)), gl('#FFF3C4', .6))], dict(ground=0, pitch=16, yaw=20)
def cottage(wall, roof): return [Part(B(.24, .17, .2, 0, .17, 0, r=.03), pl(wall)), Part(at(Pr([(-.27, 0), (0, .2), (.27, 0)], .24, .03), 0, .35, 0), pl(roof)), Part(union(B(.05, .06, .015, -.1, .18, .2, r=.012), B(.05, .06, .015, .1, .18, .2, r=.012)), gl(WARM, .6))]
def market_billboards():
    sky = lambda p, N, c: (srgb('#7A3FE0') + (srgb('#FF7A3C') - srgb('#7A3FE0')) * np.clip((1.62 - p[:, 1]) / .9, 0, 1)[:, None]).astype(F)
    P = lawn(1.12, .62) + [Part(union(*[C(.06, .55, s * .55, .5, -.18) for s in (-1, 1)]), mt('#8E9AB4', metal=.4)), Part(B(1.06, .58, .06, 0, 1.24, -.14), pl('#DDE2EE')), Part(B(.98, .5, .04, 0, 1.24, -.09, r=.03), mat('#7A3FE0', rough=.5, glow=.25, paint=sky)),
        Part(union(*[B(w, .045, .02, .42, y, -.04, r=.018) for w, y in ((.34, 1.42), (.26, 1.26))]), pl(WHITE)), Part(at(Pr(star(.17, .08), .03, .015), .42, .99, -.04), gl('#FFE066', .6)), Part(union(*[capsule((x, 1.8, -.12), (x, 1.95, .12), .03) for x in (-.6, 0, .6)]), pl(GRAPH)), Part(union(*[S(.075, x, 1.93, .16) for x in (-.6, 0, .6)]), gl('#FFF0B0', .9))]
    P += G(phone(TEAL, '#E8FFFF', .7), (-.42, 1.18, 0), (0, 0, 10), .72)
    return P + G(cottage(CREAM, RED), (-.74, 0, .28), s=.95) + G(cottage('#CFE0F0', BLUE), (-.16, 0, .3), s=.88) + G(cottage('#F0D0A0', '#8A4AC0'), (.4, 0, .28), s=.95) + G(tree(.42), (.86, 0, .32)), dict(ground=-.12, pitch=14, yaw=20)


# ---- Asking people
def focus_free():
    P = [Part(union(B(.98, .2, .42, 0, .3, 0, r=.12), B(.98, .42, .15, 0, .62, -.34, r=.13), *[B(.15, .32, .44, s * .95, .42, 0, r=.13) for s in (-1, 1)]), rb('#D8486A')), Part(union(*[B(.39, .1, .36, s * .4, .5, .06, r=.09) for s in (-1, 1)]), rb('#F0708F')), Part(union(*[C(.05, .06, s * .85, .05, z) for s in (-1, 1) for z in (-.3, .3)]), rb(WOOD))]
    legs = lambda x, c, sh: [Part(union(*[capsule((x + s * .11, .62, .12), (x + s * .11, .6, .48), .09) for s in (-1, 1)], *[capsule((x + s * .11, .6, .48), (x + s * .11, .22, .52), .08) for s in (-1, 1)]), rb(c)), Part(union(*[El(.09, .07, .14, x + s * .11, .12, .57) for s in (-1, 1)]), pl(sh))]
    P += G(person(0, TEAL, 0, 0), (-.36, .48, .04), (0, 22, -5), 1.12) + G(person(1, AMBER, 1, 0), (.38, .48, .04), (0, -16, 5), 1.12) + legs(-.38, '#33417A', WHITE) + legs(.4, '#5A3A6A', CORAL)
    return P + G(phone(VIOLET, '#E8FFFF', .8), (0, .92, .42), (-18, 0, 0), .42), dict(ground=0, pitch=12, yaw=16)
def focus_panel():
    P = [Part(C(.8, .05, 0, .42, 0, e=.045), rb('#C98A4A')), Part(union(C(.1, .2, 0, .2, 0), C(.4, .04, 0, .03, 0)), rb(WOOD))]
    for i, (a, c, st) in enumerate(((180, TEAL, 0), (128, PINK, 2), (232, AMBER, 3), (68, BLUE, 1), (292, LIME, 0))): x, z = .98 * np.sin(np.radians(a)), .98 * np.cos(np.radians(a)); P += G(person(i, c, st, 0), (x, 0, z), (0, a + 180, 0))
    P += G(phone(VIOLET, '#E8FFFF', .7), (.0, .52, .06), (-80, 0, 0), .5) + [Part(union(*[B(.12, .012, .09, x, .485, z, r=.01) for x, z in ((-.45, .3), (.42, .35), (-.42, -.3), (.42, -.3))]), pl(WHITE)), Part(union(C(.06, .06, -.15, .53, -.35), C(.06, .06, .2, .53, .5)), pl(CORAL))]
    return P, dict(ground=0, pitch=30, yaw=10)
def focus_study():
    P = [Part(B(.72, .88, .05, 0, .98, -.2), rb('#A8683A')), Part(B(.62, .74, .03, 0, .94, -.13, r=.025), pl('#E4E2DA')), Part(union(B(.24, .08, .06, 0, 1.78, -.13), Tz(.09, .035, 0, 1.9, -.13)), mt('#8E9AB4'))]
    for x, h, c in ((-.4, .16, CORAL), (-.14, .27, AMBER), (.12, .38, TEAL), (.38, .5, VIOLET)): P.append(Part(B(.09, h, .06, x, .56 + h, -.08), pl(c)))
    for i, (c, st) in enumerate(((TEAL, 0), (PINK, 1), (AMBER, 3), (BLUE, 2))): P += G(person(i, c, st, 0), (-.72 + .48 * i, 0, .32), s=.62)
    return P, dict(ground=0, pitch=10, yaw=16)
def focus_trial():
    P = []; cs = (TEAL, PINK, AMBER, BLUE, LIME, VIOLET, CORAL, TEAL, AMBER); k = 0
    for z, n in ((-.62, 4), (0, 3), (.62, 2)):
        for j in range(n): P += G(person(k * 2 + (k // 3), cs[k], (0, 1, 2, 3)[(k * 3 + 1) % 4], 1) + G(phone('#33304A', '#8CF5FF', .85, ant=False), (0, .36, .33), (-20, 0, 0), .24), ((j - (n - 1) / 2) * .68, 0, z), s=.95); k += 1
    return P, dict(ground=0, pitch=28, yaw=12)


# ---- Loans
def sprout(): return [Part(curve(lambda t: (.05 * np.sin(t * 3), t * .42, 0), 6, .04), pl('#5FA82E')), Part(union(T(ellipsoid(.2, .055, .11), (.18, .46, 0), (0, 0, 24)), T(ellipsoid(.17, .055, .1), (-.14, .5, 0), (0, 0, -30))), pl('#7CC82E'))]
def loan_small():
    P = G(bag(1.15), (-.2, 0, 0)) + [Part(at(cone(.26, .3, .16, .05), .62, .17, .22), rb(CORAL)), Part(at(torus(.3, .05), .62, .32, .22), rb('#F0705A')), Part(at(ellipsoid(.27, .08, .27), .62, .33, .22), rb('#5A3420'))]
    return P + G(sprout(), (.62, .36, .22), s=1.25), dict(ground=0, pitch=16, yaw=22)
def loan_medium():
    P = [Part(B(.95, .05, .5, 0, .3, 0), pl(BLUE)), Part(union(*[Cz(.14, .06, s * .66, .14, z, e=.04) for s in (-1, 1) for z in (-.38, .38)]), rb(INK)), Part(union(*[Cz(.06, .075, s * .66, .14, z) for s in (-1, 1) for z in (-.38, .38)]), mt(STEEL)),
         Part(union(capsule((-.88, .3, -.38), (-1.05, 1.25, -.38), .05), capsule((-.88, .3, .38), (-1.05, 1.25, .38), .05), capsule((-1.05, 1.25, -.38), (-1.05, 1.25, .38), .05)), mt('#C9D2E4'))]
    return P + G(bag(.92), (-.42, .35, .02)) + G(bag(.92), (.4, .35, .06)) + G(bag(.86), (-.01, .98, -.02)), dict(ground=0, pitch=16, yaw=24)
def loan_large():
    P = [Part(cut(B(.86, .86, .5, 0, .9, 0, r=.1), Cz(.62, .5, 0, .9, .25, e=.02)), mt('#7F8CB0', metal=.35, rough=.4)), Part(Tz(.64, .08, 0, .9, .5), mt(GOLD, metal=.45)), Part(Cz(.62, .03, 0, .9, -.18), pl('#3A2A5E')), Part(union(*[C(.12, .06, s * .6, .02, z) for s in (-1, 1) for z in (-.3, .3)]), rb(INK))]
    P += G(bag(.55), (-.26, .4, .24)) + G(bag(.55), (.24, .4, .26)) + G(bag(.5), (0, .8, .2)) + [Part(B(.36, .06, .2, 0, .36, .2), mt(GOLD))]
    P += G([Part(Cz(.62, .11, .62, 0, 0, e=.06), mt('#A9B4D0', metal=.35, rough=.35)), Part(Tz(.5, .05, .62, 0, .11), mt(GOLD, metal=.45)), Part(union(*[capsule((.62, 0, .2), (.62 + .27 * np.cos(a), .27 * np.sin(a), .2), .045) for a in np.arange(.5, 6.5, np.pi / 3)], Tz(.24, .045, .62, 0, .2), Cz(.09, .1, .62, 0, .16)), pl(CORAL))], (.74, .9, .52), (0, -38, 0))
    P += [Part(union(*[C(.13, .035, x, .035 + d, z, e=.02) for x, z in ((-.62, .74), (-.35, .86)) for d in (0, .08, .16)]), mt(GOLD, metal=.5, glow=.1))]
    return P, dict(ground=-.02, pitch=16, yaw=10)
def handshake(a='#E8A987', b='#8D5A3C', sa='#33417A', sb='#C23A5E'):
    """Two arms meeting at the origin, from -X and from +X."""
    L = smooth(.07, El(.2, .17, .12, -.1, 0, 0), capsule((-.35, -.02, 0), (-.15, 0, 0), .12), capsule((-.08, .1, .05), (.12, .2, .06), .06))
    R = smooth(.07, El(.19, .16, .13, .13, -.01, 0), capsule((.36, -.02, 0), (.15, 0, 0), .12))
    fr = union(*[capsule((.1, .07 - .085 * i, .11), (-.12, .055 - .085 * i, .13), .05) for i in range(4)]); th = capsule((.0, .15, .1), (.17, .11, .12), .055)
    return [Part(union(L, th), mat(a, rough=.55)), Part(union(R, fr), mat(b, rough=.55)), Part(union(Cx(.155, .07, -.44, -.02, 0, e=.04), Cx(.155, .07, .45, -.02, 0, e=.04)), pl(WHITE)), Part(capsule((-.95, -.1, 0), (-.55, -.02, 0), .18), rb(sa)), Part(capsule((.96, -.1, 0), (.56, -.02, 0), .18), rb(sb))]
def loan_investor():
    lay = lambda y, h, m: Part(at(rot(Pr([(0, .56), (-.4, -.4), (.4, -.4)], h, .05), 90, 0, 0), 0, y, 0), m)
    cake = [lay(.14, .13, rb('#C9853C')), lay(.3, .06, rb('#F7E9D0')), lay(.45, .13, rb('#C9853C')), lay(.61, .07, rb('#F0709A')), Part(S(.1, 0, .77, -.16), pl(RED)), Part(union(*[S(.07, x, .69, -.38) for x in (-.3, -.1, .1, .3)]), rb('#F7E9D0')), Part(C(.72, .035, 0, -.03, .0), pl('#C9D6EE'))]
    return G(cake, (0, 0, .1), (0, 48, 0), .95) + G(handshake(), (0, 1.22, .1), s=1.05), dict(ground=-.06, pitch=14, yaw=8)


def overdraft():
    base = C(1.05, .2, 0, -.1, 0, e=.06)
    wv = lambda p: base(p) - .025 * np.sin(np.hypot(p[:, 0] - .05, p[:, 2] - .1) * 15) * np.clip((.98 - np.hypot(p[:, 0], p[:, 2])) / .2, 0, 1) * np.clip(p[:, 1] / .1 + .5, 0, 1)
    foam = lambda p, N, c: np.where(((np.abs(np.sqrt((p[:, 0] / .72) ** 2 + ((p[:, 2] - .02) / .62) ** 2) - 1) < .05) & (p[:, 1] > .02))[:, None], srgb('#CFF2FF'), c).astype(F)
    c = '#F07A9A'; sn = lambda f: T(f, (0, .3, .58), (-24, 0, 0))
    pig = [Part(union(smooth(.12, El(.56, .4, .46, 0, .14, -.12), El(.4, .38, .3, 0, .3, .26))), pl(c, rough=.3)), Part(sn(Cz(.17, .1, e=.06)), pl('#F79AB4')), Part(sn(union(Cz(.036, .03, -.065, 0, .1), Cz(.036, .03, .065, 0, .1))), pl('#8C2F4C')),
        Part(union(*[T(Pr([(-.09, 0), (.09, 0), (.03 * s, .2)], .05, .04), (s * .27, .6, .2), (14, 0, -20 * s)) for s in (-1, 1)]), pl('#E25F86')), Part(union(*[El(.065, .08, .04, s * .175, .46, .47) for s in (-1, 1)]), mat('#FFFFFF', rough=.1)), Part(union(*[El(.036, .046, .03, s * .165, .485, .5) for s in (-1, 1)]), mat('#1D1A22', rough=.1)),
        Part(union(*[T(capsule((-.07, 0, 0), (.07, 0, 0), .022), (s * .19, .6, .44), (0, 0, -22 * s)) for s in (-1, 1)]), pl('#A83A5C')), Part(B(.15, .02, .045, 0, .53, -.28, r=.018), pl(INK))]
    P = [Part(wv, mat('#1E7FD8', rough=.12, spec=1, paint=foam))] + G(pig, (0, -.12, 0), s=1.16) + G(coin(.17, .04), (.72, .14, .42), (-60, 0, 0)) + [Part(union(S(.075, .3, .19, .86), S(.05, .45, .2, .8), S(.05, .33, .32, .87)), glass('#A8E4FF', glow=.3))]
    return P, dict(ground=-.3, pitch=24, yaw=18)


# ---- Expo stands
def expo_none():
    fold = lambda s: at(rep(capsule((0, -.6, 0), (0, .6, 0), .105), (5, 1, 1), (.18, 0, 0)), s * .46, .68, 0)
    P = [Part(B(1.1, .08, .42, 0, -.08, .05), rb('#A8683A')), Part(union(fold(-1), fold(1)), rb('#B02545')), Part(union(*[B(.09, .8, .14, s * 1.0, .78, 0) for s in (-1, 1)], B(1.1, .11, .18, 0, 1.6, 0)), pl(GOLD, metal=.3, rough=.4)),
         Part(union(*[at(inter(sphere(.21), B(1, 1, .5, 0, -1, 0)), -.72 + .36 * i, 1.47, .14) for i in range(5)]), rb('#D83A5C')), Part(union(*[S(.045, -.72 + .36 * i, 1.24, .16) for i in range(5)], S(.1, 0, 1.68, .16)), mt(GOLD))]
    return P, dict(ground=-.16, pitch=14, yaw=18)
def expo_small():
    P = [Part(B(.95, .06, .62, 0, -.06, 0), pl('#5A4A9A')), Part(B(.86, .68, .05, 0, .68, -.5), pl(TEAL)), Part(B(.3, .16, .02, -.4, .98, -.44, r=.018), pl(WHITE)), Part(union(B(.2, .025, .015, -.42, 1.03, -.415, r=.012), B(.13, .025, .015, -.49, .93, -.415, r=.012)), pl(CORAL)),
         Part(B(.52, .05, .3, -.02, .5, .08), rb('#C98A4A')), Part(union(*[C(.04, .24, x, .24, z) for x in (-.44, .4) for z in (-.12, .28)]), rb(WOOD)), Part(union(C(.17, .03, .7, .03, -.05), C(.035, .6, .7, .6, -.05), capsule((.7, 1.2, -.05), (.42, 1.34, .05), .035)), pl(GRAPH)), Part(at(rot(cone(.24, .09, .13, .03), 0, 0, -18), .36, 1.27, .06), pl(AMBER)), Part(S(.12, .33, 1.16, .06), gl('#FFF0B0', .95))]
    return P + G(phone(CORAL), (.0, .83, .08), s=.48), dict(ground=-.12, pitch=18, yaw=24)
def expo_large():
    P = [Part(B(1.15, .07, .82, 0, -.07, 0), pl('#4A2E8E')), Part(B(.62, .5, .5, -.44, .5, -.2), pl('#DDE2EE')), Part(B(.68, .05, .6, -.44, 1.02, -.15), pl(AMBER)), Part(union(*[B(.045, .32, .045, -.44 + x, 1.36, -.15 + z, r=.03) for x in (-.6, .6) for z in (-.5, .5)]), pl(WHITE)), Part(B(.7, .06, .62, -.44, 1.72, -.15), pl(CORAL)),
         Part(B(.46, .32, .03, -.44, .5, .31, r=.025), gl('#4FC8FF', .4)), Part(union(capsule((-1.04, 1.24, .4), (.16, 1.24, .4), .03), capsule((.16, 1.24, .4), (.16, 1.24, -.6), .03)), mt('#C9D2E4')), Part(C(.36, .1, .66, .1, .2, e=.05), pl(GOLD, metal=.3)), Part(at(torus(.36, .03), .66, .2, .2), gl('#FFF3C4', .7)),
         Part(union(*[S(.05, -.98 + .27 * i, 1.72, .48) for i in range(5)]), gl('#FFF0A0', .9))]
    P += G(phone(PINK, '#E8FFFF', .75), (.66, 1.04, .2), s=1.42) + G(person(1, TEAL, 1, 2), (-.62, 1.05, .1), s=.44) + G(person(3, VIOLET, 2, 0), (-.22, 1.05, .1), s=.44) + G(person(0, AMBER, 0, 0), (-.2, 0, .6), s=.48) + G(person(4, BLUE, 3, 2), (-.78, 0, .6), s=.48)
    return P, dict(ground=-.14, pitch=18, yaw=20)


# ---- Batches
def batch_small(): return carton(.62, .5, .56), dict(ground=0, pitch=24, fill=.74)
def pallet(w=.9, d=.62): return [Part(union(at(rep(B(.09, .03, d, r=.02), (5, 1, 1), (w * .45, 0, 0)), 0, .2, 0), *[B(w, .06, .07, 0, .11, z) for z in (-d * .8, 0, d * .8)], *[B(.09, .03, d, x, .03, 0, r=.02) for x in (-w * .88, 0, w * .88)]), rb('#C28A4E'))]
def batch_medium():
    P = pallet(.95, .62)
    for i, x in enumerate((-.6, 0, .6)): P += G(carton(.28, .25, .44), (x, .24, 0)) + G(carton(.28, .25, .44), (x * .98, .75, 0), (0, (3, -4, 5)[i], 0))
    return P, dict(ground=0, pitch=22)
def batch_large():
    wx = [(x, z) for x in (-.75, -.25, 1.05) for z in (-.35, .35)]
    P = [Part(union(B(.42, .42, .42, 1.02, .72, 0, r=.12), B(.24, .2, .41, 1.4, .48, 0, r=.1), B(.84, .06, .46, -.32, 1.5, 0)), pl(CORAL)), Part(union(B(.24, .16, .012, 1.05, .88, .418, r=.01), B(.02, .16, .33, 1.43, .88, 0, r=.015)), glass('#8FDCFF', glow=.3)), Part(B(1.3, .07, .4, .1, .3, 0), pl(GRAPH)),
         Part(union(B(.82, .045, .44, -.32, .4, 0), B(.05, .52, .44, .54, .9, 0), B(.82, .045, .44, -.32, 1.46, 0), B(.82, .52, .035, -.32, .9, -.42)), pl(WHITE)), Part(union(*[Cz(.21, .09, x, .2, z, e=.06) for x, z in wx]), rb(INK)), Part(union(*[Cz(.09, .1, x, .2, z) for x, z in wx]), mt('#D6DCEA')),
         Part(union(S(.07, 1.62, .52, .24), S(.07, 1.62, .52, -.24)), gl('#FFF0A0', .8)), Part(B(.05, .06, .42, 1.62, .33, 0), mt(STEEL))]
    for x in (-.86, -.32, .22):
        for y in (.445, .915): P += G(carton(.245, .22, .36), (x, y, .04))
    return P, dict(ground=0, pitch=18, yaw=22)


SCENES = {n: globals()[n] for n in ('process_t1 process_t2 process_t3 process_t4 assembly_t1 assembly_t2 assembly_t3 assembly_t4 assembly_t5 track_silicon track_process track_radio track_display track_cells track_assembly '
    'future_silicon future_process future_radio future_display future_cells future_assembly bay_idle bay_busy bay_done surcharge ledger facility_1 facility_2 facility_3 facility_4 facility_5 '
    'lab_level_1 lab_level_2 lab_level_3 lab_level_4 lab_level_5 lab_level_6 venue_none venue_garage venue_booth venue_hall venue_arena market_none market_flyers market_posters market_billboards '
    'focus_free focus_panel focus_study focus_trial loan_small loan_medium loan_large loan_investor overdraft expo_none expo_small expo_large batch_small batch_medium batch_large').split()}


# ---- rendering
def edge(im, m=.06):
    """Fade the shadow (pure black pixels) towards the frame."""
    a = np.asarray(im).astype(np.float32).copy(); h, w = a.shape[:2]; y, x = np.mgrid[0:h, 0:w]
    d = np.minimum(np.minimum(x, w - 1 - x) / (w * m), np.minimum(y, h - 1 - y) / (h * m)).clip(0, 1); d = d * d * (3 - 2 * d)
    a[..., 3] = np.where(a[..., :3].max(-1) < 8, a[..., 3] * d, a[..., 3]); return Image.fromarray(a.astype(np.uint8), 'RGBA')
def frame(parts, yaw, pitch, fill=.88, probe=112, wide=2.5):
    """Camera centre and zoom that put the object in the middle with 6% clear on all sides (the camera is orthographic)."""
    a = shade(parts, probe, probe, yaw=yaw, pitch=pitch, zoom=wide)[..., 3] > 0; ys, xs = np.nonzero(a); px = 2 * wide / probe
    l, r, t, b = xs.min() * px - wide, (xs.max() + 1) * px - wide, wide - ys.min() * px, wide - (ys.max() + 1) * px; c, d = np.radians(yaw), np.radians(pitch)
    fw = -V(np.sin(c) * np.cos(d), np.sin(d), np.cos(c) * np.cos(d)); right = np.cross(fw, V(0, 1, 0)); right /= np.linalg.norm(right); up = np.cross(right, fw)
    return tuple((l + r) / 2 * right + (t + b) / 2 * up), max(r - l, t - b) / 2 / fill
def picture(name, size=256, ss=2):
    P, k = SCENES[name](); k = {**dict(yaw=32, pitch=30), **k}; P = tidy(P); c, z = frame(P, k['yaw'], k['pitch'], k.pop('fill', .88)); im = render(P, size=size, ss=ss, center=c, zoom=z, **k)
    return edge(im) if k.get('ground') is not None else im
def _job(a):
    n, size, ss, out = a; t = time.time(); im = picture(n, size, ss); p = Path(out) / f'{n}.png'; im.save(p, optimize=True); return n, time.time() - t, p.stat().st_size


CARD_BG = dict(venue='#7A3F2A', market='#7A3F2A', focus='#7A3F2A', facility='#2F5F3C', lab='#2F5F3C', loan='#5E4A1C', overdraft='#5E4A1C', expo='#74305C', batch='#7A3F2A')
def sheet(names, src, path, big=256, cols=6):
    """Contact sheet: each picture at 100%, 64, 44 and 28 px on the colour of its screen's card, and at 44 and 28 px on near black."""
    big_h = big + 72; rows = -(-len(names) // cols); out = Image.new('RGB', (cols * (big + 8), rows * (big_h + 8)), (18, 16, 36))
    for i, n in enumerate(names):
        im = Image.open(Path(src) / f'{n}.png'); t = Image.new('RGB', (big, big_h), CARD_BG.get(n.split('_')[0], '#46308C')); b = im.resize((big, big), Image.LANCZOS); t.paste(b, (0, 0), b)
        t.paste((20, 18, 43), (150, big, big, big_h))
        for s, x in ((64, 4), (44, 72), (28, 120), (44, 156), (28, 210)): q = im.resize((s, s), Image.LANCZOS); t.paste(q, (x, big + 36 - s // 2), q)
        out.paste(t, ((i % cols) * (big + 8) + 4, (i // cols) * (big_h + 8) + 4))
    out.save(path)


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('names', nargs='*'); ap.add_argument('--out', default=str(OUT)); ap.add_argument('--size', type=int, default=256); ap.add_argument('--ss', type=int, default=2)
    ap.add_argument('--jobs', type=int, default=4); ap.add_argument('--sheet'); ap.add_argument('--no-render', action='store_true'); ap.add_argument('--list', action='store_true'); o = ap.parse_args()
    names = [n for n in SCENES if not o.names or any(fnmatch.fnmatch(n, q) for q in o.names)]; bad = [q for q in o.names if not fnmatch.filter(SCENES, q)]
    if bad: sys.exit('unknown: ' + ' '.join(bad))
    if o.list: print('\n'.join(names)); sys.exit()
    Path(o.out).mkdir(parents=True, exist_ok=True); fail = 0
    if not o.no_render:
        with ProcessPoolExecutor(max(1, min(o.jobs, 4))) as ex:
            js = {ex.submit(_job, (n, o.size, o.ss, o.out)): n for n in names}
            for j in as_completed(js):
                try: print('%-20s %5.1fs %6d B' % j.result(), flush=True)
                except Exception as e: fail = 1; print(js[j], 'FAILED', repr(e), flush=True)
    if o.sheet and not fail: sheet(names, o.out, o.sheet)
    sys.exit(fail)
