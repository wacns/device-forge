"""Toy props and small people for the scenes. Everything stands on y = 0 and faces +z unless its text says otherwise.
A phone is 1.3 tall, a grown-up 2, Pip 1.35: scale with .sc(k)."""
from scene_kit import *

WOOD, WOOD2, CARD, TAPE = '#B9733A', '#8A4F2A', '#C98647', '#FF6B9A'
INK = '#2B2440'


def around(n, r=1., a0=0.): return [(r * np.cos(a0 + i * 2 * np.pi / n), r * np.sin(a0 + i * 2 * np.pi / n)) for i in range(n)]
def crate(w=.4, h=.3, d=.35, c=CARD, tape=TAPE):
    """Closed cardboard box."""
    return box(w, h, d, .05).at(0, h, 0).m(c, rough=.75) + (box(w * .2, .02, d * .97, .01).at(0, h * 2, 0) + box(w * .2, h * .3, .02, .01).at(0, h * 1.66, d)).m(tape, rough=.4)
def openbox(w=.45, h=.3, d=.35, c=CARD):
    s = cut(box(w, h, d, .04).at(0, h, 0), box(w - .06, h, d - .06, .02).at(0, h + .08, 0)).m(c, rough=.75); fl = box(w * .96, .02, .13, .015).at(0, 0, .13)
    side = many(*[box(.1, .02, d * .9, .015).at(k * .1, 0, 0).rot(0, 0, k * -35).at(k * (w - .02), h * 2, 0) for k in (-1, 1)])
    return s + (fl.rot(38).at(0, h * 2, d - .02) + fl.rot(38).rot(0, 180, 0).at(0, h * 2, -d + .02) + side).m('#D99A5B', rough=.75)
def table(w=1., h=.75, d=.45, c=WOOD, leg='#5B3A2C', t=.06):
    return box(w, t, d, .04).at(0, h - t, 0).m(c, rough=.5) + many(*[box(.06, h / 2, .06, .03).at(x * (w - .12), h / 2 - t, z * (d - .1)) for x in (-1, 1) for z in (-1, 1)]).m(leg, rough=.5)
def rtable(r=.6, h=.7, c='#FFF0E0', leg='#7A4A5A'):
    return cyl(r, .05, .03).at(0, h - .05, 0).m(c, rough=.4) + (cyl(.07, h / 2, .02).at(0, h / 2, 0) + cyl(r * .5, .04, .03).at(0, .04, 0)).m(leg, rough=.4)
def shelf(w=1., t=.05, d=.25, c=WOOD):
    """Wall shelf: its top is y = 0."""
    return box(w, t, d, .03).at(0, -t, 0).m(c, rough=.5) + many(*[box(.04, .1, d * .8, .02).at(x * w * .78, -.16, 0) for x in (-1, 1)]).m('#6A4030')
def rack(w=1., h=2., d=.35, n=3, c='#E8743B', b='#8E3F2A'):
    """Free-standing shelf unit; boards at y = h * i / n."""
    return many(*[box(.05, h / 2, .05, .02).at(x * w, h / 2, z * (d - .05)) for x in (-1, 1) for z in (-1, 1)]).m(b, rough=.5) + many(*[box(w, .04, d, .025).at(0, h * i / n, 0) for i in range(1, n + 1)]).m(c, rough=.5)
def mug(c='#FF6A4D'): return (cut(cyl(.13, .15, .03).at(0, .15, 0), cyl(.1, .15, .01).at(0, .21, 0)) + ring(.08, .025).rot(90).at(.15, .15, 0)).m(c, rough=.3) + cyl(.1, .01, .005).at(0, .24, 0).m('#5A3524', rough=.2)
def lamp(c='#FFB02E', on=True):
    """Desk lamp, head to +x; the bulb is at (.44, .72, 0)."""
    return (cyl(.2, .035, .025).at(0, .035, 0) + tube([(0, .05, 0), (-.18, .5, 0), (.3, .92, 0)], .032) + cone(.2, .08, .13, .03).rot(0, 0, 25).at(.39, .84, 0)).m(c, rough=.35) + ball(.1).at(.44, .72, 0).m('#FFE9A8', glow=.95 if on else 0)
def bulb(c='#FFB02E', drop=.8):
    """Hanging lamp; the bulb is just below y = 0."""
    return cap((0, .1, 0), (0, drop, 0), .015).m('#2B2A3A') + cone(.28, .07, .11, .03).m(c, rough=.35) + ball(.12).at(0, -.1, 0).m('#FFEBB0', glow=.95)
def book(w=.5, h=.08, d=.36, c='#4C9BFF'): return (box(w, .02, d, .015).at(0, .02, 0) + box(w, .02, d, .015).at(0, h * 2 - .02, 0) + box(.02, h, d, .015).at(-w, h, 0)).m(c, rough=.5) + box(w - .03, h - .03, d - .03, .01).at(0, h, 0).m('#F6EBD2', rough=.8)
def pencil(l=.6, c='#FFC23E'):
    """Lying along x, tip to +x, centred."""
    return cyl(.05, l, .01).rot(0, 0, 90).m(c, rough=.4) + cone(.05, .012, .09, .004).rot(0, 0, -90).at(l + .09, 0, 0).m('#F3D3A2') + ball(.018).at(l + .18, 0, 0).m(INK) + cyl(.052, .06, .02).rot(0, 0, 90).at(-l - .05, 0, 0).m('#FF6B9A')
def battery(c='#4C9BFF', h=.32, r=.14): return cyl(r, h * .72, .03).at(0, h * .92, 0).m(c, rough=.3) + (cyl(r * 1.01, h * .12, .025).at(0, h * .12, 0) + cyl(r * 1.01, h * .14, .03).at(0, h * 1.72, 0)).m('#2B303B', rough=.35) + cyl(r * .45, .035, .015).at(0, h * 1.94, 0).m('#E9EDF5', rough=.25, metal=.7)
def coin(r=.16, t=.035): return cyl(r, t, .015).m('#E8960F', rough=.3, metal=.45) + (ring(r * .8, .014).at(0, t, 0) + cyl(r * .3, .012, .008).at(0, t, 0)).m('#FFD968', rough=.25, metal=.45)
def coins(n=5, r=.16, seed=1): j = np.random.RandomState(seed + n).rand(n, 2) * .05 - .025; return many(*[coin(r).at(j[i, 0], .035 + i * .072, j[i, 1]) for i in range(n)])
def flask(c='#9B6BFF', s=1.):
    return (cone(.36, .2, .15, .06).at(0, .17, 0).m(c, rough=.15, glow=.42) + smooth(.06, cone(.2, .1, .1, .02).at(0, .46, 0), cyl(.09, .14, .02).at(0, .62, 0)).m('#D5E4F8', rough=.08, spec=1) + ring(.105, .03).at(0, .77, 0).m('#F4F7FD', rough=.1) + (ball(.055).at(.0, .92, 0) + ball(.035).at(.08, 1.03, 0)).m(c, glow=.5)).sc(s)
def tubes3(cs=('#FF6FA8', '#2FD3C0', '#FFC23E')):
    r = box(.34, .03, .12, .02).at(0, .3, 0) + box(.34, .03, .12, .02).at(0, .04, 0) + box(.03, .17, .1, .02).at(-.33, .17, 0) + box(.03, .17, .1, .02).at(.33, .17, 0)
    return r.m('#8A5BD8') + many(*[cyl(.06, .13, .05).at(x, .23, 0).m(c, glow=.4, rough=.2) + cyl(.06, .08, .02).at(x, .44, 0).m('#D5E4F8', rough=.1, spec=1) for x, c in zip((-.2, 0, .2), cs)])
def coil(c='#E07B3A', n=5): return cyl(.2, .05, .03).at(0, .05, 0).m('#2B303B') + cyl(.08, .3, .02).at(0, .35, 0).m('#5B6178') + many(*[ring(.14, .042).at(0, .16 + i * .09, 0) for i in range(n)]).m(c, rough=.25, metal=.5) + ball(.13).at(0, .74, 0).m('#E9EDF5', rough=.2, metal=.6)
def plant(c='#2F9A4C', pot='#FF8A4C', n=7, h=.6):
    g = egg(.1, .28, .06).at(0, .35 + h * .9, 0)
    for i in range(n):
        a = i * 360 / n + 20; k = 1 if i % 2 else 1.25; g += (cap((0, .3, 0), (.2 * k, .33 + h * .5, 0), .03) + egg(.1, .24, .05).rot(0, 0, -30 * k).at(.3 * k, .35 + h * (.8 if i % 2 else .6), 0)).rot(0, a, 0)
    return cone(.17, .24, .17, .04).at(0, .17, 0).m(pot, rough=.5) + cyl(.21, .02, .01).at(0, .33, 0).m('#5A3524') + g.m(c, rough=.5)
def bush(r=.4, c='#2F9A4C'): return smooth(.1, egg(r, r * .8, r * .8).at(0, r * .7, 0), ball(r * .6).at(-r * .7, r * .5, .05), ball(r * .62).at(r * .7, r * .5, .02)).m(c, rough=.7)
def tree(h=1.4, c='#36A352'): return cap((0, 0, 0), (0, h * .6, 0), .08, .06).m(WOOD2, rough=.7) + smooth(.15, ball(h * .3).at(0, h * .85, 0), ball(h * .22).at(-h * .22, h * .7, .05), ball(h * .22).at(h * .22, h * .72, 0)).m(c, rough=.7)
def star(r=.2, c='#FFC23E', glow=.3, t=.05): return prism(starpoly(5, r, r * .5), t, .02).m(c, rough=.3, glow=glow)
def spark(r=.2, c='#FFE27A', glow=.8): return prism(starpoly(4, r, r * .28), .03, .012).m(c, glow=glow)
def confetti(n, lo, hi, seed=1, s=.045, cs=('#FF5A4E', '#FFC23E', '#2FD3C0', '#9B6BFF', '#FF6FA8', '#9BD94C')):
    r = np.random.RandomState(seed); lo, hi = np.array(lo), np.array(hi); g = [G() for _ in cs]
    for i in range(n): g[i % len(cs)] += (box(s, s * .55, .014, .01) if i % 3 else ball(s * .5)).rot(*(r.rand(3) * 180)).at(*(lo + (hi - lo) * r.rand(3)))
    return many(*[x.m(c, rough=.5, glow=.12) for x, c in zip(g, cs)])
def note(c='#FFC23E', two=False):
    if two: g = egg(.13, .1, .06).rot(0, 0, 20).at(-.2, 0, 0) + egg(.13, .1, .06).rot(0, 0, 20).at(.2, .06, 0) + cap((-.1, .03, 0), (-.1, .5, 0), .035) + cap((.3, .09, 0), (.3, .56, 0), .035) + box(.22, .06, .035, .03).rot(0, 0, 8.5).at(.1, .52, 0)
    else: g = egg(.14, .11, .06).rot(0, 0, 20) + cap((.11, .03, 0), (.11, .55, 0), .036) + cap((.11, .55, 0), (.3, .36, 0), .05, .03)
    return g.m(c, rough=.3, glow=.15)
def tag(w=.42, h=.3, c='#FFC23E', dot='#FFF3D0'):
    """Price tag centred on the origin: hole at the left tip, a raised coin mark."""
    p = [(-w, h), (-w - .26, 0), (-w, -h), (w, -h), (w, h)]
    return cut(prism(p, .05, .03), cyl(.05, .3).rot(90).at(-w - .06, 0, 0)).m(c, rough=.45) + ring(.055, .02).rot(90).at(-w - .06, 0, .05).m('#E9EDF5', metal=.6, rough=.25) + (cyl(.12, .03, .015).rot(90).at(.08, 0, .05) + ring(.2, .024).rot(90).at(.08, 0, .055)).m(dot, rough=.4)
def paper(w=.3, h=.4, c='#FFF6E4', bars='#8C86B8', n=4, pic=None):
    """Sheet in the XY plane, centred, with grey bars instead of words."""
    g = box(w, h, .014, .012).m(c, rough=.8); top = h - .08
    if pic: g += box(w - .06, h * .3, .012, .01).at(0, h * .55, .01).m(pic, rough=.6); top = h * .1
    st = (top + h - .08) / max(n, 1)
    return g + (many(*[box((w - .07) * (1 if i % 3 else .66), .018, .012, .01).at(0 if i % 3 else -(w - .07) * .34, top - i * st, .01) for i in range(n)]).m(bars, rough=.8) if n else G())
def clock(r=.4, c='#FF5A4E', h1=60, h2=-40):
    d = many(*[cap((0, r * .64, .08), (0, r * .7, .08), .015).rot(0, 0, a) for a in range(0, 360, 30)]) + cap((0, 0, .09), (0, r * .38, .09), .03).rot(0, 0, h1) + cap((0, 0, .09), (0, r * .56, .09), .024).rot(0, 0, h2) + ball(.04).at(0, 0, .09)
    return cyl(r, .06, .04).rot(90).m(c, rough=.35) + cyl(r * .82, .02, .01).rot(90).at(0, 0, .055).m('#FFF8EC', rough=.4) + d.m(INK)
def balloon(c, h=.9): return egg(.2, .25, .2).at(0, h, 0).m(c, rough=.18, spec=1) + cone(.05, .015, .03, .005).at(0, h - .26, 0).m(c) + cap((0, 0, 0), (0, h - .28, 0), .009).m('#F4F1E8')
def bunting(x0, x1, y, sag=.3, n=9, cs=('#FF5A4E', '#FFC23E', '#2FD3C0', '#FF6FA8', '#58B9FF'), s=.13):
    f = lambda k: (x0 + (x1 - x0) * k, y - sag * 4 * k * (1 - k), 0); g = tube([f(i / (n * 2)) for i in range(n * 2 + 1)], .014).m('#F4F1E8')
    for i in range(n): x, yy, _ = f((i + .5) / n); g += prism([(-s, 0), (s, 0), (0, -s * 2)], .02, .012).at(x, yy, 0).m(cs[i % len(cs)], rough=.6)
    return g
def trophy(c='#F2A81E'):
    cup = cone(.09, .3, .2, .04).at(0, .74, 0) + cyl(.05, .14, .02).at(0, .42, 0) + cyl(.16, .035, .02).at(0, .3, 0) + many(*[ring(.13, .034).rot(90).at(s * .28, .77, 0) for s in (-1, 1)])
    return cup.m(c, rough=.24, metal=.5) + star(.13, '#FFF3C4', .25, .03).at(0, .77, .25) + box(.2, .13, .2, .03).at(0, .13, 0).m('#5A2E6A', rough=.35)
def telephone(c='#FF5C9A'):
    """Old desk telephone with a round dial, about .9 wide."""
    b = smooth(.08, box(.42, .1, .32, .07).at(0, .1, 0), box(.3, .13, .2, .08).at(0, .25, -.04)); hs = smooth(.06, box(.36, .055, .07, .05).at(0, .5, -.04), egg(.12, .11, .12).at(-.38, .44, -.04), egg(.12, .11, .12).at(.38, .44, -.04))
    d = cyl(.17, .03, .02).m('#FFF6EE', rough=.4) + many(*[ball(.028).at(x, .025, z) for x, z in around(8, .115)]).m('#5A2342') + cyl(.045, .02, .01).at(0, .035, 0).m(c)
    return (b + hs + cap((-.16, .34, -.04), (-.16, .46, -.04), .05) + cap((.16, .34, -.04), (.16, .46, -.04), .05)).m(c, rough=.28) + d.rot(48).at(0, .27, .23)
def phone(c='#FF5A4E', scr='#BFF3C8', keys='#FFF6EE', big=False, dead=False, menu=None):
    """The toy phone of the scenes: centred on the origin, 1.3 tall. big: very large keys."""
    g = smooth(.05, box(.335, .56, .11, .1), cap((.24, .5, -.02), (.24, .72, -.02), .055)).m(c, rough=.32); gl = 0 if dead else .5
    if big: return g + box(.21, .13, .03, .03).at(0, .32, .085).m(scr, glow=gl, rough=.15) + many(*[box(.09, .075, .04, .035).at((i - .5) * .23, .04 - j * .19, .1) for i in range(2) for j in range(3)]).m(keys, rough=.4)
    g += box(.26, .2, .025, .03).at(0, .26, .1).m('#231F36', rough=.25) + box(.225, .165, .025, .02).at(0, .26, .107).m(scr, glow=gl, rough=.15) + box(.05, .013, .02, .01).at(0, .5, .09).m('#231F36')
    return g + many(*[box(.063, .037, .03, .028).at((i - 1) * .175, -.2 - j * .11, .105) for i in range(3) for j in range(3)]).m(keys, rough=.4) + egg(.09, .05, .035).at(0, -.05, .11).m(menu or keys, rough=.35)
def face(kind='smile', c='#1E3A34'):
    """A face for a phone's screen, added to phone()."""
    y = .27; z = .136; ey = many(*[egg(.024, .038, .012).at(s * .075, y + .04, z) for s in (-1, 1)])
    if kind == 'happy': ey = many(*[arc(.035, .014, 65).at(s * .08, y + .02, z) for s in (-1, 1)])
    if kind == 'sad': return (ey + arc(.05, .013, 55).at(0, y - .11, z)).m(c)
    if kind == 'sly': ey = many(*[box(.034, .014, .012, .01).at(s * .075, y + .04, z) for s in (-1, 1)])
    return (ey + arc(.055, .014, 58).rot(0, 0, 180).at(0, y - .015, z)).m(c)
def stool(c='#FF8A4C'): return cyl(.22, .05, .04).at(0, .55, 0).m(c, rough=.5) + many(*[cap((x * .1, .5, z * .1), (x * .19, .03, z * .19), .03) for x in (-1, 1) for z in (-1, 1)]).m('#5B3A2C')
def chair(c='#FF6FA8'): return smooth(.05, box(.26, .06, .25, .05).at(0, .5, 0), box(.25, .28, .05, .05).at(0, .85, -.24)).m(c, rough=.55) + (cap((0, .1, 0), (0, .45, 0), .04) + many(*[cap((0, .12, 0), (x, .05, z), .035) for x, z in around(5, .26, .3)])).m('#3A3450', rough=.4)
def monitor(c='#E9E2D0', scr='#58B9FF'): return smooth(.05, box(.3, .25, .08, .05).at(0, .37, .14), box(.22, .19, .16, .06).at(0, .37, -.05)).m(c, rough=.5) + box(.24, .18, .02, .04).at(0, .39, .22).m(scr, glow=.55, rough=.2) + cone(.2, .12, .05, .02).at(0, .06, 0).m(c)
def flower(c='#FF6FA8', h=.4): return cap((0, 0, 0), (0, h, 0), .022).m('#2F9A4C') + many(*[ball(.055).at(x, h + y, 0) for x, y in around(5, .075)]).m(c) + ball(.05).at(0, h, .03).m('#FFC23E')
def windowp(w=.7, h=.6, frame='#FFF3E0', glass=None, glow=.6, bars=True):
    """Window in the XY plane, centred; glass is a paint function or a colour."""
    gm = mat('#8FC7FF', glow=glow, paint=glass) if callable(glass) else mat(glass or '#8FC7FF', glow=glow)
    fr = cut(box(w + .09, h + .09, .06, .03), box(w, h, .3, .02)) + (box(.03, h, .04, .02) + box(w, .03, .04, .02) if bars else G()) + box(w + .15, .045, .12, .03).at(0, -h - .1, .06)
    return box(w, h, .02, .005).at(0, 0, -.02).m(gm) + fr.m(frame, rough=.5)
def rollerdoor(w=1., h=1.6, c='#FF8A4C', open=0., n=7, frame='#FFF0DC'):
    """Slatted garage door. open: 0 shut .. 1 up."""
    s = h / n; y0 = open * h; g = [box(w, s / 2 * .97, .06, .045).at(0, y0 + s * (i + .5), 0) for i in range(n) if y0 + s * (i + .5) < h + .01]
    d = many(*g).m(c, rough=.45) + (box(w * .12, .03, .04, .02).at(0, y0 + s * .5, .08).m('#FFF3E0') if g else G())
    return d + (box(.08, h / 2 + .05, .12, .04).at(-w - .06, h / 2 + .05, 0) + box(.08, h / 2 + .05, .12, .04).at(w + .06, h / 2 + .05, 0) + box(w + .14, .12, .14, .05).at(0, h + .12, 0)).m(frame, rough=.5)
def van(c='#F0A020', c2='#FFF3E0'):
    """Delivery van seen from its side, nose to -x: 2.4 long, 1.35 tall, middle at x = 0."""
    b = prism([(-1.14, .3), (-1.14, .76), (-.92, .9), (-.7, 1.36), (1.2, 1.36), (1.2, .3)], .5, .1)
    g = b.m(c, rough=.3) + box(1.2, .07, .52, .05).at(.05, .36, 0).m(c2, rough=.4) + (prism([(-.78, .86), (-.62, 1.2), (-.3, 1.2), (-.3, .86)], .03, .02).at(0, 0, .49) + box(.03, .2, .38, .025).rot(0, 0, -25.5).at(-.815, 1.13, 0)).m('#6FC4F4', glow=.2, rough=.08) + box(1.12, .045, .03, .02).at(.06, .62, .49).m(c2, rough=.4)
    for x in (-.7, .7):
        for z in (-.46, .46): g += cyl(.22, .09, .05).rot(90).at(x, .22, z).m('#2B2A3A', rough=.6) + cyl(.1, .1, .02).rot(90).at(x, .22, z * 1.03).m('#E9EDF5', rough=.3, metal=.5)
    return g + many(*[ball(.07).at(-1.07, .6, z) for z in (-.3, .3)]).m('#FFF1B0', glow=.8)
def cloud(s=1., c='#FFFFFF', glow=.1): return smooth(.12, egg(.5, .22, .25), ball(.28).at(-.12, .16, 0), ball(.22).at(.22, .12, .02), ball(.18).at(-.4, .02, .02)).m(c, rough=.9, glow=glow).sc(s)
def whiteboard(w=.8, h=.5): return box(w, h, .03, .03).m('#FFFFFF', rough=.35) + cut(box(w + .05, h + .05, .05, .03), box(w, h, .2, .01)).m('#58B9FF', rough=.4) + box(w * .5, .025, .06, .02).at(0, -h - .06, .05).m('#C9D3E8')
def sketch(w=.8, h=.5):
    """Drawings on a whiteboard: a phone outline, a rising line, dots and an arrow."""
    ph = [(-.62, -.28), (-.62, .28), (-.36, .28), (-.36, -.28), (-.62, -.28)]; k = lambda P: [(x * w / .8, y * h / .5, .04) for x, y in P]
    return (tube(k(ph), .018) + tube(k([(-.56, .05), (-.56, .2), (-.42, .2), (-.42, .05), (-.56, .05)]), .013)).m('#4B4FC9') + (tube(k([(-.1, -.2), (.1, -.08), (.25, -.12), (.55, .2)]), .024) + tube(k([(.4, .2), (.55, .2), (.55, .06)]), .024)).m('#FF5A4E') + many(*[ball(.03).at(x * w / .8, y * h / .5, .04) for x, y in [(-.05, .25), (.1, .25), (.25, .25)]]).m('#2FB59F')
def speaker(c='#5B3FA0'): return box(.22, .4, .2, .05).at(0, .4, 0).m(c, rough=.5) + (cyl(.14, .03, .02).rot(90).at(0, .28, .2) + cyl(.08, .03, .02).rot(90).at(0, .6, .2)).m(INK) + (ball(.05).at(0, .28, .22) + ball(.03).at(0, .6, .22)).m('#FF6FA8')
def lamppost(h=1.7, c='#33406E'): return (cap((0, 0, 0), (0, h, 0), .04) + cyl(.12, .06, .03).at(0, .06, 0) + cone(.16, .05, .05, .01).at(0, h + .26, 0)).m(c) + ball(.14).at(0, h + .12, 0).m('#FFE9A8', glow=.8)
def awning(w=.8, d=.4, c='#FF5A4E', c2='#FFF6EE', n=8):
    """Striped cloth: back edge up, front edge down with round flaps."""
    st = w * 2 / n; q = srgb(c2); m = mat(c, rough=.6, paint=lambda p, N, k: np.where((np.floor((p[:, 0] + w) / st) % 2)[:, None] > 0, q, k))
    return (box(w, .035, d, .03).m(m) + many(*[cyl(st / 2, .03, .02).rot(90).at(-w + st * (i + .5), 0, d).m(c2 if i % 2 else c, rough=.6) for i in range(n)])).rot(24)
def broom(c='#FFC23E'): return cap((0, .4, 0), (0, 1.6, 0), .035).m(WOOD) + cone(.24, .1, .2, .03).at(0, .2, 0).m(c, rough=.8) + cyl(.12, .04, .02).at(0, .4, 0).m('#FF5A4E')
def toolbox(c='#E8443A'): return box(.42, .18, .22, .05).at(0, .18, 0).m(c, rough=.35) + (box(.43, .025, .23, .02).at(0, .28, 0) + box(.06, .06, .03, .02).at(0, .27, .22)).m('#E9EDF5', metal=.5, rough=.3) + arc(.2, .035, 90).at(0, .34, 0).m(INK)
def rug(r=1., c='#FF8A6A', c2='#FFE3B0'): return cyl(r, .02, .015).at(0, .02, 0).m(mat(c, rough=.9, paint=lambda p, N, k, q=srgb(c2): np.where(((np.hypot(p[:, 0], p[:, 2]) / r * 5).astype(int) % 2 == 1)[:, None], q, k)))
def bow(s=.25): return egg(s * .5, s * .26, s * .2).rot(0, 0, -24).at(-s * .46, s * .2, 0) + egg(s * .5, s * .26, s * .2).rot(0, 0, 24).at(s * .46, s * .2, 0) + ball(s * .2).at(0, s * .06, s * .1)
def gift(s=.25, c='#FF5A4E', r='#FFC23E'): return box(s, s, s, .04).at(0, s, 0).m(c, rough=.4) + (box(s * .16, s * 1.02, s * 1.03, .02).at(0, s, 0) + box(s * 1.03, s * 1.02, s * .16, .02).at(0, s, 0) + bow(s * 1.1).at(0, s * 2.12, 0)).m(r, rough=.35)


# ---- people and Pip -------------------------------------------------------------------------------------------
def person(skin='#E8A987', hair='#3A2A2A', shirt='#2FA79A', pants='#3A4468', style='short', L=(-.42, .55, .12), R=(.42, .55, .12), sit=False, mood='smile', glasses=False,
           look=0, tilt=0, nod=0, apron=None, shoes='#2B2A3A', beard=None, bend=.12, hat=None, stache=None):
    """A toy person, about 2 tall. L is the hand on the picture's left, R on the right. look: head turned to +x."""
    h = smooth(.12, egg(.36, .4, .36).at(0, .36, 0), egg(.27, .2, .27).at(0, .12, .05)); h = smooth(.05, h, egg(.055, .06, .07).at(0, .3, .37)); eye = '#1D1A22'
    g = (h + ball(.085).at(-.36, .32, 0) + ball(.085).at(.36, .32, 0)).m(skin, rough=.55)
    if mood == 'sleepy': g += many(*[arc(.045, .015, 60).rot(0, 0, 180).at(s * .135, .39, .35) for s in (-1, 1)]).m(eye)
    elif mood == 'happy': g += many(*[arc(.045, .017, 65).at(s * .135, .33, .352) for s in (-1, 1)]).m(eye)
    else: g += many(*[egg(.042, .058, .03).at(s * .135, .36, .345) for s in (-1, 1)]).m(eye, rough=.1)
    by = .5 if mood in ('wow', 'happy') else .475
    g += many(*[(arc(.1, .018, 34).rot(-8).at(0, -.09, 0) if mood not in ('sad', 'sleepy') else cap((-.055, 0, 0), (.055, 0, 0), .018).rot(0, 0, -16 * s)).at(s * .14, by, .338) for s in (-1, 1)]).m(hair, rough=.6)
    if mood == 'wow': g += egg(.05, .06, .03).at(0, .14, .335).m('#7A2B33')
    elif mood == 'happy': g += inter(egg(.11, .09, .05).at(0, .2, .33), box(.2, .1, .2, .01).at(0, .1, .33)).m('#7A2B33')
    elif mood in ('sad', 'sleepy'): g += arc(.08, .017, 42).at(0, .1, .345).m('#8C3B3B')
    else: g += arc(.1, .018, 48).rot(0, 0, 180).at(0, .275, .35).m('#8C3B3B')
    if glasses: g += (many(*[ring(.1, .017).rot(90).at(s * .14, .36, .4) for s in (-1, 1)]) + cap((-.04, .37, .41), (.04, .37, .41), .015) + many(*[cap((s * .24, .37, .39), (s * .36, .36, .05), .015) for s in (-1, 1)])).m('#22252E', rough=.2)
    if beard: g += smooth(.06, egg(.27, .16, .16).at(0, .05, .2), egg(.13, .045, .05).at(0, .215, .345)).m(beard, rough=.7)
    if stache: g += smooth(.03, egg(.09, .04, .05).rot(0, 0, 14).at(-.07, .215, .345), egg(.09, .04, .05).rot(0, 0, -14).at(.07, .215, .345)).m(stache, rough=.7)
    cp = cut(egg(.41, .44, .42).at(0, .42, -.04), box(.5, .4, .4, .12).rot(-14).at(0, .18, .36)); hm = mat(hair, rough=.5)
    if style == 'short': g += smooth(.08, cp, egg(.3, .15, .2).at(.08, .72, .16)).m(hm)
    elif style == 'bun': g += smooth(.04, cp, ball(.17).at(0, .97, -.08)).m(hm) + ring(.1, .045).at(0, .845, -.07).m(shirt, rough=.7)
    elif style == 'band': g += smooth(.04, cp, ball(.15).at(0, .95, -.08)).m(hm) + ring(.395, .05).rot(-10).at(0, .6, -.02).m('#FFC23E', rough=.6)
    elif style == 'capback': g += (cut(egg(.42, .4, .43).at(0, .46, -.02), box(1, .4, 1, .02).at(0, .1, 0)) + egg(.28, .04, .24).rot(-8).at(0, .52, -.44) + ball(.045).at(0, .86, -.02)).m(hat or '#FF6FA8', rough=.6) + many(*[egg(.1, .14, .16).at(k * .33, .38, -.1) for k in (-1, 1)]).m(hm)
    elif style == 'long': g += smooth(.1, cp, egg(.4, .42, .2).at(0, .12, -.22), egg(.32, .12, .16).at(-.06, .74, .18)).m(hm)
    elif style == 'curly': g += smooth(.05, cp, *[ball(.15).at(x, .62, z - .05) for x, z in around(9, .31)], ball(.24).at(0, .76, -.02)).m(hm)
    elif style == 'tail': g += smooth(.08, cp, egg(.28, .12, .18).at(-.08, .74, .16), egg(.12, .26, .12).rot(0, 0, 40).at(.36, .5, -.32)).m(hm)
    elif style == 'side': g += many(*[egg(.12, .2, .2).at(s * .32, .32, -.1) for s in (-1, 1)]).m(hm)
    elif style == 'cap': g += (cut(egg(.42, .4, .43).at(0, .46, -.02), box(1, .4, 1, .02).at(0, .1, 0)) + egg(.3, .04, .24).rot(8).at(0, .52, .42)).m(hat or '#FF5A4E', rough=.6) + many(*[egg(.1, .14, .16).at(s * .33, .38, -.12) for s in (-1, 1)]).m(hm)
    elif style == 'beanie': g += (cut(egg(.42, .46, .43).at(0, .46, -.02), box(1, .4, 1, .02).at(0, .14, 0)) + ball(.12).at(0, .96, -.02)).m(hat or '#FF5A4E', rough=.8) + ring(.385, .07).at(0, .55, -.02).m('#FFF3E0', rough=.8) + many(*[egg(.09, .16, .14).at(s * .34, .36, -.1) for s in (-1, 1)]).m(hm)
    elif style == 'scarf': g += smooth(.08, cp, egg(.4, .36, .24).at(0, .16, -.2), ring(.3, .09).at(0, -.02, 0)).m(hat or '#2FA79A', rough=.7)
    g = g.rot(nod, look, tilt).at(0, 1.16, 0) + smooth(.1, egg(.31, .33, .24).at(0, .76, 0), egg(.22, .22, .17).at(0, 1.0, 0)).m(shirt, rough=.7) + cyl(.12, .12, .03).at(0, 1.16, 0).m(skin, rough=.55)
    if apron: g += inter(egg(.33, .355, .262).at(0, .74, .01), box(.2, .3, .3, .05).at(0, .72, .25)).m(apron, rough=.7)
    for s, hd in ((-1, L), (1, R)):
        sh = np.array([s * .26, 1.0, 0]); hd = np.array(hd, float); mid = (sh + hd) / 2 + np.array([s * bend, -.05, -.02]); g += tube([sh, mid, hd], .078).m(shirt, rough=.7) + ball(.1).at(*hd).m(skin, rough=.55)
        lg = [(s * .13, .56, 0), (s * .15, .52, .36), (s * .15, .12, .4)] if sit else [(s * .13, .52, 0), (s * .14, .12, 0)]
        g += tube(lg, .115).m(pants, rough=.7) + egg(.12, .085, .18).at(s * .15, .085, .46 if sit else .05).m(shoes, rough=.5)
    return g
def from_parts(parts, r=1.25, n=30):
    """Shapes made for sdf.render (a list of Part) as a group; their boxes are measured on a grid."""
    k = np.linspace(-r, r, n); q = np.stack(np.meshgrid(k, k, k, indexing='ij'), -1).reshape(-1, 3).astype(F); e = (k[1] - k[0]) * .9; g = G()
    for p in parts: c = q[p.f(q) < e]; g += G([Leaf(p.f, c.min(0) - e, c.max(0) + e, m=p.m)])
    return g
def pip(pose='happy', **over):
    """Pip as the people artist drew him, 1.35 tall."""
    import common_people
    return from_parts(common_people.pip(pose, **over)).at(0, .92, 0).sc(.83)
