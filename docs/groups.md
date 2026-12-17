# Groups, edit mode and clearing up in 3D (decision 204)

Asked for on 31.10.2026: an imported IFC file should stay a group, editable in an edit mode; selection tools in 3D (region, lasso) for clearing up, deleting and grouping; the screen's coarser copies (decision 188) for imports and links as well.

## Groups

- IFC's own: an `IfcGroup` entity (class registered by the core, kind `group`, no geometry) and `IfcRelAssignsToGroup` from it to its members (`Lapin.Platform/Groups.cs`). An element is in one group at most (`Relate` replaces), groups do not nest, only elements placed on a storey, or drafting drawn on a view (`IfcAnnotation` with a `viewId`: lines, texts, hatches, an imported DXF; a tester's report, #98), and not a link's may be members. The plan's, drawings' and 3D's right-click menu offers Create group, Ungroup, Edit group and Remove from group for the selection (`shell/selectionMenu.ts`); drawings pick a group by its member as plans do. A group with no members is taken out (`DropEmpty`).
- Commands: `group.create {ids, name?}` (groups among the ids are dissolved into the new one; "Group N" by default), `group.ungroup {ids}`, `group.remove {ids}`, `group.add {id, ids}`.
- A group id given to `element.delete` deletes it with its members; to `element.transform` it is its members (`Groups.Expand`), and a copy makes a group of the copies with the same name. What is attached to a member goes with it though it is no member (`IAttachedElements`, decision 916): a Studio void cutting it (a shape drawn on its face and pushed in, a face pushed into a wall, a solid made to cut it, once everything it cuts goes), a union's or an intersection's tools, a face pushed or pulled out of it; moved, turned, mirrored, raised, arrayed, copied (the copy's void cuts the copy) and copied to a storey, as one element moved alone carries them; Move to storey carries them too, and a solid sketched on its storey's plan takes its sketch to the target's plan, so with the storey it stands on the new level with its void (decision 1136). A member deleted on its own leaves its group.
- IFC export writes `IFCGROUP` and `IFCRELASSIGNSTOGROUP` for every group with members written. IFC import does not read a file's groups back into Lapin groups (the file comes in as one group; its own IfcGroups stay carried data on its references, `IfcCarry`).

## A group as one element: its IFC class (decision 1203)

Asked in the in-app question #237 (06.12.2026): a reception desk made of Studio boxes, grouped or made a component, classed Furniture so the schedule lists it. `ClassedGroups` (`Lapin.Platform/ClassedGroups.cs`):

- **Stored**: `ifcClass` (an IFC class of an element, `IfcElementClasses`; Furniture is IFC4's `IfcFurniture`, Studio's own `IfcFurnishingElement` taken as it), the predefined type as the entity's own, and the type's name as `objectType`, on a plain group; on the `LapinComponent` for an instance, so every instance is classed alike and its type is the component's name. Nothing new in the stored form of anything else, so no upgrade.
- **Commands**: `group.setClass {ids | id, class, predefinedType?, typeName?}` (a member given finds its group; `class: null` or `"none"` a plain group again; one undo step), the query `group.class {id}` (its class, predefined type, type's name, component, and the classes offered with their IFC4 predefined types). A classed group copied (Copy, Copy to storeys) keeps its class (`Carry`); one made a component passes its class and its type's name (as the component's name) on; Make unique keeps it.
- **Schedules and filters**: a classed group is listed (`ElementFilter.IsListed`) and its members are not; a filter's classes, the `class` and `type` facets, the fields `class`, `type`, `name`, `material` (its members', by name), `size` (width × depth × height, mm), its quantities `Width`, `Depth`, `Height` (its box in its own frame: an instance's turned back by its angle), `NetVolume` and `Count` (`Session.Quantities`), its storey (its first member's: `Spatial.StoreyOf` following the host, `ParamScopes`). The furniture module counts classed groups and components of a furniture class, and Studio solids classed Furniture that are in no classed group, in **Furniture schedule** and **Furniture by room** and their shipped field template (`ModelledFurniture`: their type's name, their predefined type in words or *Furniture*, their size, the room holding their middle), after the module's own kinds.
- **IFC**: one element of the class under the group's GlobalId (`ClassedGroupElements`), on its members' storey, named as the group, the type's name its ObjectType, its body its members' parts (a B-rep each, styled by their materials), its material theirs (one, or a constituent set), its quantities the group's; an instance's `Lapin_Component` on it. Its members are not written, nor the IfcGroup. Read back by Lapin, it is a reference of its class (the group and its members are not rebuilt).
- **Interface**: the group's properties (`GroupSection`): IFC class (None, Furniture first), predefined type, Type (a component's name, read-only, for an instance). Studio → BIM → **Classify and convert** takes a selected group or component as one row (`docs/plan-bimify.md`).
- Tests: `ClassedGroupTests` (5), `bimifyModel.test.ts`.

## The Group Manager: visibility per group (in-app report #269)

A Vectorworks-like design-layer control built on the existing groups, optional: groups made and used as before need nothing of it.

- **Stored**: `display` on the group (`grey` | `hidden`; absent: visible) for the whole project, and `groupDisplay` on a view ({groupId: visible | grey | hidden}; absent: the project's), so a new view follows the project until told otherwise. The project's 3D view keeps it in the project's `view3d`; a level's default plan becomes its plan view to keep it (`Views.OwnView`). Nothing on the members, nothing new in older projects: no upgrade.
- **Resolved** by `VisibilityGraphics` (`GroupModeOf`, from `GroupDisplay.Members`, built once per resolver): hidden in `Hides` and `HidesMark` (a grouped text or drafted shape too), grey in `Halftone`, so `ColorOf` and `OpacityOf` give drawings, sheets, PDFs and `view.looks3d` the halftone grey and the 3D's halftone opacity.
- **Commands**: `group.setDisplay {ids | id, display, viewId?}` (with a view, `display: null` lets it follow the project again; one undo step), the query `group.list {viewId?}` (named groups first by name, then "Group N" by number; members, storeys, views, project and view display). Renaming is `element.rename`.
- **Interface**: the project browser's **Groups** tab (`modules/core/GroupManager.tsx`, `groupRows.ts`), so it docks and floats with the browser; Manage → Group Manager and the group's properties open it. Named, Unnamed, and Linked references – underlays (a link's V/G/I is its `visible` and `halftone`, the same as Manage → Links). Select, Edit group (the edit scope), Zoom to group.
- **Not done**: nested groups (a group still belongs to one group at most, and groups do not nest: the report's Trees ▸ Bushes needs a change to `Groups.Make`, `Expand` and the edit scope), a link's own per-view V/G/I in the manager (Visibility / Graphics has it for IFC links).
- Tests: `GroupDisplayTests` (4), `groupRows.test.ts`.

## A shell's group (decision 3811)

What a shell builds (docs/plan-shell-volume.md) is one group, `shell: <shellId>` on it, kept by the shell at every build (`Shell/ShellGroups.cs`). Its membership is the shell's (an `IDrivenElements`): its elements are not grouped otherwise, taken out or made a component, nothing else goes in, and it is not moved as one; Ungroup on it is **Explode** (the elements made plain, no `spaceLayout` left, the shell unbuilt). The IFC export leaves it out (an `IIfcExportFilter`): its members go as plain elements. In the interface a module registers such a kind of group with `addGroupKind` (`platform/groups.ts`): a double-click on it opens the module's edit mode (the shell's) instead of the group's scope, which **Edit group** still opens; it takes no IFC class.

## Imports

`project.importIfc` takes `group` (true unless said otherwise; never for a link): what the file places anew comes in as one group named after the file (`Groups.Around`, inside the import's one undo step). The journal records `group` with the import, and a journal line written before groups (without it) is done again without one, so recovery rebuilds what was there. Fragments (`FragImport`) and mesh files (`MeshImport`) are grouped the same way. The IFC import dialog has **As one group** (on by default; hidden for a link). References read from IFC stay where the file put them (`element.transform` refuses them, as before): an imported group is cleared up and deleted, not moved.

## In the interface

- `ui/src/platform/groups.ts`: a pick of a member selects its group (`pickTarget`, plans and 3D, clicks and regions), the selection is drawn with the group's members lit (`shownSelection`); a double-click on a member opens the group (`openGroup`: the platform's edit scope, `scope.ts`), where members are picked one by one and the rest is faded and not pickable; Done or Esc closes it.
- Modify: **Create group** (GP), **Ungroup** (UG), **Edit group** (EG), **Remove from group** (`modules/core/groupTools.ts`). A group's properties: its element count, Edit group, Ungroup, Select members (`GroupSection`).
- View → **Select region** (SR, `viewport/select3d.ts`): a left drag in 3D draws a box, Space makes it a lasso, as plans do (`selectBox.ts`, `selectDrag.tsx`): to the right a window, to the left crossing. Elements are tested by their edges projected on the screen (their box when they have none), instances by their mesh box placed; an element partly behind the eye is never wholly inside a window. While it is on, the right button turns the view and the middle moves it.
- View → **Hide** (HH), **Isolate** (HI), **Show all** (HR) (`viewport/temporary.ts`): looks of their own source, the 3D view only, not saved, not undone.
- Fixed on the way: a look that made an element see-through (an edit scope, a faded phase) did nothing to an element already drawn, three.js not being told its material changed (`material.needsUpdate`).

## The screen's copies for imports and links

They already had them: references, shared bodies and linked elements are drawn through the same `Session.Render` and `MeshOfLocked` as Lapin's own, so every part of 256 triangles or more is sent with its coarser copies (`DisplayPrecisionTests.An_imported_mesh_gets_its_copies_too`). A model of many small parts (an ArchiCAD export) gains little from them (docs/plan-display-precision.md, Measured).

## Not done

- A classed group read back from Lapin's own IFC as the group it was (it comes back one reference of its class); a view filter or Visibility / Graphics by class does not see a classed group's members as of its class.

- Nested groups; reading a foreign file's IfcGroups as Lapin groups.
- Moving an imported group (its references stay where the file put them).
- 2D: hiding for now and the region in drawing views other than plans.
