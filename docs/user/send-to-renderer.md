---
title: Send to Twinmotion or D5
order: 110.5
summary: Keep a Twinmotion or D5 Render scene in step with the model: Lapin rewrites one file at each save, and the renderer reloads it with one click, keeping its materials.
---

**File → Export → Send to renderer…** writes the model into one file that a renderer reads, and keeps that file up to date. Each time you save the project, Lapin writes the file again at the same place under the same name. In the renderer you press one button to reload it, and what you set up there (materials, plants, people, lights) stays.

- **Twinmotion** reads a GLB file. It works with Lapin as it is.
- **D5 Render** reads an FBX file, which Lapin writes through the free **FBX extension**. Without it, D5 is greyed in the dialog; **Install from store** opens the extension in File → Extensions…, then send to D5 again.
- **Other (GLB)** writes the same GLB for any other program that reloads a file (Blender, a web viewer).

Send to renderer works in the desktop app only: the browser has no file it could keep up to date. In the browser, use **Export 3D…** instead (see [Import and export](import-export.md#3d-models)).

![Send to renderer, with Twinmotion chosen](shots/send-to-renderer.webp)

## Sending the model

1. Save the project once, so the file has a folder to go to. By default it goes beside the project, as *House.render.glb* for *House.lapin*; **Choose…** puts it elsewhere.
2. Choose the **Renderer**.
3. Choose the **View**: **the whole model**, or a saved 3D view, which sends what that view shows. With phases, choose the **Phase** to send the building as it stands at its end. The **Origin** is the project base point unless you choose otherwise, so the model stays in place in the renderer when the survey point moves.
4. **Include**: the **model lights** (panel lights become spots, and the dialog says so), the **view cameras** (one per saved 3D view, named after it) and **the sun**, at the day and hour of the 3D view in front (**View → Sun and shadows**).
5. **Plants**: **Lapin's realistic plants** (the default) or **Simple bodies (to replace in the renderer)**; see [The realistic model](#the-realistic-model) below.
6. Leave **Keep up to date (rewrite on save)** ticked, and click **Send**.

The first time, import the file in the renderer as you import any model. After that, each time you save in Lapin, press **Reimport** in Twinmotion or **Reload** in D5. Lapin never asks the renderer to reload by itself: neither program lets another one do that without its own plugin.

Sending to a renderer that already has a link edits that link: the file stays where it is, and **Update and write** writes it again with the new options at once. To send a second copy elsewhere, click **New link…** beside the file.

## The realistic model

The file holds the model as the 3D view shows it in **View → Display quality → Realistic**, not its plain coloured bodies:

- **Trees, shrubs, hedges, grass and crops** are the realistic view's own plants, each one as it stands in the view: the same trunk, limbs and leaves, the same place, turn, size and shade. The plants an extension adds go too (the garden's tomatoes, maize and flowers). The file keeps one copy of each kind of plant and places it many times, so a field of a thousand plants stays small, and Twinmotion takes it as instances.
- **The materials wear their textures**: the brick, concrete, wood, plaster, stone or tiles the realistic view draws on them, in their colour and at their size. A material with its own image keeps its image.
- The plants' materials are few and named after what they are, *Leaves (Lime)*, *Grass (Lawn)*, *Bark (broadleaf)*, so you can swap them in the renderer like any other.

Each plant is an object of its own under its planting (*Lime 1*, *Lime 2*…), so you can also hide or replace them there. If you would rather use the renderer's own trees, choose **Simple bodies (to replace in the renderer)**: each planting then goes as the simple body the other views draw, a placeholder to put the renderer's plants on.

The realistic plants go into GLB files. The FBX file for D5 carries the simple bodies for now (with the textures).

If you change a planting and the file is written before Lapin has grown its new plants (an automatic save of a shared session, a moment after the change), that planting goes as its simple body once, and the link's notes say so; the next save or **Write now** puts its plants back. The sky, the ground round the site and the light effects of the realistic view are the renderer's own, and do not go into the file.

## What the renderer keeps

Twinmotion and D5 recognise what you set up by the object's name, the material's name and the place of the object in the file's tree. Lapin keeps all three the same from one write to the next:

- **Objects keep their names.** Each element is named after its name and GlobalId the first time it is written, and keeps that name even if you rename it in Lapin.
- **Materials keep their names.** A material keeps the name it had the first time the file was written, even when you rename it in Lapin, so the renderer does not lose what you set on it. A new material comes in under its own name. To give the file the new names anyway, choose **Rename materials in renderer…** on the link's status (below): the renderer then sees each renamed material as a new one, without what you set on it there. Undo takes the renaming back.
- **The tree stays the same**: the project, the building, one group per storey, the elements. An element moved to another storey changes its place in the tree, and Twinmotion resets what you changed on that object. After such a write the link's status shows a warning, with the elements named in its tooltip. If you move elements between storeys often, tick **Flat (no storeys)**: every element then sits straight under the building, and a move between storeys changes nothing in the tree.

The materials leave Lapin complete (colour, textures, roughness, metalness, glass), so a material the renderer resets still looks right.

## The link in the status bar

![The link's status in the bottom bar](shots/send-to-renderer-status.webp)

Each link shows in the bottom bar as *Twinmotion · House.render.glb · 12:03*: the renderer, the file and when it was last written. It spins while the file is written, and turns red if it could not be (a file locked by another program, a folder without the right to write); its tooltip says why. Saving never fails because of a link.

Click it for its menu:

- **Write now** writes the file at once, even when nothing changed.
- **Edit…** opens the dialog on this link.
- **Rename materials in renderer…** gives the file the materials' current names (see above).
- **Show in folder** opens the file's folder.
- **Open in Twinmotion** or **Open in D5 Render** opens the file with the program your computer opens that kind of file with.
- **Stop** removes the link. The file stays where it is; the renderer keeps its scene.

A link is part of the project: it is saved with it, comes back when the project opens, and is undone like any change.

## Send to Blender

**File → Export → Send to Blender…** keeps a Blender scene in step with the model. Lapin writes the model into a folder you choose as `lapin-live.glb` (the repeated shapes written once) with a `manifest.json` beside it, and the **Lapin LiveSync** add-on in Blender reloads it, keeping what you made in Blender: your own materials of the same name, cameras, lights and the world. It is in the desktop app; the browser has no folder to write.

![Send to Blender: the folder and Keep syncing](shots/send-to-blender.webp)

- **Folder.** Where the two files go; **Choose…** picks it. Lapin remembers the folder for each project on this computer, and offers a `blender-sync` folder beside a saved project the first time.
- **Keep syncing.** Writes the model again after each change, a moment after you stop editing. Without it, **Send** writes once. While it runs, a **Blender** chip with the time of the last write sits in the status bar: click it for **Write now**, **Edit…**, **Show in folder** and **Stop**. Opening another project ends it.
- **How to install the add-on in Blender** opens this guide. The add-on is the file `scripts/blender-livesync/lapin_livesync.py` of Lapin's source (github.com/Ciuntuc-BIM-Studio/lapin-pro): in Blender choose **Edit → Preferences → Add-ons → Install…** and pick that file, then tick it. Its panel is in the 3D view's sidebar (<kbd>N</kbd>), under the **Lapin** tab: choose the same folder, then **Sync Now**, or **Auto Sync** to reload whenever Lapin writes.

![The Blender chip and its menu](shots/send-to-blender-status.webp)

Nothing of the Blender scene goes back to Lapin: the link is one way, from the model to Blender.
