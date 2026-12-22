"""The people who work in the Lab (Client/Lab/LabRoom.cs): whole small figures in four poses.

    python art_lab.py [name or prefix* ...] [--draft DIR]

Uses the shared people kit of tools/art. 256 x 512 px (powers of two, so that Unity's default import keeps the shape), written
to Client/Lab/Resources/DFArt/lab. The feet stand 6% above the bottom edge.
"""
import os
os.environ.setdefault('OMP_NUM_THREADS', '1'); os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[4] / 'tools/art'))
from common_people import *
from art_people import m, cap_hat, headband

OUT = HERE / 'Resources/DFArt/lab'
CAM = dict(yaw=10, pitch=9, zoom=.56, center=(0, .985, 0))


CAST = {
    # the founder keeps a cap low over the eyes, so that anybody fits
    'founder': dict(skin=SKIN[3], hair='ring', hair_col='#4A2C22', shirt='#6A55E0', pants='#33406B', mouth='smile', cap=('#FF6B9A', '#E0487C')),
    'eng1': dict(skin=SKIN[4], hair='bun', hair_col='#2A1A1C', shirt='#17A596', pants='#0F7D74', lashes=True, mouth='smile', lip='#B0484A', band='#FFB02E'),
    'eng2': dict(skin=SKIN[1], hair='side', hair_col='#8A6A4E', beard_kind='moustache', shirt='#F07A22', pants='#A9501A', mouth='small'),
    'eng3': dict(skin=SKIN[3], hair='curls_big', hair_col='#3B2018', shirt='#FFC51F', pants='#3B6FC4', specs='round', mouth='smile'),
    'eng4': dict(skin=SKIN[0], hair='bob', hair_col='#E0563A', shirt='#4C9BFF', pants='#56408F', lashes=True, mouth='grin'),
}
# face towards the bench on the left or the right; the UI mirrors as needed
TURN = {'founder': -34, 'eng1': 30, 'eng2': -28, 'eng3': 34, 'eng4': -30}
HANDS = {'work_a': ((-.2, .84, .43), (.24, 1.12, .4)), 'work_b': ((-.2, .84, .43), (.13, .9, .47)), 'rest': 'down', 'cheer': 'up'}


def tools(a):
    """A small phone in the left hand, a screwdriver in the right."""
    (x, y, z), (u, v, w) = HANDS[a]
    ph = lambda f: at(rot(f, -35, 0, 6), x + .04, y + .1, z + .05)
    return [Part(ph(rbox((.085, .15, .035), .03)), m('#FF6A4D', .4)), Part(ph(at(rbox((.055, .05, .02), .01), 0, .06, .03)), mat('#BFF3C8', glow=.5)),
            Part(capsule((u, v + .02, w), (u - .02, v + .13, w - .02), .042), m('#FFC23E', .4)), Part(capsule((u, v, w), (u - .06, v - .16, w + .03), .022), m('#D7DEEE', .3, metal=.5))]


def scene(name):
    who, pose = name.split('_', 1); k = dict(CAST[who]); cap, band = k.pop('cap', None), k.pop('band', None)
    extra = (cap_hat(*cap) if cap else []) + ([headband(band)] if band else [])
    if pose == 'cheer': k.update(eyes='happy', mouth='grin')
    if pose == 'rest': k.update(eyes='closed', mouth='small')
    P = figure(arms=HANDS[pose], extra=extra, **k)
    if pose.startswith('work'): P += tools(pose)
    return place(P, ry=TURN[who] if pose != 'cheer' else TURN[who] * .3)


def bleed(im, n=14):
    """Colours of the edge pushed out under the transparent pixels: no dark rim when the picture is scaled."""
    a = np.asarray(im).astype(np.float32); rgb, al = a[..., :3].copy(), a[..., 3]; have = al > 0; rgb[~have] = 0
    for _ in range(n):
        s = np.zeros_like(rgb); c = np.zeros(al.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            h = np.roll(have, (dy, dx), (0, 1)); s += np.roll(rgb, (dy, dx), (0, 1)) * h[..., None]; c += h
        new = ~have & (c > 0); rgb[new] = s[new] / c[new][:, None]; have = have | new
    return Image.fromarray(np.dstack([rgb, al]).astype(np.uint8), 'RGBA')


def go(job):
    name, out, draft = job; w = 96 if draft else 256
    bleed(render(scene(name), w=w, h=2 * w, ss=1 if draft else 2, **CAM)).save(Path(out) / f'{name}.png', optimize=True); return name


NAMES = [f'{w}_{p}' for w in CAST for p in HANDS]
if __name__ == '__main__':
    a = sys.argv[1:]; draft = None
    if '--draft' in a: i = a.index('--draft'); draft = a[i + 1]; del a[i:i + 2]
    out = Path(draft) if draft else OUT; out.mkdir(parents=True, exist_ok=True)
    names = [n for n in NAMES if not a or any(n == q or (q.endswith('*') and n.startswith(q[:-1])) for q in a)]
    with ProcessPoolExecutor(4) as ex:
        for n in ex.map(go, [(n, str(out), bool(draft)) for n in names]): print(n, flush=True)
