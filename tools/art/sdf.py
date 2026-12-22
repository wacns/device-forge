"""A small ray marcher (numpy only) for Solderline's art: soft, toy-like 3D objects drawn from code.

A scene is a list of Part(distance function, material). Units: the object should fit in a ball of radius 1
around the origin, Y up, the camera looks from the front right and slightly above.

    from sdf import *
    parts = [Part(rbox((.7, .12, .7), .06), mat('#2B303B', rough=.35))]
    render(parts, 'chip.png', size=256)
"""
from __future__ import annotations
import numpy as np
from PIL import Image, ImageFilter

F = np.float32


def V(*a): return np.array(a, F)
def srgb(h):
    h = h.lstrip('#'); c = np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)], F)
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype(F)


# ---- shapes: each returns f(p) for p of shape (n, 3)
def length(q): return np.sqrt((q * q).sum(-1))
def sphere(r): return lambda p: length(p) - r
def ellipsoid(rx, ry, rz):
    R = V(rx, ry, rz)
    def f(p):
        k0 = length(p / R); k1 = length(p / (R * R)); return k0 * (k0 - 1) / np.maximum(k1, 1e-6)
    return f
def rbox(half, r=.04):
    h = V(*half) - r
    def f(p):
        q = np.abs(p) - h
        return length(np.maximum(q, 0)) + np.minimum(q.max(-1), 0) - r
    return f
def cyl(r, h, e=.02):
    """Upright cylinder: radius r, half height h, edge rounding e."""
    def f(p):
        d = np.stack([np.hypot(p[:, 0], p[:, 2]) - r + e, np.abs(p[:, 1]) - h + e], -1)
        return np.minimum(d.max(-1), 0) + length(np.maximum(d, 0)) - e
    return f
def cone(r1, r2, h, e=.02):
    """Upright capped cone, bottom radius r1, top radius r2, half height h (approximate distance)."""
    s = 1 / np.sqrt(1 + ((r1 - r2) / (2 * h)) ** 2)
    def f(p):
        t = np.clip((p[:, 1] + h) / (2 * h), 0, 1); rad = r1 + (r2 - r1) * t
        d = np.stack([(np.hypot(p[:, 0], p[:, 2]) - rad) * s + e, np.abs(p[:, 1]) - h + e], -1)
        return np.minimum(d.max(-1), 0) + length(np.maximum(d, 0)) - e
    return f
def torus(R, r): return lambda p: np.hypot(np.hypot(p[:, 0], p[:, 2]) - R, p[:, 1]) - r
def capsule(a, b, r, r2=None):
    a, b = V(*a), V(*b); ba = b - a; bb = float(ba @ ba); r2 = r if r2 is None else r2
    def f(p):
        h = np.clip(((p - a) @ ba) / bb, 0, 1); return length(p - a - h[:, None] * ba) - (r + (r2 - r) * h)
    return f
def tube(pts, r): return union(*[capsule(a, b, r) for a, b in zip(pts, pts[1:])])
def arc(R, r, half_deg):
    """Ring segment in the XY plane, opening upward, centred on +Y."""
    sa, ca = np.sin(np.radians(half_deg)), np.cos(np.radians(half_deg))
    def f(p):
        x = np.abs(p[:, 0]); y = p[:, 1]; k = np.where(ca * x > sa * y, length(np.stack([x - sa * R, y - ca * R], -1)), np.abs(np.hypot(x, y) - R))
        return np.hypot(k, p[:, 2]) - r
    return f
def prism(poly, h, e=.02):
    """Extruded polygon [(x, y), ...] in the XY plane, half depth h."""
    P = np.array(poly, F)
    def f(p):
        q = p[:, :2]; d = ((q - P[0]) ** 2).sum(-1); s = np.ones(len(q), F); j = len(P) - 1
        for i in range(len(P)):
            E = P[j] - P[i]; w = q - P[i]; b = w - E * np.clip((w @ E) / (E @ E), 0, 1)[:, None]; d = np.minimum(d, (b * b).sum(-1))
            c1 = q[:, 1] >= P[i][1]; c2 = q[:, 1] < P[j][1]; c3 = E[0] * w[:, 1] > E[1] * w[:, 0]
            s = np.where((c1 & c2 & c3) | (~c1 & ~c2 & ~c3), -s, s); j = i
        a = np.stack([s * np.sqrt(d) + e, np.abs(p[:, 2]) - h + e], -1)
        return np.minimum(a.max(-1), 0) + length(np.maximum(a, 0)) - e
    return f


# ---- operations
def at(f, x=0, y=0, z=0): o = V(x, y, z); return lambda p: f(p - o)
def rot(f, x=0, y=0, z=0):
    """Rotate the shape by degrees about X, then Y, then Z."""
    a, b, c = np.radians([x, y, z])
    X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]]); Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]]); M = (Z @ Y @ X).astype(F)
    return lambda p: f(p @ M)
def scale(f, s): return lambda p: f(p / F(s)) * F(s)
def union(*fs):
    def f(p):
        d = fs[0](p)
        for g in fs[1:]: d = np.minimum(d, g(p))
        return d
    return f
def smooth(k, *fs):
    def f(p):
        d = fs[0](p)
        for g in fs[1:]:
            e = g(p); h = np.maximum(k - np.abs(d - e), 0) / k; d = np.minimum(d, e) - h * h * k * .25
        return d
    return f
def cut(f, *gs, k=.01):
    def h(p):
        d = f(p)
        for g in gs: d = np.maximum(d, -g(p))
        return d
    return h
def inter(f, g): return lambda p: np.maximum(f(p), g(p))
def shell(f, t): return lambda p: np.abs(f(p)) - t
def grid(f, nx, nz, sx, sz): return union(*[at(f, (i - (nx - 1) / 2) * sx, 0, (j - (nz - 1) / 2) * sz) for i in range(nx) for j in range(nz)])


class Mat:
    def __init__(s, color, rough=.45, metal=0., glow=0., spec=.5, paint=None):
        s.color, s.rough, s.metal, s.glow, s.spec, s.paint = srgb(color), rough, metal, glow, spec, paint
def mat(*a, **k): return Mat(*a, **k)
class Part:
    def __init__(s, f, m): s.f, s.m = f, m


def _norm(v): return v / np.maximum(length(v)[..., None], 1e-6)


def shade(parts, W, H, yaw=32, pitch=26, zoom=1.12, center=(0, 0, 0), key='#FFF1DC', rim='#7FB4FF', ground=None, rim_power=1.):
    """Linear premultiplied RGBA. ground: y of a floor that only receives the contact shadow."""
    a, b = np.radians(yaw), np.radians(pitch); fw = -V(np.sin(a) * np.cos(b), np.sin(b), np.cos(a) * np.cos(b))
    right = _norm(np.cross(fw, V(0, 1, 0))); up = np.cross(right, fw)
    ys, xs = np.mgrid[0:H, 0:W].astype(F); m = min(W, H)
    u = ((xs + .5) * 2 - W) / m * zoom; v = -((ys + .5) * 2 - H) / m * zoom
    o = V(*center) - fw * 4 + u.reshape(-1, 1) * right + v.reshape(-1, 1) * up; n = len(o); o = o.astype(F)
    fs = [q.f for q in parts]
    def dist(p):
        d = fs[0](p)
        for f in fs[1:]: d = np.minimum(d, f(p))
        return d
    t = np.full(n, 1.5, F); live = np.arange(n); hit = np.zeros(n, bool)
    for _ in range(110):
        d = dist(o[live] + t[live, None] * fw); done = d < .0012; hit[live[done]] = True
        t[live] += d * .9; live = live[~done & (t[live] < 7)]
        if not len(live): break
    rgb = np.zeros((n, 3), F); alpha = np.zeros(n, F); L = _norm(V(-.25, .85, .55) @ np.stack([right, up, -fw]) if False else (right * -.55 + up * .75 + -fw * .55))
    def shadow(p, l, k=9, mx=2.2):
        s = np.ones(len(p), F); tt = np.full(len(p), .03, F); act = np.arange(len(p))
        for _ in range(26):
            d = dist(p[act] + tt[act, None] * l); s[act] = np.minimum(s[act], np.clip(k * d / tt[act], 0, 1)); tt[act] += np.clip(d, .02, .2)
            act = act[(s[act] > .01) & (tt[act] < mx)]
            if not len(act): break
        return s * s * (3 - 2 * s)
    i = np.nonzero(hit)[0]
    if len(i):
        p = o[i] + t[i, None] * fw; e = F(.0015); N = np.zeros_like(p)
        for s in ((1, -1, -1), (-1, -1, 1), (-1, 1, -1), (1, 1, 1)): s = V(*s); N += dist(p + e * s)[:, None] * s
        N = _norm(N); D = np.stack([f(p) for f in fs], 0); w = D.argmin(0)
        col = np.zeros_like(p); ro = np.zeros(len(p), F); me = ro.copy(); gl = ro.copy(); sp = ro.copy()
        for j, q in enumerate(parts):
            k = w == j
            if not k.any(): continue
            col[k] = q.m.color if q.m.paint is None else q.m.paint(p[k], N[k], q.m.color); ro[k], me[k], gl[k], sp[k] = q.m.rough, q.m.metal, q.m.glow, q.m.spec
        ao = np.ones(len(p), F)
        for h in (.05, .12, .24): ao -= np.clip(h - dist(p + N * F(h)), 0, None) * (.9 / (h * 4) * .75)
        ao = np.clip(ao, .15, 1); sh = shadow(p + N * F(.006), L); K = srgb(key) * 2.6
        nl = np.clip(N @ L, 0, 1); wrap = np.clip((N @ L + .35) / 1.35, 0, 1); view = -fw; Hf = _norm(L + view); nh = np.clip(N @ Hf, 0, 1); nv = np.clip(N @ view, 0, 1)
        sky = .5 + .5 * N[:, 1]; amb = (srgb('#B9CCF2') * sky[:, None] + srgb('#5A4668') * (1 - sky[:, None])) * .62
        dif = col * (1 - me[:, None] * .75); c = dif * (K * (.75 * nl * sh + .25 * wrap * (0.4 + .6 * sh))[:, None] + amb * ao[:, None])
        pw = 2 / np.maximum(ro, .06) ** 3; F0 = .04 * sp[:, None] * 2 * (1 - me[:, None]) + col * me[:, None]
        c += F0 * K * ((pw + 8) / 25 * nh ** pw * sh * nl)[:, None] * 1.0
        R = N * (2 * (N @ view))[:, None] - view; env = np.clip(R @ up * .5 + .5, 0, 1); band = np.exp(-((R @ up - .55) / .22) ** 2) * 1.6 + env * .55
        fr = F0 + (1 - F0) * ((1 - nv) ** 5)[:, None] * (1 - ro[:, None]) * .7; c += fr * band[:, None] * srgb('#E6EEFF') * ao[:, None] * (1 - ro[:, None] * .7)
        rl = _norm(right * .9 + up * .25 - fw * -.45); c += srgb(rim) * (np.clip(N @ rl, 0, 1) ** 2 * (1 - nv) ** 1.6 * 2.2 * rim_power * ao)[:, None] * (.35 + .65 * dif)
        c = c * (1 - gl[:, None]) + col * gl[:, None] * 1.9 + dif * 0; rgb[i] = c; alpha[i] = 1
    if ground is not None:
        k = np.nonzero(~hit)[0]; tg = (ground - o[k, 1]) / fw[1]; g = o[k] + tg[:, None] * fw; near = (tg > 0) & (length(g - V(*center) * V(1, 0, 1)) < 2.6); k, g = k[near], g[near]
        if len(k):
            g[:, 1] += .004; oc = np.zeros(len(g), F)
            for h in (.06, .16, .34): oc += np.clip(h - dist(g + V(0, h, 0)), 0, None) / h * .27
            alpha[k] = np.clip(np.maximum(oc, (1 - shadow(g, L, k=5)) * .42), 0, .72)
    return np.concatenate([rgb, alpha[:, None]], 1).reshape(H, W, 4)


def tone(img, exposure=1.):
    c = np.clip(img[..., :3] * exposure, 0, None); c = (c * (2.51 * c + .03)) / (c * (2.43 * c + .59) + .14) if False else c / (1 + np.maximum(c - .8, 0) * .55)
    c = np.clip(c, 0, 1); c = np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055); return c


def render(parts, path=None, size=256, ss=2, w=None, h=None, exposure=1., **kw):
    """Antialiased RGBA PIL image (straight alpha); saved when path is given."""
    W, H = (w or size) * ss, (h or size) * ss; img = shade(parts, W, H, **kw); a = img[..., 3:4]; c = tone(img, exposure)
    pm = np.concatenate([c * a, a], -1).reshape(H // ss, ss, W // ss, ss, 4).mean((1, 3)); al = pm[..., 3:4]
    out = np.concatenate([np.where(al > 0, pm[..., :3] / np.maximum(al, 1e-4), 0), al], -1); im = Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')
    if path: im.save(path)
    return im
