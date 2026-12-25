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
    # Behind words. Kept apart from the paints above, so that a shiny look can leave the signs matte.
    "sign_blue": "2f6ca3", "sign_cream": "f0e2c4", "sign_board": "2f3a40",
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
        # Seen when somebody else carries the piece.
        model.polygon([point(a, SHOULDER, 0.0), point(b, SHOULDER, 0.0), point(b, -SHOULDER, 0.0), point(a, -SHOULDER, 0.0)], "concrete_dark")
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

def marker(name, pole, length, height):
    """A barrier across the open end and a flag above it, big enough to be found from the piles."""
    m = Model(name)
    m.tube((0, 0, 0), (0, 0.12, 0), 0.32, "tyre", 8, 0.24)
    m.tube((0, 0.12, 0), (0, pole, 0), 0.04, "rim", 6)
    m.tube((0, pole, 0), (0, pole + 0.09, 0), 0.07, "yellow", 6, 0.03)
    # A deep wave: from the side the flag is still a flag and not a line. Seen from both sides.
    steps = 6
    edges = []
    for i in range(steps + 1):
        x, wave = 0.04 + length * i / steps, math.sin(i * math.pi / 3) * length * 0.17
        droop = 0.05 * length * i / steps
        high, low = pole - 0.04 - droop, pole - 0.04 - height - droop * 0.4
        # From top to bottom: a dark band, the cloth, a dark band. The bands part it from a sky of its own colour.
        edges.append([(x, high + (low - high) * share, wave) for share in (0, 0.12, 0.88, 1)])
    for i in range(steps):
        # White only on the steep parts of the wave; the broad middle that faces the player has the colour.
        for band, color in enumerate(("black", "kerb_white" if i in (1, 4) else "red", "black")):
            quad = [edges[i][band + 1], edges[i][band], edges[i + 1][band], edges[i + 1][band + 1]]
            m.polygon(quad, color)
            m.polygon(quad[::-1], color)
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
    """Room for seven tiles, 0.56 m apart."""
    m = Model("OrderBoard")
    for s in (-1, 1):
        m.box((s * 2.0, 1.05, 0.16), (0.12, 2.1, 0.12), "wood_dark", bevel=0.015)
        m.box((s * 2.0, 0.05, 0.16), (0.34, 0.1, 0.34), "concrete", bevel=0.02)
    for i in range(3):
        m.box((0, 1.08 + i * 0.27, 0.11), (4.06, 0.25, 0.06), "wood", bevel=0.01)
    m.box((0, 1.86, 0.1), (4.26, 0.2, 0.09), "sign_blue", bevel=0.015)
    # A little roof against the rain.
    for low, high in ((-0.32, 0.12), (0.5, 0.12)):
        m.solid([[(-2.23, 2.08, low), (-2.23, 2.13, low), (-2.23, 2.33, high), (-2.23, 2.28, high)],
                 [(2.23, 2.08, low), (2.23, 2.13, low), (2.23, 2.33, high), (2.23, 2.28, high)]], "red")
    return m


def order_tile():
    m = Model("OrderTile")
    m.box((0, 0, 0), (0.5, 0.6, 0.12), "sign_cream", bevel=0.02)
    return m


def ticket_booth():
    m = Model("TicketBooth")
    m.box((0, 0.05, 0), (1.9, 0.1, 1.0), "concrete", bevel=0.02)
    for i in range(6):
        m.box((-0.665 + i * 0.266, 0.58, 0), (0.25, 0.96, 0.66), "cream" if i % 2 else "red", bevel=0.012)
    m.box((0, 1.09, -0.04), (1.74, 0.07, 0.84), "wood", bevel=0.015)
    for s in (-1, 1):
        # Up into the sloping roof, which is 2.63 m high above the posts, and a strap that carries the sign.
        m.box((s * 0.74, 1.87, 0.26), (0.09, 1.54, 0.09), "wood_dark", bevel=0.01)
        m.box((s * 0.6, 2.46, -0.29), (0.05, 0.1, 0.03), "steel_dark")
    m.box((0, 2.2, -0.29), (1.5, 0.46, 0.06), "sign_blue", bevel=0.012)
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
    # "YENİ KART" is 1.65 m wide in the letters the game uses.
    m.box((0, 1.2, 0), (2.0, 0.9, 0.08), "sign_blue", bevel=0.02)
    for y in (0.72, 1.68):
        m.box((0, y, -0.01), (2.1, 0.07, 0.12), "yellow", bevel=0.01)
    return m


def day_board():
    m = Model("DayBoard")
    m.box((0, 1.55, 0.05), (3.0, 2.0, 0.08), "sign_board")
    for y in (0.52, 2.58):
        m.box((0, y, 0.04), (3.2, 0.1, 0.14), "wood", bevel=0.015)
    for s in (-1, 1):
        m.box((s * 1.55, 1.3, 0.04), (0.1, 2.6, 0.14), "wood", bevel=0.015)
        m.box((s * 1.55, 0.04, 0.04), (0.34, 0.08, 0.4), "concrete", bevel=0.02)
    return m


# ---------------------------------------------------------------- the workshop

BARRIER_PADS = ("blue", "kerb_white")


def barrier_rail(name, at, joints, post_every=2):
    """Two padded rails on posts, with air between them so that the road behind stays in sight.

    at gives the place of a joint on the ground and the direction away from the road.
    """
    m = Model(name)
    for y in (0.24, 0.6):
        rings = []
        for i in range(joints + 1):
            (x, z), (dx, dz) = at(i / joints)
            rings.append([(x + dx * math.cos(t) * 0.085, y + math.sin(t) * 0.085, z + dz * math.cos(t) * 0.085)
                          for t in (math.pi / 3 * (k + 0.5) for k in range(6))])
        m.solid(rings, BARRIER_PADS[0], colors=[BARRIER_PADS[i % 2] for i in range(joints)])
    for i in range(0, joints + 1, post_every):
        (x, z), _ = at(i / joints)
        m.tube((x, 0, z), (x, 0.69, z), 0.035, "steel_dark", 6)
    return m


def barrier_arc(name, cells, joints):
    """Along the outside of a corner to the right, on its kerb."""
    middle = (cells - 0.5) * CELL
    radius = middle + 1.9

    def at(t):
        angle = t * math.pi / 2
        away = (-math.cos(angle), math.sin(angle))
        return (middle + away[0] * radius, -2.0 + away[1] * radius), away
    return barrier_rail(name, at, joints)


def barrier_sample():
    """A short stretch for "Sample Barrier" on the signs, standing around the same middle as the kit."""
    m = barrier_rail("Barrier", lambda t: ((-0.37 + 0.74 * t, 0.0), (0.0, 1.0)), 4)
    for vertex in m.bm.verts:
        vertex.co.z -= 0.25
    return m


def barrier_kit():
    m = Model("BarrierKit")
    for row, z in enumerate((-0.115, 0.0, 0.115)):
        for i in range(4):
            x = -0.47 + i * 0.235
            m.tube((x, 0.1, z), (x + 0.235, 0.1, z), 0.066, BARRIER_PADS[(i + row) % 2], 6)
    for s in (-1, 1):
        m.box((s * 0.32, 0.1, 0), (0.06, 0.145, 0.375), "black", bevel=0.02)
    return m


def barrier_pallet():
    m = Model("BarrierPallet")
    for z in (-0.24, 0.0, 0.24):
        m.box((0, 0.025, z), (2.1, 0.05, 0.1), "wood_dark")
    for i in range(8):
        m.box((-0.94 + i * 0.2686, 0.065, 0), (0.21, 0.03, 0.6), "wood")
    return m


def garage():
    """An open shed for five karts, 2.2 m apart. The inside is 2.75 m high."""
    m = Model("Garage")
    for s in (-1, 1):
        for z in (-1.9, 1.8):
            m.box((s * 5.9, 1.375, z), (0.15, 2.75, 0.15), "wood_dark", bevel=0.015)
            m.box((s * 5.9, 0.06, z), (0.3, 0.12, 0.3), "concrete", bevel=0.02)
    for i in range(5):
        m.box((0, 0.275 + i * 0.55, 1.95), (12.0, 0.53, 0.08), "blue_dark" if i == 0 else "cream", bevel=0.012)
    m.box((0, 1.375, 1.975), (11.98, 2.72, 0.02), "wood_dark")
    for x in (-5.85, -3.3, -1.1, 1.1, 3.3, 5.85):
        m.box((x, 2.69, 0), (0.1, 0.12, 3.8), "wood", bevel=0.01)
        if abs(x) < 5:
            m.box((x, 1.375, 1.89), (0.1, 2.75, 0.06), "wood")
    # The roof in broad ribs, like the board and the booth in red.
    for i in range(20):
        m.box((-5.7 + i * 0.6, 2.81 if i % 2 else 2.8, 0), (0.6, 0.1 if i % 2 else 0.08, 4.1), "red")
    m.box((0, 2.87, -2.07), (12.1, 0.36, 0.06), "sign_blue", bevel=0.012)
    # A spare wheel between two places.
    for x in (-3.3, -1.1, 1.1, 3.3):
        for y in (1.35, 1.72):
            m.tube((x, y, 1.86), (x, y, 1.76), 0.16, "tyre", 10)
            m.tube((x, y, 1.76), (x, y, 1.75), 0.085, "rim", 7)
    return m


def tool_board():
    m = Model("ToolBoard")
    for s in (-1, 1):
        m.box((s * 0.9, 0.4, 0.06), (0.09, 0.8, 0.09), "wood_dark", bevel=0.01)
        m.box((s * 0.9, 0.05, 0.06), (0.3, 0.1, 0.3), "concrete", bevel=0.02)
    for i in range(4):
        m.box((0, 0.8875 + i * 0.275, 0.065), (2.0, 0.265, 0.07), "wood", bevel=0.01)
    m.box((0, 1.89, 0.04), (2.1, 0.08, 0.16), "wood_dark", bevel=0.012)
    return m


# All tools hang from and are held by a grip at the height HOLD above their middle.
HOLD = 0.1


def tool_hook(kind, outline):
    """The place of one tool with its shadow, which shows what is missing."""
    m = Model(f"Hook{kind}")
    m.box((0, 0, 0.01), (0.56, 0.88, 0.02), "sign_cream")
    for points in outline:
        m.polygon([(x, y, -0.004) for x, y in points], "steel_dark")
    m.tube((0, HOLD - 0.045, 0), (0, HOLD - 0.045, -0.16), 0.016, "steel", 6)
    return m


def rectangle(x0, y0, x1, y1):
    return [(x0, y0), (x0, y1), (x1, y1), (x1, y0)]


def fuel_can():
    m = Model("FuelCan")
    m.box((0, -0.105, 0), (0.29, 0.25, 0.15), "red", bevel=0.03)
    for face in (-0.077, 0.077):
        m.box((0, -0.105, face), (0.18, 0.13, 0.012), "kerb_white", bevel=0.004)
    for x in (-0.09, 0.05):
        m.box((x, 0.055, 0), (0.035, 0.1, 0.05), "red")
    m.box((-0.02, HOLD, 0), (0.19, 0.035, 0.05), "red", bevel=0.01)
    m.tube((0.1, 0.0, 0), (0.14, 0.08, 0), 0.026, "black", 6)
    m.tube((0.14, 0.08, 0), (0.155, 0.11, 0), 0.032, "yellow", 6)
    return m


def toolbox():
    m = Model("Toolbox")
    m.box((0, -0.11, 0), (0.44, 0.17, 0.2), "blue", bevel=0.015)
    m.box((0, -0.005, 0), (0.45, 0.05, 0.21), "blue_dark", bevel=0.015, taper=(0.92, 0.7))
    for x in (-0.13, 0.13):
        m.box((x, -0.035, -0.105), (0.05, 0.06, 0.02), "steel")
    for x in (-0.1, 0.1):
        m.box((x, 0.055, 0), (0.03, 0.09, 0.035), "black")
    m.box((0, HOLD, 0), (0.24, 0.035, 0.04), "black", bevel=0.01)
    return m


def tow_rope():
    m = Model("TowRope")
    for loop, (z, radius) in enumerate(((-0.035, 0.135), (0.0, 0.145), (0.035, 0.13))):
        ring = [(math.sin(t) * radius, HOLD - 0.145 + math.cos(t) * radius, z) for t in (2 * math.pi * k / 10 for k in range(10))]
        m.path(ring + ring[:1], 0.022, "hair_light" if loop % 2 else "orange", 5)
    # The wrap that holds the coil together, and the hook at its end.
    m.box((0, HOLD, 0), (0.07, 0.07, 0.13), "black", bevel=0.015)
    m.path([(0.11, -0.12, -0.04), (0.13, -0.2, -0.04), (0.1, -0.24, -0.04), (0.07, -0.21, -0.04)], 0.013, "steel", 5)
    return m


def parking_mark():
    """Takes the colour of its kart; the lines around it stay white."""
    mark, lines = Model("ParkingMark"), Model("ParkingLines")
    mark.box((0, 0.009, 0), (1.3, 0.018, 2.0), "cloud")
    for s in (-1, 1):
        lines.box((s * 0.7, 0.01, 0), (0.1, 0.02, 2.2), "line")
        lines.box((0, 0.01, s * 1.05), (1.3, 0.02, 0.1), "line")
    return [mark, lines]


def gauge_board():
    """What a gauge hangs on: a dark board on two rods from the roof of the garage. Its middle is that of the gauge."""
    m = Model("GaugeBoard")
    m.box((0, 0, 0.05), (1.56, 0.56, 0.05), "sign_board", bevel=0.012)
    for s in (-1, 1):
        m.box((0, s * 0.29, 0.045), (1.64, 0.05, 0.08), "yellow", bevel=0.01)
        m.tube((s * 0.6, 0.3, 0.05), (s * 0.6, 1.36, 0.05), 0.014, "steel_dark", 5)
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
    head(box, hair, long_hair)


def head(box, hair, long_hair=False, capped=False):
    """box places a part in the person's own size; under a cap only the hair at the back is seen."""
    # Head a little too big, which keeps the face readable from the booth.
    box((0, 1.65, 0), (0.29, 0.31, 0.28), "skin", 0.05)
    if not capped:
        box((0, 1.81, -0.015), (0.33, 0.11, 0.33), hair, 0.04)
        box((0, 1.6 if long_hair else 1.72, -0.14), (0.31, 0.42 if long_hair else 0.2, 0.08), hair, 0.03)
    else:
        # Down to the ears at the sides and to a narrow neckline at the back.
        box((0, 1.725, -0.075), (0.312, 0.1, 0.17), hair, 0.012)
        box((0, 1.63, -0.12), (0.27, 0.12, 0.06), hair, 0.02, taper=(1.12, 1.4))
        box((0, 1.555, -0.118), (0.17, 0.05, 0.05), hair, 0.012, taper=(1.35, 1.0))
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


# Left out of the right-hand side: every number is mirrored for the left one. Seated, the eyes stay where they are
# when standing, because that is how the game puts a rider into the kart: the kart lies 0.53 m up and 0.42 m ahead.
STAFF_POSES = {
    # hips, knee, ankle; middle and size of the boot; shoulder, elbow, hand; how far the torso's foot and top lie ahead
    "Stand": (((0.09, 0.84, 0), (0.11, 0.46, 0.02), (0.13, 0.12, 0)), ((0.13, 0.065, 0.05), (0.14, 0.13, 0.29)),
              ((0.23, 1.33, 0), (0.31, 1.07, -0.02), (0.3, 0.82, 0.07)), (0.0, 0.0)),
    # Palms up under the near edge of the piece, which floats at the end of the hands' reach.
    "Carry": (((0.09, 0.84, 0), (0.12, 0.46, 0.04), (0.14, 0.12, 0)), ((0.14, 0.065, 0.05), (0.14, 0.13, 0.29)),
              ((0.22, 1.32, 0.1), (0.26, 1.09, 0.41), (0.15, 1.11, 0.78)), (0.0, 0.09)),
    # Hands on the wheel and feet on the pedals.
    "Sit": (((0.1, 0.84, 0.18), (0.2, 1.0, 0.53), (0.14, 0.76, 0.78)), ((0.13, 0.78, 0.84), (0.11, 0.2, 0.1)),
            ((0.23, 1.33, 0.05), (0.3, 1.1, 0.33), (0.15, 1.085, 0.6)), (0.13, 0.03)),
}
# The road of a corner lies on one side of the hands, so both of them go there.
LEFT_OF_BODY = (((-0.22, 1.32, 0.1), (-0.32, 1.09, 0.42), (-0.33, 1.11, 0.78)), ((0.2, 1.32, 0.13), (0.1, 1.08, 0.45), (-0.09, 1.11, 0.78)))
# Poses that are another one but for the left (-x) and the right arm.
STAFF_ARMS = {
    "CarryLeft": ("Carry", LEFT_OF_BODY),
    "CarryRight": ("Carry", tuple(tuple((-x, y, z) for x, y, z in arm) for arm in reversed(LEFT_OF_BODY))),
    # The bundle lies higher than a piece of track, and is lifted beside its straps.
    "CarryBarrier": ("Carry", tuple(((s * 0.23, 1.33, 0.12), (s * 0.34, 1.1, 0.42), (s * 0.24, 1.17, 0.81)) for s in (-1, 1))),
    # A tool hangs from the right hand, held out in front.
    "Hold": ("Carry", (((-0.23, 1.33, 0.06), (-0.31, 1.07, 0.0), (-0.3, 0.82, 0.09)), ((0.21, 1.33, 0.12), (0.2, 1.19, 0.48), (0.03, 1.31, 0.85)))),
}


def staff(pose):
    """Somebody who works here: cap, gloves, belt and reflective straps. What takes the player's colour is a mesh of its own."""
    stance, arms = STAFF_ARMS.get(pose, (pose, None))
    (hip, knee, ankle), (boot, boot_size), arm, (low, high) = STAFF_POSES[stance]
    arms = arms or (tuple((-x, y, z) for x, y, z in arm), arm)
    body, shirt = Model(f"Staff{pose}Body"), Model(f"Staff{pose}Shirt")

    def part(centre, size, color, bevel=0.0, **more):
        body.box(centre, size, color, bevel=bevel, **more)

    def torso(y):
        """How far ahead the middle of the torso lies at this height, and how much wider it is there than at the belt."""
        share = (y - 0.8) / 0.6
        return low + (high - low) * share, 1 + 0.16 * share

    # One foot a little ahead, except on the pedals.
    step = 0.0 if pose == "Sit" else 0.05
    for s in (-1, 1):
        side = lambda p, ahead=0.0: (s * p[0], p[1], p[2] + s * ahead)
        body.path([side(hip), side(knee, step), side(ankle, step)], 0.082, "suit_grey", 6)
        part(side((knee[0], knee[1] + (0.05 if pose == "Sit" else 0), knee[2] + (0.03 if pose == "Sit" else 0.06)), step), (0.12, 0.13, 0.07), "black", 0.02)
        part(side(boot, step), boot_size, "wood_dark", 0.025)
        strap, top = torso(1.02)[0], torso(1.35)[0]
        for face in (-0.122, 0.122):
            part((s * 0.12, 1.185, strap + face), (0.055, 0.33, 0.014), "line", shift=(0, top - strap))
    for arm in arms:
        shirt.path(arm, 0.06, "cloud", 6)
        part(arm[-1], (0.11, 0.1, 0.12), "hair_light", 0.025)
    shirt.box((0, 1.1, low), (0.38, 0.6, 0.24), "cloud", bevel=0.05, taper=(1.16, 1.0), shift=(0, high - low))
    shirt.box((0, 1.41, high), (0.24, 0.07, 0.2), "cloud", bevel=0.02)
    middle, wide = torso(1.02)
    part((0, 1.02, middle), (0.38 * wide + 0.016, 0.06, 0.256), "line")
    middle, wide = torso(0.84)
    part((0, 0.84, middle), (0.38 * wide + 0.02, 0.07, 0.262), "wood_dark", 0.01)
    if pose != "Sit":
        # A pouch with a tool in it; in the kart the seat is too narrow for it.
        part((-0.21, 0.76, 0.03), (0.07, 0.17, 0.15), "wood", 0.015)
        part((-0.215, 0.88, 0.05), (0.035, 0.1, 0.035), "yellow", 0.008)
    body.tube((0, 1.38, high), (0, 1.5, 0), 0.06, "skin", 6)
    head(part, "hair", capped=True)
    shirt.box((0, 1.82, -0.01), (0.34, 0.14, 0.34), "cloud", bevel=0.03, taper=(0.88, 0.88))
    shirt.box((0, 1.768, 0.22), (0.27, 0.03, 0.18), "cloud", bevel=0.01)
    part((0, 1.815, 0.142), (0.11, 0.05, 0.03), "line")
    return [body, shirt]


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
               marker("OpenEndMarker", 2.5, 1.15, 0.8), marker("OpenEndMarkerTall", 3.3, 1.7, 1.15), switch_box(), switch_lever(), order_board(), order_tile(), ticket_booth(), kart_offer(), day_board(),
               # The game picks one of the looks for each customer; the names have to begin alike.
               family("CustomerFamily", "shirt", "shirt_child", "hair", "hair_light", "red", True),
               family("CustomerFamily2", "shirt_berry", "yellow", "hair_light", "hair_light", "blue", True),
               family("CustomerFamily3", "shirt_sage", "orange", "hair_dark", "hair_dark", "yellow", False),
               speed_fan("CustomerSpeedFan", "suit", "red", "hair_dark", "paint"),
               speed_fan("CustomerSpeedFan2", "suit_grey", "yellow", "hair_light", "yellow"),
               speed_fan("CustomerSpeedFan3", "suit_teal", "orange", "hair", "red"),
               *(model for pose in (*STAFF_POSES, *STAFF_ARMS) for model in staff(pose)),
               barrier_kit(), barrier_arc("BarrierTight", 2, 14), barrier_arc("BarrierWide", 3, 20), barrier_sample(), barrier_pallet(),
               garage(), tool_board(), fuel_can(), toolbox(), tow_rope(), *parking_mark(), gauge_board(),
               tool_hook("FuelCan", [rectangle(-0.17, -0.25, 0.17, 0.03), rectangle(-0.135, 0.03, 0.095, 0.14)]),
               tool_hook("Toolbox", [rectangle(-0.25, -0.22, 0.25, 0.03), rectangle(-0.14, 0.03, 0.14, 0.14)]),
               tool_hook("TowRope", [[(math.sin(t) * 0.19, HOLD - 0.145 + math.cos(t) * 0.19) for t in (2 * math.pi * k / 10 for k in range(10))]]),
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
