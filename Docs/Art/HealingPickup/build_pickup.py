"""Editable healing pickup for SpellMineVoxel. Run with Blender Python."""
import math
from pathlib import Path
import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
pickup = bpy.data.collections.new("Healing pickup • export")
studio = bpy.data.collections.new("Studio • preview only")
scene.collection.children.link(pickup)
scene.collection.children.link(studio)


def mat(name, rgb, rough, metallic=0, emission=0):
    a = bpy.data.materials.new(name)
    a.use_nodes = True
    c = tuple((n/255/12.92 if n <= 10 else ((n/255+.055)/1.055)**2.4)
              for n in bytes.fromhex(rgb)) + (1,)
    a.diffuse_color = c
    p = a.node_tree.nodes.get("Principled BSDF")
    for k,v in [("Base Color",c),("Roughness",rough),("Metallic",metallic),
                ("Emission Color",c),("Emission Strength",emission)]:
        p.inputs[k].default_value = v
    return a


dark = mat("Blackened bronze","373833",.44,.63)
gold = mat("Worn brass edges","a9874e",.38,.69)
jade = [mat("Emerald "+name, color, .30, .11, glow) for name,color,glow in
        [("bright","35b989",.14),("jade","208f70",.12),("deep","126a59",.11)]]
sign = mat("Mint heal rune","b6ffbc",.37,.1,1.25)
inner = mat("Dark green rune bed","0c4c41",.62,.21)
stud = mat("Verdigris rivets","508a78",.37,.51)


def move(obj, collection):
    for cur in list(obj.users_collection):
        cur.objects.unlink(obj)
    collection.objects.link(obj)
    return obj


def make_mesh(name, verts, faces, materials):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts,[],faces)
    data.update()
    obj = bpy.data.objects.new(name,data)
    pickup.objects.link(obj)
    for item in materials:
        data.materials.append(item)
    return obj


def bevel(obj, width, segments=2):
    b = obj.modifiers.new("Machined bevel","BEVEL")
    b.width,b.segments = width,segments
    obj.modifiers.new("Weighted normals","WEIGHTED_NORMAL")


def box(name, p, size, material):
    bpy.ops.mesh.primitive_cube_add(size=1, location=p)
    obj = move(bpy.context.object,pickup)
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    obj.data.materials.append(material)
    bevel(obj,.008)
    return obj


def outline(extent, chop):
    return [(extent-chop,-extent),(extent,-extent+chop),(extent,extent-chop),
            (extent-chop,extent),(-extent+chop,extent),(-extent,extent-chop),
            (-extent,-extent+chop),(-extent+chop,-extent)]


# Faceted crystal with broad planes and clipped corners, not a featureless cube.
rings = [(.15,.040,-.30),(.261,.064,-.185),(.270,.071,.165),(.155,.044,.30)]
verts = [(x,y,z) for r,ch,z in rings for x,y in outline(r,ch)]
faces = [(j*8+i,j*8+(i+1)%8,(j+1)*8+(i+1)%8,(j+1)*8+i)
         for j in range(3) for i in range(8)]
faces += [tuple(reversed(range(8))),tuple(range(24,32))]
gem = make_mesh("Octagonal emerald core",verts,faces,jade)
for p in gem.data.polygons:
    p.material_index = [0,1,1,2,1,2,1,0][p.index % 8] if p.index < 24 else 0

# Thin fitted caps, cut from one ring each so no seams bisect the silhouette.
for z, label in [(.227,"top"),(-.237,"base")]:
    prof = [(.239,.065,z-.034),(.248,.064,z-.025),(.248,.064,z+.018),(.208,.055,z+.034)]
    if z < 0:
        prof = [(.208,.055,z-.034),(.248,.064,z-.018),(.248,.064,z+.025),(.239,.065,z+.034)]
    vs = [(x,y,h) for r,ch,h in prof for x,y in outline(r,ch)]
    fs = [(j*8+i,j*8+(i+1)%8,(j+1)*8+(i+1)%8,(j+1)*8+i)
          for j in range(3) for i in range(8)]
    obj = make_mesh("Forged "+label+" collar",vs,fs,[dark,gold])
    for p in obj.data.polygons:
        p.material_index = 1 if p.index//8 in (0,2) else 0
    bevel(obj,.004)
for i,angle in enumerate([math.pi*.25,math.pi*.75,math.pi*1.25,math.pi*1.75]):
    x,y = .286*math.cos(angle),.286*math.sin(angle)
    bracket = box("Corner brace",(x,y,0),(.078,.050,.405),dark)
    bracket.rotation_euler.z=angle-math.pi*.5
    for z in (-.141,.135):
        bolt=box("Brace rivet",(x*1.10,y*1.10,z),(.028,.021,.027),stud)
        bolt.rotation_euler.z=angle-math.pi*.5

# Recess and a single solid cross on each of the four broad faces.
cross = [(-.036,-.104),(.036,-.104),(.036,-.036),(.103,-.036),
         (.103,.036),(.036,.036),(.036,.104),(-.036,.104),
         (-.036,.036),(-.103,.036),(-.103,-.036),(-.036,-.036)]
for i in range(4):
    angle = i*math.pi/2
    def orient(x,y,z):
        return (x*math.cos(angle)-y*math.sin(angle),x*math.sin(angle)+y*math.cos(angle),z)
    plate = box("Rune inset",orient(0,-.264,0),(.229,.019,.235),inner)
    plate.rotation_euler.z=angle
    vs = [orient(x,y,z) for y in (-.278,-.287) for x,z in cross]
    fs = [tuple(reversed(range(12))),tuple(range(12,24))]
    fs += [(j,(j+1)%12,12+(j+1)%12,12+j) for j in range(12)]
    rune = make_mesh("Luminous cross",vs,fs,[sign])
    bevel(rune,.004)

bpy.ops.object.select_all(action="DESELECT")
for obj in pickup.objects:
    obj.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(OUT/"HealingPickup.glb"),use_selection=True,export_apply=True)
bpy.ops.object.select_all(action="DESELECT")


def aim(obj,target):
    obj.rotation_euler=(Vector(target)-obj.location).to_track_quat("-Z","Y").to_euler()


def light(name,kind,p,power,tint,size):
    data=bpy.data.lights.new(name,kind)
    obj=bpy.data.objects.new(name,data)
    studio.objects.link(obj)
    obj.location=p
    data.energy,data.color=power,tint
    if kind == "AREA":
        data.size=size
        aim(obj,(0,0,0))
    else:
        data.shadow_soft_size=size


bpy.ops.mesh.primitive_plane_add(size=200, location=(0,0,-.455))
floor = move(bpy.context.object,studio)
floor.name = "Preview only • slate floor"
floor.data.materials.append(mat("Cool slate","28363a",.85))
light("Warm key","AREA",(-2,-2.8,3),150,(1,.82,.62),2.3)
light("Cave fill","AREA",(2,-1.7,1.3),72,(.52,.88,1),2)
light("Rim","AREA",(.2,2,2),105,(.63,1,.85),1.5)
light("Rune bounce","POINT",(0,-.07,-.35),1.4,(.16,1,.58),.16)
data=bpy.data.cameras.new("Pickup camera")
camera=bpy.data.objects.new("Pickup camera",data)
studio.objects.link(camera)
camera.location=(1.34,-2.43,1.29)
aim(camera,(0,0,-.02))
camera.data.type,camera.data.ortho_scale="ORTHO",1.14
scene.camera=camera
scene.world=bpy.data.worlds.new("World")
scene.world.use_nodes=True
bg=scene.world.node_tree.nodes["Background"]
bg.inputs[0].default_value=(.24,.32,.38,1)
bg.inputs[1].default_value=.28
scene.render.engine="CYCLES"
scene.cycles.samples=28
scene.cycles.use_denoising=True
scene.render.resolution_x=scene.render.resolution_y=1000
scene.render.resolution_percentage=100
scene.render.filepath="//HealingPickup.png"
scene.render.image_settings.file_format="PNG"
scene.view_settings.view_transform="AgX"
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type == "VIEW_3D":
            area.spaces.active.region_3d.view_perspective="CAMERA"
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"HealingPickup.blend"))
bpy.ops.render.render(write_still=True)
