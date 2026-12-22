"""The shared pocket phone for every Solderline picture, plus a few shape helpers.

    from common_phone import phone, place, SCREENS
    parts = phone(body='#3E8BFF', screen='sun')                 # stands upright in XY, front = +Z, centred
    parts = place(parts, x=.2, y=.1, rx=-12, ry=20, s=.6)       # move, turn (degrees), scale a whole group

phone(): w, h, t are HALF sizes. body, accent, key: colours. screen: a name in SCREENS, a paint function or None.
keys: 'full' (3 x 4), 'compact' (3 x 3 wide), 'none'. bumper: colour of thick corner guards or None.
"""
import numpy as np
from sdf import *
from sdf import Mat

F = np.float32


# ---- shapes
def rrect(w, h, t, corner=.12, e=.04):
    """Rounded rectangle slab in XY: half sizes w, h, half depth t, corner radius, edge rounding e."""
    c = min(corner, w, h) ; e = min(e, t * .98, c)
    def f(p):
        x = np.abs(p[:, 0]) - w + c; y = np.abs(p[:, 1]) - h + c
        d2 = np.hypot(np.maximum(x, 0), np.maximum(y, 0)) + np.minimum(np.maximum(x, y), 0) - c
        a = np.stack([d2 + e, np.abs(p[:, 2]) - t + e], -1)
        return np.minimum(a.max(-1), 0) + np.sqrt((np.maximum(a, 0) ** 2).sum(-1)) - e
    return f
def rep(f, nx, ny, sx, sy):
    """nx x ny copies in XY, spaced sx, sy, centred. Costs one copy."""
    ax, ay = (nx - 1) / 2, (ny - 1) / 2
    def g(p):
        q = p.copy()
        q[:, 0] -= (np.clip(np.round(p[:, 0] / sx + ax), 0, nx - 1) - ax) * F(sx)
        q[:, 1] -= (np.clip(np.round(p[:, 1] / sy + ay), 0, ny - 1) - ay) * F(sy)
        return f(q)
    return g
def near(f, c, r):
    """Speed-up: outside the ball (c, r), which must hold the whole shape, use the distance to the ball."""
    c = V(*c)
    def g(p):
        b = np.sqrt(((p - c) ** 2).sum(-1)) - F(r); d = b + F(.05); k = b < .1
        if k.any(): d[k] = f(p[k])
        return d
    return g
def lie(f): """Turn an XY slab so that its front looks up (+Y)."""; return rot(f, -90, 0, 0)
def star(n=4, r=.2, r2=.07): return [((r if i % 2 == 0 else r2) * np.sin(i * np.pi / n), (r if i % 2 == 0 else r2) * np.cos(i * np.pi / n)) for i in range(2 * n)]
BOLT = [(.08, .34), (-.2, -.04), (-.02, -.04), (-.08, -.34), (.2, .06), (.02, .06)]
def bolt(s=1., h=.03, e=.012): return prism([(x * s, y * s) for x, y in BOLT], h, e)
def arrow(L=.3, w=.07, head=.17, h=.05):
    """Fat arrow in XY from the origin towards +X, length L."""
    n = L - head * .95; return prism([(0, -w), (n, -w), (n, -head), (L, 0), (n, head), (n, w), (0, w)], h, .025)


# ---- groups
def place(parts, x=0, y=0, z=0, rx=0, ry=0, rz=0, s=1.):
    """Scale, then rotate (X, Y, Z order, degrees), then move a list of Parts. Painted materials move along."""
    a, b, c = np.radians([rx, ry, rz])
    X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]]); Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]]); M = (Z @ Y @ X).astype(F); o = V(x, y, z); s = F(s)
    def shape(f): return lambda p: f((p - o) @ M / s) * s
    def paint(m):
        if m.paint is None: return m
        n = Mat.__new__(Mat); n.__dict__.update(m.__dict__); g = m.paint; n.paint = lambda p, N, col: g((p - o) @ M / s, N @ M, col); return n
    return [Part(shape(q.f), paint(q.m)) for q in parts]


# ---- screen pictures: f(u, v) with u, v in -1..1 -> linear rgb
def _fill(u, c): return np.broadcast_to(srgb(c), (len(u), 3)).copy()
def _pix(u, v, rows, on, off):
    H, W = len(rows), len(rows[0]); i = np.clip(((1 - v) / 2 * H).astype(int), 0, H - 1); j = np.clip(((u + 1) / 2 * W).astype(int), 0, W - 1)
    g = np.array([[ch == '#' for ch in r] for r in rows]); return np.where(g[i, j][:, None], srgb(on), srgb(off))
SMILE = ['...........', '...##.##...', '...##.##...', '...........', '..#.....#..', '..##...##..', '...#####...', '...........']
def scr_smile(u, v): return _pix(u, v, SMILE, '#1E3A2C', '#9DBE86')
def scr_steps(u, v):
    c = _fill(u, '#B4C0A6'); n = 4; j = np.clip(((u + .86) / 1.72 * n).astype(int), 0, n - 1); top = -.78 + (j + 1) * .39; k = (np.abs(u) < .86) & (v > -.78) & (v < top)
    sh = np.stack([srgb(x) for x in ('#8C9A84', '#647265', '#3D4C47', '#152021')]); gap = np.abs(((u + .86) / 1.72 * n) % 1 - .5) < .45; c[k & gap] = sh[j[k & gap]]; return c
def scr_stripes(u, v):
    cs = np.stack([srgb(x) for x in ('#EE6F88', '#F7A44E', '#F2D95C', '#63CB78', '#4FA6E8', '#9C76E6')]); return cs[np.clip(((u * .9 + v * .32 + 1.22) / 2.44 * 6).astype(int), 0, 5)]
def scr_sun(u, v):
    t = np.clip((v + .2) / 1.2, 0, 1)[:, None]; c = srgb('#FFD27A') * (1 - t) + srgb('#2F9BFF') * t; r = np.hypot((u - .3) * 1.15, v - .18)
    c = np.where((r < .44)[:, None], srgb('#FFE07A'), c); c = np.where((r < .34)[:, None], srgb('#FF8A2B'), c)
    c = np.where((v < -.12 + .3 * np.cos((u - .75) * 2.1))[:, None] & (v < .1)[:, None], srgb('#2BA86A'), c); c = np.where((v < -.38 + .34 * np.cos((u + .6) * 1.9))[:, None], srgb('#8BE04A'), c); return c
def scr_fish(u, v):
    t = ((v + 1) / 2)[:, None]; c = srgb('#0A2A8A') * (1 - t) + srgb('#12B9E8') * t
    ray = np.clip(np.sin((u * 1.4 + v * .8) * 7) * .5, 0, 1) * np.clip(v + .3, 0, 1); c = c + ray[:, None] * srgb('#7FE8FF') * .35
    x, y = u + .1, v - .05; body = (x / .56) ** 2 + (y / .46) ** 2; tail = (x > .4) & (x < .86) & (np.abs(y) < (x - .32) * .95)
    fin = (y > .3) & (y < .74 - (x - .02) ** 2 * 3) & (x > -.32) & (x < .3)
    c = np.where((tail | fin)[:, None], srgb('#FF4FA0'), c); c = np.where((body < 1)[:, None], srgb('#FF9A1F'), c); band = (np.abs(x + .13 + y * y * .4) < .075) | (np.abs(x - .2 + y * y * .4) < .065)
    c = np.where(((body < 1) & band)[:, None], srgb('#FFF6DC'), c); sc = (body < .93) & (x > -.02) & ~band & (np.hypot((x * 9 % 1) - .5, (y * 9 % 1) - .5) < .2); c = np.where(sc[:, None], srgb('#FFD85A'), c)
    e = np.hypot(x + .34, y - .1); c = np.where((e < .11)[:, None], srgb('#FFFFFF'), c); c = np.where((e < .062)[:, None], srgb('#14122B'), c)
    for bx, by, br in ((-.78, .3, .08), (-.68, .62, .055), (-.84, -.05, .05)): c = np.where((np.abs(np.hypot(u - bx, v - by) - br) < .022)[:, None], srgb('#D8F8FF'), c)
    w = (v < -.72 + .1 * np.sin(u * 9)) ; c = np.where(w[:, None], srgb('#F6C65A'), c)
    for px, s in ((-.62, 1), (.72, -1)): c = np.where(((np.abs(u - px - .05 * s * np.sin(v * 11)) < .05) & (v < -.2))[:, None], srgb('#36E08C'), c)
    return c
def scr_home(u, v):
    """A friendly home picture: sky, a hill and two round dots, no text."""
    c = np.where((v < -.35 + .25 * np.cos(u * 2))[:, None], srgb('#3FD08A'), srgb('#6FD3FF')); r = np.hypot(u + .35, v - .35); return np.where((r < .26)[:, None], srgb('#FFF3B0'), c)
def scr_plain(u, v): return _fill(u, '#8DB87E')
def scr_mint(u, v): return _fill(u, '#8FDCA2')
def scr_off(u, v): return _fill(u, '#1B2430')
SCREENS = dict(smile=scr_smile, steps=scr_steps, stripes=scr_stripes, sun=scr_sun, fish=scr_fish, home=scr_home, plain=scr_plain, mint=scr_mint, off=scr_off)


def glass(picture, w, h, z, x=0, y=0, corner=.04, glow=.5, t=.02):
    """A lit screen slab: half sizes w, h, front at z."""
    g = SCREENS[picture] if isinstance(picture, str) else picture
    if picture == 'off': glow = 0
    m = mat('#FFFFFF', rough=.12, glow=glow, spec=1, paint=lambda p, N, col: g((p[:, 0] - F(x)) / F(w), (p[:, 1] - F(y)) / F(h)).astype(F))
    return Part(at(rrect(w, h, t, corner, .012), x, y, z - t), m)


def phone(w=.46, h=.92, t=.17, body='#3E8BFF', accent='#20305A', key='#EBD6AC', screen='home', keys='full', antenna=True,
          corner=.17, e=.07, bumper=None, nav='#FFB02E', bezel=True, scr=(.75, .29), rough=.38, metal=0., glow=.5, ears=True):
    z = t; P = []; shell = rrect(w, h, t, corner, e)
    fs = [shell]
    if antenna: fs.append(at(cyl(.085, .16, .05), w * .55, h + .08, 0))
    P.append(Part(union(*fs), mat(body, rough=rough, metal=metal)))
    if antenna: P.append(Part(at(cyl(.07, .05, .04), w * .55, h + .25, 0), mat(accent, rough=.5)))
    sw, sh = w * scr[0], h * scr[1]; sy = h * .92 - sh - w * .3
    if keys == 'none': sy = 0
    if bezel: P.append(Part(at(rrect(sw + .06, sh + .06, .035, .1, .025), 0, sy, z), mat(accent, rough=.3)))
    if screen is not None: P.append(glass(screen, sw, sh, z + .05, 0, sy, glow=glow))
    if ears and h - (sy + sh) > .13: P.append(Part(capsule((-w * .25, sy + sh + .115, z), (w * .25, sy + sh + .115, z), .024), mat(accent, rough=.6)))
    bottom, top = -h * .9, sy - sh - .1
    if keys != 'none':
        nr = .1 if keys == 'full' else .085; ny = top - nr
        P.append(Part(at(rot(cyl(nr, .04, .03), 90, 0, 0), 0, ny, z + .02), mat(nav, rough=.3)))
        P.append(Part(union(*[at(rrect(w * .2, .042, .03, .04, .02), s * w * .56, ny, z + .01) for s in (-1, 1)]), mat(key, rough=.45)))
        rows = 4 if keys == 'full' else 3; y1 = ny - nr - .045; sy2 = (y1 - bottom) / rows; sx = w * 1.62 / 3
        P.append(Part(at(rep(rrect(sx * .41, sy2 * .38, .045, min(.05, sy2 * .3), .025), 3, rows, sx, sy2), 0, (y1 + bottom) / 2, z + .012), mat(key, rough=.42)))
    if bumper:
        big = rrect(w + .05, h + .05, t + .035, corner + .04, .05); hole = at(rbox((w * 2, h * .62, 1), .1), 0, 0, 0); hole2 = rbox((w * .62, h * 2, 1), .1); mid = rrect(w * .93, h * .945, 1, corner, .02)
        P.append(Part(cut(big, hole, hole2, mid), mat(bumper, rough=.7)))
    return P
