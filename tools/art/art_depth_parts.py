"""The new part, spec, extra and breakthrough pictures of docs/DEPTH.md section 9 (group "parts", 256 x 256).

    python art_depth_parts.py                       all files, final quality
    python art_depth_parts.py soc_t7 camera_        some files (a name, or the start of names)
    python art_depth_parts.py --draft --out DIR     small and fast, somewhere else
    python art_depth_parts.py --list

Same camera, light and materials as art_parts.py. Board parts are seen like a chip (FLAT), the rest stands (OBJ).
"""
import os
os.environ['OMP_NUM_THREADS'] = '1'; os.environ['OPENBLAS_NUM_THREADS'] = '1'
import argparse, sys, time
from concurrent.futures import ProcessPoolExecutor
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from common_edge import picture
from common_phone import *
from common_people import glove
from art_parts import OUT, OBJ, FLAT, TOP, AMBER, GRAPH, TEAL, CORAL, BLUE, VIOLET, CREAM, gold, silver, strip, pins, face_cam, waves, helix, sparkle, battery_pack, coin, chip, stand

ART = {}
def art(f): ART[f.__name__] = f; return f
def many(prefix, a, b):
    def d(f):
        for i in range(a, b + 1): ART['%s_t%d' % (prefix, i)] = lambda i=i: f(i)
        return f
    return d
def pl(c, r=.42, **k): return mat(c, rough=r, **k)
def gl(c, g=.6, **k): return mat(c, rough=.3, glow=g, **k)
def each(f, pts): return union(*[at(f, *p) for p in pts])
def ringpts(n, R, y=0, a0=0): return [(R * np.cos(a0 + i * 2 * np.pi / n), y, R * np.sin(a0 + i * 2 * np.pi / n)) for i in range(n)]
def Z(f): return rot(f, 90, 0, 0)          # an upright shape turned so that it faces +Z


# ---- pictures for screens: u, v in -1..1, linear rgb
def lay(c, k, col): return np.where(np.asarray(k)[:, None], srgb(col), c)
def mix(c, w, col): w = np.clip(w, 0, 1)[:, None]; return c * (1 - w) + srgb(col) * w
def ramp(v, lo, hi): t = np.clip((v + 1) / 2, 0, 1)[:, None]; return srgb(lo) * (1 - t) + srgb(hi) * t
def plain(c): return lambda u, v: np.broadcast_to(srgb(c), (len(u), 3)).copy()
def fade(lo, hi): return lambda u, v: ramp(v, lo, hi)
def tiles(u, v, asp, nx, ny, cols, size=.36, x0=-.8, x1=.8, y0=-.8, y1=.8, r=.12, c=None):
    """nx x ny rounded app tiles over a picture; asp = height / width."""
    a = (u - x0) / (x1 - x0) * nx; b = (y1 - v) / (y1 - y0) * ny; i = np.floor(a).astype(int); j = np.floor(b).astype(int)
    px = (x1 - x0) / nx; py = (y1 - y0) / ny * asp; k = min(px, py)
    x = np.abs(a - i - .5) * px / k; y = np.abs(b - j - .5) * py / k; q = np.hypot(np.maximum(x - size + r, 0), np.maximum(y - size + r, 0)) < r
    ok = q & (i >= 0) & (i < nx) & (j >= 0) & (j < ny); C = np.stack([srgb(h) for h in cols]); n = (j * nx + i) % len(cols); c = c.copy(); c[ok] = C[n[ok]]; return c
APPS = ['#FF5A4E', '#FFC23E', '#3FD08A', '#5B8CFF', '#FF6FA8', '#2FD3C0', '#FF9F2E', '#A47CFF']


# ---- processors
def die(board, frame, inner, n=6, fh=.62, ih=.47):
    """Chip with a dark well for glowing cores."""
    fr = cut(at(rbox((fh, .1, fh), .06), 0, .24, 0), at(rbox((ih, .3, ih), .05), 0, .4, 0))
    return [Part(rbox((.78, .1, .78), .05), pl(board, .5)), Part(pins(n, 1.4 / n, hw=.06), gold()), Part(fr, frame), Part(at(rbox((ih + .02, .05, ih + .02), .02), 0, .16, 0), pl(inner, .3))]
def core(s, c, g=.7): return smooth(.04, rbox((s, .07, s), min(.07, s * .4)), ellipsoid(s * .8, .11, s * .8)), gl(c, g)
@many('soc', 7, 12)
def soc(t):
    if t == 7:
        P = chip('#23244A', None, 6, sp=.235, hw=.06, body='#14142A'); lid = cut(at(rbox((.5, .07, .5), .04), 0, .31, 0), at(rbox((.2, .2, .2), .05), 0, .45, 0))
        return P + [Part(lid, mat('#E8743A', rough=.2, metal=.6)), Part(at(rbox((.17, .06, .17), .05), 0, .33, 0), gl('#FFE08A', .8))], dict(FLAT)
    if t == 8:
        P = die('#23244A', mat('#C9D3E6', rough=.22, metal=.5), '#14142A', 6); f, m = core(.17, '#FFA51E')
        return P + [Part(union(at(f, -.22, .25, 0), at(f, .22, .25, 0)), m), Part(each(ellipsoid(.08, .035, .08), [(-.22, .355, 0), (.22, .355, 0)]), gl('#FFF1B8', .9))], dict(FLAT)
    if t == 9:
        P = die('#1C46B0', mat('#C9D3E6', rough=.22, metal=.5), '#0E1B4A', 7); f, m = core(.165, '#17D8E8', .65); q = [(sx * .215, 0, sz * .215) for sx in (-1, 1) for sz in (-1, 1)]
        return P + [Part(each(f, [(x, .25, z) for x, _, z in q]), m), Part(each(ellipsoid(.07, .035, .07), [(x, .355, z) for x, _, z in q]), gl('#EAFFFF', .9))], dict(FLAT)
    if t == 10:
        P = [Part(rbox((.78, .1, .78), .05), pl('#1C46B0', .5)), Part(pins(8, .18, hw=.05), gold()), Part(cut(at(cyl(.7, .11, .05), 0, .24, 0), at(cyl(.56, .3, .04), 0, .45, 0)), mat('#F2BE55', rough=.22, metal=.6)), Part(at(cyl(.58, .05, .02), 0, .16, 0), pl('#1A1140', .3))]
        pts = ringpts(8, .4, .26, np.pi / 8)
        return P + [Part(each(smooth(.04, cyl(.12, .07, .05), ellipsoid(.1, .12, .1)), pts), gl('#FF4F8A', .6)), Part(each(ellipsoid(.05, .035, .05), [(x, .375, z) for x, _, z in pts]), gl('#FFE3EE', .9)), Part(at(cyl(.17, .06, .03), 0, .24, 0), silver())], dict(FLAT)
    if t == 11:
        P = die('#D9DEEE', mat('#F2BE55', rough=.22, metal=.6), '#1D1040', 8, .66, .54)
        gem = smooth(.05, at(rbox((.37, .12, .37), .1), 0, .33, 0), at(ellipsoid(.3, .2, .3), 0, .36, 0))
        def pt(p, N, c): r = np.hypot(p[:, 0], p[:, 2]); return mix(mix(np.broadcast_to(c, p.shape), (.34 - r) / .3, '#D48CFF'), (.16 - r) / .1, '#FFF0FF')
        return P + [Part(gem, gl('#7A2BFF', .7, paint=pt)), Part(each(sphere(.05), [(sx * .6, .36, sz * .6) for sx in (-1, 1) for sz in (-1, 1)]), gl('#FF9CF2', .8))], dict(FLAT)
    P = die('#EEF1FA', mat('#8D5CF5', rough=.22, metal=.35), '#161238', 8, .66, .54)
    return P + [Part(smooth(.06, at(rbox((.36, .1, .36), .09), 0, .3, 0), at(ellipsoid(.3, .2, .3), 0, .34, 0)), gl('#FFA51E', .75)), Part(at(ellipsoid(.16, .06, .16), 0, .515, 0), gl('#FFF6D0', .95)),
                Part(at(rot(torus(.62, .055), 0, 0, 0), 0, .74, 0), gl('#3FF0FF', .8)), Part(each(sphere(.095), ringpts(3, .62, .74, .6)), gl('#EAFFFF', .9))], dict(FLAT)


# ---- memory: chips on a green stick, one more storey every time
def stick(w=.8, d=.56, n=5):
    return [Part(rbox((w, .07, d), .04), pl('#2F8F63', .5)), Part(at(rep(lie(rrect(.07, .1, .05, .03, .02)), n, 1, w * 1.7 / n, 1), 0, .03, d - .02), gold())]
@many('memory', 1, 4)
def memory(t):
    if t == 1: return stick() + [Part(at(rbox((.58, .1, .32), .05), 0, .16, -.08), pl(GRAPH, .3)), Part(at(rbox((.42, .03, .06), .025), 0, .26, -.08), pl('#FF5FA0', .35, glow=.2))], dict(FLAT)
    if t == 2: return stick() + [Part(union(at(rbox((.6, .1, .36), .05), 0, .16, -.06), at(rbox((.6, .1, .36), .05), 0, .52, -.06)), pl(GRAPH, .3)), Part(at(rbox((.52, .1, .28), .03), 0, .34, -.06), gl('#FF5FA0', .55)), Part(each(rbox((.16, .03, .07), .025), [(s * .24, .62, -.06) for s in (-1, 1)]), pl('#FF5FA0', .35, glow=.25))], dict(FLAT)
    if t == 3:
        y = [.15 + i * .225 for i in range(4)]
        return stick(.8, .62) + [Part(each(rbox((.6, .085, .42), .045), [(0, q, -.04) for q in y]), pl('#23244A', .3)), Part(each(rbox((.625, .03, .445), .02), [(0, q + .112, -.04) for q in y[:3]]), gold(glow=.1)),
                                 Part(at(cut(rbox((.6, .03, .42), .02), rbox((.48, .2, .3), .02)), 0, y[3] + .085, -.04), gold()), Part(at(rbox((.2, .03, .1), .025), 0, y[3] + .1, -.04), gl('#FF5FA0', .6))], dict(FLAT)
    y = [.16 + i * .25 for i in range(5)]
    return [Part(rbox((.8, .07, .64), .04), pl('#6B3BE8', .4)), Part(at(rep(lie(rrect(.05, .1, .05, .03, .02)), 8, 1, .185, 1), 0, .03, .62), gold()), Part(each(rbox((.58, .085, .44), .05), [(0, q, -.04) for q in y]), pl('#E9EDF8', .22)),
            Part(each(rbox((.55, .06, .41), .03), [(0, q + .125, -.04) for q in y[:4]]), gl('#FF4FA6', .8)), Part(at(rbox((.4, .03, .26), .025), 0, y[4] + .085, -.04), gl('#FFB0DA', .85))], dict(FLAT)


# ---- storage: from one little drawer to a glowing library
def feet(w, d, n=3): return Part(union(*[at(rep(lie(rrect(.06, .09, .05, .03, .02)), n, 1, w * 1.5 / n, 1), 0, -.04, s * d) for s in (1, -1)]), gold())
@many('storage', 1, 4)
def storage(t):
    wood, front, knob = pl('#B4682C', .5), pl('#EBA04E', .45), gold()
    if t == 1:
        body = cut(rbox((.6, .3, .52), .06), at(rbox((.49, .19, .4), .03), 0, .02, .25))
        return [feet(.66, .55), Part(at(body, 0, .28, 0), wood), Part(at(cut(rbox((.46, .15, .4), .03), at(rbox((.39, .2, .33), .02), 0, .12, 0)), 0, .29, .46), front), Part(at(rbox((.38, .03, .32), .01), 0, .25, .46), pl('#5A2C10', .6)),
                Part(at(rbox((.13, .05, .06), .035), 0, .32, .9), knob), Part(at(rbox((.2, .09, .16), .04), .05, .38, .5), gl('#3FD0FF', .5))], dict(FLAT, pitch=34)
    if t == 2:
        y = [.16, .48, .8]; z = [.0, .0, .24]
        P = [feet(.66, .5), Part(at(cut(rbox((.62, .52, .46), .07), *[at(rbox((.51, .125, .3), .03), 0, q - .48, .3) for q in y]), 0, .48, 0), wood)]
        return P + [Part(each(rbox((.485, .11, .3), .035), [(0, q, .2 + k) for q, k in zip(y, z)]), front), Part(each(rbox((.12, .04, .05), .03), [(0, q, .52 + k) for q, k in zip(y, z)]), knob), Part(at(rbox((.4, .03, .1), .01), 0, .9, .38), gl('#3FD0FF', .5))], dict(FLAT, pitch=32)
    if t == 3:
        P = [feet(.74, .46, 4), Part(at(rbox((.76, .66, .42), .07), 0, .62, 0), wood), Part(at(rbox((.8, .06, .46), .04), 0, 1.3, 0), pl('#8A4718', .5))]; lit = [(-1, 1), (1, 0), (0, -1.0)]
        pos = [(i, j) for i in range(4) for j in range(4)]; xy = lambda i, j: ((i - 1.5) * .345, .62 + (j - 1.5) * .29, .43); hot = {(0, 3), (2, 1), (3, 2), (1, 0)}
        return P + [Part(each(rbox((.145, .115, .05), .035), [xy(*q) for q in pos if q not in hot]), front), Part(each(rbox((.145, .115, .05), .035), [xy(*q) for q in hot]), gl('#3FD0FF', .55)), Part(each(sphere(.04), [(x, y, .5) for x, y, _ in (xy(*q) for q in pos)]), knob)], dict(FLAT, pitch=26)
    def books(p, N, c):
        x = np.where(np.abs(N[:, 2]) > .6, p[:, 0], p[:, 2]); y = p[:, 1]; j = np.floor((y + .6) / .4); i = np.floor(x / .115 + j * .37); C = np.stack([srgb(h) for h in ('#3FE0FF', '#2F8BFF', '#8D5CF5', '#EAFBFF', '#FFC23E')])
        k = np.abs(x / .115 + j * .37 - i - .5) < .38; h = ((y + .6) % .4) < .2 + .13 * ((i * 7 + j * 3) % 3) / 2; o = np.where((k & h)[:, None], C[((i * 3 + j * 2) % 5).astype(int)], srgb('#0C1A4C')); return np.where((np.abs(N[:, 1]) > .6)[:, None], srgb('#0C1A4C'), o)
    s = .62; e = .085; bars = [at(rbox((s + e, e, e), .05), 0, y, z) for y in (-s, s) for z in (-s, s)] + [at(rbox((e, e, s + e), .05), x, y, 0) for x in (-s, s) for y in (-s, s)] + [at(rbox((e, s, e), .05), x, 0, z) for x in (-s, s) for z in (-s, s)]
    P = [Part(rbox((s - .02, s - .02, s - .02), .03), gl('#FFFFFF', .7, paint=books)), Part(union(*bars), pl('#F1F4FC', .25)), Part(union(*[union(at(rbox((s, .025, .03), .02), 0, y, s), at(rbox((.03, .025, s), .02), s, y, 0)) for y in (-.2, .2)]), pl('#F1F4FC', .25)), Part(at(cyl(.3, .06, .04), 0, s + .06, 0), gl('#3FE0FF', .7))]
    return place(P, y=.7) + [Part(at(rbox((.86, .08, .86), .05), 0, -.08, 0), gold())], dict(FLAT, pitch=28)


# ---- screens after 2006: taller, thinner, no plug below until Living Glass
def pic_ripple(w, h, x0, y0):
    def f(u, v):
        c = ramp(v, '#1572C8', '#35D6C8'); r = np.hypot(u * w - x0, v * h - y0)
        for i, R in enumerate((.17, .32, .48)): c = lay(c, np.abs(r - R) < .035 - .006 * i, ('#FFFFFF', '#C8FFF6', '#7DEBE4')[i])
        return c
    return f
def pic_butterfly(w, h):
    def f(u, v):
        c = ramp(v + .25 * u, '#FFE6B8', '#FF9FC4'); x, y = np.abs(u * w), v * h - .06; s = min(w, h)
        for a, b, rx, ry, t, q in ((.27, .2, .29, .19, .62, 0), (.21, -.2, .21, .17, -.55, 1)):
            X = (x - a) * np.cos(t) + (y - b) * np.sin(t); Y = -(x - a) * np.sin(t) + (y - b) * np.cos(t); d = (X / rx) ** 2 + (Y / ry) ** 2
            c = lay(c, d < 1, '#1E1550'); c = lay(c, d < .74, '#2F6BFF' if q == 0 else '#8D4CF5'); c = lay(c, d < .36, '#28D8F0' if q == 0 else '#FF6FD0'); c = lay(c, d < .08, '#FFF6B8')
            c = lay(c, (d < .97) & (d > .78) & (np.sin(np.arctan2(Y, X) * 14) > .35), '#FFFFFF')
        c = lay(c, (x < .035 - .02 * np.abs(y)) & (np.abs(y) < .3), '#1E1550'); c = lay(c, (np.abs(x - .045 - (y - .3) * .35) < .013) & (y > .27) & (y < .5), '#1E1550'); return c
    return f
def pic_flower(w, h):
    def f(u, v):
        c = np.zeros((len(u), 3), F) + srgb('#020206'); x, y = u * w, v * h - .16; a = np.arctan2(y, x); r = np.hypot(x, y)
        c = lay(c, (np.abs(x - .05 * np.sin((y + .2) * 5)) < .024) & (y < -.1), '#25C46A')
        for s in (-1, 1): X = x - s * .16; Y = y + .52; c = lay(c, ((X * .8 + s * Y * .6) / .16) ** 2 + ((-s * X * .6 + Y * .8) / .07) ** 2 < 1, '#3FE08A')
        for n, R, a0, h1, h2 in ((8, .4, .2, '#FF2E7E', '#FF9A3C'), (8, .27, .6, '#FF7A2E', '#FFE04A')):
            k = r < R * (.62 + .38 * np.abs(np.cos((a + a0) * n / 2)) ** .6); c = np.where(k[:, None], mix(np.zeros_like(c) + srgb(h1), r / R - .25, h2), c)
        return lay(c, r < .09, '#FFF6C0')
    return f
def pic_peaks(w, h):
    def f(u, v):
        c = ramp(v * 1.2 - .2, '#FFB36B', '#3B4FD0'); x, y = u * w, v * h; c = lay(c, np.hypot(x - .12, y - .38) < .13, '#FFF3C0')
        for top, k, ph, h1 in ((.18, 3.1, .3, '#8D6FE0'), (-.06, 4.0, 1.2, '#5A48C0'), (-.36, 3.4, 2.4, '#2C2F8C')):
            z = top + .2 * (np.abs(((x * k + ph) % 2) - 1) * 2 - 1); c = lay(c, y < z, h1); c = lay(c, (y < z) & (y > z - .05) & (z > top + .06), '#FFFFFF')
        return lay(c, y < -.68 + .02 * np.sin(x * 22), '#2FD3C0')
    return f
def pic_streak(w, h):
    def f(u, v):
        c = ramp(v, '#2A0F6E', '#6B2BE0'); x, y = u * w, v * h - .3
        for dx, col, L in ((-.22, '#FF6FA8', .75), (-.11, '#FF9F2E', 1.0), (0, '#FFD23E', 1.15), (.11, '#5CF2C0', .95), (.22, '#3FC8FF', .7)): c = lay(c, (np.abs(x - dx) < .05) & (y < 0) & (y > -L), col)
        return lay(lay(c, np.hypot(x, y) < .27, '#FFF6DC'), np.hypot(x + .07, y - .08) < .07, '#FFFFFF')
    return f
def pic_beach(w, h):
    def f(u, v):
        c = ramp(v, '#8FE6FF', '#2F9BFF'); x, y = u * w, v * h
        c = lay(c, y < -.12, '#12B9C8'); c = lay(c, y < -.36 + .04 * np.sin(x * 9), '#D8FFF6'); c = lay(c, y < -.42 + .04 * np.sin(x * 9), '#FFDf8A')
        c = lay(c, (np.abs(x - .02 - .12 * (y + .45)) < .022) & (y > -.6) & (y < .0), '#A5601F'); a = (np.hypot((x - .07) / .34, (y + .02) / .24) < 1) & (y > -.02); st = np.floor((x - .07) / .137 + .5).astype(int) % 2 == 0; c = lay(c, a, '#FF4F5E'); return lay(c, a & st, '#FFF8EC')
    return f
def pic_calm(w, h):
    def f(u, v):
        c = ramp(v, '#08112E', '#101C4A'); x, y = u * w, v * h
        for off, amp, col in ((.18, .1, '#6B4CF5'), (-.02, .12, '#2F8BFF'), (-.24, .1, '#17A8B0'), (-.5, .08, '#3FD9B8')): c = lay(c, y < off + amp * np.sin(x * 5.2 + off * 9), col)
        return lay(c, (np.hypot(x + .12, y - .52) < .12) & ~(np.hypot(x + .07, y - .56) < .1), '#FFF3C0')
    return f
def panel(w, h, d, frame, pic, rim=.05, corner=.12, glow=.65, fm=None, plug=True, gap=.03):
    P = [Part(rrect(w + rim, h + rim, d, corner, min(.05, d * .7)), fm or pl(frame, .35)), Part(at(rrect(w + gap, h + gap, .03, corner * .75, .02), 0, 0, d), pl('#0B0D18', .15)), glass(pic, w, h, d + .045, corner=corner * .6, glow=glow, t=.03)]
    if plug: P += [Part(at(rrect(w * .55, .13, .045, .04, .03), 0, -h - rim - .07, 0), pl('#2F8F63', .5)), Part(at(rep(rrect(.045, .065, .03, .02, .015), 4, 1, w * .26, 1), 0, -h - rim - .09, .04), gold())]
    return P
def sun(r=.3):
    ray = rbox((.05, .1, .05), .04); return [Part(sphere(r), gl('#FFB21E', .7)), Part(union(*[rot(at(ray, 0, r + .16, 0), 0, 0, i * 45) for i in range(8)]), gl('#FFD23E', .75))]
@many('display', 6, 12)
def display(t):
    if t == 6:
        w, h = .58, .74; P = panel(w, h, .1, '#1E7F8A', pic_ripple(w, h, .02, .08), rim=.12, corner=.17)
        return stand(P + place(glove('tap', cuff='#FF8A4C'), x=.03, y=.07, z=.2, ry=-28, rx=14, s=.62), -12, 14, pitch=22)
    if t == 7:
        w, h = .6, .82; return stand(panel(w, h, .08, '', pic_butterfly(w, h), rim=.075, corner=.17, glow=.7, fm=silver()), -12, 14, pitch=22)
    if t == 8:
        w, h = .58, .92; return stand(panel(w, h, .065, '#5B2BC8', pic_flower(w, h), rim=.06, corner=.15, glow=.95, gap=.045), -12, 14, pitch=22)
    if t == 9:
        w, h = .5, 1.08; return stand(panel(w, h, .055, '', pic_peaks(w, h), rim=.028, corner=.15, glow=.7, gap=.015, fm=gold()), -12, 14, pitch=20)
    if t == 10:
        w, h = .5, 1.08; g = lambda x, z, c: Part(at(rrect(w + .03, h + .03, .035, .15, .025), x, 0, z), gl(c, .5))
        return stand([g(.44, -.44, '#3B2FA0'), g(.23, -.23, '#6B5CF0')] + panel(w, h, .055, '#EDF1FA', pic_streak(w, h), rim=.035, corner=.15, glow=.75, gap=.018), -10, 10, pitch=18)
    if t == 11:
        w, h = .52, 1.08; return stand(panel(w, h, .05, '#FF8A2B', pic_beach(w, h), rim=.03, corner=.15, glow=.85, gap=.012) + place(sun(.3), x=.42, y=.92, z=.28), -10, 12, pitch=18)
    w, h = .54, 1.1; bend = lambda g: (lambda p: g(np.stack([p[:, 0], p[:, 1], p[:, 2] - F(.3) * p[:, 0] ** 2], -1)) * .85)
    P = panel(w, h, .05, '#5CF2E0', pic_calm(w, h), rim=.035, corner=.2, glow=.85, gap=.0, plug=False, fm=gl('#5CF2E0', .6))
    out = []
    for q in P:
        m = q.m
        if m.paint is not None: m = mat('#FFFFFF', rough=.12, glow=.85, spec=1, paint=q.m.paint)
        out.append(Part(bend(q.f), m))
    return stand(out + [Part(at(cyl(.4, .07, .05), 0, -1.22, .02), pl('#E9EDF8', .3)), Part(at(cyl(.24, .05, .03), 0, -1.14, .02), gl('#5CF2E0', .5))], -6, 16, pitch=16)


# ---- cameras: the eye looks up out of the board
def lens(r, h, barrel, rim, glass_='#2A55D8', x=0, y=0, z=0, deep='#0B0F2E', mid='#6B3BE8'):
    """Lens of radius r and height h standing on y."""
    def pt(p, N, c):
        a, b = (p[:, 0] - F(x)) / r, (p[:, 2] - F(z)) / r; q = np.hypot(a, b); o = np.broadcast_to(srgb(deep), p.shape).copy(); d = np.hypot(a - .1, b - .08)
        o = mix(o, (.62 - d) / .3, mid); o = mix(o, (.36 - d) / .22, glass_); o = lay(o, (q > .56) & (q < .66), glass_); w = np.arctan2(b, a); k = (q > .4) & (q < .53)
        o = lay(o, k & (np.abs(w + 2.75) < .62), '#FFFFFF'); return lay(o, k & (np.abs(w - .4) < .3), '#BFE4FF')
    y1 = y + h
    return [Part(at(cut(cyl(r, h / 2, min(.05, h * .3)), at(cyl(r * .76, h / 2, .02), 0, h * .6, 0)), x, y + h / 2, z), barrel), Part(at(torus(r * .87, r * .12), x, y1, z), rim), Part(at(ellipsoid(r * .78, r * .26, r * .78), x, y1 - r * .08, z), mat(glass_, rough=.08, spec=1, glow=.3, paint=pt))]
def cambase(c='#2F8F63', w=.72, d=.72, n=4): return [Part(rbox((w, .06, d), .04), pl(c, .5)), Part(at(rep(lie(rrect(.07, .09, .04, .03, .02)), n, 1, w * 1.6 / n, 1), 0, .01, d), gold())]
def spring(x, z, y, turns=4, R=.09, r=.03, pitch=.09): return at(helix(R, r, pitch, turns), x, y, z)
@many('camera', 1, 10)
def camera(t):
    blk = pl('#1D2030', .3)
    if t == 1: return cambase() + [Part(at(rbox((.5, .36, .5), .1), 0, .4, 0), pl('#8C96AC', .5)), Part(at(torus(.21, .055), 0, .77, 0), pl('#5A6480', .4)), Part(at(ellipsoid(.19, .06, .19), 0, .76, 0), pl('#12131F', .1, spec=1)), Part(at(sphere(.04), -.09, .81, -.03), gl('#FFFFFF', .8))], dict(FLAT)
    if t == 2: return cambase() + [Part(at(rbox((.52, .26, .52), .12), 0, .3, 0), pl('#55617F', .45))] + lens(.42, .3, pl('#2B3247', .4), pl('#7E8BAA', .35), '#2C6F7A', y=.5, mid='#1A3F58'), dict(FLAT)
    if t == 3: return cambase() + [Part(at(rbox((.62, .2, .62), .08), 0, .24, 0), pl('#3A4664', .45))] + lens(.5, .42, silver(), mat('#DDE4F0', rough=.2, metal=.4), '#1F9E8C', y=.4, mid='#14606E') + [Part(at(torus(.51, .035), 0, .62, 0), pl('#3A4664', .5))], dict(FLAT)
    if t == 4:
        def film(p, N, c):
            a = np.arctan2(p[:, 2], p[:, 0]) / (2 * np.pi) * 26 % 1; y = p[:, 1] - F(.5); o = np.broadcast_to(srgb('#2A2036'), p.shape).copy(); o = lay(o, (np.abs(a - .5) < .24) & (np.abs(np.abs(y) - .165) < .035), '#FFE9C0')
            b = np.arctan2(p[:, 2], p[:, 0]) / (2 * np.pi) * 13 % 1; return lay(o, (np.abs(b - .5) < .4) & (np.abs(y) < .095), '#FF9F2E')
        tail = strip([(.0, 0), (.3, .02), (.55, .1), (.8, .08)], .03, .22, .02)
        return cambase(w=.78, d=.78) + lens(.48, .74, silver(), mat('#DDE4F0', rough=.2, metal=.4), '#2F6BE0', y=.12) + [Part(cut(at(cyl(.62, .23, .03), 0, .5, 0), at(cyl(.54, .4, .02), 0, .5, 0)), pl('#2A2036', .4, paint=film))], dict(FLAT)
    if t == 5: return cambase('#23244A', .78, .78, 5) + [Part(at(rbox((.66, .14, .66), .08), 0, .18, 0), blk)] + lens(.6, .42, blk, mat('#2F8BFF', rough=.2, metal=.4), '#2F9BFF', y=.28, mid='#1C46D0'), dict(FLAT)
    if t == 6:
        q = [(sx * .55, sz * .55) for sx in (-1, 1) for sz in (-1, 1)]
        return cambase('#23244A', .8, .8, 5) + [Part(union(*[spring(x, z, .1, 5, .115, .042, .12) for x, z in q]), mat('#FFB02E', rough=.25, metal=.35)), Part(at(rbox((.72, .07, .72), .05), 0, .74, 0), silver())] + lens(.52, .38, blk, mat('#FFB02E', rough=.25, metal=.4), '#2F9BFF', y=.8, mid='#1C46D0'), dict(FLAT, pitch=36)
    gm = mat('#F2BE55', rough=.22, metal=.6)
    if t == 7: return [Part(at(rbox((.96, .13, .54), .13), 0, .1, 0), pl('#D9DEEE', .3)), Part(at(rep(lie(rrect(.06, .08, .04, .03, .02)), 6, 1, .28, 1), 0, .03, .54), gold())] + lens(.4, .3, blk, silver(), '#2F9BFF', x=-.46, y=.2) + lens(.4, .3, blk, silver(), '#C04FE0', x=.46, y=.2, mid='#5A1FA0'), dict(FLAT)
    if t == 8:
        moon = cut(cyl(.3, .07, .04), at(cyl(.27, .3, .02), .17, 0, -.06))
        return cambase('#1A1F5C', .8, .8, 5) + [Part(at(cyl(.72, .1, .06), 0, .16, 0), pl('#2A2F80', .3))] + lens(.62, .36, pl('#12163F', .3), mat('#8FA2FF', rough=.2, metal=.4), '#101C6E', y=.24, deep='#05071C', mid='#0A1048') + [Part(at(rot(face_cam(rot(moon, 90, 0, 0)), 0, 0, 0), .1, .98, .02), gl('#FFE58A', .85)), Part(union(sparkle(-.5, 1.02, .1, .15, 30, 42), sparkle(.6, 1.15, -.1, .11, 30, 42)), gl('#FFF6D0', .9))], dict(FLAT)
    if t == 9:
        P = [Part(at(rbox((.84, .13, .84), .2), 0, .1, 0), pl('#2B3350', .25))]
        for x, z, g, m in ((-.38, -.38, '#2F9BFF', '#1C46D0'), (.4, 0, '#19C2B4', '#0E6A80'), (-.38, .38, '#C04FE0', '#5A1FA0')): P += lens(.34, .28, blk, silver(), g, x=x, y=.2, z=z, mid=m)
        return P + [Part(at(cyl(.1, .05, .03), .46, .25, -.5), gl('#FFF1B8', .85)), Part(at(cyl(.07, .04, .02), .46, .25, .5), pl('#0B0D18', .2))], dict(FLAT)
    P = [Part(at(rbox((.92, .13, .92), .24), 0, .08, 0), gm), Part(at(rbox((.83, .1, .83), .2), 0, .16, 0), pl('#F4F6FC', .2)), Part(at(torus(.1, .001), 0, -9, 0), blk)][:2]
    for x, z, g, m in ((-.38, -.38, '#2F9BFF', '#1C46D0'), (.42, 0, '#19C2B4', '#0E6A80'), (-.38, .38, '#C04FE0', '#5A1FA0')): P += lens(.38, .42, blk, gm, g, x=x, y=.24, z=z, mid=m)
    return P + [Part(at(cyl(.11, .06, .03), .5, .28, -.56), gl('#FFF1B8', .9)), Part(union(sparkle(.95, .75, -.5, .2, 30, 42), sparkle(-.8, .95, .5, .13, 30, 42)), gl('#FFF6D0', .9))], dict(FLAT)


# ---- batteries
@art
def cells_t5():
    P = [Part(rrect(.46, 1.02, .075, .12, .05), mat('#4E8DF0', rough=.25, metal=.4)), Part(rrect(.53, 1.02, .028, .08, .02), mat('#2F66C8', rough=.3, metal=.4)), Part(at(rrect(.47, .1, .085, .06, .035), 0, .94, 0), pl('#16307A', .35)), Part(at(bolt(1.5, .03), 0, -.06, .08), gl('#EAF4FF', .4)),
         Part(each(rrect(.07, .13, .025, .03, .02), [(s * .2, 1.12, 0) for s in (-1, 1)]), gold())]
    return stand(P, -12, 14)
@art
def cells_t6():
    P = [Part(rrect(.6, .78, .2, .1, .06), pl('#1E2547', .3)), Part(at(rrect(.615, .05, .215, .05, .03), 0, -.55, 0), mat('#F2BE55', rough=.25, metal=.6)), Part(at(rrect(.615, .13, .215, .06, .04), 0, .68, 0), pl('#10142C', .3)), Part(at(rrect(.38, .42, .02, .1, .01), 0, .0, .2), pl('#33408A', .35)),
         Part(at(bolt(1.15, .04), 0, .0, .23), gl('#5CC8FF', .75)), Part(each(rrect(.1, .09, .12, .03, .02), [(s * .36, .86, 0) for s in (-1, 1)]), gold())]
    return stand(P, -10)
@art
def cells_t7():
    cs = ('#1B3FB0', '#2F7DF5', '#7FC4FF'); P = [Part(union(*[at(rbox((.64, .085, .4), .05), 0, .12 + (i * 3 + j) * .2, 0) for i in range(2)]), pl(cs[j], .3)) for j in range(3)]
    P += [Part(at(rbox((.66, .1, .42), .05), 0, 1.33, 0), pl('#10142C', .3)), Part(each(cyl(.1, .06, .03), [(s * .34, 1.47, 0) for s in (-1, 1)]), gold()), Part(at(bolt(1.1, .04), 0, .62, .42), gl('#FFF8E0', .5))]
    return place(P, y=-.6, ry=8), dict(OBJ, pitch=24)
@art
def cells_t8():
    w, h, t = .56, .96, .13; win = at(rrect(.2, .58, .3, .16, .02), 0, -.08, 0)
    P = [Part(cut(rrect(w, h, t, .2, .07), win), mat('#D6DEEC', rough=.2, metal=.45)), Part(at(rrect(.19, .57, .09, .15, .05), 0, -.08, 0), gl('#19DCF5', .8)), Part(at(bolt(.95, .03), 0, -.08, .12), gl('#FFFFFF', .9)), Part(at(rrect(w + .012, .035, t + .012, .03, .02), 0, .74, 0), gl('#19DCF5', .6)), Part(each(rrect(.09, .08, .07, .03, .02), [(s * .24, h + .04, 0) for s in (-1, 1)]), gold())]
    return stand(P, -12, 14)


# ---- radios
@many('radio', 6, 9)
def radio(t):
    white = pl('#D9E0EE', .28)
    def tile(x=0, z=0, w=.6, d=.6, c=CORAL): return [Part(at(rbox((w, .1, d), .07), x, 0, z), white), Part(at(rbox((w + .02, .035, d + .02), .025), x, -.1, z), pl(c, .35)), Part(at(cut(rbox((w * .72, .025, d * .72), .02), rbox((w * .56, .2, d * .56), .02)), x, .1, z), mat('#F2BE55', rough=.25, metal=.55))]
    if t == 6: return tile(w=.72, d=.6) + [Part(at(cyl(.12, .06, .03), 0, .13, 0), gl('#22E0CC', .6)), waves(3, 0, .16, 0, r0=.36, dr=.24, th=.075, spread=66, glow=.6, col='#22E0CC')], dict(FLAT, pitch=38)
    if t == 7:
        P = tile(-.5, 0, .44, .62) + tile(.5, 0, .44, .62, VIOLET)
        return P + [Part(each(cyl(.09, .06, .03), [(-.5, .13, 0), (.5, .13, 0)]), gl('#22E0CC', .6)), waves(3, -.5, .16, 0, r0=.26, dr=.19, th=.06, spread=46, glow=.6, col='#22E0CC'), waves(3, .5, .16, 0, r0=.26, dr=.19, th=.06, spread=46, glow=.6, col='#B79CFF')], dict(FLAT, pitch=36)
    if t == 8:
        dots = []
        for j, (el, n) in enumerate(((10, 9), (47, 6), (90, 1))):
            for i in range(n): a = 2 * np.pi * (i + .5 * (j % 2)) / n; e = np.radians(el); dots.append((.66 * np.cos(e) * np.cos(a), .1 + .66 * np.sin(e), .66 * np.cos(e) * np.sin(a)))
        lo = [q for q in dots if q[1] < .4]; hi = [q for q in dots if q[1] >= .4]
        return tile(w=.8, d=.8, c='#2F6BFF') + [Part(each(sphere(.12), lo), gl('#22C8E0', .6)), Part(each(sphere(.135), hi), gl('#7DFFE8', .75)), Part(at(smooth(.08, cyl(.2, .1, .05), at(sphere(.17), 0, .14, 0)), 0, .16, 0), pl(CORAL, .35))], dict(FLAT, pitch=34)
    def world(p, N, c):
        q = p - V(0, .8, 0); a = np.arctan2(q[:, 2], q[:, 0]); y = q[:, 1] / .6; n = np.sin(a * 2 + 1.2) + np.sin(a * 3 + y * 4) * .7 + np.cos(y * 5 + a) * .6; return lay(np.broadcast_to(c, p.shape), n > .55, '#5CF08A')
    orb = lambda rx, rz, col: Part(at(rot(torus(.86, .035), rx, 0, rz), 0, .8, 0), gl(col, .75))
    return tile(w=.72, d=.72, c='#6B3BE8') + [Part(at(cyl(.2, .1, .05), 0, .16, 0), gold()), Part(at(sphere(.6), 0, .8, 0), gl('#2F8BFF', .55, paint=world)), orb(0, 24, '#22E0CC'), orb(0, -30, '#FFC23E'), Part(union(at(sphere(.09), .786, 1.15, 0), at(sphere(.09), .45, .54, .66)), gl('#FFFFFF', .9))], dict(FLAT, pitch=26)


# ---- software: one small device each, and the thing it can do stands out of its glass
def screen(w, h, d, frame, pic, rim=.09, corner=.14, glow=.5, r=.4, fm=None):
    return [Part(rrect(w + rim, h + rim, d, corner, min(.05, d * .7)), fm or pl(frame, r)), Part(at(rrect(w + .02, h + .02, .03, corner * .6, .02), 0, 0, d), pl('#0B0D18', .2)), glass(pic, w, h, d + .045, corner=corner * .5, glow=glow, t=.03)]
def pocket(body_, key, pic, glow=.45, ant=True):
    """A small keypad phone, so that early software is never taken for a screen part."""
    P = [Part(rrect(.62, .98, .17, .2, .07), pl(body_, .38)), Part(at(rrect(.53, .5, .03, .09, .02), 0, .36, .16), pl('#14162A', .2)), glass(pic, .46, .43, .21, 0, .36, corner=.05, glow=glow, t=.03)]
    P += [Part(at(rep(rrect(.15, .085, .05, .07, .03), 3, 2, .38, .25), 0, -.55, .18), pl(key, .42)), Part(at(rrect(.17, .05, .05, .045, .03), 0, -.27, .18), pl(AMBER, .3))]
    return P + ([Part(at(cyl(.09, .14, .05), .4, 1.06, 0), pl(body_, .38))] if ant else [])
def cloud(s=1.): return smooth(.08 * s, *[at(sphere(r * s), x * s, y * s, 0) for x, y, r in ((-.3, 0, .2), (0, .12, .28), (.3, .02, .21))], at(rbox((.42 * s, .13 * s, .15 * s), .12 * s), 0, -.08 * s, 0))
@many('software', 1, 10)
def software(t):
    if t == 1:
        def pic(u, v):
            c = np.zeros((len(u), 3), F) + srgb('#FFB84A')
            for j in range(3): y = .56 - j * .56; c = lay(c, (np.abs(u) < .88) & (np.abs(v - y) < .23) & (j == 1), '#4A2208'); ink = '#FFB84A' if j == 1 else '#4A2208'; c = lay(c, np.hypot((u + .62) * 1.2, v - y) < .13, ink); c = lay(c, (np.abs(u - .16) < (.5, .38, .44)[j]) & (np.abs(v - y) < .075), ink)
            return c
        return stand(pocket('#4A5274', '#C9D2E6', pic, .35), -10, 14, pitch=20)
    if t == 2:
        def pips(p, N, c):
            q = p / F(.27); ax = np.argmax(np.abs(q), -1); o = np.broadcast_to(c, p.shape).copy()
            for k, pts in ((2, ((-.45, -.45), (0, 0), (.45, .45))), (1, ((0, 0),)), (0, ((-.4, -.4), (.4, .4), (-.4, .4), (.4, -.4)))): i, j = [m for m in (0, 1, 2) if m != k]; o = lay(o, (ax == k) & np.logical_or.reduce([np.hypot(q[:, i] - a, q[:, j] - b) < (.3 if k == 1 else .2) for a, b in pts]), '#FF4F45' if k == 1 else '#1E3A2C')
            return o
        die1 = [Part(rbox((.27, .27, .27), .07), pl('#F4F6FC', .3, paint=pips))]
        return stand(pocket('#E0523A', '#FFE3C2', plain('#FFC36A'), .35) + place(die1, x=-.2, y=.22, z=.5, rx=16, ry=26, rz=12, s=1.05) + place(die1, x=.3, y=.58, z=.42, rx=-14, ry=-30, rz=-20, s=.8), -10, 14, pitch=20)
    if t == 3:
        cs = ('#FF5A4E', '#FFC23E', '#3F92FF', '#FF6FA8', '#A47CFF', '#2FD3C0'); pos = [((i - 1) * .3, .36 + (.5 - j) * .4) for j in range(2) for i in range(3)]
        return stand(pocket('#F2A81E', '#FFF3DC', fade('#EAFBFF', '#BFE6FF'), .5) + [Part(at(rrect(.125, .15, .06, .05, .03), x, y, .27), pl(c, .32, glow=.12)) for (x, y), c in zip(pos, cs)], -10, 14, pitch=20)
    if t == 4:
        env = [Part(rrect(.52, .36, .09, .07, .04), pl('#FFF3DC', .5)), Part(strip([(-.44, .28), (0, -.06), (.44, .28)], .035, .1, .02), pl('#E07B2C', .4)), Part(at(rot(cyl(.12, .05, .03), 90, 0, 0), 0, -.06, .1), pl('#FF4F45', .35))]
        return stand(pocket('#2FB25C', '#E6FFE9', fade('#BFF7FF', '#4FC3F7'), .5, False) + place(env, y=.36, z=.42, rz=7, rx=4, s=1.12), -10, 14, pitch=20)
    port = lambda frame, pic, **k: screen(.52, .82, .09, frame, pic, **{**dict(rim=.07, corner=.2, glow=.55, r=.3), **k}); BLACK = '#1B1D30'
    if t == 5:
        pic = lambda u, v: tiles(u, v, .82 / .52, 3, 4, APPS, .4, -.88, .88, -.86, .86, .14, ramp(v, '#0E2F4A', '#1F6E8C'))
        return stand(port(BLACK, pic) + [Part(at(rrect(.155, .155, .05, .06, .03), .0, .19, .2), gl('#FFC23E', .35))] + place(glove('tap', cuff='#2FB55A'), x=.03, y=.17, z=.32, ry=-28, rx=14, s=.62), -12, 14, pitch=22)
    if t == 6:
        roof = [Part(union(*[at(union(rbox((.115, .05, .28), .035), at(rot(cyl(.115, .05, .03), 0, 0, 0), 0, 0, .27)), (i - 2.5) * .23, 0, 0) for i in range(k, 6, 2)]), pl(c, .4)) for k, c in ((0, '#FF4F45'), (1, '#FFF8EC'))]
        pic = lambda u, v: tiles(u, v, .56 / .52, 3, 2, APPS, .42, -.86, .86, -.9, .28, .14, ramp(v, '#FFE9B8', '#FFF6DC'))
        return stand(port('#63C132', pic) + place(roof, y=.56, z=.32, rx=30) + [Part(at(rbox((.58, .06, .16), .04), 0, -.8, .18), pl('#B4682C', .5))], -10, 14, pitch=22)
    if t == 7:
        up = arrow(.42, .085, .21, .06)
        return stand(port('#2F8BFF', fade('#0F4FB8', '#5CC8FF')) + [Part(at(cloud(1.25), .02, .24, .34), pl('#F4F8FF', .5, glow=.12)), Part(at(rot(up, 0, 0, 90), 0, -.66, .2), gl('#9BF05A', .4))], -10, 14, pitch=20)
    if t == 8:
        hs = (.14, .3, .52, .36, .58, .26, .12); cs = ('#FF6FA8', '#FF6FA8', '#FF9F2E', '#FFD23E', '#3FE0B0', '#3FC8FF', '#3FC8FF')
        return stand(port('#7B45E0', fade('#1A0F4A', '#3B2090')) + [Part(capsule(((i - 3) * .19, -k, .24), ((i - 3) * .19, k, .24), .068), gl(c, .55)) for i, (k, c) in enumerate(zip(hs, cs))], -10, 14, pitch=20)
    if t == 9:
        sh = prism([(-.42, .4), (0, .52), (.42, .4), (.4, -.1), (.24, -.38), (0, -.56), (-.24, -.38), (-.4, -.1)], .1, .05); key = union(at(rot(cyl(.12, .1, .02), 90, 0, 0), 0, .1, 0), prism([(-.055, .1), (.055, .1), (.1, -.24), (-.1, -.24)], .1, .02))
        return stand(port('#15204A', fade('#0A1030', '#22357E'), glow=.4) + [Part(at(cut(sh, at(key, 0, 0, .12)), 0, .02, .26), mat('#F2BE55', rough=.25, metal=.5)), Part(at(key, 0, .02, .235), pl('#1A1230', .4))], -10, 14, pitch=20)
    st = lambda s, h: prism([(np.sin(i * np.pi / 5) * (s if i % 2 == 0 else s * .56), np.cos(i * np.pi / 5) * (s if i % 2 == 0 else s * .56)) for i in range(10)], h, .06)
    fat = lambda p: st(.52, .12)(p) - .07
    P = port('#EEF1FA', fade('#5B2BC8', '#FF7FC0'), fm=pl('#EEF1FA', .22)) + [Part(at(fat, 0, .06, .36), pl('#FFC22B', .3, glow=.3)), Part(union(*[at(ellipsoid(.05, .085, .04), s * .14, .13, .55) for s in (-1, 1)]), pl('#3A1E08', .2)), Part(at(rot(arc(.12, .03, 60), 180, 0, 0), 0, .05, .55), pl('#8A3312', .4)), Part(union(*[at(ellipsoid(.06, .04, .03), s * .27, .02, .54) for s in (-1, 1)]), pl('#FF7A4A', .5))]
    return stand(P + [Part(union(sparkle(-.62, .74, .3, .19), sparkle(.6, -.6, .4, .15)), gl('#FFF6D0', .9))], -10, 14, pitch=20)


# ---- bodies after the slider
@many('body', 6, 9)
def body(t):
    if t == 6:
        w, h = .54, .98; sheen = lambda u, v: np.where(((u + v * .8 > -.2) & (u + v * .8 < .25) | (u + v * .8 > .38) & (u + v * .8 < .5))[:, None], srgb('#5A6BB0'), ramp(v, '#0D1026', '#2A3466'))
        back = [Part(rrect(w, h, .13, .2, .07), pl('#8D5CF5', .35)), Part(at(rrect(w - .07, h - .07, .03, .16, .02), 0, 0, .12), pl('#4A2F9E', .5))]
        front = [Part(rrect(w, h, .05, .2, .03), pl('#12142A', .12, spec=1)), glass(sheen, w - .05, h - .24, .075, 0, .08, corner=.06, glow=.45), Part(at(rot(cyl(.085, .03, .02), 90, 0, 0), 0, -h + .1, .05), pl(AMBER, .3, glow=.2))]
        return stand(place(back, x=.12, z=-.26) + place(front, x=-.12, z=.26), -10, 24, pitch=18)
    if t == 7:
        w, h = .56, .98; al = mat('#C3CDDE', rough=.2, metal=.55)
        P = [Part(cut(rrect(w, h, .17, .22, .06), rrect(w - .1, h - .1, .5, .14, .03)), al), Part(at(rrect(w - .1, h - .1, .05, .14, .02), 0, 0, -.03), pl('#7B4BEA', .4)), Part(union(at(rrect(w - .1, .045, .09, .02, .02), 0, .42, 0), at(rrect(.045, .3, .09, .02, .02), .1, .68, 0)), al),
             Part(at(rrect(.36, .5, .05, .07, .03), 0, -.28, .03), pl('#5E37C8', .4)), Part(union(*[at(rrect(.03, .1, .06, .02, .02), w + .01, y, 0) for y in (.5, .22)]), pl('#8E9BB5', .3)), Part(each(ellipsoid(.05, .05, .03), [(sx * .38, y, .08) for sx in (-1, 1) for y in (.82, -.82)]), gold())]
        return stand(P, -10, 26, pitch=18)
    if t == 8:
        w, h = .56, 1.12
        def pic(u, v):
            c = ramp(v, '#FF7AB0', '#5B2BC8'); x, y = u * w, v * h
            for R, col in ((1.25, '#8D4CF5'), (.95, '#C04FE0'), (.66, '#FF6FA8'), (.38, '#FFB36B')): c = lay(c, np.hypot(x - .5, y + 1.0) < R, col)
            return c
        ar = [arrow(.26, .07, .17, .06)]
        P = [Part(rrect(w + .02, h + .02, .075, .24, .05), mat('#A47CFF', rough=.22, metal=.35)), glass(pic, w, h, .1, corner=.22, glow=.7, t=.03)]
        return stand(P + [Part(union(*[at(rot(ar[0], 0, 0, a), x, y, .16) for a, x, y in ((45, .16, .72), (225, -.16, -.72))]), pl('#FFFFFF', .3, glow=.5))], -10, 18, pitch=18)
    w, h = .44, .62
    def pic(top):
        def f(u, v):
            y = (v + 1) / 2 + (1 if top else 0) - 1; x = u * w; c = ramp(y, '#FF8A5A', '#5B2BC8'); c = lay(c, np.hypot(x, y * 1.05) < .34, '#FFE07A'); return lay(c, y < -.16 + .1 * np.sin(x * 6), '#2FB8C0')
        return f
    half = lambda top: [Part(rrect(w + .03, h + .02, .06, .17, .04), mat('#8D5CF5', rough=.25, metal=.3)), glass(pic(top), w - .02, h - .01, .085, corner=.13, glow=.65, t=.03)]
    up = place(place(half(True), y=h + .02), rx=-8); lo = place(place(half(False), y=-h - .02), rx=-62)
    hinge = Part(rot(cyl(.085, w + .05, .03), 0, 0, 90), mat('#F2BE55', rough=.22, metal=.6))
    return place(up + lo + [Part(at(hinge.f, 0, 0, -.04), hinge.m)], ry=20), dict(OBJ, pitch=24)


# ---- extras: one object each, all seen by the same camera
EX = dict(OBJ, pitch=26)
@art
def extra_torch():
    q = lambda f: rot(f, 0, 0, -90); P = [Part(at(q(cyl(.2, .42, .06)), -.5, 0, 0), pl('#FFB02E', .35)), Part(at(q(cone(.2, .36, .17, .04)), .04, 0, 0), pl('#2B303B', .35)), Part(at(q(cyl(.37, .07, .04)), .24, 0, 0), silver()), Part(at(rbox((.12, .05, .08), .04), -.42, .2, 0), pl('#FF4F45', .35)), Part(at(q(cyl(.3, .05, .03)), .31, 0, 0), gl('#FFF1B0', .95)), Part(union(*[capsule((.56, .3 * i, 0), (1.05 - .06 * abs(i), .56 * i, 0), .085) for i in (-1, 0, 1)]), gl('#FFD23E', .8)), Part(at(q(cyl(.21, .05, .03)), -.92, 0, 0), pl('#2B303B', .35))]
    return place(P, rz=16, ry=-6), dict(EX, pitch=20)
@art
def extra_music():
    c = pl('#FF4FA0', .3); hd = lambda x: at(rot(ellipsoid(.27, .2, .17), 0, 0, 24), x, -.62, 0)
    P = [Part(union(hd(-.42), hd(.38), capsule((-.2, -.56, 0), (-.2, .52, 0), .075), capsule((.6, -.56, 0), (.6, .68, 0), .075), prism([(-.27, .38), (.67, .56), (.67, .84), (-.27, .66)], .09, .04)), c)]
    return place(P, ry=12), dict(EX, pitch=18)
@art
def extra_loud():
    q = lambda f: rot(f, 0, 0, -90); P = [Part(at(q(cut(cone(.16, .62, .4, .05), at(cone(.06, .54, .4, .03), 0, .1, 0))), .2, .1, 0), pl('#FF7A2E', .35)), Part(at(q(torus(.6, .06)), .58, .1, 0), pl('#FFE3BC', .35)), Part(at(rbox((.2, .3, .3), .09), -.36, .1, 0), pl('#3A4056', .4)), Part(at(sphere(.17), .22, .1, 0), gl('#FFC23E', .4)), Part(at(rbox((.42, .07, .3), .05), -.2, -.56, 0), pl('#3A4056', .4)), Part(at(rbox((.1, .2, .12), .05), -.28, -.34, 0), silver())]
    return place(P, ry=-24), dict(EX, pitch=20)
@art
def extra_card():
    c = prism([(-.42, -.6), (.42, -.6), (.42, .6), (-.16, .6), (-.42, .34)], .07, .03); body = [Part(c, pl('#2F7DF5', .35)), Part(at(rep(rrect(.055, .13, .03, .02, .015), 4, 1, .155, 1), .1, .42, .07), gold()), Part(at(rrect(.3, .24, .02, .05, .01), 0, -.14, .075), pl('#EAF2FF', .4)), Part(at(rrect(.2, .045, .02, .03, .01), -.04, -.08, .1), pl('#FF9F2E', .4))]
    slot = [Part(at(cut(rbox((.66, .2, .36), .08), at(rbox((.5, .3, .13), .03), 0, .16, 0)), 0, -.66, 0), pl('#4A5274', .4)), Part(at(rbox((.68, .035, .38), .03), 0, -.76, 0), gold())]
    return place(place(body, y=.16) + slot, ry=8), dict(EX, pitch=22)
@art
def extra_flash():
    P = [Part(rbox((.62, .16, .62), .1), pl('#3A4056', .4)), Part(at(rbox((.42, .06, .42), .06), 0, .17, 0), mat('#DDE4F0', rough=.2, metal=.4)), Part(at(ellipsoid(.3, .1, .3), 0, .22, 0), gl('#FFE98A', .8)), Part(at(face_cam(union(prism(star(4, .74, .15), .07, .03), prism([(x * .7 + y * .7, y * .7 - x * .7) for x, y in star(4, .46, .15)], .07, .03)), 32, 26), 0, .78, 0), gl('#FFF6CC', .95)), Part(at(sphere(.19), .0, .78, .06), gl('#FFFFFF', 1.))]
    return P, dict(EX)
@art
def extra_way():
    def mp(p, N, c):
        x, z = p[:, 0], p[:, 2]; o = np.broadcast_to(srgb('#8FE07A'), p.shape).copy(); o = lay(o, x + z * .4 > .36, '#4FB8F0'); return lay(o, np.abs(z - .16 * np.sin(x * 4) - .1) < .07, '#FFF3DC')
    fold = lambda f: (lambda p: f(np.stack([p[:, 0], p[:, 1] - .13 * np.abs(((p[:, 0] / .52 + .5) % 2) - 1) + .06, p[:, 2]], -1)) * .85)
    drop = smooth(.1, at(sphere(.36), 0, .78, 0), at(cone(.03, .3, .34, .02), 0, .36, 0))
    return [Part(at(fold(rbox((.8, .045, .56), .03)), 0, -.14, 0), pl('#8FE07A', .55, paint=mp)), Part(drop, pl('#FF4038', .28)), Part(at(face_cam(rot(cyl(.16, .1, .03), 90, 0, 0), 32, 18), .15, .87, .25), pl('#FFFFFF', .3, glow=.2))], dict(EX, pitch=24)
@art
def extra_front():
    top = cut(rrect(.78, .6, .14, .24, .06), at(rbox((2, .5, 1), .02), 0, -.72, 0)); P = [Part(top, pl('#8FA2C8', .3, metal=.2)), Part(at(cut(rrect(.7, .52, .03, .2, .02), at(rbox((2, .5, 1), .02), 0, -.7, 0)), 0, 0, .13), pl('#0E1024', .12, spec=1)), Part(at(rrect(.7, .035, .02, .02, .01), 0, -.19, .15), gl('#3FC8FF', .7))]
    eye = [Part(at(q.f, 0, 0, 0), q.m) for q in lens(.29, .1, pl('#22264A', .3), mat('#FFC23E', rough=.22, metal=.5), '#19C2B4', mid='#0E6A80')]
    return stand(P + place(eye, x=0, y=.19, z=.14, rx=90) + [Part(capsule((-.13, .49, .16), (.13, .49, .16), .03), pl('#5A6480', .4))], -12, 14, pitch=20)
@art
def extra_finger():
    def print_(p, N, c):
        x, z = p[:, 0] - F(.02), p[:, 2] - F(.08); r = np.hypot(x * 1.25, np.where(z < 0, z * .8, z * 1.05)); n = np.floor(r / .115); k = np.abs(r / .115 % 1 - .5) < .27; w = np.arctan2(z, x); gap = np.abs(np.angle(np.exp(1j * (w - n * 1.9 - .6)))) < .2
        return lay(np.broadcast_to(c, p.shape), k & ~gap & (r < .56) & (N[:, 1] > .5), '#3FF0D8')
    return [Part(cyl(.78, .14, .08), mat('#C9D3E6', rough=.22, metal=.5)), Part(at(smooth(.04, cyl(.6, .06, .04), ellipsoid(.56, .12, .56)), 0, .15, 0), pl('#151A3A', .3, glow=.25, paint=print_)), Part(at(torus(.66, .035), 0, .15, 0), gl('#2FD3C0', .6)), Part(union(*[at(rbox((.08, .04, .14), .02), s * .25, -.09, .82) for s in (-1, 0, 1)]), gold())], dict(FLAT, pitch=46)
@art
def extra_pay():
    c = [Part(rot(coin(.56, .09), 90, 0, 0), mat('#FFC23E', rough=.28, metal=.4)), Part(at(rot(cyl(.45, .03, .01), 90, 0, 0), 0, 0, .062), pl('#E8871A', .4)), Part(union(rot(torus(.46, .05), 90, 0, 0), at(rot(rot(torus(.46, .05), 90, 0, 0), 0, 0, 0), 0, 0, .06)), pl('#FFE07A', .3)), Part(at(prism(star(5, .27, .13), .08, .04), 0, 0, .1), pl('#FFE98A', .3, glow=.2))]; w = union(*[rot(arc(r, .065, 42), 0, 0, -90) for r in (.68, .92, 1.16)])
    return place(c, x=-.35) + [Part(at(w, -.35, 0, 0), gl('#22E0CC', .5))], dict(EX, pitch=16, yaw=22, ground=None)
@art
def extra_seal():
    out = [(-.66, .56), (0, .78), (.66, .56), (.64, -.1), (.4, -.56), (0, -.84), (-.4, -.56), (-.64, -.1)]; sh = lambda k, h: prism([(x * k, y * k) for x, y in out], h, .05); drop = smooth(.12, at(sphere(.27), 0, -.14, 0), capsule((0, 0, 0), (0, .38, 0), .18, .03))
    return place([Part(sh(1, .13), mat('#C3CDDE', rough=.25, metal=.4)), Part(at(sh(.83, .08), 0, 0, .1), pl('#1F5FE0', .35)), Part(at(drop, 0, 0, .24), pl('#5CD8FF', .1, spec=1, glow=.35)), Part(at(ellipsoid(.045, .09, .03), -.1, -.08, .49), gl('#FFFFFF', .9))], rx=-6, ry=14), dict(EX, pitch=16, yaw=24)
@art
def extra_air():
    turns = union(*[torus(r, .052) for r in (.26, .4, .54, .68)])
    return [Part(cyl(.84, .1, .06), pl('#2A3052', .4)), Part(at(turns, 0, .12, 0), mat('#F08A3C', rough=.22, metal=.5)), Part(at(cyl(.14, .05, .03), 0, .12, 0), gl('#3FE0FF', .6)), Part(at(face_cam(bolt(1.35, .07, .03), 30, 40), 0, .62, 0), gl('#5CF08A', .55)), Part(union(*[capsule((.1 * s + .1, .02, .72), (.1 * s + .1, -.02, 1.02), .05) for s in (-1, 1)]), gold())], dict(FLAT, pitch=40)
@art
def extra_face():
    P = [Part(rrect(.7, .82, .13, .24, .07), pl('#5B2BC8', .35)), Part(at(rrect(.6, .72, .03, .18, .02), 0, 0, .12), pl('#150E38', .15, spec=1))]
    def oval(p): q = p * V(1.2, 1, 1); return (np.hypot(np.abs(np.hypot(q[:, 0], q[:, 1]) - .52), p[:, 2]) - .05) * .8
    f = union(at(oval, 0, .02, .19), *[at(ellipsoid(.055, .085, .05), s * .16, .13, .19) for s in (-1, 1)], tube([(.03, .08, .19), (-.03, -.08, .19), (.04, -.1, .19)], .03), at(rot(arc(.17, .04, 52), 180, 0, 0), 0, -.12, .19))
    return stand(P + [Part(f, gl('#4CF5C8', .75)), Part(each(sphere(.045), [(-.26, .58, .17), (0, .62, .17), (.26, .58, .17)]), gl('#FF6FA8', .7))], -10, 12, pitch=18)
@art
def extra_big():
    q = lambda f: rot(f, 0, 0, -90); one = [Part(q(cut(cone(.14, .46, .28, .05), at(cone(.05, .39, .28, .03), 0, .08, 0))), pl('#FF4F8A', .35)), Part(at(q(torus(.45, .05)), .27, 0, 0), pl('#FFE3BC', .35)), Part(at(sphere(.13), .06, 0, 0), gl('#FFC23E', .5))]
    box_ = [Part(at(rbox((.34, .3, .28), .1), 0, 0, 0), pl('#3A2A80', .35)), Part(at(rrect(.18, .045, .03, .04, .02), 0, .06, .28), gl('#3FE0FF', .7))]
    return place(box_ + place(one, x=.42, z=.1, ry=-42) + place(one, x=-.42, z=.1, ry=222) + [Part(union(at(rot(arc(.62, .055, 30), 0, 0, 0), 0, .1, 0), at(rot(arc(.86, .055, 30), 0, 0, 0), 0, .1, 0)), gl('#22E0CC', .5))], ry=30), dict(EX, pitch=18, yaw=30)
@art
def extra_sky():
    bowl = cut(at(sphere(.66), 0, 0, 0), at(sphere(.6), 0, .06, 0), at(rbox((2, 1, 2), .02), 0, .82, 0)); D = [Part(bowl, pl('#E9EDF8', .3)), Part(at(torus(.63, .05), 0, -.17, 0), pl('#2F7DF5', .35)), Part(capsule((0, -.6, 0), (0, .12, 0), .045), silver()), Part(at(sphere(.12), 0, .16, 0), gl('#FF7A4F', .6))]
    base = [Part(union(at(cone(.42, .16, .16, .05), 0, -.82, 0), at(cyl(.46, .06, .04), 0, -.98, 0)), pl('#3A4A80', .4))]
    return place(D, x=0, y=.0, rx=14, rz=-38) + base + [Part(at(face_cam(prism(star(5, .3, .13), .07, .04), 32, 20), .86, .86, 0), gl('#FFD23E', .8)), Part(each(sphere(.05), [(.46, .5, .06), (.62, .64, .04)]), gl('#FFF1B8', .9))], dict(EX, pitch=20)
@art
def extra_magnet():
    seg = [(-90 + i * 45) for i in range(8)]; R = .62
    ringf = cut(cyl(.8, .14, .05), cyl(.46, .5, .04)); red = inter(ringf, at(rbox((1, 1, 1), .01), -1.0, 0, 0)); st = inter(ringf, at(rbox((1, 1, 1), .01), 1.0, 0, 0))
    pull = union(*[at(rot(face_cam(rot(arrow(.42, .085, .2, .07), 0, 0, -90), 30, 40), 0, 0, 0), x, 1.0, z) for x, z in ((-.55, .32), (.55, -.32))])
    return [Part(red, pl('#FF3F45', .3)), Part(st, mat('#DDE4F0', rough=.2, metal=.4)), Part(pull, gl('#FFD23E', .6)), Part(at(cyl(.3, .05, .03), 0, -.06, 0), pl('#3A2A80', .4))], dict(FLAT, pitch=40)


# ---- shapes: touch and fold, in the colours of the keypad tiles
@art
def input_touch():
    pic = lambda u, v: lay(ramp(v, '#0C1830', '#1C3C5C'), np.hypot(u * .58, v * .9 - .12) < .27, '#FFB02E')
    P = [Part(rrect(.66, .98, .1, .2, .06), pl('#2D5B7A', .45)), Part(at(rrect(.6, .92, .03, .16, .02), 0, 0, .09), pl('#0E1A2A', .15)), glass(pic, .56, .88, .13, corner=.12, glow=.45, t=.03)]
    return stand(P + place(glove('tap', col=CREAM, cuff=AMBER), x=.02, y=.11, z=.24, ry=-20, rx=30, s=.7), -32, 12)
@art
def input_fold():
    half = lambda: [Part(rrect(.66, .46, .08, .12, .05), pl('#2D5B7A', .45)), Part(at(rrect(.59, .39, .03, .08, .02), 0, 0, .075), pl('#0E1A2A', .15)), glass(fade('#1E6E86', '#3FC8D8'), .55, .35, .115, corner=.06, glow=.45, t=.03)]
    kn = lambda x, w: at(rot(cyl(.1, w, .03), 0, 0, 90), x, 0, 0)
    ar = lambda s: rot(arc(1.02, .05, 16), 0, 0, 0)
    return place(place(place(half(), y=.56), rx=-28) + place(place(half(), y=-.56), rx=-62) + [Part(kn(0, .3), mat('#F2BE55', rough=.25, metal=.6)), Part(union(kn(-.48, .16), kn(.48, .16)), silver())], ry=-26), dict(OBJ, pitch=28)
@art
def board_hinge():
    pt = lambda p, N, c: np.where((((p[:, 0] + p[:, 1]) / F(.5)) % 1 < .5)[:, None], srgb('#FFB02E'), srgb('#2A2440'))
    P = [Part(rrect(3.94, .4, .1, .12, .05), mat('#8C96AC', rough=.28, metal=.5)), Part(at(rrect(3.62, .22, .06, .08, .03), 0, 0, .09), pl('#FFB02E', .45, paint=pt)), Part(union(*[at(Z(cyl(.1, .06, .03)), s * 3.77, 0, .1) for s in (-1, 1)]), gold()), Part(union(*[at(rrect(.07, .47, .07, .03, .03), x, 0, .12) for x in (-1.85, 0, 1.85)]), silver())]
    return place(P, rx=-90), dict(TOP, w=512, h=64, autofit=False, zoom=.5)


# ---- the cameras of wide boards, from above: two and three lenses, one cell each, in a column because the bench
# shows the board on its side
def eye_row(n, cs, plate, rim):
    P = [Part(at(rbox((n * 1.0 - .06, .1, .94), .3), 0, 0, 0), plate), Part(at(cut(rbox((n * 1.0 - .02, .06, .98), .32), rbox((n * 1.0 - .12, .3, .88), .26)), 0, .05, 0), rim)]
    for i, (g, m) in enumerate(cs): P += lens(.72, .3, pl('#1D2030', .3), rim, g, x=(i - (n - 1) / 2) * 2, y=.08, mid=m)
    return P
@art
def board_camera_2(): return place(eye_row(2, (('#2F9BFF', '#1C46D0'), ('#C04FE0', '#5A1FA0')), pl('#D9DEEE', .3), silver()), ry=90), dict(TOP, w=192, h=384, autofit=False, zoom=1.03)
@art
def board_camera_3(): return place(eye_row(3, (('#2F9BFF', '#1C46D0'), ('#19C2B4', '#0E6A80'), ('#C04FE0', '#5A1FA0')), pl('#2B3350', .25), mat('#F2BE55', rough=.22, metal=.6)), ry=90), dict(TOP, w=160, h=480, autofit=False, zoom=1.03)
@art
def board_air():
    def oval(k): return lambda p: np.hypot(np.hypot(np.maximum(np.abs(p[:, 0]) - 1.0, 0), p[:, 2]) - k, p[:, 1]) - .06
    return [Part(rbox((1.92, .1, .92), .4), pl('#2A3052', .4)), Part(at(union(*[oval(k) for k in (.34, .52, .7)]), 0, .1, 0), mat('#F08A3C', rough=.22, metal=.5)), Part(at(rot(lie(bolt(.95, .06, .02)), 0, 0, 0), 0, .12, 0), gl('#5CF08A', .55))], dict(TOP, w=384, h=192, autofit=False, zoom=1.03)


# ---- the two new rivals
@art
def phone_corvane():
    w, h = .5, 1.02; sheen = lambda u, v: np.where((np.abs(u * .4 + .1 - .28 * v ** 2) < .06 + .05 * (1 - v ** 2))[:, None], srgb('#2F6BFF'), np.where((np.abs(u * .4 - .22 - .2 * v ** 2) < .035 + .04 * (1 - v ** 2))[:, None], srgb('#1FA8E8'), ramp(v, '#0A1540', '#1B3486')))
    lip = inter(rrect(w + .015, h + .015, .15, .13, .05), at(rrect(2, .5, 2, .02, .01), 0, -h - .15, 0))
    return stand([Part(rrect(w, h, .1, .13, .05), mat('#15307E', rough=.22, metal=.2)), Part(at(rrect(w - .035, h - .035, .03, .1, .02), 0, 0, .09), pl('#070B20', .1, spec=1)), glass(sheen, w - .07, h - .24, .13, 0, .15, corner=.05, glow=.5, t=.03), Part(lip, mat('#2A55D8', rough=.25, metal=.3)),
                  Part(at(rot(torus(.105, .035), 90, 0, 0), 0, -h + .17, .15), silver()), Part(at(Z(cyl(.085, .04, .02)), 0, -h + .17, .15), gl('#5CC8FF', .6))], pitch=20)
@art
def phone_zhurav():
    w, h = .68, 1.12
    def pic(u, v):
        c = ramp(v, '#0E6A3C', '#B8F55A'); x, y = u * w, v * h
        for i, (a, b) in enumerate(((-.42, -.5), (0, -.15), (.42, .2))): c = lay(c, (np.abs(x - a) < .19) & (y < b), ('#2FD37A', '#5CF08A', '#EFFFC8')[i])
        return c
    return stand([Part(rrect(w, h, .16, .3, .09), pl('#3FC82E', .3)), Part(at(rrect(w - .05, h - .05, .03, .25, .02), 0, 0, .14), pl('#0B1E12', .15)), glass(pic, w - .09, h - .12, .18, corner=.2, glow=.6, t=.03), Part(union(*[at(rrect(.035, k, .06, .03, .02), w + .02, y, 0) for y, k in ((.5, .17), (.12, .1))]), pl('#1E7A1C', .4))], pitch=20)


EXTRA = ('board_camera_2', 'board_camera_3', 'board_air')     # not in the list of DEPTH section 9: wide parts for the bench
def make(a):
    name, out, draft = a; t = time.time(); parts, kw = ART[name](); w, h = kw.pop('w', 256), kw.pop('h', 256); ss = 2
    if draft: w, h, ss = w * 5 // 8, h * 5 // 8, 1
    path = os.path.join(out, name + '.png'); picture(parts, path, w, h, ss, **kw); return name, os.path.getsize(path), time.time() - t


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('names', nargs='*'); ap.add_argument('--draft', action='store_true'); ap.add_argument('--out', default=OUT); ap.add_argument('--jobs', type=int, default=4); ap.add_argument('--list', action='store_true'); o = ap.parse_args()
    todo = [n for n in ART if not o.names or n in o.names or any(q.endswith('_') and n.startswith(q) for q in o.names)]
    if o.list: print(*todo, sep='\n'); sys.exit()
    if not todo: sys.exit('no such picture')
    os.makedirs(o.out, exist_ok=True); failed = 0
    with ProcessPoolExecutor(max(1, min(o.jobs, 4))) as ex:
        for n, f in [(n, ex.submit(make, (n, o.out, o.draft))) for n in todo]:
            try: print('%-18s %6d bytes %5.1f s' % f.result(), flush=True)
            except Exception as e: failed += 1; print(n, 'FAILED', repr(e), flush=True)
    sys.exit(1 if failed else 0)
