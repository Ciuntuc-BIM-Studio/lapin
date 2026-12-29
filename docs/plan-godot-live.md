# Godot live link (proposed, decision 4518)

Lapin's viewer for Godot (Send to renderer → Godot, decisions 4515–4517) shows a GLB the engine rewrites after each save. This
plan makes it a **live bridge**, the counterpart of Twinmotion's Direct Link or D5's LiveSync: a separate program, beside Lapin,
whose scene follows each change as it is made, without a save and without loading the model again. Lapin stays the model; the
viewer presents it (walk, light, weather, video, VR later).

Asked by Ionuț on 23.12.2026: "nu ca integrare în Lapin, ci ca bridge live" — not built into Lapin, a live bridge.

## 1. What exists

- **The engine serves several local clients** (`EngineHub`): the window, its detached views, the MCP bridge. Every change goes to
  each as a `diff` event (`EngineDispatcher`: `{"event":"diff","data":Diff}`), a binary frame (`BinaryFrame`: `LPF1`, the JSON
  header's length, the header, then the arrays). A diff names the elements whose render changed (`render[].nodeId`), those
  removed (`renderRemoved`, `removedNodes`), whether it is a reset (a project opened), and the project's path (`state.path`).
- **`project.exportMesh`** writes any elements (`ids`) as GLB, with the export's options (origin, lights, view, phase) and each
  node's `extras` (`globalId`, `ifcClass`, `type`, `storey`); with `binary: true` its bytes come as a buffer of the reply's frame.
- **`render.links`** lists a project's render links; a link to Godot names its GLB (`path`) and its viewer (`viewer`).
- **The viewer** (`engine/src/Platform/Lapin.Mesh/GodotViewer`) loads a GLB at run time, adapts lights and materials, builds
  collision shapes, walks, picks, and reloads when the file changes.

## 2. How the bridge works

1. **Finding Lapin.** The viewer reads `lapin.cfg` (the GLB it shows) and looks for engines on 127.0.0.1: the development port
   47810, then the desktop's 14912–14931 (`EnginePort`), or a port given (`--live-port`). It asks each for `render.links` and keeps
   the one with a Godot link to its own GLB: that engine has this project open. None: the viewer stays in file mode and tries
   again every few seconds.
2. **The first scene** is the GLB on disk, as today (written by the link). If the engine's model changed since, the first diff
   brings it up to date.
3. **Each change.** The viewer reads every `diff` header (never its meshes), gathers the changed element ids for a short moment
   (0.25 s, so a drag sends a few requests, not one per frame), and asks `project.exportMesh {ids, format: "glb", binary: true}` with
   the link's origin and lights. One request at a time; ids that change meanwhile wait for the next.
4. **Swapping.** Each element node of the answer (a node with `extras.globalId`) replaces the node with that GlobalId, at the same
   place in the tree (its world placement kept); a new element goes under its storey's group (`extras.storey`), else the model's
   root. Removed ids are freed. Lights, materials and collision shapes are adapted as on a load; the selection, the camera, the
   walker and the panel stay as they are.
5. **A reset** (another project opened, or the same one opened again) reloads: from the link's GLB when the project has one,
   else the whole model through `project.exportMesh`.
6. **Losing Lapin** (the app closed): the viewer goes back to file mode and keeps looking.

The panel's File section shows the state: *Live with Lapin (port 14912) · 3 elements updated 0.2 s ago*, or *File only*.

## 3. Stages

| Stage | What | State |
|---|---|---|
| L1 | Live updates: finding the engine, diffs, partial exports, swapping, reset, fallback to the file | built 23.12.2026 |
| L2 | Selection both ways: a click in Godot selects in Lapin, Lapin's selection lights up in Godot (`LiveLinks.Selection`, presence) | proposed |
| L3 | Camera follow: the viewer's camera follows Lapin's 3D view on request, and back | proposed |
| L4 | A read-only role for the viewer's connection (the guests' `AllowedRemote` rules, a role "viewer"): it may query and export, never change the model | proposed |
| L5 | The realistic look in partial exports (the plants and textures the interface gave the render link, `RenderLinkWriter.Look`), so a changed planting comes as its realistic plants: `project.exportMesh {realistic: true, plants}`, asked by the viewer (`live.gd` version 4) | built 23.12.2026 |
| L6 | What is set in the viewer (material overrides, people, cars, camera paths) kept beside the project by material name and GlobalId and laid again over each update | proposed |
| L7 | Opening the viewer from Lapin: File → Export → Live link to Godot… (finds Godot, writes the viewer, starts it with the port) | proposed |

## 4. Decisions

- **A separate program, not a part of Lapin** (Ionuț). Lapin needs nothing new for L1: the bridge uses the engine's protocol as
  any client does. Godot is neither shipped nor installed by Lapin.
- **The same scene as the file.** Partial exports go through `project.exportMesh` (the mesh export's one scene, lights and
  materials), never a second way of building geometry in the viewer.
- **By GlobalId.** The viewer keys elements by `extras.globalId`, not by node names (the link keeps the names it first wrote; a
  partial export names them afresh).
- **Desktop only.** In the browser the engine runs in a Web Worker with no server; the bridge needs the desktop app, as Send to
  renderer does.
- **Local only.** The viewer connects to 127.0.0.1; a shared session's guests are not its concern.

## 5. Limits known

- A partial export carries the realistic look the interface last gave (L5); a planting changed a moment before the interface
  grows it again comes as its simple body until its next change or the next save rewrites the file.
- Elements another change touches without naming them (a join's neighbour) come in the diff's render list, so they are updated
  too; a change the engine does not report as render (a view's settings) does not move the viewer.
- Very large changes (thousands of elements at once) are exported in one request; L1 does not split them.
