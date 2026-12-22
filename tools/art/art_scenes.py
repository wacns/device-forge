"""Package (e): the 57 wide pictures of Solderline (cards, backdrops, rooms, stages, events, empty states, title, endings).

    python art_scenes.py                 render everything, final quality
    python art_scenes.py ev_clone bg_*   some of them (wildcards allowed)
    python art_scenes.py --draft --out DIR [names]    half size, no smoothing
    python art_scenes.py --spots         where the tappable places of the rooms are, as fractions of the picture

Each function draws one file and returns (shapes, camera and light). Sizes follow docs/VISUAL.md section 2.5.
"""
import os
os.environ.setdefault('OMP_NUM_THREADS', '1'); os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import fnmatch, sys, time
from concurrent.futures import ProcessPoolExecutor, as_completed
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from scene_props import *

OUT = Path(__file__).resolve().parents[2] / 'Client.Unity/Assets/DeviceForge/Art/Resources/DFArt/scenes'
S, SPOTS = {}, {}
CORAL, GOLD, TEAL, PINK, SKY, LIME, VIOLET, CREAM = '#FF5A4E', '#FFC23E', '#2FD3C0', '#FF6FA8', '#58B9FF', '#9BD94C', '#9B6BFF', '#FFF3E0'
NIGHT = '#7C82C8'


def size(n):
    if n in ('title', 'end_great', 'end_quiet') or n.startswith('room_'): return 1280, 576
    if n.startswith(('bg_', 'set_stage_')) or n == 'set_awards': return 960, 432
    return {'set_plinth': (512, 256), 'set_curtain': (512, 576), 'set_envelope': (384, 256)}.get(n) or ((384, 256) if n.startswith('empty_') else (640, 360))
def scene(f): S[f.__name__] = f; return f


# ---- sets and things used more than once --------------------------------------------------------------------------
def floor(c, paint=None, y=0., rough=.75): return box(14, .1, 14, .01).at(0, y - .1, 0).m(mat(c, rough=rough, paint=paint))
def wall(c, z=-1.6, paint=None, skirt=None, h=6.):
    g = box(14, h / 2 + .2, .1, .01).at(0, h / 2, z - .1).m(mat(c, rough=.85, paint=paint))
    return g + (box(14, .1, .04, .03).at(0, .1, z).m(skirt, rough=.6) if skirt else G())
def sidewall(c, x, paint=None, h=6.): return box(.1, h / 2 + .2, 14, .01).at(x, h / 2, 0).m(mat(c, rough=.85, paint=paint))
def hand(skin='#E8A987', sleeve=TEAL, l=1.2):
    """Open hand reaching to -x from a sleeve on the right; the finger tips are at the origin."""
    g = smooth(.06, egg(.17, .08, .15).at(.38, 0, 0), *[cap((.3, 0, z), (.02 + abs(z) * .5, -.05, z * 1.25), .042) for z in (-.1, -.033, .033, .1)], cap((.45, 0, .1), (.22, -.02, .24), .045))
    return g.m(skin, rough=.55) + (cap((.6, .02, 0), (.6 + l, .25, 0), .16, .2) + ring(.13, .06).rot(0, 0, 90).at(.56, .02, 0)).m(sleeve, rough=.7)
def dancer(c, scr='#BFF3C8', L=(-.6, .3, .1), R=(.6, .9, .1), fl=(-.15, 0, 0), fr=(.3, .2, .1), f='happy', tilt=0, limbs=INK):
    """A phone with arms, legs and a face. About 1.9 tall."""
    g = (phone(c, scr) + face(f)).rot(0, 0, tilt).at(0, 1.05, 0)
    for s, hd, ft in ((-1, L, fl), (1, R, fr)):
        a = (s * .27, 1.0, 0); m = ((a[0] + hd[0]) / 2 + s * .08, (a[1] + hd[1]) / 2 - .06, .02); g += tube([a, m, hd], .045).m(limbs) + ball(.09).at(*hd).m('#FFF6EE')
        g += tube([(s * .13, .55, 0), ((s * .13 + ft[0]) / 2 + s * .05, .3 + ft[1] / 2, .08), (ft[0], ft[1] + .1, ft[2])], .05).m(limbs) + egg(.13, .08, .18).at(ft[0], ft[1] + .08, ft[2] + .05).m(CORAL)
    return g
def roundarrow(R=.6, r=.09, c='#4CB944'):
    g = G()
    for a in (0, 180): g += (arc(R, r, 62) + cone(r * 2.3, .01, r * 2, .02).rot(0, 0, -100).rot(0, 0, -62).at(R * np.sin(np.radians(70)), R * np.cos(np.radians(70)), 0)).rot(0, 0, a)
    return g.m(c, rough=.35, glow=.1)
def arrow(c, l=.4, r=.07): return (cap((0, l, 0), (0, 0, 0), r) + cone(.001, r * 2.6, r * 2, .02).at(0, -r * 1.2, 0)).m(c, rough=.35)
def container(c): return box(.6, .26, .26, .03).at(0, .26, 0).m(c, rough=.5) + many(*[box(.02, .2, .015, .01).at(-.48 + i * .12, .26, .265) for i in range(9)]).m(c, rough=.7)
def snowman_cap(w, d, r=.1): return box(w, r, d, r * .95).m('#F4F8FF', rough=.8)
def iris(c1, c2, c3, c4):
    q = [srgb(x) for x in (c1, c2, c3, c4)]; return lambda p, N, c: np.stack(q)[(p[:, 0] > 0) * 1 + (p[:, 1] > 0) * 2]
def skyglass(top, bot, h=.6): return fade(top, 1, -h, h), bot
def glassw(w, h, top, bot, glow=.6, **k): return windowp(w, h, glass=lambda p, N, c, a=srgb(bot), b=srgb(top): (a + (b - a) * np.clip((p[:, 1:2] + h) / (2 * h), 0, 1)) * F(.82), glow=glow, **k)
def house(w=.6, h=1.3, d=.4, c=CORAL, win='#FFE9A8', roof='#33406E', aw=None, glow=.5):
    g = box(w, h / 2, d, .04).at(0, h / 2, 0).m(c, rough=.7) + box(w + .06, .06, d + .06, .04).at(0, h, 0).m(roof)
    for i in range(2):
        for j in range(max(1, int((h - .7) / .5))): g += box(.14, .16, .03, .03).at((i - .5) * w * .95, h - .32 - j * .48, d).m(win, glow=glow)
    if aw: g += box(w * .72, .2, .03, .03).at(0, .32, d).m(win, glow=glow) + awning(w * .85, .2, aw, n=6).at(0, .68, d + .16)
    return g
def tools_wall():
    """Peg board with a few big tools."""
    g = box(.62, .42, .03, .03).m('#F2C98F', rough=.8)
    g += (cap((-.4, .22, .06), (-.4, -.1, .06), .035)).m(CORAL) + cap((-.4, -.1, .06), (-.4, -.3, .06), .018).m('#E9EDF5', metal=.6, rough=.3)
    g += cap((-.1, .1, .06), (-.1, -.28, .06), .035).m(WOOD2) + box(.13, .06, .05, .03).at(-.1, .2, .06).m('#8A93AD', metal=.6, rough=.3)
    g += (cut(cyl(.1, .03, .01), box(.045, .1, .1, .01).at(0, 0, -.08)).rot(90).at(.22, .22, .06) + cap((.22, .12, .06), (.22, -.28, .06), .032)).m('#C9D3E8', metal=.6, rough=.3)
    return g + ring(.08, .025).rot(90).at(.46, .15, .06).m(TEAL) + ring(.08, .025).rot(90).at(.46, -.12, .06).m(GOLD)
def iron(c=SKY):
    """Soldering iron in its stand."""
    return cyl(.14, .03, .02).at(0, .03, 0).m(INK) + many(*[ring(.07, .016).at(0, .08 + i * .04, 0) for i in range(4)]).rot(0, 0, -18).m('#C9D3E8', metal=.6, rough=.3) + cap((.05, .28, 0), (.16, .6, 0), .045).m(c, rough=.35) + cap((0, .12, 0), (.05, .28, 0), .02).m('#E9EDF5', metal=.7)
def bench_stuff(ph=CORAL):
    return lamp(GOLD).at(-.75, 0, -.05) + phone(ph).rot(-68).sc(.42).at(.1, .1, .15) + iron().sc(.8).at(.55, 0, .05) + toolbox().sc(.55).at(.95, 0, -.1) + mug(TEAL).sc(.7).at(-.3, 0, .2)
def headphones(c=VIOLET): return arc(.34, .05, 95).m(INK) + many(*[cyl(.15, .07, .04).rot(0, 0, 90).at(s * .34, -.05, 0) for s in (-1, 1)]).m(c, rough=.35) + many(*[cyl(.13, .05, .04).rot(0, 0, 90).at(s * .27, -.05, 0) for s in (-1, 1)]).m('#3A3450', rough=.8)
def smoke(n, x, y, dx, c, r=.12): return smooth(.1, *[ball(r * (1 + i * .28)).at(x + dx * i + .07 * (-1) ** i, y + i * r * 1.6, 0) for i in range(n)]).m(c, rough=1, glow=.05)
def gradcap(c='#33358A'): return box(.4, .03, .4, .02).rot(0, 45, 0).at(0, .2, 0).m(c, rough=.6) + cyl(.24, .1, .03).at(0, .08, 0).m(c, rough=.6) + (ball(.04).at(0, .25, 0) + tube([(0, .25, 0), (.34, .24, .18), (.36, -.02, .2)], .02) + cone(.06, .03, .06, .01).at(.36, -.06, .2)).m(GOLD)
def glove(c=CORAL):
    """Boxing glove, knuckles to +x."""
    return smooth(.08, egg(.27, .23, .21), egg(.14, .1, .1).rot(0, 0, 20).at(-.04, .17, .12), cyl(.14, .1, .03).rot(0, 0, 90).at(-.27, -.01, 0)).m(c, rough=.3) + cyl(.165, .06, .03).rot(0, 0, 90).at(-.38, -.01, 0).m('#FFF6EE', rough=.6)
def pig(c=PINK):
    b = smooth(.08, egg(.5, .4, .38).at(0, .52, 0), ball(.27).at(-.42, .62, .08), cyl(.13, .08, .03).rot(0, 0, 90).at(-.7, .58, .1)); g = b.m(c, rough=.25) + many(*[cap((x, .3, z), (x, .1, z), .1) for x in (-.27, .27) for z in (-.18, .2)]).m(c, rough=.3)
    g += many(*[cone(.1, .02, .09, .02).rot(-10, 0, 14 * s).at(-.42, .92, .08 + s * .14) for s in (-1, 1)]).m(c) + many(*[ball(.025).at(-.78, .58, .1 + s * .05) for s in (-1, 1)]).m('#8E2F55') + many(*[ball(.038).at(-.58 + (.0 if s > 0 else 0), .72, .08 + s * .16) for s in (-1, 1)]).m(INK, rough=.1)
    return g + box(.13, .02, .03, .015).at(.05, .92, 0).m('#8E2F55') + ring(.07, .025).rot(90).at(.52, .62, 0).m(c)
def envelope(c='#F0D8A8', seal=GOLD, op=False):
    b = box(.62, .4, .05, .04).m(c, rough=.6); fl = [(-.6, .36), (.6, .36), (0, -.1)]
    if not op: return b + prism(fl, .02, .015).at(0, .01, .055).m('#F2D9A8', rough=.6) + cyl(.13, .03, .02).rot(90).at(0, -.05, .085).m(seal, rough=.3, metal=.4) + star(.075, '#FFF3C4', .2, .02).at(0, -.05, .115)
    return b + tube([(-.58, -.36, .06), (0, .05, .06), (.58, -.36, .06)], .018).m('#E6C68E') + prism([(-.6, 0), (.6, 0), (0, .46)], .025, .015).rot(-24).at(0, .37, -.05).m('#F2D9A8', rough=.6)
def mic(c='#8C95B5'):
    return smooth(.03, ball(.3).at(0, 1.25, 0), cyl(.27, .12, .05).at(0, 1.12, 0)).m(mat(c, rough=.3, metal=.55, paint=lambda p, N, k: k * (.55 + .45 * (np.abs((p[:, 1] / .07) % 1 - .5) > .14))[:, None])) + cyl(.31, .05, .03).at(0, 1.1, 0).m(GOLD, rough=.25, metal=.6) + cone(.13, .2, .18, .04).at(0, .88, 0).m(INK, rough=.4) + arc(.42, .035, 95).rot(0, 0, 180).at(0, 1.1, 0).m('#C9D3E8', metal=.5, rough=.3) + cap((0, .68, 0), (0, .1, 0), .045).m('#C9D3E8', metal=.5, rough=.3) + cyl(.32, .05, .03).at(0, .05, 0).m(INK, rough=.4)
def thermometer(level=.25, c='#5AA9FF'): return (cap((0, .2, 0), (0, 1.3, 0), .13) + ball(.2).at(0, .15, 0)).m('#F4F8FF', rough=.25) + (ball(.14).at(0, .15, .09) + cap((0, .2, .1), (0, .2 + level, .1), .05)).m(c, rough=.2, glow=.3) + many(*[box(.05, .012, .02, .01).at(.05, .4 + i * .17, .125) for i in range(6)]).m(INK)
def pixmaze(w=.24, h=.3):
    m = ["1111111", "1000001", "1011101", "1010001", "1010111", "1000001", "1110101", "1111101"]; s = w / 7
    return many(*[box(s * .92, s * .92, .02, .012).at((x - 3) * s * 2, (3.5 - y) * s * 2, 0) for y, r in enumerate(m) for x, k in enumerate(r) if k == '1']).m('#1F6B5C', rough=.4) + ball(s * .9).at(-2 * s * 1, (3.5 - 5) * s * 2, .01).m(CORAL, glow=.4) + ball(s * .6).at(2 * s * 2, (3.5 - 1) * s * 2, .01).m('#FFB000', glow=.4)
def blueprint(w=.5, h=.36, glow=.35):
    """Blue sheet in the XY plane with a pale phone drawing."""
    k = lambda P: tube(P, .014)
    g = box(w, h, .015, .012).m('#3357D8', rough=.6, glow=glow); d = k([(-.12, -.24, .02), (-.12, .22, .02), (.1, .22, .02), (.1, -.24, .02), (-.12, -.24, .02)]) + k([(-.08, .04, .02), (-.08, .16, .02), (.06, .16, .02), (.06, .04, .02), (-.08, .04, .02)]) + many(*[ball(.016).at(-.06 + i * .05, -.04 - j * .06, .02) for i in range(3) for j in range(3)])
    d += k([(.2, .1, .02), (w - .1, .1, .02)]) + k([(.2, 0, .02), (w - .16, 0, .02)]) + k([(.2, -.1, .02), (w - .1, -.1, .02)]) + k([(-w + .08, .1, .02), (-.2, .1, .02)]) + k([(-w + .08, -.05, .02), (-.24, -.05, .02)])
    return g + d.sc(1).m('#DDF0FF', glow=.6)


# ---- cards (640 x 360) ------------------------------------------------------------------------------------------
@scene
def card_defectstory():
    crack = tube([(-.18, .38, .13), (-.06, .3, .13), (-.1, .2, .13), (.06, .14, .13), (.03, .06, .13)], .012) + tube([(-.06, .3, .13), (.08, .34, .13), (.18, .3, .13)], .011) + tube([(-.1, .2, .13), (-.19, .16, .13)], .01)
    ph = (phone(CORAL, '#3D4A66', dead=True) + crack.m('#FFFFFF', glow=.4)).rot(-8, -12, -10).sc(1.15).at(.78, .74, .25)
    news = (paper(.62, .82, n=0) + box(.5, .06, .015, .01).at(0, .68, .02).m(INK) + box(.24, .24, .015, .01).at(-.27, .32, .02).m('#F6A79E') + phone(CORAL, dead=True, scr='#3D4A66').sc(.3).at(-.27, .32, .05) + many(*[box(.22, .018, .012, .01).at(.29, .5 - i * .09, .02) for i in range(5)] + [box(.5 if i % 3 else .4, .018, .012, .01).at(0 if i % 3 else -.1, -.05 - i * .1, .02) for i in range(7)]).m('#9A93B8')).rot(-14, 10, 4).at(-.62, .84, 0)
    mg = (ring(.32, .055).rot(90).m(GOLD, rough=.25, metal=.5) + cyl(.3, .012, .01).rot(90).m('#D3ECFF', rough=.1) + cap((.25, -.25, 0), (.55, -.55, 0), .06).m('#8E3F5A') + box(.16, .23, .02, .06).at(0, 0, .02).m(CORAL) + box(.12, .13, .02, .02).at(0, .05, .035).m('#3D4A66') + tube([(-.09, .15, .06), (-.02, .08, .06), (-.05, .02, .06), (.08, -.05, .06)], .014).m('#FFFFFF', glow=.5) + tube([(-.02, .08, .06), (.09, .12, .06)], .012).m('#FFFFFF', glow=.5)).rot(-8, 8, 0).at(-.3, .62, .38)
    return floor('#A8683E', planks(.7, 0)) + wall('#6D4C8F', -1.5) + ph + news + mg, dict(look=(.05, .82, 0), span=2.25, yaw=4, pitch=14)
@scene
def card_crunchrequest():
    e = person('#9A623F', '#241A1C', CREAM, style='band', mood='sleepy', apron=TEAL, L=(-.3, .98, .5), R=(.36, 1.42, .42), tilt=-9, nod=8, bend=.2).at(.1, -.12, -.35)
    d = table(1.5, .85, .5, '#C27A45').at(0, 0, .15) + mug(CORAL).at(-.95, .85, .3) + mug(GOLD).at(-.62, .85, .42) + mug(PINK).rot(0, 0, 90).at(-1.05, .98, .0) + lamp(LIME).rot(0, 180, 0).at(1.15, .85, .05) + phone(SKY).rot(-70).sc(.4).at(.45, .95, .42)
    d += many(*[box(.24, .02, .17, .01).rot(0, a, 0).at(.62 + a * .002, .87 + i * .035, .12) for i, a in enumerate((8, -6, 12, 0))]).m('#FFF6E4')
    w = clock(.5, CORAL, -25, 85).at(1.15, 2.05, -1.42) + glassw(.6, .5, '#101542', '#3B3F98', glow=.75).at(-1.25, 1.98, -1.45) + (ball(.15).at(-1.4, 2.12, -1.44) + ball(.025).at(-.95, 2.25, -1.4) + ball(.02).at(-1.05, 1.8, -1.4)).m('#FFF1B8', glow=.9)
    return floor('#4A3C78') + wall('#54509C', -1.6) + e + d + w, dict(look=(.05, 1.22, 0), span=2.5, yaw=3, pitch=10, tint='#8A8ACB', lamps=[((.72, 1.5, .3), '#FFC98A', 5., 1.1)])
@scene
def card_exampromo():
    bk = book(.62, .13, .42, CORAL) + book(.56, .11, .4, TEAL).rot(0, 9, 0).at(.03, .26, 0) + book(.6, .12, .4, GOLD).rot(0, -7, 0).at(-.02, .48, 0) + book(.5, .1, .36, VIOLET).rot(0, 5, 0).at(0, .72, 0)
    ph = (phone(SKY) + face('happy')).sc(1.12).at(.62, .64, .2) + gradcap().sc(1.0).rot(-6, 0, -6).at(.6, 1.26, .2) + tag(.27, .2, GOLD).rot(0, -8, -14).at(1.2, .55, .5) + tube([(.86, .98, .2), (.95, .8, .4), (.9, .62, .5)], .014).m(CREAM)
    pc = pencil(.7, LIME).rot(0, 22, 0).at(-.35, .055, .85) + box(.13, .07, .09, .03).rot(0, -20, 0).at(.5, .07, 1.0).m(PINK)
    return floor('#3C8F6A') + wall('#2C6E63', -1.5) + bk.at(-.6, 0, 0) + mug(CORAL).at(-.62, .92, 0) + many(*[pencil(.22, c).rot(0, 0, 70 + i * 14).at(-.68 + i * .06, 1.35, 0) for i, c in enumerate((GOLD, SKY, PINK))]) + ph + pc, dict(look=(.05, .85, 0), span=2.35, yaw=8, pitch=14)
@scene
def card_radiojingle():
    g = mic().sc(1.15).at(-.1, 0, 0) + headphones(CORAL).sc(1.15).rot(-12, 14, 0).at(-1.15, .24, .2) + (phone(GOLD) + face('happy')).rot(-8, -14, 0).sc(.85).at(.95, .49, .3)
    n = note(TEAL).at(.75, 1.6, -.2) + note(PINK, True).sc(.9).at(1.4, 1.3, -.3) + note(GOLD).rot(0, 0, -10).at(-.95, 1.6, -.3)
    foam = many(*[box(.23, .23, .05, .05).at(-3.6 + i * .5, .3 + j * .5, -1.47) for i in range(15) for j in range(7)]).m('#7F4FC4', rough=.95)
    air = box(.42, .15, .06, .05).at(-.1, 2.28, -1.3).m('#FF3E3E', glow=.7) + box(.47, .2, .05, .05).at(-.1, 2.28, -1.36).m(INK)
    return floor('#C97A46', planks(.6)) + wall('#6B3FAE', -1.5) + foam + g + n + air, dict(look=(0, 1.16, 0), span=2.65, yaw=3, pitch=9, lamps=[((0, 1.9, -1.), '#FF5A5A', 1.6, .8)])
@scene
def card_lostphone():
    t = rtable(1.05, .8, '#FFF0DC', '#B0563C').at(-.1, 0, 0); ph = (phone(VIOLET) + face('sad')).rot(-14, 6, 0).sc(.82).at(-.28, 1.27, .05)
    cup = mug(CORAL).sc(1.1).at(-.88, .8, .28) + cyl(.24, .02, .015).at(-.86, .81, .28).m('#FFFFFF') + chair(TEAL).rot(0, 60, 0).sc(1.2).at(-1.65, 0, -.5) + chair(TEAL).rot(0, -55, 0).sc(1.2).at(1.5, 0, -.8)
    back = glassw(.9, .75, '#6FB9FF', '#FFE2B8', .55).at(-1.0, 2.0, -1.5) + flower(PINK, .5).at(.45, .8, -.42) + cyl(.08, .13, .04).at(.45, .92, -.42).m(SKY)
    return floor('#C8794E', tiles(.55, '#E8B98A')) + wall('#E07F62', -1.6, skirt='#8E3F3A') + t + ph + cup + back + hand('#8D5A3C', GOLD, 1.6).rot(72, 0, 0).rot(0, -10, 10).sc(1.35).at(.16, 1.3, .3), dict(look=(0, 1.32, 0), span=2.35, yaw=3, pitch=13)
@scene
def card_cellsale():
    cr = lambda n: (box(.5, .22, .34, .03).at(0, .22, 0).m('#C98647', rough=.8) + many(*[box(.51, .03, .35, .02).at(0, .1 + i * .2, 0) for i in range(2)]).m(WOOD2) + many(*[battery('#3F8CF5', .3, .115).at(-.34 + i * .225, .3, -.17 + j * .2) for i in range(4) for j in range(3)]))
    st = box(1.5, .36, .45, .04).at(0, .36, 0).m('#A3552F', rough=.7) + box(1.58, .05, .52, .04).at(0, .74, 0).m('#E9A35E') + many(*[cap((s * 1.42, .7, -.3), (s * 1.42, 2.35, -.3), .05) for s in (-1, 1)]).m(CREAM) + awning(1.65, .42, CORAL, n=10).at(0, 2.3, .05)
    big = (cut(prism([(-.5, .34), (-.78, 0), (-.5, -.34), (.6, -.34), (.6, .34)], .05, .03), cyl(.05, .3).rot(90).at(-.56, 0, 0)).m(GOLD, rough=.45) + ring(.055, .02).rot(90).at(-.56, 0, .05).m('#E9EDF5', metal=.6, rough=.25) + arrow(CORAL, .3, .085).at(.08, -.02, .11)).rot(0, 0, -6).at(-.35, .44, .66)
    return floor('#5B7BC0') + wall('#7FB4E8', -2.2) + many(house(.7, 2.6, .4, '#F2A65E').at(-2.2, 0, -1.9), house(.7, 2.2, .4, '#E8788A').at(2.3, 0, -1.9)) + st + cr(1).at(-.92, .78, .05) + cr(1).at(.14, .78, .05) + person('#C98A5E', '#2B2024', LIME, style='cap', hat=CORAL, mood='happy', L=(-.55, .95, .3), R=(.6, 1.5, .2)).sc(.86).at(.98, .3, -.42) + big, dict(look=(0, 1.25, 0), span=2.85, yaw=6, pitch=9)
@scene
def card_pocketgame():
    ph = smooth(.05, box(.46, .85, .13, .13), cap((.33, .8, -.03), (.33, 1.08, -.03), .06)).m(CORAL, rough=.32) + box(.36, .42, .03, .05).at(0, .3, .115).m('#231F36') + box(.31, .37, .03, .03).at(0, .3, .125).m('#C9F5A8', glow=.55) + pixmaze(.27).at(0, .3, .16)
    ph += (egg(.12, .06, .04).at(0, -.24, .14) + many(*[egg(.075, .05, .04).at((i - 1) * .22, -.44 - j * .14, .14) for i in range(3) for j in range(3)])).m('#FFF6EE')
    k1 = person('#8D5A3C', '#15121A', GOLD, '#3F6FD0', style='curly', mood='happy', L=(-.5, .6, .3), R=(.62, 1.0, .3), tilt=-10, look=32).sc(.98).at(-1.12, -.22, -.12); k2 = person('#F2C9A8', '#C8612F', TEAL, '#7A3F8E', style='tail', mood='wow', L=(-.6, .95, .3), R=(.5, 1.5, .1), tilt=10, look=-32).sc(.94).at(1.14, -.2, -.12)
    return floor('#6A4AC0') + wall('#4636A0', -1.6) + ph.rot(-4).at(0, .87, .15) + k1 + k2 + confetti(14, (-1.9, 1.7, -1.2), (1.9, 2.4, -.8), 4, .06), dict(look=(0, 1.08, 0), span=2.45, yaw=2, pitch=8, lamps=[((0, 1.4, .8), '#D8FFB8', 1.2, .8)])
@scene
def card_olderhands():
    p = person('#E3B08F', '#E9E6F2', PINK, style='bun', glasses=True, mood='smile', L=(-.3, .82, .56), R=(.3, .82, .56), nod=4, bend=.3).at(0, -.04, -.35).sc(1.08)
    ph = phone(GOLD, big=True).sc(.82).rot(-14).at(0, .74, .68)
    fg = many(*[cap((s * .34, .58 + i * .095, .7), (s * .21, .6 + i * .095, .8), .048) for s in (-1, 1) for i in range(4)]).m('#E3B08F', rough=.55)
    ch = smooth(.2, box(.95, .85, .16, .16).at(0, .85, -.85), box(.18, .35, .5, .15).at(-.95, .5, -.4), box(.18, .35, .5, .15).at(.95, .5, -.4)).m('#2F9C8E', rough=.85)
    return floor('#B5653F') + wall('#E8A25C', -1.7, stripes(.3, '#EDB06E')) + ch + p + ph + fg + plant().sc(1.1).at(1.75, 0, -1.) + (lamppost(1.5, WOOD2)).at(-1.7, 0, -1.1), dict(look=(0, 1.12, 0), span=2.55, yaw=4, pitch=7)
@scene
def card_filmcrew():
    cam = box(.42, .28, .2, .06).at(0, 1.3, 0).m('#3A3F63', rough=.4) + many(*[cyl(.24, .07, .03).rot(90).at(x, 1.78, 0) for x in (-.24, .26)]).m('#525A8C', rough=.4) + many(*[cyl(.07, .09, .02).rot(90).at(x, 1.78, 0) for x in (-.24, .26)]).m(GOLD) + cone(.2, .12, .16, .03).rot(0, 0, 90).at(.56, 1.3, 0).m(INK) + cyl(.15, .02, .01).rot(0, 0, 90).at(.71, 1.3, 0).m('#7FD0FF', glow=.3, rough=.08) + ball(.045).at(-.25, 1.42, .2).m('#FF3E3E', glow=.8)
    cam += many(*[cap((0, 1.02, 0), (np.cos(a) * .5, .02, np.sin(a) * .5), .045) for a in (.4, 2.5, 4.6)]).m(CREAM) + cyl(.12, .05, .02).at(0, 1.02, 0).m(CREAM)
    ph = stool(CORAL).sc(1.2).at(1.0, 0, 0) + (phone(TEAL) + face('happy')).rot(0, -24, 0).sc(.85).at(1.0, 1.2, 0)
    cl = (box(.38, .24, .03, .03).m('#2B2F4A') + many(*[box(.09, .05, .035, .012).at(-.28 + i * .19, .2, .005) for i in range(4)]).m('#FFF6EE') + (box(.38, .05, .03, .02) + G()).at(.0, .06, 0).rot(0, 0, 20).at(-.02, .32, 0).m('#FFF6EE') + many(*[box(.24, .014, .02, .01).at(-.04, -.02 - i * .09, .03) for i in range(2)]).m('#8E97C8')).rot(-14, 12, 0).at(.12, .27, .5)
    sp = cap((1.75, 0, -.6), (1.75, 2.2, -.6), .05).m(INK) + cone(.3, .14, .2, .04).rot(0, 0, -52).rot(0, 30, 0).at(1.62, 2.28, -.45).m(INK) + ball(.18).at(1.5, 2.17, -.35).m('#FFF1B8', glow=.95)
    return floor('#8E4A68') + wall('#5A2F6E', -1.7) + cam.rot(0, -8, 0).at(-.8, 0, -.1).sc(1.05) + ph + cl + sp, dict(look=(.1, 1.18, 0), span=2.6, yaw=2, pitch=10, beams=[((1.5, 2.2, -.35), (.95, .4, .1), .14, .6, '#FFE3A0', .5)], lamps=[((1.35, 2.2, .1), '#FFE0A0', 3, 1.)])
@scene
def card_joboffer():
    e = person('#9A623F', '#241A1C', CREAM, style='band', mood='wow', apron=TEAL, L=(-.5, 1.35, .3), R=(.5, 1.3, .35), look=30).at(-.95, 0, .1)
    fr = (box(.09, 1.25, .16, .04).at(-.62, 1.25, 0) + box(.09, 1.25, .16, .04).at(.62, 1.25, 0) + box(.71, .09, .16, .04).at(0, 2.5, 0)).m(CREAM)
    out = box(.55, 1.22, .02, .01).at(0, 1.22, -.12).m(mat('#FFB45E', glow=.75, paint=fade('#FFE8B0', 1, -1, 1)))
    leaf = (box(.5, 1.2, .05, .03).at(.52, 1.2, 0).m('#3E8FA8', rough=.45) + many(*[box(.32, .38, .03, .03).at(.52, y, .04) for y in (.65, 1.7)]).m('#4FA6C0') + ball(.06).at(.9, 1.15, .1).m(GOLD, metal=.5, rough=.3)).rot(0, -22, 0).at(.62, 0, .1)
    d = (fr + out + leaf).at(.75, 0, -1.2)
    arm = person('#E8B48E', '#5A2E1E', '#33358A', '#2A2C70', style='short', mood='happy', L=(-.62, 1.2, .62), R=(.36, .6, .1), look=-24, tilt=4).at(.92, 0, -.95) + prism([(-.09, .1), (.09, .1), (0, -.22)], .03, .02).rot(-14).at(.9, 1.0, -.73).m(CORAL)
    env = envelope('#F2B02E', CORAL).sc(.6).rot(0, 16, -8).at(.08, 1.36, -.16)
    return floor('#B56A48', planks(.5)) + wall('#7B4FA6', -1.4, skirt=CREAM) + e + d + arm + env + many(*[spark(.1).at(x, y, .1) for x, y in ((-.35, 1.85), (.42, 1.9), (.02, 2.02))]) + (whiteboard(.55, .4) + sketch(.55, .4)).at(-1.75, 1.85, -1.35), dict(look=(.1, 1.22, 0), span=2.55, yaw=2, pitch=9, lamps=[((.6, 1.6, .5), '#FFD070', 1.6, .7)])
@scene
def card_tunecraze():
    a = dancer(CORAL, L=(-.55, 1.6, .1), R=(.6, 1.5, .1), fl=(-.35, .0, 0), fr=(.32, .22, .1), tilt=8).at(0, .06, .2).sc(1.08); b = dancer(TEAL, '#FFF1A8', L=(-.65, .75, .1), R=(.55, 1.6, .1), fl=(-.4, .25, 0), fr=(.2, 0, 0), tilt=-9).at(-1.12, 0, -.25); c = dancer(GOLD, '#FFD0E4', L=(-.5, 1.6, .1), R=(.65, .7, .1), fl=(-.2, 0, 0), fr=(.42, .2, .05), tilt=10).at(1.14, 0, -.25)
    n = note(PINK, True).at(-.6, 2.0, -.3) + note(LIME).at(.6, 1.95, -.2) + note(SKY).at(-1.75, 1.5, -.4) + note(CORAL).at(1.78, 1.55, -.4)
    st = many(house(.8, 2.9, .4, '#F08A5E', aw=TEAL).at(-1.9, 0, -2), house(.75, 2.3, .4, '#F2C04E', aw=CORAL).at(-.2, 0, -2.1), house(.8, 3.0, .4, '#D86FA0', aw=GOLD).at(1.6, 0, -2))
    return floor('#6B63B8') + (box(14, .06, .5, .04).at(0, .02, -1.5)).m('#A9A2E0') + st + a + b + c + n, dict(look=(0, 1.28, 0), span=2.95, yaw=2, pitch=9, sky=skyfn('#4FA0F0', '#FFD9A8'))
@scene
def card_partsjam():
    cs = [CORAL, TEAL, GOLD, SKY, VIOLET, LIME, PINK, '#F08A3E']; st = many(*[container(cs[(i * 3 + j * 5 + i * j) % 8]).at(-1.75 + i * 1.26, .54 * j, -.6 + .1 * (j % 2)) for i, h in enumerate((2, 3, 1)) for j in range(h)])
    cr = many(*[cap((x, 0, z), (x * .75, 2.35, z), .06) for x in (-.4, .4) for z in (-.25, .25)]).at(1.55, 0, -1.3) + box(1.75, .08, .16, .04).at(.75, 2.4, -1.3) + box(.3, .2, .24, .06).at(1.6, 2.62, -1.3) + tube([(1.6, 2.9, -1.3), (-.7, 2.48, -1.3)], .03)
    hk = tube([(-.45, 2.35, -1.3), (-.45, 2.02, -.7)], .022).m(INK) + container(CORAL).sc(.9).rot(0, 0, -7).at(-.45, 1.55, -.6)
    sea = box(14, .1, 3, .01).at(0, -.25, -4.8).m(mat('#2F8FD0', rough=.25)); ship = (prism([(-1.3, .5), (1.4, .5), (1.1, -.1), (-1.0, -.1)], .35, .08).at(0, .1, 0).m('#C23B4E') + box(.3, .4, .25, .05).at(.8, .95, 0).m(CREAM)).at(-1.6, 0, -3.4)
    return box(14, .2, 2.9, .03).at(0, -.2, .9).m('#8D92B8', rough=.8) + sea + ship + st + cr.m(GOLD, rough=.4) + hk + van('#F4F1EC', CORAL).sc(.78).at(.95, 0, .55) + cloud(.6).at(1.6, 3.3, -3.5), dict(look=(.05, 1.4, 0), span=3.6, yaw=10, pitch=12, sky=skyfn('#4C9BE8', '#CFEFFF'))
@scene
def card_coldtest():
    ice = cut(box(.62, .88, .34, .1), box(.44, .7, .5, .1).at(0, .02, .3)).m('#8FD4FF', rough=.12, spec=1, glow=.12) + many(*[cone(.07, .005, .12, .004).rot(180).at(x, -.9 + y, z) for x, y, z in ()] or [G()])
    ph = (phone(CORAL, '#9FD8FF') + face('sad')).sc(.98).at(0, 0, .0); fr = many(*[cone(.005, .055, l, .004).at(x, .7 - l, .3) for x, l in ((-.36, .16), (-.22, .1), (.2, .13), (.34, .19))]).m('#D6F0FF', rough=.1, spec=1, glow=.15)
    p = person('#D9A07A', '#4A2E24', '#F07A2E', '#33406E', style='scarf', hat='#F07A2E', mood='wow', L=(-.42, 1.0, .35), R=(.42, .98, .35)).sc(1.0).at(-1.28, 0, -.15) + (ring(.36, .085).rot(84).at(-1.28, 1.47, .1)).m('#FFF1DC', rough=1)
    sn = many(*[egg(.9, .16, .6).at(x, 0, z) for x, z in ((-1.4, -1), (.4, -1.1), (1.7, -.7), (0, .8), (1.3, .9), (-1.6, .9))]).m('#F4F8FF', rough=.9); fl = confetti(46, (-2.4, .3, -1.1), (2.4, 2.8, .9), 5, .045, ('#FFFFFF',))
    return floor('#DCEBFF') + wall('#5FA8E0', -1.7) + sn + (ice + ph + fr).rot(0, 0, 0).at(0, .98, .1) + p + thermometer(.22).sc(1.15).at(1.25, .12, .05) + fl, dict(look=(0, 1.08, 0), span=2.5, yaw=6, pitch=10)
@scene
def card_colourtalk():
    a = (phone('#8E90A3', '#A9B0BC', keys='#C9CBD8') + face('smile', '#565B6B')).sc(1.05).rot(0, 12, 0).at(-.95, .6, 0)
    b = phone(VIOLET, keys='#FFF6EE').sc(1.05) + box(.236, .173, .02, .02).at(0, .273, .125).m(mat('#FFFFFF', glow=.75, paint=iris(CORAL, GOLD, TEAL, '#4F8BFF')))
    halo = many(*[ball(.075 + .02 * (i % 3)).at(.62 + np.cos(t) * (.85 + .1 * (i % 2)), .78 + np.sin(t) * (.95 + .1 * (i % 2)), -.3).m([CORAL, GOLD, LIME, TEAL, SKY, VIOLET, PINK][i % 7], glow=.45, rough=.25) for i, t in enumerate(np.linspace(-.35, np.pi + .35, 14))])
    return floor('#4C3FA6') + wall('#372E86', -1.6) + a + b.rot(0, -12, 0).at(.62, .6, 0) + halo, dict(look=(-.05, .86, 0), span=2.35, yaw=0, pitch=11, lamps=[((.7, 1.3, .8), '#FFC8F0', 1.6, .8)])
@scene
def card_museumshelf():
    pl = box(.5, .5, .5, .05).at(0, .5, 0).m('#F3EBDD', rough=.5) + box(.58, .06, .58, .03).at(0, 1.03, 0).m('#FFFFFF', rough=.4) + egg(.44, .12, .4).at(0, 1.13, 0).m('#D92E48', rough=.8) + many(*[ball(.055).at(x * .38, 1.12, z * .34) for x in (-1, 1) for z in (-1, 1)]).m(GOLD, metal=.5, rough=.3) + box(.22, .1, .02, .02).at(0, .6, .51).m(GOLD, metal=.5, rough=.3)
    old = smooth(.05, box(.26, .42, .15, .1), cap((.17, .36, -.03), (.17, .82, -.03), .04)).m('#5D6B7E', rough=.5) + box(.17, .09, .03, .02).at(0, .2, .14).m('#C9E08A', glow=.45) + many(*[box(.045, .035, .03, .015).at((i - 1) * .13, .02 - j * .1, .15) for i in range(3) for j in range(4)]).m('#F0E8D8')
    po = lambda x: cyl(.17, .04, .03).at(x, .04, .95).m(GOLD, metal=.5, rough=.3) + cap((x, .05, .95), (x, .85, .95), .04).m(GOLD, metal=.5, rough=.3) + ball(.08).at(x, .92, .95).m(GOLD, metal=.5, rough=.3)
    rope = lambda a, b: tube([(a + (b - a) * k, .82 - .9 * k * (1 - k), .95) for k in np.linspace(0, 1, 9)], .05).m('#C22A4A', rough=.8)
    fr = many(*[(box(.42, .5, .04, .03).m(GOLD, rough=.3, metal=.4) + box(.34, .42, .03, .01).at(0, 0, .03).m(c)).at(x, 1.8, -1.42) for x, c in ((-1.6, '#4C9BB8'), (1.6, '#D88A5E'))])
    return floor('#8A5A4A', tiles(.6, '#9C6A56')) + wall('#8E2F4A', -1.5, skirt='#F3EBDD') + pl + old.rot(-6, 10, 0).at(0, 1.66, 0) + po(-1.05) + po(1.05) + rope(-1.05, 1.05) + rope(-3, -1.05) + rope(1.05, 3) + fr, dict(look=(0, 1.2, 0), span=2.6, yaw=3, pitch=9, beams=[((0, 3.6, .3), (0, .9, 0), .15, .75, '#FFE9B8', .55)], lamps=[((0, 2.9, .6), '#FFE9B8', 2.4, 1.2)])
@scene
def card_takeback():
    b = openbox(.85, .36, .55).at(0, 0, 0); ph = G()
    for i, (c, x, r, z) in enumerate([('#7C88A8', -.55, 14, -.1), ('#C98B4E', -.22, -8, .05), ('#5FA08C', .12, 10, -.15), ('#B0647E', .42, -14, .08), ('#8E7FC0', .62, -24, -.18)]): ph += phone(c, '#8FA39A', dead=True).sc(.8).rot(0, 0, r).at(x, .82 + (i % 2) * .1, z)
    return floor('#3F9E72') + wall('#2F7F66', -1.6) + b + ph + roundarrow(.92, .105, '#8BE04E').at(0, 1.16, -.62) + plant().sc(.8).at(1.65, 0, -.5) + plant(pot=GOLD).sc(.7).at(-1.65, 0, -.5), dict(look=(0, 1.08, 0), span=2.55, yaw=2, pitch=11)
@scene
def card_badchargers():
    so = box(.42, .42, .05, .06).at(0, 0, 0).m('#FFFFFF', rough=.4) + (cyl(.05, .03, .01).rot(90).at(-.13, 0, .04) + cyl(.05, .03, .01).rot(90).at(.13, 0, .04)).m(INK)
    ch = smooth(.05, box(.24, .3, .2, .07), box(.12, .1, .12, .04).at(0, -.3, 0)).m('#3A3450', rough=.4) + box(.12, .04, .02, .02).at(0, .1, .2).m('#FF5A2E', glow=.95) + tube([(0, -.38, 0), (.05, -.75, .15), (.35, -1.05, .45), (.85, -1.12, .7), (1.25, -1.14, .5)], .035).m(INK)
    sm = smoke(4, 0, .45, .05, '#8A84A8', .1); fl = many(*[spark(.16 + .05 * (i % 2), c, .95).rot(0, 0, i * 25).at(x, y, .28) for i, (x, y, c) in enumerate(((-.32, .22, '#FFC23E'), (.34, .3, '#FF7A2E'), (.36, -.12, '#FFE27A'), (-.36, -.16, '#FF7A2E')))])
    bk = cut(cone(.26, .38, .3, .03).at(0, .3, 0), cone(.2, .34, .3, .02).at(0, .4, 0)).m(CORAL, rough=.35) + smooth(.05, cyl(.34, .03, .02).at(0, .5, 0), egg(.28, .16, .28).at(0, .52, 0)).m('#F2CF8E', rough=1) + arc(.36, .025, 88).at(0, .56, .0).m('#C9D3E8', metal=.5)
    return floor('#C98A56', planks(.55)) + wall('#3E86A8', -.6, skirt=CREAM) + (so + ch.at(0, 0, .24) + fl.at(0, 0, .22) + sm.at(0, 0, .26)).at(-.2, 1.16, -.52) + bk.sc(1.05).at(-1.2, 0, .3) + (phone(GOLD, '#FFB0A0') + face('sad')).rot(-6, -14, 0).sc(.72).at(1.18, .42, .1), dict(look=(0, 1.14, 0), span=2.55, yaw=5, pitch=10, lamps=[((-.2, 1.3, .3), '#FF8A3E', 2.4, .55)])


# ---- backdrops (960 x 432): calm at the left and top, objects at the bottom right -----------------------------------
@scene
def bg_bench():
    b = box(6, .12, 1.0, .06).at(0, -.12, 0).m('#1F8F8A', rough=.5) + box(6, .05, .06, .03).at(0, -.14, 1.0).m('#FFB02E') + box(6, 1.5, .8, .05).at(0, -1.8, .0).m('#0F5C62')
    t = toolbox().sc(1.35).at(2.35, 0, -.35) + iron(GOLD).sc(1.45).at(1.42, 0, -.1) + lamp(CORAL).sc(1.5).rot(0, 180, 0).at(3.05, 0, .05) + mug(PINK).sc(1.3).at(.78, 0, .3) + flask(TEAL, .8).at(.35, 0, -.5) + phone(SKY).rot(-78, 0, 0).rot(0, 28, 0).sc(.8).at(1.75, .1, .6) + pencil(.45, LIME).rot(0, 14, 0).at(.35, .05, .72)
    return wall('#17707A', -1.05) + b + t + tools_wall().sc(1.0).at(1.55, 1.75, -1.0), dict(look=(.2, .75, 0), span=2.75, yaw=0, pitch=12, lamps=[((2.4, 1.0, .1), '#FFD08A', 2.2, .9)])
@scene
def bg_research():
    sh = lambda y: (box(6, .07, .42, .04).at(0, y - .07, -.6)).m('#7A54D0', rough=.5)
    g = sh(0) + sh(1.35) + flask(VIOLET, 1.15).at(1.0, 0, -.45) + flask('#2FD3C0', .85).at(1.75, 0, -.35) + coil().sc(1.15).at(2.45, 0, -.5) + flask(PINK, 1.05).at(3.2, 0, -.45) + tubes3().sc(1.2).at(.05, 0, -.45) + tubes3((GOLD, LIME, CORAL)).sc(1.1).at(2.9, 1.35, -.5) + flask(GOLD, .8).at(2.1, 1.35, -.5) + many(*[book(.36, .07, .3, c).rot(0, 0, 90).at(1.0 + i * .17, 1.71, -.55) for i, c in enumerate((CORAL, SKY, LIME, PINK))])
    return wall('#4F33A8', -1.05, planks(1.4, 0, .02, .85)) + box(6, 1.4, .7, .05).at(0, -1.55, -.4).m('#3A2580') + g, dict(look=(.25, .95, 0), span=2.95, yaw=0, pitch=9, lamps=[((1.0, .5, .3), '#B08CFF', 1.6, .7), ((3.0, .5, .3), '#FF8AC0', 1.2, .6)])
@scene
def bg_market():
    cs = [('#3F7FD8', CORAL), ('#5E9BE8', GOLD), ('#3A6CC8', TEAL), ('#6FA8F0', PINK), ('#4C86DC', CORAL)]
    g = many(*[house(.72, 2.5 + .45 * (i % 3), .5, c, aw=a, roof='#24478C').at(-1.2 + i * 1.5, 0, -1.4 + .1 * (i % 2)) for i, (c, a) in enumerate(cs)])
    g += box(14, .06, .75, .04).at(0, .03, -.6).m('#5C82D0') + lamppost(1.6).at(1.0, .06, -.1) + tree(1.5, '#2F9C8E').at(2.2, .06, -.15) + lamppost(1.6).at(3.3, .06, -.1) + bush(.3, '#2F9C8E').at(1.6, .06, .0) + crate(.24, .18, .2).at(2.75, .09, .1) + many(house(.8, 1.7, .4, '#33589E', roof='#24407C', glow=.25).at(-3.0, 0, -1.8))
    return floor('#33559E') + g, dict(look=(.2, 1.15, 0), span=2.9, yaw=-8, pitch=10, sky=skyfn('#2458A8', '#6FA8E8'))
@scene
def bg_products():
    r = lambda: rack(1.25, 3.0, .4, 3, '#F0803E', '#A3452A'); g = G(); rs = np.random.RandomState(4)
    for k, x in enumerate((.05, 2.75)):
        g += r().at(x, 0, -1.0)
        for j in range(3):
            for i in range(3):
                if (i, j, k) in ((1, 2, 0), (0, 1, 1)): continue
                w = .24 + .08 * rs.rand(); g += crate(w, .22 + .1 * rs.rand(), .26, ('#D08A4A', '#C47A40', '#DD9A58')[rs.randint(3)], (PINK, TEAL, GOLD)[(i + j + k) % 3]).at(x - .78 + i * .78, j * 1.0 + .04, -.95)
    return floor('#A34E2E') + wall('#8E4028', -1.6, planks(.8, 0, .03, .85)) + g + crate(.45, .34, .4).at(1.55, 0, .35) + crate(.32, .24, .3, tape=TEAL).rot(0, 20, 0).at(1.5, .68, .3) + crate(.36, .28, .34, tape=GOLD).rot(0, -14, 0).at(2.6, 0, .55), dict(look=(.0, 1.25, 0), span=3.0, yaw=-6, pitch=10)
@scene
def bg_deals():
    g = rtable(.8, .75, '#FFE3D0', '#8E3F6A').at(1.75, 0, 0) + chair('#FF7DB0').sc(1.35).rot(0, 55, 0).at(.6, 0, -.05) + chair('#FFB84E').sc(1.35).rot(0, -55, 0).at(2.95, 0, -.1) + telephone().sc(.75).at(1.6, .75, .1) + envelope().sc(.42).rot(-80).rot(0, 20, 0).at(2.15, .8, .35) + plant(pot=GOLD).sc(1.4).at(3.55, 0, -1.0)
    return floor('#B0486E') + wall('#C2527E', -1.6, stripes(.45, '#CB5E88'), skirt='#FFD9C8') + rug(1.7, '#FF8FB0', '#FFC9B0').at(1.75, 0, 0) + g + glassw(.7, .55, '#8E6FE0', '#FFB08A', .5).at(1.7, 2.0, -1.55) + (box(.35, .42, .04, .03).m(GOLD) + box(.28, .35, .03, .01).at(0, 0, .03).m('#7A54D0')).at(.35, 2.0, -1.55), dict(look=(.2, 1.1, 0), span=2.95, yaw=0, pitch=11)
@scene
def bg_company():
    d = lambda c, s: table(.7, .72, .36, '#E8B06A', '#5B7A4A') + monitor(scr=s).sc(.8).at(-.12, .72, -.05) + mug(c).sc(.7).at(.42, .72, .12) + chair(c).sc(1.1).rot(0, 180, 0).at(0, 0, .75)
    g = d(CORAL, SKY).at(.75, 0, -.5) + d(GOLD, LIME).at(2.55, 0, -.5) + plant(pot=CORAL).sc(1.5).at(3.65, 0, -.7) + plant(pot=TEAL, c='#3FB85A').sc(1.2).at(1.65, 0, -1.1) + plant(pot=GOLD).sc(1.0).at(-.35, 0, -1.0) + bulb(GOLD, 1.6).at(1.65, 2.25, -.4) + bulb(CORAL, 1.6).at(3.1, 2.35, -.4)
    return floor('#4E8F4A', planks(.7, 0, .05, .8)) + wall('#3F8A54', -1.6, skirt='#D8F0B8') + g + glassw(.95, .6, '#5FB8F0', '#D8F5C8', .5).at(1.65, 1.9, -1.55), dict(look=(.2, 1.12, 0), span=2.95, yaw=-3, pitch=11)
@scene
def bg_money():
    dr = cyl(1.05, .12, .06).rot(90).m('#E0A028', rough=.35, metal=.35) + ring(.95, .07).rot(90).at(0, 0, .12).m('#FFD968', rough=.3, metal=.4) + many(*[ball(.07).at(x, y, .14) for x, y in around(12, .78)]).m('#B9791A', rough=.35, metal=.4) + (many(*[cap((0, 0, .24), (x, y, .24), .05) for x, y in around(5, .42, .3)]) + ring(.42, .055).rot(90).at(0, 0, .24) + ball(.13).at(0, 0, .24)).m('#FFF0C0', rough=.25, metal=.4)
    st = many(*[coins(n, .24, i).sc(1.15).at(x, 0, z) for i, (x, z, n) in enumerate(((.55, .1, 4), (1.1, -.1, 8), (1.65, .15, 5), (3.05, -.05, 9), (3.6, .15, 6), (2.55, .35, 3), (2.1, .6, 2), (1.35, .65, 3), (3.15, .6, 4)))])
    return floor('#8A6420') + wall('#A87B22', -1.2, tiles(1.0, '#B4862A', (0, 1))) + dr.at(2.2, 1.45, -1.05) + st + coin(.24).rot(70, 20, 0).at(.15, .22, .75), dict(look=(.2, 1.05, 0), span=2.8, yaw=0, pitch=11)
@scene
def bg_sheet():
    bp = lambda: blueprint(.8, .55, .12).rot(-90); g = bp().rot(0, 14, 0).at(1.5, .02, -.1) + bp().rot(0, -12, 0).at(2.75, .035, .35)
    g += cyl(.11, .6, .04).rot(0, 0, 90).rot(0, 30, 0).at(1.05, .12, .85).m('#4C6BE8') + pencil(.42, GOLD).rot(0, 40, 0).at(2.1, .09, .35) + (prism([(0, 0), (.62, 0), (0, .62)], .03, .015).m('#FFB84E', rough=.3)).rot(-90, 20, 0).at(2.7, .08, -.25) + mug(CORAL).sc(1.2).at(3.2, 0, -.75) + box(.13, .07, .09, .03).at(2.0, .08, .95).m(PINK)
    return floor('#3D3A8C', planks(1.1, 0, .03, .8)) + g, dict(look=(.2, 0, 0), span=2.6, yaw=0, pitch=48)


# ---- rooms (1280 x 576) -------------------------------------------------------------------------------------------
def spots(n, **k): SPOTS[n] = k
@scene
def room_garage():
    b = table(1.25, .85, .5, '#2FA79A', '#8A4F2A').at(-1.35, 0, -.65) + bench_stuff().at(-1.35, .85, -.65)
    sh = shelf(1.05, .06, .24, '#F0A050').at(-1.3, 2.3, -1.4); wb = (whiteboard(.62, .46) + sketch(.62, .46)).at(-3.05, 1.72, -1.55)
    tel = table(.42, .72, .34, '#FFD27A', '#B5653F').at(.42, 0, -.75) + telephone().sc(.72).at(.42, .72, -.72)
    win = glassw(.42, .42, '#6A4FC0', '#FFB06A', .75).at(.42, 2.05, -1.55); dr = rollerdoor(.78, 1.95, '#FF7F4E', frame='#FFF0DC').at(1.98, 0, -1.55)
    ex = crate(.36, .27, .32).at(3.25, 0, -.95) + crate(.26, .2, .24, tape=TEAL).rot(0, 18, 0).at(3.2, .54, -.95) + plant(pot=SKY).sc(1.15).at(-3.1, 0, -.95) + stool(CORAL).at(-1.2, 0, .3) + tools_wall().sc(.9).at(3.35, 2.0, -1.55) + bulb(TEAL, 2).at(-.35, 2.92, -.4) + rug(1.25, '#FF8A6A', '#FFD9A0').at(.35, 0, .55)
    spots('room_garage', bench=(-1.35, 1.0, -.6), whiteboard=(-3.05, 1.72, -1.5), shelf_left=(-2.23, 2.3, -1.4), shelf_right=(-0.37, 2.3, -1.4), telephone=(.42, .95, -.7), door=(1.98, 1.0, -1.5))
    return floor('#8E6A9E', planks(1.0, 0, .04, .8)) + wall('#E39A6B', -1.6, planks(.55, 1, .03, .82), skirt='#8E4A5A') + b + sh + wb + tel + win + dr + ex, dict(look=(0, 1.42, 0), span=3.35, yaw=0, pitch=10, lamps=[((-.35, 2.65, -.3), '#FFD9A0', 2.4, 1.5), ((-1.75, 1.5, -.4), '#FFD08A', 1.8, .7)])
@scene
def room_workshop():
    b1 = table(1.15, .85, .48, '#E8A04E').at(-1.9, 0, -.7) + bench_stuff(TEAL).at(-1.9, .85, -.7); b2 = table(.95, .85, .48, '#E8A04E').at(.42, 0, -.7) + monitor(scr=TEAL).at(.0, .85, -.75) + flask(PINK, .6).at(.55, .85, -.7) + coil().sc(.6).at(1.0, .85, -.7)
    wn = glassw(.95, .7, '#4AA8F0', '#FFD39A', .6).at(.45, 2.08, -1.55); sh = shelf(1.1, .06, .26, '#FFC26A').at(-1.75, 2.35, -1.38); wb = (whiteboard(.5, .42) + sketch(.5, .42)).at(-3.35, 1.85, -1.55)
    tr = shelf(.62, .05, .22, '#8A4F2A').at(3.15, 2.0, -1.4) + trophy().sc(.6).at(2.85, 2.0, -1.4) + trophy('#C9D3E8').sc(.5).at(3.3, 2.0, -1.4); tel = table(.34, .72, .3, TEAL, '#33406E').at(1.92, 0, -.55) + telephone().sc(.62).at(1.92, .72, -.52)
    d = rollerdoor(.6, 1.6, '#3FA7D8').at(3.05, 0, -1.55)
    ex = plant().sc(1.35).at(-3.35, 0, -.8) + plant(pot=TEAL).sc(1.0).at(-.72, 0, -1.2) + stool(TEAL).at(-1.8, 0, .25) + stool(GOLD).at(.45, 0, .25) + bulb(CORAL, 2).at(-1.6, 3.0, -.4) + bulb(GOLD, 2).at(.9, 3.0, -.4) + crate(.3, .22, .26).at(-3.0, 0, .6) + rug(1.1, TEAL, '#FFE3B0').at(-.6, 0, .8)
    spots('room_workshop', bench=(-1.9, 1.0, -.65), whiteboard=(-3.35, 1.85, -1.5), shelf_left=(-2.73, 2.35, -1.38), shelf_right=(-0.77, 2.35, -1.38), telephone=(1.92, .95, -.5), door=(3.05, .8, -1.5))
    return floor('#B5794E', planks(.8, 0, .06, .75)) + wall('#D9694E', -1.6, bricks('#F0A080', .5, .24, .07), skirt='#7A3F3A') + b1 + b2 + wn + sh + wb + tr + tel + d + ex, dict(look=(0, 1.45, 0), span=3.45, yaw=0, pitch=10, lamps=[((-1.6, 2.7, -.3), '#FFD9A0', 1.8, 1.3), ((.9, 2.7, -.3), '#FFD9A0', 1.8, 1.3)])
@scene
def room_studio():
    ws = many(*[glassw(.55, 1.05, '#4AA4F4', '#FFD9A0', .6).at(x, 1.95, -1.55) for x in (.05, 1.4, 2.75)])
    b = table(1.15, .82, .46, '#FFFFFF', '#5B8FD0').at(-1.75, 0, -.6) + monitor(scr=VIOLET).at(-2.35, .82, -.65) + (phone(GOLD).sc(.4)).rot(-60).at(-1.6, .92, -.4) + iron(CORAL).sc(.7).at(-1.15, .82, -.55) + lamp(TEAL).sc(.8).rot(0, 180, 0).at(-.75, .82, -.65)
    t2 = table(1.0, .82, .46, '#FFFFFF', '#5B8FD0').at(.9, 0, -.6) + telephone().sc(.65).at(.45, .82, -.55) + paper(.2, .28).rot(-90, 15, 0).at(1.1, .84, -.45) + mug(LIME).sc(.7).at(1.6, .82, -.5)
    pr = box(.6, .5, .03, .03).at(-3.3, 1.85, -1.55).m('#33589E') + many(*[phone(c).sc(.3).at(-3.65 + (i % 3) * .35, 2.08 - (i // 3) * .5, -1.48) for i, c in enumerate((CORAL, TEAL, GOLD, PINK, LIME, VIOLET))]); sh = shelf(1.0, .06, .26, '#FF9A4E').at(-1.7, 2.35, -1.38)
    ex = chair('#FF8A3E').sc(1.15).rot(0, 160, 0).at(-1.7, 0, .3) + chair('#FF8A3E').sc(1.15).rot(0, 200, 0).at(.9, 0, .3) + plant(pot='#FFFFFF').sc(1.5).at(3.55, 0, -.75) + bulb('#FFFFFF', 2).at(-1.7, 3.05, -.5) + bulb('#FFFFFF', 2).at(.9, 3.05, -.5) + rug(1.2, '#58B9FF', '#D8F0FF').at(-.4, 0, .75) + plant(pot=CORAL).sc(.95).at(-3.4, 0, -.9)
    dr = box(.5, .95, .05, .04).at(2.75, .0, -5).m(CREAM); door = (box(.46, .8, .05, .04).at(0, .8, 0).m('#FF8A3E', rough=.4) + box(.28, .22, .03, .03).at(0, 1.2, .05).m('#BFE6FF', glow=.4) + ball(.05).at(.32, .75, .09).m(GOLD)).at(2.55, 0, -.0)
    spots('room_studio', bench=(-1.75, .95, -.55), whiteboard=(-3.3, 1.85, -1.5), shelf_left=(-2.58, 2.35, -1.38), shelf_right=(-0.82, 2.35, -1.38), telephone=(.45, 1.05, -.5), door=(2.45, 1.0, -1.5))
    part = box(.58, .95, .06, .03).at(2.55, .95, -1.44).m('#F4F8FF', rough=.5) + door.at(0, 0, -1.33)
    return floor('#B8865E', planks(.6, 0, .05, .85)) + wall('#8FC0EC', -1.6, skirt='#FFFFFF') + ws.at(0, .28, 0) + b + t2 + pr + sh + ex + part, dict(look=(0, 1.45, 0), span=3.45, yaw=0, pitch=10)
@scene
def room_tech():
    bl = box(1.35, .3, .42, .06).at(0, .42, 0).m('#5566B0', rough=.4) + box(1.4, .05, .34, .04).at(0, .76, 0).m('#2B2F4A', rough=.6) + many(*[cyl(.09, .45, .02).rot(90).at(-1.2 + i * .4, .62, 0) for i in range(7)]).m('#C9D3E8', metal=.5, rough=.3) + many(*[phone(c).rot(-90).rot(0, 90, 0).sc(.42).at(-1.0 + i * .5, .87, 0) for i, c in enumerate((CORAL, GOLD, TEAL, PINK, SKY))])
    arm = cyl(.2, .1, .04).at(0, .1, 0).m('#F0A020') + tube([(0, .15, 0), (-.15, .8, 0), (.4, 1.25, .1)], .08).m('#F0A020', rough=.35) + (ball(.12).at(-.15, .8, 0) + ball(.11).at(.4, 1.25, .1)).m('#2B2F4A') + cap((.4, 1.25, .1), (.45, .98, .15), .045).m('#C9D3E8', metal=.6, rough=.3)
    cr = box(1.5, 1.1, .03, .02).at(0, 1.25, -.06).m(mat('#7FE0F0', glow=.45, paint=fade('#D8FAFF', 1, -1, 1))) + (many(*[box(.05, 1.15, .06, .03).at(x, 1.25, 0) for x in (-1.5, -.5, .5, 1.5)]) + box(1.55, .06, .06, .03).at(0, 2.4, 0) + box(1.55, .06, .06, .03).at(0, .12, 0)).m('#FFFFFF', rough=.3) + many(*[person('#C98A5E', '#FFFFFF', '#FFFFFF', '#FFFFFF', style='scarf', hat='#FFFFFF', shoes='#FFFFFF', R=(.4, .9, .3)).sc(.68).at(x, .02, .28) for x in (-.42, .42)])
    b = table(.95, .82, .44, '#F4F7FF', '#6A5AD0').at(-2.75, 0, -.5) + monitor(scr=CORAL).at(-3.2, .82, -.55) + phone(VIOLET).rot(-62).sc(.4).at(-2.6, .92, -.35) + flask(TEAL, .55).at(-2.15, .82, -.55)
    sh = shelf(.95, .06, .26, '#FFB84E').at(-2.7, 2.35, -1.38); wb = (whiteboard(.44, .36) + sketch(.44, .36)).at(-2.75, 1.62, -1.55); tel = table(.36, .75, .32, '#FFB84E', '#6A5AD0').at(1.75, 0, -.45) + telephone().sc(.64).at(1.75, .75, -.42)
    d = box(.55, .95, .05, .06).at(3.05, .95, -1.5).m('#FF8A4E', rough=.35) + box(.35, .3, .03, .04).at(3.05, 1.4, -1.45).m('#D8FAFF', glow=.5) + box(.66, 1.05, .04, .05).at(3.05, .98, -1.55).m('#FFFFFF')
    strips = many(*[box(.9, .03, .1, .03).at(x, 3.1, -1.0) for x in (-2.6, .2, 2.8)]).m('#E8FBFF', glow=.9)
    spots('room_tech', bench=(-2.75, .95, -.45), whiteboard=(-2.75, 1.62, -1.5), shelf_left=(-3.53, 2.35, -1.38), shelf_right=(-1.87, 2.35, -1.38), telephone=(1.75, .98, -.4), door=(3.05, .95, -1.45))
    return floor('#4F6FC8', tiles(1.0, '#587AD4'), rough=.15) + wall('#5B4FB8', -1.6, skirt=TEAL) + cr.at(-.05, 0, -1.4) + bl.at(-.1, 0, .35) + arm.at(-1.3, 0, -.45) + arm.rot(0, 180, 0).at(1.2, 0, -.45) + b + sh + wb + tel + d + strips + plant(pot='#FFFFFF').sc(1.1).at(3.75, 0, -.7), dict(look=(0, 1.45, 0), span=3.45, yaw=0, pitch=10)
@scene
def room_campus():
    gl = box(8, 1.5, .03, .02).at(0, 1.75, -2.6).m(mat('#A8DCF4', glow=.5, paint=fade('#4A98E8', 1, -1.5, 1.5))) + (many(*[box(.06, 1.6, .08, .03).at(-3.15 + i * 1.25, 1.75, -2.5) for i in range(-2, 9)]) + box(8, .07, .08, .03).at(0, 2.3, -2.5)).m('#FFFFFF')
    hills = many(egg(2.2, .8, .2).at(-2.2, .4, -2.52), egg(2.4, .6, .2).at(1.8, .4, -2.5)).m('#6CC86A', rough=.9); gd = box(4.6, .14, .4, .1).at(0, .1, -1.9).m('#8A5A3A') + many(*[(tree(1.75, c) if i % 2 else bush(.42, c)).at(-3.7 + i * .95, .2, -1.9) for i, c in enumerate(('#2F9A4C', '#36A352', '#4DB85A', '#2F9A4C', '#36A352', '#4DB85A', '#2F9A4C', '#36A352', '#2F9A4C'))]) + many(*[flower(c, .3).at(-3.3 + i * .62, .22, -1.55) for i, c in enumerate((PINK, GOLD, CORAL, '#FFFFFF', PINK, GOLD, VIOLET, CORAL, GOLD, PINK, CORAL))])
    st = cyl(1.0, .12, .06).at(0, .12, 0).m('#FF9A4E', rough=.4) + ring(.96, .04).at(0, .22, 0).m('#FFE27A', glow=.6) + (phone(CORAL) + face('happy')).sc(.8).at(0, .69, 0)
    dk = lambda c, s: table(.62, .7, .32, '#FFF6E8', c) + monitor(scr=s).sc(.75).at(-.1, .7, -.05) + chair(c).rot(0, 180, 0).at(0, 0, .55)
    ds = dk(CORAL, TEAL).at(2.05, 0, .1) + dk(VIOLET, GOLD).at(3.45, 0, .1) ; b = table(.95, .82, .44, '#FFB84E', '#8A4F2A').at(-2.8, 0, .1) + bench_stuff(PINK).sc(.78).at(-2.8, .82, .1)
    tel = table(.34, .72, .3, TEAL, '#33406E').at(1.12, 0, -.75) + telephone().sc(.62).at(1.12, .72, -.72); wb = (whiteboard(.46, .36) + sketch(.46, .36)).at(-3.55, 1.7, -1.05) + many(*[cap((-3.55 + s * .35, 0, -1.1), (-3.55 + s * .35, 1.35, -1.1), .035) for s in (-1, 1)]).m('#58B9FF')
    sh = shelf(1.1, .06, .26, '#FF9A4E').at(-1.45, 2.42, -1.3) + many(*[cap((-1.45 + s * .9, 2.4, -1.3), (-1.45 + s * .9, 4.2, -1.3), .02) for s in (-1, 1)]).m('#FFFFFF'); d = (box(.5, .95, .05, .05).at(0, .95, 0).m('#FF7F6E', rough=.35) + box(.3, .3, .03, .04).at(0, 1.35, .05).m('#D8FAFF', glow=.5) + box(.6, 1.05, .04, .05).at(0, .98, -.05).m('#FFFFFF')).at(3.05, 0, -1.25)
    pp = person('#5A3420', '#1a1518', GOLD, style='curly', R=(.5, 1.45, .1), mood='happy').sc(.66).at(-1.5, 0, -.45)
    spots('room_campus', bench=(-2.8, .95, .15), whiteboard=(-3.55, 1.7, -1.0), shelf_left=(-2.43, 2.42, -1.3), shelf_right=(-0.47, 2.42, -1.3), telephone=(1.12, .95, -.7), door=(3.05, .95, -1.2))
    return floor('#BF9464', tiles(.9, '#C9A070'), rough=.4) + gl + hills + gd + st.at(-.15, 0, .1) + ds + b + tel + wb + sh + d + pp + bulb(CORAL, 2).at(.1, 3.05, -.6) + bulb(TEAL, 2).at(2.4, 3.05, -.6), dict(look=(0, 1.42, 0), span=3.5, yaw=0, pitch=10, sky=skyfn('#5FB0F8', '#BFF0FF'))


# ---- stages and set pieces ------------------------------------------------------------------------------------------
@scene
def set_stage_garage():
    spots('set_stage_garage', centre=(0, .22, .1))
    d = rollerdoor(1.75, 2.35, '#F07A3E', n=8).at(0, .22, -1.35); pl = box(1.95, .11, 1.05, .05).at(0, .11, -.1).m('#D08A4A', rough=.5) + box(1.96, .03, 1.06, .02).at(0, .2, -.1).m('#F0B05E', rough=.45)
    b = bunting(-2.9, 0, 2.85, .3, 7).at(0, 0, -1.0) + bunting(0, 2.9, 2.85, .3, 7).at(0, 0, -1.0)
    s = crate(.36, .28, .32).at(-2.75, 0, -.6) + crate(.26, .2, .24, tape=TEAL).at(-2.7, .56, -.6) + speaker().sc(1.1).at(2.6, 0, -.5) + many(*[balloon(c, h).at(x, z, -.75) for c, h, x, z in ((CORAL, .9, -2.2, .4), (GOLD, 1.05, -2.0, .4), (TEAL, .85, 2.25, .9), (PINK, 1.05, 2.45, .9))])
    return floor('#6A4A8E') + wall('#9A4F7E', -1.5, bricks('#B8668E', .5, .24, .06)) + d + pl + b + s, dict(look=(0, 1.3, 0), span=2.95, yaw=0, pitch=9, tint='#C8B0D8', beams=[((-1.6, 4.0, .8), (0, .2, -.1), .1, .95, '#FFE3A0', .9)], lamps=[((-.3, 2.7, .9), '#FFE3A0', 4.5, 1.4)])
@scene
def set_stage_booth():
    spots('set_stage_booth', centre=(0, .16, -.2))
    bo = lambda c, a: box(.62, .45, .3, .05).at(0, .45, 0).m(c, rough=.5) + box(.68, .05, .36, .04).at(0, .92, 0).m('#FFFFFF') + box(.6, .75, .05, .04).at(0, 1.45, -.5).m(c, rough=.6) + awning(.72, .3, a, n=6).at(0, 2.2, -.2) + star(.2, '#FFFFFF', .3).at(0, 1.55, -.42)
    g = many(*[bo(c, a).rot(0, r, 0).at(x, 0, z) for c, a, x, z, r in (('#3F8CF5', '#3F8CF5', -2.55, -.6, 22), ('#F0803E', '#F0803E', 2.55, -.6, -22), ('#8A5BE0', '#8A5BE0', -1.25, -1.6, 8), ('#22B0A0', '#22B0A0', 1.25, -1.6, -8))])
    cp = box(8, .012, .012, .01).at(0, 0, -9).m(CORAL) + box(1.15, .02, 3, .015).at(0, .015, .3).m('#E0485E', rough=.9) + cyl(1.2, .08, .05).at(0, .08, -.2).m('#DDBE98', rough=.4) + ring(1.15, .035).at(0, .15, -.2).m(GOLD, glow=.5)
    li = many(*[bulb(c, 2).at(x, 2.95, -.8) for c, x in ((CORAL, -1.9), (GOLD, -.65), (TEAL, .65), (PINK, 1.9))]) + bunting(-3.4, 3.4, 3.0, .35, 14).at(0, 0, -1.9)
    return floor('#5A6FC0', tiles(.8, '#6379CC'), rough=.4) + wall('#3F4FA0', -2.6) + g + cp + li, dict(look=(0, 1.35, 0), span=3.05, yaw=0, pitch=9)
def curtain(w, h, n, c='#D02A44', sag=.0): return many(*[cyl(w / n * 1.12, h, .03).at(-w + w * 2 * (i + .5) / n, h, .06 * (i % 2)) for i in range(n)]).m(mat(c, rough=.75, paint=fade('#8E1838', 1, h * .3, -h)))
@scene
def set_stage_hall():
    spots('set_stage_hall', centre=(0, .34, .1))
    st = box(3.0, .16, 1.1, .05).at(0, .16, -.3).m('#7A3FC0', rough=.35) + box(3.02, .03, 1.12, .02).at(0, .31, -.3).m('#A46BE8', rough=.3) + many(*[ball(.05).at(-2.8 + i * .4, .17, .82) for i in range(15)]).m('#FFE9A8', glow=.9) + many(*[box(.9, .055, .2, .03).at(0, .055 + i * .11, 1.3 - i * .25) for i in range(2)]).m('#5A2E9E')
    cu = curtain(.75, 1.7, 7).at(-2.75, .3, -.7) + curtain(.75, 1.7, 7).at(2.75, .3, -.7) + many(*[cyl(.42, .05, .03).rot(90).at(-3.2 + i * .8, 3.08, -.6) for i in range(9)]).m('#B8203C', rough=.7) + box(4, .3, .08, .04).at(0, 3.35, -.6).m('#B8203C') + box(4, .04, .1, .03).at(0, 3.08, -.55).m(GOLD, rough=.3, metal=.4)
    sc = box(1.6, .85, .05, .05).at(0, 1.7, -1.3).m(mat('#4A34C0', glow=.4, paint=fade('#B84FB8', 1, .85, -.85)))
    return floor('#2E1C66') + wall('#3A2480', -1.4) + st + cu + sc, dict(look=(0, 1.4, 0), span=3.0, yaw=0, pitch=8, tint='#C0A8E8', beams=[((-2.2, 4.2, .4), (-.1, .3, -.2), .08, .75, '#7FD8FF', .42), ((2.2, 4.2, .4), (.1, .3, -.2), .08, .75, '#FF9AD8', .42), ((0, 4.4, .6), (0, .3, -.2), .08, .8, '#FFE9A8', .35)], lamps=[((0, 2.6, .8), '#FFE3C0', 4, 1.3)])
@scene
def set_awards():
    spots('set_awards', first=(0, 1.25, -.3), second=(-1.35, .95, -.2), third=(1.35, .75, -.2))
    p = lambda h, c, r: cyl(.52, h / 2, .05).at(0, h / 2, 0).m(c, rough=.4) + ring(.5, .045).at(0, h, 0).m(GOLD, rough=.25, metal=.4, glow=.15) + star(.17, r, .3).at(0, h * .5, .54)
    g = p(.95, '#7A4FE0', GOLD).at(0, .3, -.3) + p(.65, '#6A3FC8', '#E4EAF8').at(-1.35, .3, -.2) + p(.45, '#6A3FC8', '#E89A5E').at(1.35, .3, -.2)
    st = cyl(2.5, .08, .05).at(0, .08, -.2).m('#4A2A9E', rough=.3) + cyl(2.2, .07, .05).at(0, .23, -.2).m('#5E38BE', rough=.3) + ring(2.47, .035).at(0, .16, -.2).m('#FFD968', glow=.6)
    bk = many(*[star(.3 + .12 * (i % 2), '#FFC23E', .35).at(x, y, -1.5) for i, (x, y) in enumerate(((-2.6, 2.5), (-1.7, 2.1), (1.7, 2.1), (2.6, 2.5), (-3.2, 1.6), (3.2, 1.6)))]) + (arc(1.55, .07, 88).at(0, 1.3, -1.45) + arc(1.8, .05, 88).at(0, 1.3, -1.45)).m('#FFD968', glow=.5) + curtain(.45, 1.8, 5, '#7A3FD0').at(-3.3, 0, -1) + curtain(.45, 1.8, 5, '#7A3FD0').at(3.3, 0, -1)
    return floor('#24125A') + wall('#3F2292', -1.6) + st + g + bk + confetti(40, (-3, .9, -1.2), (3, 3, -.6), 8, .05), dict(look=(0, 1.42, 0), span=3.05, yaw=0, pitch=9, tint='#D0B8F0', beams=[((-2.4, 4.2, .6), (-1.35, .9, -.2), .06, .5, '#FFE3A0', .6), ((2.4, 4.2, .6), (1.35, .9, -.2), .06, .5, '#FFE3A0', .6), ((0, 4.4, .6), (0, 1.2, -.3), .06, .55, '#FFE9B8', .7)], lamps=[((0, 2.8, 1.0), '#FFE3B0', 3.6, 1.4)])
@scene
def set_plinth():
    return cyl(1.0, .1, .05).at(0, .1, 0).m('#5E3FC0', rough=.35) + cyl(.84, .16, .06).at(0, .34, 0).m('#D2B088', rough=.35) + ring(.84, .05).at(0, .43, 0).m('#FFC23E', rough=.22, metal=.5, glow=.12) + ring(.99, .035).at(0, .19, 0).m('#FFC23E', rough=.25, metal=.4), dict(look=(0, .2, 0), span=1.24, yaw=0, pitch=16, ground=0.)
@scene
def set_curtain():
    w = 2.0; n = 9; g = many(*[cyl(.27 - .012 * i, 1.5, .03).at(-w * .5 - .12 + i * .222, 0, .07 * (i % 2)) for i in range(n)]).m(mat('#D8304A', rough=.7, paint=fade('#8E1838', 1, .2, -1.5)))
    return g + (cap((.85, -1.6, .12), (.85, 1.6, .12), .05) + box(1.75, .07, .32, .05).at(-.85, -.99, .02)).m('#FFC23E', rough=.35, metal=.35), dict(look=(0, 0, 0), span=2.12, yaw=0, pitch=0, fov=8)
@scene
def set_envelope():
    card = box(.5, .3, .02, .02).m('#FFFFFF', rough=.7) + star(.15, GOLD, .2, .03).at(0, .12, .02)
    return envelope(op=True) + card.at(0, .2, -.0 + .0).at(0, .02, 0) + (cyl(.14, .035, .02).rot(90).at(0, -.02, .07).m('#F2A81E', rough=.28, metal=.45) + star(.08, '#FFF3C4', .3, .02).at(0, -.02, .11)), dict(look=(0, .2, 0), span=1.5, yaw=10, pitch=6, fov=10)


# ---- events (640 x 360) -----------------------------------------------------------------------------------------
@scene
def ev_prototype():
    ph = (phone(CORAL) + face('happy')).sc(1.25).at(.35, 1.72, 0) + cyl(.42, .06, .04).at(.35, .9, 0).m('#FFF0DC') + ring(.4, .03).at(.35, .95, 0).m(GOLD, glow=.5)
    sp = many(*[spark(r, c, .9).rot(0, 0, a).at(x, y, z) for x, y, z, r, c, a in ((-.35, 2.2, .1, .16, '#FFE27A', 0), (1.0, 2.35, .1, .2, '#FFE27A', 15), (1.15, 1.5, .2, .13, '#FFC23E', 0), (-.28, 1.45, .2, .11, '#FFC23E', 20), (.95, 1.9, -.2, .09, '#FFFFFF', 0))])
    bn = box(6, .1, .8, .05).at(0, .75, 0).m('#2FA79A', rough=.5) + box(6, .4, .6, .04).at(0, .25, 0).m('#17707A')
    return wall('#7A4A9E', -1.4) + floor('#3A2A5E') + bn + ph + sp + pip('cheer').sc(.98).at(-.92, .86, .12) + iron(SKY).at(1.35, .85, .15) + tools_wall().at(-1.7, 2.1, -1.35) + confetti(26, (-1.9, 1.5, -.9), (2, 2.8, -.4), 3, .06), dict(look=(.05, 1.62, 0), span=2.35, yaw=2, pitch=10, lamps=[((.35, 1.9, 1.0), '#FFE3A0', 1.6, .9)])
@scene
def ev_delivery():
    d = rollerdoor(1.0, 1.9, CORAL, open=.62, n=7).at(1.35, 0, -1.3) + box(1.0, .95, .03, .01).at(1.35, .95, -1.42).m('#FFC27A', glow=.65)
    v = van().sc(1.05).at(-.72, 0, -.25); bx = crate(.3, .23, .27).at(.85, 0, .4) + crate(.26, .2, .24, tape=TEAL).rot(0, 14, 0).at(.88, .46, .38) + crate(.28, .22, .25, tape=GOLD).rot(0, -10, 0).at(1.42, 0, .55)
    p = person('#C98A5E', '#2B2024', SKY, style='cap', hat=SKY, mood='happy', L=(-.3, .95, .45), R=(.3, .95, .45), look=-10).sc(.85).at(1.95, 0, .1) + crate(.26, .19, .2).at(1.95, .74, .52)
    return floor('#6E7FB8') + wall('#E8A070', -1.5, bricks('#F0B890', .5, .24, .05)) + d + v + bx + p, dict(look=(.2, 1.02, 0), span=2.75, yaw=6, pitch=11, lamps=[((1.35, 1.0, -.7), '#FFC27A', 1.6, .8)])
@scene
def ev_clone():
    fr = cut(egg(.78, 1.12, .14), egg(.64, .98, .4)).m(GOLD, rough=.3, metal=.4) + egg(.68, 1.02, .05).at(0, 0, -.06).m(mat('#7FA8D8', rough=.15, glow=.25, paint=fade('#C8E4FF', 1, -.9, .9))) + many(*[ball(.07).at(x * .78, y * 1.12, .03) for x, y in around(12)]).m('#FFD968', metal=.4, rough=.3) + (box(.6, .07, .3, .05).at(0, -1.14, 0)).m(GOLD, rough=.3, metal=.4)
    a = (phone(PINK) + face('smile')).sc(1.08).rot(0, 40, 0).at(-.78, .65, .5); b = (phone('#7288AE', '#C8D4E8', keys='#D8E0F0', menu='#D8E0F0') + face('sly', '#33405E')).sc(.95).rot(0, -28, 0).at(.5, 1.12, .05)
    return floor('#6A4FC0') + wall('#4F3AA8', -1.5) + rug(1.7, '#8A6BE0', '#7A5AD4').at(0, 0, .2) + fr.rot(0, -20, 0).at(.52, 1.24, -.12) + a + b, dict(look=(.02, 1.08, 0), span=2.5, yaw=2, pitch=9)
@scene
def ev_pricewar():
    def fighter(c, dk, s):
        t = tag(.44, .34, c); b = (t if s < 0 else t.rot(0, 0, 0)); fc = many(*[ball(.045).at(-.12 + i * .28, .1, .08) for i in (0, 1)]).m(INK) + many(*[box(.075, .018, .02, .012).rot(0, 0, -22 * (1 if i == 0 else -1)).at(-.12 + i * .28, .19, .08) for i in (0, 1)]).m(INK) + arc(.07, .018, 55).at(.02, -.16, .08).m(INK)
        body = cut(prism([(-.45, .5), (0, .78), (.45, .5), (.45, -.5), (-.45, -.5)], .08, .05), cyl(.06, .3).rot(90).at(0, .55, 0)).m(c, rough=.4) + ring(.075, .025).rot(90).at(0, .55, .08).m('#FFFFFF')
        g = body + (many(*[egg(.05, .075, .03).at(q * .15, .1, .09) for q in (-1, 1)]) + many(*[cap((-.08, 0, 0), (.08, 0, 0), .024).rot(0, 0, 18 * q).at(q * .16, .25, .09) for q in (-1, 1)]) + cap((-.09, -.14, .09), (.09, -.14, .09), .02)).m(INK)
        g += many(*[tube([(q * .2, -.48, 0), (q * .24, -.85, .0)], .06) + egg(.14, .09, .2).at(q * .26, -.9, .06) for q in (-1, 1)]).m(dk)
        g += tube([(s * .42, .05, 0), (s * .62, -.12, .2), (s * .72, .12, .3)], .06).m(dk) + glove(CORAL if s < 0 else SKY).sc(.95).rot(0, 0, 18).rot(0, 0 if s > 0 else 180, 0).at(s * .82, .22, .32) + tube([(-s * .42, .05, 0), (-s * .55, -.2, .2), (-s * .35, -.08, .4)], .06).m(dk) + glove(CORAL if s < 0 else SKY).sc(.85).rot(0, 0, 60).rot(0, 0 if s > 0 else 180, 0).at(-s * .3, -.05, .45); return g
    ring_ = many(*[tube([(-3, .55 + i * .42, -1.1), (3, .55 + i * .42, -1.1)], .035).m(c) for i, c in enumerate((CORAL, '#FFFFFF', SKY))]) + many(*[cyl(.09, .85, .03).at(x, .85, -1.1) for x in (-1.9, 1.9)]).m(GOLD)
    return floor('#C8D4F0') + wall('#33358A', -2.0) + ring_ + fighter(GOLD, '#8E5A10', 1).rot(0, 10, 0).at(-.95, 1.02, 0) + fighter('#4FC8B8', '#17606A', -1).rot(0, -18, 0).at(.95, 1.02, 0) + (prism(starpoly(9, .34, .2), .03, .015).m('#FFF3A8', glow=.85) + prism(starpoly(9, .2, .12), .03, .015).at(0, 0, .04).m('#FF8A3E', glow=.8)).at(0, 1.42, .2), dict(look=(0, 1.05, 0), span=2.55, yaw=0, pitch=10)
@scene
def ev_soldout():
    r = rack(1.15, 2.2, .35, 3, '#FFB06A', '#C2603E').at(-.45, 0, -.75) + box(1.15, .04, .35, .02).at(-.45, .04, -.75).m('#FFB06A'); tg = many(*[box(.13, .07, .02, .015).at(-.45 + x, y, -.38) for x in (-.7, 0, .7) for y in (.72, 1.45, 2.18)]).m('#FFF6EE')
    p = person('#E8B48E', '#5A2E1E', GOLD, '#3F6FD0', style='long', mood='sad', L=(-.5, .6, .15), R=(.62, 1.6, .15), look=-6).at(1.15, 0, .1)
    web = many(*[cap((-1.45, 2.1, -.45), (-1.45 + x, 2.1 - y, -.45), .008) for x, y in ((.36, .04), (.28, .22), (.04, .36))]).m('#FFFFFF') + G()
    return floor('#A8563E', planks(.6)) + wall('#8E4F9E', -1.4, skirt='#FFD9C0') + r + tg + p + broom().rot(6, 0, 10).at(-1.45, 0, .15) + (box(.12, .015, .16, .01).rot(8, 24, 0).at(-.2, .05, .2) + box(.1, .015, .13, .01).rot(0, -40, 0).at(.35, .03, .75)).m('#FFF3D8') , dict(look=(0, 1.15, 0), span=2.6, yaw=4, pitch=10)
@scene
def ev_research():
    f = flask('#8A5BFF', 1.35).at(0, 0, .1); bp = blueprint(.78, .56, .5).rot(-6, -10, 5).at(.12, 1.95, .1); r = many(*[ball(s).at(x, y, .15) for x, y, s in ((-.28, 1.3, .06), (.32, 1.24, .05), (-.5, 1.52, .045), (.62, 1.38, .06), (.02, 1.3, .045))]).m('#D8B8FF', glow=.8)
    return floor('#5A3FC0') + wall('#3F2A9A', -1.5) + f + bp + r + tubes3().sc(1.0).at(-1.35, 0, -.1) + coil().at(1.35, 0, -.1) + many(*[spark(q, '#FFE9A8').at(x, y, .1) for x, y, q in ((-.95, 2.3, .13), (1.2, 2.4, .16), (1.15, 1.55, .1), (-.95, 1.6, .1))]), dict(look=(.05, 1.34, 0), span=2.85, yaw=4, pitch=9, lamps=[((.1, 1.7, .8), '#9FC0FF', 2.0, .9), ((0, .5, .8), '#B08CFF', 1.5, .6)])
@scene
def ev_expo():
    g = (box(.2, 1.0, .2, .05).at(-1.15, 1.0, 0) + box(.2, 1.0, .2, .05).at(1.15, 1.0, 0)).m('#7A4FE0', rough=.5) + (arc(1.15, .2, 88).at(0, 1.85, 0)).m('#FF6F5E', rough=.5) + star(.34, GOLD, .4, .08).at(0, 3.02, .2) + many(*[ball(.06).at(np.sin(a) * 1.15, 1.85 + np.cos(a) * 1.15, .2) for a in np.radians(range(-80, 81, 20)) if abs(a) > .2]).m('#FFE9A8', glow=.9)
    fl = many(*[house(.5, 1.0, .3, c, aw=a).at(x, 0, -1.7) for c, a, x in ((SKY, GOLD, -.65), (LIME, CORAL, .62))]); bl = many(*[balloon(c, h).at(x, .3, .2) for c, h, x in ((CORAL, 1.25, -1.75), (GOLD, 1.5, -1.5), (TEAL, 1.05, -1.98), (SKY, 1.25, 1.75), (PINK, 1.5, 1.52), (LIME, 1.05, 1.98))])
    tk = (cut(box(.58, .3, .05, .04), *[cyl(.09, .2).rot(90).at(s * .58, 0, 0) for s in (-1, 1)]).m('#F2A81E', rough=.28, metal=.35) + star(.17, '#FFF6C8', .35).at(-.1, 0, .06) + many(*[box(.012, .035, .02, .01).at(.27, -.2 + i * .1, .05) for i in range(5)]).m('#FFF3C4')).rot(-10, 0, 10).sc(1.25).at(0, .92, .85)
    return floor('#8E7AD8') + box(.8, .02, 5, .015).at(0, .015, 0).m('#E0485E', rough=.9) + g + fl + bl + tk, dict(look=(0, 1.68, 0), span=3.6, yaw=0, pitch=8, sky=skyfn('#3F7FE0', '#FFD0B8'))
@scene
def ev_holiday():
    w = box(1.62, .95, .04, .02).at(0, 1.35, -.75).m('#C8472E') + box(1.62, .05, .45, .03).at(0, .42, -.35).m('#E8A05E') + (box(.12, 1.1, .16, .05).at(-1.72, 1.25, .1) + box(.12, 1.1, .16, .05).at(1.72, 1.25, .1) + box(1.84, .13, .18, .05).at(0, 2.38, .1) + box(1.84, .16, .2, .05).at(0, .24, .1)).m('#2F9A6A', rough=.5)
    ph = many(*[(phone(c) + face('happy') + (box(.05, .57, .115, .02) + box(.3, .05, .115, .02).at(0, -.05, 0)).m(r) + bow(.24).at(-.03, .56, .06).m(r)).sc(.8).at(x, .93, -.25) for x, c, r in ((-.75, CORAL, GOLD), (.0, TEAL, CORAL), (.75, VIOLET, GOLD))])
    gi = gift(.17, SKY, '#FFFFFF').at(-1.3, .46, -.15) + gift(.2, LIME, CORAL).at(1.3, .46, -.2) + many(*[ball(.055).at(-1.6 + i * .355, 2.18 - .1 * np.sin(np.pi * ((i * .355 / 1.42) % 1)), .15).m(c, glow=.8) for i, c in enumerate((CORAL, GOLD, TEAL, PINK, GOLD, CORAL, TEAL, GOLD, PINK, CORAL))])
    sn = many(egg(2.6, .28, .9).at(-1, -.05, .9), egg(2.4, .24, .8).at(1.6, -.05, 1.0), box(1.95, .1, .26, .09).at(0, 2.57, .1), box(1.4, .05, .1, .045).at(0, .43, .28)).m('#F4F8FF', rough=.9)
    return floor('#DCE8FF') + wall('#8E3F5E', -.6 + -.35, bricks('#A8587A', .5, .24, .06)) + w + ph + gi + sn + confetti(60, (-2.6, .3, .5), (2.6, 3, 1.4), 6, .042, ('#FFFFFF',)), dict(look=(0, 1.28, 0), span=2.85, yaw=0, pitch=8, tint='#A8A8E0', lamps=[((0, 1.9, .1), '#FFD08A', 6, 1.0), ((-1.1, 1.7, .1), '#FFD08A', 3.5, .8), ((1.1, 1.7, .1), '#FFD08A', 3.5, .8)])
@scene
def ev_moneylow():
    r = many(*[cap((x, y, z), (x - .03, y + .13, z), .022) for x, y, z in ((-.5, 1.5, .1), (-.22, 1.32, .3), (.1, 1.5, .2), (.36, 1.3, .3), (.55, 1.55, .0), (-.72, 1.2, .1), (.72, 1.2, .2))]).m('#6FC4FF', glow=.3, rough=.1)
    return floor('#5E6FA8') + wall('#46548E', -1.5) + pig().sc(1.15).at(.0, .0, .1) + cloud(1.15, '#8E98C0', .05).at(0, 2.05, .05) + r + egg(1.0, .025, .6).at(0, .0, .25).m('#7FB8F0', rough=.1, spec=1) + coin(.17).rot(75, -24, 0).at(1.2, .17, .25) + coin(.17).rot(75, 20, 0).at(-1.2, .17, .45), dict(look=(0, 1.12, 0), span=2.6, yaw=12, pitch=10, tint='#C8CCE8')
@scene
def ev_bankrupt():
    w = glassw(.5, .45, '#FFD89A', '#FFF3D0', .85).at(-1.5, 2.15, -1.55); ch = chair(CORAL).rot(0, 28, 0).sc(1.25).at(.55, 0, -.45); ph = phone(TEAL, '#8FB8A8', dead=True).rot(-90).rot(0, 32, 0).at(-.3, .11, .15)
    ex = many(*[(box(.42, .5, .012, .01)).at(x, 1.95, -1.59) for x in (.55, 1.9)]).m('#B08AA0') + bulb('#6A6A8E', 1.8).at(1.1, 2.75, -.8)
    return floor('#8E7A98', planks(.8, 0, .04, .8)) + wall('#A07A98', -1.6, planks(.55, 1, .03, .85), skirt='#6E5478') + w + ch + ph + ex, dict(look=(0, 1.12, 0), span=2.7, yaw=5, pitch=12, tint='#A8A0C8', beams=[((-2.0, 3.0, -1.9), (.0, -.1, .25), .35, .8, '#FFDFA0', .75)], lamps=[((-.3, 1.4, .7), '#FFDFA0', 2.6, .9)])
@scene
def ev_offer():
    t = telephone().sc(1.35).rot(0, 8, -3).at(-.55, .86, .15); wv = many(*[arc(R, .05, 30).rot(0, 0, a).at(-.55, 1.45, .1) for R in (.62, .85) for a in (-62, 62)]).m(GOLD, glow=.5, rough=.3)
    return floor('#7A2F5E') + wall('#C24F80', -1.5, stripes(.4, '#CA5A89')) + box(1.75, .07, .7, .05).at(0, .79, 0).m('#E8A05E', rough=.45) + box(1.6, .36, .6, .04).at(0, .36, 0).m('#A3552F') + t + wv + crate(.48, .4, .42).at(.95, .86, -.05) + envelope().sc(.35).rot(-14, 14, 0).at(.25, 1.0, .45) + many(*[spark(.1).at(x, y, .2) for x, y in ((.45, 1.95), (1.5, 1.9))]), dict(look=(.08, 1.32, 0), span=2.3, yaw=5, pitch=11)
@scene
def ev_moving():
    v = van('#2FB5A8').sc(1.35).at(.1, 0, -.2); ld = plant().sc(.7).at(.95, 1.8, -.3) + lamp(CORAL).sc(.8).at(.32, 1.8, .1) + crate(.26, .2, .24).at(.95, 1.8, .1) + tube([(1.35, 1.82, .3), (1.35, 1.82, -.7)], .02).m(CREAM)
    p = pip('wave').sc(.82).at(-.1, 1.78, -.15)
    st = many(house(.8, 2.4, .4, '#F2A65E').at(-2.5, 0, -2.6), house(.75, 2.0, .4, '#E8788A').at(2.6, 0, -2.6)) + many(*[bush(.45).at(x, 0, -2.2) for x in (-1.3, .3, 1.4)])
    return floor('#6E7FC0') + box(14, .03, .05, .02).at(0, .0, 1.0).m('#FFF3D8') + box(14, .06, .6, .04).at(0, .02, -1.9).m('#A8D88A') + st + v + ld + p + crate(.3, .22, .28, tape=TEAL).at(-1.75, 0, .5) + stool().sc(.8).at(2.05, 0, .7), dict(look=(.05, 1.42, 0), span=3.25, yaw=4, pitch=9, sky=skyfn('#4FA8F0', '#E8F6FF'))


# ---- empty states (384 x 256, transparent) ---------------------------------------------------------------------------
@scene
def empty_products():
    o = [(-.2, -.4), (-.2, .36), (.12, .36), (.12, .56), (.2, .56), (.2, -.4), (-.2, -.4)]; ol = tube([(x, y, 0) for x, y in o], .032) + tube([(-.1, .08, 0), (-.1, .24, 0), (.1, .24, 0), (.1, .08, 0), (-.1, .08, 0)], .024)
    return box(1.15, .07, .32, .05).at(0, -.07, 0).m('#F08A4E', rough=.5) + many(*[box(.06, .16, .24, .03).at(s * .85, -.26, 0) for s in (-1, 1)]).m('#A3452A') + ol.sc(1.15).at(.25, .52, 0).m('#FFE3CC', glow=.45) + lamp(TEAL).sc(1.15).at(-.72, 0, 0), dict(look=(0, .37, 0), span=1.88, yaw=12, pitch=9, fov=12, ground=-.42, lamps=[((-.2, .8, .2), '#FFE0A0', 1.6, .6)])
@scene
def empty_deals():
    """The telephone in bed: pillow behind it, a blanket up to its dial, two closed eyes on the dial."""
    q = srgb('#FFD27A'); bm = mat('#6A5BE8', rough=.9, paint=lambda p, N, c: np.where(((np.abs((p[:, 0] / .27) % 1 - .5) < .1) | (np.abs((p[:, 2] / .27) % 1 - .5) < .1))[:, None], q, c))
    bed = box(.72, .1, .62, .07).at(0, .1, .1).m('#F4E6D8', rough=.8) + box(.76, .3, .06, .05).at(0, .3, -.56).m('#E8743E', rough=.45) + egg(.58, .2, .16).rot(-20).at(0, .5, -.38).m('#FFFFFF', rough=.9)
    eyes = (many(*[arc(.045, .016, 62).rot(0, 0, 180).at(x, .035, .05) for x in (-.07, .07)]) + arc(.028, .012, 60).rot(0, 0, 180).at(0, -.05, .05)).m('#5A2342')
    dial = cyl(.19, .035, .02).rot(90).m('#FFF6EE', rough=.4) + eyes; t = G([l for l in telephone().L[:3]]) + dial.rot(-38).at(0, .3, .2)
    bl = smooth(.08, box(.7, .1, .34, .09).at(0, .26, .42), box(.7, .16, .08, .07).at(0, .17, .72)).m(bm) + cap((-.62, .37, .16), (.62, .37, .16), .055).m('#FFF6EE', rough=.9)
    z = many(ball(.07).at(.42, .98, 0), ball(.052).at(.56, 1.1, 0), ball(.038).at(.66, 1.2, 0)).m('#D8E4FF', glow=.3, rough=.2); moon = cut(cyl(.17, .05, .03).rot(90), cyl(.16, .2, .02).rot(90).at(.1, .05, 0)).at(-.5, 1.12, 0).m(GOLD, glow=.4)
    return bed + t.sc(1.05).rot(-14).at(0, .2, -.14) + bl + z + moon, dict(look=(0, .56, .05), span=1.78, yaw=14, pitch=20, fov=12, ground=0)
@scene
def empty_sales():
    st = box(.95, .3, .3, .05).at(0, .3, 0).m('#3F7FE0', rough=.55) + box(1.02, .05, .36, .04).at(0, .63, 0).m('#FFE3C0') + many(*[cap((s * .88, .6, -.2), (s * .88, 1.5, -.2), .045) for s in (-1, 1)]).m(CREAM) + awning(1.05, .3, SKY, n=8).at(0, 1.5, .05)
    sh = many(*[box(.84, .055, .03, .025).at(0, 1.27 - i * .115, -.12) for i in range(5)]).m('#A8C4F0', rough=.5)
    return st + sh + stool(CORAL).rot(180).sc(.85).at(-.3, 1.17, .08) + (box(.24, .14, .03, .03).m(GOLD) + box(.15, .025, .03, .012).at(0, 0, .02).m('#8E5A10')).rot(0, 0, -6).at(.45, .34, .33), dict(look=(0, .82, 0), span=2.05, yaw=16, pitch=11, fov=12, ground=0)
@scene
def empty_saves():
    cb = cut(box(.75, .52, .42, .06).at(0, .52, -.25), box(.62, .16, .5, .03).at(0, .74, 0)).m('#6A7BE0', rough=.45); dr = cut(box(.6, .15, .42, .03), box(.54, .14, .36, .02).at(0, .06, 0)).at(0, .74, .32).m('#8E9CF0', rough=.5) + box(.65, .19, .04, .04).at(0, .74, .76).m('#8E9CF0', rough=.45) + box(.14, .035, .04, .03).at(0, .74, .82).m(GOLD, metal=.4, rough=.3)
    lo = box(.64, .19, .04, .04).at(0, .28, .18).m('#8E9CF0', rough=.45) + box(.14, .035, .04, .03).at(0, .28, .24).m(GOLD, metal=.4, rough=.3)
    half = lambda x, r, sg: tube([(x + sg * r * np.sin(t), 0, r * np.cos(t)) for t in np.linspace(0, np.pi, 9)], .02); bar = lambda x0, x1, z: cap((x0, 0, z), (x1, 0, z), .02)
    clip = half(.2, .12, 1) + bar(.2, -.18, .12) + bar(.2, -.22, -.12) + half(-.18, .09, -1).at(0, 0, .03) + bar(-.18, .16, -.06) + half(.16, .05, 1).at(0, 0, -.01) + bar(.16, -.1, .04)
    return cb + dr + lo + clip.sc(1.15).rot(0, 18, 0).at(0, .69, .42).m('#FF6A5E', rough=.25, metal=.2), dict(look=(0, .56, .15), span=1.78, yaw=20, pitch=34, fov=12, ground=0)


# ---- title, year end, endings -----------------------------------------------------------------------------------
def garage_out(open_=.0, c='#E8743E', w='#B0607E'):
    """The garage from outside, door in the middle, 4.6 wide."""
    g = cut(box(2.3, 1.35, .8, .04).at(0, 1.35, -.8), box(1.05, .98, .5, .02).at(-.45, .98, 0), box(.36, .34, .3, .02).at(1.5, 1.4, 0)).m(mat(w, rough=.8, paint=bricks('#C87C94', .5, .24, .06)))
    g += prism([(-2.6, 0), (2.6, 0), (2.25, .55), (0, 1.0), (-2.25, .55)], .95, .06).at(0, 2.66, -.8).m('#54408E', rough=.7) + box(2.6, .07, 1.0, .05).at(0, 2.66, -.8).m(CREAM)
    g += rollerdoor(1.02, 1.9, c, open=open_).at(-.45, 0, -.06) + box(1.05, .98, .02, .01).at(-.45, .98, -.47).m('#FFB45E', glow=.6) + box(.36, .34, .02, .01).at(1.5, 1.4, -.1).m('#FFD08A', glow=.8)
    return g + (cut(box(.44, .42, .06, .03), box(.35, .33, .2, .02)) + box(.02, .34, .03, .015) + box(.68, .05, .2, .03).at(0, -.45, .12)).at(1.5, 1.4, .02).m(CREAM)
@scene
def title():
    spots('title', sill_left=(2.0, .99, .15), sill_right=(3.0, .99, .15), door=(.55, .95, 0))
    g = garage_out(.13).at(1.0, 0, 0) + cone(.2, .1, .1, .03).at(.55, 2.45, .22).m(INK) + ball(.1).at(.55, 2.32, .22).m('#FFE9A8', glow=.95) + tube([(.55, 2.55, .22), (.55, 2.62, .05)], .03).m(INK)
    ex = lamppost(2.1).at(-1.85, 0, .4) + bush(.4, '#2F8A6A').at(3.55, 0, .1) + bush(.34, '#2F8A6A').at(-1.55, 0, -.3) + crate(.28, .22, .26).at(2.55, 0, .35) + crate(.2, .16, .19, tape=TEAL).rot(0, 20, 0).at(2.5, .44, .35) + many(*[tree(1.6 + .3 * (i % 2), '#2F6F7E').at(x, 0, -2.4) for i, x in enumerate((-4.6, -3.6, -2.4, 4.2, 5.0))]) + many(*[house(.6, 1.0 + .3 * (i % 3), .3, '#4A4488', glow=.45, roof='#33306E').at(-5.2 + i * 1.35, 0, -4.4) for i in range(4)]) + many(*[box(.42, .025, .3, .02).at(.55, .0, .75 + i * .72) for i in range(3)]).m('#A89AC8') + ball(.36).at(-1.9, 3.35, -7).m('#FFF1C8', glow=.85)
    return floor('#5A5A9E') + g + ex, dict(look=(0, 1.62, 0), span=4.0, yaw=-7, pitch=7, tint='#6E74C0', sky=skyfn('#0E0C2E', '#4A3A94', 90, mid='#231C5E', y0=.35), lamps=[((.55, .3, .55), '#FFB45E', 5.5, .8), ((.55, 2.15, .75), '#FFD08A', 3.2, .8), ((2.5, 1.35, .6), '#FFC27A', 2.4, .6), ((-1.85, 2.0, .8), '#FFDB9A', 2.4, .9)])
@scene
def year_end():
    ca = box(.62, .72, .07, .05).at(0, 0, 0).m('#FFF8EC', rough=.6) + box(.64, .17, .09, .05).at(0, .6, .0).m(CORAL, rough=.4) + many(*[ring(.07, .022).rot(0, 0, 90).at(x, .76, .02) for x in (-.36, -.12, .12, .36)]).m('#E9EDF5', metal=.5, rough=.3) + star(.26, GOLD, .3).at(0, -.14, .09)
    lf = (box(.4, .46, .012, .01).m('#FFF1D0', rough=.7) + many(*[box(.045, .045, .012, .012).at(-.24 + i * .16, .22 - j * .16, .012) for i in range(4) for j in range(4)]).m('#C8A8D8')).rot(24, -30, -28).at(1.12, 1.78, .35)
    tb = box(1.95, .06, .75, .05).at(0, .7, 0).m('#FFFFFF', rough=.6) + box(1.96, .3, .76, .06).at(0, .48, 0).m('#E8557E', rough=.8)
    cake = cyl(.34, .13, .05).at(0, .13, 0).m('#FFD0DC', rough=.5) + cyl(.24, .1, .04).at(0, .35, 0).m('#FFF6EE') + many(*[cap((x, .45, z), (x, .6, z), .025) for x, z in around(3, .12)]).m(TEAL) + many(*[egg(.03, .05, .03).at(x, .68, z) for x, z in around(3, .12)]).m('#FFD03E', glow=.95) + many(*[ball(.045).at(x, .27, z) for x, z in around(12, .33)]).m('#FF7A9E')
    hat = cone(.2, .01, .28, .01).m(mat(TEAL, rough=.5, paint=stripes(.14, GOLD, 1))) + ball(.06).at(0, .28, 0).m(PINK)
    return floor('#4A3496') + wall('#3E2C8E', -1.5) + tb + ca.rot(-8).at(0, 1.55, -.15) + lf + cake.at(-1.12, .76, .2) + hat.at(.98, 1.04, .15) + gift(.17, SKY).at(1.42, .76, .32) + mug(GOLD).at(-.5, .76, .45) + bunting(-2.4, 2.4, 2.95, .35, 11).at(0, 0, -1.0) + many(*[balloon(c, h).at(x, .5, -.7) for c, h, x in ((CORAL, 1.5, -1.75), (GOLD, 1.75, -1.5), (TEAL, 1.6, 1.8))]) + confetti(60, (-2.1, 1.0, -.9), (2.1, 3, .6), 12, .05), dict(look=(0, 1.5, 0), span=2.6, yaw=0, pitch=10)
@scene
def end_great():
    spots('end_great', shelf_left=(-2.9, 2.11, -1.1), shelf_right=(2.9, 2.11, -1.1))
    sky_ = box(1.55, 1.3, .03, .01).at(0, 1.3, 0).m(mat('#F09A4E', glow=.5, paint=fade('#6FA0E8', 1, -.4, 1.3))) + cyl(.42, .02, .01).rot(90).at(0, .78, .04).m('#FFF3B0', glow=.95) + egg(1.4, .42, .04).at(-.3, .1, .06).m('#5AA06A', glow=.35) + (box(.08, 1.35, .14, .04).at(-1.6, 1.32, .08) + box(.08, 1.35, .14, .04).at(1.6, 1.32, .08) + box(1.68, .12, .16, .05).at(0, 2.68, .08) + G()).m('#FFF0DC')
    sh = box(3.0, .06, .26, .04).at(0, 2.05, -1.3).m('#F0A050', rough=.45)
    P = [person('#9A623F', '#241A1C', CREAM, style='band', mood='happy', apron=TEAL, L=(-.55, 1.6, .15), R=(.5, 1.5, .1)).at(-2.75, 0, -.35), person('#F0C3A0', '#8E6A48', CREAM, style='short', mood='happy', apron='#F07A2E', stache='#7A5638', L=(-.5, .7, .2), R=(.55, 1.65, .15)).at(-1.9, 0, -.05),
         person('#5A3420', '#1a1518', CORAL, style='curly', mood='happy', L=(-.55, 1.6, .15), R=(.55, 1.6, .15)).at(2.05, 0, -.05), person('#F2C9A8', '#D9A441', VIOLET, style='bun', mood='happy', L=(-.5, 1.55, .15), R=(.45, .7, .25)).at(2.9, 0, -.4), person('#D9A07A', '#E9E6F2', PINK, style='long', mood='smile', glasses=True, L=(-.4, .9, .3), R=(.4, .9, .3)).at(3.55, 0, .1).sc(.97), person('#C98A5E', '#2B2024', SKY, style='cap', hat=GOLD, mood='happy', L=(-.5, .7, .2), R=(.5, 1.6, .15)).at(-3.6, 0, .05)]
    tb = cyl(.42, .3, .05).at(0, .3, 0).m('#7A4FE0', rough=.4) + ring(.41, .04).at(0, .6, 0).m(GOLD, glow=.3) + trophy().sc(1.05).at(0, .6, 0)
    return floor('#A8748E', planks(1.0, 0, .04, .82)) + wall('#E39A6B', -1.6, planks(.55, 1, .03, .85), skirt='#8E4A5A') + sky_.sc(.72).at(0, 0, -1.55) + sh + many(*[p.sc(.8) for p in P]) + tb.sc(.9).at(.42, 0, .15) + pip('cheer').sc(.82).at(-.66, 0, .3) + bunting(-3.8, 0, 3.1, .28, 9).at(0, 0, -1.55) + bunting(0, 3.8, 3.1, .28, 9).at(0, 0, -1.55) + confetti(70, (-3.7, 1.5, -1.0), (3.7, 3.3, .4), 21, .05), dict(look=(0, 1.42, 0), span=3.35, yaw=0, pitch=9, lamps=[((0, 1.1, -.9), '#FFC27A', 2.6, 1.0)])
@scene
def end_quiet():
    g = garage_out(.99, w='#C06A72').at(.9, .18, -.4) + box(1.35, .09, .42, .04).at(.45, .09, -.05).m('#C8B8D8', rough=.7) + shelf(.42, .04, .12).at(.45, 1.45, -.85)
    f = person('#C98A5E', '#3A2A2A', '#8A63F0', '#3A4468', style='capback', hat=PINK, sit=True, L=(-.3, .85, .42), R=(.5, .62, .3), mood='smile', look=42, nod=4).at(-.02, -.14, .0).sc(.86)
    p = pip('happy').sc(.8).at(1.06, .16, .12); ph = (phone(CORAL) + face('happy')).rot(-14).sc(.46).at(.45, .45, .45)
    ex = bush(.42, '#3F9A6A').at(3.4, 0, .0) + bush(.36, '#3F9A6A').at(-1.75, 0, -.4) + many(*[tree(2.1 + .3 * (i % 2), '#4A7E8E').at(x, 0, -2.6) for i, x in enumerate((-4.4, -3.2, -2.2, 4.0, 4.9))]) + crate(.28, .22, .26).at(2.55, 0, .15) + mug(TEAL).sc(.7).at(-.68, .18, .15) + many(*[flower(c, .3).at(x, 0, .45) for x, c in ((3.0, PINK), (3.2, GOLD), (-1.9, CORAL), (-1.6, GOLD))]) + egg(7, .8, .6).at(-3, -.1, -5.5).m('#5A5A8E', rough=.9)
    return floor('#8E7AAE') + g + f + p + ph + ex, dict(look=(.05, 1.5, 0), span=3.7, yaw=-6, pitch=7, tint='#C8A8C8', sky=skyfn('#3A2F86', '#FFB07A', 24, mid='#C2608E', y0=.35), lamps=[((.45, 1.5, -.5), '#FFC98A', 3.6, 1.0), ((2.4, 1.6, .5), '#FFC27A', 1.6, .6)])


# ---- running ------------------------------------------------------------------------------------------------------
def save(im, path, limit):
    """PNG within the size limit: colours are rounded to finer steps than the eye sees only when it is needed."""
    a = np.asarray(im).astype(int)
    for q in (1, 2, 3, 4):
        b = a.copy(); b[..., :3] = np.clip((a[..., :3] + q // 2) // q * q, 0, 255); Image.fromarray(b.astype(np.uint8), im.mode).save(path, optimize=True)
        if path.stat().st_size <= limit: break
    return path.stat().st_size, q
def limit(n): w, h = size(n); return 700_000 if w == 1280 else 260_000 if w == 960 else 220_000
def job(a):
    n, out, draft = a; t = time.time(); g, k = S[n](); w, h = size(n)
    if draft: w, h = w // 2, h // 2
    im = draw(g, w, h, ss=1 if draft else 2, **k); im = edge(im) if k.get('ground') is not None else im
    Path(out).mkdir(parents=True, exist_ok=True); b, q = save(im, Path(out) / f'{n}.png', limit(n)); return n, time.time() - t, b, q, len(g.L)
def print_spots():
    for f in S.values():
        n = f.__name__; _, k = f(); W, H = size(n)
        if n not in SPOTS: continue
        a, b = np.radians(k['yaw']), np.radians(k['pitch']); tan = np.tan(np.radians(k.get('fov', 22)) / 2)
        fw = -np.array([np.sin(a) * np.cos(b), np.sin(b), np.cos(a) * np.cos(b)]); r = np.cross(fw, (0, 1, 0)); r /= np.linalg.norm(r); u = np.cross(r, fw); eye = np.array(k['look']) - fw * k['span'] / 2 / tan
        print(n, {s: tuple(round(float(v), 3) for v in ((((np.array(p) - eye) @ r) / ((np.array(p) - eye) @ fw) / tan * H / W + 1) / 2, (1 - ((np.array(p) - eye) @ u) / ((np.array(p) - eye) @ fw) / tan) / 2)) for s, p in SPOTS[n].items()})
if __name__ == '__main__':
    A = sys.argv[1:]; out = str(OUT)
    if '--spots' in A: print_spots(); sys.exit()
    if '--out' in A: i = A.index('--out'); out = A[i + 1]; del A[i:i + 2]
    draft = '--draft' in A; A = [x for x in A if not x.startswith('--')]; names = [n for n in S if not A or any(fnmatch.fnmatch(n, p) for p in A)]
    names.sort(key=lambda n: -size(n)[0]); bad = 0
    with ProcessPoolExecutor(4) as ex:
        fs = {ex.submit(job, (n, out, draft)): n for n in names}
        for f in as_completed(fs):
            try: n, t, b, q, c = f.result(); print(f'{n:20} {t:6.1f}s {b // 1024:5} KB  step {q}  {c} shapes', flush=True)
            except Exception as e: bad += 1; print(fs[f], 'FAILED', type(e).__name__, e, flush=True)
    print(len(names) - bad, 'of', len(names), 'done')
    sys.exit(bad > 0)
