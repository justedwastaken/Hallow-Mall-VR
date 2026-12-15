import sys, time
import numpy as np
import trimesh
from skimage import measure
from scipy import ndimage

H = float(sys.argv[1]) if len(sys.argv) > 1 else 0.015   # voxel size (m)
VR_FACES = int(sys.argv[2]) if len(sys.argv) > 2 else 40000
rng = np.random.default_rng(7)
t0 = time.time()
def log(*a): print(f"[{time.time()-t0:5.1f}s]", *a, flush=True)

# ------------------------------------------------------------------ SDF body
def smin(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * 0.25

def seg_sdf(P, a, b, ra, rb):
    a = np.array(a, np.float32); b = np.array(b, np.float32)
    ba = b - a
    pa = P - a
    t = np.clip((pa @ ba) / (ba @ ba), 0, 1)
    q = pa - t[:, None] * ba
    return np.sqrt((q * q).sum(1)) - (ra + (rb - ra) * t)

SEGS = []
def add(a, b, ra, rb, k=0.06): SEGS.append((a, b, ra, rb, k))

# torso (spine runs along +Z, creature faces +Z)
add((0, .88, -.50), (0, .95, -.15), .19, .20)
add((0, .95, -.15), (0, 1.12, .20), .17, .245)
add((0, 1.12, .20), (0, 1.27, .42), .25, .15)
# neck + head
add((0, 1.28, .42), (0, 1.36, .66), .12, .11)
add((0, 1.40, .72), (0, 1.38, .84), .165, .15, .05)
add((0, 1.31, .93), (0, 1.285, 1.03), .085, .075, .04)          # muzzle
add((0, 1.43, .74), (0, 1.43, .745), .17, .17, .05)             # round skull
add((-.10, 1.462, .955), (.10, 1.462, .955), .052, .048, .03)     # brow ridge
for s in (-1, 1):
    add((s*.10, 1.30, .76), (s*.045, .97, .97), .045, .035, .03)  # jaw rami (mouth wide open)
    add((s*.16, 1.46, .73), (s*.205, 1.47, .73), .055, .045, .02) # ears
add((-.045, .97, .97), (.045, .97, .97), .035, .035, .03)          # chin
# arms
for s in (-1, 1):
    add((s*.28, 1.24, .26), (s*.32, 1.22, .30), .14, .13)
    add((s*.32, 1.22, .30), (s*.66, .95, .12), .115, .085)
    add((s*.66, .95, .12), (s*.50, .16, .84), .085, .052)
    add((s*.50, .16, .84), (s*.48, .09, .98), .052, .055)
    add((s*.48, .09, .98), (s*.47, .08, 1.06), .058, .05)
# legs
for s in (-1, 1):
    add((s*.20, .88, -.45), (s*.22, .80, -.40), .16, .15)
    add((s*.22, .80, -.40), (s*.42, .52, -.08), .15, .09)
    add((s*.42, .52, -.08), (s*.30, .11, -.52), .085, .05)
    add((s*.30, .11, -.52), (s*.30, .05, -.34), .05, .045)
# spine bumps
for z in np.linspace(-.35, .40, 11):
    y = np.interp(z, [-.45, -.15, .2, .4], [1.07, 1.14, 1.36, 1.39])
    add((0, y - .005, z), (0, y - .005, z + .002), .028, .028, .03)

def field(P):
    d = None
    for (a, b, ra, rb, k) in SEGS:
        s = seg_sdf(P, a, b, ra, rb)
        d = s if d is None else smin(d, s, k)
    for e in ((-.072, 1.395, .985), (.072, 1.395, .985)):
        sock = np.sqrt(((P - np.array(e, np.float32)) ** 2).sum(1)) - .056
        d = -smin(-d, sock, .02)          # smooth subtraction
    return d

x0, x1, y0, y1, z0, z1 = -.95, .95, -.05, 1.65, -.80, 1.20
xs = np.arange(x0, x1, H, dtype=np.float32)
ys = np.arange(y0, y1, H, dtype=np.float32)
zs = np.arange(z0, z1, H, dtype=np.float32)
vol = np.empty((len(xs), len(ys), len(zs)), np.float32)
step = max(1, int(2_000_000 // (len(ys) * len(zs))))
for i in range(0, len(xs), step):
    X, Y, Z = np.meshgrid(xs[i:i+step], ys, zs, indexing='ij')
    P = np.stack([X.ravel(), Y.ravel(), Z.ravel()], 1)
    vol[i:i+step] = field(P).reshape(X.shape)
log("sdf grid", vol.shape)

verts, faces, _, _ = measure.marching_cubes(vol, 0.0, spacing=(H, H, H))
verts += np.array([x0, y0, z0], np.float32)
body = trimesh.Trimesh(verts, faces, process=True)
body.fix_normals()
trimesh.smoothing.filter_taubin(body, lamb=.5, nu=-.53, iterations=10)
log("marching cubes", len(body.vertices), "verts", len(body.faces), "faces")

# ------------------------------------------------------------------ noise / skin
_tabs = {}
def fbm(p, freq, octaves=3, seed=0):
    if seed not in _tabs:
        _tabs[seed] = np.random.default_rng(seed).random((32, 32, 32)).astype(np.float32)
    tab = _tabs[seed]
    tot = np.zeros(len(p), np.float32); amp = 1.0; norm = 0.0
    for o in range(octaves):
        c = (p * freq * (2 ** o) + o * 7.3).T
        tot += amp * ndimage.map_coordinates(tab, c, order=3, mode='grid-wrap')
        norm += amp; amp *= .5
    return tot / norm

def sstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)

def displace(m):
    v = m.vertices.copy(); n = m.vertex_normals
    n1 = fbm(v, 18, 3, 0); n2 = fbm(v, 55, 3, 1)
    rid = 1 - np.abs(2 * fbm(v, 30, 2, 2) - 1)
    d = 0.010 * (n1 - .5) + 0.003 * (n2 - .5) - 0.004 * rid
    # ribs: horizontal arches along the sides/belly of the ribcage
    zone = sstep(-.02, .08, v[:, 2]) * (1 - sstep(.34, .44, v[:, 2])) * sstep(.88, .98, v[:, 1]) * (1 - sstep(1.28, 1.36, v[:, 1]))
    side = np.clip(np.abs(n[:, 0]) * 1.4 + np.clip(-n[:, 1], 0, 1), 0, 1)
    ribs = np.clip(np.sin(v[:, 2] * 2 * np.pi / .052), 0, 1) ** 1.5
    d += 0.013 * zone * side * ribs
    m.vertices = v + n * d[:, None]
    return m

EYES = [(-.072, 1.395, .985), (.072, 1.395, .985)]

def skin_colors(v, n):
    mott = fbm(v, 9, 4, 5); fine = fbm(v, 45, 3, 6)
    cav = fbm(v, 30, 2, 2)
    dark = np.array([.060, .045, .040]); pale = np.array([.36, .29, .25])
    face = sstep(.66, .80, v[:, 2]) * sstep(1.10, 1.20, v[:, 1])
    facing = np.clip(.6 * (-n[:, 1]) + .7 * n[:, 2], 0, 1)
    chest = sstep(-.1, .1, v[:, 2]) * (1 - sstep(.45, .6, v[:, 2])) * (1 - sstep(1.34, 1.44, v[:, 1])) * facing
    hands = sstep(.40, .16, v[:, 1]) * sstep(.55, .80, v[:, 2])
    paleness = np.clip(.9 * face + .9 * chest + .95 * hands, 0, 1)
    patch = sstep(.40, .60, mott)
    amt = paleness * (.15 + .85 * patch)
    base = dark[None] * (.55 + 1.1 * mott[:, None])
    col = base * (1 - amt[:, None]) + pale[None] * (.65 + .7 * fine[:, None]) * amt[:, None]
    col *= (.75 + .5 * cav[:, None])
    col[:, 0] += .035 * (1 - cav)            # reddish in crevices
    # dark red eye sockets
    for e in EYES:
        d = np.linalg.norm(v - np.array(e), axis=1)
        m = (1 - sstep(.035, .085, d))[:, None]
        col = col * (1 - m) + np.array([.12, .03, .025]) * m
    # wet red mouth interior
    inmouth = (v[:, 2] > .82) & (np.abs(v[:, 0]) < .085) & (v[:, 1] > 1.0) & (v[:, 1] < 1.25) & (np.abs(n[:, 1]) > .3)
    mm = (inmouth.astype(float) * sstep(.82, .9, v[:, 2]))[:, None]
    col = col * (1 - mm) + np.array([.28, .035, .04]) * mm
    return np.clip(col, 0, 1)

def to_rgba(c): return np.hstack([(np.clip(c, 0, 1) * 255).astype(np.uint8), np.full((len(c), 1), 255, np.uint8)])

body = displace(body)
log("displaced")
high = body.copy()
high.visual = trimesh.visual.ColorVisuals(high, vertex_colors=to_rgba(skin_colors(high.vertices, high.vertex_normals)))

vr = body.simplify_quadric_decimation(face_count=VR_FACES)
vr.fix_normals()
vr.visual = trimesh.visual.ColorVisuals(vr, vertex_colors=to_rgba(skin_colors(vr.vertices, vr.vertex_normals)))
log("decimated", len(vr.faces), "faces")

# ------------------------------------------------------------------ tubes (fingers, toes, claws, teeth)
def tube(points, radii, colors, sections=8):
    pts = np.array(points, float); N = len(pts)
    tang = np.gradient(pts, axis=0); tang /= np.linalg.norm(tang, axis=1)[:, None]
    prev = None; ringsV = []
    ang = np.linspace(0, 2 * np.pi, sections, endpoint=False)
    for i in range(N):
        t = tang[i]
        if prev is None:
            ref = np.array([0, 1., 0]) if abs(t[1]) < .9 else np.array([1., 0, 0])
            nrm = np.cross(t, ref)
        else:
            nrm = prev - t * np.dot(prev, t)
        nrm /= np.linalg.norm(nrm); prev = nrm
        bn = np.cross(t, nrm)
        ringsV.append(pts[i] + radii[i] * (np.outer(np.cos(ang), nrm) + np.outer(np.sin(ang), bn)))
    V = np.vstack(ringsV + [pts[0][None], pts[-1][None]])
    C = np.vstack([np.repeat(np.array(colors)[:, None, :], sections, 1).reshape(-1, 3), np.array(colors[0])[None], np.array(colors[-1])[None]])
    F = []
    for i in range(N - 1):
        for j in range(sections):
            a = i * sections + j; b = i * sections + (j + 1) % sections
            c = (i + 1) * sections + j; d = (i + 1) * sections + (j + 1) % sections
            F += [[a, b, c], [b, d, c]]
    c0 = N * sections; c1 = c0 + 1
    for j in range(sections):
        F.append([c0, (j + 1) % sections, j])
        F.append([c1, (N - 1) * sections + j, (N - 1) * sections + (j + 1) % sections])
    return V, np.array(F), C

class Group:
    def __init__(s): s.V = []; s.F = []; s.C = []; s.n = 0
    def add(s, V, F, C): s.V.append(V); s.F.append(F + s.n); s.C.append(C); s.n += len(V)
    def mesh(s):
        m = trimesh.Trimesh(np.vstack(s.V), np.vstack(s.F), process=False)
        m.visual = trimesh.visual.ColorVisuals(m, vertex_colors=to_rgba(np.vstack(s.C)))
        m.vertex_normals  # cache smooth normals so they get exported
        return m

G_skin, G_claw, G_teeth = Group(), Group(), Group()
PALE = np.array([.36, .29, .25]); CLAW = np.array([.05, .04, .037])

def unit(v): v = np.array(v, float); return v / np.linalg.norm(v)

def claw(p, d, length, r0, curl=.55):
    d = unit(d) ; pts = [np.array(p, float)]
    for i in range(5):
        pts.append(pts[-1] + d * length / 5)
        d = unit(d + np.array([0, -curl / 3, 0]))
    t = np.linspace(0, 1, len(pts))
    rad = r0 * (1 - t ** .9) + .0006
    cols = [CLAW * (1.0 + .6 * ti) for ti in t]
    G_claw.add(*tube(pts, rad, cols, 7))

def digit(base, dirs, lens, rads, claw_len, claw_r, curl=.55):
    pts = [np.array(base, float)]; dv = None
    for dvec, L in zip(dirs, lens):
        dv = unit(dvec); pts.append(pts[-1] + dv * L)
    k = rng.uniform(.9, 1.1)
    cols = [PALE * k * (1 - .75 * (i / (len(pts) - 1)) ** 1.5) for i in range(len(pts))]
    G_skin.add(*tube(pts, rads, cols, 8))
    claw(pts[-1], dv + np.array([0, -.45, 0]), claw_len, claw_r, curl)

for s in (-1, 1):
    # hands: 4 long fingers + thumb, claws touching the ground
    for off, sc in zip((-.048, -.016, .016, .048), (.9, 1.12, 1.05, .82)):
        sp = off * 5
        digit((s*.47 + off, .085, 1.04),
              [(sp, .12, 1), (sp*1.2, -.08, 1), (sp*1.5, -.45, 1)],
              [.115*sc, .105*sc, .085*sc], [.031, .028, .024, .020], .085, .0185)
    digit((s*.41, .085, .99), [(-s*.25, .05, 1), (-s*.2, -.3, 1)], [.085, .075], [.032, .027, .022], .065, .016)
    # feet
    for off, sc in zip((-.05, -.017, .017, .05), (.8, 1.0, 1.0, .8)):
        digit((s*.30 + off, .06, -.35), [(off*4, .05, 1), (off*5, -.4, 1)], [.07*sc, .055*sc],
              [.027, .023, .019], .06, .014)
    digit((s*.30 - s*.07, .06, -.38), [(-s*.8, .02, 1), (-s*.7, -.3, 1)], [.06, .05], [.03, .025, .02], .05, .014)

# teeth
def scan_up(x, z, ya, yb, n=240):
    ys = np.linspace(ya, yb, n)
    P = np.stack([np.full(n, x), ys, np.full(n, z)], 1).astype(np.float32)
    idx = np.where(field(P) < 0)[0]
    return ys[idx[0]] if len(idx) else None

def tooth(base, tip, r=.0065):
    cols = [np.array([.30, .24, .17]), np.array([.62, .57, .47]), np.array([.80, .76, .66])]
    mid = (np.array(base) + np.array(tip)) / 2
    G_teeth.add(*tube([base, mid, tip], [r, r*.75, .0004], cols, 6))

for th in np.linspace(-1.35, 1.35, 13):                      # upper front arc
    x, z = .068 * np.sin(th), .99 + .04 * np.cos(th)
    y = scan_up(x, z, 1.05, 1.40)
    if y is None: continue
    L = (.06 if abs(abs(th) - .75) < .2 else .036) * rng.uniform(.85, 1.15)
    tooth((x, y + .006, z), (x * .9, y - L, z + .004))
for s in (-1, 1):
    for z in np.linspace(.88, .97, 4):                       # upper sides
        x = s * .07; y = scan_up(x, z, 1.05, 1.40)
        if y is None: continue
        L = .04 * rng.uniform(.8, 1.2)
        tooth((x, y + .006, z), (x * .85, y - L, z))
for th in np.linspace(-1.3, 1.3, 7):                         # lower front arc (points up)
    x, z = .03 * np.sin(th), .985 + .025 * np.cos(th)
    ys = np.linspace(1.19, .85, 240)
    P = np.stack([np.full(240, x), ys, np.full(240, z)], 1).astype(np.float32)
    idx = np.where(field(P) < 0)[0]
    if not len(idx): continue
    y = ys[idx[0]]; L = .045 * rng.uniform(.85, 1.2)
    tooth((x, y - .006, z), (x * .9, y + L, z + .012))
for s in (-1, 1):
    for z in np.linspace(.87, .98, 5):                       # lower sides
        t = (z - .76) / .21; x = s * (.10 - .055 * t)
        ys = np.linspace(1.19, .85, 240)
        P = np.stack([np.full(240, x), ys, np.full(240, z)], 1).astype(np.float32)
        idx = np.where(field(P) < 0)[0]
        if not len(idx): continue
        y = ys[idx[0]]; L = .04 * rng.uniform(.8, 1.2)
        tooth((x, y - .006, z), (x * .85, y + L, z + .006))
log("tubes/teeth built")

# eyes
eyes = []
for e in EYES:
    m = trimesh.creation.icosphere(subdivisions=3, radius=.04); m.apply_translation(e); eyes.append(m)
eyes = trimesh.util.concatenate(eyes)
eyes.visual = trimesh.visual.ColorVisuals(eyes, vertex_colors=np.tile([255, 255, 255, 255], (len(eyes.vertices), 1)).astype(np.uint8))
eyes.vertex_normals

# ------------------------------------------------------------------ export
from pygltflib import GLTF2, Material, PbrMetallicRoughness

MATS = {  # name: (roughness, emissive_strength)
    'body': (.62, 0), 'fingers_toes': (.6, 0), 'claws': (.4, 0), 'teeth': (.3, 0), 'eyes': (.2, 8)}

def export(body_mesh, path):
    sc = trimesh.Scene()
    sc.add_geometry(body_mesh, node_name='body', geom_name='body')
    sc.add_geometry(G_skin.mesh(), node_name='fingers_toes', geom_name='fingers_toes')
    sc.add_geometry(G_claw.mesh(), node_name='claws', geom_name='claws')
    sc.add_geometry(G_teeth.mesh(), node_name='teeth', geom_name='teeth')
    sc.add_geometry(eyes, node_name='eyes', geom_name='eyes')
    sc.export(path)
    g = GLTF2().load(path)
    g.materials = []; order = list(MATS)
    for name in order:
        rough, em = MATS[name]
        mat = Material(name=name, pbrMetallicRoughness=PbrMetallicRoughness(
            baseColorFactor=[1, 1, 1, 1], metallicFactor=0.0, roughnessFactor=rough))
        if em:
            mat.emissiveFactor = [1, 1, 1]
            mat.extensions = {"KHR_materials_emissive_strength": {"emissiveStrength": em}}
            if "KHR_materials_emissive_strength" not in g.extensionsUsed:
                g.extensionsUsed.append("KHR_materials_emissive_strength")
        g.materials.append(mat)
    for node in g.nodes:
        if node.mesh is None: continue
        idx = order.index(node.name)
        for prim in g.meshes[node.mesh].primitives: prim.material = idx
    g.save(path)

export(vr, "/home/claude/out/monster_VR.glb")
export(high, "/home/claude/out/monster_high.glb")
tri = lambda m: len(m.faces)
log("exported. tris: VR body", tri(vr), "| high body", tri(high), "| extras",
    len(G_skin.mesh().faces) + len(G_claw.mesh().faces) + len(G_teeth.mesh().faces) + len(eyes.faces))
