"""Package (e) of 0.3.0: desks, chapter pictures, the test photo, the door, the photo book, new events and cards, and the
rooms with a clear floor for the desks and the helpers of each building in the back.

    python art_story.py                    render everything, final quality
    python art_story.py card_* desk_code   some of them (wildcards allowed)
    python art_story.py --draft --out DIR [names]    half size, no smoothing
    python art_story.py --spots            places as fractions of the picture (faces of the test photo, room spots)

Same kit as art_scenes.py; each function returns (shapes, camera and light).
"""
import os
os.environ.setdefault('OMP_NUM_THREADS', '1'); os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import fnmatch, sys, time
from concurrent.futures import ProcessPoolExecutor, as_completed
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import art_scenes as old
from art_scenes import *

OUT = old.OUT
S, SPOTS = {}, {}
def scene(f): S[f.__name__] = f; return f
def spots(n, **k): SPOTS[n] = k
def size(n):
    if n.startswith('desk_'): return 256, 192
    if n.startswith(('chapter_', 'room_')): return 1280, 576
    if n.startswith('card_'): return 960, 540
    if n == 'scene_testphoto': return 640, 480
    if n in ('ev_course', 'ev_talent'): return 640, 360
    return 960, 432
def limit(n): return 700_000 if size(n)[0] == 1280 else 60_000 if n.startswith('desk_') else 260_000 if size(n)[1] == 432 else 300_000 if n.startswith('card_') else 220_000

ICONS8 = (CORAL, GOLD, LIME, SKY, VIOLET, PINK, TEAL, '#FF9A4E', '#5B7BF0')
def tface(kind='happy', y=.05, z=.1, c='#1E2A4A', s=1.):
    """A face on a touchscreen."""
    e = many(*[(arc(.05, .02, 65) if kind == 'happy' else egg(.034, .054, .016)).at(q * .11, .07, 0) for q in (-1, 1)])
    m = arc(.08, .02, 55).at(0, -.17, 0) if kind == 'sad' else ball(.045).at(0, -.1, 0) if kind == 'wow' else arc(.09, .02, 58).rot(0, 0, 180).at(0, .02, 0)
    return (e + m).sc(s).at(0, y, z).m(c)
def touch(c='#3A4468', scr='#BFE9FF', apps=0, full=False, key=True, glow=.5, paint=None, dead=False):
    """Touch phone, centred, 1.3 tall. apps: number of app tiles; full: no borders (after 2017)."""
    h = .59 if full else .47; gl = 0 if dead else glow
    g = box(.35, .64, .065, .1 if not full else .12).m(c, rough=.28, metal=.2) + box(.325, .615, .03, .085).at(0, 0, .045).m('#151628', rough=.12)
    g += box(.295, h, .02, .03 if not full else .07).at(0, 0, .063).m(mat(scr, glow=gl, rough=.15, paint=paint))
    if key and not full: g += cyl(.04, .014, .01).rot(90).at(0, -.545, .078).m('#2FD3C0', rough=.3, glow=.15)
    if full: g += ball(.022).at(0, h - .045, .078).m('#151628')
    return g + many(*[box(.062, .062, .018, .03).at((i % 3 - 1) * .185, h - .13 - i // 3 * .2, .083).m(ICONS8[i % 9], rough=.4, glow=.25) for i in range(apps)])
def lens(r=.2, c='#16245E'):
    return cyl(r, .06, .03).rot(90).m('#20243C', rough=.3) + ring(r * .93, r * .1).rot(90).at(0, 0, .06).m('#D8E0F0', rough=.25, metal=.6) + cyl(r * .72, .02, .01).rot(90).at(0, 0, .055).m(mat(c, rough=.08, spec=1, glow=.12, paint=lambda p, N, k, r=r: np.where((np.hypot(p[:, 0], p[:, 2]) < r * .3)[:, None], srgb('#0B0F2E'), np.where((np.hypot(p[:, 0], p[:, 2]) < r * .52)[:, None], srgb('#3A5FE0'), k)))) + ball(r * .13).at(-r * .3, r * .32, .075).m('#FFFFFF', glow=.8)
def photo(bg='#8FD0FF', w=.34, h=.26, what=None, frame='#FFF8EC'):
    """A print with a small flat picture on it, in the XY plane."""
    g = box(w + .05, h + .05, .018, .02).at(0, -.0, 0).m(frame, rough=.7) + box(w, h, .012, .01).at(0, 0, .014).m(bg, rough=.6, glow=.2)
    return g + (what.at(0, 0, .03) if what else G())
def heads(n, seed=1, s=.085, y=-.1):
    """Little team for a photo: flat heads and shoulders."""
    r = np.random.RandomState(seed); sk = ('#F0C3A0', '#9A623F', '#5A3420', '#D9A07A', '#C98A5E'); hr = ('#241A1C', '#D9A441', '#E9E6F2', '#8E4A2A', '#3A2A3A'); sh = (CORAL, TEAL, GOLD, VIOLET, SKY, LIME, PINK); g = G()
    for i in range(n):
        x = (i - (n - 1) / 2) * s * 2.15; k, j, q = r.randint(5), r.randint(5), r.randint(7); dy = .02 * (i % 2)
        disc = lambda r, x, y, z, ry=None: egg(r, ry or r, .012).at(x, y, z); h = y + s * .6 + dy
        g += disc(s * 1.05, x, y - s * 1.0 + dy, .0, s * .9).m(sh[(q + i) % 7]) + disc(s * 1.02, x, h + s * .12, .006).m(hr[(j + i) % 5]) + disc(s * .8, x, h - s * .1, .016, s * .82).m(sk[(k + i) % 5]) + many(*[egg(s * .12, s * .16, .008).at(x + e * s * .3, h - s * .05, .027) for e in (-1, 1)]).m(INK) + arc(s * .28, s * .06, 55).rot(0, 0, 180).at(x, h - s * .12, .026).m('#8C3B3B')
    return g
def sunpic(s=1.): return (cyl(.07, .01, .005).rot(90).at(.1, .08, 0).m('#FFE27A', glow=.6) + egg(.24, .13, .012).at(-.12, -.2, .004).m('#4DB85A') + egg(.2, .1, .012).at(.17, -.2, .008).m('#2F9A4C')).sc(s)
def flowerpic(c=PINK): return many(*[ball(.055).at(x, .05 + y, 0) for x, y in around(6, .08)]).m(c) + ball(.05).at(0, .05, .03).m(GOLD) + cap((0, -.03, -.01), (0, -.22, -.01), .015).m('#2F9A4C')
def camphone(c=CORAL):
    """Keypad phone seen from behind, with a camera eye."""
    return smooth(.05, box(.335, .56, .11, .1), cap((-.24, .5, -.02), (-.24, .68, -.02), .055)).m(c, rough=.32) + lens(.13).at(0, .3, .1) + box(.05, .03, .02, .015).at(.2, .3, .11).m('#FFF6D0', glow=.7) + box(.24, .2, .02, .05).at(0, -.22, .1).m(c, rough=.5)
def laptop(c='#C9D3E8', back=True, scr=SKY, mark=None):
    """Open laptop, .9 wide. back: seen from behind."""
    g = box(.45, .025, .3, .02).at(0, .025, 0).m(c, rough=.35, metal=.3); lid = box(.45, .3, .022, .04).m(c, rough=.35, metal=.3)
    if back: return g + (lid + (mark or cyl(.07, .015, .01).rot(90).m('#FFFFFF', glow=.5)).at(0, 0, .03)).rot(12).at(0, .33, .3)
    return g + (lid + box(.41, .26, .012, .02).at(0, 0, .02).m(scr, glow=.55)).rot(-12).at(0, .33, -.3) + box(.38, .01, .16, .01).at(0, .055, -.04).m('#5E6788')
def sock(x=0): return box(.16, .16, .03, .04).m('#FFF6EE', rough=.4) + many(*[ball(.022).at(s * .05, .0, .03) for s in (-1, 1)]).m(INK)
def cat(c='#F0A04E'):
    b = smooth(.1, egg(.3, .2, .2).at(0, .2, 0), ball(.17).at(-.27, .4, .06)); return b.m(c, rough=.8) + many(*[cone(.07, .01, .07, .01).at(-.27 + s * .1, .57, .06) for s in (-1, 1)]).m(c) + tube([(.28, .2, 0), (.45, .3, 0), (.42, .52, 0)], .045).m(c) + many(*[arc(.03, .011, 60).at(-.27 + s * .07, .41, .22) for s in (-1, 1)]).m(INK) + ball(.025).at(-.27, .36, .235).m(PINK)
def rainbow(R, r, half=90): return many(*[arc(R - i * r * 1.9, r, half).m(c, rough=.35, glow=.22) for i, c in enumerate((CORAL, '#FF9A3C', GOLD, LIME, TEAL, SKY, VIOLET))])
def keycap(c='#FFF6EE'): return box(.13, .08, .09, .06).m(c, rough=.4)
def crowd(ps, s=.8): return many(*[p.sc(s) for p in ps])


# ---- desks: seen from the front; the portrait stands behind them --------------------------------------------------
def desk(c, d, top): return box(1.12, .06, .46, .05).at(0, .93, 0).m(top, rough=.4) + box(1.0, .43, .05, .05).at(0, .45, .3).m(c, rough=.5) + many(*[box(.09, .44, .36, .05).at(s * .98, .44, 0) for s in (-1, 1)]).m(d, rough=.5) + box(.94, .035, .03, .02).at(0, .72, .345).m(d, rough=.5)
DESKCAM = dict(look=(0, .8, 0), span=1.92, yaw=0, pitch=12, ground=0.)
@scene
def desk_circuit():
    sign = cyl(.17, .03, .02).rot(90).m(GOLD, rough=.35) + prism([(.03, .13), (-.09, -.02), (-.01, -.02), (-.03, -.13), (.09, .03), (.01, .03)], .02, .01).at(0, 0, .035).m('#5A2E0A')
    bd = box(.27, .025, .17, .02).m('#2F8F63', rough=.5) + box(.09, .03, .08, .015).at(-.05, .04, 0).m(INK) + many(*[ball(.03).at(x, .03, z) for x, z in ((.13, -.08), (.13, .03), (.2, .08))]).m(GOLD, metal=.4)
    return desk('#E8932A', '#B0621A', '#EFB058') + sign.at(0, .42, .37) + lamp('#3F6FE0').sc(.62).at(-.82, .99, -.1) + iron(CORAL).sc(.78).at(.82, .99, .02) + bd.rot(20, 0, 0).at(.42, 1.06, .22), DESKCAM
@scene
def desk_craft():
    sign = cyl(.17, .03, .02).rot(90).m('#D6FFF4', rough=.35) + (cap((-.08, -.08, .04), (.05, .05, .04), .026) + ball(.055).at(.07, .07, .04)).m('#0F5F60')
    pot = cone(.12, .15, .15, .03).at(0, .15, 0).m(CORAL, rough=.5) + many(*[pencil(.17, c).rot(0, 0, 90 + a).at(x, .42, 0) for c, a, x in ((GOLD, 10, -.05), (SKY, -4, .02), (LIME, -14, .08))])
    body = (box(.13, .23, .045, .05).m('#FFFFFF', rough=.5) + box(.09, .08, .02, .02).at(0, .09, .035).m('#2EC4B6')).rot(-10, -14, 0).at(.62, 1.22, 0)
    rl = box(.36, .015, .055, .01).rot(24, 6, 0).at(.28, 1.02, .3).m(GOLD, rough=.5) + many(*[box(.007, .012, .03, .004).rot(24, 6, 0).at(.02 + i * .075, 1.04 - .0 * i, .3) for i in range(8)]).m(INK)
    return desk('#22A79C', '#137A78', '#7FD0BE') + sign.at(0, .42, .37) + pot.at(-.84, .99, 0) + body + body.at(.3, -.02, -.05) + rl, DESKCAM
@scene
def desk_code():
    sign = cyl(.17, .03, .02).rot(90).m('#F0FFD0', rough=.35) + (tube([(-.045, .08, .04), (-.1, 0, .04), (-.045, -.08, .04)], .022) + tube([(.045, .08, .04), (.1, 0, .04), (.045, -.08, .04)], .022)).m('#2F5F1A')
    return desk('#7ABF34', '#4F8A22', '#B4DE7C') + sign.at(0, .42, .37) + laptop('#8C95C0', mark=cyl(.06, .015, .01).rot(90).m(LIME, glow=.6)).sc(.72).at(.62, .99, .02) + mug(VIOLET).sc(.85).at(-.88, .99, .1) + (ball(.12).m(GOLD, rough=.4) + many(*[ball(.022).at(x, .03, .11) for x in (-.04, .04)]).m(INK) + cone(.05, .01, .04, .01).rot(90).at(0, -.02, .14).m('#FF7A2E')).at(-.52, 1.11, .16), DESKCAM
@scene
def desk_empty():
    return desk('#7D76A8', '#5A5488', '#A7A0CC') + chair('#B0A8D8').sc(1.15).at(0, .16, -.62) + plant(pot='#F4F1FF').sc(.42).at(-.84, .99, 0), DESKCAM


# ---- chapters (1280 x 576) ------------------------------------------------------------------------------------------
@scene
def chapter_colour():
    big = (phone(CORAL, '#FFFFFF') + box(.225, .165, .012, .02).at(0, .26, .128).m(mat('#FFFFFF', glow=.6, paint=lambda p, N, c, q=np.stack([srgb(x) for x in (CORAL, GOLD, LIME, TEAL, SKY, VIOLET)]): q[np.clip(((p[:, 0] + .225) / .45 * 6).astype(int), 0, 5)]))).sc(1.55).rot(0, -10, 0).at(1.95, .98, -.1)
    st = cyl(1.0, .1, .05).at(1.95, .1, -.1).m('#7A4FE0', rough=.4) + ring(.95, .035).at(1.95, .19, -.1).m(GOLD, glow=.4)
    grey = many(*[phone(c, s).sc(.62).rot(0, r, 0).at(x, .35, z) for x, z, r, c, s in ((-3.25, -.2, 14, '#8A90A6', '#B8C4B0'), (-2.6, .15, 6, '#A2A8BC', '#B8C4B0'), (-1.8, -.0, 0, TEAL, '#BFF3C8'), (-1.15, .25, -8, GOLD, '#BFF3C8'))])
    rb = rainbow(2.1, .066, 97).at(-.2, .28, -.75)
    ph = photo('#8FD0FF', what=sunpic()).rot(-6, 8, 9).at(-1.15, 1.72, -.3) + photo('#FFE0A0', what=flowerpic()).rot(-4, 4, -12).at(3.2, 2.3, -.4) + photo('#D8C8FF', what=heads(2, 3)).rot(0, -14, 8).at(3.12, 1.3, .1)
    kid = person('#C98A5E', '#2B2024', GOLD, style='curly', mood='happy', L=(-.55, 1.45, .2), R=(.55, 1.55, .15), look=30).sc(.72).at(.35, 0, .35)
    return floor('#5A3FA8', tiles(1.1, '#6246B4'), rough=.35) + wall('#3F2C86', -2.4) + big + st + grey + rb + ph + kid + pip('cheer').sc(.62).at(1.02, 0, .75) + confetti(26, (-1.2, 1.9, -1.4), (3.6, 3.1, -.6), 5, .06), dict(look=(0, 1.42, 0), span=3.4, yaw=0, pitch=9, lamps=[((1.9, 1.5, .8), '#FFE0B0', 1.6, 1.2)])
@scene
def chapter_touch():
    big = touch('#2F55C8', '#9FDCFF', apps=9).sc(1.95).rot(-4, 12, 0).at(.35, 1.42, -.55); tip = (.72, 1.42, -.2)
    rip = many(*[ring(r, .022).rot(90).rot(-4, 12, 0).at(.62, 1.42, -.26) for r in (.22, .36)]).m('#FFFFFF', glow=.75)
    h = smooth(.09, cap((0, 0, 0), (.62, .0, .06), .115, .135), box(.34, .3, .17, .16).at(.95, -.14, .1), *[cap((.62, -.16 - i * .13, .2), (.86, -.18 - i * .12, .24), .1) for i in range(3)], cap((.72, .1, .2), (.42, .26, .22), .085, .075)).m('#C98A5E', rough=.55) + (cap((1.28, -.16, .1), (3.2, -.6, .2), .25, .3) + ring(.24, .07).rot(0, 0, 77).at(1.3, -.165, .1)).m(CORAL, rough=.7)
    keys = many(*[keycap(c).rot(a, a * 2, a * 1.3).at(x, y, z) for x, y, z, a, c in ((-1.35, .09, .6, 10, '#FFF6EE'), (-1.0, .08, .95, 24, '#FFF6EE'), (-1.75, .09, .95, -14, GOLD), (-.75, .52, .5, 40, '#FFF6EE'), (-1.15, .95, .3, -35, '#FFF6EE'), (-.45, .09, .8, 5, '#FFF6EE'), (-1.9, .5, .4, 60, TEAL), (-2.15, .08, .6, 0, '#FFF6EE'), (-1.55, 1.35, .1, 20, CORAL))])
    oldp = (phone('#8A6BE0') + face('happy')).sc(.95).rot(0, 18, 5).at(-2.35, .62, -.35)
    ppl = person('#5A3420', '#1a1518', GOLD, style='curly', mood='wow', L=(-.5, .75, .3), R=(.4, 1.35, .3), look=32).sc(.72).at(-3.15, 0, .05)
    return floor('#23407E', tiles(1.2, '#28488C'), rough=.2) + wall('#1C2F6E', -2.4) + big + rip + h.sc(.9).at(*tip) + keys + oldp + ppl + pip('wow').sc(.62).at(1.45, 0, .55) + cyl(1.25, .08, .05).at(.35, .08, -.55).m('#3F62C8', rough=.3) + ring(1.2, .03).at(.35, .16, -.55).m('#9FE8FF', glow=.7), dict(look=(0, 1.42, 0), span=3.4, yaw=0, pitch=8, lamps=[((.3, 1.6, .5), '#A8E4FF', 2.4, 1.2)], beams=[((-1.2, 4.2, .4), (.35, .4, -.5), .15, 1.1, '#CFEFFF', .5)])
@scene
def chapter_camera():
    big = box(.35, .64, .065, .12).m('#22A79C', rough=.25) + box(.3, .032, .012, .02).at(0, -.5, .062).m('#FFC23E', rough=.3) + smooth(.05, cyl(.17, .04, .03).rot(90).at(-.11, .4, .07), cyl(.12, .04, .03).rot(90).at(.12, .27, .07), cyl(.1, .04, .03).rot(90).at(-.07, .13, .07)).m('#FFF1DC', rough=.35) + lens(.125).at(-.11, .4, .12) + lens(.085).at(.12, .27, .12) + lens(.065).at(-.07, .13, .12) + ball(.032).at(.17, .47, .07).m('#FFF6D0', glow=.9)
    big = big.sc(2.0).rot(0, -20, 0).at(2.3, 1.35, -.2)
    hills = many(egg(3.2, 1.1, .5).at(-2.6, -.1, -3.6), egg(3.4, .85, .5).at(2.6, -.1, -3.8)).m('#4FAE6E', rough=.9) + many(prism([(-1.5, 0), (0, 2.0), (1.4, 0)], .3, .1).at(-1.4, 0, -4.6), prism([(-1.2, 0), (.1, 1.5), (1.3, 0)], .3, .1).at(.5, 0, -4.7)).m('#7A86D8', rough=.9) + many(prism([(-.34, 0), (0, .47), (.33, 0)], .32, .08).at(-1.4, 1.55, -4.58), prism([(-.3, 0), (0, .4), (.3, 0)], .32, .08).at(.58, 1.13, -4.68)).m('#FFFFFF', rough=.8)
    grp = person('#F2C9A8', '#D9591A', '#2F9A4A', style='curly', mood='happy', L=(-.5, 1.6, .15), R=(.45, .75, .25)).sc(.78).at(-2.55, 0, .15) + person('#5A3420', '#241618', '#F2593F', style='bun', mood='happy', apron=GOLD, L=(-.45, .8, .2), R=(.5, 1.6, .15)).sc(.78).at(-1.72, 0, -.2) + person('#C98A5E', '#EDEAE6', '#2C4482', style='short', mood='smile', beard='#EDEAE6', L=(-.4, .75, .25), R=(.42, .6, .15)).sc(.8).at(-.95, 0, .1)
    fr = many(*[(cap((0, 0, 0), (.42 * sx, 0, 0), .035) + cap((0, 0, 0), (0, .42 * sy, 0), .035)).at(x, y, .8) for x, y, sx, sy in ((-3.05, 2.1, 1, -1), (.38, 2.1, -1, -1), (-3.05, .12, 1, 1), (.38, .12, -1, 1))]).m('#FFFFFF', glow=.7)
    return floor('#6CBF62', rough=.9) + hills + big + grp + pip('cheer').sc(.6).at(-.28, 0, .5) + fr + cloud(.6).at(-2.9, 3.0, -4) + cloud(.5).at(.6, 3.1, -4.2) + many(*[flower(c, .22).at(x, 0, z) for x, z, c in ((-3.5, .4, PINK), (-3.3, .8, GOLD), (.75, .7, CORAL), (1.05, .9, '#FFFFFF'), (3.5, .6, PINK))]), dict(look=(0, 1.42, 0), span=3.4, yaw=0, pitch=7, sky=skyfn('#4AA0F0', '#FFE0B8', y0=.35), beams=[((1.85, 2.2, .0), (-1.4, .7, .1), .08, 1.0, '#FFF3C8', .35)])
def foldphone(c='#7A4FE0', a=52, scr=None):
    """Half-folded phone standing like a book; the hinge is upright at x = 0."""
    p = lambda s: (box(.36, .66, .04, .08).m(c, rough=.25, metal=.2) + box(.335, .635, .02, .06).at(0, 0, .03).m('#151628', rough=.1) + box(.325, .605, .012, .04).at(0, 0, .044).m(mat('#8FD0FF', glow=.5, rough=.12, paint=scr(s) if scr else None))).at(s * .37, 0, 0).rot(0, -s * a / 2, 0)
    return p(-1) + p(1) + cyl(.035, .64, .02).m('#D8DEF0', rough=.25, metal=.6)
def halfsun(s):
    def f(p, N, c):
        x = p[:, 0] + (s * .33); y = p[:, 1]; k = np.clip((y + .6) / 1.2, 0, 1)[:, None]; o = srgb('#FFC27A') * (1 - k) + srgb('#6A5AE0') * k; o = np.where((np.hypot(x, y + .02) < .2)[:, None], srgb('#FFF3B0'), o); return np.where((y < -.2 + .07 * np.sin(x * 9))[:, None], srgb('#2F7FD0'), o)
    return f
@scene
def chapter_today():
    gar = garage_out(.45, w='#C06A72').sc(.42).at(-3.1, .02, -1.3) + box(.4, .03, .25, .02).at(-3.3, .02, -.6).m('#E8DCC8')
    path = many(*[box(.24, .02, .17, .02).rot(0, a, 0).at(-2.9 + i * .5, .02, -.35 + .22 * np.sin(i * .9)) for i, a in enumerate((8, -10, 14, -6, 10, -12, 6))]).m('#F6E6D0', rough=.7)
    tw = lambda w, h, c, x, z: (box(w, h / 2, .5, .08).at(0, h / 2, 0).m(mat('#8FD8F0', glow=.32, rough=.2, paint=fade('#D8F6FF', 1, -h / 2, h / 2))) + many(*[box(w + .03, .035, .53, .02).at(0, (i + 1) * h / 6, 0) for i in range(6)]).m(c) + many(*[box(.03, h / 2, .52, .015).at(q * w * .5, h / 2, 0) for q in (-1, 0, 1)]).m(c)).at(x, 0, z)
    camp = tw(.62, 2.45, '#FFFFFF', 2.55, -1.5) + tw(.5, 1.9, '#FFFFFF', 3.55, -1.2) + tw(.45, 1.5, '#FFFFFF', 1.6, -1.9) + star(.26, GOLD, .4).at(2.55, 2.73, -1.4)
    fp = foldphone('#7A4FE0', 78, halfsun).sc(1.5).rot(-4, 4, 0).at(.05, 1.18, .0) + cyl(1.05, .08, .05).at(.05, .08, .05).m('#FFFFFF', rough=.4) + ring(1.0, .03).at(.05, .16, .05).m(GOLD, glow=.6)
    ppl = person('#8D5A3C', '#2A1A20', '#8A4FE8', style='bun', mood='happy', L=(-.5, .7, .2), R=(.55, 1.55, .15), look=-25).sc(.66).at(1.75, 0, .35) + person('#F0C3A0', '#1A1822', '#7ADBB4', style='long', mood='happy', L=(-.5, .9, .3), R=(.45, .7, .2), look=-25).sc(.66).at(2.45, 0, .1) + person('#E8B48E', '#EDEAE6', '#7A4426', style='side', mood='smile', glasses=True, L=(-.4, .7, .2), R=(.4, .7, .2), look=20).sc(.66).at(-1.75, 0, .2)
    ex = many(*[tree(1.1 + .2 * (i % 2)).at(x, 0, z) for i, (x, z) in enumerate(((-4.1, -1.6), (-1.95, -1.7), (-1.2, -2.1), (.9, -2.0), (3.95, -.5)))]) + egg(5, .7, .6).at(-2.5, -.1, -4.8).m('#5FB87A', rough=.9) + egg(5, .55, .6).at(3, -.1, -4.6).m('#4FA86E', rough=.9)
    return floor('#7FCB74', rough=.9) + gar + path + camp + fp + ppl + pip('happy').sc(.58).at(-1.08, 0, .7) + ex, dict(look=(0, 1.42, 0), span=3.4, yaw=0, pitch=8, sky=skyfn('#5A6FE0', '#FFD0A8', mid='#C79AE0', y0=.3))


# ---- the team ---------------------------------------------------------------------------------------------------------
@scene
def scene_testphoto():
    spots('scene_testphoto', face_1=(-.96, 0, .55), face_2=(-.33, 0, .7), face_3=(.33, 0, .7), face_4=(.96, 0, .55))
    lp = cap((1.42, 0, -.7), (1.42, 1.95, -.7), .035).m(INK) + cone(.36, .2, .2, .04).at(1.42, 2.1, -.7).m(GOLD, rough=.6, glow=.35) + ball(.13).at(1.42, 1.9, -.7).m('#FFF3C8', glow=.95) + cyl(.24, .03, .02).at(1.42, .03, -.7).m(INK)
    sh = shelf(.62, .05, .2, '#F0A050').at(-.75, 1.95, -1.35) + phone(CORAL).sc(.24).at(-1.1, 2.12, -1.3) + touch(SKY, apps=6).sc(.24).at(-.75, 2.12, -1.3) + trophy().sc(.32).at(-.38, 1.95, -1.3)
    return floor('#C08A5E', planks(.6, 0, .05, .85)) + wall('#3FA7A0', -1.5, skirt='#F4F8EE') + glassw(.45, .42, '#6FB9FF', '#FFE2B8', .6).at(.45, 1.98, -1.45) + lp + sh + plant(pot=CORAL).sc(1.0).at(-1.62, 0, -.7) + bunting(-2.0, 2.0, 2.72, .2, 11, s=.1).at(0, 0, -1.3), dict(look=(0, 1.28, 0), span=2.75, yaw=0, pitch=6, lamps=[((1.3, 1.75, -.4), '#FFE0A0', 2.4, 1.1)])
@scene
def hire_door():
    """The wide open door. The client puts the three portraits into it (see --spots)."""
    spots('hire_door', face_1=(-1.02, .0, -.2), face_2=(0, .0, -.2), face_3=(1.02, .0, -.2), top=(0, 2.4, -.2))
    fr = (many(*[box(.1, 1.3, .16, .05).at(s * 1.72, 1.3, 0) for s in (-1, 1)]) + box(1.82, .1, .16, .05).at(0, 2.62, 0)).m(CREAM)
    hole = cut(box(14, 3.2, .1, .01).at(0, 3, -.15), box(1.7, 1.3, .5, .02).at(0, 1.3, -.15)).m('#7450AC', rough=.85) + many(*[box(3, .1, .04, .03).at(s * 4.8, .1, -.02) for s in (-1, 1)]).m(CREAM)
    out = many(*[house(.62, h, .3, c, win='#FFF0B0', glow=.7, aw=a).at(x, 0, -3.4) for x, h, c, a in ((-2.0, 2.0, '#E8788A', None), (-.62, 1.5, '#F2A65E', CORAL), (.8, 2.1, '#8A78D8', None), (2.1, 1.6, '#5FB8A8', GOLD))]) + lamppost(1.6).at(-1.25, 0, -2.0) + tree(1.5).at(1.35, 0, -2.4) + box(6, .02, .5, .01).at(0, .01, -1.6).m('#C8B8E0')
    leaf = (box(.8, 1.24, .05, .04).at(.8, 1.24, 0).m('#E0584A', rough=.45) + many(*[box(.56, .42, .03, .04).at(.8, y, .04) for y in (.66, 1.75)]).m('#F0776A') + ball(.07).at(1.45, 1.2, .1).m(GOLD, metal=.5, rough=.3)).rot(0, -48, 0).at(1.76, 0, .1)
    mat_ = box(1.3, .025, .34, .02).at(0, .025, .5).m(mat('#C8553D', rough=.95, paint=stripes(.16, '#E9A04A', 0)))
    bag = toolbox(TEAL).sc(.7).at(-2.12, 0, .42) + (box(.3, .22, .1, .06).at(0, .24, 0).m('#8A4F2A', rough=.6) + arc(.1, .025, 90).at(0, .46, 0).m('#5B3A2C') + box(.31, .025, .11, .01).at(0, .3, 0).m(GOLD, metal=.4)).rot(0, 12, 0).at(-2.05, 0, .0)
    bell = (cone(.2, .07, .14, .04) + ball(.05).at(0, -.16, 0) + ball(.05).at(0, .16, 0)).m(GOLD, metal=.5, rough=.25).at(-2.4, 2.15, -.02) + many(*[arc(.3 + i * .12, .022, 28).rot(0, 0, 90 * s).at(-2.4, 2.12, 0) for s in (-1, 1) for i in range(2)]).m('#FFE27A', glow=.5)
    return floor('#A8683E', planks(.7, 0)) + hole + fr + out + leaf + mat_ + bag + bell + pip('wave').sc(.6).at(-2.72, 0, .3), dict(look=(0, 1.32, 0), span=2.95, yaw=0, pitch=7, sky=skyfn('#5FA8F0', '#FFE0B0', y0=.3), lamps=[((0, 1.9, .5), '#FFD890', 1.4, 1.0)])
@scene
def book_photos():
    pg = many(*[box(1.35, .035, .95, .03).rot(0, 0, s * 4).at(s * 1.36, .14, 0) for s in (-1, 1)]).m('#D8C4A0', rough=.9) + many(*[box(1.42, .03, 1.02, .03).rot(0, 0, s * 4).at(s * 1.42, .07, 0) for s in (-1, 1)]).m('#8E2F78', rough=.5) + cyl(.06, 1.0, .03).rot(90).at(0, .08, 0).m('#6A1F5A')
    lay = lambda g, x, z, a: g.sc(1.28).rot(-90, 0, 0).rot(0, a, 0).rot(0, 0, 4 * np.sign(x)).at(x, .185 + abs(x) * .035 - .04, z)
    hs = lambda c, r: (box(.17, .1, .02, .01).at(0, -.02, 0).m(c) + prism([(-.21, 0), (.21, 0), (0, .13)], .02, .01).at(0, .08, 0).m(r) + box(.06, .07, .02, .01).at(0, -.05, .015).m('#FFB45E', glow=.4)).at(0, .08, 0)
    tw = (box(.09, .2, .02, .01).at(-.06, .03, 0) + box(.07, .13, .02, .01).at(.12, -.04, 0)).m('#E8FBFF', glow=.35)
    P = lay(photo('#5A4A9E', .42, .3, hs(CORAL, '#33406E').at(-.18, .06, -.01) + heads(3, 2, .07, -.12).at(.1, 0, 0)), -2.0, -.42, 6) + lay(photo('#D9694E', .42, .3, heads(4, 5, .08, -.08)), -.73, -.36, -4) + lay(photo('#8FC0EC', .42, .3, heads(5, 7, .07, -.08)), -1.36, .47, 3) + \
        lay(photo('#5B4FB8', .42, .3, heads(5, 9, .072, -.1) + heads(4, 4, .06, .08).at(0, .02, -.007)), .73, -.36, 4) + lay(photo('#7FCB9A', .42, .3, tw.at(-.2, .1, -.01) + heads(4, 12, .072, -.12).at(.05, 0, 0)), 2.0, -.42, -6)
    big = lay(photo('#FFC27A', .5, .34, heads(6, 21, .075, -.12) + heads(5, 15, .066, .06).at(0, .02, -.007)), 1.38, .48, -3)
    ex = mug(TEAL).sc(1.1).at(-1.55, 0, -1.5) + pip('happy').sc(.78).at(2.35, 0, -1.55) + trophy().sc(.78).at(-2.5, 0, -1.5) + phone(CORAL).sc(.66).rot(-10, 10, 0).at(-.55, .38, -1.6) + touch('#7A4FE0', apps=9, full=True).sc(.66).rot(-10, -8, 0).at(.75, .4, -1.6)
    return floor('#8A4F3A', planks(.9, 2, .05, .8), rough=.4) + wall('#5A2F6E', -3.0) + pg + P + big + ex, dict(look=(0, .3, -.28), span=2.9, yaw=0, pitch=36, lamps=[((-1.0, 2.2, .4), '#FFD9A0', .7, 1.8)])
@scene
def ev_dropped():
    r = box(1.7, 1.25, .04, .03).at(0, 1.25, -.35).m('#E8D8F4', rough=.7) + many(*[box(1.7, .045, .3, .03).at(0, y, -.05) for y in (.62, 1.4, 2.18)]).m('#FFFFFF', rough=.5) + many(*[box(.06, 1.3, .34, .04).at(s * 1.72, 1.3, -.05) for s in (-1, 1)]).m(TEAL)
    ps = many(*[(phone(c) if i % 2 else phone(c, '#BFF3C8')).sc(.44).at(x, y + .33, 0) for i, (x, y, c) in enumerate(((-1.3, 1.4, SKY), (-.72, 1.4, GOLD), (.98, 1.4, LIME), (1.4, 1.4, VIOLET), (-1.25, .62, PINK), (-.55, .62, TEAL), (.15, .62, GOLD), (.85, .62, SKY)))])
    gap = (cyl(.22, .012, .008).at(.15, 1.45, .02)).m('#C9B8E0') + box(.16, .07, .015, .015).at(.15, 1.4, .27).m(CORAL)
    kp = person('#D9A07A', '#5A2E1E', '#22A79C', style='tail', mood='sad', apron=CREAM, L=(-.62, .98, .42), R=(.05, .92, .5), look=-20, tilt=-5).at(2.4, 0, .1)
    bx = openbox(.36, .24, .28).at(1.63, .74, .55) + (phone(CORAL) + face('sad')).rot(-6, 0, -8).sc(.62).at(1.63, 1.32, .5)
    dn = arrow(CORAL, .34, .085).rot(0, 0, 0).at(.15, 2.0, .3)
    return floor('#C98A6A', tiles(.7, '#D99A78')) + wall('#8E5AA8', -.8) + r.at(-1.1, 0, 0) + ps.at(-1.1, 0, 0) + gap.at(-1.1, 0, 0) + dn.at(-1.1, -.12, .1) + kp + bx, dict(look=(0, 1.25, 0), span=2.8, yaw=0, pitch=8)
@scene
def ev_course():
    bd = box(1.25, .72, .03, .03).m('#1F6B5C', rough=.8) + cut(box(1.32, .79, .05, .04), box(1.25, .72, .2, .01)).m('#C98647') + tube([(-.95, -.35, .04), (-.55, -.05, .04), (-.2, -.15, .04), (.2, .35, .04)], .028).m(GOLD, glow=.3) + star(.15, '#FFE27A', .5, .02).at(.32, .45, .04) + (tube([(.55, -.3, .04), (.55, .3, .04), (1.0, .3, .04), (1.0, -.3, .04), (.55, -.3, .04)], .02) + cap((.65, .1, .04), (.9, .1, .04), .02) + cap((.65, -.08, .04), (.8, -.08, .04), .02)).m('#E8FFF4')
    t = person('#5A3420', '#A9A5AD', '#2F7FD0', style='curly', mood='happy', glasses=True, L=(-.62, 1.5, .1), R=(.4, .8, .25), look=20).sc(.95).at(1.35, 0, -.55)
    st = person('#F2C9A8', '#D9591A', '#2F9A4A', style='short', mood='wow', L=(-.32, .92, .42), R=(.5, 1.75, .1), look=16).sc(.86).at(-1.05, .02, .0)
    d = table(.62, .72, .36, '#FFC26A').at(-1.05, 0, .45) + (book(.24, .035, .17, CORAL)).at(-1.25, .72, .5) + book(.24, .03, .17, SKY).rot(0, 12, 0).at(-1.25, .79, .5) + mug(TEAL).sc(.55).at(-.68, .72, .5)
    return floor('#A8683E', planks(.6, 0)) + wall('#F0A860', -1.4, skirt='#8E4A3A') + bd.at(.0, 1.72, -1.3) + t + st + d + (ball(.1).m('#F03A3A', rough=.25) + cap((0, .08, 0), (.02, .16, 0), .015).m(WOOD2)).at(-.98, .84, .55) + gradcap().sc(.7).rot(0, 20, -8).at(1.33, 1.92, -.55), dict(look=(0, 1.2, 0), span=2.5, yaw=2, pitch=8)
@scene
def ev_talent():
    p = person('#9A623F', '#241A1C', CREAM, style='band', mood='happy', apron=TEAL, L=(-.62, 1.6, .15), R=(.62, 1.6, .15)).at(0, .2, 0)
    ray = many(*[prism([(-.05, 0), (.05, 0), (.17, 3.4), (-.17, 3.4)], .01, .005).rot(0, 0, a).at(0, 1.2, -1.2) for a in range(0, 360, 30)]).m('#8E5BE8', rough=.9, glow=.25)
    gem = lambda c, s: (prism([(0, .2), (.2, 0), (0, -.2), (-.2, 0)], .08, .04).m(c, rough=.12, glow=.35, spec=1)).sc(s)
    ex = many(*[star(r, GOLD, .5).rot(0, 0, a).at(x, y, .1) for x, y, r, a in ((-1.15, 1.85, .22, 12), (1.2, 1.9, .26, -10), (-1.55, .95, .13, -8), (1.5, .72, .13, 14))]) + gem('#FFB02E', 1).at(-.95, 1.05, .35) + gem('#2EC4B6', 1).at(1.0, 1.1, .35) + gem('#9BD94C', 1).at(1.72, 1.45, .1)
    return floor('#4A2F9E', rough=.35) + wall('#5A3AB8', -1.4) + ray + p + ex + cyl(.8, .1, .05).at(0, .1, 0).m('#FFC23E', rough=.35, metal=.3) + ring(.76, .03).at(0, .2, 0).m('#FFF0A0', glow=.7) + confetti(26, (-2, 1.4, -.9), (2, 2.5, .2), 8, .05), dict(look=(0, 1.28, 0), span=2.65, yaw=0, pitch=8, lamps=[((0, 2.4, 1.0), '#FFE0A0', 2.6, 1.0)])


# ---- cards (960 x 540) ------------------------------------------------------------------------------------------------
@scene
def card_picturecraze():
    a = person('#F2C9A8', '#C8612F', TEAL, '#7A3F8E', style='tail', mood='happy', L=(-.5, .6, .2), R=(.62, 1.22, .42), look=34).at(-1.3, 0, -.2); b = person('#8D5A3C', '#15121A', GOLD, '#3F6FD0', style='curly', mood='happy', L=(-.62, 1.22, .42), R=(.5, 1.7, .1), look=-34).at(1.3, 0, -.2)
    pa = camphone(CORAL).sc(.36).rot(0, 58, 0).at(-.62, 1.38, .3); pb = camphone(VIOLET).sc(.36).rot(0, -58, 0).at(.62, 1.38, .3)
    pr = photo('#8FD0FF', what=sunpic()).rot(-6, 6, 12).at(-.44, 2.05, -.3) + photo('#FFE0A0', what=flowerpic()).rot(-4, -4, -9).at(.48, 2.12, -.35) + photo('#D8C8FF', .3, .24, heads(2, 3, .08)).rot(-10, 0, 3).at(.05, .72, .45) + photo('#FFC2D8', .3, .24, flowerpic(CORAL)).rot(-20, 8, -16).at(-.7, .42, .6) + photo('#BFF0D0', .3, .24, sunpic(.9)).rot(-20, -8, 14).at(.82, .44, .6)
    fl = many(*[spark(.16, '#FFFFFF', .95).at(x, 1.5, .5) for x in (-.42, .42)])
    return floor('#4E8FD8', rough=.8) + many(*[house(.7, h, .4, c).at(x, 0, -2.2) for x, h, c in ((-2.4, 2.3, '#F2A65E'), (-1.1, 1.8, '#E8788A'), (1.2, 1.9, '#8A78D8'), (2.5, 2.5, '#5FB8A8'))]) + a + b + pa + pb + pr + fl, dict(look=(0, 1.22, 0), span=2.6, yaw=0, pitch=7, sky=skyfn('#5FB0F8', '#D8F2FF'))
@scene
def card_quiettrain():
    win = many(*[glassw(.62, .42, '#6FC0F8', '#BFF0C8', .6, bars=False).at(x, 1.85, -1.35) for x in (-1.5, 0, 1.5)]) + many(*[egg(.4, .16, .02).at(x, 1.5, -1.33) for x in (-1.6, .1, 1.45)]).m('#5FB86A')
    seat = lambda x, c: smooth(.06, box(.44, .6, .1, .1).at(0, .95, -.35), box(.44, .13, .34, .1).at(0, .5, 0)).m(c, rough=.8).at(x, 0, -.75) + box(.4, .18, .3, .05).at(x, .18, -.75).m('#33406E')
    a = person('#E3B08F', '#E9E6F2', '#8E5BD0', style='bun', glasses=True, mood='sad', L=(-.4, 1.52, .08), R=(.4, 1.52, .08), sit=True, bend=.25).at(-1.45, -.02, -.55); c = person('#C98A5E', '#3A2A2A', '#2F7FD0', style='side', mood='sad', L=(-.4, 1.52, .08), R=(.4, 1.52, .08), sit=True, stache='#3A2A2A', bend=.25).at(1.5, -.02, -.55)
    ph = dancer(CORAL, fl=(-.2, 0, 0), fr=(.35, .25, .15), L=(-.62, 1.2, .1), R=(.6, 1.35, .1), f='happy', tilt=-8).sc(.92).at(.02, .02, .3)
    wv = many(*[arc(.62 + i * .2, .035, 24).rot(0, 0, s * 90).at(.02, 1.15, .1) for i in range(2) for s in (-1, 1)]).m('#FFD03E', glow=.5); n = note(GOLD).at(-.62, 2.1, -.2) + note(PINK, True).sc(.85).at(.72, 2.12, -.3)
    rail_ = cap((-4, 2.72, -.6), (4, 2.72, -.6), .035).m(GOLD, metal=.4) + many(*[(cap((0, 0, 0), (0, -.2, 0), .02) + ring(.09, .025).rot(90).at(0, -.29, 0)).at(x, 2.7, -.6) for x in (-1.9, -.3, 1.15)]).m('#FFF6EE')
    return floor('#5E6FB0', tiles(.5, '#6879BA')) + wall('#F2C478', -1.4) + box(14, .6, .04, .02).at(0, .4, -1.33).m('#D9694E') + win + seat(-1.45, '#2FA79A') + seat(1.5, '#2FA79A') + seat(.02, '#2FA79A') + a + c + ph + wv + n + rail_, dict(look=(0, 1.3, 0), span=2.6, yaw=0, pitch=7)
@scene
def card_appkid():
    k = person('#8D5A3C', '#241618', '#FFC51F', '#3F6FD0', style='curly', mood='happy', L=(-.32, 1.02, .5), R=(.62, 1.55, .15), look=10).sc(1.0).at(-1.15, 0, .0); k += many(*[cap((s * .19, .72, .24), (s * .2, 1.06, .16), .045) for s in (-1, 1)]).m(CORAL).at(-1.15, 0, .0) + box(.3, .32, .14, .1).at(-1.15, .85, -.3).m(CORAL) + many(*[smooth(.04, *[ball(.13).at(x, y, 0) for x, y in around(5, .1)], ball(.14)).at(-1.15 + s * .5, 1.86, -.06) for s in (-1, 1)]).m('#241618', rough=.6) + many(*[ring(.08, .04).rot(0, 0, 90 - s * 40).at(-1.15 + s * .39, 1.77, -.04) for s in (-1, 1)]).m(PINK)
    ph = touch(VIOLET, '#D8F6FF').sc(1.3).rot(-4, -10, 0).at(.75, .92, -.1)
    app = lambda c, g, x, y, z, s, a: (box(.26, .26, .07, .1).m(c, rough=.35) + g.at(0, 0, .08)).sc(s).rot(-4, -10, a).at(x, y, z)
    ct = many(*[egg(.028, .045, .02).at(s * .09, .04, 0) for s in (-1, 1)]).m(INK) + arc(.06, .018, 60).rot(0, 0, 180).at(0, .0, 0).m(INK); ears = many(*[prism([(-.09, 0), (.09, 0), (0, .15)], .06, .03).at(s * .16, .22, 0) for s in (-1, 1)]).m('#FF9A4E', rough=.35)
    ap = app('#FF9A4E', ct + ears.at(0, 0, -.08), .72, 1.22, .42, 1.35, 0) + app(TEAL, star(.14, '#FFF3C4', .4, .02), 1.55, 1.95, .2, .72, 10) + app(PINK, note('#FFFFFF').sc(.42).at(-.04, -.1, 0), 1.78, 1.18, .2, .62, -8) + app(LIME, sunpic(.7), -.05, 1.95, .1, .66, -10)
    return floor('#3F8FA8', rough=.6) + wall('#2F6FA8', -1.5) + k + ph + ap + pip('wow').sc(.64).at(1.78, 0, .5) + many(*[spark(.1).at(x, y, .2) for x, y in ((.1, 1.35), (1.15, 2.2), (-.4, 1.65))]) + rug(1.2, '#5AB8D0', '#8FDCE8').at(-.1, 0, .4), dict(look=(.1, 1.18, 0), span=2.55, yaw=2, pitch=8)
@scene
def card_flatbattery():
    pole = box(.16, 1.0, .14, .05).at(0, 1.0, 0).m(GOLD, rough=.45) + sock().at(0, 1.55, .15) + sock().at(0, 1.12, .15) + star(.2, CORAL, .4).at(0, 2.15, .05) + box(.34, .06, .28, .04).at(0, .06, 0).m(INK)
    cb = tube([(0, 1.12, .2), (.2, .9, .35), (.35, .35, .45), (.7, .1, .5), (.95, .2, .45)], .028).m(INK)
    ph = (touch(CORAL, '#33406E', glow=.15) + (cut(box(.17, .1, .02, .02), box(.14, .07, .1, .01)) + box(.02, .04, .02, .008).at(.19, 0, 0)).at(0, .17, .09).m('#FFF6EE', glow=.5) + box(.025, .055, .015, .008).at(-.105, .17, .095).m('#FF3E3E', glow=.8) + tface('sad', -.16, .09, '#FFF6EE', .9)).sc(1.0).rot(-6, -8, 4).at(1.15, .72, .45)
    q = person('#F2C9A8', '#D9A441', PINK, '#3F6FD0', style='tail', mood='sad', L=(-.4, .6, .2), R=(.3, 1.0, .45), look=28).sc(.86).at(-.68, 0, .1) + person('#5A3420', '#1a1518', TEAL, style='curly', mood='sleepy', L=(-.4, .6, .2), R=(.3, 1.0, .45), look=30).sc(.86).at(-1.32, 0, -.15) + person('#C98A5E', '#2B2024', LIME, style='cap', hat=VIOLET, mood='sad', L=(-.4, .6, .2), R=(.3, 1.0, .45), look=30).sc(.86).at(-1.93, 0, .1)
    pp = many(*[touch(c, '#33406E', glow=.1).sc(.2).rot(-30, 24, 0).at(x, .96, z) for c, x, z in ((SKY, -.34, .55), (GOLD, -.98, .3), (CORAL, -1.6, .55))])
    stg = box(1.3, .2, .4, .05).at(1.35, .2, -2.4).m('#5A3FA8') + box(1.3, .08, .4, .04).at(1.35, 2.3, -2.4).m('#5A3FA8') + many(*[box(.06, 1.1, .06, .03).at(1.35 + s * 1.2, 1.2, -2.2) for s in (-1, 1)]).m('#3A3450') + many(*[ball(.08).at(.4 + i * .38, 2.12, -2.0).m(c, glow=.9) for i, c in enumerate((CORAL, GOLD, TEAL, PINK, SKY, LIME))]) + speaker().at(.5, .4, -2.3) + speaker().at(2.2, .4, -2.3)
    tents = many(*[cone(.62, .02, .5, .04).at(x, .5, -2.6).m(c, rough=.7) for x, c in ((-2.5, '#E0684A'), (-1.35, '#E0A83A'), (-.35, '#3FA79A'))])
    return floor('#3F7F5A', rough=.9) + stg + tents + pole.at(.12, 0, -.15) + cb.at(.12, 0, -.15) + ph + q + pp + bunting(-3, 3, 2.75, .3, 13, s=.1).at(0, 0, -1.2), dict(look=(0, 1.22, 0), span=2.65, yaw=0, pitch=8, sky=skyfn('#2A2468', '#E07A8E', 30, mid='#7A3F9E', y0=.3), tint='#C8B8E0', lamps=[((.5, 1.9, .7), '#FFD9A0', 2.2, 1.0)])
@scene
def card_bentphone():
    def bent(c):
        h = lambda s: (box(.35, .33, .055, .06).m(c, rough=.25, metal=.3) + box(.32, .3, .02, .04).at(0, 0, .045).m('#151628', rough=.1) + box(.29, .275, .012, .02).at(0, -.02 * s, .06).m('#9FDCFF', glow=.4, rough=.15)).at(0, s * .31, 0)
        return h(1).rot(24, 0, 0) + h(-1).rot(-24, 0, 0) + cap((-.29, 0, .02), (.29, 0, .02), .05).m(c, rough=.25, metal=.3)
    cr = tube([(-.29, .02, .12), (-.12, -.03, .12), (.0, .04, .12), (.14, -.02, .12), (.29, .03, .12)], .014).m('#FFFFFF', glow=.6)
    b = (bent('#D8DEF0') + cr).sc(1.12).rot(0, -34, -6).at(.18, 1.55, .1)
    hd = lambda s, z: smooth(.05, egg(.15, .13, .15), *[cap((0, y, .02), (-s * .16, y * 1.1, .12), .05) for y in (-.09, 0, .09)], cap((0, .06, -.02), (-s * .1, .16, -.02), .045)).m('#C98A5E', rough=.55) + (cap((s * .1, -.08, 0), (s * .9, -.75, .1), .12, .15)).m(TEAL, rough=.7)
    cam = box(.32, .22, .16, .06).m('#3A3F63', rough=.4) + cyl(.16, .14, .04).rot(90).at(-.0, 0, .22).m(INK) + lens(.14).at(0, 0, .37) + ball(.04).at(.22, .13, .17).m('#FF3E3E', glow=.9) + box(.12, .05, .08, .03).at(0, .26, 0).m('#525A8C')
    cam = cam.rot(0, 128, 0).at(1.55, 1.35, -.1) + many(*[cap((1.55, 1.12, -.1), (1.55 + np.cos(a) * .42, .02, -.1 + np.sin(a) * .42), .04) for a in (.4, 2.5, 4.6)]).m(CREAM)
    pl = box(.62, .4, .04, .08).m('#20243C') + box(.56, .34, .02, .05).at(0, 0, .035).m('#5B4FD8', glow=.35) + prism([(-.1, .15), (.17, 0), (-.1, -.15)], .025, .02).at(0, 0, .07).m('#FFFFFF', glow=.5) + cap((-.45, -.27, .07), (.45, -.27, .07), .018).m('#CFC8FF') + ball(.04).at(-.1, -.27, .08).m('#FFFFFF')
    tb = rtable(.95, .72, '#FFF0DC', '#B0563C').at(.18, 0, .0)
    return floor('#7A4A8E') + wall('#C25A7E', -1.6) + tb + b + hd(-1, 0).at(-.12, 1.98, .2).at(-.28, -.42, 0) + hd(1, 0).at(.7, 1.45, .25) + cam + pl.at(-1.45, 1.85, -1.2).rot(0, 6, 0) + touch('#D8DEF0', apps=9).sc(.42).rot(-70, 10, 0).at(.62, .78, .5), dict(look=(.05, 1.25, 0), span=2.55, yaw=0, pitch=9)
@scene
def card_oldslow():
    sh = many(*[cyl(.46 - i * .13, .13 + i * .03, .08).rot(90).at(.0, .0, 0).m(c, rough=.4) for i, c in enumerate(('#C8764A', '#E8A05E', '#F6CB8A'))])
    body = smooth(.12, cap((-.75, .13, .05), (.55, .11, .05), .13), cap((-.62, .15, .05), (-.8, .5, .05), .1)).m('#F29AAE', rough=.6)
    ph = (touch('#8C95B5', '#C8D8D0', glow=.3) + tface('sad', .05, .09)).rot(0, 6, -7).sc(.98).at(-1.05, 1.02, .1); ln = many(*[cap((-1.05 + s * .15, .48, .12), (-1.05 + s * .2, .14, .2), .045) + egg(.12, .07, .16).at(-1.05 + s * .2, .08, .25) for s in (-1, 1)]).m('#5E6788')
    st = cap((-1.68, .05, .35), (-1.6, .95, .3), .04).m(WOOD) + arc(.1, .04, 90).at(-1.7, .95, .3).m(WOOD) + cap((-1.38, .95, .12), (-1.6, .95, .28), .045).m('#5E6788') + cap((-.72, .95, .12), (-.5, .75, .3), .045).m('#5E6788')
    sn = (body + sh.at(.0, .62, .05) + many(*[cap((-.8, .5, .05 + s * .06), (-.88, .74, .05 + s * .1), .025) + ball(.05).at(-.88, .77, .05 + s * .1) for s in (-1, 1)]).m('#F29AAE')).sc(.74).rot(0, 180, 0).at(-.15, 0, .75)
    fast = dancer(CORAL, L=(-.62, .75, .3), R=(.58, 1.3, .1), fl=(-.45, .32, -.1), fr=(.42, .1, .2), tilt=-12)
    new = (touch(CORAL, '#BFF6FF', full=True) + tface('happy', .05, .09)).rot(0, -12, -12).sc(1.0).at(1.3, 1.15, .0) + tube([(1.12, .6, .05), (.92, .35, .0), (.72, .5, -.15)], .05).m(INK) + tube([(1.42, .55, .05), (1.68, .38, .12), (1.72, .16, .2)], .05).m(INK) + (egg(.14, .08, .18).rot(0, 90, 30).at(.68, .5, -.15) + egg(.14, .08, .18).rot(0, 90, 0).at(1.78, .1, .2)).m(GOLD) + tube([(.98, 1.2, .05), (.75, 1.05, .15), (.7, 1.3, .25)], .045).m(INK) + tube([(1.68, 1.15, .05), (1.9, .95, .1), (1.95, 1.2, .2)], .045).m(INK) + (ball(.08).at(.7, 1.32, .25) + ball(.08).at(1.95, 1.22, .2)).m('#FFF6EE')
    sp = many(*[cap((x, y, -.2), (x + l, y, -.2), .025) for x, y, l in ((.05, 1.5, .5), (-.05, 1.2, .5), (.1, .9, .42))]).m('#FFFFFF', glow=.4)
    tr = box(8, .02, .5, .01).at(0, .015, .15).m('#D9694E', rough=.9) + many(*[box(8, .012, .02, .008).at(0, .035, z) for z in (-.32, .15, .62)]).m('#FFF6EE')
    return floor('#5FB06A', rough=.9) + tr + ph + ln + st + sn + new + sp + egg(4, .6, .5).at(-2, -.1, -4).m('#4F9E5E', rough=.9) + egg(4, .45, .5).at(2.5, -.1, -4).m('#6CBF72', rough=.9) + cloud(.42).at(-1.9, 2.0, -3) + cloud(.32).at(.7, 2.12, -3), dict(look=(0, 1.12, 0), span=2.5, yaw=0, pitch=7, sky=skyfn('#6FB8F8', '#E8F6FF'))
@scene
def card_homeyear():
    call = box(.72, .48, .04, .05).m('#2B3050', rough=.35) + box(.67, .43, .02, .03).at(0, 0, .035).m('#20263C') + many(*[(box(.2, .18, .012, .03).m(c, glow=.25) + heads(1, i * 3 + 1, .08, -.02).at(0, 0, .02)).at((i % 3 - 1) * .43, .2 - i // 3 * .4, .055) for i, c in enumerate(('#8FD0FF', '#FFD98A', '#C8B0FF', '#A8E8B8', '#FFB8C8', '#8FE0DC'))]) + cone(.2, .06, .1, .02).at(0, -.6, 0).m('#2B3050') + cap((0, -.5, 0), (0, -.4, 0), .05).m('#2B3050')
    p = person('#E3B08F', '#B9BCC8', '#D02A8C', '#8FA8E8', style='long', glasses=True, mood='happy', L=(-.5, 1.5, .25), R=(.36, .98, .42), look=26).sc(.95).at(-.85, .05, -.35)
    d = table(1.72, .82, .46, '#D98E4E').at(0, 0, .1) + call.sc(1.02).rot(0, -16, 0).at(.82, 1.52, -.05) + mug(CORAL).sc(.8).at(-.02, .82, .32) + touch(TEAL, apps=6, full=True).sc(.32).rot(-68, 14, 0).at(-.62, .86, .32) + cat().sc(.68).at(-1.4, .82, .2)
    w = glassw(.62, .62, '#5FB0F8', '#D8F2FF', .6).at(-1.35, 1.95, -1.45) + house(.3, .7, .02, '#F2A65E').sc(.5).at(-1.35, 1.42, -1.44) + many(*[box(.09, .8, .05, .05).at(-1.35 + s * .78, 1.95, -1.36) for s in (-1, 1)]).m(PINK, rough=.8)
    sofa = smooth(.12, box(.55, .5, .14, .14).at(0, .7, -.25), box(.55, .16, .35, .12).at(0, .36, .05)).m('#5AA9A0', rough=.9).at(2.05, 0, -.95); sl = many(*[(egg(.09, .06, .17) + ball(.08).at(0, .06, -.02)).at(-.95 + s * .13, .08, .75) for s in (-1, 1)]).m('#FF9AB8', rough=.9)
    return floor('#C98A5E', planks(.6, 0, .05, .85)) + wall('#F2C98A', -1.5, stripes(.3, '#F5D29A')) + p + d + w + sofa + sl + plant(pot='#FFFFFF').sc(1.15).at(1.95, 0, .35).at(.1, 0, -.6) + rug(1.0, '#FF8A6A', '#FFE3B0').at(-.4, 0, .75), dict(look=(0, 1.2, 0), span=2.5, yaw=2, pitch=9)
@scene
def card_repairday():
    tb = table(1.75, .8, .55, '#E8A04E').at(0, 0, .25); y = .8
    op = touch(CORAL, '#33406E', dead=True).sc(.46).rot(-90, 0, 0).at(-.42, y + .04, .45) + (box(.16, .29, .02, .05).m('#2F8F63') + box(.06, .06, .02, .015).at(-.05, .14, .03).m(INK) + box(.09, .11, .025, .02).at(.03, -.1, .03).m('#4C9BFF') + ball(.02).at(.08, .18, .03).m(GOLD)).rot(-90, 0, 0).at(.12, y + .03, .45)
    tr = box(.42, .035, .2, .02).at(.82, y + .035, .5).m('#5B6FC0') + many(*[g.at(.52 + i * .2, y + .1, .5) for i, g in enumerate((battery().sc(.35).rot(0, 0, 90).at(.05, .02, 0), box(.055, .02, .055, .01).m(INK), lens(.06).rot(-90), box(.05, .02, .08, .01).m(LIME)))])
    a = person('#5A3420', '#1a1518', GOLD, style='curly', mood='happy', L=(-.3, .98, .55), R=(.42, .98, .5), look=20).at(-1.35, 0, -.45); b = person('#E3B08F', '#E9E6F2', '#1E9E96', style='bun', glasses=True, mood='smile', L=(-.2, .98, .55), R=(.24, 1.08, .55), nod=8).at(0, .02, -.5); c = person('#D9A07A', '#5A2E1E', CORAL, style='side', beard='#5A2E1E', mood='happy', L=(-.42, .98, .5), R=(.3, .98, .55), look=-20).at(1.35, 0, -.45)
    sd = (cap((0, 0, 0), (0, .2, 0), .05).m(CORAL) + cap((0, 0, 0), (0, -.24, 0), .02).m('#D7DEEE', metal=.5)).rot(0, 0, -14).at(.24, 1.16, .18)
    hd = many(cap((1.95, 1.7, -.3), (1.95, 1.7, -.3 + .001), .01)).m(INK)
    ex = toolbox().sc(.75).at(-1.3, y, .42) + tools_wall().sc(1.0).at(-1.9, 1.95, -1.45) + bunting(-2.6, 2.6, 2.75, .28, 13, s=.11).at(0, 0, -1.1) + (roundarrow(.33, .06)).at(.72, 2.12, -1.4)
    return floor('#7A5AA0', planks(.7, 0, .04, .85)) + wall('#4F8FB8', -1.5, skirt=CREAM) + tb + op + tr + a + b + c + sd + ex, dict(look=(0, 1.28, 0), span=2.6, yaw=0, pitch=11)


# ---- the bigger rooms (1280 x 576): the camera of art_scenes' rooms stands further back, so a free floor for two rows of
# desks lies in front, and the helpers of the building work in the back. Places: see --spots ------------------------------
def helper(i, x, z=-1.15, k=.7, **o):
    c = [('#5A3420', '#1a1518', CORAL, 'curly'), ('#F0C3A0', '#D9A441', VIOLET, 'bun'), ('#C98A5E', '#2B2024', TEAL, 'side'), ('#9A623F', '#241A1C', GOLD, 'tail'), ('#F2C9A8', '#8E4A2A', LIME, 'short'), ('#D9A07A', '#1A1822', PINK, 'long'), ('#E8B48E', '#E9E6F2', SKY, 'bun'), ('#6E4430', '#15121A', '#FF9A4E', 'short')][i % 8]
    a = dict(style=c[3], glasses=i % 4 == 2, mood=('smile', 'happy')[i % 2], L=(-.36, .95, .35), R=(.36, .95, .35)); return person(*c[:3], **{**a, **o}).sc(k).at(x, 0, z)
def back(name, g, span=5.0, y=1.02):
    b, k = getattr(old, 'room_' + name)(); spots(f'room_{name}_team', **old.SPOTS['room_' + name], floor_top=(0, 0, .55)); return b + g, {**k, 'look': (0, y, 0), 'span': span, 'pitch': 13}
def full_rack(cs, x, z=-1.2, w=.62):
    g = rack(w, 2.0, .3, 3)
    for j in range(3): g += many(*[crate(.2, .15, .2, tape=c).at((i - .5) * w * .95, 2.0 * (j + 1) / 3 + .04, 0) if (i + j) % 3 else phone(c).sc(.34).at((i - .5) * w * .95, 2.0 * (j + 1) / 3 + .26, 0) for i, c in enumerate(cs[j % 2:j % 2 + 2])])
    return g.at(x, 0, z)
def station(x, z, c, leg, scr, i, **o): return table(.72, .78, .38, c, leg).at(x, 0, z) + monitor(scr=scr).sc(.8).at(x - .25, .78, z - .05) + mug(CORAL).sc(.6).at(x + .4, .78, z + .1) + helper(i, x + .25, z - .5, **o)
@scene
def room_garage_team():
    return back('garage', full_rack((GOLD, CORAL, SKY), -4.8) + crate(.4, .3, .34).at(4.95, 0, -1.0) + crate(.3, .24, .28, tape=GOLD).rot(0, -14, 0).at(4.9, .6, -1.0) + broom(LIME).rot(0, 0, 9).at(4.2, 0, -1.3) + bulb(GOLD, 2).at(-3.6, 2.92, -.4) + bulb(GOLD, 2).at(3.0, 2.92, -.4))
@scene
def room_workshop_team():
    wk = dict(L=(-.4, .6, .15), R=(.4, .62, .2))
    return back('workshop', full_rack((CORAL, TEAL, GOLD), -4.75) + full_rack((SKY, LIME, PINK), 4.75) + helper(3, -1.5, -1.15) + helper(4, 1.5, -1.15, R=(.55, 1.45, .1)) + crate(.32, .24, .3).at(4.3, 0, -.35) + bulb(TEAL, 2).at(3.4, 3.0, -.4) + bulb(TEAL, 2).at(-4.1, 3.0, -.4))
@scene
def room_studio_team():
    return back('studio', station(4.75, -.65, '#FFFFFF', '#5B8FD0', TEAL, 3) + full_rack((VIOLET, GOLD, CORAL), -4.85) + helper(0, -1.5, -1.08) + helper(5, .95, -1.08, L=(-.3, 1.05, .35)) + helper(2, 1.62, -1.12, R=(.5, 1.5, .1)) + bulb('#FFFFFF', 2).at(3.9, 3.05, -.5) + bulb('#FFFFFF', 2).at(-4.3, 3.05, -.5))
@scene
def room_tech_team():
    srv = many(*[(box(.4, 1.05, .34, .06).at(0, 1.05, 0).m('#2B2F4A', rough=.35) + many(*[box(.32, .035, .02, .015).at(0, .35 + j * .26, .34).m(c, glow=.7) for j, c in enumerate((TEAL, SKY, TEAL, PINK, SKY, TEAL))])).at(x, 0, -1.15) for x in (-5.25, -4.35)])
    return back('tech', srv + station(4.9, -.55, '#F4F7FF', '#6A5AD0', GOLD, 4) + helper(6, -2.4, -1.05) + helper(3, -1.72, -1.0, look=30) + helper(7, 2.28, -.95, L=(-.45, 1.4, .15)) + helper(1, -3.75, -.75, look=25, L=(-.4, .6, .15)) + many(*[box(.9, .03, .1, .03).at(x, 3.1, -1.0) for x in (-5.2, 5.4)]).m('#E8FBFF', glow=.9))
@scene
def room_campus_team():
    wk = dict(L=(-.4, .6, .15), R=(.4, .62, .2)); side = many(*[(tree(1.75, '#36A352') if i % 2 else bush(.42, '#4DB85A')).at(s * (4.75 + i * .8), .2, -1.9) for s in (-1, 1) for i in (0, 1)]) + many(*[egg(2.0, .7, .2).at(s * 4.6, .3, -2.54) for s in (-1, 1)]).m('#6CC86A', rough=.9) + many(*[box(.8, .14, .4, .1).at(s * 5.3, .1, -1.9) for s in (-1, 1)]).m('#8A5A3A')
    so = smooth(.12, box(.62, .42, .14, .14).at(0, .6, -.25), box(.62, .16, .35, .12).at(0, .32, .05)).m('#FF8A6A', rough=.9).at(-4.85, 0, -.7) + rtable(.3, .42).at(-4.0, 0, -.35) + mug(TEAL).sc(.6).at(-4.0, .42, -.35)
    return back('campus', side + so + station(4.85, -.55, '#FFF6E8', TEAL, CORAL, 1) + helper(2, -2.4, -.55) + helper(6, -3.1, -.6, look=20) + helper(4, -.85, -1.15, look=-30, **wk) + helper(5, .42, -1.15, look=30, **wk) + helper(7, 2.0, -.6) + helper(0, 2.72, -.65, look=-15, R=(.5, 1.5, .1)) + helper(3, 3.6, -.6))


# ---- running ------------------------------------------------------------------------------------------------------------
def job(a):
    n, out, draft = a; t = time.time(); g, k = S[n](); w, h = size(n)
    if draft: w, h = w // 2, h // 2
    im = draw(g, w, h, ss=1 if draft else 2, **k); im = edge(im) if k.get('ground') is not None else im
    Path(out).mkdir(parents=True, exist_ok=True); b, q = save(im, Path(out) / f'{n}.png', limit(n)); return n, time.time() - t, b, q, len(g.L)
if __name__ == '__main__':
    A = sys.argv[1:]; out = str(OUT)
    if '--spots' in A: old.S, old.SPOTS, old.size = S, SPOTS, size; old.print_spots(); sys.exit()
    if '--out' in A: i = A.index('--out'); out = A[i + 1]; del A[i:i + 2]
    draft = '--draft' in A; A = [x for x in A if not x.startswith('--')]; names = [n for n in S if not A or any(fnmatch.fnmatch(n, p) for p in A)]
    names.sort(key=lambda n: -size(n)[0]); bad = 0
    with ProcessPoolExecutor(4) as ex:
        for f in as_completed([ex.submit(job, (n, out, draft)) for n in names]):
            try: n, t, b, q, l = f.result(); print(f'{n:20s} {t:5.0f}s {b / 1000:5.0f} KB q{q} {l} shapes', flush=True)
            except Exception as e: bad += 1; print('FAILED', repr(e), flush=True)
    sys.exit(bad > 0)
