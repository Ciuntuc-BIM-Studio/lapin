# Copy and paste between projects (forum topic 435, bakingsheep)

Proposed (decision 2293); **S1–S3 built 19.12.2026 (decision 3940)**: the paste goes onto the storey of the same name from another project, else (and within the same project) onto the active storey; Ctrl+C with nothing selected stays the text copy. A user asked to select objects in one Lapin project, press Ctrl+C, open another and press Ctrl+V, as in CAD programs.

## What exists

- **Inside one project**: Move, Copy (`element.transform` with `op: "copy"`), Copy to storeys (`StoreyCopy`), arrays, mirror; a copy keeps what it hosts (openings, doors, windows) and names the copies of what its original named (`CopyLinks.Remap`).
- **Types only, across projects**: File → Import → Import types from a project… and type packs (`TypePacks`, `.lapintypes`): chosen types with their layer sets, materials and profiles, a material of the same name reused, a type identical to one of the project's reused, ids always new. This is the engine's existing "carry a closed set of entities into another model" code.
- **Drafting standards across projects**: `.lapinstandards` (styles, layers, line types, hatches, symbols).
- **Elements across projects, today**: Export selected objects (WBLOCK) to IFC, then Import IFC in the other project. The elements come back through IFC recognition (walls, slabs, doors… as native elements where recognised), as one group; drafting goes through DXF the same way. It works but is two dialogs and a round trip through a foreign format.
- There is no element clipboard: Ctrl+C / Ctrl+V are the browser's text copy and paste only.

## Design

1. **Copy** (Ctrl+C with a selection, Edit → Copy): the engine writes a *clip*, `{format: "lapin-clip", version: 1, base: [x, y, z], storey: {name, elevation}, view?: {kind, scale}, entities: [...], relations: [...], resources: {...}}`. The entities are the selection, what each one hosts (openings, fills, assembly parts, a room's finishes: the same riders as Copy to storeys), and, as resources, the types, layer sets, materials, profiles and drafting styles they name, collected as `TypePacks.Export` collects a type's needs. The spatial structure never goes in; each element keeps the name and elevation of its storey and, for drafting, its view kind.
2. **Where the clip lives**: the system clipboard as text (a JSON line with a recognisable header), so it crosses windows of the desktop app and browser tabs alike, and a copy in the engine session for a paste in the same project. Large clips (a whole floor) stay well inside what the clipboard takes.
3. **Paste** (Ctrl+V, Edit → Paste): resources first, by the type pack rules (a material of the same name is the project's; a type identical to the project's is reused, a different one of the same name comes in as "Name (2)"), then the elements with new GlobalIds, their links remapped by `CopyLinks.Remap`, onto the active storey (or the storey of the same name with **Paste to the same storeys**) and the active view for drafting. The paste starts as Move does, the clip's ghost on the cursor from its base point, so the user places it; Enter puts it where it was. One undo step.
4. **Paste in place** (Ctrl+Shift+V): at the clip's own coordinates, no placing step.
5. Within one project the same commands work, a copy through the clipboard.

## What does not come

- Elements linked to things outside the selection (a wall's join to a wall not copied, a dimension's reference to an element not copied) lose that link, as a copy alone does today.
- Module data that belongs to the project rather than the element (a schedule, a phase plan, cost rules) does not travel; phases and design options are left at the target's defaults.
- A pasted element from a module the target edition lacks is refused, with the list of what was left out.

## Stages

- **S1**: the clip format, `clip.copy` and `clip.paste` in the engine with tests (walls with doors and windows, a slab, a room, drafting with a text style), the type pack resource rules reused.
- **S2**: Ctrl+C / Ctrl+V / Ctrl+Shift+V in the interface (not while a text field has the focus), Edit menu items, the placing step.
- **S3**: guide pages (`interface.md`, `files.md`, both languages) and a scene.

## Questions for the user

Answered by the proposed answers (decision 3940): the storey of the same name when the target has one (from another project), else the active storey; within the same project the active storey. Ctrl+C keeps copying text when nothing is selected.


- Paste onto the active storey by default, or onto the storey with the same name when the target has one?
- Should Ctrl+C keep copying text when nothing is selected (yes, proposed)?
