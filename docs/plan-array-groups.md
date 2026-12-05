# Arrays as parametric groups (decision 1183)

A user wrote that arrays along a path, and other arrays, "don't stay parametric or linked to the path". On 05.12.2026 Ionuț decided that every array, whatever its method (row, grid, round a centre, along a path, between two points; of elements, groups or drafting), is a kind of parametric group:

- Outside edit mode it selects and moves as one unit, as a group does.
- Entered (double-click, as a group since decision 1167), the user can (a) edit one member on its own, an override kept when the array is placed again, as moved and deleted copies already are, and (b) edit the array itself: its rule (count, steps, path, start and end) and its source member, whose changes (type, size, properties, geometry) reach every copy without an override of its own.
- Explode still ends it. Copies keep their GlobalIds throughout.

## What exists (stage 0, decisions 481, 1176, 1183)

- `LapinArray` (engine `Arrays.cs`): the rule, and the items (the original first, then each copy: its ids and where the rule put it, a grid's cell). `array.update` places the items again. The items that stay keep their ids, the new ones are copied from the original and the surplus is deleted. A copy moved by hand keeps its offset, and a deleted one stays a gap.
- The path is followed live: any command that edits it (a point moved or added, an arc, a wall's length, a road's alignment, the path moved, turned or mirrored whole) places the items again in the same undo step. Verified for drafted lines, polylines, arcs and splines, walls, roads, feature lines, hardscape perimeters and kerbs (`ArrayLinkTests`).
- Decision 1183 verification fixes:
  - The whole array carried (Select the array, then Move, Rotate or Mirror) carries its rule. With its path, it is not placed twice. A mirror that runs the path the other way (a drafted arc) follows it from its end (`reverse`).
  - Copied whole (Copy, Copy to storeys), the copies make an array of their own.
  - A deleted path leaves `pathLost`, which the Array section shows.
  - Roads, paths, ditches and retaining walls now move, turn, mirror and copy with Modify (`CorridorPlacement`). Before, they stayed where they were.

## Stage 1 (built, decision 1183): the original reaches the copies

`Arrays.Propagate`, run after every command except the array's own and the placing ones (move, align, delete, copy to storeys):

- What changed on the original (item 0, a single element) reaches every copy that still had what the original had before: its attributes that a move does not carry (sizes, heights, properties, materials named in its attributes) and its layer usage's attributes.
- Its type: a command that names only the ids and the type (`architecture.setWallType`, `structure.setType`, `furniture.setType`, `steel.setType`, `studio.setType`) is run again on the copies that had the original's old type (`Arrays.Retype`, an `ICommandFollowUp`), so each module lays its type its own way (a wall's layers, a column's section).
- Override semantics, key by key: a copy whose value differs from the original's old value keeps its own, and takes the other keys.
- What a move carries (ends, outline, points, an arc's rise, a drafted shape) stays each copy's own. A join that moves the original's end must not move the copies, and no command says whether an end moved because of a join or because the user edited it.
- Nothing new is stored, so no `IProjectUpgrade`: an array saved by an older build does this as soon as it opens.
- Tests: `ArrayParametricTests`.

## Stages 1 to 5 (built, 05.12.2026, decision 1183)

1. **Select as one unit, and an edit mode** (interface, `ui/src/platform/arrays.ts`). A click on any item, or on a member of an item that is a group, picks the array itself (`pickTarget`, as a group's member picks its group); `shownSelection` lights all its items, its properties show its Array section and its grips. The engine takes the array's id as its items (`Groups.Expand`), so Move, Rotate, Mirror, Copy and Delete work on it whole, the rule carried (`Arrays.Carried`). A double-click (`doubleClickEdit.ts`, before the group's) or **Edit the array** opens it as an edit scope (`kind: Array`): inside, a click picks one item (a group item whole), the original's Array section carries a **Source** badge, the bar says *Editing Array · Array 3 › item 5* (`ArrayCrumb`), and <kbd>Esc</kbd>, **Done** or a double-click outside leaves. Drilling (decision 1167) puts the array at the top of its items' chain. Open question 6: `drafting.transform` (drafting's own Move, Rotate, Mirror, Copy) expands groups and arrays and calls `Arrays.Carried`.
2. **The source's geometry**, inside the edit mode. A command sent while the array is open that names only the source's elements (`id`, `ids`, a batch's steps) is sent as `array.editSource {id, command, args}` (`sourceEdit`, through `executeRewriters` in `session.ts`). The command runs on the original as it would alone; what it changed of the original's place or shape (the keys a move carries, `IElementPlacement.Carried` or `Placement.Carry`, and a drafted shape, a path, an arc's rise) reaches every copy whose value is still the original's old one carried into the copy's place (`Pose.Between`, with the rule's rise), and that has no `geometry` override. A type given there reaches the copies as outside it (`Retype.Copies`). One undo step. Delete, rename and the array's own commands are not wrapped. A guest's checks (`EngineDispatcher.CommandsIn`) look inside it as inside a batch; no entry in `AllowedRemote` was needed (an editor runs any `doc.execute`).
3. **Groups and several elements per item.** `element.array` gives each member of an original of several elements or a group a key (`arrayKey`, `Arrays.MemberKey`); the copies, made from it, carry the same keys, so `Arrays.Pairs` matches each copy's member to the original's. Propagation (sizes, properties, layer usage, type, and in the edit mode the geometry) goes member by member. `ItemsUpgrade` (an `IProjectUpgrade`) keys an older array's members, each copy's taking the key of the original's member of the same class in the same place. GlobalIds stay.
4. **Overrides shown and reset.** Each copy's item keeps `overrides`: an attribute's name, or `geometry` for its place or shape (`key/attr` in an item of several). After any command, a copy it changed (not the same way as the original) records what now differs from what the array gives it, and lets go of what was given back (`Arrays.Record`). An override is kept even if the original later takes the copy's value. The copy's Array section lists them (the field's label, *Place and shape*), each with a reset button, and **Reset to the array** (`array.reset {id, keys?}`): attributes the original's, place and shape carried back by a move (so what its module drives follows) and then any shape of its own given back. In the edit mode the status bar says *Item 5 now differs from the array*. `ItemsUpgrade` fills an older array's overrides by comparing each copy with the original.
5. **Drafting arrays.** A drafted shape's own keys propagated already; its shape now goes with stage 2 (`AnnotationPlacement.Carried`), in the view's coordinates. Outside the edit mode a drafted source reshaped keeps its own shape, as an element's place does.

Tests: `ArrayGroupTests` (engine, 16 cases), `ui/src/platform/arrays.test.ts`.

What is left, and known limits:

- A copy given another type by hand is not recorded as an override (the type is a relationship, and no command resets one generically): it keeps its type, as in stage 1, but its Array section does not list it.
- A command that names the source by another argument (a module's grip naming `wallId`) is sent as it is: its sizes still reach the copies, its geometry does not.
- A module whose placement has no `Carried` (a curtain wall's cells, a stair's flights) is compared by the platform's carry: where that differs from the module's, the copy counts as differing and is left alone (never changed wrongly). The upgrade may list *Place and shape* on such a copy.
- The engine's own `core.assemblyPath` (Assemblies.cs) does not put the array at the top; the interface's chain does.
- Deleting the array's id deletes its copies, as a group's deletes its members; **Explode** keeps them.

## Open questions, with recommended answers

Answered (Ionuț, 05.12.2026): every recommended answer below is taken.

1. **Should a copy moved by hand still take the original's type and size?** Recommended: yes. A moved copy overrides only its place, which is what stage 1 does (overrides are per key).
2. **Should moving the original by hand move the copies?** Recommended: no, outside edit mode. Today the original moved alone keeps its offset like any copy, and Select the array moves the whole. Inside edit mode, a move of the source is a geometry edit and reaches the copies (stage 2).
3. **Should editing a copy's geometry inside edit mode stay an override, or ask?** Recommended: an override, said in the status bar (*Item 5 now differs from the array*), with Reset to the array (stage 4).
4. **Should arrays of groups become components automatically?** Recommended: no. A component is the user's explicit choice for "change one, all change" across the project. An array of groups gets member keys (stage 3) and propagates within the array only.
5. **Should Copy of a whole array make a linked array (one source) or an independent one?** Recommended: independent, as built. Linking arrays to each other is what components are for.
6. **Should drafting's own Move (`drafting.transform`, in the drafting-only views) carry an array's rule like element.transform?** Recommended: yes. It is the same hook (`Arrays.Carried`) and small, done with stage 1 of the interface.
