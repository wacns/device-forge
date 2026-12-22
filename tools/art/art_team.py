"""Package (d) of 0.3.0: the developers who can be hired, their moods, the two new rivals and their emblems.

    python art_team.py [name or prefix* ...] [--draft DIR] [--jobs N]

No names: everything. 320 px into the game's people folder, same camera, light and head kit as art_people.py.
Moods (<face>_work, <face>_happy, <face>_tired) exist for every developer and for founder_desk, the founder seen from the
front with the cap low over the eyes, because the portrait `founder` is seen from behind and cannot sit at a desk.
"""
import os
os.environ.setdefault('OMP_NUM_THREADS', '1'); os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import art_people as ap
from art_people import *
from common_people import _cap, _balls, _curl_points, _burns, _window

OUT = ap.OUT
E_ = lambda rx, ry, rz, a, b, c, x, y, z: at(rot(ellipsoid(rx, ry, rz), a, b, c), x, y, z)


# ---- hair that the shared kit does not have
def puff():
    top = _balls(_curl_points(64, .29, .135, .24, .795, -.09, 5, lambda x, y, z: y > .66), .085, .03)
    return smooth(.03, comb(smooth(.04, _cap(.03), *_burns(.38)), (1, 0, 0), .012, 50), top, at(ellipsoid(.29, .13, .23), 0, .79, -.09))
def mop():
    rows = [(.22, -34, .13, .62, .24), (.02, -8, -.07, .63, .29), (-.2, 28, -.22, .59, .22), (.3, -48, .29, .58, .12)]
    front = [E_(.1, .17, .11, -26, 0, a, x, y, z) for _, a, x, y, z in rows]; top = [E_(.16, .14, .16, 0, 0, a, x, y, z) for x, y, z, a in ((-.2, .74, -.02, 25), (.05, .8, .02, -10), (.24, .72, -.04, -35), (-.34, .52, .0, 10), (.35, .5, -.02, -10))]
    return comb(smooth(.05, _cap(.02, .015), *front, *top, *_burns(.36)), (.9, .45, 0), .017, 40)
def half_shaved():
    sweep = [E_(.27, .13, .3, 6, 0, 16, -.1, .71, .02), E_(.14, .27, .24, 0, 0, -14, -.36, .47, .05), E_(.1, .24, .17, 0, 0, -4, -.42, .2, .04), E_(.17, .1, .13, 0, 0, 34, -.16, .63, .24)]
    return comb(smooth(.06, *sweep), (.8, -.5, .1), .013, 44), hair('fade')
def long_hair(low=-.36, part=0., w=.28, top=.5, wide=.0, fringe=False):
    """Straight hair over the shoulders, parted at x = part."""
    base = smooth(.12, at(ellipsoid(.44 + wide, .47, .42), 0, .34, -.06), at(ellipsoid(.44 + wide, .42, .28), 0, -.05, -.12))
    win = _window(w, top, -1.1, .62, .13); h = carve(.05, smax(.07, base, lambda p: low - p[:, 1]), win)
    locks = [E_(.2, .1, .17, 0, 0, -30, part + .16, .62, .19), E_(.2, .1, .17, 0, 0, 30, part - .16, .62, .19)]
    f = smooth(.045, h, *([at(ellipsoid(.27, .13, .13), 0, .56, .25)] if fringe else locks))
    return comb(f, (1, .12, 0), .01, 46)
def crown_plait():
    n = 17; beads = []
    for i in range(n):
        a = 2 * np.pi * (i + .3) / n; beads.append(E_(.1, .056, .072, 0, np.degrees(a), 34, .385 * np.sin(a), .605 - .05 * np.cos(a), -.04 + .372 * np.cos(a)))
    return union(comb(smooth(.04, _cap(.035), at(ellipsoid(.33, .2, .33), 0, .68, -.04), *_burns(.37)), (1, .2, 0), .016, 40), bound(smooth(.008, *beads), (0, .605, -.04), .53))
def locks():
    P = []; rng = np.random.default_rng(4)
    for x, y, z, _ in _curl_points(120, .37, .4, .37, .37, -.05, 1, lambda x, y, z: y > .3 and not (z > .02 and y < .6)):
        d = np.array((x, 0, z + .02)); q = np.hypot(d[0], d[2]); d = d / max(q, .08); top = np.clip((y - .5) / .27, 0, 1); a = np.array((x, y, z)) * 1.0; L = .8 + .35 * rng.random()
        b = a + d * (.045 + .05 * top) + np.array((0, .045 * top, 0)); c = b + (d * (.03 + .03 * top) + np.array((0, -.1, 0))) * L; r = .041
        if z > .1: c = b + np.array((d[0] * .03, -.055, .012))
        P += [capsule(a, b, r), capsule(b, c, r, .034)]
    f = union(*P); return smooth(.015, _cap(.03, -.005), bound(lambda p: f(p) + F(.007) * np.sin(p[:, 1] * 95), (0, .42, -.04), .66))
def big_curls():
    keep = lambda x, y, z: y > -.24 and not (z > -.02 and y < .6 and abs(x) < .42) and not (z > .22 and y < .62)
    return smooth(.03, _cap(.03), _balls(_curl_points(150, .56, .54, .46, .34, -.1, 7, keep), .125, .035))
def braids_up():
    B = []; n = 10
    for i in range(n):
        a = 2 * np.pi * i / n + .25; o = np.array((np.sin(a), 0, np.cos(a) * .8)); p0 = np.array((0, .76, -.1)); k = 1 + .2 * (i % 3)
        if o[2] > .4: k *= .55
        for t in np.linspace(.1, 1, 9): B.append((*(p0 + o * (.06 + .34 * k * t) + np.array((0, .46 * t - .68 * k * t * t, 0))), .92 + .16 * (len(B) % 2)))
    return smooth(.02, comb(smooth(.04, _cap(.03), *_burns(.38)), (1, 0, 0), .014, 60), _balls(B, .066, .02))
def crew_cut():
    f = hair('fade'); return smooth(.09, f, smax(.06, at(ellipsoid(.36, .3, .36), 0, .5, -.02), lambda p: p[:, 1] - .752, lambda p: .5 - p[:, 1], lambda p: p[:, 2] - .3))
def slick():
    return comb(smooth(.05, carve(.05, at(ellipsoid(.405, .44, .44), 0, .37, -.06), at(rot(rbox((.7, .4, .42), .12), -20, 0, 0), 0, .175, .375)), E_(.3, .13, .33, 14, 0, 0, 0, .73, -.02), E_(.07, .05, .06, -40, 0, 0, 0, .6, .275), at(ellipsoid(.27, .2, .16), 0, .16, -.3), *_burns(.36)), (1, 0, 0), .014, 52)
def sharp_crop():
    return comb(smooth(.035, _cap(.03), E_(.3, .11, .2, 0, 18, -24, .03, .7, .17), E_(.13, .09, .12, 0, 0, -58, .31, .52, .2), at(ellipsoid(.045, .15, .08), -.36, .37, .05), at(ellipsoid(.05, .13, .08), .365, .4, .02), at(ellipsoid(.2, .1, .22), -.05, .77, -.1)), (.35, 1, .1), .013, 48)


# ---- clothes that the shared kit does not have
def polo_neck(col, r=.2, y=-.2, h=.1): return Part(smooth(.03, at(cone(r + .03, r, h, .05), 0, y, 0), at(rot(torus(r + .005, .05), 6, 0, 0), 0, y + h * .55, .01)), m(col, .8))
def bib(T, col, top=-.42, x=.24, width=.055, metal='#FFC23E', pocket=None):
    """Apron or dungarees on any body T."""
    st = lambda s: poly([(s * x - width, 0), (s * x + width, 0), (s * x + width, -.62), (s * x - width, -.62)])
    P = [Part(layer(T, .03, union(st(-1), st(1))), m(col)), Part(layer(T, .042, poly([(-.31, top), (.31, top), (.4, -1.25), (-.4, -1.25)], e=.05), .03), m(col)), Part(union(*[dot(T, s * x, top - .05, .04, .04, .03, .04) for s in (-1, 1)]), m(metal, .3, metal=.6))]
    if pocket: P.append(Part(layer(T, .062, poly([(-.15, -.6), (.15, -.6), (.15, -1.2), (-.15, -1.2)], e=.03), .02), m(pocket)))
    return P
def pencils(T, cols=('#FFC23E', '#4C9BFF', '#9BD94C'), x0=-.09, y=-.6, step=.085):
    P = []
    for i, c in enumerate(cols):
        x = x0 + i * step; z = surf(T, x, y) + .055; h = .12 + .035 * (i % 2); P += [Part(capsule((x, y - .1, z), (x + .01, y + h, z + .005), .03), m(c, .4)), Part(capsule((x + .01, y + h + .02, z + .005), (x + .013, y + h + .065, z + .005), .026, .008), m('#F3D3A2'))]
    return P
def tie(T, col): return Part(union(layer(T, .03, poly([(-.045, -.3), (.045, -.3), (.08, -.74), (0, -.84), (-.08, -.74)])), at(rbox((.05, .045, .04), .025), 0, -.27, surf(T, 0, -.3) + .0)), m(col, .5))
def hoody(col, lining, cord='#FFF1D8'):
    ring_ = at(rot(torus(.25, .085), 14, 0, 0), 0, -.24, .0); hood = smooth(.12, ring_, at(ellipsoid(.3, .2, .12), 0, -.34, -.24)); T = torso(1.02)
    return [Part(hood, m(lining, .8)), Part(union(*[tube([(s * .08, -.31, .31), (s * .1, -.42, surf(T, s * .1, -.42) + .03), (s * .09, -.56, surf(T, s * .09, -.56) + .025)], .019) for s in (-1, 1)], *[dot(T, s * .09, -.6, .03, .04, .028, .02) for s in (-1, 1)]), m(cord, .6))]
def neck_phones(c='#FF6A4D'):
    band = smax(.01, at(rot(torus(.265, .034), 14, 0, 0), 0, -.2, -.02), lambda p: p[:, 2] - .1); cup = lambda s, r, h, o: at(rot(cyl(r, h, .03), 78, s * 24, 0), s * (.235 + o * .2), -.36, .235 + o)
    return [Part(band, m('#2F3650', .4)), Part(union(cup(-1, .125, .05, .0), cup(1, .125, .05, .0)), m('#2F3650', .5)), Part(union(cup(-1, .088, .03, .05), cup(1, .088, .03, .05)), m(c, .35))]
def magnifier():
    T = torso(); z = surf(T, .02, -.56) + .07; R = lambda f: at(rot(f, 84, 0, 0), .02, -.56, z); cord = tube([(-.2, -.24, .16), (-.14, -.36, surf(T, -.14, -.36) + .03), (.0, -.42, surf(T, 0, -.42) + .04)], .016)
    return [Part(union(cord, tube([(.2, -.24, .16), (.15, -.36, surf(T, .15, -.36) + .03), (.03, -.42, surf(T, .03, -.42) + .04)], .016)), m('#5A3B2E')), Part(R(torus(.12, .028)), m('#FFC23E', .25, metal=.6)), Part(R(cyl(.11, .012, .01)), mat('#BFE9FF', rough=.06, spec=1, glow=.15)), Part(capsule((.02, -.7, z), (.02, -.8, z + .01), .032), m('#7A4A2C', .4))]
def ribs(c, d, f=60): return stripes(c, d, f / np.pi, 1)
def thick_square():
    z = surf(skull(), .14, .3) + .06; sq = carve(.01, rbox((.122, .1, .026), .03), rbox((.082, .062, .1), .03))
    return union(*[at(sq, s * .143, .3, z) for s in (-1, 1)], capsule((-.03, .32, z), (.03, .32, z), .024), *[capsule((s * .255, .32, z - .01), (s * .372, .31, .02), .021) for s in (-1, 1)])
def scarf_wrap(col, band):
    """Headscarf with an inner band, tucked into a jacket."""
    f = smooth(.08, at(ellipsoid(.425, .47, .43), 0, .34, -.06), at(ellipsoid(.32, .3, .31), 0, -.06, 0), at(ellipsoid(.27, .2, .26), 0, -.3, .03), at(ellipsoid(.22, .19, .2), 0, .52, -.36))
    h = carve(.04, f, lambda p: np.maximum((np.hypot(p[:, 0] / .285, (p[:, 1] - .23) / .31) - 1) * .285, .02 - p[:, 2])); st = lambda P, r: on(f, P, r, -.012, .012)
    folds = smooth(.05, st([(-.3, .3), (-.27, .0), (-.1, -.2), (.12, -.27), (.26, -.2)], .034), st([(-.25, -.1), (-.06, -.33), (.15, -.4)], .03), st([(-.32, .5), (-.1, .72), (.16, .72), (.33, .52)], .026))
    return [Part(smooth(.03, h, bound(folds, (0, .1, .2), .85)), m(col, .75)), Part(smax(.015, at(ellipsoid(.375, .425, .375), 0, .3, .012), lambda p: .545 - p[:, 1], lambda p: .1 - p[:, 2], lambda p: p[:, 1] - .66), m(band, .7))]
def vest(col, w=1., open_=.17):
    T = torso(w); return Part(carve(.02, layer(T, .032, lambda p: np.abs(p[:, 0]) - .4 * w), poly([(-open_, -.12), (open_, -.12), (0, -.72)])), m(col))
def hoops(col, R=.075): return Part(union(*[at(rot(torus(R, .023), 90, 0, 0), s * .39, .1, .06) for s in (-1, 1)]), m(col, .25, metal=.5))


# ---- the sixteen
def dev_01(): return dict(skin=SKIN[6], hair=puff(), hair_col='#241618', hair_rough=.7, shirt='#F2593F', lashes=True, mouth='smile', lip='#A8414A', extra=bib(torso(), '#D9920F', metal='#FFF1D0') + [hoops('#FFC23E'), Part(crew(.03), m('#FF8A70'))])
def dev_02(): return dict(skin=SKIN[0], hair=mop(), hair_col='#D9591A', brow_col='#A8461A', shirt='#2F9A4A', w=1.02, freckles=True, mouth='grin', extra=hoody('#2F9A4A', '#58C46A'))
def dev_03(): return dict(skin=SKIN[1], hair='bob', hair_col='#B9BCC8', brow_col='#8C8C98', shirt='#D02A8C', specs='small', specs_col='#4A3A66', lashes=True, age=1, mouth='small', lip='#B83A58', extra=[polo_neck('#D02A8C')])
def dev_04(): return dict(skin=SKIN[3], hair='side', hair_col='#EDEAE6', beard_kind='short', shirt='#2C4482', w=1.05, age=2, brow_r=.026, mouth='smile', extra=lapels(1.05, '#2C4482', '#F4F1E8') + [Part(union(*[dot(torso(1.05), .1, y, .028, .028, .02, .035) for y in (-.7,)]), m('#FFC23E', .3, metal=.6))])
def dev_05():
    sw, sh = half_shaved(); return dict(skin=SKIN[0], hair=sw, hair_col='#1D1A26', shirt='#A98BE8', mouth='small', lip='#B4545C', extra=[Part(sh, m('#3A3442', .8)), ear_studs(.18, .026, '#E9EDF5')] + neck_phones())
def dev_06():
    T = torso(1.03); return dict(skin=SKIN[2], hair=long_hair(-.3, .06, .29, .5, -.01), hair_col='#33211E', beard_kind='short', shirt='#F4E9D6', w=1.03, age=1, mouth='smile', lip='#A8524A', extra=bib(T, '#D8322E', metal='#E9EDF5', pocket='#F0564A') + pencils(T))
def dev_07(): return dict(skin=SKIN[0], hair=crown_plait(), hair_col='#C2BECB', brow_col='#C9C4CC', shirt='#1E9E96', lashes=True, age=2, mouth='smile', lip='#C24A5E', extra=magnifier() + [collar_points('#FFF4E0')])
def dev_08(): return dict(skin=SKIN[5], hair=locks(), hair_col='#241A1E', hair_rough=.7, shirt='#F0761E', w=1.04, paint=ribs('#F0761E', '#E0640F', 34), mouth='grin', lip='#8E4642', extra=[Part(crew(.045), m('#FFA04E', .8))])
def dev_09(): return dict(skin=SKIN[2], hair=None, hair_col='#33221F', shirt='#F2A01E', lashes=True, age=1, mouth='smile', lip='#B0444E', extra=scarf_wrap('#8E2F78', '#E58BC8') + lapels(1, '#F2A01E', '#FFF1DC', open_=.13, collar=False))
def dev_10(): return dict(skin=SKIN[1], hair=None, hair_col='#C8571C', beard_kind=None, shirt='#3F9E6A', paint=checks('#2F8A5C', '#1F5E48', '#F2E7B4', 5), w=1.08, jaw=1.08, age=1, ruddy=.25, brow_r=.028, mouth='small', extra=[big_moustache('#C8571C')] + shirt_collar('#3F9E6A', 1.08, False))
def dev_11(): return dict(skin=SKIN[2], hair=long_hair(-.52, 0., .285, .49, .01), hair_col='#9A9BA6', brow_col='#6E6C78', shirt='#FBF0DC', lashes=True, age=2, mouth='grin', lip='#B0484E', extra=[vest('#12AFA8'), Part(crew(.03), m('#FFFFFF')), Part(union(*[dot(torso(), 0, y, .026, .026, .02, .032) for y in (-.79,)]), m('#FFC23E', .3, metal=.6))])
def dev_12():
    T = smooth(.12, torso(1.16), at(ellipsoid(.55, .44, .47), 0, -.86, .1)); return dict(skin=SKIN[4], hair=side_part(), hair_col='#1C171C', shirt='#8CC6F2', body=T, w=1.16, jaw=1.17, blush=.5, mouth='grin', extra=[tie(T, '#FFC51F'), collar_points('#FFFFFF', 0, .02)])
def dev_13(): return dict(skin=SKIN[3], hair=big_curls(), hair_col='#2B1A1C', shirt='#D81E3A', lashes=True, mouth='laugh', brows='up', lip='#C8323E', extra=lapels(1, '#E0283F', '#2A2233', collar=False) + [Part(at(star(.075, .025), .33, -.5, .3), m('#FFC23E', .25, metal=.5))])
def dev_14(): return dict(skin=SKIN[0], hair=long_hair(-.56, .1, .28, .5, -.015), hair_col='#1A1822', shirt='#7ADBB4', lashes=True, mouth='smile', lip='#BE5058', extra=shirt_collar('#A6EFD0') + [Part(layer(torso(), .022, poly([(.14, -.52), (.34, -.52), (.34, -.76), (.14, -.76)], e=.03), .015), m('#4FB890')), Part(capsule((.2, -.6, surf(torso(), .2, -.6) + .05), (.2, -.46, surf(torso(), .2, -.46) + .045), .024), m('#FF6A4D', .4))])
def dev_15():
    T = torso(1.07); return dict(skin=SKIN[1], hair=crew_cut(), hair_col='#BDBAC4', shirt='#E9DFC8', w=1.07, jaw=1.06, ruddy=.45, age=2, brow_r=.028, mouth='flat', extra=[Part(thick_square(), m('#2A2430', .25))] + shirt_collar('#E9DFC8', 1.07, False) + bib(T, '#7A4426', metal='#FFC23E', pocket='#94582F'))
def dev_16(): return dict(skin=SKIN[5], hair=braids_up(), hair_col='#2A1A20', shirt='#8A4FE8', lashes=True, mouth='grin', lip='#A8425A', extra=[Part(at(rot(torus(.17, .062), 6, 0, 0), 0, .765, -.06), m('#FFC51F', .6)), ear_studs(.165, .034)] + lapels(1, '#7B3FE0', '#FFE9A8', open_=.15, collar=False))

def big_moustache(col):
    sk = skull(1.08); return Part(smooth(.04, *[on(sk, [(s * .01, .165), (s * .07, .172), (s * .14, .145), (s * .2, .105), (s * .235, .135)], .06, .012, .022) for s in (-1, 1)]), m(col, .6))
def side_part():
    return comb(carve(.015, smooth(.05, _cap(.035, .008), E_(.27, .11, .3, 4, 0, -12, .09, .7, .03), E_(.13, .09, .27, 4, 0, 34, -.26, .63, .0), *_burns(.38)), at(rot(rbox((.009, .3, .5), .004), 0, 0, 24), -.28, 1.0, .05)), (.45, 1, .1), .011, 50)
def founder_desk():
    cap = cap_hat('#FF6B9A', '#E0487C'); T = torso(1.02)
    return dict(skin=SKIN[3], hair='ring', hair_col='#4A2C22', shirt='#6A55E0', w=1.02, mouth='smile', extra=cap + hoody('#6A55E0', '#8470F2'))

# ---- the new rivals
def boss_corvane(): return dict(skin='#C48760', hair=slick(), hair_col='#241C22', hair_rough=.45, shirt='#1C3FA8', w=1.03, age=1, brows='sly', mouth='cool', extra=[polo_neck('#1C3FA8', .2, -.19, .12)])
def boss_corvane_angry():
    sk = mat('#C48760', rough=.55); el = (.66, -.62, .36); wr = np.array((.4, .28, .5)); h = np.array((.29, .43, .47)); f = lambda a, b: tuple(h + np.array((a, b, 0)))
    arm = [Part(smooth(.05, capsule((.52, -.55, .05), el, .17, .135), capsule(el, tuple(wr - np.array((.03, .12, 0))), .13, .1)), m('#1C3FA8')), Part(torus_at(wr - np.array((.045, .16, 0)), .085), m('#3F6BE0', .6)),
           Part(smooth(.03, capsule(tuple(wr - np.array((.03, .12, 0))), tuple(h), .072, .08), *[capsule(f(.0, dy * .9), (h[0] - .2, h[1] + dy * 1.05 + .03, .43), .036, .032) for dy in (-.055, .015, .085)], capsule(f(.03, .04), (h[0] + .02, h[1] + .16, .4), .036, .032)), sk)]
    k = boss_corvane(); return {**k, 'brows': 'cross', 'mouth': 'frown', 'eyes': 'narrow', 'extra': k['extra'] + arm}
def torus_at(p, r): return at(rot(torus(r, .04), 0, 0, 24), *p)
def boss_zhurav(): return dict(skin=SKIN[0], hair=sharp_crop(), hair_col='#F0E6C0', brow_col='#A8925A', shirt='#1FB84A', w=1.02, jaw=.96, lashes=True, brows='sly', mouth='sly', lip='#C22A4E', extra=lapels(1.02, '#22C452', '#26203A', collar=False) + [ear_studs(.16, .036, '#E9EDF5')])
def boss_zhurav_angry():
    sk = mat(SKIN[0], rough=.55); e = (.62, -.72, .34); h = np.array((.3, -.3, .66)); d = direction((-.72, .2, .42)); up = np.array((0, 1., 0)); g = lambda a, b, c=0: tuple(h + d * a + up * b + np.array((0, 0, c)))
    arm = [Part(smooth(.05, capsule((.5, -.55, .05), e, .17, .14), capsule(e, g(-.2, -.04), .13, .1)), m('#22C452')), Part(smooth(.03, capsule(g(-.2, -.04), g(0, 0), .07, .085), at(ellipsoid(.1, .1, .1), *h), capsule(g(.05, .045), g(.34, .06), .042, .036), capsule(g(.0, .08, .04), g(.13, .03, .1), .04, .034), *[capsule(g(.08, y), g(.03, y, .09), .042) for y in (-.03, -.09)]), sk)]
    k = boss_zhurav(); return {**k, 'brows': 'cross', 'mouth': 'shout', 'extra': k['extra'] + arm}

def wing(n=15):
    """A blade that rises from the shoulder, bends and falls to a point."""
    t = np.linspace(0, 1, n); mid = lambda x: .62 * np.sin(np.pi * min(x, 1) * .86) - .12 * x; w = lambda x: .27 * (1 - x) ** .75 + .02
    return [(.86 * x, mid(x) + w(x) * .7) for x in t] + [(.86 * x, mid(x) - w(x)) for x in t[::-1]]
def emblem_corvane():
    a = prism(wing()[::-1], .12, .03); b = prism([(-x, y) for x, y in wing()], .12, .03); body = smooth(.06, at(rot(ellipsoid(.15, .36, .15), 14, 0, 0), 0, -.16, .06), at(sphere(.13), 0, .12, .15))
    tail = at(prism([(-.17, -.24), (0, -.12), (.17, -.24), (.05, .12), (-.05, .12)], .06, .04), 0, -.46, .0)
    return [Part(at(rot(a, 0, -14, 6), .03, -.12, 0), m('#1E63E8', .28)), Part(at(rot(b, 0, 14, 6), -.03, -.12, 0), m('#4C9BFF', .3)), Part(union(body, tail), m('#12327E', .3))]
def emblem_zhurav():
    st = lambda i: at(rbox((.24, .2 + .19 * i, .24), .07), -.5 + .5 * i, -.5 + .19 * i, 0); c = ('#0F8A3C', '#22B84C', '#7BE05A')
    tops = [Part(at(rbox((.27, .06, .27), .05), -.5 + .5 * i, -.3 + .38 * i, 0), m('#D6FFB8' if i == 2 else '#A6F08A', .35)) for i in range(3)]
    return [Part(st(i), m(c[i], .35)) for i in range(3)] + tops


DEVS = [f'dev_{i:02d}' for i in range(1, 17)]; OLD = ['engineer_1', 'engineer_2'] + [f'lead_{i:02d}' for i in range(1, 13)]
BOSSES = ['boss_corvane', 'boss_corvane_angry', 'boss_zhurav', 'boss_zhurav_angry']; EMB_ = ['emblem_corvane', 'emblem_zhurav']
MOOD = dict(work=dict(eyes='open', brows='calm', mouth='small'), happy=dict(eyes='happy', brows='up', mouth='laugh'), tired=dict(eyes='closed', brows='sad', mouth='oh'))
CREW = OLD + DEVS + ['founder_desk']
NAMES = DEVS + BOSSES + EMB_ + ['founder_desk'] + [f'{n}_{k}' for n in CREW for k in MOOD]

def cast(name): return globals()[name]() if name in globals() and name not in ap.PEOPLE else ap.person(name)
def scene(name):
    if name in EMB_: return globals()[name](), EMB
    who, _, mood = name.rpartition('_')
    if mood not in MOOD: return bust(**cast(name)), CAM
    P = bust(**{**cast(who), **MOOD[mood]}); low = lambda dy, **k: place(place(P, y=1.0), y=-1.0 + dy, **k)
    return dict(work=lambda: low(-.05, rx=11, ry=-16), happy=lambda: low(.0, rz=3), tired=lambda: low(-.1, x=-.15, rx=8, rz=-9))[mood](), CAM

def go(job):
    name, out, draft = job; P, k = scene(name); render(P, size=200 if draft else 320, ss=1 if draft else 2, **k).save(Path(out) / f'{name}.png', optimize=True); return name

if __name__ == '__main__':
    a = sys.argv[1:]
    def opt(f, d):
        if f not in a: return d
        i = a.index(f); a.pop(i); return a.pop(i)
    draft = opt('--draft', None); jobs = int(opt('--jobs', 4)); out = Path(draft) if draft else OUT; out.mkdir(parents=True, exist_ok=True)
    names = [n for n in NAMES if not a or any(n == q or (q.endswith('*') and n.startswith(q[:-1])) for q in a)]
    with ProcessPoolExecutor(min(jobs, 4)) as ex:
        for n in ex.map(go, [(n, str(out), bool(draft)) for n in names]): print(n, flush=True)
