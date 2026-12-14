"""Generate a voxel heart pickup in Blender."""
from pathlib import Path
import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
heart = bpy.data.collections.new("Voxel heart • model")
studio = bpy.data.collections.new("Lights and camera • preview only")
scene.collection.children.link(heart)
scene.collection.children.link(studio)


def material(name, color, rough=.5, emission=0):
    a = bpy.data.materials.new(name)
    a.use_nodes = True
    rgb = tuple((n/255/12.92 if n <= 10 else ((n/255+.055)/1.055)**2.4)
                for n in bytes.fromhex(color)) + (1,)
    a.diffuse_color = rgb
    p = a.node_tree.nodes.get("Principled BSDF")
    p.inputs["Base Color"].default_value = rgb
    p.inputs["Roughness"].default_value = rough
    p.inputs["Emission Color"].default_value = rgb
    p.inputs["Emission Strength"].default_value = emission
    return a


palette = [
    material("01 • deep garnet", "761638", .63, .03),
    material("02 • berry red", "ac2147", .57, .05),
    material("03 • ruby red", "db314c", .43, .12),
    material("04 • coral facet", "f45562", .43, .15),
    material("05 • pale glint", "ffd09e", .46, .22),
]

# The rows encode a 13 × 12 silhouette viewed from the front.
# A stepped depth profile makes it read clearly from the side as a pickup.
rows = [
    "...##...##...",
    "..####.####..",
    ".###########.",
    "#############",
    "#############",
    ".###########.",
    "..#########..",
    "...#######...",
    "....#####....",
    ".....###.....",
    "......#......",
]
cells = {}
for row, line in enumerate(rows):
    for column, symbol in enumerate(line):
        if symbol != "#":
            continue
        x, z = column-6, 5-row
        inset = all(0 <= row+dz < len(rows) and 0 <= column+dx < len(line)
                    and rows[row+dz][column+dx] == "#"
                    for dx,dz in ((1,0),(-1,0),(0,1),(0,-1)))
        for y in range(-2 if inset else -1, 3 if inset else 2):
            slot = 1 if y >= 1 or row > 7 else 2
            if y >= 2 or (x >= 4 and y >= 0):
                slot = 0
            elif x <= 1 and row <= 3 and y < 1:
                slot = 3
            if y < 0 and (row,column) in {(2,3),(2,4),(3,3),(4,2)}:
                slot = 4
            cells[(x,y,z)] = slot

# Exposed faces only; the tiny per-voxel inset shows the grid without gaps
# going through the model. Separate top/side tones preserve readability.
S = .049
directions = [
    ((1,0,0),((1,0,0),(1,1,0),(1,1,1),(1,0,1))),
    ((-1,0,0),((0,0,0),(0,0,1),(0,1,1),(0,1,0))),
    ((0,1,0),((0,1,0),(0,1,1),(1,1,1),(1,1,0))),
    ((0,-1,0),((0,0,0),(1,0,0),(1,0,1),(0,0,1))),
    ((0,0,1),((0,0,1),(1,0,1),(1,1,1),(0,1,1))),
    ((0,0,-1),((0,0,0),(0,1,0),(1,1,0),(1,0,0))),
]
verts, polys, slots = [], [], []
for (x,y,z), slot in cells.items():
    for (dx,dy,dz), corners in directions:
        if (x+dx,y+dy,z+dz) in cells:
            continue
        # A small inset quad, bridged back to the full edges like a shallow bevel.
        n = Vector((dx,dy,dz))
        edge = [Vector(((x+a-.5)*S,(y+b-.5)*S,(z+c-.5)*S))
                for a,b,c in corners]
        center = sum(edge,Vector())/4
        outer = [p-n*.00085 for p in edge]
        inner = [center+(p-center)*.91+n*.0007 for p in edge]
        start = len(verts)
        verts.extend(outer+inner)
        main = slot if slot == 4 else max(0,min(3,slot + (1 if dz > 0 else -1 if dx > 0 or dz < 0 else 0)))
        polys.append(tuple(start+4+i for i in range(4)))
        slots.append(main)
        for i in range(4):
            j = (i+1)%4
            polys.append((start+i,start+j,start+4+j,start+4+i))
            slots.append(max(0,main-1))

mesh = bpy.data.meshes.new("Voxel heart surface")
mesh.from_pydata(verts,[],polys)
mesh.update()
model = bpy.data.objects.new("Healing heart",mesh)
heart.objects.link(model)
for mat in palette:
    mesh.materials.append(mat)
for face, idx in zip(mesh.polygons,slots):
    face.material_index = idx
model.select_set(True)
bpy.context.view_layer.objects.active = model
bpy.ops.export_scene.gltf(filepath=str(OUT/"HealingHeart.glb"),use_selection=True)
model.select_set(False)


def aim(obj,target):
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat("-Z","Y").to_euler()


def light(name, pos, power, color, size):
    data = bpy.data.lights.new(name,"AREA")
    obj = bpy.data.objects.new(name,data)
    studio.objects.link(obj)
    obj.location = pos
    data.energy,data.color,data.size = power,color,size
    aim(obj,(0,0,0))


bpy.ops.mesh.primitive_plane_add(size=200, location=(0,0,-.415))
floor = bpy.context.object
for c in list(floor.users_collection):
    c.objects.unlink(floor)
studio.objects.link(floor)
floor.name = "Preview only • slate"
floor.data.materials.append(material("Blue charcoal backdrop","26363b",.85))
light("Warm key",(-1.9,-2.5,2.7),150,(1,.80,.71),2)
light("Soft fill",(2,-2.5,1.3),67,(.72,.88,1),2)
light("Edge light",(.6,2,2.4),100,(1,.37,.45),1.4)
data = bpy.data.cameras.new("Pickup camera")
cam = bpy.data.objects.new("Pickup camera",data)
studio.objects.link(cam)
cam.location = (1.09,-3.15,1.04)
aim(cam,(0,0,-.028))
data.type,data.ortho_scale = "ORTHO",.89
scene.camera = cam
scene.world = bpy.data.worlds.new("Cave ambient")
scene.world.use_nodes = True
scene.world.node_tree.nodes["Background"].inputs[0].default_value = (.31,.35,.40,1)
scene.world.node_tree.nodes["Background"].inputs[1].default_value = .38
scene.render.engine = "CYCLES"
scene.cycles.samples = 20
scene.cycles.use_denoising = True
scene.render.resolution_x = scene.render.resolution_y = 900
scene.render.resolution_percentage = 100
scene.render.filepath = "//HealingHeart.png"
scene.render.image_settings.file_format = "PNG"
scene.view_settings.view_transform = "AgX"
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type == "VIEW_3D":
            area.spaces.active.region_3d.view_perspective = "CAMERA"
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"HealingHeart.blend"))
bpy.ops.render.render(write_still=True)
print(f"Verified mesh: {len(cells)} voxels and {len(polys)} polygons.",flush=True)
