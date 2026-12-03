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
4. **Include**: the **model lights** (panel lights become spots, and the dialog says so), the **view cameras** (one per saved 3D view, named after it) and **the sun**, at the day and hour set in **View → Sun and shadows**.
5. Leave **Keep up to date (rewrite on save)** ticked, and click **Send**.

The first time, import the file in the renderer as you import any model. After that, each time you save in Lapin, press **Reimport** in Twinmotion or **Reload** in D5. Lapin never asks the renderer to reload by itself: neither program lets another one do that without its own plugin.

Sending to a renderer that already has a link edits that link: the file stays where it is, and **Update and write** writes it again with the new options at once. To send a second copy elsewhere, click **New link…** beside the file.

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
