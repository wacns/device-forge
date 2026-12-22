"""The new icons of docs/DEPTH.md section 9 (group "icons", 192 x 192): lines, skills, jobs, energy, steps, pin, pen, talents.

    python art_depth_icons.py                       all icons, final quality
    python art_depth_icons.py tal_owl line_         some (a name, or the start of names)
    python art_depth_icons.py --draft --out DIR     small and fast, somewhere else

Same light, camera and materials as art_icons.py. line_* are the same six-sided badges as research/track_*,
because all ten stand in one row. skill_* are round badges in the skill colours (Circuit amber, Craft teal, Code lime).
step_strong is lime and step_lean blue, like the pips on the Research screen.
"""
import os
os.environ.setdefault('OMP_NUM_THREADS', '1'); os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import argparse, sys, time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import art_research as R
from common_edge import fit as fit_pad
from art_icons import *
from art_icons import fit, solid, OUT, SIZE

SOFT = '#FFF6E4'
def E3(a, b, c, x=0, y=0, z=0): return at(ellipsoid(a, b, c), x, y, z)
def both(f, x, y=0, z=0): return union(*[at(f, s * x, y, z) for s in (-1, 1)])


# ---- lines: badges like research/track_*
def line_memory():
    s = [Part(union(*[R.B(.36, .075, .1, 0, y, .07, r=.04) for y in (-.27, -.02, .23)]), R.pl(R.INK, rough=.28)), Part(union(*[R.B(.3, .03, .11, 0, y, .07, r=.025) for y in (-.145, .105)]), R.gl('#FF8CC6', .65)),
         Part(union(*[R.B(.16, .022, .02, 0, y, .17, r=.02) for y in (-.27, -.02, .23)]), R.gl('#FF8CC6', .5)), Part(union(*[R.B(.045, .06, .05, x, -.4, .06, r=.03) for x in (-.24, -.08, .08, .24)]), R.mt('#F6D48A'))]
    return R.badge('#E0408F', '#7E1A55', s)
def line_storage():
    s = [Part(R.B(.36, .41, .1, 0, 0, .05, r=.06), R.pl(R.WHITE)), Part(union(*[R.B(.29, .095, .05, 0, y, .14, r=.035) for y in (.25, -.25)]), R.pl('#D98A3E')), Part(R.B(.29, .095, .09, 0, 0, .2, r=.035), R.gl('#FFC25A', .35)), Part(union(*[R.B(.09, .025, .035, 0, y, z, r=.024) for y, z in ((.25, .2), (0, .31), (-.25, .2))]), R.pl('#5A2C10'))]
    return R.badge('#A9602C', '#5A2C10', s)
def line_camera():
    def pt(p, N, c): q = np.hypot(p[:, 0] + .03, p[:, 1] + .03) / .25; o = srgb('#0B0F2E') * np.ones((len(p), 1), F); t = np.clip((.85 - q) / .6, 0, 1)[:, None]; return o * (1 - t) + srgb('#37B6FF') * t
    s = [Part(R.Cz(.44, .1, z=.05), R.pl(R.INK, rough=.28)), Part(R.Tz(.38, .06, z=.15), R.mt('#E6ECF8', metal=.4)), Part(R.El(.31, .31, .1, 0, 0, .14), mat('#37B6FF', rough=.08, spec=1, glow=.35, paint=pt)), Part(union(R.El(.075, .05, .03, -.12, .13, .22), R.S(.03, .11, -.12, .21)), R.gl('#FFFFFF', .9))]
    return R.badge('#8494B8', '#39456B', s)
def line_software():
    s = [Part(R.B(.42, .36, .07, 0, 0, .05, r=.07), R.pl(R.WHITE)), Part(R.B(.36, .22, .03, 0, -.07, .12, r=.03), R.pl('#14402A')), Part(union(*[R.S(.035, -.3 + i * .1, .25, .12) for i in range(3)]), R.pl('#F0523A')),
         Part(union(R.B(.08, .07, .03, -.2, .02, .16, r=.028), R.B(.08, .07, .03, .2, -.16, .16, r=.028)), R.gl('#FFC93C', .5)), Part(union(R.B(.08, .07, .03, 0, .02, .16, r=.028), R.B(.08, .07, .03, -.2, -.16, .16, r=.028)), R.gl('#4CC8FF', .5)), Part(union(R.B(.08, .07, .03, .2, .02, .16, r=.028), R.B(.08, .07, .03, 0, -.16, .16, r=.028)), R.gl('#6BF08A', .5))]
    return R.badge('#1E9E54', '#0D5230', s)
def line_extras():
    z = minus2(u2(box2(.27, .27, .06), circle2(.125, .33, 0), circle2(.125, 0, .33)), circle2(.1, -.23, 0), circle2(.1, 0, -.23))
    return R.badge('#B8D92A', '#56700E', R.G([Part(slab(z, .1, .05), R.pl('#FFF6E4', rough=.35))], (-.03, -.03, .08), (0, 0, -8), 1.1))


# ---- the three skills
def disc(rim, face): return [P(slab(minus2(circle2(.86), circle2(.7)), .2, .08), rim, .35), P(at(slab(circle2(.74), .1, .04), 0, 0, -.04), face, .45)]
def skill_circuit():
    """A soldering iron on a glowing joint: a tool, like the hammer of Craft."""
    iron = [P(capsule((0, -.62, 0), (0, -.3, 0), .05, .1), STEEL, .25, metal=.45), P(at(cyl(.2, .05, .03), 0, -.27, 0), CORAL, .4), P(capsule((0, -.12, 0), (0, .4, 0), .185, .165), SOFT, .38), P(union(*[at(torus(.18, .045), 0, y, 0) for y in (.0, .2)]), CORAL, .4)]
    track = u2(line2([(-.5, -.34), (-.3, -.34)], .07), line2([(-.3, -.34), (.3, -.34)], .07), line2([(.3, -.34), (.46, -.18)], .07))
    return disc(AMBER, '#8A4A08') + [P(at(slab(track, .04, .03), -.02, .0, .1), '#FFD98A', .3, glow=.3), P(at(sphere(.15), -.27, -.34, .14), '#FFF3C0', .2, glow=.85)] + turn(iron, 0, 0, -45, .17, .12, .36, 1.1)
def skill_craft():
    ham = [P(capsule((0, -.62, 0), (0, .2, 0), .085), '#C9803F', .5), P(union(at(rbox((.2, .13, .13), .05), -.12, .34, 0), at(rot(cone(.13, .05, .13, .03), 0, 0, 90), .18, .36, 0)), '#E6ECF8', .3, metal=.3)]
    ruler = [P(at(rbox((.11, .58, .06), .03), 0, 0, 0), '#FFD23E', .4), P(union(*[at(rbox((.045 if i % 2 else .065, .02, .02), .015), -.05, -.45 + i * .15, .06) for i in range(7)]), '#7A4A10')]
    return disc(TEAL, '#0F5A60') + turn(ruler, 0, 0, 42, .02, 0, .13) + turn(ham, 0, 0, -42, -.02, .02, .3)
def skill_code():
    """Lines of a program: bars, never signs or letters."""
    bar = lambda x0, x1, y: at(slab(line2([(x0, y), (x1, y)], .078), .08, .05), 0, 0, .12)
    return disc(LIME, '#2F6112') + [P(bar(-.42, .08, .3), WHITE, .3, glow=.2), P(bar(-.18, .3, .03), '#FFD23E', .3, glow=.3), P(bar(.06, .2, -.24), '#4CE0FF', .25, glow=.4), P(at(slab(box2(.06, .12, .03), .08, .05), .42, -.24, .12), WHITE, .2, glow=.5)]


# ---- jobs
def job_ideas():
    def pt(p, N, c): t = np.clip((p[:, 1] + .3) / 1.1, 0, 1)[:, None]; return lin('#FFB21E', .9) * (1 - t) + lin('#FFE98A', .95) * t
    bulb = smooth(.16, at(sphere(.55), 0, .26, 0), at(cone(.24, .4, .2, .05), 0, -.24, 0))
    return [painted(bulb, pt, .12, spec=1, glow=.4), P(union(*[at(cyl(.25 - .02 * i, .065, .04), 0, -.52 - i * .13, 0) for i in range(3)]), '#9FACCB', .3, metal=.3), P(at(sphere(.12), 0, -.88, 0), INK), P(rot(E3(.07, .17, .04, -.26, .36, .46), 0, 0, -10), WHITE, .2, glow=.8),
            P(union(*[capsule((.74 * np.cos(a), .26 + .74 * np.sin(a), 0), (.93 * np.cos(a), .26 + .93 * np.sin(a), 0), .06) for a in np.radians((10, 50, 90, 130, 170))]), '#FFD23E', .3, glow=.5)]
def job_big():
    hull = lambda p: (np.hypot(np.hypot(p[:, 0], p[:, 2]), 0) - .36 * np.sqrt(np.clip(1 - ((p[:, 1] - .02) / .86) ** 2 * np.where(p[:, 1] > .02, 1, .55), .0004, 1))) * .6
    body_ = lambda p: np.maximum(hull(p), np.maximum(-.56 - p[:, 1], p[:, 1] - .9))
    def pt(p, N, c): return np.where((p[:, 1] > .46)[:, None], lin('#FF4F45', .8), np.where((p[:, 1] < -.42)[:, None], lin('#7A5BFF', .8), lin(WHITE)))
    fin = prism([(.2, -.1), (.66, -.5), (.66, -.8), (.24, -.56)], .07, .04)
    return turn([painted(body_, pt, .3), P(union(fin, rot(fin, 0, 180, 0), rot(fin, 0, -90, 0)), VIOLET, .35), P(at(ring(.15, .05), 0, .16, .35), '#FFC23E', .3), P(E3(.14, .14, .06, 0, .16, .33), '#4CD8FF', .1, spec=1, glow=.35),
                 P(smooth(.1, at(sphere(.22), 0, -.72, 0), at(rot(cone(.2, .03, .24, .02), 180, 0, 0), 0, -.94, 0)), '#FF7A1E', .4, glow=.6), P(E3(.12, .22, .12, 0, -.76, .12), '#FFE06A', .4, glow=.8)], 0, 0, -28)
def job_phone():
    scr = turn([P(capsule((0, -.5, 0), (0, -.04, 0), .19, .16), RED, .35), P(at(cyl(.12, .05, .03), 0, .06, 0), AMBER), P(union(capsule((0, .08, 0), (0, .62, 0), .06), at(rbox((.11, .1, .045), .025), 0, .68, 0)), STEEL, .25, metal=.4)], 0, 0, 40, .44, -.3, .36)
    return turn(phone('#3F92FF', .44, .78), 0, 0, 6, -.16, .02, 0) + scr
def job_rest():
    def pillow(p):
        x, y = np.abs(p[:, 0]), np.abs(p[:, 1]) * 1.35; m = np.maximum(x, y); n = np.minimum(x, y); edge_ = .78 - .1 * np.cos(np.clip(n / .8, 0, 1) * np.pi / 2) ** 2; th = .07 + .2 * np.sqrt(np.clip(1 - (m / .8) ** 3, 0, 1))
        d = np.stack([m - edge_ + .06, np.abs(p[:, 2]) - th + .06], -1); return (np.minimum(d.max(-1), 0) + length(np.maximum(d, 0)) - .06) * .6
    stripe = lambda p, N, c: np.where((np.abs(np.abs(p[:, 0]) - .34) < .07)[:, None], lin('#FFFFFF', .75), lin('#6FA4FF'))
    q = minus2(circle2(.52), circle2(.45, .27, .17))
    return turn([painted(pillow, stripe, .7)], -62, 0, 0, 0, -.5, .1, 1.12) + turn([P(slab(q, .15, .1), '#FFD84A', .35, glow=.35)], 0, 0, 0, -.02, .24, .12) + [spark(.62, .66, 0, .2), spark(.5, .14, .1, .14)]
def job_course():
    page = lambda s: rot(at(rbox((.42, .055, .52), .04), s * .43, .0, 0), 0, 0, s * 14)
    book = [P(union(*[rot(at(rbox((.47, .05, .58), .045), s * .46, -.09, 0), 0, 0, s * 14) for s in (-1, 1)]), '#2F8BFF', .4), P(union(page(1), page(-1)), '#FFFDF6', .6), P(union(*[rot(at(rbox((.27, .02, .035), .018), s * .44, .06, z), 0, 0, s * 14) for s in (-1, 1) for z in (-.3, -.1, .1)]), '#8FA0C8')]
    pen = [P(rot(cyl(.085, .4, .02), 0, 0, 0), '#FFC23E', .35), P(at(cone(.02, .085, .1, .01), 0, -.49, 0), '#FFE3BC', .5), P(at(sphere(.035), 0, -.57, 0), INK), P(at(cyl(.092, .07, .03), 0, .44, 0), PINK, .4)]
    return turn(book, 38, 0, 0, 0, -.1, 0, 1.06) + turn(pen, 0, 0, -32, .42, .5, .4)


# ---- energy, steps, tools
def energy():
    mug = cut(cyl(.5, .52, .08), at(cyl(.4, .5, .04), 0, .16, 0)); steam = lambda x, h: tube([(x + .06 * np.sin(i * 1.3), .7 + i * h, 0) for i in range(5)], .055)
    return [P(union(at(rot(arc(.25, .085, 95), 0, 0, -90), .5, 0, 0), mug), '#FF7A2E', .35), P(at(cyl(.41, .05, .02), 0, .38, 0), '#5A2C14', .3), raised(bolt(.62, .035), .5, '#FFE14A', .06, glow=.35), P(union(steam(-.17, .085), steam(.17, .1)), WHITE, .6, glow=.2)]
def step_strong():
    up = lambda k: poly2([(-.62 * k, -.06), (0, .56 * k), (.62 * k, -.06), (.27 * k, -.06), (.27 * k, -.3), (-.27 * k, -.3), (-.27 * k, -.06)], .08)
    return [P(at(slab(up(1.), .18, .09), 0, .3, 0), '#8FDB35', .32, glow=.08), P(union(*[at(slab(box2(.35, .1, .08), .18, .08), 0, y, 0) for y in (-.32, -.66)]), '#5FAE1E', .35), P(at(slab(poly2([(-.3, .0), (0, .3), (.3, .0)], .035), .05, .03), 0, .42, .17), '#E4FFC0', .3, glow=.3)]
def step_lean():
    """A feather: lighter, cooler, cheaper."""
    a = [(-.02, -.62), (-.3, -.3), (-.36, .1), (-.24, .5), (.06, .86), (.3, .5), (.34, .1), (.22, -.3), (.06, -.62)]
    vane = minus2(poly2(a, .05), poly2([(-.5, -.02), (-.2, .1), (-.5, .08)], .015), poly2([(.5, .24), (.18, .3), (.5, .34)], .015), poly2([(.5, -.2), (.16, -.08), (.5, -.1)], .015))
    bend = lambda f: (lambda p: f(np.stack([p[:, 0] - .16 * (p[:, 1] ** 2), p[:, 1], p[:, 2] - .12 * p[:, 0] ** 2], -1)) * .85)
    def pt(p, N, c): k = np.abs(((p[:, 1] - np.abs(p[:, 0]) * .8) / .2) % 1 - .5) < .1; return np.where(k[:, None], lin('#3F92FF', .85), lin('#7CC6FF', .85))
    return turn([painted(bend(slab(vane, .08, .06)), pt, .5), P(bend(union(capsule((0, -.95, 0), (0, -.5, .02), .055), capsule((0, -.5, .05), (0, .6, .07), .05, .025))), WHITE, .4, glow=.1)], 0, 0, -30)
def step_refine(): return turn([gem('#FFB02E')], -4, 10, -8, 0, 0, 0, 1.15) + [spark(-.66, .5, .2, .24), spark(.7, -.34, .3, .17), spark(.62, .62, .1, .13)]
def pin():
    return turn([P(union(at(cyl(.4, .1, .07), 0, .6, 0), smooth(.08, at(cone(.3, .22, .24, .04), 0, .28, 0), at(cyl(.46, .08, .06), 0, .02, 0))), RED, .3), P(capsule((0, -.05, 0), (0, -.82, 0), .06, .02), STEEL, .25, metal=.4), P(rot(E3(.06, .16, .04, -.1, .32, .22), 0, 0, 0), '#FFB3A8', .2, glow=.4)], 0, 0, -32)
def sign():
    line = lambda t: (-.72 + 1.05 * t, -.66 + .13 * np.sin(t * 15) * (1 - .55 * t), 0)
    pen = [P(capsule((0, .3, 0), (0, 1.02, 0), .165, .14), '#5B3FE0', .3), P(at(cyl(.18, .06, .03), 0, .24, 0), GOLD, .28, metal=.3), P(at(cone(.02, .15, .2, .01), 0, .0, 0), '#F2C65A', .25, metal=.35), P(capsule((0, -.15, .06), (0, .06, .12), .02), INK), P(capsule((.17, .62, .1), (.17, 1.0, .1), .04), GOLD, .28, metal=.3)]
    return [P(at(rbox((.86, .42, .05), .05), -.05, -.6, -.1), '#FFF6E4', .6), P(tube([line(i / 26) for i in range(27)], .05), '#2F6BFF', .4)] + turn(pen, 14, 0, -34, .36, -.5, .1)


# ---- talents
def tal_owl():
    b = smooth(.12, E3(.56, .62, .44, 0, -.14, 0), E3(.54, .42, .42, 0, .3, 0)); ear = both(rot(cone(.17, .03, .2, .03), 0, 0, 0), .36, .7, 0)
    return [P(union(b, ear), '#7A5BD8', .6), P(union(both(rot(E3(.16, .42, .3), 0, 0, 8), .54, -.2, 0)), '#5A3DB8', .6), P(E3(.34, .38, .14, 0, -.3, .36), '#D9C8FF', .6), P(both(slab(circle2(.235), .06, .04), .22, .32, .39), '#FFD23E', .3, glow=.3), P(both(E3(.115, .125, .06), .2, .32, .45), '#1D1A22', .1), P(both(sphere(.035), .165, .38, .51), WHITE, .2, glow=.8),
            P(at(rot(cone(.02, .1, .1, .02), -20, 0, 0), 0, .14, .48), '#FF8A2B', .4), P(union(*[E3(.07, .06, .1, x, -.74, .28) for x in (-.27, -.14, .14, .27)]), '#FF8A2B', .4)]
def tal_cool():
    arm = u2(line2([(0, 0), (0, .8)], .085), line2([(-.24, .7), (0, .46), (.24, .7)], .07)); f = lambda q: np.minimum.reduce([arm(np.stack([q[:, 0] * np.cos(a) - q[:, 1] * np.sin(a), q[:, 0] * np.sin(a) + q[:, 1] * np.cos(a)], -1)) for a in np.arange(6) * np.pi / 3])
    return [P(slab(f, .13, .07), '#7FE4FF', .2, glow=.25), P(slab(ngon2(6, .22, .04, 30), .2, .07), WHITE, .25, glow=.2)]
def tal_packer():
    c = lambda x, y: at(rbox((.215, .215, .16), .06), x, y, .06); tray = cut(rbox((.92, .92, .18), .1), at(rbox((.75, .75, .3), .05), 0, 0, .2))
    pos = {0: [(0, 0), (1, 0), (0, 1)], 1: [(2, 0), (2, 1), (1, 1)], 2: [(0, 2), (1, 2)]}
    return [P(tray, '#8A5AF0', .4)] + [P(union(*[c((i - 1) * .47, (j - 1) * .47) for i, j in v], *[at(rbox((.12, .12, .15), .03), ((a[0] + b[0]) / 2 - 1) * .47, ((a[1] + b[1]) / 2 - 1) * .47, .05) for a in v for b in v if abs(a[0] - b[0]) + abs(a[1] - b[1]) == 1]), col, .35) for (k, v), col in zip(pos.items(), (BLUE, CORAL, LIME))] + turn([P(rbox((.215, .215, .16), .06), AMBER, .35, glow=.12)], 0, 0, -14, .56, .58, .46)
def tal_frugal():
    purse = smooth(.14, E3(.7, .5, .36, 0, -.3, 0), at(rbox((.42, .2, .22), .15), 0, .12, 0))
    return [P(purse, '#2FAE6A', .55), P(union(tube([(-.44, .2, .1), (-.4, .34, .1), (0, .42, .1), (.4, .34, .1), (.44, .2, .1)], .075), both(sphere(.11), .11, .52, .1)), GOLD, .28, metal=.35), P(union(*[capsule((-.5 + i * .5 - .1 * (i - 1), -.62 + .06 * abs(i - 1), .3), (-.3 + i * .3, -.08, .32), .03) for i in range(3)]), '#1E7A48', .5)] + turn(coin(.28, .08), 0, 0, 10, .5, -.42, .46)
def tal_perfect():
    a = V(.58, -.6, 0); return [P(at(ring(.52, .11), -.16, .18, 0), '#8D5CF5', .3), P(at(slab(circle2(.47), .05, .03), -.16, .18, -.03), '#CFF4FF', .12, spec=1, glow=.25), P(capsule((.26, -.24, 0), (.36, -.34, 0), .09), STEEL, .3, metal=.3), P(capsule((.4, -.38, 0), (.76, -.74, 0), .15), AMBER, .38),
                                P(at(slab(line2([(x * .8, y * .8) for x, y in TICK], .095), .08, .05), -.17, .19, .08), '#5DB51E', .3, glow=.15)]
def tal_show():
    hat = union(at(cone(.42, .5, .4, .05), 0, .14, 0), at(cyl(.8, .06, .05), 0, -.3, 0)); return turn([P(hat, '#5B49B8', .35), P(at(cone(.445, .465, .11, .02), 0, -.12, 0), '#FF3F7A', .4), P(at(slab(star2(5, .24, .12, .03), .06, .04), 0, .2, .46), '#FFD23E', .3, glow=.35)], 8, 0, -12) + [spark(-.66, .62, .1, .2), spark(.72, .3, .2, .16), P(capsule((-.72, -.72, .3), (.42, -.62, .3), .065), '#201A44', .3), P(union(capsule((-.76, -.72, .3), (-.6, -.71, .3), .075), capsule((.34, -.63, .3), (.5, -.61, .3), .075)), WHITE, .35)]
def tal_steady():
    bar = cut(rbox((.92, .27, .2), .07), at(rbox((.34, .15, .3), .06), 0, .04, .2)); return turn([P(bar, '#FFB52E', .38), P(at(rot(cyl(.13, .36, .05), 0, 0, 90), 0, .04, .1), '#A8F04A', .1, spec=1, glow=.4), P(at(rot(E3(.13, .065, .05), 0, 0, 0), 0, .08, .22), WHITE, .2, glow=.8), P(union(*[at(rot(torus(.135, .025), 0, 0, 90), x, .04, .1) for x in (-.17, .17)]), INK), P(both(slab(circle2(.13), .05, .03), .64, .0, .19), '#7A3E08', .4), P(both(rbox((.05, .28, .21), .04), .9), '#E8492A', .4)], 0, 0, 0) + \
        [P(both(smooth(.05, E3(.17, .2, .16, 0, -.42, .06), *[capsule((i * .1 - .15, -.3, .24), (i * .1 - .15, -.14, .27), .055) for i in range(4)]), .6), SKIN[0], .55), P(both(at(rbox((.17, .12, .15), .07), 0, -.64, .04), .6), TEAL, .5)]
def tal_kobbel():
    tb = lambda s: turn([P(at(rot(cone(.31, .2, .42, .05), 90, 0, 0), 0, 0, .0), '#E8492A', .35), P(at(ring(.29, .07), 0, 0, .42), '#4A1A16', .4), P(E3(.26, .26, .08, 0, 0, .4), '#6FD8FF', .08, spec=1, glow=.35), P(E3(.06, .09, .03, -.09, .1, .47), WHITE, .2, glow=.8), P(at(rot(cyl(.2, .1, .04), 90, 0, 0), 0, 0, -.5), '#4A1A16', .4)], 0, s * 5, 0, s * .34)
    return turn(tb(-1) + tb(1) + [P(union(at(rbox((.12, .09, .22), .05), 0, .05, -.05)), '#4A1A16', .4), P(at(rot(cyl(.1, .09, .03), 0, 0, 90), 0, .18, -.05), '#FFC23E', .35)], 16, -16, 0)
def tal_battery():
    return turn([P(rbox((.5, .66, .3), .16), WHITE, .35), P(at(rbox((.515, .4, .315), .12), 0, -.2, 0), BLUE, .32), P(at(rbox((.2, .1, .15), .06), 0, .74, 0), STEEL, .28, metal=.4), P(at(slab(heart2(.62), .11, .08), 0, -.04, .34), '#FF3F6E', .25, glow=.12)], 0, 0, -8)
def tal_pixel():
    lid = poly2([(-.84, 0), (-.5, .33), (0, .48), (.5, .33), (.84, 0), (.5, -.33), (0, -.48), (-.5, -.33)], .06); b = lambda q, s: np.maximum(np.abs(q[:, 0]), np.abs(q[:, 1])) - s
    def iris(q):       # a stepped, square iris
        return np.minimum(np.maximum(np.abs(q[:, 0]) - .36, np.abs(q[:, 1]) - .2), np.maximum(np.abs(q[:, 0]) - .2, np.abs(q[:, 1]) - .36))
    return [P(slab(lid, .14, .08), WHITE, .3), P(slab(lambda q: np.maximum(lid(q) - .1, -(lid(q) + .005)), .19, .06), '#1F8F86', .4), P(at(slab(iris, .08, .025), 0, 0, .12), '#2FD3C0', .3, glow=.2), P(at(rbox((.16, .16, .05), .02), 0, 0, .2), '#17203A', .2), P(at(rbox((.065, .065, .04), .015), -.1, .1, .25), WHITE, .2, glow=.8)] + \
           [P(union(*[at(rbox((.085, .085, .08), .025), x, y, 0) for x, y in ((-.42, .72), (0, .86), (.42, .72))]), c, .35, glow=.15) for c in ('#1F8F86',)]
def tal_code():
    b = [P(capsule((0, .02, 0), (0, 1.1, 0), .07), '#C9803F', .5), P(at(cyl(.16, .1, .05), 0, -.04, 0), CORAL, .4), P(at(cone(.4, .15, .26, .05), 0, -.36, 0), '#FFD23E', .6), P(union(*[capsule((.13 * i, -.18, .2 + .0 * i), (.26 * i, -.58, .32 - .05 * abs(i)), .025) for i in (-1, 0, 1)]), '#B87A10', .5)]
    win = [P(rbox((.8, .62, .09), .1), '#5468B8', .4), P(at(rbox((.7, .52, .03), .06), 0, 0, .075), '#1E2A55', .3), P(union(at(rbox((.24, .06, .04), .035), -.36, .32, .11), at(rbox((.2, .06, .04), .035), -.2, .08, .11), at(rbox((.26, .06, .04), .035), -.14, -.16, .11), at(rbox((.2, .06, .04), .035), -.4, -.4, .11)), LIME, .3, glow=.4)]
    return turn(win, 0, 0, 0, -.1, .1, -.1) + turn(b, 0, 0, -30, .2, -.16, .3, .86)
def tal_breath():
    def curl(y, L, r, s): return line2([(-.85, y), (L, y)], .1), arc2(r, .1, -90, 150) if s > 0 else arc2(r, .1, -150, 90)
    out = []
    for (y, L, r, s), c in zip(((.18, .2, .27, 1), (-.12, .5, .21, 1), (-.42, .1, .2, -1)), ('#8FE4FF', '#4CB8FF', '#8FE4FF')):
        l, a = curl(y, L, r, s); out.append(P(slab(u2(l, lambda q, a=a, L=L, y=y, r=r, s=s: a(q - V(L, y + s * r))), .12, .08), c, .35, glow=.12))
    return out
def tal_spark():
    ray = lambda a, l0, l1, w: capsule((l0 * np.cos(a), l0 * np.sin(a), 0), (l1 * np.cos(a), l1 * np.sin(a), 0), w, w * .55); A = np.arange(10) * np.pi / 5 + .3
    return turn([P(capsule((0, -1.25, 0), (0, -.1, 0), .055), STEEL, .3, metal=.3), P(union(*[ray(a, .2, .74 if i % 2 else .54, .075) for i, a in enumerate(A)]), '#FF9F1C', .35, glow=.6), P(at(slab(star2(8, .36, .22, .03), .12, .06), 0, 0, .06), '#FFE14A', .3, glow=.7), P(at(sphere(.15), 0, 0, .16), WHITE, .2, glow=.9), P(union(*[at(sphere(.06), .9 * np.cos(a), .9 * np.sin(a), 0) for a in A[1::2] + .31]), '#FFD23E', .3, glow=.7)], 0, 0, -30, 0, .3, 0)
def tal_teacher():
    apple = smooth(.12, *[at(sphere(.33), x, .24, z) for x, z in ((-.13, 0), (.13, 0), (0, .1))], E3(.3, .26, .3, 0, .08, 0))
    bk = lambda y, c, w, dx: [P(at(rbox((w, .11, .46), .05), dx, y, 0), c, .4), P(at(rbox((w - .05, .07, .46), .03), dx + .03, y, .025), '#FFFDF6', .6)]
    return bk(-.62, '#2F8BFF', .74, 0) + bk(-.38, '#FFB02E', .64, .05) + [P(at(apple, 0, .02, 0), '#F23A3A', .22), P(capsule((0, .5, 0), (.06, .74, 0), .045), '#7A4A20', .5), P(at(rot(E3(.19, .05, .1), 0, 0, 28), .23, .7, 0), '#5CC23A', .4), P(rot(E3(.05, .11, .03, -.2, .36, .3), 0, 0, -10), WHITE, .2, glow=.7)]
def tal_finish():
    up = smooth(.12, at(rbox((.3, .46, .25), .14), -.5, .1, 0), E3(.62, .3, .27, .12, -.2, 0), E3(.3, .22, .25, .56, -.24, 0)); up = cut(up, at(cyl(.2, .3, .04), -.5, .66, 0))
    sole = smooth(.08, at(rbox((.42, .1, .28), .09), -.42, -.46, 0), at(rbox((.5, .09, .29), .08), .4, -.47, 0)); lace = union(*[capsule((-.12 + i * .17, .13 - i * .07, .16), (-.03 + i * .17, .08 - i * .07, -.14), .035) for i in range(3)])
    wing = union(*[at(rot(E3(.34 - i * .06, .085, .06), 0, 0, 152 - i * 14), -.72 - .02 * i, .28 - i * .19, .29) for i in range(3)])
    return turn([P(up, RED, .4), P(sole, WHITE, .4), P(union(lace, wing), SOFT, .4, glow=.12), P(at(rot(rbox((.24, .055, .03), .025), 0, 0, 20), .1, -.2, .27), '#FFD23E', .35, glow=.2)], 0, 0, 8)


NAMES = '''line_memory line_storage line_camera line_software line_extras skill_circuit skill_craft skill_code job_ideas job_big job_phone job_rest job_course energy step_strong step_lean step_refine pin sign
tal_owl tal_cool tal_packer tal_frugal tal_perfect tal_show tal_steady tal_kobbel tal_battery tal_pixel tal_code tal_breath tal_spark tal_teacher tal_finish'''.split()


def make_one(job):
    name, folder, size, ss = job; t = time.time(); parts = globals()[name]()
    if isinstance(parts, tuple): parts, kw = parts; kw = fit_pad(parts, size, size, pad=.06, **kw); kw.pop('pad', None)
    else: kw = fit(parts)
    path = Path(folder) / f'{name}.png'; solid(render(parts, size=size, ss=ss, **kw)).save(path, optimize=True); return name, path.stat().st_size, time.time() - t


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('names', nargs='*'); ap.add_argument('--draft', action='store_true'); ap.add_argument('--out', default=str(OUT)); ap.add_argument('--jobs', type=int, default=4); o = ap.parse_args()
    todo = [n for n in NAMES if not o.names or n in o.names or any(q.endswith('_') and n.startswith(q) for q in o.names)]
    if not todo: sys.exit('no such picture')
    Path(o.out).mkdir(parents=True, exist_ok=True); failed = 0
    with ProcessPoolExecutor(max(1, min(o.jobs, 4))) as ex:
        for n, f in [(n, ex.submit(make_one, (n, o.out, 128 if o.draft else SIZE, 1 if o.draft else 2))) for n in todo]:
            try: print('%-15s %6d bytes %5.1f s' % f.result(), flush=True)
            except Exception as e: failed += 1; print(n, 'FAILED', repr(e), flush=True)
    sys.exit(1 if failed else 0)
