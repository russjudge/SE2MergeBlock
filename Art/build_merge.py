"""Builds one Merge Block and exports it.

Usage: blender --background --factory-startup --python build_merge.py -- <Art folder> <preview folder> <name> <size in metres>
The tools in block_tools.py model a 25 cm cube round the origin with its face towards -Y. This block is modelled that
way too, then turned so that its connection face is the top, enlarged, and moved so its middle is where the game expects
the middle of a block an even number of cells wide: (0.125, 0.125, 0.125).

Everything in the material EmissiveGreen is the indicator: the plugin shows it yellow, green or red.
"""
import os
import sys

ART, PREVIEW, NAME, METRES = sys.argv[sys.argv.index("--") + 1:][:4]
MY_NAME = NAME
exec(compile(open(os.path.join(ART, "block_tools.py"), encoding="utf-8").read(), "block_tools.py", "exec"), globals())

SCENE, NAME = "Merge Block", MY_NAME
SIZE, MIDDLE = float(METRES) / 0.25, Vector((0.125, -0.125, 0.125))
YELLOW = "PaintedMetalYellow"
MATERIALS[YELLOW] = ((0.75, 0.42, 0.03), 0.3, 0.5, 0, 0.4)
WELL, W = -H + 0.011, 0.100       # depth and half width of the recess in the connection face
BELT0, BELT1 = -0.106, -0.094     # the light strip round the sides, just behind the face


def shell(scene, detail):
    p = Part()
    p.box((-H, -H, -H), (H, H, H), PAINT, bevel=0.007, segments=2 if detail else 1)
    body = scratch(scene, "shell", p.mesh("shell", True))
    cutters = [cutter_box(scene, (-W, -H - 0.01, -W), (W, WELL, W)), cutter_belt(scene, BELT0, BELT1, 0.007)]
    for s in (-1, 1):  # recessed side panels
        inner, outer = sorted((s * (H - 0.007), s * (H + 0.01)))
        cutters.append(cutter_box(scene, (inner, -0.076, -0.090), (outer, 0.096, 0.090)))
        cutters.append(cutter_box(scene, (-0.090, -0.076, inner), (0.090, 0.096, outer)))
    if detail:
        cutters.append(cutter_box(scene, (-0.082, H - 0.005, -0.082), (0.082, H + 0.01, 0.082)))
    return cut(scene, body, cutters)


def side_flat(p, axis, side, depth, points, mat):
    """A flat face on a side panel. axis 0: left/right panels, 2: the other two. Points are (across, y)."""
    at = side * depth
    f = p.bm.faces.new([p.bm.verts.new((at, y, u) if axis == 0 else (u, y, at)) for u, y in points])
    f.normal_update()
    if f.normal[axis] * side < 0:
        f.normal_flip()
    p._finish([f], mat)


def fittings(detail):
    solid, flat = Part(), Part()   # flat pieces face the right way already; only the solids get their normals redone
    n = 40 if detail else 14
    # four magnets in the corners of the recess, level with the face so that two blocks sit flush
    for sx in (-1, 1):
        for sz in (-1, 1):
            a, b = sorted((sx * 0.050, sx * 0.093))
            c, d = sorted((sz * 0.050, sz * 0.093))
            solid.box((a, -H + 0.0010, c), (b, WELL + 0.0005, d), METAL, bevel=0.0035 if detail else 0, segments=2 if detail else 1)
            if detail:   # a wound coil under each magnet's edge
                solid.box((a - 0.0025, WELL - 0.0050, c - 0.0025), (b + 0.0025, WELL + 0.0005, d + 0.0025), DARK, bevel=0.0012)
    # bars between the magnets
    for s in (-1, 1):
        a, b = sorted((s * 0.062, s * 0.096))
        solid.box((a, WELL - 0.0055, -0.020), (b, WELL + 0.0005, 0.020), PAINT, bevel=0.0015 if detail else 0)
        solid.box((-0.020, WELL - 0.0055, a), (0.020, WELL + 0.0005, b), PAINT, bevel=0.0015 if detail else 0)
    # locking hub, with the glowing ring round it
    solid.lathe([(0.0580, WELL + 0.0004), (0.0580, WELL - 0.0060), (0.0560, WELL - 0.0072), (0.0500, WELL - 0.0072), (0.0485, WELL - 0.0055), (0.0485, WELL + 0.0004)] if detail
                else [(0.0580, WELL + 0.0004), (0.0580, WELL - 0.0072), (0.0485, WELL - 0.0072), (0.0485, WELL + 0.0004)], METAL, n)
    flat.ring(0.0360, 0.0484, WELL - 0.0026, GREEN, n)
    solid.lathe([(0.0360, WELL + 0.0004), (0.0360, WELL - 0.0070), (0.0335, WELL - 0.0090), (0.0200, WELL - 0.0090), (0.0180, WELL - 0.0050), (0, WELL - 0.0050)] if detail
                else [(0.0360, WELL + 0.0004), (0.0350, WELL - 0.0090), (0.0200, WELL - 0.0090), (0, WELL - 0.0050)], METAL, n)
    if detail:
        for k in range(8):   # teeth on the hub
            t = 2 * math.pi * k / 8
            x, z = 0.0268 * math.cos(t), 0.0268 * math.sin(t)
            solid.lathe([(0.0030, WELL - 0.0088), (0.0030, WELL - 0.0098), (0, WELL - 0.0100)], DARK, 6, (x, z))
    # the light strip: one bar a side, seen from every direction even when the face is covered
    for s in (-1, 1):
        a, b = sorted((s * (H - 0.0075), s * (H - 0.0022)))
        solid.box((a, BELT0 + 0.0022, -0.096), (b, BELT1 - 0.0022, 0.096), GREEN, bevel=0.0008 if detail else 0)
        solid.box((-0.096, BELT0 + 0.0022, a), (0.096, BELT1 - 0.0022, b), GREEN, bevel=0.0008 if detail else 0)
    floor = H - 0.0075
    for s in (-1, 1):
        for axis in (0, 2):
            def box(u0, y0, y1, d1, u1, mat, bevel=0.0):
                a, b = sorted((s * floor, s * d1))
                if axis == 0:
                    solid.box((a, y0, u0), (b, y1, u1), mat, bevel)
                else:
                    solid.box((u0, y0, a), (u1, y1, b), mat, bevel)
            box(-0.056, -0.066, 0.086, H - 0.0050, 0.056, DARK, 0.0020 if detail else 0)
            for k in range(3 if detail else 2):   # chevrons that point at the connection face
                tip, arm, thick = -0.050 + k * 0.034, 0.030, 0.013
                for e in (-1, 1):
                    side_flat(flat, axis, s, H - 0.0046, [(0, tip), (e * arm, tip + arm * 0.8), (e * arm, tip + arm * 0.8 + thick), (0, tip + thick)], YELLOW)
            for e in (-1, 1):   # guide rails
                u0, u1 = sorted((e * 0.066, e * 0.082))
                box(u0, -0.070, 0.090, H - 0.0012, u1, METAL, 0.0025 if detail else 0)
                if detail:
                    for y in (-0.050, 0.004, 0.058):
                        box(u0 - 0.0015, y, y + 0.008, H - 0.0004, u1 + 0.0015, DARK)
    if detail:  # socket underneath
        solid.lathe([(0.052, H - 0.0055), (0.052, H - 0.0016), (0.049, H - 0.0006), (0.036, H - 0.0006), (0.034, H - 0.0035), (0, H - 0.0035)], METAL, 32)
        for sx in (-1, 1):
            for sz in (-1, 1):
                solid.lathe([(0.007, H - 0.0055), (0.007, H - 0.0015), (0, H - 0.0010)], METAL, 6, (sx * 0.066, sz * 0.066))
    return [solid.mesh("solids", True), flat.mesh("flats")]


def far_model():
    solid, flat = Part(), Part()
    solid.box((-H, -H, -H), (H, H, H), PAINT, bevel=0.007)
    y = -H - 0.0004
    flat.flat([(-W, -W), (W, -W), (W, W), (-W, W)], y, DARK)
    flat.ring(0.034, 0.052, y - 0.0006, GREEN, 8)
    for s in (-1, 1):
        for axis in (0, 2):
            side_flat(flat, axis, s, H + 0.0004, [(-0.096, BELT0), (0.096, BELT0), (0.096, BELT1), (-0.096, BELT1)], GREEN)
    return [solid.mesh("solids", True), flat.mesh("flats")]


small_join, small_deformed = join, deformed


def full(v):  # -Y (the face) becomes +Z (up), then size and place
    return Vector((v.x, v.z, -v.y)) * SIZE + MIDDLE


def grow(me):
    """To full size and position, with the texture mapping redone at the stock blocks' texture scale."""
    for v in me.vertices:
        v.co = full(v.co)
    me.update()
    uv = me.uv_layers[0].data
    for f in me.polygons:
        s = MATERIALS[me.materials[f.material_index].name][4]
        k = max(range(3), key=lambda i: abs(f.normal[i]))
        for l in f.loop_indices:
            c = me.vertices[me.loops[l].vertex_index].co
            uv[l].uv = (0.5 + s * (c.y if k == 0 else c.x), 0.5 + s * (c.y if k == 2 else c.z))
    return me


def join(name, meshes):
    return grow(small_join(name, [m for x in meshes for m in (x if isinstance(x, list) else [x])]))


def deformed(source, name):
    """The denting works on the small cube round the origin, so go there and back."""
    small = source.data.copy()
    for v in small.vertices:
        v.co = (v.co - MIDDLE) / SIZE
    holder = bpy.data.objects.new("small", small)
    me = small_deformed(holder, name)
    bpy.data.objects.remove(holder)
    bpy.data.meshes.remove(small)
    for v in me.vertices:
        v.co = v.co * SIZE + MIDDLE
    me.update()
    return me


print("TRIANGLES", build())
scene = bpy.data.scenes[SCENE]
for ob in scene.objects:
    if ob.type in ("CAMERA", "LIGHT"):
        ob.location = ob.location * SIZE + MIDDLE
        if ob.type == "LIGHT":
            ob.data.energy *= SIZE ** 2
            ob.data.size *= SIZE
bpy.context.view_layer.update()
for o in scene.objects:
    if o.type == "MESH":
        cs = [o.matrix_world @ v.co for v in o.data.vertices]
        print("BOUNDS", o.name, [round(min(c[i] for c in cs), 4) for i in range(3)], [round(max(c[i] for c in cs), 4) for i in range(3)])
print("FILES", len(export(os.path.join(ART, "fbx", NAME))))
icon(os.path.join(PREVIEW, NAME + "_icon.png"))
img = bpy.data.images.load(os.path.join(PREVIEW, NAME + "_icon.png"))
w, h = img.size
px = list(img.pixels)
rows = [px[y * w * 4:(y + 1) * w * 4] for y in range(h)][::-1]  # Blender counts rows from the bottom
open(os.path.join(PREVIEW, NAME + ".raw"), "wb").write(bytes(max(0, min(255, round(v * 255))) for r in rows for v in r))
icon(os.path.join(PREVIEW, NAME + "_preview.png"), 700)
bpy.data.images.remove(img)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ART, NAME + ".blend"))
# the other look of the indicator, for checking only
m = bpy.data.materials[GREEN]
b = next(x for x in m.node_tree.nodes if x.type == "BSDF_PRINCIPLED")
for i in ("Base Color", "Emission Color"):
    b.inputs[i].default_value = (1.0, 0.03, 0.02, 1)
icon(os.path.join(PREVIEW, NAME + "_preview_off.png"), 700)
