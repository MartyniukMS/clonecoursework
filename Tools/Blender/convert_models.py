"""
Конвертація вихідних 3D-моделей із папки Materials/ у формат, зручний для Unity.

Запуск (з кореня проєкту):
    blender -b --factory-startup --python Tools/Blender/convert_models.py -- <project_root>

Що робить скрипт:
  * SpaceRobot  - запікає модифікатори, розділяє дзеркальні руки на ліву/праву,
                  ставить півоти в суглоби (плече/лікоть/зап'ястя), масштабує до ~0.75 м;
  * DavidHead   - GLB -> FBX, центр основи в (0,0,0), текстури normal/occlusion;
  * Knight*     - обладунки, меч, щит, спис: об'єднання, децимація важких мешів,
                  нормалізація розміру, експорт текстур.
Результат пишеться в Assets/Museum/Models/.
"""
import bpy
import os
import sys
import shutil
import zipfile
import tempfile
from mathutils import Vector, Matrix

ROOT = os.path.abspath(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else os.getcwd()
SRC = os.path.join(ROOT, "Materials")
OUT = os.path.join(ROOT, "Assets", "Museum", "Models")
TMP = tempfile.mkdtemp(prefix="museum_models_")


def log(*a):
    print("[convert]", *a, flush=True)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def ensure_dir(p):
    os.makedirs(p, exist_ok=True)
    return p


def export_fbx(path):
    ensure_dir(os.path.dirname(path))
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=False,
        object_types={"EMPTY", "MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        use_mesh_modifiers=True,
        mesh_smooth_type="OFF",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
        embed_textures=False,
    )
    log("exported", os.path.relpath(path, ROOT))


def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def world_bbox(objs):
    pts = []
    for o in objs:
        mw = o.matrix_world
        pts.extend(mw @ v.co for v in o.data.vertices)
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def write_packed_image(img, path_no_ext):
    """Зберігає вбудоване (packed) зображення без перекодування кольору."""
    if img is None:
        return None
    data = None
    if img.packed_file is not None:
        data = bytes(img.packed_file.data)
    elif img.filepath and os.path.exists(bpy.path.abspath(img.filepath)):
        with open(bpy.path.abspath(img.filepath), "rb") as f:
            data = f.read()
    if not data:
        return None
    ext = ".png" if data[:4] == b"\x89PNG" else ".jpg"
    path = path_no_ext + ext
    with open(path, "wb") as f:
        f.write(data)
    log("texture", os.path.relpath(path, ROOT), len(data) // 1024, "KB")
    return path


def find_images(mat):
    """Повертає (base_color_image, normal_image) з матеріалу Principled BSDF."""
    base = normal = None
    if not mat or not mat.use_nodes:
        return base, normal
    for n in mat.node_tree.nodes:
        if n.type != "TEX_IMAGE" or not n.image:
            continue
        for link in n.outputs["Color"].links:
            to = link.to_node
            if link.to_socket.name == "Base Color":
                base = n.image
            elif to.type == "NORMAL_MAP":
                normal = n.image
    return base, normal


def flatten_to_single_mesh(name):
    """Запікає світові трансформації в меш-дані, видаляє пусті об'єкти, об'єднує меші."""
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    mws = {o.name: o.matrix_world.copy() for o in meshes}
    for o in meshes:
        o.parent = None
    for o in meshes:
        o.data.transform(mws[o.name])
        o.matrix_world = Matrix.Identity(4)
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = name + "_Mesh"
    return obj


def decimate(obj, target_tris):
    tris = tri_count(obj)
    if tris <= target_tris:
        return
    bpy.context.view_layer.objects.active = obj
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.ratio = target_tris / tris
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    log(obj.name, "decimated", tris, "->", tri_count(obj))


def normalize(obj, target_height):
    """Масштабує до target_height (вісь Z) і ставить центр основи в (0,0,0)."""
    mn, mx = world_bbox([obj])
    h = mx.z - mn.z
    s = target_height / h
    center = Vector(((mn.x + mx.x) * 0.5, (mn.y + mx.y) * 0.5, mn.z))
    obj.data.transform(Matrix.Translation(-center))
    obj.data.transform(Matrix.Scale(s, 4))
    mn, mx = world_bbox([obj])
    log(obj.name, "size", tuple(round(v, 3) for v in (mx - mn)))


def rename_material(obj, name):
    for i, m in enumerate(obj.data.materials):
        if m:
            m.name = name if i == 0 else f"{name}_{i}"


# ---------------------------------------------------------------------------
# Static exhibits
# ---------------------------------------------------------------------------

def convert_david():
    reset()
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, "head_of_michelangelos_david_optimised.glb"))
    obj = flatten_to_single_mesh("DavidHead")
    normalize(obj, 0.72)
    rename_material(obj, "DavidMarble")
    out_dir = ensure_dir(os.path.join(OUT, "David"))
    export_fbx(os.path.join(out_dir, "DavidHead.fbx"))
    with zipfile.ZipFile(os.path.join(SRC, "head-of-michelangelos-david-optimised.zip")) as z:
        for src_name, dst in (("textures/material0_normal.jpeg", "DavidHead_Normal.jpg"),
                              ("textures/material0_occlusion.jpeg", "DavidHead_Occlusion.jpg")):
            with z.open(src_name) as fsrc, open(os.path.join(out_dir, dst), "wb") as fdst:
                shutil.copyfileobj(fsrc, fdst)
            log("texture", dst)


def extract_knight_pack():
    dst = os.path.join(TMP, "knight")
    with zipfile.ZipFile(os.path.join(SRC, "Knight-Armor.zip")) as z:
        for info in z.infolist():
            if info.filename.startswith("Knight Medieval Pack/") and not info.is_dir():
                z.extract(info, dst)
    return os.path.join(dst, "Knight Medieval Pack")


def convert_knight_item(pack_dir, src_name, out_name, height, target_tris):
    reset()
    folder = os.path.join(pack_dir, f"{src_name}.Asset")
    fbx = os.path.join(folder, f"{src_name}.fbx")
    obj_path = os.path.join(folder, f"{src_name}.obj")
    if os.path.exists(fbx):
        bpy.ops.import_scene.fbx(filepath=fbx)
    else:
        bpy.ops.wm.obj_import(filepath=obj_path)
    obj = flatten_to_single_mesh(out_name)
    base_img, normal_img = find_images(obj.data.materials[0] if obj.data.materials else None)
    decimate(obj, target_tris)
    normalize(obj, height)
    rename_material(obj, out_name + "_Mat")
    out_dir = ensure_dir(os.path.join(OUT, "Knight", src_name))
    export_fbx(os.path.join(out_dir, f"{out_name}.fbx"))
    if not write_packed_image(base_img, os.path.join(out_dir, f"{out_name}_BaseColor")):
        png = os.path.join(folder, f"{src_name}.png")
        shutil.copyfile(png, os.path.join(out_dir, f"{out_name}_BaseColor.png"))
        log("texture", f"{out_name}_BaseColor.png (from pack)")
    write_packed_image(normal_img, os.path.join(out_dir, f"{out_name}_Normal"))


# ---------------------------------------------------------------------------
# Space robot (virtual guide)
# ---------------------------------------------------------------------------

ROBOT_PARTS = {
    # source object : (new name, pivot source)
    "base": ("Body", "self"),
    "Cylinder.001": ("Lens", "bbox"),
    "Cylinder": ("Neck", "self"),
    "Cylinder.005": ("Antenna", "Cylinder"),
    "Sphere.001": ("AntennaTip", "self"),
}
ROBOT_ARM = [
    # source, new base name, parent source, pivot source
    ("Sphere", "Shoulder", "base", "Sphere"),
    ("Cylinder.002", "UpperArm", "Sphere", "Sphere"),
    ("Sphere.002", "Elbow", "Cylinder.002", "Sphere.002"),
    ("Cylinder.003", "Forearm", "Sphere.002", "Sphere.002"),
    ("Sphere.003", "Wrist", "Cylinder.003", "Sphere.003"),
    ("Cube", "Claw", "Sphere.003", "Sphere.003"),
    ("Cylinder.004", "ClawJoint", "Cube", "Sphere.003"),
    ("Cube.001", "ClawTip", "Cylinder.004", "Sphere.003"),
]
ROBOT_PARENTS = {"Body": "RobotRoot", "Lens": "Body", "Neck": "Body", "Antenna": "Neck", "AntennaTip": "Antenna"}


def convert_robot():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(SRC, "space_robot.blend"))
    scene = bpy.context.scene
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)

    arm_sources = [a[0] for a in ROBOT_ARM]
    # 1) вимикаємо дзеркалення рук відносно корпусу - руки будуть окремими об'єктами
    for src in arm_sources:
        for m in bpy.data.objects[src].modifiers:
            if m.type == "MIRROR" and m.use_axis[0] and m.mirror_object and m.mirror_object.name == "base":
                m.show_viewport = False
                m.show_render = False

    # 2) запікаємо модифікатори у світовому просторі
    dg = bpy.context.evaluated_depsgraph_get()
    world = {}
    baked = {}
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:
        eo = o.evaluated_get(dg)
        me = bpy.data.meshes.new_from_object(eo, preserve_all_data_layers=True, depsgraph=dg)
        me.transform(o.matrix_world)
        world[o.name] = o.matrix_world.translation.copy()
        baked[o.name] = me
    light_mat = bpy.data.materials.get("luz")
    if light_mat and len(baked["Sphere.001"].materials) == 0:
        baked["Sphere.001"].materials.append(light_mat)

    # 3) масштаб до реального розміру ~0.75 м
    pts = [v.co for me in baked.values() for v in me.vertices]
    min_z = min(p.z for p in pts)
    max_z = max(p.z for p in pts)
    s = 0.75 / (max_z - min_z)
    for me in baked.values():
        me.transform(Matrix.Scale(s, 4))
    for k in world:
        world[k] = world[k] * s

    def bbox_center(me):
        vs = [v.co for v in me.vertices]
        return Vector((sum(v.x for v in vs), sum(v.y for v in vs), sum(v.z for v in vs))) / len(vs)

    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)

    created = {}

    def make(name, me, pivot, parent_name):
        me.transform(Matrix.Translation(-pivot))
        ob = bpy.data.objects.new(name, me)
        me.name = name + "_Mesh"
        scene.collection.objects.link(ob)
        created[name] = (ob, pivot, parent_name)
        return ob

    root = bpy.data.objects.new("RobotRoot", None)
    scene.collection.objects.link(root)
    created["RobotRoot"] = (root, Vector((0, 0, 0)), None)

    for src, (name, pivot_src) in ROBOT_PARTS.items():
        me = baked[src]
        if pivot_src == "self":
            pivot = world[src].copy()
        elif pivot_src == "bbox":
            pivot = bbox_center(me)
        else:
            pivot = world[pivot_src].copy()
        make(name, me, pivot, ROBOT_PARENTS[name])

    # Оригінальна рука лежить на +X (Blender). Робот дивиться в -Y, тож +X - це його ЛІВА рука.
    # Копії для правої руки знімаємо ДО того, як ліві меші будуть зсунуті до своїх півотів.
    mirror = Matrix.Scale(-1, 4, (1, 0, 0))
    right_copies = {src: baked[src].copy() for src, _, _, _ in ROBOT_ARM}
    for side, do_mirror in (("L", False), ("R", True)):
        src_to_new = {"base": "Body"}
        for src, base_name, parent_src, pivot_src in ROBOT_ARM:
            me = right_copies[src] if do_mirror else baked[src]
            pivot = world[pivot_src].copy()
            if do_mirror:
                me.transform(mirror)
                me.flip_normals()
                pivot.x = -pivot.x
            name = f"{base_name}_{side}"
            make(name, me, pivot, src_to_new[parent_src])
            src_to_new[src] = name

    # 4) ієрархія лише з трансляціями (без поворотів/масштабу) - зручно для анімацій
    for name, (ob, pivot, parent_name) in created.items():
        if parent_name:
            parent_ob, parent_pivot, _ = created[parent_name]
            ob.parent = parent_ob
            ob.matrix_parent_inverse = Matrix.Identity(4)
            ob.location = pivot - parent_pivot
        else:
            ob.location = pivot

    for mat_old, mat_new in (("branco_base", "Robot_White"), ("base metal", "Robot_Metal"), ("luz", "Robot_Light")):
        m = bpy.data.materials.get(mat_old)
        if m:
            m.name = mat_new

    total = sum(tri_count(o) for o, _, _ in created.values() if o.type == "MESH")
    log("robot parts", len(created), "tris", total, "scale", round(s, 4))
    export_fbx(os.path.join(OUT, "Robot", "SpaceRobot.fbx"))


if __name__ == "__main__":
    only = set(a for a in sys.argv[sys.argv.index("--") + 2:]) if "--" in sys.argv else set()
    if not only or "robot" in only:
        convert_robot()
    if not only or "david" in only:
        convert_david()
    if not only or "knight" in only:
        pack = extract_knight_pack()
        convert_knight_item(pack, "Armor", "KnightArmor", 1.80, 90000)
        convert_knight_item(pack, "Sword", "KnightSword", 1.10, 40000)
        convert_knight_item(pack, "Shield", "KnightShield", 0.95, 40000)
        convert_knight_item(pack, "Spear", "KnightSpear", 2.30, 15000)
    shutil.rmtree(TMP, ignore_errors=True)
    log("done")
