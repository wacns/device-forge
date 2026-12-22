"""Scene renderer for Solderline's wide pictures (package e). Uses the shapes, materials, light and tone of
sdf.py, and adds what a whole room needs: a perspective camera, culling (hundreds of shapes render fast), small
lamps, light beams, haze, a sky, and bloom around glowing things. The toy props are in scene_props.py.

    g = box(.5, .1, .5, .05).m(mat('#D99A5B')).at(0, .1, 0) + phone('#FF5A4E').at(0, .8, 0)
    draw(g, 640, 360, look=(0, .5, 0), span=2.4, yaw=12, pitch=12).save('x.png')

Y up, X right, Z towards the camera.
"""
from __future__ import annotations
import numpy as np
from PIL import Image
import sdf
from sdf import F, V, srgb, length, mat, tone

INF = 1e9


class Leaf:
    """One distance function with its place (rotation R, position t, size s), its local bounds and a material."""
    __slots__ = 'f R t s lo hi mat'.split()

    def __init__(s, f, lo, hi, R=None, t=None, sc=1., m=None):
        s.f, s.lo, s.hi = f, np.array(lo, float), np.array(hi, float)
        s.R = np.eye(3) if R is None else R; s.t = np.zeros(3) if t is None else t; s.s = sc; s.mat = m

    def world(s, p): return s.f(((p - s.t.astype(F)) @ s.R.astype(F)) / F(s.s)) * F(s.s)

    def aabb(s):
        c = (s.lo + s.hi) / 2 * s.s; h = (s.hi - s.lo) / 2 * s.s; c = s.R @ c + s.t; h = np.abs(s.R) @ h
        return c - h, c + h


def M3(x, y, z):
    a, b, c = np.radians([x, y, z])
    X = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    Y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    Z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]])
    return Z @ Y @ X


class G:
    """A group of shapes. m() gives a material to those that have none yet."""
    def __init__(s, leaves=()): s.L = list(leaves)
    def __add__(s, o): return G(s.L + o.L) if o else s
    def __radd__(s, o): return s if not o else G(o.L + s.L)
    def _map(s, fn): return G([fn(l) for l in s.L])
    def at(s, x=0, y=0, z=0):
        o = np.array([x, y, z], float); return s._map(lambda l: Leaf(l.f, l.lo, l.hi, l.R, l.t + o, l.s, l.mat))
    def rot(s, x=0, y=0, z=0):
        M = M3(x, y, z); return s._map(lambda l: Leaf(l.f, l.lo, l.hi, M @ l.R, M @ l.t, l.s, l.mat))
    def sc(s, k): return s._map(lambda l: Leaf(l.f, l.lo, l.hi, l.R, l.t * k, l.s * k, l.mat))
    def m(s, m, **k):
        m = mat(m, **k) if isinstance(m, str) else m
        return s._map(lambda l: Leaf(l.f, l.lo, l.hi, l.R, l.t, l.s, l.mat or m))
    def bounds(s):
        b = [l.aabb() for l in s.L]; return np.min([x[0] for x in b], 0), np.max([x[1] for x in b], 0)


def _leaf(f, x, y, z): return G([Leaf(f, (-x, -y, -z), (x, y, z))])
def box(x, y, z, r=.04): r = min(r, x * .98, y * .98, z * .98); return _leaf(sdf.rbox((x, y, z), r), x, y, z)
def ball(r): return _leaf(sdf.sphere(r), r, r, r)
def egg(x, y, z): return _leaf(sdf.ellipsoid(x, y, z), x, y, z)
def cyl(r, h, e=.02): return _leaf(sdf.cyl(r, h, min(e, h * .95, r * .95)), r, h, r)
def cone(r1, r2, h, e=.02): r = max(r1, r2); return _leaf(sdf.cone(r1, r2, h, min(e, h * .9)), r, h, r)
def ring(R, r): return _leaf(sdf.torus(R, r), R + r, r, R + r)
def arc(R, r, a): return _leaf(sdf.arc(R, r, a), R + r, R + r, r)
def cap(a, b, r, r2=None):
    q = max(r, r2 or 0); return G([Leaf(sdf.capsule(a, b, r, r2), np.minimum(a, b) - q, np.maximum(a, b) + q)])
def tube(pts, r): return G(sum([cap(a, b, r).L for a, b in zip(pts, pts[1:])], []))
def prism(poly, h, e=.02):
    P = np.array(poly, float); return G([Leaf(sdf.prism(poly, h, e), (*P.min(0), -h), (*P.max(0), h))])
def _one(gs):
    fs = [l.world for g in gs for l in g.L]
    def f(p):
        d = fs[0](p)
        for q in fs[1:]: d = np.minimum(d, q(p))
        return d
    return f if len(fs) > 1 else fs[0]
def smooth(k, *gs):
    b = [g.bounds() for g in gs]; lo = np.min([x[0] for x in b], 0) - k / 4; hi = np.max([x[1] for x in b], 0) + k / 4
    return G([Leaf(sdf.smooth(k, *[_one([g]) for g in gs]), lo, hi)])
def cut(g, *gs):
    lo, hi = g.bounds(); return G([Leaf(sdf.cut(_one([g]), *[_one([x]) for x in gs]), lo, hi)])
def inter(g, h):
    a, b = g.bounds(), h.bounds(); return G([Leaf(sdf.inter(_one([g]), _one([h])), np.maximum(a[0], b[0]), np.minimum(a[1], b[1]))])
def many(*gs): return G(sum([g.L for g in gs], []))
def starpoly(n=5, R=1., r=.5, a0=90):
    return [((R if i % 2 == 0 else r) * np.cos(np.radians(a0 + i * 180 / n)), (R if i % 2 == 0 else r) * np.sin(np.radians(a0 + i * 180 / n))) for i in range(n * 2)]


# ---- renderer -------------------------------------------------------------------------------------------------
class World:
    """Every shape is traced on its own, only for the rays and points that come near its box."""
    def __init__(s, g):
        s.L = g.L; s.fa = [(l.f, l.R.astype(F), l.t.astype(F), F(l.s), ((l.lo + l.hi) / 2).astype(F), ((l.hi - l.lo) / 2 + 1e-4).astype(F)) for l in g.L]
        c = [l.aabb() for l in g.L]; s.c = np.array([(x[0] + x[1]) / 2 for x in c]); s.r = np.array([np.linalg.norm(x[1] - x[0]) / 2 for x in c])
        s.lo = np.array([x[0] for x in c]); s.hi = np.array([x[1] for x in c])

    def near(s, p, cap):
        """Distance to the nearest shape, but never more than cap."""
        d = np.full(len(p), cap, F); lo, hi = p.min(0) - cap, p.max(0) + cap
        for i in np.nonzero(((s.hi > lo) & (s.lo < hi)).all(1))[0]:
            f, R, t, k, m, h = s.fa[i]; q = ((p - t) @ R) / k; j = np.nonzero((np.abs(q - m) < h + cap / k).all(1))[0]
            if len(j): d[j] = np.minimum(d[j], f(q[j]) * k)
        return d

    def shadow(s, p, l, mx, k=9, t0=.03):
        """Soft shadow of rays p + t l, t0 < t < mx. l: one direction, or one per point."""
        n = len(p); r = np.ones(n, F); mx = np.broadcast_to(np.asarray(mx, F), (n,)); one = l.ndim == 1
        pc = p.mean(0).astype(float); pr = float(np.sqrt(((p - pc.astype(F)) ** 2).sum(-1).max())); far = float(mx.max())
        for i in range(len(s.L)):
            v = s.c[i] - pc; dv = float(np.linalg.norm(v)); ex = min(dv + pr + s.r[i], far) / k
            if dv - pr - s.r[i] > far: continue
            if one:
                a = float(v @ l)
                if a < -(pr + s.r[i]) or np.sqrt(max(dv * dv - a * a, 0)) > pr + s.r[i] + ex: continue
            f, R, t, z, m, h = s.fa[i]; act = np.nonzero(r > .01)[0]
            if not len(act): break
            o = ((p[act] - t) @ R) / z - m; d = (l @ R if one else l[act] @ R) / z; d = np.where(np.abs(d) < 1e-7, F(1e-7), d); hh = h + F(ex / z)
            iv = 1 / d; t1 = (-hh - o) * iv; t2 = (hh - o) * iv; ta = np.maximum(np.minimum(t1, t2).max(-1), t0); tb = np.minimum(np.maximum(t1, t2).min(-1), mx[act])
            q = np.nonzero(ta < tb)[0]
            if not len(q): continue
            act = act[q]; o = o[q] + m; d = d if one else d[q]; tt = ta[q]; tb = tb[q]; rr = r[act]; lv = np.arange(len(act))
            for _ in range(48):
                e = f(o[lv] + tt[lv, None] * (d if one else d[lv])) * z; rr[lv] = np.minimum(rr[lv], np.clip(k * e / tt[lv], 0, 1))
                tt[lv] += np.clip(e, .025, .5); lv = lv[(rr[lv] > .01) & (tt[lv] < tb[lv])]
                if not len(lv): break
            r[act] = rr
        return r * r * (3 - 2 * r)

    def trace(s, eye, rd, W, H, proj):
        """Depth and shape index for every pixel. rd: (H, W, 3)."""
        z = np.full((H, W), INF, F); idx = np.full((H, W), -1, np.int32)
        for i, (f, R, t, k, m, h) in enumerate(s.fa):
            c = s.lo[i] + (s.hi[i] - s.lo[i]) * np.array([[a, b, e] for a in (0, 1) for b in (0, 1) for e in (0, 1)]); bb = proj(c)
            if bb is None: x0, y0, x1, y1 = 0, 0, W, H
            else: x0, y0, x1, y1 = max(int(bb[0]) - 1, 0), max(int(bb[1]) - 1, 0), min(int(bb[2]) + 2, W), min(int(bb[3]) + 2, H)
            if x0 >= x1 or y0 >= y1: continue
            o = ((eye - t) @ R) / k; zz = z[y0:y1, x0:x1].ravel(); d = (rd[y0:y1, x0:x1].reshape(-1, 3) @ R) / k; d = np.where(np.abs(d) < 1e-7, F(1e-7), d)
            iv = 1 / d; t1 = (m - h - o) * iv; t2 = (m + h - o) * iv; ta = np.maximum(np.minimum(t1, t2).max(-1), .2); tb = np.minimum(np.maximum(t1, t2).min(-1), zz)
            q = np.nonzero(ta < tb)[0]
            if not len(q): continue
            d = d[q]; tt = ta[q] - .0005; tb = tb[q] + .0005; lv = np.arange(len(q)); ok = np.zeros(len(q), bool)
            for step in range(90):
                e = f(o + tt[lv, None] * d[lv]) * k; dn = e < .00016 * tt[lv]; ok[lv[dn]] = True; tt[lv] += np.where(dn, 0, e * .93); lv = lv[~dn & (tt[lv] < tb[lv])]
                if not len(lv): break
            q = q[ok]; tt = tt[ok]; w = tt < zz[q]; q = q[w]; zz[q] = tt[w]; z[y0:y1, x0:x1] = zz.reshape(y1 - y0, x1 - x0)
            ii = idx[y0:y1, x0:x1].ravel(); ii[q] = i; idx[y0:y1, x0:x1] = ii.reshape(y1 - y0, x1 - x0)
        return z, idx


def _n(v): return v / np.maximum(length(v)[..., None], 1e-6)


def _blur(img, sig):
    """Gaussian blur by FFT on a padded, shrunk copy."""
    k = max(1, int(sig / 4)); H, W = img.shape[:2]; h, w = H // k, W // k
    a = img[:h * k, :w * k].reshape(h, k, w, k, -1).mean((1, 3)); p = int(sig / k * 3) + 1
    a = np.pad(a, ((p, p), (p, p), (0, 0)), mode='edge'); fy = np.fft.fftfreq(a.shape[0])[:, None]; fx = np.fft.rfftfreq(a.shape[1])[None]
    g = np.exp(-2 * (np.pi * sig / k) ** 2 * (fx * fx + fy * fy))[..., None]
    a = np.fft.irfft2(np.fft.rfft2(a, axes=(0, 1)) * g, s=a.shape[:2], axes=(0, 1))[p:p + h, p:p + w]
    ys = np.clip((np.arange(H) + .5) / k - .5, 0, h - 1); xs = np.clip((np.arange(W) + .5) / k - .5, 0, w - 1)
    y0 = np.minimum(ys.astype(int), h - 2); x0 = np.minimum(xs.astype(int), w - 2); fy = (ys - y0)[:, None, None]; fx = (xs - x0)[None, :, None]
    b = a[y0] * (1 - fy) + a[y0 + 1] * fy; return (b[:, x0] * (1 - fx) + b[:, x0 + 1] * fx).astype(F)


def draw(g, w, h, ss=2, look=(0, .6, 0), span=2.4, yaw=12, pitch=12, fov=22, tint=None, lamps=(), beams=(), haze=None, sky=None,
         ground=None, bloom=.5, key='#FFF1DC', rim='#7FB4FF', exposure=1., reach=5.):
    """span: height of the view at the look point.
    tint: colour that darkens every material that does not glow (night). lamps: (pos, colour, power, radius).
    beams: (from, to, r0, r1, colour, power). haze: (colour, near, far, most). sky: f(u, v) -> linear rgb, v up 0..1.
    ground: height of a floor that only takes the shadow (transparent picture)."""
    wd = World(g); W, H = w * ss, h * ss; a, b = np.radians(yaw), np.radians(pitch); tan = np.tan(np.radians(fov) / 2); dist = span / 2 / tan
    fw = -V(np.sin(a) * np.cos(b), np.sin(b), np.cos(a) * np.cos(b)); right = _n(np.cross(fw, V(0, 1, 0))); up = np.cross(right, fw)
    eye = V(*look) - fw * F(dist); L = _n(right * -.55 + up * .75 - fw * .55); K = srgb(key) * 2.6; far = dist * 3 + 20
    for l in wd.L:
        if l.mat is None: raise ValueError('shape without a material')
    tn = np.ones(3, F) if tint is None else srgb(tint); out = np.zeros((H, W, 4), F); glow = np.zeros((H, W, 3), F); T = 64

    shadow = wd.shadow
    ys, xs = np.mgrid[0:H, 0:W]; u = ((xs + .5) * 2 - W) / H * tan; v = -((ys + .5) * 2 - H) / H * tan
    RD = _n(fw + u[..., None].astype(F) * right + v[..., None].astype(F) * up).astype(F); del u, v
    def proj(c):
        q = c - eye; zc = q @ fw
        if zc.min() < .1: return None
        x = (q @ right) / zc / tan; y = (q @ up) / zc / tan; x = (x * H + W) / 2; y = (H - y * H) / 2; return x.min(), y.min(), x.max(), y.max()
    ZB, IX = wd.trace(eye, RD, W, H, proj)

    for y0 in range(0, H, T):
        for x0 in range(0, W, T):
            ys, xs = np.mgrid[y0:min(y0 + T, H), x0:min(x0 + T, W)]; sh2 = ys.shape; ys = ys.ravel(); xs = xs.ravel()
            rd = RD[ys, xs]; n = len(rd); t = ZB[ys, xs]; ixs = IX[ys, xs]; hit = ixs >= 0
            rgb = np.zeros((n, 3), F); al = np.zeros(n, F); em = np.zeros((n, 3), F); i = np.nonzero(hit)[0]
            if sky is not None:
                k = np.nonzero(~hit)[0]; rgb[k] = sky((xs[k] + .5) / H, 1 - (ys[k] + .5) / H); al[:] = 1; t[k] = far
            if len(i):
                view = -rd[i]; p = eye + t[i, None] * rd[i]; idx = ixs[i]; e = F(.0015); N = np.zeros_like(p)
                col = np.zeros_like(p); prop = np.zeros((len(p), 4), F)
                for j in np.unique(idx):
                    k = np.nonzero(idx == j)[0]; f, R, tr, s = wd.fa[j][:4]; pl = ((p[k] - tr) @ R) / s; nn = np.zeros_like(pl)
                    for q in ((1, -1, -1), (-1, -1, 1), (-1, 1, -1), (1, 1, 1)): q = V(*q); nn += f(pl + q * e)[:, None] * q
                    nn = _n(nn); N[k] = nn @ R.T; m = wd.L[j].mat
                    col[k] = m.color if m.paint is None else m.paint(pl, nn, m.color); prop[k] = m.rough, m.metal, m.glow, m.spec
                ro, me, gl, sp = prop.T; ao = np.ones(len(p), F); alb = col * tn
                for hh in (.05, .12, .24): ao -= (hh - wd.near(p + N * F(hh), hh)).clip(0) * (.9 / (hh * 4) * .75)
                ao = np.clip(ao, .15, 1); nL = N @ L; sh = np.zeros(len(p), F); k = np.nonzero(nL > -.35)[0]
                if len(k): sh[k] = shadow(p[k] + N[k] * F(.006), L, reach)
                nl = np.clip(nL, 0, 1); wrap = np.clip((nL + .35) / 1.35, 0, 1); Hf = _n(L + view); nh = np.clip((N * Hf).sum(-1), 0, 1); nv = np.clip((N * view).sum(-1), 0, 1)
                sk = .5 + .5 * N[:, 1]; amb = (srgb('#B9CCF2') * sk[:, None] + srgb('#5A4668') * (1 - sk[:, None])) * .62
                dif = alb * (1 - me[:, None] * .75); c = dif * (K * (.75 * nl * sh + .25 * wrap * (.4 + .6 * sh))[:, None] + amb * ao[:, None])
                pw = 2 / np.maximum(ro, .06) ** 3; F0 = .04 * sp[:, None] * 2 * (1 - me[:, None]) * tn + alb * me[:, None]
                c += F0 * K * ((pw + 8) / 25 * nh ** pw * sh * nl)[:, None]
                ru = (N * (2 * (N * view).sum(-1))[:, None] - view) @ up; env = np.clip(ru * .5 + .5, 0, 1); band = np.exp(-((ru - .55) / .22) ** 2) * 1.6 + env * .55
                fr = F0 + (1 - F0) * ((1 - nv) ** 5)[:, None] * (1 - ro[:, None]) * .7 * tn; c += fr * band[:, None] * srgb('#E6EEFF') * ao[:, None] * (1 - ro[:, None] * .7)
                rl = _n(right * .9 + up * .25 + fw * -.45); c += srgb(rim) * (np.clip(N @ rl, 0, 1) ** 2 * (1 - nv) ** 1.6 * 2.2 * ao)[:, None] * (.35 + .65 * dif) * (.35 + .65 * tn)
                raw = col * (1 - me[:, None] * .6)
                for pos, lc, power, rad in lamps:
                    lv = V(*pos) - p; ld = length(lv); lv = lv / np.maximum(ld, 1e-4)[:, None]; att = 1 / (1 + (ld / rad) ** 2) ** 2
                    nd = np.clip(((N * lv).sum(-1) + .25) / 1.25, 0, 1); k = np.nonzero(att * power * nd > .01)[0]; s2 = np.ones(len(p), F)
                    if len(k): s2[k] = shadow(p[k] + N[k] * F(.01), lv[k], np.maximum(ld[k] - .2, .04), k=6)
                    c += raw * srgb(lc) * (power * att * nd * ao * (.15 + .85 * s2))[:, None]
                c = c * (1 - gl[:, None]) + col * gl[:, None] * 1.9; em[i] = col * (gl * (gl > .25))[:, None]
                if haze is not None:
                    hz = (np.clip((t[i] - dist - haze[1]) / (haze[2] - haze[1]), 0, 1) * haze[3])[:, None]; c = c * (1 - hz) + srgb(haze[0]) * hz
                rgb[i] = c; al[i] = 1
            if ground is not None:
                k = np.nonzero(~hit)[0]; tg = (ground - eye[1]) / rd[k, 1]; q = eye + tg[:, None] * rd[k]; ok = (tg > 0) & (length(q - V(*look)) < 4); k, q = k[ok], q[ok]
                if len(k):
                    q[:, 1] += .004; oc = np.zeros(len(q), F)
                    for hh in (.06, .16, .34): oc += (hh - wd.near(q + V(0, hh, 0), hh)).clip(0) / hh * .27
                    al[k] = np.clip(np.maximum(oc, (1 - shadow(q, L, 2.2, k=5)) * .42), 0, .72)
            for pa, pb, r0, r1, bc, power in beams:
                pa, pb = V(*pa), V(*pb); ax = pb - pa; ln = float(np.sqrt(ax @ ax)); ax = ax / ln; ts = np.linspace(max(dist - 6, .3), dist + 8, 44); acc = np.zeros(n, F)
                for tt in ts:
                    q = eye + F(tt) * rd - pa; al2 = q @ ax; rr = r0 + (r1 - r0) * np.clip(al2 / ln, 0, 1); dd = length(q - al2[:, None] * ax)
                    acc += np.clip(1 - dd / rr, 0, 1) ** 1.5 * (al2 > 0) * np.clip(1.1 - al2 / ln * .8, 0, 1) * (tt < t) / rr
                rgb += srgb(bc) * (acc * power * (ts[1] - ts[0]))[:, None]
            out[y0:y0 + sh2[0], x0:x0 + sh2[1]] = np.concatenate([rgb, al[:, None]], 1).reshape(*sh2, 4); glow[y0:y0 + sh2[0], x0:x0 + sh2[1]] = em.reshape(*sh2, 3)
    if bloom and glow.max() > 0 and ground is None and sky is not False:
        out[..., :3] += bloom * (_blur(glow, H * .012) * .5 + _blur(glow, H * .045) * .7 + _blur(glow, H * .12) * .5)
    c = tone(out, exposure); al = out[..., 3:4]
    pm = np.concatenate([c * al, al], -1).reshape(h, ss, w, ss, 4).mean((1, 3)); al = pm[..., 3:4]
    im = np.concatenate([np.where(al > 0, pm[..., :3] / np.maximum(al, 1e-4), 0), al], -1); im = Image.fromarray((np.clip(im, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')
    return im if float(al.min()) < .999 else im.convert('RGB')


def edge(im, m=.06):
    """Fade only the shadow (pure black pixels) towards the frame of a transparent picture."""
    a = np.asarray(im).astype(F); h, w = a.shape[:2]; y, x = np.mgrid[0:h, 0:w]
    d = np.minimum(np.minimum(x, w - 1 - x) / (w * m), np.minimum(y, h - 1 - y) / (h * m)).clip(0, 1); d = d * d * (3 - 2 * d)
    a[..., 3] = np.where(a[..., :3].max(-1) < 8, a[..., 3] * d, a[..., 3]); return Image.fromarray(a.astype(np.uint8), 'RGBA')


# ---- painted surfaces (p is in the shape's own coordinates) -----------------------------------------------------
def _line(x, step, w): f = np.abs((x / step) % 1 - .5) * step; return np.clip((step / 2 - w - f) / .006, 0, 1)  # 0 on the line
def bricks(mortar='#7A4A40', bw=.42, bh=.2, v=.10):
    mc = srgb(mortar)
    def f(p, N, c):
        row = np.floor(p[:, 1] / bh); x = p[:, 0] + (row % 2) * bw / 2; k = _line(x, bw, .012) * _line(p[:, 1], bh, .012)
        s = 1 + v * np.sin(np.floor(x / bw) * 12.9 + row * 78.2); return mc + (c * s[:, None] - mc) * k[:, None]
    return f
def planks(step=.3, axis=0, v=.08, dark=.62):
    def f(p, N, c):
        x = p[:, axis]; k = _line(x, step, .008); return c * ((1 + v * np.sin(np.floor(x / step) * 7.7 + 1)) * (dark + (1 - dark) * k))[:, None]
    return f
def tiles(step=.6, c2='#FFFFFF', axis=(0, 2)):
    q = srgb(c2)
    def f(p, N, c): k = ((np.floor(p[:, axis[0]] / step) + np.floor(p[:, axis[1]] / step)) % 2)[:, None]; return c * (1 - k) + q * k
    return f
def stripes(step, c2, axis=0):
    q = srgb(c2); return lambda p, N, c: np.where((np.floor(p[:, axis] / step) % 2)[:, None] > 0, q, c)
def fade(c2, axis=1, lo=-1., hi=1.):
    q = srgb(c2); return lambda p, N, c: c + (q - c) * np.clip((p[:, axis:axis + 1] - lo) / (hi - lo), 0, 1)
def skyfn(top, bottom, stars=0, seed=3, mid=None, y0=0., y1=1.):
    a, b = srgb(top), srgb(bottom); r = np.random.RandomState(seed); S = np.stack([r.rand(stars) * 2.4, .25 + r.rand(stars) * .75, .0016 + .0028 * r.rand(stars) ** 3], 1) if stars else ()
    m = srgb(mid) if mid else None
    def f(u, v):
        k = np.clip((v - y0) / (y1 - y0), 0, 1)[:, None]; c = b + (a - b) * k if m is None else np.where(k < .5, b + (m - b) * k * 2, m + (a - m) * (k * 2 - 1))
        for x, y, s in S: c = c + np.clip(1.6 - np.hypot(u - x, v - y) / s, 0, 1)[:, None] * srgb('#FFF3D0') * .9
        return c.astype(F)
    return f
