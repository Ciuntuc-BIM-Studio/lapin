# Lapin LiveSync for Blender 3.6+ and 4.x (forum topic 319, docs/plan-render-bridge.md).
# SPDX-License-Identifier: MIT
# Copyright (c) 2026 Ciuntuc BIM Studio SRL. Written for Lapin; MIT, as Lapin is.
#
# Lapin writes the model as lapin-live.glb with a manifest.json beside it (`project.blenderSync {folder}`). This add-on reads
# that folder: Sync Now (or Auto Sync, once a second when the manifest changed) puts the model again in the "Lapin"
# collection. What the user made in Blender stays: objects outside that collection (cameras, lights, the world), and, with
# Keep Blender Materials, the materials of the same name, which take the place of those the file brings.
#
# Install: Edit → Preferences → Add-ons → Install…, pick this file; the panel is in View3D → Sidebar → Lapin.

bl_info = {
    "name": "Lapin LiveSync",
    "author": "Ciuntuc BIM Studio",
    "version": (1, 0, 0),
    "blender": (3, 6, 0),
    "location": "View3D > Sidebar > Lapin",
    "description": "Reloads the model Lapin writes to a folder, keeping Blender's own materials and cameras",
    "category": "Import-Export",
}

import os
import re

import bpy

COLLECTION = "Lapin"
GLB = "lapin-live.glb"
MANIFEST = "manifest.json"

_last_stamp = None

# Blender names a second material of a name "Name.001": the base name is the one Lapin gave.
_SUFFIX = re.compile(r"\.\d{3}$")


def _collection():
    col = bpy.data.collections.get(COLLECTION)
    if col is None:
        col = bpy.data.collections.new(COLLECTION)
        bpy.context.scene.collection.children.link(col)
    return col


def _clear(col):
    """The objects of the last sync, and their meshes once nothing else uses them."""
    meshes = set()
    for obj in list(col.objects):
        if obj.type == "MESH" and obj.data is not None:
            meshes.add(obj.data)
        bpy.data.objects.remove(obj, do_unlink=True)
    for mesh in meshes:
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)


def _sync_now(context, force=False):
    global _last_stamp
    folder = bpy.path.abspath(context.scene.lapin_sync_folder)
    if not folder or not os.path.isdir(folder):
        return False
    manifest_path = os.path.join(folder, MANIFEST)
    glb_path = os.path.join(folder, GLB)
    if not os.path.isfile(glb_path):
        return False
    # Lapin writes the model first, then the manifest: a new manifest means a whole new model.
    stamp = os.path.getmtime(manifest_path) if os.path.isfile(manifest_path) else os.path.getmtime(glb_path)
    if not force and _last_stamp == stamp:
        return False
    _last_stamp = stamp

    keep = context.scene.lapin_keep_materials
    own = {m.name: m for m in bpy.data.materials} if keep else {}

    col = _collection()
    _clear(col)
    before = set(bpy.data.objects)
    before_materials = set(bpy.data.materials)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    imported = [o for o in bpy.data.objects if o not in before]

    for obj in imported:
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        col.objects.link(obj)
        if keep and obj.type == "MESH":
            for slot in obj.material_slots:
                m = slot.material
                if m is not None and m not in before_materials:
                    base = _SUFFIX.sub("", m.name)
                    if base in own:
                        slot.material = own[base]
    # The file's materials that the user's took the place of.
    for m in set(bpy.data.materials) - before_materials:
        if m.users == 0:
            bpy.data.materials.remove(m)
    return True


def _timer():
    scene = bpy.context.scene
    if scene is None or not getattr(scene, "lapin_sync_auto", False):
        return None
    try:
        _sync_now(bpy.context)
    except Exception as exc:  # noqa: BLE001: a failed sync must not stop the timer
        print(f"[Lapin LiveSync] {exc}")
    return 1.0


class LAPIN_OT_sync_now(bpy.types.Operator):
    bl_idname = "lapin.sync_now"
    bl_label = "Sync Now"
    bl_description = "Load the model Lapin last wrote to the folder"

    def execute(self, context):
        ok = _sync_now(context, force=True)
        if ok:
            self.report({"INFO"}, "Synced from Lapin")
        else:
            self.report({"WARNING"}, f"No {GLB} in the folder")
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


def _on_auto(self, context):
    if self.lapin_sync_auto and not bpy.app.timers.is_registered(_timer):
        bpy.app.timers.register(_timer, first_interval=0.5)


def register():
    bpy.types.Scene.lapin_sync_folder = bpy.props.StringProperty(name="Sync Folder", subtype="DIR_PATH", default="")
    bpy.types.Scene.lapin_keep_materials = bpy.props.BoolProperty(name="Keep Blender Materials", default=True)
    bpy.types.Scene.lapin_sync_auto = bpy.props.BoolProperty(name="Auto Sync", default=False, update=_on_auto)
    bpy.utils.register_class(LAPIN_OT_sync_now)
    bpy.utils.register_class(LAPIN_PT_livesync)


def unregister():
    if bpy.app.timers.is_registered(_timer):
        bpy.app.timers.unregister(_timer)
    bpy.utils.unregister_class(LAPIN_PT_livesync)
    bpy.utils.unregister_class(LAPIN_OT_sync_now)
    del bpy.types.Scene.lapin_sync_auto
    del bpy.types.Scene.lapin_keep_materials
    del bpy.types.Scene.lapin_sync_folder


if __name__ == "__main__":
    register()
