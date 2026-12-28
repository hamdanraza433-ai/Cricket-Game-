"""v3.0.0 Phase B: generate 4 MakeHuman (MPFB) cricketers, rigged, decimated
for mobile, export FBX (no embedded textures) into Assets/Resources/Players.
Run: ~/workspace/tools/blender/blender --background --python tools/generate_players.py
Assets: MakeHuman system assets CC0; MPFB code GPL (tool only, output CC0).
See docs/ASSET_LICENCES.md."""
import bpy, os, shutil

TOOLS = os.path.expanduser("~/workspace/tools")
bpy.ops.preferences.addon_enable(module="bl_ext.user_default.mpfb")
from bl_ext.user_default.mpfb.services import HumanService

ASSETS = os.path.join(TOOLS, "system_assets")
OUT = os.path.expanduser("~/workspace/test-cricket/Assets/Resources/Players")
os.makedirs(OUT, exist_ok=True)

bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete()

CHARS = [
    dict(name="PlayerA",  # South-Asian build, short hair
         macro=dict(gender=1.0, age=0.32, muscle=0.72, weight=0.42,
                    proportions=0.52, height=0.72, cupsize=0.5, firmness=0.5,
                    race=dict(asian=0.68, caucasian=0.22, african=0.10)),
         skin="skins/young_asian_male/young_asian_male.mhmat",
         hair="hair/short02/short02.mhclo", brows="eyebrows/eyebrow003/eyebrow003.mhclo"),
    dict(name="PlayerB",  # tall African build
         macro=dict(gender=1.0, age=0.36, muscle=0.82, weight=0.38,
                    proportions=0.55, height=0.86, cupsize=0.5, firmness=0.5,
                    race=dict(asian=0.12, caucasian=0.20, african=0.68)),
         skin="skins/young_african_male/young_african_male.mhmat",
         hair="hair/short04/short04.mhclo", brows="eyebrows/eyebrow007/eyebrow007.mhclo"),
    dict(name="PlayerC",  # Caucasian build, longer hair
         macro=dict(gender=1.0, age=0.30, muscle=0.66, weight=0.45,
                    proportions=0.50, height=0.78, cupsize=0.5, firmness=0.5,
                    race=dict(asian=0.08, caucasian=0.80, african=0.12)),
         skin="skins/young_caucasian_male/young_caucasian_male.mhmat",
         hair="hair/short01/short01.mhclo", brows="eyebrows/eyebrow001/eyebrow001.mhclo"),
    dict(name="PlayerD",  # older, stockier, ponytail
         macro=dict(gender=1.0, age=0.48, muscle=0.78, weight=0.58,
                    proportions=0.48, height=0.62, cupsize=0.5, firmness=0.5,
                    race=dict(asian=0.45, caucasian=0.15, african=0.40)),
         skin="skins/middleage_asian_male/middleage_asian_male.mhmat",
         hair="hair/ponytail01/ponytail01.mhclo", brows="eyebrows/eyebrow005/eyebrow005.mhclo"),
]

def decimate(obj, ratio):
    if obj.type != 'MESH' or len(obj.data.polygons) < 800:
        return
    if obj.data.shape_keys:
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
    mod = obj.modifiers.new("dec", 'DECIMATE')
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = obj
    try:
        bpy.ops.object.modifier_apply(modifier=mod.name)
    except Exception as e:
        print("DECIMATE FAIL", obj.name, repr(e))

for cfg in CHARS:
    before = set(bpy.data.objects)
    base = HumanService.create_human(mask_helpers=True, detailed_helpers=True,
                                     extra_vertex_groups=True, feet_on_ground=True,
                                     scale=0.1, macro_detail_dict=cfg["macro"])
    base.name = cfg["name"] + "_Body"
    rig = HumanService.add_builtin_rig(base, "mixamo_unity", import_weights=True)
    rig.name = cfg["name"] + "_Rig"
    HumanService.set_character_skin(os.path.join(ASSETS, cfg["skin"]), base,
                                    skin_type="MAKESKIN", material_instances=True)
    for rel, atype in [(cfg["hair"], "Hair"), (cfg["brows"], "Eyebrows"),
                       ("eyes/low-poly/low-poly.mhclo", "Eyes"),
                       ("clothes/male_casualsuit01/male_casualsuit01.mhclo", "Clothes"),
                       ("clothes/shoes01/shoes01.mhclo", "Clothes")]:
        try:
            obj = HumanService.add_mhclo_asset(os.path.join(ASSETS, rel), base,
                                               asset_type=atype, subdiv_levels=0,
                                               material_type="MAKESKIN")
            obj.name = cfg["name"] + "_" + os.path.basename(rel).replace(".mhclo", "")
            print("ASSET OK", cfg["name"], rel, obj.name)
        except Exception as e:
            print("ASSET FAIL", cfg["name"], rel, repr(e))
    mine = [o for o in bpy.data.objects if o not in before]
    for o in mine:
        if o.type == 'MESH':
            low = o.name.lower()
            ratio = 0.42 if 'body' in low else 0.5 if 'casualsuit' in low else 0.6
            decimate(o, ratio)
    tris = sum(len(o.data.polygons) for o in mine if o.type == 'MESH')
    print("CHAR", cfg["name"], "dims", tuple(round(d, 3) for d in base.dimensions),
          "polys_after_decimate", tris, "bones", len(rig.data.bones))
    bpy.ops.object.select_all(action='DESELECT')
    for o in mine:
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = os.path.join(OUT, cfg["name"] + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True,
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True, object_types={'ARMATURE', 'MESH'},
                             use_mesh_modifiers=True, add_leaf_bones=False,
                             armature_nodetype='ROOT', path_mode='STRIP',
                             embed_textures=False)
    print("EXPORTED", path, os.path.getsize(path))
    # skin diffuse -> Players/<name>_skin.png (downscaled later by PIL step)
    skin_dir = os.path.dirname(os.path.join(ASSETS, cfg["skin"]))
    for f in sorted(os.listdir(skin_dir)):
        if f.endswith(".png") and "diffuse" in f:
            shutil.copy(os.path.join(skin_dir, f),
                        os.path.join(OUT, cfg["name"] + "_skin_src.png"))
            print("SKIN", cfg["name"], f)
            break
    bpy.ops.object.select_all(action='DESELECT')
    for o in mine:
        o.select_set(True)
    bpy.ops.object.delete()

print("GENERATE_PLAYERS_DONE")
