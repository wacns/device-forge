"""Package (d): people, Pip, the tutorial hand and the company emblems.

    python art_people.py [name or prefix* ...] [--draft DIR] [--jobs N]

No names: everything. Finals: 320 px (hands 256 px) into the game's Resources folder. --draft writes 160 px
pictures with single sampling into DIR. person('lead_05') returns the keywords of a cast member for bust()/figure().
"""
import os
os.environ.setdefault('OMP_NUM_THREADS', '1'); os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
from common_people import *

OUT = Path(__file__).resolve().parents[2] / 'Client.Unity/Assets/DeviceForge/Art/Resources/DFArt/people'
CAM = dict(yaw=16, pitch=6, zoom=.95, center=(0, .11, 0)); PIP = dict(yaw=18, pitch=8, zoom=1.09, center=(0, -.03, 0)); EMB = dict(yaw=20, pitch=12, zoom=1.02)


# ---- clothes: every function returns extra Parts laid over torso(w)
def m(c, r=.65, **k): return mat(c, rough=r, **k)
def mirror(P): return [(-x, y) for x, y in P]
def collar_points(col, y=0., z=0.):
    P = [(.0, .0), (.045, .075), (.15, .06), (.165, -.0), (.085, -.12)]; f = prism(P, .028, .022)
    return Part(union(at(rot(f, -16, 26, 0), .0, -.225 + y, .262 + z), at(rot(prism(mirror(P)[::-1], .028, .022), -16, -26, 0), .0, -.225 + y, .262 + z)), m(col))
def lapels(w, coat, shirt, tie=None, open_=.17, collar=True):
    """Jacket front: shirt triangle, two lapels, shirt collar, tie."""
    T = torso(w); L = [(-.13, -.17), (-.25, -.27), (-.24, -.45), (-.02, -.9), (.0, -.8), (-.1, -.42)]
    P = [Part(layer(T, .012, poly([(-open_, -.18), (open_, -.18), (.0, -.86)])), m(shirt)), Part(union(layer(T, .04, poly(L)), layer(T, .04, poly(mirror(L)))), coat if isinstance(coat, Mat) else m(coat))]
    if collar: P.append(collar_points(shirt))
    if tie: P.append(Part(union(layer(T, .03, poly([(-.045, -.3), (.045, -.3), (.07, -.72), (0, -.82), (-.07, -.72)])), at(rbox((.045, .04, .04), .025), 0, -.27, .27)), m(tie, .5)))
    return P
def shirt_collar(col, w=1., buttons=True):
    T = torso(w); P = [collar_points(col)]
    return P + ([Part(union(*[dot(T, 0, y, .022, .022, .018) for y in (-.42, -.58)]), m('#FFF4E0', .4))] if buttons else [])
def straps(w, col, x=.24, width=.055, metal='#FFC23E', bib=None):
    T = torso(w); P = [Part(union(*[layer(T, .03, poly([(s * x - width, 0), (s * x + width, 0), (s * x + width, -1.2), (s * x - width, -1.2)])) for s in (-1, 1)]), m(col))]
    if bib: P += [Part(layer(T, .042, poly([(-.31, bib), (.31, bib), (.38, -1.2), (-.38, -1.2)], e=.05), .03), m(col)), Part(union(*[dot(T, s * x, bib - .05, .04, .04, .03, .04) for s in (-1, 1)]), m(metal, .3, metal=.6))]
    return P
def scarf(col, r=.085, y=-.2): return Part(smooth(.05, at(rot(torus(.2, r), 10, 0, 0), 0, y, .02), at(rot(ellipsoid(.1, .2, .06), -12, 0, 8), .14, y - .22, .31)), m(col, .8))
def stripes(a, b, f=16, ax=1):
    A, B = srgb(a), srgb(b); return lambda p, N, c: np.where((np.sin(p[:, ax] * f * np.pi) > 0)[:, None], A, B).astype(F)
def checks(a, b, c, f=5.5):
    A, B, C = srgb(a), srgb(b), srgb(c)
    def paint(p, N, _):
        u = (p[:, 0] * f) % 1 < .5; v = (p[:, 1] * f) % 1 < .5; o = np.where((u & v)[:, None], B, np.where((u ^ v)[:, None], (A + B) / 2, A)); l = ((p[:, 0] * f + .25) % 1 < .09) | ((p[:, 1] * f + .25) % 1 < .09)
        return np.where(l[:, None], C, o).astype(F)
    return paint
def cap_hat(col, brim):
    dome = smax(.03, at(ellipsoid(.43, .4, .44), 0, .5, -.03), lambda p: .5 - p[:, 1] - p[:, 2] * .1); b = at(rot(smax(.03, cyl(.31, .03, .025), lambda p: -.02 - p[:, 2]), 13, 0, 0), 0, .575, .37)
    return [Part(union(dome, at(sphere(.035), 0, .9, -.03)), m(col)), Part(b, m(brim))]
def headband(col): return Part(smax(.02, at(ellipsoid(.425, .455, .435), 0, .36, -.04), lambda p: np.abs(p[:, 1] - .58 + p[:, 2] * -.12) - .045), m(col))
def bucket_hat(col, band):
    dome = at(cone(.42, .33, .17, .08), 0, .74, -.05); br = at(cone(.53, .42, .06, .03), 0, .585, -.05)
    return [Part(carve(.02, smooth(.03, dome, br), at(cyl(.4, .3, .02), 0, .33, -.05)), m(col, .8)), Part(at(cyl(.428, .035, .02), 0, .645, -.05), m(band))]
def flat_cap(col):
    top = smooth(.05, at(rot(ellipsoid(.44, .16, .47), 10, 0, 0), 0, .67, .03), at(ellipsoid(.41, .19, .4), 0, .57, -.07)); top = smax(.03, top, lambda p: .52 - p[:, 1] + p[:, 2] * .12)
    return [Part(top, mat(col, rough=.85, paint=checks(col, '#7E6B58', '#C9A46A', 7))), Part(union(at(rot(smax(.03, ellipsoid(.33, .035, .2), lambda p: -p[:, 2] - .02), 10, 0, 0), 0, .575, .36), at(sphere(.035), 0, .83, 0)), m('#5E4C3E', .8))]
def headscarf():
    f = smooth(.08, at(ellipsoid(.43, .47, .43), 0, .33, -.05), at(ellipsoid(.36, .3, .34), 0, -.08, 0), at(ellipsoid(.42, .2, .33), 0, -.36, .02))
    h = carve(.04, f, lambda p: np.maximum((np.hypot(p[:, 0] / .285, (p[:, 1] - .24) / .315) - 1) * .285, .02 - p[:, 2]))
    fold = smooth(.05, *[on(f, pts, .035, -.012, .012) for pts in ([(-.3, -.05), (-.12, -.21), (.1, -.27), (.3, -.24)], [(-.34, -.2), (-.12, -.36), (.12, -.42), (.32, -.38)])])
    return smooth(.03, h, bound(fold, (0, -.2, .3), .6))
def waistcoat(col, bow):
    T = torso(1.03); v = Part(carve(.02, layer(T, .03, lambda p: np.abs(p[:, 0]) - .37), poly([(-.17, -.14), (.17, -.14), (0, -.62)])), m(col))
    return [v] + shirt_collar('#F3F4FA', 1.03, False) + [Part(union(*[at(rot(ellipsoid(.085, .055, .035), 0, 0, s * 12), s * .075, -.29, .285) for s in (-1, 1)], at(sphere(.036), 0, -.29, .3)), m(bow)), Part(union(*[dot(T, 0, y, .024, .024, .018, .03) for y in (-.68, -.8)]), m('#FFC23E', .3, metal=.6))]
def ear_studs(y=.165, r=.03, col='#FFC23E'): return Part(union(*[at(sphere(r), s * .38, y, .03) for s in (-1, 1)]), m(col, .25, metal=.7))


def grey_streak(p, N, c):
    g = ((np.abs(p[:, 0] - .1 - (p[:, 1] - .5) * -.25) < .055) & (p[:, 1] > .42)) | ((np.sin(p[:, 1] * 27 + 1) > .55) & (p[:, 1] < .12)); return np.where(g[:, None], srgb('#7D7688'), c).astype(F)

# ---- the cast: each entry returns keywords for bust()
def engineer_1(): return dict(skin=SKIN[4], hair='bun', hair_col='#2A1A1C', shirt='#FFE2B0', lashes=True, mouth='smile', lip='#B0484A', extra=[headband('#FFB02E')] + straps(1, '#17A596', bib=-.42))
def engineer_2(): return dict(skin=SKIN[1], hair='side', hair_col='#8A6A4E', beard_kind='moustache', shirt='#F4F1E8', w=1.06, age=1, mouth='small', extra=straps(1.06, '#F07A22', bib=-.42, metal='#E9EDF5') + shirt_collar('#F4F1E8', 1.06, False))
def lead_01(): return dict(skin=SKIN[5], hair='curls_short', hair_col='#A9A5AD', shirt='#2F7FD0', specs='round', specs_col='#E23B3B', lashes=True, age=2, lip='#A83C48', collar='#F4F1E8')
def lead_02(): return dict(skin=SKIN[2], hair='crop', hair_col='#1D1A20', beard_kind='full', shirt='#2F9A55', w=1.05, collar='#257C44', mouth='smile', lip='#B35A50')
def lead_03(): return dict(skin=SKIN[0], hair='bob', hair_col='#1F1B26', shirt='#FFC51F', shirt_rough=.25, lashes=True, mouth='grin', extra=[Part(smooth(.04, at(rot(torus(.24, .085), 12, 0, 0), 0, -.24, -.02)), m('#FFB400', .25)), Part(union(*[dot(torso(), 0, y, .035, .035, .025) for y in (-.45, -.64)]), m('#F4F7FF', .3))])
def lead_04(): return dict(skin=SKIN[0], hair=None, hair_col='#F1EFEA', beard_kind='full', shirt='#3A8BE0', w=1.05, age=2, brow_r=.027, mouth='smile', extra=shirt_collar('#5CA6F0', 1.05, False))
def lead_05(): return dict(skin=SKIN[1], hair='bun', hair_col='#E9B44C', brow_col='#A8762C', shirt='#8A57E0', lashes=True, mouth='smile', lip='#C24A55', extra=lapels(1, '#7A45D6', '#FFF1E0', collar=False))
def lead_06(): return dict(skin=SKIN[6], hair='fade', hair_col='#120E12', hair_rough=.8, shirt='#FF6A4D', w=1.04, mouth='grin', lip='#8E4642', extra=shirt_collar('#FF8A70', 1.04))
def lead_07(): return dict(skin=SKIN[2], hair='waves', hair_col='#7A4526', shirt='#8E97AD', lashes=True, age=1, mouth='smile', lip='#B0444A', extra=lapels(1, '#8E97AD', '#FF8FA8', collar=False))
def lead_08(): return dict(skin=SKIN[2], hair=None, hair_col='#3A2620', shirt='#E8793A', lashes=True, mouth='smile', lip='#B5484E', extra=[Part(headscarf(), m('#16B0A4', .75))])
def lead_09(): return dict(skin=SKIN[3], hair='curls_big', hair_col='#3B2018', shirt='#FFFFFF', paint=stripes('#FFF6E6', '#E0484A', 7), specs='round', mouth='smile', collar='#E0484A')
def lead_10(): return dict(skin=SKIN[4], hair='plait', hair_col='#262028', hair_paint=grey_streak, shirt='#F5A11E', lashes=True, age=1, mouth='smile', lip='#A8414A', extra=lapels(1, '#FFB53A', '#FFF1DC', open_=.2, collar=False))
def lead_11(): return dict(skin=SKIN[2], hair='side', hair_col='#9A9CA6', shirt='#F3F4FA', age=2, mouth='small', w=1.03, brow_r=.026, extra=waistcoat('#37405E', '#E05A6A'))
def lead_12(): return dict(skin=SKIN[0], hair='pixie', hair_col='#F4F3F6', brow_col='#C9C2C6', shirt='#3FA6B5', lashes=True, age=2, mouth='grin', lip='#D0486A', extra=[scarf('#FF3F96')])

def rev_benchmark():
    R = lambda f: at(rot(f, -12, -8, -7), .302, -.615, .438)
    return dict(skin=SKIN[3], hair='bob', hair_col='#3A2230', shirt='#9BD3E8', specs='square', specs_col='#F2F5FF', lashes=True, lip='#A8434A', mouth='flat', age=1,
        extra=lapels(1., '#F6F8FF', '#5FB6DA') + [Part(at(rot(rbox((.2, .15, .025), .025), -12, -8, -7), .3, -.62, .42), m('#2F3650', .3)), Part(R(rbox((.165, .115, .02), .015)), mat('#58E0CC', glow=.45)),
                                                  Part(union(*[R(at(rbox((.022, h, .012), .01), x, h - .08, .025)) for x, h in ((-.09, .03), (-.03, .055), (.03, .045), (.09, .078))]), mat('#FFF8EC', glow=.4))])
def rev_pocket():
    vest = Part(carve(.02, layer(torso(1.03), .03, lambda p: np.abs(p[:, 0]) - .43), poly([(-.2, -.14), (.2, -.14), (0, -.5)])), mat('#C8553D', rough=.85, paint=stripes('#D1603F', '#E9A04A', 9)))
    purse = [Part(at(ellipsoid(.16, .13, .08), .3, -.6, .4), m('#8E5BD0', .5)), Part(union(at(arc(.13, .022, 75), .3, -.6, .42), at(sphere(.034), .275, -.45, .42), at(sphere(.034), .325, -.45, .42)), m('#FFC23E', .28, metal=.6))]
    return dict(skin=SKIN[1], hair='ring', hair_col='#D9D4CE', shirt='#F1EEE4', w=1.03, age=2, brow_r=.026, mouth='small', nose=1.15, extra=[vest] + shirt_collar('#F1EEE4', 1.03, False) + flat_cap('#94826C') + purse)
def rev_field():
    st = straps(1, '#B5602E', x=.27, width=.06) + [Part(union(*[at(rbox((.075, .035, .03), .02), s * .27, -.6, surf(torso(), .27, -.6) + .03) for s in (-1, 1)]), m('#FFC23E', .3, metal=.6))]
    return dict(skin=SKIN[5], hair='curls_short', hair_col='#1E1418', shirt='#4FA35A', freckles=True, mouth='small', lip='#A34A48', collar='#3B8348', extra=st + bucket_hat('#F0B93A', '#2F8F83'))

def deal_brightway(): return dict(skin=SKIN[2], hair='waves', hair_col='#4A2A22', shirt='#FFB812', lashes=True, age=1, mouth='grin', lip='#C8323E', extra=lapels(1, '#FFB812', '#FFF6E6', collar=False) + [Part(union(*[at(rot(torus(.075, .027), 90, 0, 0), s * .395, .09, .1) for s in (-1, 1)]), m('#FF5A7E', .3))])
def deal_metro():
    band = at(rot(smax(.01, torus(.425, .03), lambda p: p[:, 2]), 90, 0, 0), 0, .36, 0)
    hs = [Part(union(band, tube([(-.42, .2, .06), (-.38, .06, .26), (-.2, .02, .4)], .02)), m('#E9EDF5', .3)), Part(union(*[at(rot(cyl(.105, .05, .03), 0, 0, 90), s * .41, .27, 0) for s in (-1, 1)]), m('#2F3650', .4)), Part(at(ellipsoid(.05, .035, .035), -.18, .02, .41), m('#5AA9FF', .4))]
    return dict(skin=SKIN[5], hair='fade', hair_col='#15101A', hair_rough=.8, shirt='#2B62D0', w=.95, mouth='smile', lip='#8E4642', extra=lapels(.95, '#2B62D0', '#F1F5FF', '#58C4FF') + hs)
def deal_pocketmart():
    T = smooth(.12, torso(1.12), at(ellipsoid(.5, .42, .44), 0, -.86, .08)); st = lambda s: poly([(s * .235 - .04, -.1), (s * .235 + .04, -.1), (s * .235 + .04, -.5), (s * .235 - .04, -.5)])
    ap = [Part(layer(T, .035, poly([(-.29, -.42), (.29, -.42), (.46, -1.3), (-.46, -1.3)], e=.05), .03), m('#8FD02E')), Part(union(layer(T, .03, st(-1)), layer(T, .03, st(1))), m('#6FAE1E')), Part(layer(T, .055, poly([(-.17, -.58), (.17, -.58), (.17, -1.2), (-.17, -1.2)], e=.04), .02), m('#B5EA5A'))]
    return dict(skin=SKIN[3], hair='side', hair_col='#2A1C1C', beard_kind='moustache', shirt='#FFF1DC', body=T, jaw=1.16, mouth='smile', blush=.6, extra=ap)
def deal_cellar():
    pearls = bound(union(*[at(sphere(.034), .215 * np.sin(a), -.2 - .11 * np.cos(a), .03 + .245 * np.cos(a)) for a in np.radians(range(-34, 35, 17))]), (0, -.28, .15), .35)
    return dict(skin=SKIN[0], hair='pixie', hair_col='#C3C6D2', brow_col='#9A9AA6', shirt='#7E1F3E', shirt_rough=.85, lashes=True, age=2, brows='one_up', mouth='cool', lip='#9E1F3E', extra=lapels(1, '#96284C', SKIN[0], collar=False) + [Part(pearls, m('#F8F2EC', .15))])
def deal_clearline(): return dict(skin=SKIN[2], hair='side', hair_col='#3B302C', shirt='#F0A52E', paint=checks('#F0A52E', '#2F9E77', '#FFF1D0', 5), w=1.06, age=1, brows='up', mouth='grin', extra=lapels(1.06, '#D94F3A', '#FFF6E6', '#7B4FD0'))
def deal_lastcall():
    T = torso(); zip_ = Part(union(on(T, [(.25, -.62), (.32, -.55), (.39, -.48)], .02, .004), dot(T, .235, -.64, .03, .035, .03, .01), *[dot(T, s * .19, y, .024, .024, .02, .045) for s in (-1, 1) for y in (-.33, -.43)]), m('#E9EDF5', .25, metal=.6))
    return dict(skin=SKIN[5], hair='pixie', hair_col='#E03A2E', brow_col='#7A1F1C', shirt='#332B44', shirt_rough=.2, lashes=True, brows='sly', mouth='sly', lip='#C23A4A', extra=lapels(1, m('#4A3F60', .18, spec=1), '#F4F1E8', open_=.15, collar=False) + [zip_, ear_studs()])
def deal_northgate(): return dict(skin=SKIN[4], hair='fade', hair_col='#B8B4BC', shirt='#343C5A', specs='round', specs_col='#F0B63C', age=2, mouth='small', lip='#9A4A46', extra=lapels(1, '#46507A', '#F3F4FA', '#E0A83A'))

def boss_kobbel():
    sk = mat(SKIN[1], rough=.55); a = [np.array(q) for q in ((-.47, -.8, .3), (.24, -.6, .5), (.47, -.8, .3), (-.24, -.74, .52))]; mid = lambda p, q, t: p + (q - p) * t
    arms = [Part(union(*[smooth(.04, capsule((e * .56, -.5, .05), q, .17, .15), capsule(q, mid(q, r, .3), .15, .125)) for e, q, r in ((-1, a[0], a[1]), (1, a[2], a[3]))]), m('#3F5F94')), Part(union(*[capsule(mid(q, r, .3), mid(q, r, .36), .135) for q, r in (a[:2], a[2:])]), m('#8FB2E6')),
            Part(union(*[smooth(.04, capsule(mid(q, r, .3), r, .105, .085), at(ellipsoid(.12, .1, .09), *r)) for q, r in (a[:2], a[2:])]), sk)]
    return dict(skin=SKIN[1], hair='ring', hair_col='#7A4A2C', shirt='#3F5F94', w=1.16, jaw=1.14, ruddy=.35, age=1, brow_r=.03, nose=1.25, mouth='sly', extra=cap_hat('#FF6A2A', '#D94A14') + shirt_collar('#5479B5', 1.16, False) + arms)
def boss_vantine():
    return dict(skin=SKIN[5], hair='bun', hair_col='#8D8794', shirt='#EADBB6', w=.94, jaw=.94, lashes=True, age=1, brows='one_up', mouth='cool', lip='#8E2440',
        extra=[Part(at(cone(.235, .185, .12, .04), 0, -.17, 0), m('#F7EBCB')), Part(at(rot(cyl(.075, .03, .02), 74, 0, 0), 0, -.33, .285), m('#E0A83A', .22, metal=.7)), Part(at(ellipsoid(.04, .04, .025), 0, -.322, .32), m('#19B59F', .08, spec=1)),
               ear_studs(.155, .036, '#E0A83A'), Part(layer(torso(.94), .02, poly([(-.035, -.3), (.035, -.3), (.035, -1.2), (-.035, -1.2)])), m('#D8C391'))])
def boss_echoline():
    e = np.array((.6, -.86, .3)); h = np.array((.62, -.13, .36)); d = direction(h - e); at_ = lambda x, y, z=0: tuple(h + np.array((x, y, z)))
    arm = [Part(smooth(.05, capsule((.5, -.6, .05), e, .17, .13), capsule(e, e + d * .12, .13, .12)), m('#7C93B0')),
           Part(smooth(.035, capsule(e, h, .085, .07), at(ellipsoid(.1, .11, .08), *h), capsule(at_(-.055, .07), at_(-.07, .27), .04), capsule(at_(.02, .08, .03), at_(.02, .1, .09), .042), capsule(at_(.075, .06, .03), at_(.075, .07, .085), .038), capsule(at_(-.09, -.02, .03), at_(-.03, .02, .1), .038)), mat(SKIN[0], rough=.55))]
    M = lambda t, c, f: [Part(capsule(e + d * t, e + d * (t + .03), .1), m(c, .4)), Part(at(rot(cyl(.082, .025, .015), 82, 8, 0), *(e + d * (t + .015) + np.array((0, 0, .09)))), m(c, .3)), Part(at(rot(cyl(.062, .03, .012), 82, 8, 0), *(e + d * (t + .015) + np.array((0, 0, .098)))), mat(f, rough=.2, glow=.3))]
    return dict(skin=SKIN[0], hair='quiff', hair_col='#C08A4A', shirt='#7C93B0', w=.97, jaw=.95, brows='sly', mouth='sly', look=.012, extra=shirt_collar('#9FB3CC', .97) + arm + M(.24, '#2F3650', '#E8F2FF') + M(.44, '#E07B3C', '#BFF3C8'))

MOODS = dict(rev_benchmark_happy=dict(brows='up', mouth='grin'), rev_benchmark_cross=dict(brows='one_down', mouth='frown', eyes='narrow'), rev_pocket_happy=dict(brows='up', mouth='grin', eyes='happy'), rev_pocket_cross=dict(brows='cross', mouth='purse'),
    rev_field_happy=dict(brows='up', mouth='laugh', eyes='happy'), rev_field_cross=dict(brows='cross', mouth='puff', blush=.7), boss_kobbel_angry=dict(brows='cross', mouth='shout', ruddy=.6),
    boss_vantine_angry=dict(brows='cross', mouth='frown', eyes='narrow'), boss_echoline_angry=dict(brows='sad', mouth='bite', eyes='wide', blush=.8, look=-.02))
def person(name, **over):
    """Keywords of a cast member, for bust() or figure()."""
    base = name if name in globals() else name.rsplit('_', 1)[0]; return {**globals()[base](), **MOODS.get(name, {}), **over}


# ---- pictures without a face
def founder():
    T = torso(1.02); hood = carve(.03, smooth(.14, at(rot(torus(.27, .11), 16, 0, 0), 0, -.25, .03), at(ellipsoid(.3, .2, .1), 0, -.4, -.24), at(ellipsoid(.16, .17, .08), 0, -.53, -.29)), at(rot(ellipsoid(.2, .1, .2), 16, 0, 0), 0, -.2, 0))
    dome = smax(.03, at(ellipsoid(.42, .42, .43), 0, .43, 0), lambda p: .33 - p[:, 1]); brim = at(rot(smax(.03, cyl(.31, .03, .025), lambda p: -.02 - p[:, 2]), 8, 0, 0), 0, .4, .36)
    hairs = smax(.04, at(ellipsoid(.385, .42, .385), 0, .3, 0), lambda p: .1 - p[:, 1], lambda p: p[:, 2] - .14)
    P = [Part(union(skull(), at(cyl(.135, .22, .03), 0, -.12, 0), *[at(ellipsoid(.05, .085, .07), s * .365, .24, 0) for s in (-1, 1)]), m(SKIN[3], .55)), Part(hairs, m('#4A2C22')),
         Part(carve(.02, dome, at(rot(cyl(.12, .1, .02), 90, 0, 0), 0, .44, -.42)), m('#FF6B9A')), Part(brim, m('#E0487C')), Part(smax(.02, grow(dome, .012), lambda p: np.abs(p[:, 1] - .365) - .03, lambda p: p[:, 2] + .1), m('#FFF1D8')),
         Part(at(sphere(.04), 0, .85, 0), m('#FFF1D8')), Part(T, m('#6A55E0')), Part(hood, m('#8470F2'))]
    return place(P, ry=164), CAM
def seat_empty():
    c = '#8C6BF0'; P = [Part(at(rot(rbox((.36, .33, .08), .075), -8, 0, 0), 0, .1, -.24), m(c)), Part(at(rbox((.4, .085, .34), .08), 0, -.3, .02), m(c)), Part(union(at(rot(rbox((.05, .2, .03), .025), -4, 0, 0), 0, -.2, -.33), at(cyl(.05, .2, .02), 0, -.5, 0)), m('#3E4666', .35)),
         Part(union(*[rot(at(rbox((.045, .035, .19), .03), 0, -.68, .19), 0, a, 0) for a in range(0, 360, 72)]), m('#4C5578', .35)), Part(union(*[rot(at(sphere(.065), 0, -.74, .38), 0, a, 0) for a in range(0, 360, 72)]), m('#2F3650', .4)),
         Part(union(*[tube([(s * .4, -.28, .0), (s * .47, -.12, .0), (s * .47, -.05, .12)], .035) for s in (-1, 1)]), m('#4C5578', .35)), Part(union(*[at(rbox((.05, .03, .17), .028), s * .47, -.03, .06) for s in (-1, 1)]), m('#3E4666', .4)),
         Part(union(capsule((0, .96, 0), (0, .84, 0), .026), at(cyl(.1, .025, .02), 0, .97, 0)), m('#C8CDE0', .4)), Part(cut(at(cone(.27, .09, .11, .03), 0, .76, 0), at(cone(.25, .07, .11, .02), 0, .73, 0)), m('#FF8A4C', .4)), Part(at(sphere(.1), 0, .67, 0), mat('#FFE9A0', glow=.8))]
    return P, dict(yaw=24, pitch=10, zoom=1.08, center=(.03, .08, 0), ground=-.81)

def aim(yaw, pitch, zoom, u, v):
    """Camera that puts the origin at (u, v) of the frame, measured from the top left."""
    a, b = np.radians(yaw), np.radians(pitch); fw = -np.array((np.sin(a) * np.cos(b), np.sin(b), np.cos(a) * np.cos(b))); r = np.cross(fw, (0, 1, 0)); r /= np.linalg.norm(r); up = np.cross(r, fw)
    c = -((2 * u - 1) * r + (1 - 2 * v) * up) * zoom; return dict(yaw=yaw, pitch=pitch, zoom=zoom, center=tuple(float(q) for q in c))


# ---- emblems
def plate(r, h, e): return rot(cyl(r, h, e), 90, 0, 0)
def emblem_kobbel():
    sh = lambda s: [(-.68 * s, .62 * s), (0, .74 * s), (.68 * s, .62 * s), (.64 * s, -.05 * s), (.4 * s, -.5 * s), (0, -.82 * s), (-.4 * s, -.5 * s), (-.64 * s, -.05 * s)]
    f = prism(sh(1), .16, .07); rows = [smax(.05, f, at(rbox((1, (b - a) / 2, .4), .05), 0, (a + b) / 2, 0)) for a, b in ((.2, .9), (-.27, .15), (-1, -.32))]
    studs = union(*[at(plate(.085, .05, .03), x, y, .17) for x, y in ((-.38, .42), (0, .42), (.38, .42), (-.24, -.06), (.24, -.06), (0, -.5))])
    return [Part(prism(sh(.92), .1, .05), m('#7A1F12'))] + [Part(r, m(c, .4)) for r, c in zip(rows, ('#FF7A30', '#F2551F', '#D93A1C'))] + [Part(studs, m('#FFC08A', .4))]
def emblem_vantine():
    a = np.linspace(0, 2 * np.pi, 41); pts = [(.40 * np.sin(t), .2 * np.sin(2 * t), .19 + .05 * np.cos(t)) for t in a]
    rib = bound(smooth(.02, *[capsule(p, q, .07) for p, q in zip(pts, pts[1:])]), (0, 0, .2), .55); tails = union(*[capsule((0, 0, .17), (s * .2, -.42, .18), .065) for s in (-1, 1)])
    oval = lambda s, t: (lambda p: smax(.06, lambda q: (np.hypot(q[:, 0] / (.68 * s), q[:, 1] / (.84 * s)) - 1) * .68 * s, lambda q: np.abs(q[:, 2]) - t)(p))
    return [Part(oval(.95, .13), m('#F2E2B4')), Part(carve(.02, oval(1.02, .17), oval(.88, .6)), m('#D99A2B', .22, metal=.6)), Part(smooth(.03, rib, tails), m('#E0A030', .22, metal=.55)), Part(at(sphere(.115), 0, 0, .25), m('#19B59F', .1, spec=1))]
def emblem_echoline():
    r = lambda x, y, z: at(rot(torus(.46, .125), 90, 0, 0), x, y, z); return [Part(r(-.24, .1, .1), m('#5E8CC0', .3)), Part(r(.28, -.12, -.12), m('#B9C9DC', .5))]
def emblem_brightway():
    rays = union(*[rot(at(rbox((.075, .13, .09), .06), 0, .64, 0), 0, 0, a) for a in (-72, -36, 0, 36, 72)])
    return [Part(at(smax(.05, plate(.4, .14, .07), lambda p: -p[:, 1]), 0, -.12, 0), m('#FFC21A', .35)), Part(at(rays, 0, -.12, 0), m('#FF9A1F', .35)), Part(union(at(rbox((.62, .09, .2), .06), 0, -.26, 0), at(rbox((.84, .11, .3), .06), 0, -.46, .06)), m('#FFF1D0', .5))]
def emblem_metro():
    return [Part(rbox((.76, .76, .15), .13), m('#2467D6', .4)), Part(carve(.02, rbox((.77, .77, .165), .14), rbox((.65, .65, .5), .1)), m('#5AA9FF', .35)), Part(union(*[at(rbox((.115, h, .12), .06), x, h - .47, .16) for x, h in ((-.34, .2), (0, .34), (.34, .48))]), m('#F3F8FF', .35))]
def emblem_pocketmart():
    st = []; Q = [(-.5, .3), (-.5, -.22), (0, -.58), (.5, -.22), (.5, .3)]
    for a, b in zip(Q, Q[1:]):
        a, b = np.array(a), np.array(b); n = int(round(np.linalg.norm(b - a) / .19)); st += [capsule((*(a + (b - a) * (i + .2) / n), .14), (*(a + (b - a) * (i + .72) / n), .14), .032) for i in range(n)]
    return [Part(prism([(-.66, .6), (.66, .6), (.66, -.28), (0, -.78), (-.66, -.28)], .13, .08), m('#84C71F', .5)), Part(at(rbox((.74, .15, .19), .08), 0, .56, 0), m('#B7EC4E', .45)), Part(bound(union(*st), (0, -.1, .14), .8), m('#FFFBE0', .5)), Part(at(plate(.1, .06, .03), 0, .54, .2), m('#FFB02E', .35))]
def emblem_cellar():
    arch = lambda w, h, t, e: prism([(w, -h)] + [(w * np.cos(q), w * np.sin(q)) for q in np.linspace(0, np.pi, 17)] + [(-w, -h)], t, e); a = at(arch(.72, .78, .16, .07), 0, .06, 0)
    body = smax(.04, at(ellipsoid(.4, .5, .4), 0, -.3, .16), lambda p: np.abs(p[:, 1] + .3) - .4); hoop = lambda y: smax(.02, grow(body, .025), lambda p: np.abs(p[:, 1] + .3 - y) - .045)
    return [Part(a, m('#5A1030', .45)), Part(carve(.02, grow(a, .02), at(arch(.5, 1.4, .5, .03), 0, .02, .5), at(rbox((2, .3, 2), .01), 0, -1.05, 0)), m('#A8234E', .4)), Part(body, m('#C98547', .5)), Part(union(hoop(.2), hoop(-.2)), m('#F0B63C', .28, metal=.5)), Part(at(plate(.06, .05, .02), 0, -.3, .56), m('#5A2A1C'))]
def emblem_clearline():
    R = lambda f: at(rot(f, 0, 0, -38), .02, .04, 0); gr = union(*[capsule((x * .45, -.1, .16), (x, -.68, .16), .022) for x in (-.27, -.09, .09, .27)])
    return [Part(R(at(prism([(-.17, .1), (.17, .1), (.44, -.62), (-.44, -.62)], .15, .06), 0, -.12, 0)), m('#2FB765', .5)), Part(R(gr), m('#1B8A4C', .5)), Part(R(at(rbox((.22, .07, .18), .05), 0, .06, 0)), m('#FFE9A8', .5)), Part(R(capsule((0, .1, 0), (0, .92, 0), .075)), m('#9BEB6A', .45))]
def emblem_lastcall():
    prof = smax(.05, smooth(.12, at(ellipsoid(.4, .5, .4), 0, .12, 0), at(cone(.62, .42, .26, .05), 0, -.32, 0)), lambda p: -.52 - p[:, 1])
    return [Part(prof, m('#2C3F96', .28)), Part(at(cyl(.655, .06, .05), 0, -.5, 0), m('#4F6BD8', .3)), Part(union(smax(.02, grow(prof, .02), lambda p: np.abs(p[:, 1] + .12) - .04), at(rot(torus(.12, .055), 90, 0, 0), 0, .7, 0), at(sphere(.15), 0, -.62, .05)), m('#FFC23E', .3, metal=.4))]
def emblem_northgate():
    bars = union(*[capsule((x, -.72, 0), (x, .1 + .22 * (1 - (x / .5) ** 2), 0), .05) for x in (-.3, -.1, .1, .3)]); rail = union(capsule((-.5, -.5, 0), (.5, -.5, 0), .045), at(arc(.62, .065, 52), 0, -.32, 0))
    return [Part(union(*[at(rbox((.13, .52, .15), .06), s * .55, -.3, 0) for s in (-1, 1)]), m('#4A5478', .4)), Part(union(*[at(sphere(.13), s * .55, .3, 0) for s in (-1, 1)]), m('#7D8AB8', .35)), Part(union(bars, rail), m('#5E6A96', .3)), Part(at(star(.33, .09), 0, .58, .06), m('#FFC21A', .3, glow=.15))]


PIPS = ['pip_' + n for n in ('wave', 'point', 'think', 'happy', 'cheer', 'worried', 'sad', 'wow', 'work', 'sleep')]
PEOPLE = ['engineer_1', 'engineer_2'] + [f'lead_{i:02d}' for i in range(1, 13)] + [f'rev_{n}{k}' for n in ('benchmark', 'pocket', 'field') for k in ('', '_happy', '_cross')] + \
         ['deal_' + n for n in ('brightway', 'metro', 'pocketmart', 'cellar', 'clearline', 'lastcall', 'northgate')] + [f'boss_{n}{k}' for n in ('kobbel', 'vantine', 'echoline') for k in ('', '_angry')]
EMBLEMS = ['emblem_' + n for n in ('kobbel', 'vantine', 'echoline', 'brightway', 'metro', 'pocketmart', 'cellar', 'clearline', 'lastcall', 'northgate')]
NAMES = PIPS + ['hand_tap', 'hand_drag', 'founder', 'seat_empty'] + PEOPLE + EMBLEMS

def scene(name):
    if name in PIPS: return pip(name[4:]), PIP
    if name.startswith('hand_'): return glove(name[5:]), aim(14, 8, 1.14, .3, .12)
    if name in PEOPLE: return bust(**person(name)), CAM
    if name in EMBLEMS: return globals()[name](), EMB
    return globals()[name]()

def fade_shadow(im, mg=.06):
    a = np.asarray(im).astype(np.float32); h, w = a.shape[:2]; y, x = np.mgrid[0:h, 0:w]; d = np.minimum(np.minimum(x, w - 1 - x) / (w * mg), np.minimum(y, h - 1 - y) / (h * mg)).clip(0, 1); d = d * d * (3 - 2 * d)
    a[..., 3] = np.where(a[..., :3].max(-1) < 8, a[..., 3] * d, a[..., 3]); return Image.fromarray(a.astype(np.uint8), 'RGBA')

def go(job):
    name, out, draft = job; P, k = scene(name); im = render(P, size=200 if draft else 256 if name.startswith('hand_') else 320, ss=1 if draft else 2, **k)
    if 'ground' in k: im = fade_shadow(im)
    im.save(Path(out) / f'{name}.png', optimize=True); return name

if __name__ == '__main__':
    a = sys.argv[1:]
    def opt(f, d):
        if f not in a: return d
        i = a.index(f); a.pop(i); return a.pop(i)
    draft = opt('--draft', None); jobs = int(opt('--jobs', 4)); out = Path(draft) if draft else OUT; out.mkdir(parents=True, exist_ok=True)
    names = [n for n in NAMES if not a or any(n == q or (q.endswith('*') and n.startswith(q[:-1])) for q in a)]
    with ProcessPoolExecutor(min(jobs, 4)) as ex:
        for n in ex.map(go, [(n, str(out), bool(draft)) for n in names]): print(n, flush=True)
