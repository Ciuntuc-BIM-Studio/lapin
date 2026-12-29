---
title: Send to Twinmotion or D5
order: 110.5
summary: Keep a Twinmotion or D5 Render scene in step with the model: Lapin rewrites one file at each save, and the renderer reloads it with one click, keeping its materials.
---

**File → Export → Send to renderer…** writes the model into one file that a renderer reads, and keeps that file up to date. Each time you save the project, Lapin writes the file again at the same place under the same name. In the renderer you press one button to reload it, and what you set up there (materials, plants, people, lights) stays.

- **Twinmotion** reads a GLB file. It works with Lapin as it is.
- **D5 Render** reads an FBX file, which Lapin writes through the free **FBX extension**. Without it, D5 is greyed in the dialog; **Install from store** opens the extension in File → Extensions…, then send to D5 again.
- **Godot** writes the same GLB with Lapin's own viewer for the free Godot engine beside it, which reloads the model by itself after each save (see [Send to Godot](#send-to-godot) below).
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
- **Open in Twinmotion** or **Open in D5 Render** opens the file with the program your computer opens that kind of file with. For a link to Godot, **Open in Godot** opens Lapin's viewer project in Godot.
- **Stop** removes the link. The file stays where it is; the renderer keeps its scene.

A link is part of the project: it is saved with it, comes back when the project opens, and is undone like any change.

## Send to Godot

[Godot](https://godotengine.org) is a free, open-source game engine (MIT). With **Godot** chosen as the renderer, Lapin writes the GLB and, beside it, a small Godot project of its own: for *House.render.glb* the folder *House.render-godot*. You need Godot 4.4 or newer, from godotengine.org (Lapin does not install it).

1. Send the model to **Godot** as above, with **Keep up to date** ticked.
2. Open the folder's *project.godot* in Godot (or **Open in Godot** on the link's status) and press **Run** (<kbd>F5</kbd>).
3. Work in Lapin as usual. While Lapin has the project open, the viewer follows each change as you make it (a wall moved, a material changed, a door deleted), without a save: it finds Lapin by itself and says *Live with Lapin* under the file in its panel. Without Lapin it shows the file and reloads it after each save. The camera stays where it was either way.

The viewer's panel, on the left (<kbd>H</kbd> hides it):

- **File**: the file, when it was last loaded, its meshes and triangles; **Reload**, **Open…** (another GLB), **Screenshot** (a PNG beside the file) and **Reload when Lapin saves**.
- **View**: the corner views, eye level, top and **Frame**; the cameras of the saved 3D views, when the file carries them; the field of view and the speed of <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> (move) and <kbd>Q</kbd> <kbd>E</kbd> (down, up).
- **Walk**: **Walk in first person** (or <kbd>V</kbd>) puts you on your feet: from outside, on the ground before what the middle of the view shows; inside, on the floor you look at. The mouse looks, <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> walk, <kbd>Shift</kbd> runs, <kbd>Space</kbd> jumps, a click names the element under the cross, and <kbd>V</kbd> or <kbd>Esc</kbd> leaves. Floors carry you and walls stop you; steps up to 40 cm are climbed. Set the eye height and the walking speed; **Pass through doors and plants** lets you walk through doors (on by default); with **Floors and walls** off you fly through everything (<kbd>E</kbd> <kbd>Q</kbd> up and down). **Carry a lantern** lights the rooms around you while you walk, for a model without lights of its own; the model's own lights (sent with **model lights**) light it as they are.
- **Sun**: **Lapin's sun** takes the sun the file carries (tick **the sun** when sending); or set its direction, height, strength and colour temperature yourself, and the shadows.
- **Sky and light**: exposure, sky light, haze, global illumination, ambient occlusion, indirect light and glow.
- **Ground**: a ground plane under the model (at the top of the model's terrain, when it has one), and its colour.
- **Storeys**: hide or show each storey (not with **Flat (no storeys)**).
- **Element**: click an element to see its name, GlobalId, class, type and storey; **Hide**, **Isolate** and **Show all**.
- **Quality**: Fast, Balanced or Best, for slower or faster computers.

In the view, drag with the left button to orbit, with the right or middle one to pan, and turn the wheel to zoom. What you set in the panel is kept for the next time. Lapin rewrites the viewer's scripts when a newer Lapin brings a newer viewer, unless you changed them yourself; the project file and the scene you may change in Godot as you like.

## Send to Blender

**File → Export → Send to Blender…** keeps a Blender scene in step with the model. Lapin writes the model into a folder you choose as `lapin-live.glb` (the repeated shapes written once) with a `manifest.json` beside it, and the **Lapin LiveSync** add-on in Blender reloads it, keeping what you made in Blender: your own materials of the same name, cameras, lights and the world. It is in the desktop app; the browser has no folder to write.

![Send to Blender: the folder and Keep syncing](shots/send-to-blender.webp)

- **Folder.** Where the two files go; **Choose…** picks it. Lapin remembers the folder for each project on this computer, and offers a `blender-sync` folder beside a saved project the first time.
- **Keep syncing.** Writes the model again after each change, a moment after you stop editing. Without it, **Send** writes once. While it runs, a **Blender** chip with the time of the last write sits in the status bar: click it for **Write now**, **Edit…**, **Show in folder** and **Stop**. Opening another project ends it.
- **How to install the add-on in Blender** opens this guide. The add-on is the file `scripts/blender-livesync/lapin_livesync.py` of Lapin's source (github.com/Ciuntuc-BIM-Studio/lapin-pro): in Blender choose **Edit → Preferences → Add-ons → Install…** and pick that file, then tick it. Its panel is in the 3D view's sidebar (<kbd>N</kbd>), under the **Lapin** tab: choose the same folder, then **Sync Now**, or **Auto Sync** to reload whenever Lapin writes.

![The Blender chip and its menu](shots/send-to-blender-status.webp)

Nothing of the Blender scene goes back to Lapin: the link is one way, from the model to Blender.
