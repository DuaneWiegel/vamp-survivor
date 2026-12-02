"""Crimson Vigil 3D: procedural low-poly model builder.

Builds every hunter, monster, weapon, pickup and prop out of primitives with Blender's
bmesh API and exports each one as FBX into the Unity project's Resources/Models folder.

Run it with Blender:
    blender --background --python 3d/blender/build_models.py
or with the bpy module from pip (`pip install bpy`):
    python3 3d/blender/build_models.py [--preview]

Conventions the Unity side relies on:
  * The model's front faces -Y in Blender and its feet sit on z = 0.
  * Every model has two empties: "Front" at (0, -1, 0) and "Up" at (0, 0, 1). Unity reads them to
    undo any axis or unit conversion, so the FBX settings can't break orientation or scale.
  * Parts that animate are separate child objects with their origin on the joint:
    LegL/LegR, ArmL/ArmR, Head, Body, WingL/WingR, Flame.
  * Material names encode the look: C_rrggbb is a solid colour, G_rrggbb glows,
    T_rrggbb is translucent.
"""

import math
import os
import sys

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT_DIR = os.path.join(ROOT, 'unity', 'Assets', 'Resources', 'Models')
PREVIEW_DIR = os.path.join(HERE, 'previews')

PI = math.pi


# --------------------------------------------------------------------------- materials
def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hex_rgb(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def mat(h, kind='C'):
    """Get or create a material. kind: C solid, G glowing, T translucent."""
    name = '%s_%s' % (kind, h.lstrip('#').lower())
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    rgb = tuple(srgb_to_linear(c) for c in hex_rgb(h))
    m.diffuse_color = (*rgb, 1.0)
    try:
        m.use_nodes = True
    except Exception:
        pass
    nt = m.node_tree
    bsdf = nt.nodes.get('Principled BSDF') if nt else None
    if bsdf:
        bsdf.inputs['Base Color'].default_value = (*rgb, 1.0)
        bsdf.inputs['Roughness'].default_value = 0.85
        if kind == 'G':
            bsdf.inputs['Emission Color'].default_value = (*rgb, 1.0)
            bsdf.inputs['Emission Strength'].default_value = 2.5
        if kind == 'T':
            bsdf.inputs['Alpha'].default_value = 0.7
    return m


def C(h):
    return mat(h, 'C')


def G(h):
    return mat(h, 'G')


def T(h):
    return mat(h, 'T')


# --------------------------------------------------------------------------- mesh building
class Part:
    """A mesh object assembled from primitives. Coordinates are in model space; the object's
    origin is placed on `pivot` so it can rotate around its joint."""

    def __init__(self, name, pivot=(0, 0, 0)):
        self.name = name
        self.pivot = Vector(pivot)
        self.bm = bmesh.new()
        self.mats = []

    def _mtx(self, loc, rot, scl):
        return Matrix.LocRotScale(Vector(loc) - self.pivot, Euler(rot, 'XYZ'), Vector(scl))

    def _tag(self, verts, m):
        if m not in self.mats:
            self.mats.append(m)
        idx = self.mats.index(m)
        faces = set()
        for v in verts:
            faces.update(v.link_faces)
        for f in faces:
            f.material_index = idx

    def box(self, m, loc, size, rot=(0, 0, 0)):
        r = bmesh.ops.create_cube(self.bm, size=1.0, matrix=self._mtx(loc, rot, size))
        self._tag(r['verts'], m)
        return self

    def cyl(self, m, loc, r1, depth, r2=None, segs=8, rot=(0, 0, 0), scl=(1, 1, 1)):
        r = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r1,
                                  radius2=r1 if r2 is None else r2, depth=depth, matrix=self._mtx(loc, rot, scl))
        self._tag(r['verts'], m)
        return self

    def cone(self, m, loc, r, depth, segs=8, rot=(0, 0, 0), scl=(1, 1, 1)):
        return self.cyl(m, loc, r, depth, r2=0.0, segs=segs, rot=rot, scl=scl)

    def sphere(self, m, loc, r, segs=10, rings=6, scl=(1, 1, 1), rot=(0, 0, 0)):
        res = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=rings, radius=r,
                                        matrix=self._mtx(loc, rot, scl))
        self._tag(res['verts'], m)
        return self

    def ico(self, m, loc, r, sub=1, scl=(1, 1, 1), rot=(0, 0, 0)):
        res = bmesh.ops.create_icosphere(self.bm, subdivisions=sub, radius=r, matrix=self._mtx(loc, rot, scl))
        self._tag(res['verts'], m)
        return self

    def prism(self, m, pts, depth, loc=(0, 0, 0), rot=(0, 0, 0), scl=(1, 1, 1)):
        """Extrude a polygon drawn in the XZ plane along Y."""
        M = self._mtx(loc, rot, scl)
        h = depth / 2
        a = [self.bm.verts.new(M @ Vector((x, -h, z))) for x, z in pts]
        b = [self.bm.verts.new(M @ Vector((x, h, z))) for x, z in pts]
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))
        n = len(pts)
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], b[i], b[j], a[j]))
        self._tag(a + b, m)
        return self

    def build(self, parent):
        bm = self.bm
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        me = bpy.data.meshes.new(self.name)
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(m)
        for p in me.polygons:
            p.use_smooth = False
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.parent = parent
        ob.location = self.pivot
        return ob


class Model:
    def __init__(self, name):
        self.name = name
        self.root = bpy.data.objects.new(name, None)
        self.root.empty_display_size = 0.3
        bpy.context.scene.collection.objects.link(self.root)
        self.parts = {}
        for marker, loc in (('Front', (0, -1, 0)), ('Up', (0, 0, 1))):
            e = bpy.data.objects.new(marker, None)
            e.empty_display_size = 0.05
            bpy.context.scene.collection.objects.link(e)
            e.parent = self.root
            e.location = loc

    def part(self, name, pivot=(0, 0, 0)):
        p = self.parts.get(name)
        if not p:
            p = self.parts[name] = Part(name, pivot)
        return p

    def finish(self):
        for p in self.parts.values():
            p.build(self.root)
        return self.root


def mirror(fn):
    """Call fn(side) for side -1 (left, +X is right) and +1."""
    for s in (-1, 1):
        fn(s)


# --------------------------------------------------------------------------- hunters
HUNTERS = {
    'mara': {'H': '#3a2350', 'S': '#f1c9a5', 'E': '#1a0f1a', 'C': '#6a2c91', 'D': '#3f1a5c', 'W': '#e0b84a', 'B': '#2b1b24'},
    'corvin': {'H': '#3c3c3c', 'S': '#d9b394', 'E': '#111111', 'C': '#3d4a3a', 'D': '#262f25', 'W': '#a0a0a0', 'B': '#1e1a16'},
    'ysolde': {'H': '#c98a2e', 'S': '#f4d2b4', 'E': '#2a1a10', 'C': '#a4402a', 'D': '#6e2618', 'W': '#ffd23f', 'B': '#3a2016'},
    'wren': {'H': '#e8e4dc', 'S': '#e9c3a0', 'E': '#1a2a1a', 'C': '#2f5a34', 'D': '#1d3a21', 'W': '#e8e4dc', 'B': '#2a2018'},
    'tobiah': {'H': '#8a2a2a', 'S': '#c99a78', 'E': '#111111', 'C': '#2a4a7a', 'D': '#1a2e4e', 'W': '#d0d8e8', 'B': '#1a1a22'},
    'brann': {'H': '#6a3a1a', 'S': '#d8a880', 'E': '#111111', 'C': '#7a2a22', 'D': '#4a1a14', 'W': '#c8a060', 'B': '#2a1a10'},
    'odile': {'H': '#1e2a4a', 'S': '#e8d0c0', 'E': '#40e0ff', 'C': '#3a5a9a', 'D': '#22365e', 'W': '#8fd4ff', 'B': '#151a2a'},
    'fen': {'H': '#2e5a52', 'S': '#e0b896', 'E': '#111111', 'C': '#4a3a6a', 'D': '#2e2446', 'W': '#7fe0c0', 'B': '#201a24'},
}


def hero_base(m, p, wide=1.0, hair=True):
    def leg(s):
        L = m.part('LegL' if s < 0 else 'LegR', (0.12 * s, 0, 0.5))
        L.box(C(p['D']), (0.12 * s, 0, 0.3), (0.16, 0.18, 0.42))
        L.box(C(p['B']), (0.12 * s, -0.03, 0.07), (0.19, 0.27, 0.14))
    mirror(leg)
    body = m.part('Body', (0, 0, 0.5))
    body.box(C(p['C']), (0, 0, 0.8), (0.46 * wide, 0.3, 0.5))
    body.box(C(p['D']), (0, 0, 0.57), (0.48 * wide, 0.32, 0.08))
    body.box(C(p['W']), (0, -0.165, 0.57), (0.08, 0.02, 0.07))
    body.box(C(p['D']), (0, 0, 1.06), (0.3, 0.26, 0.05))
    head = m.part('Head', (0, 0, 1.05))
    head.box(C(p['S']), (0, 0, 1.27), (0.42, 0.38, 0.4))
    mirror(lambda s: head.box(C(p['E']) if p['E'] != '#40e0ff' else G(p['E']), (0.09 * s, -0.19, 1.27), (0.06, 0.02, 0.08)))
    if hair:
        head.box(C(p['H']), (0, 0, 1.47), (0.46, 0.42, 0.12))
        head.box(C(p['H']), (0, 0.17, 1.33), (0.46, 0.1, 0.3))
        mirror(lambda s: head.box(C(p['H']), (0.21 * s, 0.02, 1.36), (0.06, 0.36, 0.16)))

    def arm(s):
        A = m.part('ArmL' if s < 0 else 'ArmR', (0.3 * wide * s, 0, 0.98))
        A.box(C(p['C']), (0.31 * wide * s, 0, 0.83), (0.13, 0.15, 0.34))
        A.box(C(p['S']), (0.31 * wide * s, 0, 0.61), (0.12, 0.12, 0.11))
    mirror(arm)
    return body, head


def hunter_mara(m, p):
    body, head = hero_base(m, p)
    head.cyl(C(p['H']), (0, 0, 1.5), 0.38, 0.04, segs=12)
    head.cyl(C(p['W']), (0, 0, 1.55), 0.21, 0.06, segs=10)
    head.cyl(C(p['H']), (0, 0.04, 1.78), 0.2, 0.5, r2=0.0, segs=10, rot=(0.25, 0, 0))
    body.prism(C(p['D']), [(-0.27, 1.06), (0.27, 1.06), (0.34, 0.42), (-0.34, 0.42)], 0.05, loc=(0, 0.18, 0))
    arm = m.parts['ArmR']
    arm.box(C(p['W']), (0.31, -0.04, 0.58), (0.06, 0.1, 0.05))
    arm.box(G('#b070ff'), (0.31, -0.32, 0.58), (0.035, 0.5, 0.08))


def hunter_corvin(m, p):
    body, head = hero_base(m, p)
    head.box(C(p['H']), (0, 0.01, 1.5), (0.48, 0.46, 0.1))
    head.box(C(p['H']), (0, -0.26, 1.46), (0.34, 0.14, 0.03))
    body.box(C('#6a2a2a'), (0, -0.02, 1.0), (0.4, 0.32, 0.08))
    arm = m.parts['ArmR']
    arm.cyl(C('#6b4a32'), (0.31, -0.08, 0.72), 0.03, 1.05)
    arm.box(C(p['W']), (0.31, -0.08, 0.18), (0.2, 0.03, 0.24))
    arm.box(C('#6b4a32'), (0.31, -0.08, 1.24), (0.14, 0.04, 0.04))


def hunter_ysolde(m, p):
    body, head = hero_base(m, p)
    head.sphere(C(p['H']), (0, 0.2, 1.55), 0.12)
    body.cyl(C(p['C']), (0, 0, 0.42), 0.32, 0.42, r2=0.22, segs=10)
    arm = m.parts['ArmL']
    arm.box(C('#3a2a1e'), (-0.31, -0.06, 0.5), (0.14, 0.14, 0.03))
    arm.box(G(p['W']), (-0.31, -0.06, 0.41), (0.11, 0.11, 0.15))
    arm.box(C('#3a2a1e'), (-0.31, -0.06, 0.32), (0.14, 0.14, 0.03))
    arm.cyl(C('#3a2a1e'), (-0.31, -0.06, 0.55), 0.015, 0.08)


def hunter_wren(m, p):
    body, head = hero_base(m, p, hair=False)
    head.box(C(p['H']), (0, 0.05, 1.3), (0.5, 0.4, 0.5))
    head.box(C('#1d3a21'), (0, 0.05, 1.56), (0.52, 0.42, 0.06))
    head.box(C(p['H']), (0, 0.18, 1.0), (0.52, 0.12, 0.3))
    body.cyl(C(p['C']), (0, 0, 0.34), 0.34, 0.6, r2=0.25, segs=10)
    body.box(C(p['W']), (0, -0.16, 0.85), (0.06, 0.02, 0.24))
    body.box(C(p['W']), (0, -0.16, 0.9), (0.16, 0.02, 0.05))
    arm = m.parts['ArmR']
    arm.cyl(C('#4a3a20'), (0.31, -0.05, 0.62), 0.025, 0.9, rot=(0.15, 0, 0))
    for i in range(4):
        a = i * 1.6
        arm.cone(C('#3c8a3c'), (0.31 + 0.05 * math.cos(a), -0.05 + 0.05 * math.sin(a), 0.8 + i * 0.1), 0.025, 0.1, segs=4,
                 rot=(0, PI / 2, a))


def hunter_tobiah(m, p):
    body, head = hero_base(m, p)
    head.box(C(p['H']), (0, 0, 1.42), (0.45, 0.41, 0.07))
    head.box(C(p['H']), (0, 0.24, 1.4), (0.1, 0.1, 0.1))
    head.box(C(p['H']), (0.05, 0.3, 1.33), (0.06, 0.04, 0.16), rot=(0, 0.3, 0))
    body.box(C('#8a6a3a'), (0, -0.01, 0.82), (0.47, 0.31, 0.06), rot=(0, 0.5, 0))
    for i in range(3):
        body.box(C(p['W']), (-0.12 + i * 0.12, -0.17, 0.66), (0.03, 0.02, 0.16))
    arm = m.parts['ArmR']
    arm.box(C(p['W']), (0.31, -0.22, 0.6), (0.03, 0.3, 0.06))
    arm.box(C('#3a2a1e'), (0.31, -0.04, 0.6), (0.08, 0.06, 0.06))


def hunter_brann(m, p):
    body, head = hero_base(m, p, wide=1.15)
    head.box(C(p['H']), (0, -0.2, 1.14), (0.38, 0.08, 0.22))
    head.box(C(p['H']), (0, -0.21, 1.2), (0.2, 0.04, 0.05))
    body.box(C('#3a1a10'), (-0.05, -0.155, 0.83), (0.5, 0.02, 0.06), rot=(0, 0.8, 0))
    arm = m.parts['ArmR']
    arm.cyl(C('#8a6a3a'), (0.35, -0.08, 0.7), 0.03, 0.85)
    arm.prism(C('#b8b8c0'), [(0, 0), (0.28, -0.08), (0.3, 0.16), (0, 0.1)], 0.04, loc=(0.35, -0.08, 1.0), rot=(0, 0, PI / 2))


def hunter_odile(m, p):
    body, head = hero_base(m, p, hair=False)
    head.box(C(p['H']), (0, 0.05, 1.32), (0.5, 0.42, 0.52))
    head.cone(C(p['H']), (0, 0.22, 1.5), 0.14, 0.4, segs=6, rot=(-1.9, 0, 0))
    body.cyl(C(p['D']), (0, 0, 0.36), 0.33, 0.55, r2=0.24, segs=10)
    arm = m.parts['ArmR']
    arm.cyl(C('#3a2a4a'), (0.31, -0.05, 0.75), 0.025, 1.4)
    arm.cyl(G(p['W']), (0.31, -0.05, 1.42), 0.03, 0.16, r2=0.12, segs=10, rot=(PI, 0, 0))
    arm.sphere(G('#ffffff'), (0.31, -0.05, 1.32), 0.04)


def hunter_fen(m, p):
    body, head = hero_base(m, p)
    head.box(C('#3a2a1e'), (0, -0.02, 1.4), (0.47, 0.4, 0.05))
    mirror(lambda s: head.cyl(G(p['W']), (0.1 * s, -0.2, 1.4), 0.07, 0.05, segs=10, rot=(PI / 2, 0, 0)))
    body.box(C(p['D']), (0, 0, 0.45), (0.5, 0.34, 0.25))
    body.sphere(G(p['W']), (0.2, -0.17, 0.55), 0.08)
    body.cyl(C('#8a6a3a'), (0.2, -0.17, 0.66), 0.025, 0.06)
    arm = m.parts['ArmL']
    arm.sphere(G('#9a5aff'), (-0.31, -0.06, 0.52), 0.08)
    arm.cyl(C('#d0d0d8'), (-0.31, -0.06, 0.62), 0.03, 0.08)


# --------------------------------------------------------------------------- monsters
def enemy_bat(m):
    P, M, R = '#5b2a6e', '#3a1847', '#ff3b3b'
    body = m.part('Body', (0, 0, 1.0))
    body.sphere(C(P), (0, 0, 1.0), 0.17, scl=(1, 0.9, 1.1))
    body.sphere(C(P), (0, -0.12, 1.12), 0.12)
    mirror(lambda s: body.cone(C(M), (0.07 * s, -0.1, 1.26), 0.05, 0.14, segs=4))
    mirror(lambda s: body.box(G(R), (0.045 * s, -0.225, 1.14), (0.04, 0.02, 0.04)))
    mirror(lambda s: body.cone(C('#f0e8d8'), (0.03 * s, -0.22, 1.05), 0.015, 0.05, segs=4, rot=(PI, 0, 0)))
    mirror(lambda s: body.cone(C(M), (0.06 * s, 0.02, 0.83), 0.03, 0.1, segs=4, rot=(PI, 0, 0)))
    pts = [(0, 0.08), (0.25, 0.2), (0.55, 0.14), (0.66, -0.04), (0.5, -0.0), (0.4, -0.14), (0.26, -0.04), (0.12, -0.12), (0, -0.06)]

    def wing(s):
        W = m.part('WingL' if s < 0 else 'WingR', (0.12 * s, 0.02, 1.02))
        W.prism(C(M), [(x * s, z) for x, z in (pts if s > 0 else list(reversed(pts)))], 0.03, loc=(0.12 * s, 0.02, 1.02))
        W.cyl(C(P), (0.12 * s + 0.3 * s, 0.02, 1.13), 0.02, 0.55, rot=(0, PI / 2 - 0.35 * s, 0))
    mirror(wing)


def enemy_ghoul(m):
    G_, D, Tn, Y = '#7a9a5a', '#3e5230', '#5a4636', '#e8e04a'

    def leg(s):
        L = m.part('LegL' if s < 0 else 'LegR', (0.14 * s, 0, 0.42))
        L.box(C(Tn), (0.14 * s, 0, 0.25), (0.15, 0.17, 0.36))
        L.box(C(G_), (0.14 * s, -0.04, 0.05), (0.15, 0.24, 0.1))
    mirror(leg)
    body = m.part('Body', (0, 0, 0.42))
    body.box(C(G_), (0, -0.05, 0.72), (0.48, 0.32, 0.5), rot=(0.4, 0, 0))
    body.box(C(Tn), (0, -0.0, 0.5), (0.5, 0.34, 0.22))
    for i in range(5):
        body.cone(C(D), (-0.2 + i * 0.1, 0.0, 0.36), 0.05, 0.14, segs=4, rot=(PI, 0, 0))
    body.box(C(D), (0, 0.06, 0.95), (0.3, 0.2, 0.14), rot=(0.4, 0, 0))
    head = m.part('Head', (0, -0.15, 0.95))
    head.box(C(G_), (0, -0.28, 1.0), (0.34, 0.32, 0.32))
    head.box(C(D), (0, -0.28, 1.18), (0.36, 0.34, 0.06))
    mirror(lambda s: head.box(G(Y), (0.08 * s, -0.445, 1.03), (0.07, 0.02, 0.06)))
    head.box(C('#1a1a10'), (0, -0.445, 0.92), (0.16, 0.02, 0.05))
    mirror(lambda s: head.cone(C('#f0e8d8'), (0.05 * s, -0.45, 0.9), 0.015, 0.05, segs=4, rot=(PI, 0, 0)))

    def arm(s):
        A = m.part('ArmL' if s < 0 else 'ArmR', (0.28 * s, -0.12, 0.92))
        A.box(C(G_), (0.3 * s, -0.25, 0.72), (0.11, 0.12, 0.46), rot=(0.5, 0, 0))
        for k in (-1, 0, 1):
            A.cone(C('#e8e2d0'), (0.3 * s + k * 0.035, -0.4, 0.48), 0.015, 0.1, segs=4, rot=(PI - 0.4, 0, 0))
    mirror(arm)


def enemy_skeleton(m):
    W, Gr, K = '#e8e2d0', '#a8a290', '#2a1f1f'

    def leg(s):
        L = m.part('LegL' if s < 0 else 'LegR', (0.11 * s, 0, 0.55))
        L.cyl(C(W), (0.11 * s, 0, 0.42), 0.035, 0.26, segs=6)
        L.sphere(C(Gr), (0.11 * s, 0, 0.28), 0.05, segs=6, rings=4)
        L.cyl(C(W), (0.11 * s, 0, 0.16), 0.03, 0.24, segs=6)
        L.box(C(W), (0.11 * s, -0.04, 0.03), (0.09, 0.18, 0.05))
    mirror(leg)
    body = m.part('Body', (0, 0, 0.55))
    body.box(C(Gr), (0, 0, 0.58), (0.3, 0.14, 0.09))
    body.cyl(C(Gr), (0, 0.03, 0.78), 0.035, 0.42, segs=6)
    for i in range(4):
        w = 0.4 - abs(i - 1.2) * 0.05
        body.box(C(W), (0, -0.0, 0.8 + i * 0.075), (w, 0.24, 0.035))
    body.box(C(W), (0, -0.12, 0.9), (0.05, 0.03, 0.25))
    body.box(C(W), (0, 0, 1.08), (0.44, 0.16, 0.05))
    head = m.part('Head', (0, 0, 1.1))
    head.box(C(W), (0, -0.01, 1.3), (0.34, 0.32, 0.3))
    head.box(C(W), (0, -0.04, 1.13), (0.24, 0.24, 0.08))
    mirror(lambda s: head.box(C(K), (0.08 * s, -0.17, 1.31), (0.09, 0.02, 0.09)))
    mirror(lambda s: head.box(G('#ff5040'), (0.08 * s, -0.175, 1.31), (0.03, 0.02, 0.03)))
    head.box(C(K), (0, -0.17, 1.22), (0.04, 0.02, 0.05))
    for i in range(4):
        head.box(C(K), (-0.075 + i * 0.05, -0.165, 1.13), (0.012, 0.02, 0.05))

    def arm(s):
        A = m.part('ArmL' if s < 0 else 'ArmR', (0.23 * s, 0, 1.05))
        A.cyl(C(W), (0.24 * s, 0, 0.9), 0.028, 0.28, segs=6)
        A.cyl(C(W), (0.24 * s, -0.04, 0.66), 0.025, 0.24, segs=6, rot=(0.3, 0, 0))
        A.box(C(W), (0.24 * s, -0.08, 0.53), (0.06, 0.06, 0.07))
    mirror(arm)
    arm = m.parts['ArmR']
    arm.box(C('#7a6a5a'), (0.24, -0.4, 0.53), (0.04, 0.6, 0.08))
    arm.box(C('#5a4a3a'), (0.24, -0.1, 0.53), (0.16, 0.04, 0.04))


def enemy_wraith(m):
    L, B, K = '#cfe6ff', '#8fb4e0', '#28304a'
    body = m.part('Body', (0, 0, 0.9))
    body.cyl(T(B), (0, 0, 0.85), 0.42, 1.05, r2=0.17, segs=10)
    for i in range(8):
        a = i * PI / 4
        body.cone(T(B), (0.34 * math.cos(a), 0.34 * math.sin(a), 0.26), 0.09, 0.26, segs=4, rot=(PI, 0, 0))
    head = m.part('Head', (0, 0, 1.3))
    head.sphere(T(B), (0, 0.02, 1.48), 0.26, scl=(1, 1, 1.15))
    head.cone(T(B), (0, 0.14, 1.72), 0.12, 0.3, segs=6, rot=(-0.7, 0, 0))
    head.sphere(C(K), (0, -0.09, 1.45), 0.19, scl=(1, 0.8, 1.1))
    mirror(lambda s: head.box(G(L), (0.07 * s, -0.25, 1.48), (0.06, 0.02, 0.035)))

    def arm(s):
        A = m.part('ArmL' if s < 0 else 'ArmR', (0.2 * s, 0, 1.2))
        A.cyl(T(B), (0.3 * s, -0.18, 1.08), 0.09, 0.42, r2=0.05, segs=6, rot=(1.2, 0, 0))
        for k in (-1, 0, 1):
            A.cone(C(L), (0.3 * s + 0.03 * k, -0.42, 0.98), 0.012, 0.12, segs=4, rot=(PI / 2 + 0.4, 0, 0))
    mirror(arm)


def enemy_cultist(m):
    R, D, K, Y, S = '#7a1424', '#4a0a14', '#1a0a10', '#ffcc33', '#8a6a3a'
    body = m.part('Body', (0, 0, 0.5))
    body.cyl(C(R), (0, 0, 0.5), 0.36, 1.0, r2=0.2, segs=10)
    body.cyl(C(S), (0, 0, 0.62), 0.27, 0.05, segs=10)
    body.box(C(Y), (0, -0.22, 0.75), (0.08, 0.04, 0.12))
    body.box(C(D), (0, -0.02, 1.0), (0.46, 0.3, 0.14))
    head = m.part('Head', (0, 0, 1.05))
    head.cyl(C(D), (0, 0.02, 1.26), 0.22, 0.4, r2=0.1, segs=8)
    head.cone(C(D), (0, 0.08, 1.52), 0.11, 0.25, segs=8, rot=(-0.4, 0, 0))
    head.sphere(C(K), (0, -0.12, 1.24), 0.13, scl=(1, 0.6, 1.1))
    mirror(lambda s: head.box(G(Y), (0.05 * s, -0.2, 1.26), (0.045, 0.02, 0.03)))

    def arm(s):
        A = m.part('ArmL' if s < 0 else 'ArmR', (0.26 * s, 0, 1.0))
        A.cyl(C(R), (0.3 * s, -0.05, 0.82), 0.08, 0.36, r2=0.06, segs=6, rot=(0.2, 0, 0))
        A.box(C('#e0c0a0'), (0.3 * s, -0.09, 0.62), (0.07, 0.07, 0.07))
    mirror(arm)
    arm = m.parts['ArmR']
    arm.cyl(C(S), (0.3, -0.1, 0.8), 0.022, 1.4)
    arm.sphere(G(Y), (0.3, -0.1, 1.55), 0.07)
    arm.cyl(C('#5a3a1a'), (0.3, -0.1, 1.47), 0.04, 0.05)


def enemy_werewolf(m):
    F, D, E, W = '#6b4a32', '#3f2a1c', '#ff3030', '#f0e8d8'

    def leg(s):
        L = m.part('LegL' if s < 0 else 'LegR', (0.2 * s, 0.05, 0.85))
        L.box(C(F), (0.2 * s, -0.02, 0.65), (0.22, 0.26, 0.42), rot=(-0.35, 0, 0))
        L.box(C(D), (0.2 * s, 0.08, 0.28), (0.16, 0.18, 0.4), rot=(0.3, 0, 0))
        L.box(C(D), (0.2 * s, -0.06, 0.05), (0.2, 0.3, 0.1))
        for k in (-1, 0, 1):
            L.cone(C(W), (0.2 * s + 0.06 * k, -0.22, 0.04), 0.02, 0.08, segs=4, rot=(PI / 2, 0, 0))
    mirror(leg)
    body = m.part('Body', (0, 0, 0.85))
    body.box(C(F), (0, -0.08, 1.35), (0.72, 0.5, 0.66), rot=(0.35, 0, 0))
    body.box(C('#8a6a4e'), (0, -0.3, 1.32), (0.44, 0.08, 0.4), rot=(0.35, 0, 0))
    body.box(C(D), (0, 0, 0.95), (0.5, 0.38, 0.3))
    body.cone(C(F), (0, 0.32, 0.9), 0.1, 0.55, segs=6, rot=(-2.2, 0, 0))
    for i in range(4):
        body.cone(C(D), (-0.15 + i * 0.1, 0.15, 1.62), 0.05, 0.16, segs=4, rot=(-0.5, 0, 0))
    head = m.part('Head', (0, -0.25, 1.65))
    head.box(C(F), (0, -0.38, 1.75), (0.38, 0.34, 0.32))
    head.box(C(D), (0, -0.62, 1.68), (0.2, 0.26, 0.16))
    head.box(C('#1a1010'), (0, -0.76, 1.73), (0.08, 0.03, 0.06))
    mirror(lambda s: head.cone(C(F), (0.13 * s, -0.33, 1.98), 0.07, 0.2, segs=4))
    mirror(lambda s: head.box(G(E), (0.1 * s, -0.56, 1.8), (0.06, 0.02, 0.04)))
    mirror(lambda s: head.cone(C(W), (0.06 * s, -0.7, 1.59), 0.018, 0.07, segs=4, rot=(PI, 0, 0)))

    def arm(s):
        A = m.part('ArmL' if s < 0 else 'ArmR', (0.42 * s, -0.15, 1.55))
        A.box(C(F), (0.46 * s, -0.25, 1.3), (0.18, 0.2, 0.5), rot=(0.4, 0, 0))
        A.box(C(D), (0.48 * s, -0.42, 0.95), (0.15, 0.16, 0.4), rot=(0.2, 0, 0))
        for k in (-1, 0, 1):
            A.cone(C(W), (0.48 * s + 0.05 * k, -0.5, 0.7), 0.02, 0.14, segs=4, rot=(PI - 0.3, 0, 0))
    mirror(arm)


def enemy_golem(m):
    S, D, M, E = '#7d7f8a', '#4f5160', '#4f7a3a', '#ff9a2a'

    def leg(s):
        L = m.part('LegL' if s < 0 else 'LegR', (0.32 * s, 0, 0.6))
        L.ico(C(D), (0.32 * s, 0, 0.32), 0.3, scl=(1, 1, 1.1))
    mirror(leg)
    body = m.part('Body', (0, 0, 0.6))
    body.ico(C(S), (0, 0, 1.3), 0.72, scl=(1.15, 0.9, 0.95))
    body.ico(C(M), (0, 0.05, 1.82), 0.45, scl=(1.4, 1.1, 0.4))
    body.ico(C(M), (0.5, 0.1, 1.62), 0.22, scl=(1, 1, 0.5))
    body.ico(C(S), (-0.45, 0.25, 1.7), 0.3)
    body.box(G(E), (0, -0.63, 1.2), (0.16, 0.06, 0.32), rot=(0, 0.3, 0))
    body.box(G(E), (0.04, -0.6, 1.05), (0.1, 0.06, 0.18), rot=(0, -0.5, 0))
    head = m.part('Head', (0, -0.3, 1.9))
    head.ico(C(S), (0, -0.42, 1.98), 0.3, scl=(1.1, 1, 0.9))
    mirror(lambda s: head.box(G(E), (0.11 * s, -0.69, 2.0), (0.09, 0.03, 0.06)))
    head.ico(C(M), (0, -0.4, 2.2), 0.16, scl=(1.3, 1, 0.4))

    def arm(s):
        A = m.part('ArmL' if s < 0 else 'ArmR', (0.78 * s, 0, 1.6))
        A.ico(C(S), (0.88 * s, 0, 1.55), 0.3)
        A.ico(C(D), (0.95 * s, -0.08, 1.05), 0.27, scl=(1, 1, 1.3))
        A.ico(C(S), (0.98 * s, -0.12, 0.55), 0.36)
        A.ico(C(M), (0.92 * s, 0.05, 1.72), 0.15, scl=(1.2, 1.2, 0.5))
    mirror(arm)


def enemy_boss(m):
    Y, K, P, E, Cc, R = '#ffd23f', '#1a1020', '#e8dcd8', '#ff2040', '#7a0f22', '#c0283c'
    body = m.part('Body', (0, 0, 0.0))
    body.cyl(C(Cc), (0, 0, 1.25), 1.0, 2.5, r2=0.48, segs=12)
    body.cyl(C(K), (0, 0, 0.12), 1.05, 0.24, r2=1.0, segs=12)
    for i in range(10):
        a = i * PI / 5 + 0.3
        body.cone(C(Cc), (0.92 * math.cos(a), 0.92 * math.sin(a), 0.18), 0.16, 0.36, segs=4, rot=(PI, 0, 0))
    body.box(C(K), (0, 0, 2.6), (1.4, 0.9, 0.55))
    mirror(lambda s: body.cone(C(K), (0.62 * s, 0, 3.0), 0.16, 0.5, segs=4, rot=(0, -0.4 * s, 0)))
    body.cyl(C(Y), (0, -0.48, 1.5), 0.08, 0.06, segs=8, rot=(PI / 2, 0, 0))
    body.box(C(Y), (0, -0.42, 2.0), (0.14, 0.06, 1.1))
    body.box(C(R), (0, -0.36, 2.15), (0.5, 0.06, 0.55))
    head = m.part('Head', (0, 0, 2.85))
    head.box(C(P), (0, -0.05, 3.25), (0.62, 0.56, 0.68))
    head.box(C(K), (0, -0.05, 2.97), (0.66, 0.6, 0.14))
    mirror(lambda s: head.box(G(E), (0.15 * s, -0.335, 3.3), (0.12, 0.03, 0.08)))
    head.box(C('#5a1020'), (0, -0.335, 3.06), (0.24, 0.03, 0.06))
    mirror(lambda s: head.cone(C(P), (0.08 * s, -0.34, 3.03), 0.03, 0.12, segs=4, rot=(PI, 0, 0)))
    head.cyl(C(Y), (0, -0.05, 3.62), 0.36, 0.14, segs=10)
    for i in range(7):
        a = i * 2 * PI / 7
        head.cone(C(Y), (0.32 * math.cos(a), -0.05 + 0.32 * math.sin(a), 3.82), 0.07, 0.3, segs=4)
    head.sphere(G(E), (0, -0.38, 3.65), 0.06)
    pts = [(0, 0.3), (0.6, 0.9), (1.4, 1.5), (2.3, 1.2), (2.0, 0.6), (1.7, 0.2), (1.25, 0.4), (0.9, -0.3), (0.5, 0.0), (0.0, -0.4)]

    def wing(s):
        W = m.part('WingL' if s < 0 else 'WingR', (0.45 * s, 0.4, 2.65))
        poly = [(x * s, z) for x, z in (pts if s > 0 else list(reversed(pts)))]
        W.prism(C(K), poly, 0.06, loc=(0.45 * s, 0.4, 2.65))
        W.prism(C('#4a0a18'), [(x * 0.8 * s, z * 0.8) for x, z in (pts if s > 0 else list(reversed(pts)))], 0.065,
                loc=(0.5 * s, 0.4, 2.7))
        W.cyl(C(P), (0.45 * s + 0.8 * s, 0.4, 3.64), 0.05, 1.9, rot=(0, (PI / 2 - 0.71) * s, 0))
    mirror(wing)

    def arm(s):
        A = m.part('ArmL' if s < 0 else 'ArmR', (0.75 * s, 0, 2.6))
        A.cyl(C(K), (0.85 * s, -0.1, 2.15), 0.2, 1.0, r2=0.14, segs=8, rot=(0.25, 0, 0))
        A.box(C(P), (0.88 * s, -0.25, 1.62), (0.2, 0.2, 0.2))
        for k in (-1, 0, 1):
            A.cone(C(P), (0.88 * s + 0.07 * k, -0.33, 1.47), 0.03, 0.22, segs=4, rot=(PI - 0.3, 0, 0))
    mirror(arm)


# --------------------------------------------------------------------------- pickups & weapons
def gem(m, col):
    b = m.part('Body', (0, 0, 0.3))
    b.cone(G(col), (0, 0, 0.38), 0.13, 0.16, segs=4)
    b.cone(G(col), (0, 0, 0.22), 0.13, 0.16, segs=4, rot=(PI, 0, 0))


def pickup_heart(m):
    b = m.part('Body', (0, 0, 0.35))
    mirror(lambda s: b.sphere(G('#ff3050'), (0.08 * s, 0, 0.42), 0.1, segs=8))
    b.box(G('#ff3050'), (0, 0, 0.32), (0.18, 0.12, 0.18), rot=(0, PI / 4, 0))
    b.box(G('#ffc0c8'), (-0.08, -0.08, 0.45), (0.04, 0.03, 0.04))


def pickup_coin(m):
    b = m.part('Body', (0, 0, 0.3))
    b.cyl(G('#ffd23f'), (0, 0, 0.3), 0.15, 0.04, segs=12, rot=(PI / 2, 0, 0))
    b.cyl(C('#c08a10'), (0, 0, 0.3), 0.09, 0.05, segs=12, rot=(PI / 2, 0, 0))


def pickup_bag(m):
    b = m.part('Body', (0, 0, 0.0))
    b.sphere(C('#8a5a2a'), (0, 0, 0.2), 0.2, scl=(1, 1, 0.9))
    b.cyl(C('#8a5a2a'), (0, 0, 0.42), 0.07, 0.1, r2=0.11, segs=8)
    b.cyl(C('#ffd23f'), (0, 0, 0.38), 0.08, 0.03, segs=8)
    b.box(G('#ffd23f'), (0, -0.19, 0.2), (0.1, 0.02, 0.1))


def pickup_chest(m):
    b = m.part('Body', (0, 0, 0.0))
    b.box(C('#5a3216'), (0, 0, 0.18), (0.7, 0.46, 0.36))
    b.cyl(C('#6e3e1c'), (0, 0, 0.36), 0.23, 0.7, segs=8, rot=(0, PI / 2, 0), scl=(1, 1, 1))
    for x in (-0.25, 0.25):
        b.box(C('#ffd23f'), (x, 0, 0.2), (0.06, 0.48, 0.38))
        b.cyl(C('#ffd23f'), (x, 0, 0.36), 0.24, 0.06, segs=8, rot=(0, PI / 2, 0))
    b.box(G('#ffd23f'), (0, -0.24, 0.32), (0.1, 0.04, 0.12))


def star_pts(n=5, r1=0.22, r2=0.09):
    pts = []
    for i in range(n * 2):
        r = r1 if i % 2 == 0 else r2
        a = PI / 2 + i * PI / n
        pts.append((math.cos(a) * r, math.sin(a) * r))
    return pts


def pickup_star(m):
    b = m.part('Body', (0, 0, 0.35))
    b.prism(G('#ffd23f'), [(x, z + 0.35) for x, z in star_pts()], 0.07)
    b.prism(G('#fff6b0'), [(x, z + 0.35) for x, z in star_pts(5, 0.11, 0.045)], 0.08)


def pickup_magnet(m):
    b = m.part('Body', (0, 0, 0.3))
    mirror(lambda s: b.box(C('#d02a2a'), (0.11 * s, 0, 0.32), (0.08, 0.08, 0.22)))
    mirror(lambda s: b.box(C('#e8e8e8'), (0.11 * s, 0, 0.47), (0.08, 0.08, 0.08)))
    b.box(C('#d02a2a'), (0, 0, 0.18), (0.3, 0.08, 0.08))


def proj_hex(m, col, light):
    b = m.part('Body', (0, 0, 0.0))
    b.ico(G(col), (0, 0, 0), 0.14, sub=1)
    b.ico(G(light), (0, 0, 0), 0.08, sub=1)
    for i in range(6):
        a = i * PI / 3
        b.cone(G(col), (0.14 * math.cos(a), 0.0, 0.14 * math.sin(a)), 0.04, 0.12, segs=4, rot=(0, -a + PI / 2, 0))
    b.cone(G(col), (0, 0.2, 0), 0.09, 0.3, segs=6, rot=(-PI / 2, 0, 0))


def proj_dagger(m, blade, grip):
    b = m.part('Body', (0, 0, 0.0))
    b.prism(C(blade), [(-0.045, 0), (0, -0.0), (0.045, 0), (0.0, 0)], 0.01)
    b.box(C(blade), (0, -0.2, 0), (0.07, 0.36, 0.015))
    b.cone(C(blade), (0, -0.42, 0), 0.05, 0.1, segs=4, rot=(PI / 2, 0, 0), scl=(1, 1, 1))
    b.box(C('#8a8a90'), (0, -0.01, 0), (0.18, 0.03, 0.03))
    b.box(C(grip), (0, 0.08, 0), (0.04, 0.14, 0.04))
    b.sphere(C(blade), (0, 0.16, 0), 0.03, segs=6, rings=4)


def proj_axe(m, head, handle, scale=1.0):
    b = m.part('Body', (0, 0, 0.0))
    b.cyl(C(handle), (0, 0, 0), 0.03 * scale, 0.7 * scale, segs=6)
    pts = [(0, 0), (0.26, -0.12), (0.32, 0.12), (0.24, 0.3), (0, 0.18)]
    b.prism(C(head), [(x * scale, (z - 0.05) * scale) for x, z in pts], 0.05 * scale, loc=(0.02, 0, 0.12 * scale))
    b.prism(C(head), [(-x * 0.6 * scale, (z - 0.05) * 0.6 * scale) for x, z in reversed(pts)], 0.05 * scale, loc=(-0.02, 0, 0.16 * scale))


def proj_flask(m, glass, liquid, cork):
    b = m.part('Body', (0, 0, 0.0))
    b.sphere(G(liquid), (0, 0, 0), 0.13, segs=10)
    b.cyl(T(glass), (0, 0, 0.17), 0.05, 0.12, segs=8)
    b.cyl(C(cork), (0, 0, 0.25), 0.055, 0.05, segs=8)


def proj_candle(m, flame, inner):
    b = m.part('Body', (0, 0, 0.0))
    b.cyl(C('#e8e0d0'), (0, 0, 0.15), 0.07, 0.3, segs=8)
    b.cyl(C('#c8a060'), (0, 0, 0.01), 0.11, 0.03, segs=10)
    f = m.part('Flame', (0, 0, 0.3))
    f.sphere(G(flame), (0, 0, 0.36), 0.06, scl=(1, 1, 1.6))
    f.sphere(G(inner), (0, 0, 0.35), 0.03, scl=(1, 1, 1.5))


def fx_thornring(m, vine, thorn):
    b = m.part('Body', (0, 0, 0.0))
    n = 28
    for i in range(n):
        a = i * 2 * PI / n
        x, y = math.cos(a), math.sin(a)
        b.box(C(vine), (x, y, 0.06), (0.06, 0.25, 0.06), rot=(0, 0, a))
        if i % 2 == 0:
            b.cone(C(thorn), (x, y, 0.16), 0.05, 0.22, segs=4, rot=(0.6 * math.sin(a), -0.6 * math.cos(a), 0))
        else:
            b.cone(C(thorn), (x * 1.05, y * 1.05, 0.08), 0.035, 0.18, segs=4, rot=(-1.2 * y, 1.2 * x, 0))


# --------------------------------------------------------------------------- props
def prop_brazier(m):
    b = m.part('Body', (0, 0, 0.0))
    b.cyl(C('#4a4550'), (0, 0, 0.08), 0.26, 0.16, r2=0.2, segs=8)
    b.cyl(C('#5a5560'), (0, 0, 0.45), 0.09, 0.62, segs=8)
    b.cyl(C('#3a3540'), (0, 0, 0.82), 0.16, 0.2, r2=0.36, segs=10)
    b.cyl(G('#ff6a1a'), (0, 0, 0.93), 0.32, 0.03, segs=10)
    for i in range(4):
        a = i * PI / 2 + PI / 4
        b.cone(C('#3a3540'), (0.34 * math.cos(a), 0.34 * math.sin(a), 1.0), 0.04, 0.14, segs=4)
    f = m.part('Flame', (0, 0, 0.95))
    f.cone(G('#ff8a1a'), (0, 0, 1.15), 0.22, 0.45, segs=6)
    f.cone(G('#ffd23f'), (0, -0.02, 1.12), 0.13, 0.32, segs=6)
    f.cone(G('#fff0a0'), (0, -0.03, 1.07), 0.06, 0.18, segs=6)


def prop_grave(m):
    b = m.part('Body', (0, 0, 0.0))
    b.box(C('#3a2a1e'), (0, 0.4, 0.04), (0.6, 1.0, 0.1))
    b.box(C('#6a6a78'), (0, 0, 0.42), (0.56, 0.16, 0.72))
    b.cyl(C('#6a6a78'), (0, 0, 0.78), 0.28, 0.16, segs=10, rot=(PI / 2, 0, 0))
    b.box(C('#4a4a58'), (0, -0.085, 0.6), (0.06, 0.02, 0.32))
    b.box(C('#4a4a58'), (0, -0.085, 0.66), (0.22, 0.02, 0.06))
    b.box(C('#5a5a68'), (0, 0, 0.06), (0.66, 0.22, 0.12))


def prop_cross(m):
    b = m.part('Body', (0, 0, 0.0))
    b.box(C('#4a3a2a'), (0, 0, 0.7), (0.12, 0.12, 1.4))
    b.box(C('#4a3a2a'), (0, 0, 1.08), (0.6, 0.11, 0.12))
    b.box(C('#2e2a24'), (0, 0, 0.05), (0.4, 0.4, 0.1))


def prop_bush(m):
    b = m.part('Body', (0, 0, 0.0))
    for (x, y, z, r, c) in ((0, 0, 0.3, 0.38, '#24402a'), (0.3, 0.1, 0.24, 0.28, '#1c3322'), (-0.28, 0.05, 0.22, 0.3, '#2c4c30'),
                            (0.05, -0.2, 0.42, 0.24, '#2c4c30')):
        b.ico(C(c), (x, y, z), r, scl=(1, 1, 0.85))
    b.ico(C('#8a1a2a'), (0.15, -0.3, 0.4), 0.04)
    b.ico(C('#8a1a2a'), (-0.2, -0.22, 0.3), 0.04)


def prop_bones(m):
    b = m.part('Body', (0, 0, 0.0))
    b.cyl(C('#d8d2c0'), (0.1, 0, 0.04), 0.03, 0.5, segs=6, rot=(0, PI / 2, 0.4))
    b.cyl(C('#d8d2c0'), (-0.05, 0.1, 0.04), 0.025, 0.4, segs=6, rot=(0, PI / 2, -0.7))
    b.box(C('#d8d2c0'), (-0.2, -0.1, 0.1), (0.18, 0.18, 0.16))
    mirror(lambda s: b.box(C('#2a1f1f'), (-0.2 + 0.04 * s, -0.19, 0.11), (0.05, 0.02, 0.05)))


def prop_flowers(m):
    b = m.part('Body', (0, 0, 0.0))
    for i, (x, y, c) in enumerate(((0, 0, '#9a3a8a'), (0.15, 0.1, '#c0283c'), (-0.12, 0.08, '#9a3a8a'), (0.05, -0.15, '#d0d0e8'))):
        h = 0.18 + 0.05 * (i % 2)
        b.cyl(C('#2c4c30'), (x, y, h / 2), 0.012, h, segs=4)
        b.ico(G(c) if i == 3 else C(c), (x, y, h + 0.02), 0.05, sub=1)


def prop_mushroom(m):
    b = m.part('Body', (0, 0, 0.0))
    for (x, y, s) in ((0, 0, 1.0), (0.18, 0.1, 0.6), (-0.12, 0.14, 0.5)):
        b.cyl(C('#d8d0c0'), (x, y, 0.12 * s), 0.04 * s, 0.24 * s, segs=6)
        b.sphere(C('#8a2a5a'), (x, y, 0.24 * s), 0.13 * s, segs=8, rings=4, scl=(1, 1, 0.6))
        b.ico(G('#e0a0ff'), (x + 0.06 * s, y - 0.06 * s, 0.3 * s), 0.025 * s, sub=1)


def prop_stump(m):
    b = m.part('Body', (0, 0, 0.0))
    b.cyl(C('#4a3424'), (0, 0, 0.2), 0.3, 0.4, r2=0.26, segs=9)
    b.cyl(C('#8a6a4a'), (0, 0, 0.405), 0.24, 0.01, segs=9)
    for i in range(4):
        a = i * PI / 2 + 0.4
        b.cone(C('#4a3424'), (0.3 * math.cos(a), 0.3 * math.sin(a), 0.06), 0.08, 0.3, segs=4,
               rot=(-1.3 * math.sin(a), 1.3 * math.cos(a), 0))


def prop_deadtree(m):
    b = m.part('Body', (0, 0, 0.0))
    col = C('#2e2420')
    b.cyl(col, (0, 0, 1.2), 0.22, 2.4, r2=0.08, segs=7)
    for (z, a, tilt, ln) in ((1.4, 0.3, 0.9, 1.1), (1.9, 2.6, 0.8, 0.9), (2.2, 4.4, 0.6, 0.7), (1.0, 4.0, 1.0, 0.8)):
        x, y = math.cos(a) * ln * 0.45 * math.sin(tilt), math.sin(a) * ln * 0.45 * math.sin(tilt)
        b.cyl(col, (x, y, z + ln * 0.45 * math.cos(tilt)), 0.07, ln, r2=0.02, segs=5,
              rot=(-tilt * math.sin(a), tilt * math.cos(a), 0))
    for i in range(5):
        a = i * 2 * PI / 5
        b.cone(col, (0.22 * math.cos(a), 0.22 * math.sin(a), 0.08), 0.1, 0.4, segs=4,
               rot=(-1.2 * math.sin(a), 1.2 * math.cos(a), 0))


def prop_rock(m):
    b = m.part('Body', (0, 0, 0.0))
    b.ico(C('#4a4a56'), (0, 0, 0.15), 0.35, scl=(1.2, 1, 0.6))
    b.ico(C('#5a5a66'), (0.25, 0.15, 0.1), 0.2, scl=(1, 1, 0.7))


def prop_fence(m):
    b = m.part('Body', (0, 0, 0.0))
    col = C('#1e1e26')
    for i in range(5):
        x = -0.8 + i * 0.4
        b.box(col, (x, 0, 0.55), (0.05, 0.05, 1.1))
        b.cone(col, (x, 0, 1.15), 0.06, 0.16, segs=4)
    b.box(col, (0, 0, 0.9), (1.7, 0.04, 0.05))
    b.box(col, (0, 0, 0.3), (1.7, 0.04, 0.05))


# --------------------------------------------------------------------------- catalogue
def catalogue():
    items = []
    for hid, pal in HUNTERS.items():
        fn = globals()['hunter_' + hid]
        items.append(('hero_' + hid, 'hero', lambda m, fn=fn, pal=pal: fn(m, pal)))
    for e in ('bat', 'ghoul', 'skeleton', 'wraith', 'cultist', 'werewolf', 'golem', 'boss'):
        items.append(('enemy_' + e, 'enemy', globals()['enemy_' + e]))
    items += [
        ('gem_blue', 'pickup', lambda m: gem(m, '#3f9bff')),
        ('gem_green', 'pickup', lambda m: gem(m, '#3cd05a')),
        ('gem_red', 'pickup', lambda m: gem(m, '#ff3050')),
        ('pickup_heart', 'pickup', pickup_heart),
        ('pickup_coin', 'pickup', pickup_coin),
        ('pickup_bag', 'pickup', pickup_bag),
        ('pickup_chest', 'pickup', pickup_chest),
        ('pickup_star', 'pickup', pickup_star),
        ('pickup_magnet', 'pickup', pickup_magnet),
        ('proj_hexbolt', 'weapon', lambda m: proj_hex(m, '#b070ff', '#f0d8ff')),
        ('proj_hexstorm', 'weapon', lambda m: proj_hex(m, '#ff3366', '#ffd0dc')),
        ('proj_dagger', 'weapon', lambda m: proj_dagger(m, '#d0d8e8', '#3a2a1e')),
        ('proj_quicksilver', 'weapon', lambda m: proj_dagger(m, '#6fe3ff', '#ff5ad0')),
        ('proj_axe', 'weapon', lambda m: proj_axe(m, '#d8d2c0', '#6b4a32')),
        ('proj_cleaver', 'weapon', lambda m: proj_axe(m, '#ffd23f', '#5a2a10', 1.3)),
        ('proj_flask', 'weapon', lambda m: proj_flask(m, '#c0e8ff', '#3f9bff', '#8a6a3a')),
        ('proj_font', 'weapon', lambda m: proj_flask(m, '#e0c8ff', '#7a2cff', '#5a3a8a')),
        ('proj_candle', 'weapon', lambda m: proj_candle(m, '#ffb02a', '#fff6b0')),
        ('proj_vigil', 'weapon', lambda m: proj_candle(m, '#44ccff', '#e0ffff')),
        ('fx_thorns', 'weapon', lambda m: fx_thornring(m, '#2a4a20', '#6a9a4a')),
        ('fx_bramble', 'weapon', lambda m: fx_thornring(m, '#3a1a5a', '#b05ae8')),
    ]
    for p in ('brazier', 'grave', 'cross', 'bush', 'bones', 'flowers', 'mushroom', 'stump', 'deadtree', 'rock', 'fence'):
        items.append(('prop_' + p, 'prop', globals()['prop_' + p]))
    return items


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_fbx(root, path):
    bpy.ops.object.select_all(action='DESELECT')
    for o in [root] + list(root.children_recursive):
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, use_custom_props=False,
        path_mode='AUTO', embed_textures=False)


def render_previews(groups):
    """Line up every model by group and render one picture per group with Cycles on the CPU."""
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 700
    world = bpy.data.worlds.new('World')
    scene.world = world
    world.color = (0.05, 0.04, 0.08)
    try:
        world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.06, 0.05, 0.1, 1)
        world.node_tree.nodes['Background'].inputs['Strength'].default_value = 1.0
    except Exception:
        pass
    sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN'))
    sun.data.energy = 3.0
    sun.rotation_euler = Euler((0.8, 0.2, -0.6))
    scene.collection.objects.link(sun)
    ground = Part('Ground')
    ground.box(C('#1d2a1c'), (0, 0, -0.05), (200, 200, 0.1))
    gobj = ground.build(None)
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam'))
    scene.collection.objects.link(cam)
    scene.camera = cam
    for gname, roots in groups.items():
        for o in scene.collection.objects:
            if o not in (sun, gobj, cam):
                o.hide_render = True
        width = 0.0
        sizes = []
        for r in roots:
            dims = max_extent(r)
            sizes.append(dims)
            width += dims + 0.4
        x = -width / 2
        tallest = 0.0
        for r, d in zip(roots, sizes):
            r.hide_render = False
            for c in r.children_recursive:
                c.hide_render = False
            r.location = (x + d / 2, 0, 0)
            x += d + 0.4
            tallest = max(tallest, height_of(r))
        dist = max(width * 1.5, tallest * 3.4)
        cam.data.lens = 50
        pitch = 0.32
        cam.location = (0, -dist * math.cos(pitch), tallest * 0.5 + dist * math.sin(pitch))
        cam.rotation_euler = Euler((PI / 2 - pitch, 0, 0))
        scene.render.filepath = os.path.join(PREVIEW_DIR, gname + '.png')
        bpy.ops.render.render(write_still=True)
        for r in roots:
            r.location = (0, 0, 0)
            r.hide_render = True
            for c in r.children_recursive:
                c.hide_render = True


def world_bounds(root):
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    bpy.context.view_layer.update()
    for o in root.children_recursive:
        if o.type != 'MESH':
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    return lo, hi


def max_extent(root):
    lo, hi = world_bounds(root)
    return max(hi.x - lo.x, 0.3)


def height_of(root):
    lo, hi = world_bounds(root)
    return hi.z


def main():
    preview = '--preview' in sys.argv
    os.makedirs(OUT_DIR, exist_ok=True)
    items = catalogue()
    # Each model gets its own empty scene so object names stay exact ("Body", not "Body.003"):
    # the Unity side finds animated parts and markers by name.
    for name, group, fn in items:
        reset_scene()
        model = Model(name)
        fn(model)
        root = model.finish()
        export_fbx(root, os.path.join(OUT_DIR, name + '.fbx'))
    print('exported %d models to %s' % (len(items), OUT_DIR))
    if preview:
        reset_scene()
        groups = {}
        for name, group, fn in items:
            model = Model(name)
            fn(model)
            groups.setdefault(group, []).append(model.finish())
        groups['enemy'] = [r for r in groups['enemy'] if r.name != 'enemy_boss']
        groups['boss'] = [bpy.data.objects['enemy_boss']] + groups['hero'][:2]
        render_previews(groups)
        print('previews in', PREVIEW_DIR)


if __name__ == '__main__':
    main()
