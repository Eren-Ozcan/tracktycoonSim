"""Preview renders for build_lowpoly_set.py: every asset on its own, and a small track with karts."""
import math
import os

import bpy
from mathutils import Vector

SHEETS = {
    "pieces": ["StartLine", "Straight", "LongStraight", "CornerLeft", "CornerRight", "WideCorner"],
    "lot": ["OpenEndMarker", "OpenEndMarkerTall", "Switch", "OrderBoard", "TicketBooth", "KartOffer", "DayBoard", "CustomerFamily", "CustomerFamily2", "CustomerFamily3", "CustomerSpeedFan", "CustomerSpeedFan2", "CustomerSpeedFan3", "Truck", "Fence", "TyreStack", "LightMast", "TreeRound", "TreeTall", "Bush", "GrassTuft"],
}


def render_all(objects, folder, palette_material, linear, to_blender, palette):
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    scene.render.resolution_x, scene.render.resolution_y = 960, 640
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("Sky")
    world.use_nodes = True
    background = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs["Color"].default_value = linear("b9d9ee")
    background.inputs["Strength"].default_value = 0.75
    scene.world = world
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.data.angle = 3.2, 0.05
    sun.rotation_euler = (math.radians(48), 0, math.radians(35))
    scene.collection.objects.link(sun)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.lens = 50
    scene.collection.objects.link(camera)
    scene.camera = camera
    bpy.ops.mesh.primitive_plane_add(size=400, location=(0, 0, -0.005))
    ground = bpy.context.object
    ground.data.materials.append(palette_material(None, "Grass", linear("8fbf72")))
    for obj in objects.values():
        obj.hide_render = True
    copies = []

    def place(name, position, yaw=0.0, material=None):
        copy = bpy.data.objects.new(name, objects[name].data)
        copy.location = to_blender(position)
        copy.rotation_euler = (0, 0, -math.radians(yaw))
        scene.collection.objects.link(copy)
        if material:
            copy.material_slots[0].link = "OBJECT"
            copy.material_slots[0].material = material
        copies.append(copy)
        return copy

    def kart(position, yaw, material, steer=0, driver=True):
        turn = math.radians(yaw)
        place("KartFrame", position, yaw)
        place("KartPaint", position, yaw, material)
        if driver:
            place("KartDriver", position, yaw)
        for name, x, z in (("KartFrontWheel", -0.48, 0.62), ("KartFrontWheel", 0.48, 0.62), ("KartRearWheel", -0.48, -0.6), ("KartRearWheel", 0.48, -0.6)):
            at = (position[0] + x * math.cos(turn) + z * math.sin(turn), position[1], position[2] - x * math.sin(turn) + z * math.cos(turn))
            place(name, at, yaw + (steer if z > 0 else 0))

    def shoot(name, target, distance, yaw, pitch):
        aim = to_blender(target)
        y, p = math.radians(yaw), math.radians(pitch)
        camera.location = aim + to_blender((-math.sin(y) * math.cos(p) * distance, math.sin(p) * distance, -math.cos(y) * math.cos(p) * distance))
        camera.rotation_euler = (aim - camera.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(os.path.abspath(folder), name + ".png")
        bpy.ops.render.render(write_still=True)

    def clear():
        for copy in copies:
            bpy.data.objects.remove(copy)
        copies.clear()

    paints = [palette_material(None, f"Paint{i}", linear(c)) for i, c in enumerate(("e5483d", "f2b233", "4bb06a", "3f8fd0", "9a5fc0"))]
    for sheet, names in SHEETS.items():
        for name in names:
            if name == "Switch":
                place("SwitchBox", (0, 0, 0))
                place("SwitchLever", (0, 1.1, 0))
            else:
                place(name, (0, 0, 0))
            bpy.context.view_layer.update()
            corners = [c.matrix_world @ Vector(v) for c in copies for v in c.bound_box]
            low = Vector(min(v[i] for v in corners) for i in range(3))
            high = Vector(max(v[i] for v in corners) for i in range(3))
            middle = (low + high) / 2
            shoot(f"{sheet}-{name}", (-middle.x, middle.z, -middle.y), (high - low).length * (2.4 if high.z - low.z > 5 else 1.75) + 0.3, 205 if name.startswith("Customer") else 28, 42 if sheet == "pieces" else 16)
            clear()
    kart((0, 0, 0), 0, paints[0], 12)
    shoot("kart-front", (0, 0.3, 0), 3.6, 212, 24)
    shoot("kart-back", (0, 0.3, 0), 3.6, 28, 26)
    clear()

    # The staff in their four colours, and one of them in the kart as the game seats them.
    colors = [palette_material(None, f"Shirt{i}", linear(c)) for i, c in enumerate(("e64545", "c6e645", "45e685", "4585e6"))]

    def staff(pose, position, color, yaw=0.0):
        place(f"Staff{pose}Body", position, yaw)
        place(f"Staff{pose}Shirt", position, yaw, color)

    for i, color in enumerate(colors):
        staff("Carry" if i == 3 else "Stand", (i * 1.0, 0, 0), color)
    shoot("staff-front", (1.5, 0.95, 0), 6.2, 200, 8)
    shoot("staff-back", (1.5, 0.95, 0), 6.2, 25, 8)
    clear()
    kart((0, 0, 0), 0, paints[1], driver=False)
    staff("Sit", (0, -0.53, -0.42), colors[3])
    shoot("staff-kart-side", (0, 0.6, 0), 4, 270, 8)
    shoot("staff-kart-back", (0, 0.6, 0), 4, 25, 18)
    shoot("staff-kart-front", (0, 0.6, 0), 4, 205, 14)
    clear()

    # The workshop: the garage with its places, the tools, and the barriers on their corners.
    place("Garage", (0, 0, 0))
    for i, paint in enumerate(paints):
        x = (i - 2) * 2.2
        place("ParkingLines", (x, 0, 0))
        place("ParkingMark", (x, 0, 0), material=paint)
        place("GaugeBoard", (x, 1.35, -0.6))
        kart((x, 0, 0), 180, paint, driver=False)
    place("ToolBoard", (7.6, 0, 0))
    for i, (hook, tool) in enumerate((("HookFuelCan", "FuelCan"), ("HookToolbox", "Toolbox"), ("HookTowRope", "TowRope"))):
        place(hook, (7.6 + (i - 1) * 0.64, 1.3, 0))
        place(tool, (7.6 + (i - 1) * 0.64, 1.3, -0.13))
    shoot("workshop-garage", (1.2, 1.2, 0), 17, -12, 10)
    shoot("workshop-board", (7.6, 1.2, 0), 3.6, 14, 6)
    clear()
    place("CornerRight", (0, 0, 0))
    place("BarrierTight", (0, 0.0, 0))
    kart((0.5, 0.1, 1.5), 14, paints[1])
    shoot("workshop-tight", (0.6, 0.3, 2.5), 9, 35, 24)
    shoot("workshop-tight-road", (0, 0.4, 2.0), 6, -40, 14)
    clear()
    place("WideCorner", (0, 0, 0))
    place("BarrierWide", (0, 0.0, 0))
    shoot("workshop-wide", (3, 0.3, 5), 16, 20, 28)
    clear()
    place("BarrierPallet", (0, 0, 0))
    for i in range(6):
        place("BarrierKit", ((i % 2 - 0.5) * 1.02, 0.08 + i // 2 * 0.22, 0))
    place("Barrier", (1.9, 0, 0))
    for i, pose in enumerate(("CarryLeft", "CarryRight", "Hold", "Carry", "Stand")):
        staff(pose, (3.3 + i * 1.1, 0, 0), colors[i % 4])
    place("Toolbox", (3.3 + 2.2, 1.21, 0.9))
    place("BarrierKit", (3.3 + 3.3, 1.12, 0.95))
    shoot("workshop-hands", (3.2, 0.9, 0), 11, 215, 12)
    shoot("workshop-hair", (7.7, 1.6, 0), 2.2, 25, 4)
    clear()

    # The smallest useful lap, dressed the way the lot could look.
    for name, x, z, turns in (("StartLine", 0, 2, 0), ("LongStraight", 0, 3, 0), ("CornerRight", 0, 5, 0), ("CornerRight", 2, 6, 1), ("LongStraight", 3, 4, 2),
                              ("Straight", 3, 2, 2), ("CornerRight", 3, 1, 2), ("CornerRight", 1, 0, 3)):
        place(name, (x * 4, 0, z * 4), turns * 90)
    kart((-0.8, 0.1, 9), 0, paints[0])
    kart((0.7, 0.1, 13), 3, paints[1])
    kart((5.2, 0.1, 25.6), 78, paints[2], 14)
    kart((12, 0.1, 17), 180, paints[3])
    kart((9.6, 0.1, 0.4), 250, paints[4], 14)
    for i in range(9):
        place("Fence", (-14 + i * 4, 0, 34))
    for i, (x, z) in enumerate(((-13, 39), (-6, 41), (3, 38), (10, 42), (17, 39), (24, 41), (-20, 36), (30, 37))):
        place("TreeTall" if i % 2 else "TreeRound", (x, 0, z), i * 47)
    for x in (4.2, 5.0, 5.8):
        place("TyreStack", (x, 0, 11 + (x - 4)))
    place("LightMast", (-7, 0, 27), 140)
    place("Truck", (-11, 0, 9), 20)
    shoot("track", (5.5, 0, 12.5), 34, 24, 32)
    shoot("track-low", (1.5, 0.5, 11), 13, 8, 12)
    clear()
