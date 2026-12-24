"""Builds the low-poly art set: one FBX with every mesh, the palette texture and preview renders.

blender.exe -b --factory-startup --python Tools/Blender/build_lowpoly_set.py -- --art Assets/_Project/Art/LowPoly --renders <folder>

All coordinates below are Unity's: x right, y up, z forward, in metres. The track pieces follow
TrackPieceShape in TrackTycoon.Core: entry at (0, 0, -2) heading +z, 3.6 m of road, top at 0.1 m.
"""
import argparse
import math
import os
import random
import struct
import sys
import zlib

import bmesh
import bpy
from mathutils import Vector

CELL = 4.0
ROAD_HALF = 1.8
SHOULDER = 1.98
ROAD_TOP = 0.1

PALETTE = {
    "asphalt": "3b3f4a", "asphalt_light": "434854", "line": "f2efe6", "concrete": "a9abb0",
    "concrete_dark": "7d818a", "kerb_red": "d9443a", "kerb_white": "f4f1ea", "paint": "ffffff",
    "black": "23252b", "tyre": "2b2d33", "rim": "d8dbe0", "steel": "8d949f",
    "steel_dark": "565d69", "seat": "3a3340", "yellow": "f5b83d", "orange": "ee7b30",
    "blue": "3f8fd0", "blue_dark": "2f6ca3", "glass": "a8d8ea", "wood": "a9744a",
    "wood_dark": "7d5434", "leaf": "5da85a", "leaf_light": "7cc06a", "leaf_dark": "44864a",
    "red": "d9443a", "cream": "f0e2c4", "lamp": "fff3c0", "green": "4fae62",
    "suit": "33507a", "suit_light": "4a6d9e", "visor": "1d2733", "cloud": "ffffff", "hill": "7fae72", "hill_far": "8fb98a",
    "skin": "e8b48c", "skin_dark": "d39a72", "mouth": "9c4a3f", "hair": "5a3d2b", "hair_light": "b9803f", "hair_dark": "2b2526", "jeans": "4c6a94", "shirt": "f0a03c", "shirt_child": "5fb8a8", "board": "2f3a40",
    "shirt_berry": "b35a7d", "shirt_sage": "7f9f86", "suit_grey": "4b4f59", "suit_teal": "2b7f86",
}
NAMES = list(PALETTE)
TEXTURE_SIZE = 32
SWATCH = 4


def to_blender(p):
    """Unity to Blender. The FBX exporter and Unity's importer together undo exactly this."""
    return Vector((-p[0], -p[2], p[1]))


def swatch_uv(name):
    index = NAMES.index(name)
    per_row = TEXTURE_SIZE // SWATCH
    return ((index % per_row + 0.5) * SWATCH / TEXTURE_SIZE, (index // per_row + 0.5) * SWATCH / TEXTURE_SIZE)


class Model:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def color(self, faces, name):
        uv = swatch_uv(name)
        for face in faces:
            for loop in face.loops:
                loop[self.uv].uv = uv

    def polygon(self, points, name):
        """Corners in clockwise order as seen from the visible side, as in Unity."""
        # Blender's front faces run the other way round.
        face = self.bm.faces.new([self.bm.verts.new(to_blender(p)) for p in reversed(points)])
        self.color([face], name)
        return face

    def solid(self, rings, name, caps=True, colors=None):
        """Joins rings of points into a closed body; the outside is worked out afterwards."""
        loops = [[self.bm.verts.new(to_blender(p)) for p in ring] for ring in rings]
        faces = []
        for i in range(len(loops) - 1):
            strip = []
            for k in range(len(loops[i])):
                n = (k + 1) % len(loops[i])
                strip.append(self.bm.faces.new((loops[i][k], loops[i][n], loops[i + 1][n], loops[i + 1][k])))
            self.color(strip, colors[i] if colors else name)
            faces += strip
        if caps:
            ends = [self.bm.faces.new(loops[0]), self.bm.faces.new(loops[-1])]
            self.color(ends[:1], colors[0] if colors else name)
            self.color(ends[1:], colors[-1] if colors else name)
            faces += ends
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        return faces

    def box(self, centre, size, name, bevel=0.0, taper=(1.0, 1.0), shift=(0.0, 0.0)):
        """taper scales the top in x and z, shift moves it."""
        cx, cy, cz = centre
        hx, hy, hz = (s / 2 for s in size)
        bottom = [(cx - hx, cy - hy, cz - hz), (cx - hx, cy - hy, cz + hz), (cx + hx, cy - hy, cz + hz), (cx + hx, cy - hy, cz - hz)]
        tx, tz = hx * taper[0], hz * taper[1]
        ox, oz = cx + shift[0], cz + shift[1]
        top = [(ox - tx, cy + hy, oz - tz), (ox - tx, cy + hy, oz + tz), (ox + tx, cy + hy, oz + tz), (ox + tx, cy + hy, oz - tz)]
        faces = self.solid([bottom, top], name)
        if bevel > 0:
            edges = list({edge for face in faces for edge in face.edges})
            made = bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, segments=1, affect="EDGES", profile=0.5)
            self.color(made["faces"], name)
        return faces

    def tube(self, start, end, radius, name, sides=8, end_radius=None):
        a, b = Vector(start), Vector(end)
        axis = (b - a).normalized()
        side = axis.cross(Vector((0, 1, 0)) if abs(axis.y) < 0.9 else Vector((1, 0, 0))).normalized()
        up = axis.cross(side)
        end_radius = radius if end_radius is None else end_radius
        rings = []
        for centre, r in ((a, radius), (b, end_radius)):
            rings.append([centre + (side * math.cos(t) + up * math.sin(t)) * r
                          for t in (2 * math.pi * (k + 0.5) / sides for k in range(sides))])
        return self.solid(rings, name)

    def path(self, points, radius, name, sides=6):
        for a, b in zip(points, points[1:]):
            self.tube(a, b, radius, name, sides)

    def finish(self):
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        for polygon in mesh.polygons:
            polygon.use_smooth = False
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


# ---------------------------------------------------------------- track pieces

def straight_path(cells):
    length = cells * CELL
    return lambda t: ((0.0, -2.0 + length * t), (0.0, 1.0)), length


def corner_path(cells, sign):
    radius = (cells - 0.5) * CELL

    def at(t):
        angle = t * math.pi / 2
        return ((sign * radius * (1 - math.cos(angle)), -2.0 + radius * math.sin(angle)),
                (sign * math.sin(angle), math.cos(angle)))
    return at, radius * math.pi / 2


def road(name, path, length, corner, steps):
    model = Model(name)
    dice = random.Random(name)

    def point(t, offset, y):
        (x, z), (dx, dz) = path(t)
        return (x + dz * offset, y, z - dx * offset)

    # Strips from left to right: offset and height of both edges, and the colour per step.
    kerb = lambda i: "kerb_red" if i % 2 == 0 else "kerb_white"
    edge = kerb if corner else (lambda i: "concrete")
    low = kerb if corner else (lambda i: "concrete_dark")
    asphalt = lambda i: "asphalt_light" if dice.random() < 0.18 else "asphalt"
    strips = [
        (-SHOULDER, 0.0, -SHOULDER, 0.05, low),
        (-SHOULDER, 0.05, -1.87, 0.125, edge),
        (-1.87, 0.125, -ROAD_HALF, ROAD_TOP, edge),
        (-ROAD_HALF, ROAD_TOP, -1.68, ROAD_TOP, lambda i: "line"),
        (-1.68, ROAD_TOP, -0.56, ROAD_TOP, asphalt),
        (-0.56, ROAD_TOP, 0.56, ROAD_TOP, asphalt),
        (0.56, ROAD_TOP, 1.68, ROAD_TOP, asphalt),
        (1.68, ROAD_TOP, ROAD_HALF, ROAD_TOP, lambda i: "line"),
        (ROAD_HALF, ROAD_TOP, 1.87, 0.125, edge),
        (1.87, 0.125, SHOULDER, 0.05, edge),
        (SHOULDER, 0.05, SHOULDER, 0.0, low),
    ]
    for i in range(steps):
        a, b = i / steps, (i + 1) / steps
        for left, left_y, right, right_y, pick in strips:
            model.polygon([point(a, left, left_y), point(b, left, left_y), point(b, right, right_y), point(a, right, right_y)], pick(i))
    outline = [(s[0], s[1]) for s in strips] + [(SHOULDER, 0.0)]
    model.polygon([point(0, o, y) for o, y in outline], "concrete_dark")
    model.polygon([point(1, o, y) for o, y in reversed(outline)], "concrete_dark")
    return model


def start_line():
    path, length = straight_path(1)
    model = road("StartLine", path, length, False, 4)
    y = ROAD_TOP + 0.006
    flat = lambda x0, x1, z0, z1, c: model.polygon([(x0, y, z0), (x0, y, z1), (x1, y, z1), (x1, y, z0)], c)
    columns, size = 12, 2 * 1.68 / 12
    for row in range(3):
        for column in range(columns):
            x = -1.68 + column * size
            flat(x, x + size, -0.42 + row * size, -0.42 + (row + 1) * size, "line" if (row + column) % 2 else "black")
    model.polygon([(-0.55, y, 0.75), (0, y, 1.55), (0.55, y, 0.75), (0.0, y, 1.0)], "yellow")
    # Grid boxes behind the line, where the karts line up.
    for x, z in ((-0.85, -1.1), (0.85, -1.75)):
        flat(x - 0.5, x + 0.5, z, z + 0.07, "line")
        for side in (-0.5, 0.43):
            flat(x + side, x + side + 0.07, z - 0.2, z, "line")
    return model


# ---------------------------------------------------------------- kart

def kart_paint():
    m = Model("KartPaint")
    # Nose, side pods and the plate behind the wheel take the kart's own colour.
    m.solid([[(-0.24, 0.17, 0.9), (0.24, 0.17, 0.9), (0.2, 0.25, 0.9), (-0.2, 0.25, 0.9)],
             [(-0.36, 0.16, 0.72), (0.36, 0.16, 0.72), (0.28, 0.33, 0.72), (-0.28, 0.33, 0.72)],
             [(-0.2, 0.16, 0.38), (0.2, 0.16, 0.38), (0.16, 0.45, 0.42), (-0.16, 0.45, 0.42)]], "paint")
    for s in (-1, 1):
        m.solid([[(s * 0.36, 0.12, 0.36), (s * 0.5, 0.12, 0.33), (s * 0.48, 0.24, 0.33), (s * 0.36, 0.26, 0.36)],
                 [(s * 0.34, 0.11, 0.1), (s * 0.59, 0.11, 0.1), (s * 0.57, 0.3, 0.08), (s * 0.34, 0.32, 0.08)],
                 [(s * 0.34, 0.11, -0.24), (s * 0.59, 0.11, -0.26), (s * 0.57, 0.31, -0.26), (s * 0.34, 0.33, -0.24)],
                 [(s * 0.36, 0.13, -0.36), (s * 0.5, 0.13, -0.36), (s * 0.48, 0.26, -0.36), (s * 0.36, 0.28, -0.36)]], "paint")
    m.box((0, 0.6, 0.36), (0.26, 0.2, 0.03), "paint", bevel=0.01, shift=(0, -0.05))
    return m


def kart_frame():
    m = Model("KartFrame")
    m.box((0, 0.12, 0.05), (0.6, 0.04, 1.4), "steel_dark")
    for s in (-1, 1):
        m.path([(s * 0.3, 0.13, -0.8), (s * 0.3, 0.13, 0.3), (s * 0.2, 0.13, 0.8)], 0.025, "steel")
        m.box((s * 0.1, 0.22, 0.36), (0.08, 0.12, 0.02), "black", shift=(0, 0.02))
    m.tube((-0.46, 0.15, -0.6), (0.46, 0.15, -0.6), 0.025, "steel", 6)
    m.tube((-0.44, 0.15, 0.62), (0.44, 0.15, 0.62), 0.022, "steel", 6)
    m.path([(-0.42, 0.18, -0.86), (0.42, 0.18, -0.86)], 0.035, "black", 6)
    m.path([(-0.3, 0.3, -0.84), (0.3, 0.3, -0.84)], 0.025, "black", 6)
    for s in (-1, 1):
        m.path([(s * 0.3, 0.13, -0.78), (s * 0.3, 0.3, -0.84)], 0.022, "black", 6)
    # Seat: a bucket from a bottom, a leaning back and two wings.
    m.box((0, 0.2, -0.22), (0.42, 0.06, 0.4), "seat", bevel=0.02)
    m.box((0, 0.42, -0.44), (0.4, 0.46, 0.06), "seat", bevel=0.02, shift=(0, -0.09), taper=(0.8, 1))
    for s in (-1, 1):
        m.box((s * 0.21, 0.29, -0.27), (0.05, 0.18, 0.34), "seat", bevel=0.02, taper=(1, 0.75))
    # Engine beside the seat, with cooling fins, filter and exhaust.
    m.box((0.3, 0.25, -0.6), (0.24, 0.2, 0.28), "steel", bevel=0.02)
    for i in range(3):
        m.box((0.3, 0.375 + i * 0.045, -0.6), (0.2, 0.02, 0.22), "steel_dark")
    m.box((0.3, 0.52, -0.6), (0.14, 0.05, 0.16), "red", bevel=0.01)
    m.tube((0.12, 0.3, -0.62), (-0.02, 0.3, -0.62), 0.06, "yellow", 8)
    m.path([(0.36, 0.22, -0.72), (0.36, 0.2, -0.82), (0.1, 0.22, -0.84)], 0.03, "steel", 6)
    # Fuel tank and steering.
    m.box((0, 0.21, 0.24), (0.2, 0.14, 0.2), "orange", bevel=0.03)
    m.tube((0, 0.18, 0.46), (0, 0.55, 0.2), 0.018, "steel_dark", 6)
    centre, tilt = Vector((0, 0.555, 0.195)), math.radians(35)
    rim = []
    for k in range(12):
        t = 2 * math.pi * k / 12
        rim.append(centre + Vector((math.cos(t) * 0.15, math.sin(t) * 0.15 * math.cos(tilt), math.sin(t) * 0.15 * math.sin(tilt))))
    m.path(rim + rim[:1], 0.017, "black", 5)
    m.tube(rim[0], rim[6], 0.014, "steel_dark", 5)
    m.tube(rim[9], centre, 0.014, "steel_dark", 5)
    return m


def helmet(m, bottom, z, scale, color, x=0.0):
    head = [(0.0, 0.1), (0.06, 0.145), (0.17, 0.155), (0.26, 0.12), (0.3, 0.05)]
    sides = 10
    angles = [2 * math.pi * (k + 0.5) / sides for k in range(sides)]
    m.solid([[(x + math.cos(t) * r * scale, bottom + y * scale, z + math.sin(t) * r * 1.12 * scale) for t in angles] for y, r in head], color)
    m.solid([[(x + px * scale, bottom + y * scale, z + pz * scale) for px, pz in ((-0.13, 0.09), (-0.07, 0.178), (0.07, 0.178), (0.13, 0.09))]
             for y in (0.1, 0.2)], "visor")


def kart_driver():
    m = Model("KartDriver")
    m.box((0, 0.46, -0.3), (0.34, 0.4, 0.22), "suit", bevel=0.04, taper=(1.1, 0.95), shift=(0, -0.08))
    m.tube((0, 0.66, -0.37), (0, 0.74, -0.37), 0.06, "suit_light", 6)
    # Helmet with a visor that wraps around the front.
    helmet(m, 0.7, -0.35, 1.0, "paint")
    for s in (-1, 1):
        m.path([(s * 0.2, 0.62, -0.35), (s * 0.27, 0.46, -0.12)], 0.052, "suit", 6)
        m.path([(s * 0.27, 0.46, -0.12), (s * 0.14, 0.55, 0.17)], 0.045, "suit_light", 6)
        m.box((s * 0.14, 0.555, 0.18), (0.07, 0.08, 0.08), "black", bevel=0.015)
        m.path([(s * 0.1, 0.29, -0.2), (s * 0.17, 0.42, 0.12)], 0.07, "suit", 6)
        m.path([(s * 0.17, 0.42, 0.12), (s * 0.13, 0.22, 0.36)], 0.055, "suit_light", 6)
    return m


def kart_wheel(name, radius, width):
    m = Model(name)
    profile = [(-width / 2, 0.55), (-width / 2, 0.86), (-width * 0.34, 1.0), (width * 0.34, 1.0), (width / 2, 0.86), (width / 2, 0.55)]
    sides = 14
    rings = [[(x, 0.15 + math.cos(t) * radius * r, math.sin(t) * radius * r) for t in (2 * math.pi * (k + 0.5) / sides for k in range(sides))]
             for x, r in profile]
    m.solid(rings, "tyre", caps=False)
    m.tube((-width * 0.38, 0.15, 0), (width * 0.38, 0.15, 0), radius * 0.6, "rim", 7)
    m.tube((-width * 0.47, 0.15, 0), (width * 0.47, 0.15, 0), radius * 0.2, "steel_dark", 6)
    return m


# ---------------------------------------------------------------- the lot

def marker():
    m = Model("OpenEndMarker")
    m.tube((0, 0, 0), (0, 0.1, 0), 0.26, "tyre", 8, 0.2)
    m.tube((0, 0.1, 0), (0, 1.75, 0), 0.03, "rim", 6)
    # A flag with a wave, seen from both sides.
    top, bottom = [], []
    for i in range(5):
        wave = math.sin(i * 1.5) * 0.06
        top.append((0.03 + i * 0.16, 1.72 - i * 0.02, wave))
        bottom.append((0.03 + i * 0.16, 1.24 + i * 0.02, wave))
    for i in range(4):
        quad = [bottom[i], top[i], top[i + 1], bottom[i + 1]]
        m.polygon(quad, "red" if i % 2 == 0 else "kerb_white")
        m.polygon(quad[::-1], "red" if i % 2 == 0 else "kerb_white")
    for i in range(6):
        x = -1.65 + i * 0.6
        m.box((x + 0.15, 0.14, 0), (0.3, 0.07, 0.14), "red" if i % 2 == 0 else "kerb_white")
        if i < 5:
            m.box((x + 0.45, 0.14, 0), (0.3, 0.07, 0.14), "kerb_white" if i % 2 == 0 else "red")
    return m


def switch_box():
    m = Model("SwitchBox")
    m.box((0, 0.05, 0), (0.7, 0.1, 0.5), "concrete", bevel=0.02)
    m.box((0, 0.58, 0), (0.56, 0.96, 0.36), "yellow", bevel=0.03)
    m.box((0, 0.66, -0.185), (0.42, 0.56, 0.02), "steel_dark", bevel=0.005)
    m.box((0, 0.48, -0.2), (0.3, 0.1, 0.02), "line")
    m.tube((-0.1, 0.8, -0.19), (-0.1, 0.8, -0.23), 0.05, "red", 8)
    m.tube((0.1, 0.8, -0.19), (0.1, 0.8, -0.23), 0.05, "green", 8)
    for i in range(4):
        x = -0.18 + i * 0.12
        m.polygon([(x - 0.04, 0.17, -0.181), (x + 0.02, 0.29, -0.181), (x + 0.07, 0.29, -0.181), (x + 0.01, 0.17, -0.181)], "black")
    m.box((0, 1.08, 0), (0.24, 0.05, 0.24), "steel_dark", bevel=0.01)
    return m


def switch_lever():
    m = Model("SwitchLever")
    m.tube((0, -0.02, 0), (0, 0.36, 0), 0.028, "steel", 6)
    m.tube((0, 0.32, 0), (0, 0.5, 0), 0.055, "red", 8, 0.045)
    return m


def order_board():
    m = Model("OrderBoard")
    for s in (-1, 1):
        m.box((s * 1.72, 1.05, 0.16), (0.12, 2.1, 0.12), "wood_dark", bevel=0.015)
        m.box((s * 1.72, 0.05, 0.16), (0.34, 0.1, 0.34), "concrete", bevel=0.02)
    for i in range(3):
        m.box((0, 1.08 + i * 0.27, 0.11), (3.5, 0.25, 0.06), "wood", bevel=0.01)
    m.box((0, 1.86, 0.1), (3.7, 0.2, 0.09), "blue_dark", bevel=0.015)
    # A little roof against the rain.
    for low, high in ((-0.32, 0.12), (0.5, 0.12)):
        m.solid([[(-1.95, 2.08, low), (-1.95, 2.13, low), (-1.95, 2.33, high), (-1.95, 2.28, high)],
                 [(1.95, 2.08, low), (1.95, 2.13, low), (1.95, 2.33, high), (1.95, 2.28, high)]], "red")
    return m


def order_tile():
    m = Model("OrderTile")
    m.box((0, 0, 0), (0.5, 0.6, 0.12), "cream", bevel=0.02)
    return m


def ticket_booth():
    m = Model("TicketBooth")
    m.box((0, 0.05, 0), (1.9, 0.1, 1.0), "concrete", bevel=0.02)
    for i in range(6):
        m.box((-0.665 + i * 0.266, 0.58, 0), (0.25, 0.96, 0.66), "cream" if i % 2 else "red", bevel=0.012)
    m.box((0, 1.09, -0.04), (1.74, 0.07, 0.84), "wood", bevel=0.015)
    for s in (-1, 1):
        m.box((s * 0.74, 1.72, 0.26), (0.09, 1.24, 0.09), "wood_dark", bevel=0.01)
    m.box((0, 2.2, -0.29), (1.5, 0.36, 0.06), "blue_dark", bevel=0.012)
    # Striped awning, sloping towards the customer.
    for i in range(8):
        x = -1.0 + i * 0.25
        color = "cream" if i % 2 else "red"
        m.solid([[(x, 2.42, -0.62), (x, 2.47, -0.62), (x, 2.72, 0.42), (x, 2.67, 0.42)],
                 [(x + 0.25, 2.42, -0.62), (x + 0.25, 2.47, -0.62), (x + 0.25, 2.72, 0.42), (x + 0.25, 2.67, 0.42)]], color)
    # Ticket roll and cash box.
    m.tube((-0.5, 1.2, 0.0), (-0.4, 1.2, 0.0), 0.08, "yellow", 8)
    m.box((0.42, 1.18, 0.02), (0.34, 0.12, 0.24), "steel_dark", bevel=0.015)
    return m


def kart_offer():
    m = Model("KartOffer")
    m.box((0, 0.05, 0.06), (0.6, 0.1, 0.4), "concrete", bevel=0.02)
    m.box((0, 0.45, 0.08), (0.1, 0.8, 0.08), "wood_dark", bevel=0.01)
    m.box((0, 1.2, 0), (1.4, 0.9, 0.08), "blue_dark", bevel=0.02)
    for y in (0.72, 1.68):
        m.box((0, y, -0.01), (1.5, 0.07, 0.12), "yellow", bevel=0.01)
    return m


def day_board():
    m = Model("DayBoard")
    m.box((0, 1.55, 0.05), (3.0, 2.0, 0.08), "board")
    for y in (0.52, 2.58):
        m.box((0, y, 0.04), (3.2, 0.1, 0.14), "wood", bevel=0.015)
    for s in (-1, 1):
        m.box((s * 1.55, 1.3, 0.04), (0.1, 2.6, 0.14), "wood", bevel=0.015)
        m.box((s * 1.55, 0.04, 0.04), (0.34, 0.08, 0.4), "concrete", bevel=0.02)
    return m


def person(m, x, z, scale, shirt, trousers, hair, arms, stance=0.11, long_hair=False):
    """arms: for the left (-x) and the right arm, shoulder to hand as offsets in the person's own size."""
    def at(p):
        return (x + p[0] * scale, p[1] * scale, z + p[2] * scale)

    def box(centre, dims, color, bevel=0.0, **more):
        m.box(at(centre), tuple(v * scale for v in dims), color, bevel=bevel * scale, **more)

    for s in (-1, 1):
        # One foot a little ahead, so nobody stands to attention.
        step = 0.05 * s
        m.path([at((s * 0.09, 0.84, 0)), at((s * stance, 0.46, step + 0.02)), at((s * (stance + 0.02), 0.08, step))], 0.085 * scale, trousers, 6)
        box((s * (stance + 0.02), 0.045, step + 0.05), (0.13, 0.09, 0.28), "black", 0.02)
    for arm in arms:
        m.path([at(p) for p in arm], 0.056 * scale, shirt, 6)
        hand = arm[-1]
        box(hand, (0.09, 0.09, 0.09), "skin", 0.02)
    box((0, 1.1, 0), (0.38, 0.6, 0.24), shirt, 0.05, taper=(1.16, 1.0))
    m.tube(at((0, 1.38, 0)), at((0, 1.5, 0)), 0.06 * scale, "skin", 6)
    # Head a little too big, which keeps the face readable from the booth.
    box((0, 1.65, 0), (0.29, 0.31, 0.28), "skin", 0.05)
    box((0, 1.81, -0.015), (0.33, 0.11, 0.33), hair, 0.04)
    box((0, 1.6 if long_hair else 1.72, -0.14), (0.31, 0.42 if long_hair else 0.2, 0.08), hair, 0.03)
    for s in (-1, 1):
        box((s * 0.07, 1.675, 0.141), (0.058, 0.056, 0.012), "line")
        box((s * 0.066, 1.672, 0.148), (0.034, 0.048, 0.012), "black")
        box((s * 0.07, 1.735, 0.144), (0.075, 0.016, 0.014), hair)
    box((0, 1.635, 0.15), (0.04, 0.05, 0.04), "skin_dark", 0.01)
    box((0, 1.56, 0.142), (0.075, 0.02, 0.012), "mouth")
    for s in (-1, 1):
        box((s * 0.048, 1.573, 0.142), (0.03, 0.022, 0.012), "mouth")


def family(name, shirt, child_shirt, hair, child_hair, balloon, long_hair):
    """Parent and child hand in hand; the balloon is seen above every queue."""
    m = Model(name)
    person(m, -0.26, 0.0, 1.0, shirt, "jeans", hair, long_hair=long_hair, arms=(
        [(-0.23, 1.34, 0), (-0.34, 1.1, -0.03), (-0.22, 0.98, 0.17)],
        [(0.23, 1.34, 0), (0.31, 1.08, 0.02), (0.36, 0.86, 0.06)]))
    person(m, 0.34, 0.05, 0.64, child_shirt, "blue_dark", child_hair, arms=(
        [(-0.23, 1.34, 0), (-0.32, 1.32, 0.02), (-0.36, 1.36, 0.02)],
        [(0.23, 1.34, 0), (0.36, 1.2, 0.08), (0.36, 1.45, 0.16)]))
    hand = (0.34 + 0.36 * 0.64, 1.45 * 0.64, 0.05 + 0.16 * 0.64)
    m.path([hand, (0.6, 1.3, 0.14), (0.58, 1.62, 0.12)], 0.007, "line", 4)
    rings = [(1.6, 0.03), (1.67, 0.1), (1.78, 0.165), (1.9, 0.18), (2.0, 0.14), (2.06, 0.05)]
    m.solid([[(0.58 + math.cos(t) * r, y, 0.12 + math.sin(t) * r) for t in (2 * math.pi * k / 8 for k in range(8))] for y, r in rings], balloon)
    return m


def speed_fan(name, suit, stripe, hair, helmet_color):
    """Racing suit, one hand on the hip and the own helmet under the arm."""
    m = Model(name)
    person(m, 0.0, 0.0, 1.03, suit, suit, hair, stance=0.17, arms=(
        [(-0.23, 1.34, 0), (-0.42, 1.12, -0.05), (-0.22, 0.94, 0.06)],
        [(0.23, 1.34, 0), (0.42, 1.12, -0.04), (0.42, 0.97, 0.2)]))
    helmet(m, 0.95, 0.06, 0.95, helmet_color, x=0.36)
    m.box((0, 1.15, 0.13), (0.4, 0.09, 0.02), stripe)
    m.box((0, 1.05, 0.13), (0.39, 0.05, 0.02), "cream")
    m.box((0, 0.87, 0), (0.4, 0.06, 0.27), stripe, bevel=0.01)
    m.box((0, 1.43, 0), (0.22, 0.08, 0.2), stripe, bevel=0.02)
    for s in (-1, 1):
        m.box((s * 0.255, 1.35, 0), (0.05, 0.05, 0.2), stripe, bevel=0.01)
    return m


def truck():
    m = Model("Truck")
    m.box((0, 0.62, -0.1), (0.9, 0.18, 6.0), "steel_dark")
    # Cab: hood and cabin in one side view, drawn from front to back.
    side = [(0.55, 3.1), (1.35, 3.08), (1.5, 2.75), (2.35, 2.35), (2.5, 2.1), (2.5, 1.3), (0.55, 1.3)]
    m.solid([[(-1.05, y, z) for y, z in side], [(1.05, y, z) for y, z in side]], "blue")
    m.solid([[(-0.9, y, z) for y, z in ((1.56, 2.76), (2.28, 2.43), (2.26, 2.38), (1.54, 2.7))],
             [(0.9, y, z) for y, z in ((1.56, 2.76), (2.28, 2.43), (2.26, 2.38), (1.54, 2.7))]], "glass")
    for s in (-1, 1):
        m.box((s * 1.055, 1.95, 1.85), (0.02, 0.62, 0.7), "glass", taper=(1, 0.8))
        m.box((s * 0.72, 0.95, 3.1), (0.32, 0.22, 0.06), "lamp", bevel=0.01)
        m.box((s * 1.2, 1.75, 2.55), (0.14, 0.32, 0.06), "black")
        # Low bed with side boards, so the load is seen.
        m.box((s * 1.1, 1.17, -1.1), (0.08, 0.5, 4.2), "wood", bevel=0.01)
        for z in (-3.1, -1.1, 0.9):
            m.box((s * 1.12, 1.15, z), (0.12, 0.6, 0.12), "wood_dark")
    m.box((0, 0.52, 3.12), (2.1, 0.24, 0.14), "steel", bevel=0.03)
    m.box((0, 0.85, -1.1), (2.24, 0.16, 4.3), "wood_dark")
    m.box((0, 1.17, -3.2), (2.24, 0.5, 0.08), "wood", bevel=0.01)
    m.box((0, 1.6, 0.98), (2.2, 1.3, 0.1), "blue_dark", bevel=0.02)
    for s in (-1, 1):
        for z in (2.2, -1.9):
            m.tube((s * 0.78, 0.45, z), (s * 1.1, 0.45, z), 0.45, "tyre", 12)
            m.tube((s * 1.0, 0.45, z), (s * 1.13, 0.45, z), 0.22, "rim", 8)
    return m


def fence():
    m = Model("Fence")
    for x in (-2, 0):
        m.box((x, 0.6, 0), (0.12, 1.2, 0.12), "line", bevel=0.015)
    for y in (0.45, 0.9):
        m.box((0, y, 0), (4.0, 0.16, 0.06), "line", bevel=0.01)
    return m


def tyre_stack():
    m = Model("TyreStack")
    for i, color in enumerate(("tyre", "kerb_red", "tyre", "kerb_white")):
        y, sides = i * 0.2, 10
        ring = lambda r, h: [(math.cos(t) * r, y + h, math.sin(t) * r) for t in (2 * math.pi * k / sides for k in range(sides))]
        m.solid([ring(0.18, 0.02), ring(0.3, 0.0), ring(0.36, 0.05), ring(0.36, 0.14), ring(0.3, 0.19), ring(0.18, 0.17)], color, caps=False)
    return m


def light_mast():
    m = Model("LightMast")
    m.box((0, 0.15, 0), (0.6, 0.3, 0.6), "concrete", bevel=0.04)
    m.tube((0, 0.3, 0), (0, 1.5, 0), 0.26, "yellow", 8, 0.24)
    m.tube((0, 1.5, 0), (0, 7, 0), 0.21, "steel", 8, 0.14)
    m.box((0, 7.05, 0.05), (3.1, 0.2, 0.2), "steel_dark", bevel=0.02)
    for x in (-1.1, 0, 1.1):
        m.box((x, 6.95, 0.3), (0.92, 0.62, 0.3), "steel_dark", bevel=0.04)
        m.box((x, 6.93, 0.46), (0.76, 0.46, 0.04), "lamp")
    return m


def tree(name, seed, tall):
    m = Model(name)
    dice = random.Random(seed)
    if tall:
        m.tube((0, 0, 0), (0, 1.1, 0), 0.16, "wood_dark", 6, 0.12)
        for i, (y, r, h) in enumerate(((0.8, 1.35, 1.7), (1.8, 1.05, 1.5), (2.7, 0.72, 1.4))):
            m.tube((0, y, 0), (dice.uniform(-0.06, 0.06), y + h, 0), r, ("leaf_dark", "leaf", "leaf_light")[i], 7, 0.03)
    else:
        m.tube((0, 0, 0), (0.05, 1.7, 0), 0.17, "wood", 6, 0.11)
        for x, y, z, r, c in ((0, 2.5, 0, 1.15, "leaf"), (0.75, 2.1, 0.3, 0.75, "leaf_light"), (-0.7, 2.2, -0.3, 0.8, "leaf_dark")):
            blob(m, dice, (x, y, z), r, c)
    return m


def bush():
    m = Model("Bush")
    dice = random.Random(11)
    for x, y, z, r, c in ((0, 0.35, 0, 0.6, "leaf"), (0.5, 0.25, 0.15, 0.42, "leaf_light"), (-0.45, 0.28, -0.1, 0.45, "leaf_dark")):
        blob(m, dice, (x, y, z), r, c)
    return m


def grass_tuft():
    m = Model("GrassTuft")
    dice = random.Random(4)
    for k in range(6):
        angle, reach, height = k * 1.05, dice.uniform(0.08, 0.2), dice.uniform(0.16, 0.34)
        x, z = math.cos(angle), math.sin(angle)
        foot = [(x * 0.05 - z * 0.035, 0, z * 0.05 + x * 0.035), (x * 0.05 + z * 0.035, 0, z * 0.05 - x * 0.035)]
        tip = (x * reach, height, z * reach)
        color = ("leaf", "leaf_light", "leaf_dark")[k % 3]
        m.polygon([foot[0], tip, foot[1]], color)
        m.polygon([foot[1], tip, foot[0]], color)
    return m


def blob(model, dice, centre, radius, color, squash=1.0):
    made = bmesh.ops.create_icosphere(model.bm, subdivisions=1, radius=radius)
    for vertex in made["verts"]:
        vertex.co = vertex.co * dice.uniform(0.88, 1.1)
        vertex.co.z *= squash
        vertex.co += to_blender(centre)
    model.color({face for vertex in made["verts"] for face in vertex.link_faces}, color)


def cloud():
    m = Model("Cloud")
    dice = random.Random(8)
    for x, y, z, r in ((0, 0, 0, 6), (6, -1, 1, 4.4), (-6.5, -1.2, -1, 4.6), (2.5, 2.4, -0.5, 4.2), (11, -2, 0, 2.8), (-11, -2.2, 0, 2.6)):
        blob(m, dice, (x, y, z), r, "cloud", 0.6)
    return m


def hill():
    m = Model("Hill")
    dice = random.Random(21)
    for x, z, r, c in ((0, 0, 34, "hill"), (36, 6, 26, "hill_far"), (-34, 8, 28, "hill_far")):
        blob(m, dice, (x, -6, z), r, c, 0.55)
    return m


def build_all():
    pieces = []
    for name, (path, length), corner, steps in (
            ("Straight", straight_path(1), False, 4), ("LongStraight", straight_path(2), False, 8),
            ("CornerLeft", corner_path(2, -1), True, 12), ("CornerRight", corner_path(2, 1), True, 12),
            ("WideCorner", corner_path(3, 1), True, 20)):
        pieces.append(road(name, path, length, corner, steps))
    pieces += [start_line(), kart_paint(), kart_frame(), kart_driver(), bush(), grass_tuft(), cloud(), hill(),
               kart_wheel("KartFrontWheel", 0.15, 0.13), kart_wheel("KartRearWheel", 0.15, 0.2),
               marker(), switch_box(), switch_lever(), order_board(), order_tile(), ticket_booth(), kart_offer(), day_board(),
               # The game picks one of the looks for each customer; the names have to begin alike.
               family("CustomerFamily", "shirt", "shirt_child", "hair", "hair_light", "red", True),
               family("CustomerFamily2", "shirt_berry", "yellow", "hair_light", "hair_light", "blue", True),
               family("CustomerFamily3", "shirt_sage", "orange", "hair_dark", "hair_dark", "yellow", False),
               speed_fan("CustomerSpeedFan", "suit", "red", "hair_dark", "paint"),
               speed_fan("CustomerSpeedFan2", "suit_grey", "yellow", "hair_light", "yellow"),
               speed_fan("CustomerSpeedFan3", "suit_teal", "orange", "hair", "red"),
               truck(), fence(), tyre_stack(), light_mast(),
               tree("TreeRound", 3, False), tree("TreeTall", 5, True)]
    return {model.name: model.finish() for model in pieces}


# ---------------------------------------------------------------- output

def write_palette(path):
    rows = []
    per_row = TEXTURE_SIZE // SWATCH
    for y in range(TEXTURE_SIZE):
        row = bytearray([0])
        for x in range(TEXTURE_SIZE):
            index = (TEXTURE_SIZE - 1 - y) // SWATCH * per_row + x // SWATCH
            row += bytes.fromhex(PALETTE[NAMES[index]] if index < len(NAMES) else "ff00ff")
        rows.append(bytes(row))
    chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    with open(path, "wb") as file:
        file.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", TEXTURE_SIZE, TEXTURE_SIZE, 8, 2, 0, 0, 0))
                   + chunk(b"IDAT", zlib.compress(b"".join(rows), 9)) + chunk(b"IEND", b""))


def palette_material(path, name="Palette", tint=None):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    # Unity does not draw back faces, so a preview must not either.
    material.use_backface_culling = True
    shader = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = 0.85
    if tint:
        shader.inputs["Base Color"].default_value = tint
    else:
        texture = material.node_tree.nodes.new("ShaderNodeTexImage")
        texture.image = bpy.data.images.load(os.path.abspath(path))
        texture.interpolation = "Closest"
        material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    return material


def linear(hex_color):
    channel = lambda v: v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return tuple(channel(int(hex_color[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (1.0,)


def export(objects, path):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects.values():
        obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE",
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--art", required=True)
    parser.add_argument("--renders")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    os.makedirs(args.art, exist_ok=True)
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj)
    palette = os.path.join(args.art, "Palette.png")
    write_palette(palette)
    objects = build_all()
    material = palette_material(palette)
    for obj in objects.values():
        obj.data.materials.append(material)
    export(objects, os.path.abspath(os.path.join(args.art, "LowPolySet.fbx")))
    for name, obj in objects.items():
        obj.data.calc_loop_triangles()
        print(f"SET {name} triangles={len(obj.data.loop_triangles)}")
    if args.renders:
        import lowpoly_previews
        lowpoly_previews.render_all(objects, args.renders, palette_material, linear, to_blender, palette)


if __name__ == "__main__":
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    main()
