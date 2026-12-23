"""Builds NOXXAZ's original ships, enemies and bosses in Blender and bakes their textures.

Run:  python tools/make_models.py          (needs the `bpy`, `numpy` and `pillow` packages)

Geometry is authored here. Surface detail comes from the CC0 photographic textures in
tools/textures/ (see ASSETS.md); each material is that photo tinted, then lit by a baked
ambient-occlusion pass. A material whose photo is missing bakes as a flat tint.
Blender axes: -Y is forward, Z is up.
"""
import math, pathlib, struct, sys
import bpy, bmesh
import numpy as np
from mathutils import Vector
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent
OUT = ROOT.parent / "Noxxaz/Content/Models"
TEX = ROOT / "textures"
SIZE = 512

# name: (photo texture stem, tint, emission)
MATERIALS = {
    "hull":   ("metal_panels", (0.82, 0.85, 0.92), 0),
    "accent": ("painted_metal", (0.95, 0.42, 0.08), 0),
    "dark":   ("metal_worn", (0.22, 0.24, 0.29), 0),
    "enemy":  ("metal_panels", (0.55, 0.16, 0.18), 0),
    "enemy2": ("metal_worn", (0.34, 0.30, 0.42), 0),
    "tank":   ("painted_metal", (0.25, 0.65, 0.35), 0),
    "brass":  ("metal_worn", (0.78, 0.62, 0.30), 0),
    "rock":   ("rock", (0.75, 0.70, 0.66), 0),
    "red":    ("painted_metal", (0.90, 0.07, 0.06), 0),
    "teal":   ("painted_metal", (0.04, 0.62, 0.58), 0),
    "green":  ("painted_metal", (0.12, 0.52, 0.12), 0),
    "yellow": ("painted_metal", (1.00, 0.78, 0.03), 0),
    "glass":  (None, (0.10, 0.75, 0.95), 1),
    "glow":   (None, (1.00, 0.55, 0.10), 1),
    "eye":    (None, (1.00, 0.10, 0.35), 1),
}

def material(name):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    stem, tint, _ = MATERIALS[name]
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    emit = nodes.new("ShaderNodeEmission")
    links.new(emit.outputs[0], out.inputs[0])
    path = TEX / f"{stem}.jpg" if stem else None
    if path and path.exists():
        coords = nodes.new("ShaderNodeTexCoord")
        scale = nodes.new("ShaderNodeMapping")
        scale.inputs["Scale"].default_value = (0.6, 0.6, 0.6)
        photo = nodes.new("ShaderNodeTexImage")
        photo.image = bpy.data.images.load(str(path))
        photo.projection = "BOX"
        photo.projection_blend = 0.2
        mix = nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1
        mix.inputs["B"].default_value = (*[c * 2.5 for c in tint], 1)
        links.new(coords.outputs["Object"], scale.inputs["Vector"])
        links.new(scale.outputs[0], photo.inputs["Vector"])
        links.new(photo.outputs["Color"], mix.inputs["A"])
        links.new(mix.outputs["Result"], emit.inputs["Color"])
    else:
        emit.inputs["Color"].default_value = (*tint, 1)
    return mat

def add(bm, mat, bevel=0.0):
    mesh = bpy.data.meshes.new("part")
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("part", mesh)
    bpy.context.collection.objects.link(obj)
    mesh.materials.append(material(mat))
    if bevel:
        mod = obj.modifiers.new("bevel", "BEVEL")
        mod.width, mod.segments, mod.limit_method = bevel, 1, "ANGLE"
    return obj

def loft(mat, sections, sides=8, bevel=0.02, flat=1.0):
    """Hull along Y from (y, half_width, half_height, z_offset) cross-sections."""
    bm = bmesh.new()
    rings = []
    for y, w, h, z in sections:
        ring = []
        for i in range(sides):
            a = 2 * math.pi * (i + 0.5) / sides
            ring.append(bm.verts.new((math.cos(a) * w, y, z + math.sin(a) * h * (flat if math.sin(a) < 0 else 1))))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(sides):
            bm.faces.new((a[i], a[(i + 1) % sides], b[(i + 1) % sides], b[i]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1][::-1])
    return add(bm, mat, bevel)

def plate(mat, outline, z, thickness, mirror=False, bevel=0.015, dz=0.0):
    """Extrudes an (x, y) polygon; dz droops points away from the centre line."""
    for sign in ((1, -1) if mirror else (1,)):
        bm = bmesh.new()
        low = [bm.verts.new((sign * x, y, z - thickness / 2 + dz * abs(x))) for x, y in outline]
        high = [bm.verts.new((sign * x, y, z + thickness / 2 + dz * abs(x))) for x, y in outline]
        bm.faces.new(low[::-1])
        bm.faces.new(high)
        for i in range(len(outline)):
            j = (i + 1) % len(outline)
            bm.faces.new((low[i], low[j], high[j], high[i]))
        add(bm, mat, bevel)

def fin(mat, outline, x, thickness=0.06, cant=0.0):
    """Vertical surface from a (y, z) polygon."""
    bm = bmesh.new()
    a = [bm.verts.new((x - thickness / 2 + cant * z, y, z)) for y, z in outline]
    b = [bm.verts.new((x + thickness / 2 + cant * z, y, z)) for y, z in outline]
    bm.faces.new(a)
    bm.faces.new(b[::-1])
    for i in range(len(outline)):
        j = (i + 1) % len(outline)
        bm.faces.new((a[i], b[i], b[j], a[j]))
    add(bm, mat, 0.01)

def cyl(mat, pos, radius, length, axis="Z", sides=16, radius2=None, bevel=0.02):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=radius,
                          radius2=radius if radius2 is None else radius2, depth=length)
    for v in bm.verts:
        x, y, z = v.co
        if axis == "Y": v.co = (x, -z, y)
        elif axis == "X": v.co = (z, y, x)
        v.co += Vector(pos)
    return add(bm, mat, bevel)

def box(mat, pos, size, bevel=0.04):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(pos)
    return add(bm, mat, bevel)

def ball(mat, pos, scale, subdiv=2, bevel=0.0, jitter=0.0, seed=0):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1)
    rng = np.random.default_rng(seed)
    for v in bm.verts:
        r = 1 + jitter * (rng.random() - 0.5)
        v.co = Vector((v.co.x * scale[0] * r, v.co.y * scale[1] * r, v.co.z * scale[2] * r)) + Vector(pos)
    return add(bm, mat, bevel)

# ---------------------------------------------------------------- models

def kestrel():
    loft("hull", [(-1.25, .03, .03, 0), (-.8, .17, .13, .02), (-.2, .30, .22, .04),
                  (.45, .34, .22, .03), (.85, .24, .17, .02)], flat=0.6)
    loft("glass", [(-.62, .03, .02, .15), (-.35, .14, .11, .22), (.05, .15, .12, .24), (.3, .06, .05, .22)], bevel=0)
    plate("hull", [(.26, -.25), (1.05, .42), (1.08, .72), (.62, .62), (.26, .7)], 0, .07, mirror=True, dz=-.06)
    plate("accent", [(.55, .10), (1.02, .47), (1.03, .57), (.55, .28)], .02, .06, mirror=True, dz=-.06)
    plate("dark", [(.18, -.85), (.52, -.55), (.2, -.45)], .02, .04, mirror=True)
    for s in (-1, 1):
        cyl("dark", (s * .42, .55, -.04), .15, .75, "Y")
        cyl("glow", (s * .42, .94, -.04), .10, .05, "Y", bevel=0)
        cyl("dark", (s * 1.04, .35, -.08), .035, .8, "Y")
        fin("accent", [(.35, .1), (.8, .62), (1.0, .62), (.85, .1)], s * .24, cant=s * .35)

def swift():  # red and teal interceptor: needle nose, forward-swept wings
    loft("red", [(-1.45, .02, .02, 0), (-.8, .12, .10, .01), (-.1, .22, .17, .03),
                 (.55, .24, .18, .02), (.9, .17, .13, .02)], flat=0.6)
    loft("glass", [(-.6, .03, .02, .12), (-.3, .11, .09, .18), (.1, .11, .09, .19), (.35, .04, .03, .17)], bevel=0)
    plate("teal", [(.2, .2), (1.15, -.35), (1.2, -.1), (.5, .65), (.2, .75)], 0, .06, mirror=True, dz=.05)
    plate("red", [(.85, -.12), (1.14, -.3), (1.17, -.16), (.9, .1)], .03, .06, mirror=True, dz=.05)
    plate("teal", [(.12, -.95), (.55, -.7), (.14, -.62)], .02, .04, mirror=True)
    for s in (-1, 1):
        cyl("dark", (s * .2, .78, 0), .12, .5, "Y")
        cyl("glow", (s * .2, 1.05, 0), .08, .05, "Y", bevel=0)
        fin("teal", [(.3, .1), (.85, .72), (1.02, .72), (.85, .1)], s * .2, cant=s * .5)

def condor():  # green and yellow heavy: broad hull, twin tanks, square wings
    loft("green", [(-1.15, .12, .09, 0), (-.75, .34, .22, .02), (-.1, .50, .32, .03),
                   (.6, .52, .30, .02), (.95, .40, .24, .02)], flat=0.6)
    loft("glass", [(-.8, .05, .03, .18), (-.52, .18, .12, .27), (-.15, .18, .13, .33), (.1, .08, .06, .31)], bevel=0)
    plate("green", [(.45, -.35), (1.2, -.05), (1.2, .65), (.45, .7)], -.02, .11, mirror=True)
    plate("yellow", [(.62, -.14), (1.18, .08), (1.18, .28), (.62, .08)], .02, .11, mirror=True)
    box("yellow", (0, .35, .31), (.5, .55, .1))
    for s in (-1, 1):
        cyl("yellow", (s * .62, .45, -.08), .21, 1.15, "Y")
        cyl("dark", (s * .62, 1.04, -.08), .17, .1, "Y")
        cyl("glow", (s * .62, 1.1, -.08), .12, .04, "Y", bevel=0)
        cyl("dark", (s * 1.2, .15, -.02), .07, 1.0, "Y")
        fin("yellow", [(.45, .15), (.7, .62), (1.02, .62), (.95, .15)], s * .34)

def turret():
    cyl("dark", (0, 0, -.45), .8, .3, sides=8)
    cyl("enemy", (0, 0, -.18), .62, .3, sides=8, radius2=.45)
    ball("enemy2", (0, 0, .08), (.48, .48, .36), subdiv=2, bevel=.02)
    for s in (-1, 1):
        cyl("dark", (s * .17, -.55, .16), .075, .85, "Y")
        cyl("brass", (s * .17, -.98, .16), .095, .12, "Y")
    ball("eye", (0, -.43, .22), (.09, .05, .07))

def rocket():
    cyl("hull", (0, 0, 0), .24, 1.2)
    cyl("enemy", (0, 0, .8), .24, .42, radius2=.02)
    cyl("accent", (0, 0, .2), .255, .14)
    cyl("dark", (0, 0, -.68), .18, .18, radius2=.14)
    for s in (-1, 1):
        fin("enemy", [(-.04, -.65), (-.04, -.2), (.04, -.2), (.04, -.65)], s * .32, .18)
        plate("enemy", [(-.04, s * .2), (.04, s * .2), (.04, s * .45), (-.04, s * .45)], -.45, .4)
    cyl("glow", (0, 0, -.79), .12, .04, bevel=0)

def drone():
    ball("enemy2", (0, 0, 0), (.45, .45, .28), subdiv=2, bevel=.02)
    cyl("dark", (0, 0, 0), .62, .08, sides=20)
    ball("eye", (0, -.42, .02), (.14, .08, .12))
    for i in range(3):
        a = math.radians(90 + 120 * i)
        box("enemy", (math.cos(a) * .68, math.sin(a) * .68, 0), (.24, .24, .36))
        ball("glow", (math.cos(a) * .68, math.sin(a) * .68, -.22), (.07, .07, .05))

def fighter():
    loft("enemy", [(-1.0, .04, .03, 0), (-.35, .26, .18, .02), (.45, .30, .2, 0), (.8, .14, .1, 0)], sides=6)
    plate("enemy2", [(.22, .5), (1.15, -.55), (1.1, .1), (.55, .75)], 0, .07, mirror=True, dz=.10)
    plate("dark", [(.3, .2), (.75, -.1), (.55, .5)], .08, .05, mirror=True, dz=.10)
    ball("eye", (0, -.5, .14), (.11, .25, .07))
    fin("enemy2", [(.25, .1), (.7, .55), (.8, .1)], 0)
    for s in (-1, 1):
        cyl("glow", (s * .16, .82, 0), .07, .06, "Y", bevel=0)

def fueltank():
    cyl("tank", (0, 0, 0), .68, 1.15, sides=20)
    ball("tank", (0, 0, .56), (.66, .66, .24), subdiv=3)
    for z in (-.42, .0, .42):
        cyl("dark", (0, 0, z), .72, .09, sides=20)
    cyl("brass", (0, 0, .82), .16, .14)
    box("glow", (0, -.70, .2), (.34, .05, .22))
    box("brass", (.78, 0, -.45), (.3, .22, .22))

def mine():
    ball("dark", (0, 0, 0), (.36, .36, .36), subdiv=2, bevel=.015)
    for d in ((1,0,0), (-1,0,0), (0,1,0), (0,-1,0), (0,0,1), (0,0,-1)):
        axis = "X" if d[0] else "Y" if d[1] else "Z"
        cyl("brass", Vector(d) * .42, .05, .2, axis, sides=8)
        ball("eye", Vector(d) * .54, (.065, .065, .065), subdiv=1)

def dish():
    cyl("dark", (0, 0, -.85), .7, .3, sides=6)
    cyl("hull", (0, 0, -.3), .14, .9)
    cyl("hull", (0, -.05, .35), .2, .28, "Y", radius2=.85, sides=20)
    cyl("dark", (0, -.45, .35), .03, .6, "Y")
    ball("eye", (0, -.78, .35), (.11, .11, .11))

def boss1():  # Gatewarden: a gate-crane gunship
    box("enemy", (0, 0, 0), (2.6, 1.6, 1.0), .15)
    box("dark", (0, 0, .65), (1.6, 1.0, .4), .1)
    ball("eye", (0, -.85, .1), (.45, .2, .28))
    for s in (-1, 1):
        box("enemy2", (s * 1.9, .1, -.1), (.9, 2.2, .7), .12)
        cyl("dark", (s * 1.9, -1.35, -.1), .2, .9, "Y")
        cyl("glow", (s * 1.9, 1.24, -.1), .26, .1, "Y", bevel=0)
        fin("accent", [(-.2, .25), (.6, 1.25), (1.0, 1.25), (.9, .25)], s * 1.9, .12)

def boss2():  # Slagmaw: a furnace hauler with jaws
    loft("enemy", [(-1.0, .9, .6, 0), (-.2, 1.6, 1.0, 0), (1.3, 1.2, .8, 0)], sides=8, bevel=.08)
    box("glow", (0, -1.04, -.05), (1.2, .1, .36))
    for s in (-1, 1):
        plate("dark", [(.5, -.9), (1.0, -1.9), (1.45, -1.7), (1.35, -.3)], -.45, .35, mirror=False) if s > 0 else \
        plate("dark", [(-.5, -.9), (-1.0, -1.9), (-1.45, -1.7), (-1.35, -.3)], -.45, .35)
        cyl("brass", (s * 1.1, .5, .95), .28, .9)
        cyl("dark", (s * 2.0, .2, 0), .55, 1.3, "Y")
        ball("eye", (s * .5, -.9, .5), (.18, .12, .12))

def boss3():  # Lodestar: a crystal relay
    cyl("hull", (0, 0, -.6), 1.5, .5, sides=6)
    cyl("glass", (0, 0, .35), .75, 1.5, sides=6, radius2=.05)
    ball("eye", (0, -.8, -.25), (.42, .3, .32))
    for i in range(6):
        a = math.radians(60 * i)
        x, y = math.cos(a) * 2.0, math.sin(a) * 1.3
        box("enemy2", (x, y, -.55), (.6, .6, .5), .1)
        cyl("glass", (x, y, .05), .18, .9, sides=6, radius2=.01)

def boss4():  # Broodhull: a carrier grown around a rock
    ball("rock", (0, .3, 0), (1.9, 1.4, 1.0), subdiv=4, jitter=.22, seed=7)
    box("enemy", (0, -.9, 0), (1.5, .9, .7), .12)
    ball("eye", (0, -1.38, .05), (.38, .15, .25))
    for s in (-1, 1):
        cyl("enemy2", (s * 1.8, .2, .1), .38, 2.0, "Y", radius2=.2)
        ball("glow", (s * 1.8, -.85, .1), (.22, .12, .22))
        plate("dark", [(1.3, -.5), (2.7, -1.3), (2.5, .2), (1.4, .7)] if s > 0 else
                      [(-1.3, -.5), (-2.7, -1.3), (-2.5, .2), (-1.4, .7)], .3, .14)

def boss5():  # The Cantor: a ringed choir engine
    ball("dark", (0, 0, 0), (1.0, 1.0, 1.0), subdiv=3, bevel=.02)
    ball("eye", (0, -.88, 0), (.5, .28, .5), subdiv=3)
    for i in range(14):
        a = 2 * math.pi * i / 14
        x, z = math.cos(a) * 1.85, math.sin(a) * 1.05
        box("brass" if i % 2 else "enemy2", (x, .1, z), (.44, .5, .34), .08)
        cyl("glow", (x, -.22, z), .09, .14, "Y", sides=8, bevel=0)
    for s in (-1, 1):
        cyl("hull", (s * 1.45, .2, 0), .16, .9, "X")
        cyl("hull", (s * .3, .9, .6), .12, 1.2, radius2=.04)

def rocks():
    ball("rock", (0, 0, 0), (1.0, 1.2, .8), subdiv=3, jitter=.45, seed=3)

# ---------------------------------------------------------------- bake and export

def bake(obj, kind):
    image = bpy.data.images.new(kind, SIZE, SIZE, float_buffer=True)
    for slot in obj.material_slots:
        nodes = slot.material.node_tree.nodes
        node = nodes.get("bake") or nodes.new("ShaderNodeTexImage")
        node.name, node.image = "bake", image
        nodes.active = node
    bpy.context.scene.cycles.samples = 48 if kind == "AO" else 1
    bpy.ops.object.bake(type=kind, margin=6)
    pixels = np.array(image.pixels[:], dtype=np.float32).reshape(SIZE, SIZE, 4)[::-1, :, :3]
    bpy.data.images.remove(image)
    return pixels

def flatten():
    """Disconnects the photos so that each material bakes as its plain tint."""
    for name, (_, tint, _) in MATERIALS.items():
        if name not in bpy.data.materials:
            continue
        tree = bpy.data.materials[name].node_tree
        emit = next(n for n in tree.nodes if n.type == "EMISSION")
        for link in list(emit.inputs["Color"].links):
            tree.links.remove(link)
        emit.inputs["Color"].default_value = (*tint, 1)

def save_texture(colour, occlusion, path):
    # Emissive materials must stay bright inside crevices.
    glow = np.zeros(colour.shape[:2], bool)
    for _, tint, emissive in MATERIALS.values():
        if emissive:
            glow |= (np.abs(colour - np.array(tint, np.float32)).max(axis=2) < 0.02)
    shade = np.where(glow[..., None], 1.0, 0.25 + 0.75 * occlusion)
    srgb = np.clip(colour * shade, 0, 1)
    srgb = np.where(srgb <= 0.0031308, srgb * 12.92, 1.055 * np.power(srgb, 1 / 2.4) - 0.055)
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray((srgb * 255 + 0.5).astype(np.uint8)).save(path)

def export(name, build):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.world = bpy.data.worlds.new("w")
    scene.world.light_settings.distance = 1.2
    build()
    parts = list(scene.collection.objects)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.008)
    bpy.ops.object.mode_set(mode="OBJECT")

    colour = bake(obj, "EMIT")          # linear light
    occlusion = bake(obj, "AO")
    save_texture(colour, occlusion, OUT / f"{name}.png")
    flatten()
    save_texture(bake(obj, "EMIT"), occlusion, OUT / f"{name}_flat.png")

    mesh = obj.data
    uv = mesh.uv_layers.active.data
    normals = mesh.corner_normals
    index, vertices, indices = {}, [], []
    for tri in mesh.polygons:
        for loop in tri.loop_indices:
            v = obj.matrix_world @ mesh.vertices[mesh.loops[loop].vertex_index].co
            n = normals[loop].vector
            key = tuple(round(c, 5) for c in (v.x, v.z, -v.y, n.x, n.z, -n.y, uv[loop].uv.x, 1 - uv[loop].uv.y))
            if key not in index:
                index[key] = len(vertices)
                vertices.append(key)
            indices.append(index[key])
    with open(OUT / f"{name}.nzm", "wb") as f:
        f.write(b"NZM1" + struct.pack("<i", len(vertices)))
        f.write(np.array(vertices, "<f4").tobytes())
        f.write(struct.pack("<i", len(indices)))
        f.write(np.array(indices, "<i4").tobytes())
    print(f"{name}: {len(vertices)} vertices, {len(indices) // 3} triangles", file=sys.stderr)

MODELS = dict(kestrel=kestrel, swift=swift, condor=condor, turret=turret, rocket=rocket, drone=drone, fighter=fighter,
              fueltank=fueltank, mine=mine, dish=dish, boss1=boss1, boss2=boss2, boss3=boss3,
              boss4=boss4, boss5=boss5, rock=rocks)

for name in sys.argv[1:] or MODELS:
    export(name, MODELS[name])
