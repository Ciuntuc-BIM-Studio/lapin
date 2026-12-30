# The Properties panel from descriptor files

Forum topic 571, a community proposal by Leon (Leo9idas), approved by the user on 18.12.2026 for its steps 1 and 2. The
proposal's files are kept in `.local/forum-571/` (README, `properties.json`, `wall.json`, `door.json`, `roof.json`,
`wall.user.json`, the demo's screenshot). Decision 3881.

## The proposal's rules

Two kinds of file, both data:

- **A registry** says what each property *is*, once for every class: label, kind (`length`, `angle`, `number`, `text`, `choice`,
  `yesno`, `material`, `type`, `strip`, `dialog`, `table`, `list`, `calculated`), unit, drag step, what it resets to (`type`:
  its value comes from the type; `default`: it has a default; none: the element's own), the dialog behind it (`opens`), when
  it shows (`showIf`), its IFC name.
- **A layout per class** says *where* each property goes: `tabs > tab > main category > sub-category > [names]`. Only the
  Design tab has main categories, **Basic** and **Advanced**.

Its rules for the panel:

1. Basic has the same sub-categories for every object: **General**, **Geometry**, **Location**. What is the object's own goes
   in Advanced.
2. A new feature adds rows to an existing sub-category, or a sub-category in Advanced; never a new top-level section.
3. Every row has the same layout, one divider for the panel.
4. Values look the same everywhere: from the type, changed, read only, varies, driven by a formula. A changed value has a reset.
5. Each value is stored once, even when it shows in two tabs.
6. What is changed or checked often stays in the panel; rare settings go behind one row that opens a dialog.
7. What does not apply is hidden (the IFC class row excepted, greyed).
8. Pictures open only when asked for.
9. Tools (Flip, Reverse, Delete) are not properties.
10. The panel works the same when creating, selecting and reviewing.

User files hold only the changes (a moved row, a hidden row, a starred row in **My properties**, a step), so updates to the
defaults still arrive; a property missing from the user's file shows in its default place; an unknown name or a broken file is
skipped with a message and never leaves the panel empty; reset to default is always there. In dialogs, the same rows and value
states: many items with the same fields make a table, one item with many fields makes rows; in a table every control has its
own column, and a control that does not apply leaves its cell empty.

## Step 1: the wall type's layers as a table (built)

`shell/FrameLayerStack.tsx` (the dialog frame's layer stack, wall and floor types) is a `<table>`: number, material (select and
Pick), **Hatch**, thickness, **Core**, **Priority**, then one column per tool (`toolColumns`: a piece up the layer's height, pens
by scale, studs), up, down, remove and the chevron of the layer's other fields. A tool that does not apply (no piece up the
core's height, no studs through a framed core) leaves its cell empty, so the core's row lines up. Priority moved from the
chevron's details to its column. The old **Wall types** table (the dialog frame off, the default) has the hatch and each tool in a
column of its own too (`WALL_LAYER_COLUMNS`). Floor types share the stack and get the same columns.

## Step 2: the wall's panel from descriptor files (built)

- **Data.** `ui/src/shell/props/properties.json` (the shell's: type, storey, offset from level, base elevation, pinned, linked
  to, cut priority, top under a roof, hatch alignment) and `ui/src/modules/architecture/props/properties.json` (the wall's:
  build-up, thickness, height, length, axis length, reference line and its offset, arc rise, lean and its two choices,
  profile, layers run, top, top offset, finished floor, the ends' shapes and angles, wrap at top, the taper's four, assembly
  data) are the registry; `modules/architecture/props/wall.json` is the wall's layout. JSON, so a user file can later override
  it. A module adds its registry (`propertyRegistry`) and its layouts (`propertyLayouts`: classes, layout, the rows that draw
  each name, the sections its rows stand in for, its tools) through the module contract (`platform/module.ts`).
- **Resolution** (`shell/props/descriptors.ts`, pure, tested): a name is a registry property or `@<section id>` (a module's
  section placed whole). A property is drawn by a module's row, else by the class's engine field it names (`field`: the
  generic `FieldRow`), else it does not apply and is hidden. An unknown name or tab is skipped with a console warning; a broken
  file resolves to nothing placed. What the layout does not place still shows: a module's Model-tab section under Advanced
  (in the order the panel had them), a section of another tab on its tab, a class field no row draws under Advanced › More.
- **Rows** (`modules/architecture/wallRows.tsx`, `shell/props/genericRows.tsx`): each is the field the Wall section (WallLayers)
  and the Placement group had, with the same engine command (so one undo step), test id and tip, drawn as the dialog frame's row
  (`shell/props/PropRow.tsx`, `FrameRow`): a value of the wall's own that differs from its type's has the dot and **Back to the
  type's value**, one that differs from its default **Back to the default**; *varies* for a selection that differs.
- **The panel** (`shell/props/DescriptorPanel.tsx`, used by `PropertiesPanel.tsx` when the class has a layout): the tools strip
  (Flip, Reverse direction: rule 9), **Basic** (General: type with Wall types… as its Edit button, build-up strip and list, CAD
  layer; Geometry; Location) and **Advanced** (Ends; Joins: auto-join, cut priority, top under a roof; Construction: the taper,
  thickness at end, layer extents; Sweeps and reveals; Painted finishes; Made from solids; then the unplaced sections: wood,
  earth checks, Studio's…). **2D / View** starts with Hatch (hatch alignment); **Data / Info** with Identity (area role) and
  Performance (assembly data). Geometry's picture (the existing wall diagram, `propsTabs.DimensionDiagram`) opens from a button
  on its header and letters the rows A, B, C.
- **Tabs: kept.** The proposal's Design / Display / Data / 4D / 5D / IFC are read as aliases of today's Model (3D) / 2D / View /
  Data / Info / 4D / 5D (IFC onto Data / Info, where the IFC data is). Renaming the tabs would rename them for every class, the
  guide's pictures and scenes and the remembered tab (forum topic 480), while only the wall has a layout; so the wall's
  Basic and Advanced sit inside Model (3D). Every other class keeps today's panel until it gets its own layout file.
- **Moved for the wall** (nothing removed): Flip and Reverse to the tools strip; Profile… to a Geometry row; Wall data… to Data
  / Info › Performance; area role to Data / Info › Identity; hatch alignment to 2D / View › Hatch; the dimension drawing behind
  Geometry's picture button. The panel's Dimensions and Placement groups are not drawn for a wall (their rows are in Basic).

## Steps 3 and 4 (built 30.12.2026, decisions 5180–5183)

- **Two columns** (`shell/props/columns.ts`, `ColumnsBar.tsx`): a slim bar above the rows (**Name** | **Value**) with the panel's one divider, dragged, moved by the arrow keys (Home or a double-click: the default) and kept in the preferences (`propsNameWidth`, a percentage between 25 and 65; unset: the 40 % the rows had). Every row of the panel reads it (`--props-name-w`: the descriptor rows, Compact Properties, the plain field lists). Under 260 px the panel stacks: a name above its value, the bar gone (a `data-stacked` set by a ResizeObserver). Compact Properties stays.
- **My properties and Arrange** (`shell/props/userLayout.ts`, pure and tested; `DescriptorPanel.tsx`): a star on a row (hover, or all rows while arranging) puts it in **My properties** above Basic and leaves it where it is; **Arrange** drags a row to another sub-category, hides it (a **Hidden** list brings it back) or gives a length, number or angle its own drag step (`ScrubStep`, read by LengthField and NumberField when Drag to scrub is on); **Back to the default** empties the class's arrangement. Stored per IFC class in the preferences (`propsUser`: `myProperties`, `move`, `hide`, `step`), only the difference from the layout, so what a later build adds still arrives; an unknown name or sub-category is skipped with a console message, never an empty panel. Property names are the registry's, the ones the commands and Python use.
- **Door, window, roof and floor layouts** (`modules/architecture/props/door.json`, `window.json`, `roof.json`, `slab.json`, the roof's registry `roofProperties.json`): the same Basic (General, Geometry, Location) as the wall, the class's own under Advanced (the roof's Structure, Wall plates, Deck and falls, Eaves, Gutters, Joins; the floor's Joins, Edges, Painted finishes; the door's Escape). The module's sections stand where the file names them (`@joinery`, `@roof`, `@slab`, `@floorSlopes`…); a field no row places goes to Advanced › More, a section no file places stays where it was. `classLayouts.test.ts` checks, for each class, that every engine field and every section is shown once and that the roof's registry labels are the engine's.
- **An IFC tab**, the same for every class (not only those with layouts): the IFC class and predefined type, the property sets brought from an IFC file, the GlobalId and the type, moved from Data / Info. The tabs keep their names; this is the one added.

## What is next

Later: a way to name the registry's properties in Python and the command catalogue (the same ids), a user file that can be copied between computers, layouts for the columns, beams, stairs and the other classes, and `@parameters` in Data.

## Later

5. Later: an **info palette** (Archicad's Info Box) read from the same registry with its own list (`wall.infobar.json`); the
   **Quad** (Shift+F12) could read the layouts first, as it already shows fields by class. Type dialogs (Wall types) from the
   same rows and sub-categories.
