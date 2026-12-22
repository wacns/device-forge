"""Shared finishing helpers for the art scripts.

    edge(im)                  fade only the cast shadow towards the frame, so it is never cut
    fit(parts, w, h, **kw)    camera keywords (center, zoom) that centre the object and leave `pad` clear
    picture(parts, path, ...) fit + render + edge + save(optimize)
"""
import os
os.environ.setdefault('OMP_NUM_THREADS', '1'); os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import numpy as np
from PIL import Image
from sdf import shade, render, V, _norm


def edge(im, m=.06, side=.24):
    """Fade the shadow (pure black pixels) towards the frame; wider at the sides, where the shadow is long."""
    a = np.asarray(im).astype(np.float32).copy(); h, w = a.shape[:2]; y, x = np.mgrid[0:h, 0:w]
    d = np.minimum(np.minimum(x, w - 1 - x) / (w * side), np.minimum(y, h - 1 - y) / (h * m)).clip(0, 1); d = d * d * (3 - 2 * d)
    a[..., 3] = np.where(a[..., :3].max(-1) < 8, a[..., 3] * d, a[..., 3])
    return Image.fromarray(a.astype(np.uint8), 'RGBA')


def fit(parts, w=256, h=256, pad=.07, yaw=32, pitch=30, center=(0, 0, 0), probe=2.3, **kw):
    """Look at a small draft and return kw with the centre and zoom that fill the frame, `pad` clear on every side."""
    m = min(w, h); W, H = int(round(w * 120 / m)), int(round(h * 120 / m))
    a = shade(parts, W, H, yaw=yaw, pitch=pitch, center=center, zoom=probe)[..., 3] > 0
    ys, xs = np.nonzero(a); px = 2 * probe / 120
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    p, q = np.radians(yaw), np.radians(pitch); fw = -V(np.sin(p) * np.cos(q), np.sin(q), np.cos(p) * np.cos(q))
    right = _norm(np.cross(fw, V(0, 1, 0))); up = np.cross(right, fw)
    c = V(*center) + right * ((x0 + x1 - W) / 2 * px) - up * ((y0 + y1 - H) / 2 * px)
    zoom = max((x1 - x0) * px / 2 / (w / m), (y1 - y0) * px / 2 / (h / m)) / (1 - 2 * pad)
    return dict(kw, yaw=yaw, pitch=pitch, center=tuple(float(v) for v in c), zoom=float(zoom))


def lowest(parts, reach=1.6, n=260):
    """The lowest y of the parts, for ground= (looks at them from the front)."""
    a = shade(parts, n, n, yaw=0, pitch=0, zoom=reach)[..., 3] > 0
    return float((n / 2 - np.nonzero(a)[0].max() - 1) * 2 / n * reach)


def picture(parts, path=None, w=256, h=256, ss=2, fade=True, autofit=True, **kw):
    """kw: any sdf.shade keyword, plus pad; ground='auto' finds the lowest point."""
    if kw.get('ground') == 'auto': kw['ground'] = lowest(parts)
    if autofit: kw = fit(parts, w, h, **kw)
    kw.pop('pad', None); kw.pop('probe', None)
    im = render(parts, w=w, h=h, ss=ss, **kw)
    if fade: im = edge(im)
    if path: im.save(path, optimize=True)
    return im
