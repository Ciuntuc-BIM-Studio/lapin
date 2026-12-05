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

## Stages left

1. **Select as one unit, and an edit mode** (interface). A click on any item selects the array: its items, shown with one outline and one Array section. A double-click enters it, as a group's edit mode does. Inside, a click selects one member, edits to it are overrides, and the original carries a badge (*Source*). A breadcrumb shows *Array 3 › item 5*, and <kbd>Esc</kbd> leaves. The drill-into-assemblies breadcrumb (decision 1167) already gives the levels. `Groups`-like picking in `ui/src/viewport` would treat a `LapinArray`'s items as one pick.
2. **The original's geometry**, inside the edit mode. Editing the source there sends `array.editSource {id, command, args}`, which runs the command on the original. Its placement change, expressed in the original's own frame (`Pose.Between`), is then carried to every copy without an override on those keys. Because the user is explicitly editing the source, this avoids the join ambiguity above.
3. **Groups and several elements per item.** Each copy's members are matched to the original's by a member key, as components do (`Components.MemberKey`), given at `element.array` and by an upgrade for arrays already made. Propagation then works member by member.
4. **Overrides shown and reset.** A copy's overridden keys are listed in its Array section, with *Reset to the array* (copies the original's value back). A per-item `overrides` list would be stored, with an `IProjectUpgrade` that fills it by comparing each copy with the original.
5. **Drafting arrays.** A drafted shape's own keys (its layer, colour, weight, line type) already propagate. Its shape is carried in the view's coordinates and would go with stage 2.

## Open questions, with recommended answers

1. **Should a copy moved by hand still take the original's type and size?** Recommended: yes. A moved copy overrides only its place, which is what stage 1 does (overrides are per key).
2. **Should moving the original by hand move the copies?** Recommended: no, outside edit mode. Today the original moved alone keeps its offset like any copy, and Select the array moves the whole. Inside edit mode, a move of the source is a geometry edit and reaches the copies (stage 2).
3. **Should editing a copy's geometry inside edit mode stay an override, or ask?** Recommended: an override, said in the status bar (*Item 5 now differs from the array*), with Reset to the array (stage 4).
4. **Should arrays of groups become components automatically?** Recommended: no. A component is the user's explicit choice for "change one, all change" across the project. An array of groups gets member keys (stage 3) and propagates within the array only.
5. **Should Copy of a whole array make a linked array (one source) or an independent one?** Recommended: independent, as built. Linking arrays to each other is what components are for.
6. **Should drafting's own Move (`drafting.transform`, in the drafting-only views) carry an array's rule like element.transform?** Recommended: yes. It is the same hook (`Arrays.Carried`) and small, done with stage 1 of the interface.
