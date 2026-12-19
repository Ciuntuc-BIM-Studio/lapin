bl_info = {
    "name": "Lapin LiveSync",
    "author": "Lapin BIM",
    "version": (1, 0, 0),
    "blender": (3, 6, 0),
    "location": "View3D > Sidebar > Lapin",
    "description": "Live-sync instanced GLB models from Lapin BIM while preserving Blender materials and cameras",
    "category": "Import-Export",
}

import json
import os
import bpy

_last_stamp = None


def _get_or_create_collection(name="Lapin"):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(col)
    return col


def _sync_now(context):
    global _last_stamp
    folder = context.scene.lapin_sync_folder
    if not folder or not os.path.isdir(folder):
        return False
    manifest_path = os.path.join(folder, "manifest.json")
    glb_path = os.path.join(folder, "lapin-live.glb")
    if not os.path.isfile(glb_path):
        return False

    stamp = os.path.getmtime(manifest_path) if os.path.isfile(manifest_path) else os.path.getmtime(glb_path)
    if _last_stamp == stamp:
        return False
    _last_stamp = stamp

    # Preserve existing user-edited Blender materials by name
    kept_mats = {m.name: m for m in bpy.data.materials}

    col = _get_or_create_collection("Lapin")
    for obj in list(col.objects):
        bpy.data.objects.remove(obj, do_unlink=True)

    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    imported = [o for o in bpy.data.objects if o not in before]

    for obj in imported:
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        col.objects.link(obj)
        if obj.type == "MESH" and obj.data and context.scene.lapin_keep_materials:
            for slot in obj.material_slots:
                if slot.material and slot.material.name in kept_mats:
                    slot.material = kept_mats[slot.material.name]

    return True


def _timer_cb():
    scene = bpy.context.scene
    if scene and getattr(scene, "lapin_sync_auto", False):
        try:
            _sync_now(bpy.context)
        except Exception as exc:
            print(f"[Lapin LiveSync] {exc}")
        return 1.0
    return None


class LAPIN_OT_sync_now(bpy.types.Operator):
    bl_idname = "lapin.sync_now"
    bl_label = "Sync Now"

    def execute(self, context):
        global _last_stamp
        _last_stamp = None
        ok = _sync_now(context)
        self.report({"INFO"} if ok else {"WARNING"}, "Synced from Lapin" if ok else "No lapin-live.glb found in folder")
        return {"FINISHED"}


class LAPIN_PT_livesync(bpy.types.Panel):
    bl_label = "Lapin LiveSync"
    bl_idname = "LAPIN_PT_livesync"
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "Lapin"

    def draw(self, context):
        layout = self.layout
        scene = context.scene
        layout.prop(scene, "lapin_sync_folder")
        layout.prop(scene, "lapin_keep_materials")
        layout.prop(scene, "lapin_sync_auto")
        layout.operator("lapin.sync_now", icon="FILE_REFRESH")


def _on_auto_toggle(self, context):
    if self.lapin_sync_auto and not bpy.app.timers.is_registered(_timer_cb):
        bpy.app.timers.register(_timer_cb, first_interval=0.5)


def register():
    bpy.types.Scene.lapin_sync_folder = bpy.props.StringProperty(name="Sync Folder", subtype="DIR_PATH", default="")
    bpy.types.Scene.lapin_keep_materials = bpy.props.BoolProperty(name="Keep Blender Materials", default=True)
    bpy.types.Scene.lapin_sync_auto = bpy.props.BoolProperty(name="Auto Sync", default=False, update=_on_auto_toggle)
    bpy.utils.register_class(LAPIN_OT_sync_now)
    bpy.utils.register_class(LAPIN_PT_livesync)


def unregister():
    if bpy.app.timers.is_registered(_timer_cb):
        bpy.app.timers.unregister(_timer_cb)
    bpy.utils.unregister_class(LAPIN_PT_livesync)
    bpy.utils.unregister_class(LAPIN_OT_sync_now)
    del bpy.types.Scene.lapin_sync_auto
    del bpy.types.Scene.lapin_keep_materials
    del bpy.types.Scene.lapin_sync_folder


if __name__ == "__main__":
    register()
