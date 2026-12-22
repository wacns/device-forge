"""Package (a) of docs/VISUAL.md: the phone, its parts and the board pictures.

    python art_parts.py                    all files, final quality
    python art_parts.py soc_t1 audio       some files
    python art_parts.py --draft --out DIR  small and fast, somewhere else
"""
import os
os.environ['OMP_NUM_THREADS'] = '1'; os.environ['OPENBLAS_NUM_THREADS'] = '1'
import argparse, random, sys, time
from concurrent.futures import ProcessPoolExecutor
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from common_edge import picture, fit
from common_phone import *
from sdf import shade, tone
from PIL import Image

OUT = os.path.join(HERE, '..', '..', 'Client.Unity', 'Assets', 'DeviceForge', 'Art', 'Resources', 'DFArt', 'parts')
OBJ = dict(yaw=32, pitch=30, ground='auto'); FLAT = dict(yaw=30, pitch=42, ground='auto'); TOP = dict(yaw=0, pitch=89.5)
AMBER, GRAPH, TEAL, CORAL, BLUE, VIOLET, CREAM = '#FFB02E', '#2B303B', '#2FD3C0', '#FF6A4D', '#3E8BFF', '#A47CFF', '#EBD6AC'
def gold(**k): return mat('#F2BE55', rough=.25, metal=.7, **k)
def silver(): return mat('#B9C3D3', rough=.25, metal=.55)
ALL = {}
def art(f): ALL[f.__name__] = f; return f
def many(prefix, n):
    def d(f):
        for i in range(1, n + 1): ALL['%s_t%d' % (prefix, i)] = lambda i=i: f(i)
        return f
    return d


# ---- helpers
def strip(pts, th, hz, e=.02):
    """A band that follows a polyline in XY: half thickness th, half width hz along Z."""
    P = [V(*q) for q in pts]
    def f(p):
        q = p[:, :2]; d = np.full(len(q), 9., F)
        for a, b in zip(P, P[1:]):
            ba = b - a; h = np.clip(((q - a) @ ba) / float(ba @ ba), 0, 1); d = np.minimum(d, np.sqrt(((q - a - h[:, None] * ba) ** 2).sum(-1)))
        w = np.stack([d - th + e, np.abs(p[:, 2]) - hz + e], -1); return np.minimum(w.max(-1), 0) + np.sqrt((np.maximum(w, 0) ** 2).sum(-1)) - e
    return f
def pins(n, sp, far=.82, hw=.055, y=0):
    """n pins on each of the four sides of a flat chip."""
    b = rbox((hw, .05, .15), .02)
    def f(p):
        x, z = np.abs(p[:, 0]), np.abs(p[:, 2]); s = x > z; u = np.where(s, p[:, 2], p[:, 0]); v = np.where(s, x, z); a = (n - 1) / 2
        u = u - (np.clip(np.round(u / sp + a), 0, n - 1) - a) * F(sp); return b(np.stack([u, p[:, 1] - F(y), v - F(far)], -1).astype(F))
    return f
def helix(R, r, pitch, turns):
    """Coil around Y from y=0 upwards."""
    def f(p):
        a = np.arctan2(p[:, 2], p[:, 0]) / (2 * np.pi); k = np.clip(np.round(p[:, 1] / pitch - a), 0, turns - 1)
        return np.hypot(np.hypot(p[:, 0], p[:, 2]) - R, p[:, 1] - (a + k) * pitch) * .8 - r
    return f
def face_cam(f, yaw=30, pitch=42): return rot(f, -pitch, yaw, 0)
def waves(n, x, y, z, r0=.24, dr=.17, th=.045, spread=44, yaw=30, pitch=42, col=TEAL, glow=.35):
    return Part(at(face_cam(union(*[arc(r0 + i * dr, th, spread) for i in range(n)]), yaw, pitch), x, y, z), mat(col, rough=.3, glow=glow))
def flame(s=1., lean=.0):
    """Teardrop flame standing on the origin, about 1.1 s tall."""
    return smooth(.12 * s, at(ellipsoid(.27 * s, .3 * s, .22 * s), 0, .3 * s, 0), capsule((0, .45 * s, 0), (lean * s * .5, .8 * s, 0), .17 * s, .09 * s), capsule((lean * s * .5, .8 * s, 0), (lean * s * 1.2, 1.1 * s, 0), .09 * s, .025 * s))
def fire(s=1., lean=.0, x=0, y=0, z=0, yaw=0):
    g = lambda f: at(rot(f, -6, yaw, 0), x, y, z)
    return [Part(g(flame(s, lean)), mat('#FF5A1F', rough=.4, glow=.45)), Part(g(at(flame(s * .62, lean), 0, .02 * s, .19 * s)), mat('#FFC933', rough=.4, glow=.7))]
def sparkle(x, y, z, s=.2, yaw=32, pitch=30): return at(face_cam(prism(star(4, s, s * .3), s * .22, .01), yaw, pitch), x, y, z)
def battery_pack(w, h, t, col, bolts=1, bcol='#FFFFFF', bs=1., cap=GRAPH):
    """Flat battery block in XY, front +Z."""
    return [Part(rrect(w, h, t, .1, .05), mat(col, rough=.35)), Part(at(rrect(w + .012, h * .13, t + .012, .06, .04), 0, h * .83, 0), mat(cap, rough=.35)),
            Part(union(*[at(bolt(bs, .035), (i - (bolts - 1) / 2) * w * .85, -h * .12, t + .01) for i in range(bolts)]), mat(bcol, rough=.35, glow=.25)),
            Part(union(*[at(rrect(w * .14, .07, t * .55, .03, .02), s * w * .5, h + .04, 0) for s in (-1, 1)]), gold())]
def coin(r=.3, h=.055): return union(cut(cyl(r, h, .02), at(cyl(r * .8, .03, .01), 0, h, 0)), ellipsoid(r * .36, h * 1.1, r * .36))
def parcel(s):
    return [Part(rbox((s, s, s), s * .16), mat('#D99A5B', rough=.6)), Part(union(rbox((s * .24, s * 1.03, s * 1.03), s * .12), rbox((s * 1.03, s * 1.03, s * .24), s * .12)), mat('#FF6B9A', rough=.45))]
def screwdriver(L=1.3, col='#FF5A4E'):
    """Lies along X, blade at -X."""
    q = lambda f: rot(f, 0, 0, 90); h = L * .25
    return [Part(union(at(q(cyl(.13, h, .07)), L / 2 - h, 0, 0), at(q(cyl(.155, h * .22, .05)), L / 2 - h * .35, 0, 0)), mat(col, rough=.35)), Part(at(q(cyl(.085, .06, .03)), L / 2 - 2 * h - .03, 0, 0), mat(AMBER, rough=.35)),
            Part(union(capsule((L / 2 - 2 * h, 0, 0), (-L / 2 + .12, 0, 0), .045), at(rbox((.1, .02, .075), .015), -L / 2 + .06, 0, 0)), silver())]
def stand(P, lean=-14, ry=10, **k): return place(P, rx=lean, ry=ry), dict(OBJ, **k)


# ---- chips
FEATHER = [(-.27, -.3), (-.2, -.1), (-.17, .02), (-.1, .14), (0, .24), (.13, .31), (.3, .34), (.29, .18), (.22, .05), (.15, .07), (.18, -.02), (.08, -.12), (.03, -.08), (.03, -.17), (-.09, -.2), (-.17, -.17), (-.21, -.33)]
def chip(board, lid, n, lidh=.34, dull=False, body=GRAPH, hw=.055, sp=.3):
    P = [Part(rbox((.78, .1, .78), .05), mat(board, rough=.5)), Part(at(rbox((.55, .12, .55), .05), 0, .16, 0), mat(body, rough=.3)),
         Part(pins(n, sp, hw=hw), mat('#B99A62' if dull else '#F2C46B', rough=.4 if dull else .25, metal=.7))]
    if lid: P.append(Part(at(rbox((lidh, .045, lidh), .03), 0, .3, 0), mat(lid, rough=.45 if dull else .22, metal=.55)))
    return P
@many('soc', 6)
def soc(t):
    if t == 1: return chip('#2F8F63', '#B08A45', 3, .27, True, hw=.11, sp=.46), dict(FLAT)
    if t == 2: return chip('#2F8F63', '#FFB52E', 4, .38, hw=.085, sp=.37), dict(FLAT)
    if t == 3:
        P = chip('#149E93', None, 5, sp=.29, hw=.07); g = lambda h: scale(rot(lie(prism(FEATHER, h, .008)), 0, 28, 0), 1.15)
        return P + [Part(cut(at(rbox((.46, .06, .46), .03), 0, .31, 0), at(g(.06), 0, .37, 0)), silver()), Part(at(g(.02), 0, .325, 0), mat('#0E7F86', rough=.3))], dict(FLAT)
    if t == 4:
        P = place(chip('#149E93', '#B9C3D3', 5, .4, sp=.29, hw=.07), x=-.32); m = [at(rbox((.2, .13, .32), .04), .82, .15, s * .4) for s in (-1, 1)]
        top = [at(rbox((.13, .02, .24), .015), .82, .285, s * .4) for s in (-1, 1)]; legs = [at(rbox((.055, .05, .055), .02), 1.15, 0, s * .4 + d) for s in (-1, 1) for d in (-.2, 0, .2)]
        return P + [Part(at(rbox((.5, .1, .78), .05), .62, 0, 0), mat('#149E93', rough=.5)), Part(union(*m), mat(GRAPH, rough=.3)), Part(union(*top), mat(TEAL, rough=.3, glow=.3)), Part(union(*legs), gold())], dict(FLAT)
    if t == 5:
        P = chip('#7B45E0', None, 6, sp=.235, hw=.06)
        return P + [Part(at(rbox((.47, .06, .47), .04), 0, .31, 0), mat('#E8804A', rough=.2, metal=.6)), Part(at(rot(arc(.52, .055, 38), -90, 45, 0), .23, .36, .23), mat('#FFF0C0', rough=.3, glow=.8))], dict(FLAT)
    P = chip('#7B45E0', None, 7, sp=.205, hw=.055, body='#1E1B38')
    fr = cut(at(rbox((.6, .1, .6), .05), 0, .3, 0), at(rbox((.4, .3, .4), .05), 0, .4, 0)); core = at(smooth(.05, rbox((.33, .1, .33), .08), ellipsoid(.26, .16, .26)), 0, .34, 0)
    dots = union(*[at(sphere(.05), sx * .5, .41, sz * .5) for sx in (-1, 1) for sz in (-1, 1)])
    return P + [Part(fr, mat('#2A2550', rough=.25)), Part(core, mat('#FFA51E', rough=.25, glow=.7)), Part(at(ellipsoid(.13, .05, .13), 0, .47, 0), mat('#FFF1B8', glow=.9)), Part(dots, mat('#FFC23E', glow=.8))], dict(FLAT)


# ---- radios
@many('radio', 5)
def radio(t):
    ax, az = -.42, -.3; base = Part(at(rbox((.8, .05, .6), .04), 0, -.22, 0), mat('#2F8F63', rough=.5)); legs = Part(union(*[at(rbox((.075, .05, .09), .02), (i - 1) * .48, -.22, .62) for i in range(3)]), gold())
    if t <= 2:
        P = [base, legs, Part(rbox((.68, .19, .5), .08), mat('#FF5F42', rough=.38)), Part(at(rbox((.24, .03, .2), .025), .28, .19, .08), mat('#C93A28', rough=.4))]
        H = .3 if t == 1 else .62; r = .125 if t == 1 else .09
        P += [Part(capsule((ax, .15, az), (ax, .2 + H, az), r), mat('#3A4056', rough=.45)), Part(at(cyl(r + .05, .06, .03), ax, .2, az), mat('#C93A28', rough=.4))]
        if t == 2: P.append(Part(at(sphere(.125), ax, .22 + H, az), mat('#3A4056', rough=.45)))
        P.append(waves(t, ax, .22 + H, az, r0=.33 if t == 1 else .32, dr=.2, th=.06)); return P, dict(FLAT)
    if t == 3:
        P = [base, legs, Part(rbox((.68, .19, .5), .06), silver()), Part(at(cut(rbox((.55, .02, .38), .015), rbox((.49, .1, .32), .01)), 0, .19, 0), mat('#A9B4C6', rough=.3, metal=.5)),
             Part(at(helix(.11, .038, .115, 6), ax, .2, az), mat('#FF8A5A', rough=.25, metal=.5)), Part(at(sphere(.085), ax, .95, az), mat(CORAL, rough=.35)), waves(2, ax, .95, az, r0=.3, dr=.19, th=.055)]
        return P + place(parcel(.15), x=.32, y=.36, z=.1, ry=18), dict(FLAT)
    if t == 4:
        P = [base, legs, Part(rbox((.68, .17, .5), .06), silver())]; m = [(-.17, 0), (-.17, .56), (0, .56), (0, .16), (.17, .16), (.17, .72)]
        P += [Part(at(face_cam(strip(m, .05, .045), 30, 12), -.32, .2, -.28), mat('#FFA62B', rough=.28, metal=.45)), waves(3, -.22, .98, -.25, r0=.24, dr=.17, th=.05)]
        for i in range(3): P += place(parcel(.125), x=-.4 + i * .4, y=.3, z=.27)
        return P, dict(FLAT)
    s = [(.07 * np.sin(i / 6 * np.pi), i / 12 * 1.05) for i in range(13)]; rb = lambda f: at(rot(f, 0, -52, 0), -.3, .06, -.22)
    return [Part(rbox((.76, .1, .55), .07), mat('#D9E0EE', rough=.28)), Part(at(rbox((.5, .02, .07), .015), .12, .1, .28), mat(TEAL, glow=.6)), Part(at(rbox((.78, .03, .57), .02), 0, -.1, 0), mat(CORAL, rough=.35)),
            Part(rb(strip(s, .035, .15)), mat('#FF7A4F', rough=.3)), Part(rb(strip(s, .045, .05)), mat('#FFC23E', rough=.25, metal=.5)), waves(3, -.3, 1.1, -.22, r0=.3, dr=.21, th=.07, spread=56, glow=.6, col='#22E0CC')], dict(FLAT)


# ---- screens
@many('display', 5)
def display(t):
    t -= 1; pic = ['smile', 'steps', 'stripes', 'sun', 'fish'][t]; col = ['#4B6B6E', '#2E8F8A', '#20B5A8', '#19C2B4', '#123F55'][t]
    w, h = [(.52, .4), (.56, .44), (.66, .52), (.74, .6), (.8, .66)][t]; m = [.2, .17, .11, .075, .04][t]; d = [.24, .17, .11, .08, .06][t]
    P = [Part(rrect(w + m, h + m, d, .16, .05), mat(col, rough=.4)), Part(at(rrect(w + .035, h + .035, .03, .08, .02), 0, 0, d), mat('#15202B', rough=.3)), glass(pic, w, h, d + .045, corner=.06, glow=[.25, .35, .5, .6, .7][t], t=.03)]
    pw = (w + m) * .62; y = -h - m - .06
    P += [Part(at(rrect(pw, .16, .05, .04, .03), 0, y, 0), mat('#2F8F63', rough=.5)), Part(at(rep(rrect(.05, .075, .03, .02, .015), 6, 1, pw * 2 / 6.6, 1), 0, y - .03, .045), gold())]
    if t == 4: P.append(Part(at(rrect(w + m + .035, h + m + .035, .03, .18, .025), 0, 0, -.01), mat('#5CF2FF', rough=.3, glow=.85)))
    return stand(P, -14, 14, pitch=24)


# ---- batteries
@art
def cells_t1():
    g = lambda f: union(*[at(f, x, 0, 0) for x in (-.46, 0, .46)])
    return [Part(g(cyl(.24, .62, .06)), mat('#6CC52F', rough=.35)), Part(g(union(at(cyl(.245, .1, .04), 0, .55, 0), at(cyl(.245, .06, .04), 0, -.6, 0))), mat(GRAPH, rough=.35)), Part(g(at(cyl(.1, .07, .03), 0, .68, 0)), silver()),
            Part(at(rot(rrect(.72, .26, .2, .26, .03), 90, 0, 0), 0, -.05, 0), mat('#F3E6C4', rough=.6))], dict(OBJ, pitch=24)
@art
def cells_t2(): return stand(battery_pack(.5, .66, .19, '#4C9BFF', 1, bs=1.25), -10)
@art
def cells_t3():
    P = battery_pack(.6, .66, .17, '#1F5FE0', 2, bs=1.2); br = mat('#E9A83A', rough=.22, metal=.7)
    P[3] = Part(union(*[at(rrect(.09, .1, .11, .03, .02), (i - 1) * .34, .72, 0) for i in range(3)], at(rrect(.612, .035, .182, .03, .02), 0, .42, 0)), br)
    return stand(P, -10)
@art
def cells_t4():
    def bend(f):
        def g(p): q = p.copy(); q[:, 2] -= F(.22) * p[:, 1] ** 2 - F(.05); return f(q) * .85
        return g
    P = [Part(bend(rrect(.6, .72, .055, .1, .035)), mat('#A9C6EE', rough=.24, metal=.45)), Part(bend(rrect(.68, .72, .022, .06, .015)), mat('#7FA4DC', rough=.3, metal=.4)), Part(bend(at(rrect(.6, .09, .065, .05, .03), 0, .66, 0)), mat('#1F3E8C', rough=.35)),
         Part(bend(at(bolt(1.4, .03), 0, -.08, .06)), mat('#19DCF5', rough=.3, glow=.6)), Part(bend(union(*[at(rrect(.06, .13, .022, .03, .015), s * .24, .82, 0) for s in (-1, 1)])), gold())]
    return stand(P, -14, 14)
def tile_shape(k=1.): return union(rrect(.86 * k, .78 * k, .2, .2, .09), at(rrect(.3 * k, .16 * k, .14, .08, .05), 0, .84 * k, 0))
@art
def cell_tile():
    P = [Part(tile_shape(), mat('#CDD2DC', rough=.35)), Part(at(rrect(.88, .13, .215, .1, .06), 0, .52, 0), mat('#8E94A3', rough=.4)), Part(at(bolt(1.35, .05, .02), 0, -.2, .2), mat('#6D7383', rough=.4))]
    return place(P, rx=-90), dict(TOP, pad=.05)
@art
def board_waste():
    pt = lambda p, N, c: np.where(((p[:, 0] + p[:, 1]) / F(.52) % 1 < .5)[:, None], srgb('#FF8A2B'), srgb('#4A2A22'))
    P = [Part(rrect(.7, .64, .164, .17, .07), mat('#FF8A2B', rough=.5, paint=pt)), Part(at(rrect(.25, .13, .12, .07, .04), 0, .69, 0), mat('#8C8794', rough=.5)), Part(at(union(*[capsule((-.2, s * .2, 0), (.2, -s * .2, 0), .075) for s in (-1, 1)]), 0, -.02, .2), mat('#FFF3DC', rough=.45))]
    return place(P, rx=-90), dict(TOP, pad=.1)


# ---- small parts
@art
def audio():
    def holes(p, N, c):
        s = F(.15); z = p[:, 2] / (s * F(.866)); r = np.round(z); x = p[:, 0] / s + (r % 2) * F(.5); d = np.hypot((x - np.round(x)) * s, (z - r) * s * F(.866))
        return np.where(((d < .046) & (np.hypot(p[:, 0], p[:, 2]) < .5))[:, None], srgb('#1B1430'), c)
    return [Part(cyl(.82, .2, .1), mat('#8A55F0', rough=.35)), Part(at(torus(.68, .09), 0, .2, 0), mat('#C2A4FF', rough=.3)), Part(at(ellipsoid(.62, .16, .62), 0, .2, 0), mat('#C9CFDD', rough=.35, metal=.4, paint=holes)),
            Part(union(*[at(rbox((.08, .05, .14), .02), s * .22, -.12, .86) for s in (-1, 1)]), gold())], dict(FLAT)
@art
def vibration():
    q = lambda f: rot(f, 0, 0, 90); half = cut(cyl(.46, .13, .04), at(rbox((1, 1, 1), .02), 0, 0, -1.06)); z = [(-.05, -.32), (.07, -.16), (-.05, 0), (.07, .16), (-.05, .32)]
    P = [Part(at(q(cyl(.3, .42, .05)), -.18, .05, 0), silver()), Part(union(at(q(cyl(.315, .1, .03)), -.34, .05, 0), at(rbox((.42, .07, .34), .04), -.2, -.3, 0)), mat('#8CCB3C', rough=.4)),
         Part(at(q(cyl(.07, .1, .02)), .3, .05, 0), mat('#7C8494', rough=.3, metal=.5)), Part(at(rot(q(half), -60, 0, 0), .47, .05, 0), mat('#F0703A', rough=.28, metal=.45)),
         Part(union(*[at(face_cam(strip([(a * 1.1, b * k) for a, b in z], .055, .05)), x, .12, 0) for x, k in ((-.98, 1), (1.02, 1))]), mat(AMBER, rough=.35, glow=.35))]
    return P, dict(FLAT)
@art
def ir():
    P = [Part(rrect(.6, .44, .28, .14, .07), mat('#4A3A66', rough=.4)), Part(at(ellipsoid(.46, .31, .2), 0, 0, .24), mat('#B0121F', rough=.08, spec=1, glow=.12)), Part(at(ellipsoid(.13, .06, .05), -.16, .13, .4), mat('#FF9A90', glow=.6)),
         Part(union(*[at(rbox((.06, .12, .05), .02), s * .25, -.48, 0) for s in (-1, 1)]), gold())]
    P += [Part(at(sphere(r), 0, 0, z), mat(c, rough=.3, glow=.75)) for r, z, c in ((.14, .72, '#FF4A4A'), (.115, 1.08, '#FF7A6A'), (.09, 1.38, '#FFB0A0'))]
    return place(P, ry=72), dict(OBJ, pitch=22)
@art
def input_full():
    P = [Part(rrect(.64, .96, .1, .2, .06), mat('#2D5B7A', rough=.45)), Part(at(rep(rrect(.155, .115, .075, .06, .04), 3, 4, .4, .3), 0, -.3, .12), mat(CREAM, rough=.42)),
         Part(at(rot(torus(.17, .05), 90, 0, 0), 0, .58, .12), mat(CREAM, rough=.4)), Part(at(ellipsoid(.125, .125, .09), 0, .58, .12), mat(AMBER, rough=.3)), Part(union(*[at(rrect(.12, .06, .06, .05, .03), s * .42, .58, .12) for s in (-1, 1)]), mat('#6FE0A0', rough=.4))]
    return stand(P, -32, 12)
@art
def input_compact():
    P = [Part(rrect(.88, .56, .1, .2, .06), mat('#2D5B7A', rough=.45)), Part(at(rep(rrect(.23, .115, .075, .1, .04), 3, 3, .54, .31), 0, 0, .12), mat(CREAM, rough=.42))]
    return stand(P, -32, 12)
@art
def input_slider():
    w, h = .5, .74; P = [Part(at(rrect(w, h, .08, .16, .05), 0, -.3, -.1), mat('#5B3FC4', rough=.4)), Part(at(rep(rrect(.115, .06, .045, .04, .02), 3, 4, .3, .165), 0, -.68, -.01), mat(CREAM, rough=.42))]
    P += place(phone(w=w, h=h * .92, t=.09, body='#A47CFF', accent='#2A1F5C', screen='home', keys='none', antenna=False, corner=.16, scr=(.78, .56)), y=.42, z=.09)
    return stand(P, -14, 12)


# ---- shell colour pair: same camera and outline
SHELL = dict(yaw=24, pitch=14, pad=.05)
def shell_body(c1, c2, **k):
    w, h, t = .5, .92, .17; body = union(rrect(w, h, t, .18, .08), at(cyl(.085, .18, .05), w * .55, h + .08, 0)); scr = at(rrect(.37, .28, .1, .08, .02), 0, .42, t)
    pad = at(rep(rrect(.12, .075, .09, .05, .02), 3, 4, .285, .205), 0, -.52, t); nav = at(rot(cyl(.095, .09, .02), 90, 0, 0), 0, -.02, t)
    return [Part(cut(body, scr, pad, nav), mat(c1, rough=.3, **k)), Part(union(at(rrect(.38, .29, .02, .08, .01), 0, .42, t - .09), at(rrect(.42, .5, .02, .05, .01), 0, -.42, t - .08)), mat(c2, rough=.5, **k))]
@art
def shell_tint(): return shell_body('#C6CBD6', '#3C3E4A'), dict(SHELL)
@art
def shell_shine():
    def post(parts, kw, w, h, ss):
        kw = fit(parts, w, h, **kw); kw.pop('pad', None); a = shade(shell_body('#000000', '#000000', spec=1.), w * ss, h * ss, **kw); c = (tone(a) * a[..., 3:4]).reshape(h, ss, w, ss, 3).mean((1, 3))
        m = np.clip(c.max(-1) * 2.2 - .12, 0, 1); col = np.clip(c / np.maximum(c.max(-1, keepdims=True), 1e-3), 0, 1) * .35 + .65
        return Image.fromarray((np.dstack([col, m * .65]) * 255 + .5).astype(np.uint8), 'RGBA')
    return shell_body('#C6CBD6', '#3C3E4A'), dict(SHELL, post=post)


# ---- whole phones
@art
def preset_brick(): return stand(phone(w=.5, h=.86, t=.27, body='#4A5470', accent='#222838', bumper='#FF8427', keys='compact', screen='mint', nav='#FF8427'))
@art
def preset_everyday(): return stand(phone(w=.5, h=.9, t=.19, body=BLUE, accent='#183A7E', corner=.34, e=.11, screen='home', scr=(.68, .27)))
@art
def preset_slim(): return stand(phone(w=.44, h=.98, t=.06, body='#B7C1D2', accent='#39415A', corner=.13, e=.04, metal=.35, rough=.25, screen='home', antenna=False, nav=TEAL), -6, -22, pitch=20)
WHITE = dict(body='#CCD3E4', accent='#4A5474', key='#8F9AB8', nav=TEAL, screen='mint', antenna=False)
def arrows(f, a, b, d):
    """Two fat teal arrows: f = shape, a and b = turns (x, y, z), d = the move of the first (the second goes the other way)."""
    return Part(union(at(rot(f, *a), *d), at(rot(f, *b), *[-v for v in d])), mat('#1FCFBC', rough=.3, glow=.35))
@art
def size_width(): return stand(phone(**WHITE, w=.46, h=.8) + [arrows(arrow(.46, .1, .23, .08), (0, 0, 0), (0, 180, 0), (.54, 0, 0))], -12, 20, pitch=20)
@art
def size_height(): return stand(phone(**WHITE, w=.42, h=.62) + [arrows(arrow(.4, .1, .23, .08), (0, 0, 90), (0, 0, -90), (0, .7, 0))], -8, 14, pitch=16, ground=None)
@art
def size_thick(): return stand(phone(**WHITE, w=.42, h=.8, t=.2) + [arrows(arrow(.44, .1, .22, .08), (0, -90, 0), (0, 90, 0), (0, 0, .31))], 0, -56, yaw=20, pitch=14)
@art
def size_screen():
    pic = lambda u, v: srgb('#2A4C8C') * (.75 + .35 * (v[:, None] + 1) / 2); a = arrow(.66, .09, .22, .06); d = np.degrees(np.arctan2(.5, .66))
    P = [Part(rrect(.86, .68, .09, .16, .05), mat('#CCD3E4', rough=.38)), glass(pic, .74, .56, .12, corner=.08, glow=.35, t=.03), arrows(a, (0, 0, d), (0, 0, d + 180), (0, 0, 0))]
    P[2] = place([P[2]], z=.17)[0]; return stand(P, -12, 16, pitch=20)
def tall_batt(w, h, t): return battery_pack(w, h, t, '#2F7FF5', 1, bs=w * 2.1)
@art
def choice_screen():
    return place(phone(w=.64, h=1., t=.12, body='#FF8A4C', accent='#3A1B26', keys='none', screen=lambda u, v: scr_sun(u * .85, v * 1.35), scr=(.86, .82), antenna=False, glow=.65), x=-.18, rx=-10, ry=14) + place(tall_batt(.2, .27, .11), x=.78, y=-.68, z=.38, rx=-8, ry=14), dict(OBJ, pitch=20)
@art
def choice_battery():
    P = place(phone(w=.42, h=.74, t=.24, body='#FF8A4C', accent='#3A1B26', screen='plain', scr=(.62, .2), antenna=False, glow=.3), y=-.2, z=.42) + place(tall_batt(.72, .92, .24), z=-.08)
    arm = lambda s: union(capsule((s * .74, .1, 0), (s * .78, -.02, .5), .13), capsule((s * .78, -.02, .5), (s * .36, -.12, .8), .13), at(sphere(.17), s * .33, -.12, .8))
    return stand(P + [Part(union(arm(1), arm(-1)), mat('#5AA5FF', rough=.4))], -6, 12, pitch=20)


# ---- the board, seen from above
TRACKS = [[(-1.9, .72), (-1.3, .72), (-1.05, .47), (-.3, .47), (-.05, .72), (.7, .72), (.95, .47), (1.9, .47)], [(-1.9, .55), (-1.38, .55), (-1.12, .29), (-.22, .29), (.03, .54), (.62, .54), (.87, .29), (1.9, .29)],
          [(-1.9, -.1), (-1.5, -.1), (-1.2, -.4), (-.5, -.4), (-.3, -.2), (.4, -.2), (.75, -.55), (1.5, -.55), (1.62, -.43), (1.9, -.43)], [(-1.4, -.92), (-1.4, -.75), (-1.23, -.58), (-.4, -.58), (-.2, -.38), (.32, -.38), (.68, -.74), (1.42, -.74), (1.6, -.92)],
          [(-1.6, .92), (-1.6, .1), (-1.35, -.15), (-.75, -.15), (-.6, 0), (-.6, .3)], [(1.25, .92), (1.25, .1), (1.05, -.1), (1.05, -.36)], [(.15, .92), (.15, .05), (.3, -.1)]]
VIAS = [(-.6, .3), (1.05, -.36), (.3, -.1), (-1.3, .72), (.95, .47), (-.5, -.4), (.75, -.55), (.4, -.2), (-1.05, .47)]
def tracks(p, N, c):
    """Quiet copper lines and vias on green."""
    x, y = p[:, 0], p[:, 1]; d = np.full(len(x), 9., F); q = np.stack([x, y], -1)
    for l in TRACKS:
        for a, b in zip(l, l[1:]):
            a, b = V(*a), V(*b); ba = b - a; h = np.clip(((q - a) @ ba) / float(ba @ ba), 0, 1); d = np.minimum(d, np.sqrt(((q - a - h[:, None] * ba) ** 2).sum(-1)))
    k = np.clip((.03 - d) / .012, 0, 1)[:, None]; o = c * (1 - k) + srgb('#4C9468') * k
    for vx, vy in VIAS:
        r = np.hypot(x - vx, y - vy); o = np.where((r < .062)[:, None], srgb('#A98A48'), o); o = np.where((r < .027)[:, None], srgb('#164A35'), o)
    return o
@art
def board_base():
    sc = [(sx * 1.86, sy * .86) for sx in (-1, 1) for sy in (-1, 1)]
    P = [Part(cut(rrect(1.975, .975, .1, .14, .045), *[at(rot(cyl(.05, .4, .01), 90, 0, 0), x, y, 0) for x, y in sc]), mat('#1A6347', rough=.55, paint=tracks)), Part(union(*[at(rot(torus(.066, .02), 90, 0, 0), x, y, .1) for x, y in sc]), mat('#E0B050', rough=.3, metal=.5))]
    return place(P, rx=-90), dict(TOP, w=512, h=256, autofit=False, zoom=1.0)
@art
def board_socket():
    return [Part(rbox((.86, .12, .86), .06), mat('#2B2A4A', rough=.45)), Part(at(cut(rbox((.84, .1, .84), .06), rbox((.64, .4, .64), .05)), 0, .16, 0), mat('#FFB52E', rough=.35, glow=.6)), Part(union(*[at(rbox(q, .02), 0, .14, 0) for q in ((.64, .035, .03), (.03, .035, .64))]), mat('#6E66A8', rough=.45)),
            Part(union(*[at(lie(rrect(.19, .19, .045, .06, .03)), sx * .33, .13, sz * .33) for sx in (-1, 1) for sz in (-1, 1)]), gold(glow=.15)), Part(pins(4, .4, far=.92, hw=.075, y=-.06), gold())], dict(FLAT)
@art
def board_hotspot():
    def heat(p, N, c):
        r = np.clip(np.hypot(p[:, 0], p[:, 2]), 0, 1)[:, None]; return np.where(r < .45, srgb('#FFD23E') * (1 - r / .45) + srgb('#FF7A1E') * (r / .45), srgb('#FF7A1E') * (1 - (r - .45) / .55) + srgb('#E0201C') * ((r - .45) / .55))
    blob = smooth(.2, ellipsoid(.8, .14, .62), *[at(ellipsoid(.3, .12, .26), .62 * np.cos(a), 0, .5 * np.sin(a)) for a in (.4, 1.5, 2.6, 3.7, 4.9, 5.7)])
    return [Part(blob, mat('#FF5A1F', rough=.5, glow=.55, paint=heat))] + fire(.98, .16, -.22, .06, -.05) + fire(.72, -.18, .36, .06, .16), dict(yaw=0, pitch=24)
@art
def board_antenna():
    P = [Part(capsule((-.72, 0, 0), (.1, 0, 0), .24, .21), mat('#3A4056', rough=.5)), Part(at(rot(cyl(.3, .1, .05), 0, 0, 90), .2, 0, 0), mat(CORAL, rough=.4)), Part(at(rrect(.3, .34, .14, .08, .05), .52, 0, 0), mat('#E9B34A', rough=.28, metal=.6)),
         Part(union(*[at(rot(cyl(.255, .025, .02), 0, 0, 90), x, 0, 0) for x in (-.6, -.4, -.2)]), mat('#5B6382', rough=.5))]
    return place(P, rx=-90), dict(TOP)
@art
def board_keys():
    # soft phone keys; the middle column is the row a narrow board shows: call, OK, end
    P = [Part(rrect(.96, 1.94, .1, .22, .06), mat('#2A3350', rough=.65))]
    dark, ends = mat('#2A3350', rough=.5), {(0, 1): '#7BD23F', (0, -1): '#FF5A4E'}
    for i in (-1, 0, 1):
        for j in (-1, 0, 1):
            x, y, ok = i * .59, j * 1.2, i == 0 and j == 0
            P.append(Part(at(rrect(.25, .3 if ok else .44, .1, .24, .07), x, y, .13), mat(AMBER if ok else ends.get((i, j), CREAM), rough=.4)))
            if ok: P.append(Part(at(ellipsoid(.12, .12, .03), x, y, .23), mat(CREAM, rough=.4)))
            elif (i, j) in ends: P.append(Part(at(rrect(.045, .13, .025, .04, .02), x, y, .235), mat('#FFFFFF', rough=.4)))
            else: P.append(Part(at(rep(ellipsoid(.034, .034, .02), 3, 1, .12, 1), x, y, .235), dark))
    return place(P, rx=-90), dict(TOP, w=256, h=512, autofit=False, zoom=1.0)


# ---- phone states
def tray(col, w=.52, h=.92, t=.17, floor='#1E2A4A'):
    return [Part(cut(rrect(w, h, t, .17, .06), at(rrect(w - .075, h - .075, t, .12, .03), 0, 0, .1)), mat(col, rough=.38)), Part(at(rrect(w - .06, h - .06, .02, .12, .01), 0, 0, -t + .115), mat(floor, rough=.6))]
def mini_chip(s=.17):
    legs = [at(rrect(a, b, .02, .01, .008), x * s * .62, y * s * .62, -.02) for i in (-1, 0, 1) for a, b, x, y in ((.025, s + .045, i, 0), (s + .045, .025, 0, i))]
    return [Part(rrect(s, s, .05, .04, .02), mat(GRAPH, rough=.3)), Part(at(rrect(s * .62, s * .62, .02, .02, .012), 0, 0, .055), mat('#FFB52E', rough=.25, metal=.55)), Part(union(*legs), gold())]
@art
def phone_unfinished():
    P = tray('#FF8A4C', w=.56) + [Part(at(rrect(.46, .42, .035, .06, .02), 0, .4, 0), mat('#2F8F63', rough=.5))] + place(mini_chip(.165), x=.235, y=.53, z=.07)
    P += [Part(at(cut(rrect(.23, .25, .07, .06, .025), rrect(.165, .185, .3, .03, .02)), -.215, .5, .07), mat('#FFC23E', rough=.35, glow=.75)), Part(at(rrect(.18, .2, .02, .03, .01), -.215, .5, .035), mat('#241D45', rough=.5)), Part(at(rep(rrect(.042, .046, .025, .02, .012), 2, 2, .135, .155), -.215, .5, .06), gold(glow=.2)),
          Part(at(rot(cyl(.1, .05, .02), 90, 0, 0), .26, .16, .06), mat(VIOLET, rough=.35)), Part(at(rrect(.16, .06, .04, .03, .02), -.2, .12, .05), silver())]
    P = place(P + place(battery_pack(.42, .34, .1, '#4C9BFF', 1, bs=.75), y=-.46, z=.04), rx=-90, ry=16, x=-.14)
    screws = union(*[at(union(cyl(.075, .04, .02), at(cyl(.04, .1, .02), 0, -.05, 0)), x, -.04, z) for x, z in ((.62, .98), (.4, 1.12))])
    return P + place(screwdriver(1.5), x=.84, y=-.03, z=.1, ry=100) + [Part(screws, silver())], dict(OBJ, pitch=46, ground=-.17)
@art
def phone_back():
    w, h, t = .52, .92, .19
    P = [Part(union(cut(rrect(w, h, t, .19, .08), at(rrect(.4, .56, .13, .08, .03), 0, -.2, t)), at(cyl(.085, .18, .05), -w * .55, h + .08, 0)), mat(BLUE, rough=.38)), Part(at(rrect(.41, .57, .02, .08, .01), 0, -.2, t - .12), mat('#17264E', rough=.6))]
    P += place(battery_pack(.34, .43, .08, '#6CC52F', 1, bs=.95), y=-.25, z=t - .05) + [Part(at(rot(torus(.1, .035), 90, 0, 0), 0, .62, t), mat('#17264E', rough=.4)), Part(at(ellipsoid(.08, .08, .04), 0, .62, t), mat(AMBER, rough=.3))]
    cov = [Part(rrect(.41, .57, .045, .1, .03), mat('#5FA2FF', rough=.38)), Part(at(rep(rrect(.2, .025, .02, .02, .01), 1, 3, 1, .1), 0, .32, .045), mat('#2C62C4', rough=.45))]
    return place(P, x=-.22, rx=-10, ry=12) + place(cov, x=.72, y=-.4, z=.34, rx=-20, ry=6, rz=-9), dict(OBJ, pitch=22)
@art
def phone_exploded():
    w, h = .5, .88; hole = at(rrect(.37, .26, .4, .06, .01), 0, .42, 0); kh = at(rep(rrect(.115, .07, .4, .04, .01), 3, 4, .285, .19), 0, -.48, 0)
    front = [Part(cut(rrect(w, h, .06, .17, .04), hole, kh), mat('#FF8A4C', rough=.38)), Part(at(rot(cyl(.09, .05, .03), 90, 0, 0), 0, 0, .05), mat(AMBER, rough=.3))]
    scr = [Part(at(rep(rrect(.1, .055, .06, .04, .025), 3, 4, .285, .19), 0, -.48, 0), mat(CREAM, rough=.42)), Part(at(rrect(.42, .38, .025, .06, .015), 0, -.48, -.05), mat('#8C93B5', rough=.6)), Part(at(rrect(.42, .31, .05, .06, .03), 0, .42, 0), mat('#1D8F88', rough=.4)), glass('home', .36, .25, .075, 0, .42, glow=.6)]
    brd = [Part(rrect(.45, .82, .035, .1, .02), mat('#2F8F63', rough=.5))] + place(mini_chip(.18), x=-.17, y=.5, z=.08) + [Part(at(rrect(.13, .2, .06, .03, .02), .24, .5, .08), silver()), Part(at(rot(cyl(.12, .05, .03), 90, 0, 0), -.2, .1, .08), mat(VIOLET, rough=.35))]
    back = tray('#FF8A4C', w, h, .13) + place(battery_pack(.34, .44, .09, '#4C9BFF', 1, bs=.95), y=-.28, z=.06) + [Part(at(cyl(.08, .16, .05), -w * .55, h + .08, 0), mat('#FF8A4C', rough=.38))]
    P = []
    for i, g in enumerate((back, brd, scr, front)): P += place(g, z=(i - 1.5) * .62)
    return place(P, ry=-24), dict(OBJ, pitch=22, probe=2.6, ground=None)
@art
def phone_kobbel(): return stand(phone(w=.58, h=.78, t=.3, body='#E8492A', accent='#4A1A16', keys='compact', screen='plain', key='#FFE3C2', nav='#FFC23E', corner=.13, e=.09, scr=(.74, .25)))
@art
def phone_vantine():
    P = phone(w=.38, h=.98, t=.1, body='#E9CF9C', accent='#C08A35', key='#D9A94E', nav='#C08A35', screen='mint', corner=.24, e=.06, antenna=False, scr=(.72, .27)); br = mat('#D79B3C', rough=.22, metal=.65)
    for q in P:
        if any(np.array_equal(q.m.color, srgb(c)) for c in ('#C08A35', '#D9A94E')): q.m = br
    ny = .98 * .92 - .98 * .54 - .38 * .3 - .2
    return stand(P + [Part(rrect(.395, .995, .035, .25, .03), br), Part(at(rot(cone(.105, .05, .06, .008), 90, 0, 0), 0, ny, .16), mat('#E0215A', rough=.08, spec=1, glow=.3))], pitch=22)
@art
def phone_echoline(): return stand(phone(w=.46, h=.88, t=.17, body='#8495AE', accent='#4E5B70', key='#C9D2DF', nav='#A9B6C8', screen='plain', corner=.08, e=.04, glow=.3))


# ---- price bands
@art
def band_value():
    P = place(phone(w=.36, h=.66, t=.15, body='#7FA6B8', accent='#3C5563', keys='compact', screen='plain', antenna=False, nav='#FFFFFF', glow=.35), y=.55, z=-.05, rx=-12, ry=14); C = []; r = random.Random(4); one = coin(.3)
    for i, n in enumerate((3, 2, 3, 1, 2, 3, 2)):
        a = i * 2 * np.pi / 7 + .3; C += [at(one, .6 * np.cos(a) + r.uniform(-.03, .03), -.52 + j * .115, .5 * np.sin(a) + r.uniform(-.03, .03)) for j in range(n)]
    C += [at(coin(.34), 0, -.52 + j * .115, -.02) for j in range(4)] + [at(rot(coin(.27), 62, 34, 0), .76, -.33, .54)]
    return P + [Part(union(*C), mat('#FFBE35', rough=.28, metal=.45))], dict(OBJ, pitch=28)
@art
def band_main():
    bag = cut(rrect(.66, .6, .34, .05, .04), at(rbox((.6, .5, .28), .03), 0, .4, 0)); hd = lambda z: at(arc(.26, .04, 88), 0, .56, z)
    P = [Part(bag, mat('#2F80FF', rough=.5)), Part(at(cut(rrect(.665, .1, .345, .05, .03), rbox((.6, 1, .28), .03)), 0, -.44, 0), mat('#FFC23E', rough=.45)), Part(union(hd(.3), hd(-.3), at(rrect(.2, .2, .03, .2, .02), 0, .02, .34)), mat('#FFF3DC', rough=.5)), Part(at(ellipsoid(.1, .1, .05), 0, .02, .37), mat(CORAL, rough=.4))]
    return place(P + place(phone(w=.36, h=.72, t=.14, body='#FF8A4C', accent='#5A2320', corner=.26, e=.09, screen='home', scr=(.7, .3)), x=.02, y=.72, rx=-6, rz=-10), ry=14), dict(OBJ, pitch=22)
@art
def band_flagship():
    def pillow(p):
        x, z = np.abs(p[:, 0]), np.abs(p[:, 2]); q = np.maximum(x, z) / .82; th = .1 + .17 * np.sqrt(np.clip(1 - q ** 3 * .95, 0, 1)); s = .82 - .07 * np.cos(np.minimum(x, z) / .84 * np.pi)
        d = np.stack([np.maximum(x, z) - s + .07, np.abs(p[:, 1]) - th + .07], -1); return (np.minimum(d.max(-1), 0) + np.sqrt((np.maximum(d, 0) ** 2).sum(-1)) - .07) * .7
    tas = [union(at(sphere(.09), sx * .84, -.72, sz * .84), at(cone(.1, .05, .1, .03), sx * .9, -.86, sz * .9)) for sx in (-1, 1) for sz in (-1, 1)]
    P = [Part(at(pillow, 0, -.72, 0), mat('#B3205E', rough=.75)), Part(union(*tas), mat('#FFC23E', rough=.3, metal=.45))]
    P += place(phone(w=.4, h=.8, t=.1, body='#6B3BE8', accent='#FFC23E', key='#FFE9B8', nav='#FFFFFF', screen='sun', antenna=False, corner=.18, e=.05, scr=(.8, .36), glow=.65, rough=.2, keys='compact'), y=.3, rx=-14, ry=14)
    return P + [Part(union(sparkle(-.72, .72, .1, .24), sparkle(.62, 1.12, 0, .2), sparkle(.86, .12, .2, .15)), mat('#FFF0B0', glow=.8))], dict(OBJ, pitch=24)


# ---- clock speed and the unknown part
@art
def clock_slow():
    def spiral(p, N, c):
        x, y = p[:, 0], p[:, 1]; k = (np.hypot(x, y) / F(.2) - np.arctan2(y, x) / (2 * np.pi)) % 1; return np.where((k < .3)[:, None], srgb('#123F9E'), c)
    S = place([Part(smooth(.06, ellipsoid(.56, .56, .34), ellipsoid(.4, .4, .42)), mat('#3E9BFF', rough=.25, paint=spiral))], x=-.12, y=.82)
    body = smooth(.1, at(ellipsoid(.72, .13, .26), -.02, .36, 0), capsule((.5, .4, 0), (.74, .78, 0), .15), at(sphere(.19), .77, .86, 0), capsule((.72, .95, .09), (.72, 1.2, .14), .04), capsule((.8, .95, -.09), (.84, 1.2, -.14), .04))
    return chip('#2F8F63', None, 4, hw=.085, sp=.37) + S + [Part(body, mat('#FFD9A0', rough=.5)), Part(union(at(sphere(.075), .72, 1.22, .14), at(sphere(.075), .84, 1.22, -.14), at(sphere(.035), .86, .9, .16)), mat('#1D1A22', rough=.1))], dict(FLAT, pitch=26, yaw=24)
@art
def clock_fast():
    P = place(chip('#2F8F63', '#FFB52E', 4, .38, hw=.085, sp=.37), rx=22, z=.1)
    for x, s, l, z in ((-.62, .95, -.2, -.35), (0, 1.3, .1, -.5), (.62, 1.0, .22, -.35)): P += fire(s, l, x, -.05, z)
    return place(P, ry=22), dict(FLAT, pitch=30, ground=None)
@art
def part_unknown():
    s = .72; planks = lambda p, N, c: c * (1 - .28 * (np.abs(p[:, 1] / F(.29) % 1 - .5) > .46)[:, None])
    fr = cut(rbox((s + .07, .52, s + .07), .05), rbox((s - .14, .3, 3), .03), rbox((3, .3, s - .14), .03), rbox((s - .14, 3, s - .14), .03)); la = rrect(.13, .16, .05, .04, .03)
    return [Part(at(rbox((s, .5, s), .04), 0, -.18, 0), mat('#A8652F', rough=.6, paint=planks)), Part(union(at(fr, 0, -.18, 0), at(rbox((s + .08, .13, s + .08), .05), 0, .6, 0)), mat('#D99A5B', rough=.55)), Part(at(rbox((s - .02, .1, s - .02), .03), 0, .4, 0), mat('#FFD23E', rough=.4, glow=.95)),
            Part(at(rbox((s * .66, .04, s * .66), .03), 0, .72, 0), mat('#A8652F', rough=.6)), Part(union(at(la, 0, .44, s + .06), at(rot(la, 0, 90, 0), s + .06, .44, 0)), mat('#7B5CF0', rough=.35)),
            Part(union(sparkle(-.98, .72, .3, .17, 32, 26), sparkle(1.12, .95, -.3, .13, 32, 26)), mat('#FFE68A', glow=.85))], dict(OBJ, pitch=26)


def make(a):
    name, out, draft = a; t = time.time(); parts, kw = ALL[name](); w, h = kw.pop('w', 256), kw.pop('h', 256); ss = 2; post = kw.pop('post', None)
    if draft: w, h, ss = w * 5 // 8, h * 5 // 8, 1
    path = os.path.join(out, name + '.png')
    if post: post(parts, kw, w, h, ss).save(path, optimize=True)
    else: picture(parts, path, w, h, ss, **kw)
    return name, os.path.getsize(path), time.time() - t


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('names', nargs='*'); ap.add_argument('--draft', action='store_true'); ap.add_argument('--out', default=OUT); ap.add_argument('--jobs', type=int, default=4); o = ap.parse_args()
    bad = [n for n in o.names if n not in ALL]
    if bad: sys.exit('unknown: ' + ', '.join(bad))
    os.makedirs(o.out, exist_ok=True); failed = 0
    with ProcessPoolExecutor(min(o.jobs, 4)) as ex:
        fs = [(n, ex.submit(make, (n, o.out, o.draft))) for n in (o.names or list(ALL))]
        for n, f in fs:
            try: print('%-18s %6d bytes %5.1f s' % f.result(), flush=True)
            except Exception as e: failed += 1; print(n, 'FAILED', repr(e), flush=True)
    sys.exit(1 if failed else 0)
