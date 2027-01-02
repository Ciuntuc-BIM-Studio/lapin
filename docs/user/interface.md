---
title: The interface and shortcuts
order: 15
summary: Comfortable, Compact and Focus modes, folding the side panels, and the keyboard shortcuts you can change.
---

<!-- video interface -->

## Workspaces

A workspace shows only the ribbon tabs your work needs, in the order that work uses them. Choose it from the button beside the quick-access icons, which names the workspace you are in, or on the start screen, at the top of **View → Interface…**, or from **Commands…** (Workspace: …): **All** (every tab of your edition), **Architecture**, **Structure & rebar**, **MEP**, **Site & site works** or **Drafting 2D**. The project stays one: a hidden tab's tools are still in Commands… and the keyboard shortcuts, and a model made in one workspace opens whole in another.

![The workspaces in View → Interface…](shots/workspaces.webp)

Variants of one element sit under one button marked with a small arrow: **Curtain wall** (also from lines, a curtain system, a curtain system on a face), **Attach to roof** (and Detach), **Attach bottom** (and Detach), **Area by outline** (with Add to area and Subtract from area), **Level point** (with Level line, Floor slope arrow and Floor region), **Entrance steps** (and Entrance ramp) and the schedules of the stairs and of the sunshades. Click the button to open its list and pick the variant; the button then shows the one you picked last, and every variant is still in **Commands…**, in My tools and on its keys. The main tools (Wall, Opening, Floor, Roof, Room, Area, Stair, Ramp) stay one click away. **Wall** and **Roof** are split buttons: a click on the button itself starts the tool it shows (Wall or Roof, or the variant you picked last), and the small arrow beside it opens the list of the others (Curved wall and Wall from solids; Roof configurator). The arrow is a button of its own, so the keyboard reaches it with <kbd>Tab</kbd> and opens it with <kbd>Enter</kbd> or <kbd>Space</kbd>.

The other tabs gather their variants the same way (a ▾ marks a pulldown, the same list opens whichever way you reach it). **Interior**: **Finish painter** (a split button with Brush, Eyedropper and Clear; **Split by rectangle** and **Split by line** under one button), **Ceiling** (with Ceiling in a room; **Light panel** and **Air diffuser** under one button), **Skirting in room** (with Skirting), **Place** (with Chairs around) and the furniture schedules under **Furniture schedule**. **Architecture**: **Join walls** (a split button, with Mitre new corners and Join capture distance…), **Balcony** (with Balcony by outline and Gallery edge), **Wall sweep** (with Sweep on selected walls) and **Wall reveal** (with Reveal on selected walls). **Structure**: **Column** (with Columns at grid), **Pad footing** (with Pad footings under columns), **Pile** (with Pile cap and Piles under footings), and the three loads of the analysis (Area, Line, Point) with the two imports. **Wood**: the five schedules under **Timber schedule**. **Steel**: **Member** (with Column and Open-web joist), **Mitre** (with Fit) and the two schedules. **Simple rebar**: the straight, L, U, polyline, tie and shaped bars under one button, **Bar in section** (with Same bar in section), **Free bar**, **Rebar set** (with Rebar set in region) and **Bar schedule** (with Bending schedule and Bar shapes). **Site**: terrain on an outline (with a picked outline), **Platform** (with Hole in platform), **Raise** (with Lower, Flatten, Smooth and Brush), **Path** (with Road from linework and Corridor), **Hardscape**, **Plant**, the channel and kerb with their along-a-line versions, **Entourage** (with Row and Area), **Import terrain** (DEM / GeoTIFF / ASC, heightmap, point cloud, DXF points), **Import map data** (orthophoto, GeoJSON, CityJSON, buildings from a point cloud), and in the **Garden** group the bed, the crop row and the field plot under one button; formwork and scaffolding in the same way. **Draft** and **Annotate**: **Add shapes** (with Subtract, Intersect and Merge), **Hatch** (with Hatch by points), the linework edits, the points of a dimension string, the door and window tags, and the sheet's legend, scale bar, north arrow and revision cloud. **View**: **Render** (with its settings, the panorama and video, the queue), **Section box**, **Callout** (with its circle and polygon), **Hide** (with Isolate and Show all), the storeys in 3D and the six layouts of the panels. **Manage**: **Profiles** (with Profile libraries) and **Phase of selection**. A page that names a tool beside another may therefore mean the one under its arrow; each is still in **Commands…**, in My tools, on its keys and in the rails.

When the ribbon's tools are wider than the window, the mouse wheel over them scrolls them sideways.

The tabs stay on one line. When the window is too narrow for all of them, the last ones go under **More** at the end of the row; the tab you are on and **View** (the section box, the windows, Interface…) always stay in sight.

The tabs are grouped by the work they serve. **Interior** holds the finishes and the furniture. **Site** holds the terrain, the landscape and the site works (scaffolding and formwork). **Construction** holds the work schedule and the estimate (4D and 5D).

Show, hide or move a tab under **Tabs** in the same dialog and the choice becomes **My workspace**, kept on this computer for next time; the other workspaces are still there to switch to. **View** always stays, since Interface… is in it.

### Workspaces of your own

Show, hide or move a tab under **Tabs** in a built-in workspace and Lapin makes your own from it (the first is called **My workspace**), so the built-in one stays as it was. You can keep as many as you like, each with its own name, listed beside the built-in ones in the workspace button, on the start screen, in the Window menu and in **Commands…**. A *My workspace* kept by an earlier version is still there, with its tabs, its quick tools and its floating toolbar.

**Workspaces…** (at the foot of **View → Interface…**, in the workspace button's menu, or in **Commands…**) opens one dialog for all of it:

![The Workspaces dialog: the list of workspaces, the tabs of the selected one, its custom tabs](shots/workspaces-dialog.webp)

- **The list** at the left holds the built-in workspaces, then yours. Click one to see it at the right; double-click it to switch to it, or press **Use this workspace**.
- **New…** makes a workspace with the tabs of the one selected. **Duplicate…** makes a copy that also keeps what the original has per workspace: its floating toolbar, quick tools, ribbon position and custom tabs. **Rename…**, **Delete…** (after asking) and the arrows (a place in the list) work on your own workspaces; a built-in workspace stays as it is, duplicate it to change it.
- **The tabs** of the selected workspace are ticked to show or hide, with arrows to move a shown tab left or right. **View** always stays.
- **Custom tabs** are the tabs you made yourself (see *More than one tab of your own* below). Tick the workspaces a custom tab shows in; one that was never chosen shows in every workspace, as before, and **My tools** always does. **New custom tab…** here makes a tab that starts in the selected workspace only. **Edit tools…** opens the tab's tools; the tab can be renamed, moved or deleted here too.
- **Export…** writes the selected workspace to a small file (its name, tabs, custom tabs and what it keeps per workspace); **Import…** reads one as a new workspace, so a colleague's can be shared by mail.

Everything is kept on this computer with the other interface settings.

For example, model and annotate in **MEP**; for the costing make **MEP costing** with only the Quantities, Schedule and Cost tabs and a custom tab of your own: switching between the two shows one set of tabs or the other.

## Three modes

**View → Interface…** (<kbd>Ctrl</kbd> <kbd>.</kbd>) chooses how much stands around the view. Pick one of the three modes at the top of the dialog; the change shows at once. Lapin starts in **Comfortable**; the fourth mode, **Flow** ([below](#flow-and-its-extras)), is one pick away. The quick tools' rail at the left edge and the general tools' rail at the right edge show in every mode; you can fold or hide them yourself.

![The Interface dialog: the three modes, and each part on its own](shots/interface-dialog.webp)

- **Comfortable** is the window as the other pages show it: the ribbon with large tools and their names, a command line under each drawing, and the HUD, the hint, the length and angle fields, the key plan and the quick tools over the view.
- **Compact** gives the view most of the window:

![Compact: more room for the drawing](shots/interface-compact.webp)

1. **The ribbon** is one band of icons. Thin rules part the groups. Hover over a tool to see its name, its keys and its group.
2. **The project browser** folds to a rail. Its icons open the project, the levels or the IFC tree over the view for a moment.
3. **The quick tools** stand in a rail at the window's left edge, and **the general tools** (Move, Copy, Rotate, Array…) in one at its right edge (see below).
4. **The key plan** is a button. Click it to open the map, and its × to fold it again.
5. **One status line** holds the tool's name and what it asks for, what you type, the length and angle fields while you draw, SNAP, ORTHO and POLAR, the level and the view, then the project.

- **Focus** keeps only the tabs and a thin command line. Click a tab and its tools drop over the view; the band folds again once you pick a tool, or with <kbd>Esc</kbd> or a click elsewhere. The panels hide. When something is selected, a small card shows what it is and its first properties; **All properties…** opens the properties panel over the view. <kbd>Tab</kbd> brings both panels back, and hides them again.

![Focus: the selection in a card](shots/interface-focus.webp)

The ribbon's large tools show their keyboard letters while you hold <kbd>Alt</kbd> alone, as Office's key tips do; their tooltips always have them. **View → Interface → Keys on tools** can show them **Always** instead of **While Alt is held**, the default, or **Toggle with Alt**: a short tap of <kbd>Alt</kbd> shows the letters and the next tap hides them (any other key, <kbd>Esc</kbd>, a click or leaving the window hides them too), and the browser's own menu bar does not take the focus. In Comfortable, a band wider than the window shows its small tools as icons only, with their names in the tooltips, until the window is wide enough again. The **Group** panel, on the tabs that have it, holds **Create group**, **Make component**, **Make apartment type**, **Add to detail set**, **Ungroup**, **Edit group** and **Remove from group**.

**Tooltips with a line of explanation.** Rest the pointer on a tool button (in the ribbon, My tools, the ribbon on a side, or either tool rail) and, after a short pause, a small card shows its name, its keys and a line saying what it is for. A tool with no explanation shows its name and keys only. In **Comfortable** the **Draft** tab shows its tools as buttons with their names again (the first of each group large, the rest small); **Compact** keeps Draft as one low band of icons.

In every mode the top bar keeps **Undo** and **Redo** at its right end: with their names in Comfortable, as two arrows in Compact and Focus (<kbd>Ctrl</kbd> <kbd>Z</kbd> and <kbd>Ctrl</kbd> <kbd>Y</kbd>; their tooltip says what they undo).

**The undo history.** The small arrow beside **Undo** lists the steps you can undo by name, the most recent first (*Rename*, *Wall*, *Move*…); the arrow beside **Redo** lists the ones you can do again. Point at a step and it is marked with every step above it, and the bottom of the list says how many a click takes; click it and they are all undone (or done again) at once, as if you had pressed Undo that many times. The list shows the latest 50 steps and says how many older ones there are. **Edit → Undo history…** and **Redo history…** open the same lists. In a shared session each person lists and undoes only their own steps. While an edit mode with its own undo is open (a sketch, the shell's draft) the arrows are hidden: Undo there takes that mode's steps.

How many steps are kept is set in **Preferences → General → Undo → Undo steps kept**: **All (no limit)** by default, as before, or 20 to 1000. Past the limit the oldest steps are dropped and the memory they hold is freed; the changes themselves stay in the model. A shared session keeps every step whatever the limit. Whatever the limit, the steps kept hold at most **Undo memory kept**, beside it: 64 MB by default of what they took out of the model; past it the oldest go, the last step always stays. Leave it empty (or type 0) for no limit, or give a larger figure if you have memory to spare. Ordinary edits hold little, so thousands of them fit; a step that replaces many elements holds them all, so a notebook's **Run all** run again and again keeps the last few of its runs (seven of a large one).

Below the modes, each part can be set on its own: the ribbon, the quick tools (or none: the number keys still work), the general tools' rail, the command line, the HUD, the tool's prompt and fields, the key plan, the panels and the height of the property rows. Changing one part makes the choice **Custom**.

When the ribbon is set to **Opens from its tab**, the pin beside the tabs (or **Pinned open** under **Ribbon when it opens** in the same dialog) keeps the band open under the tabs; unpinned, the band opens over the view from a tab and folds after a tool, on <kbd>Esc</kbd> or on a click outside. **Ribbon when it opens** also chooses whether it opens as **Icons only** or **Large with names**. These two are kept apart from the modes, so changing the mode does not undo them.

Below the parts, **Tabs**: untick the ribbon tabs you do without (an architect may hide Structure, Simple rebar and MEP, an engineer Architecture and Site). View always stays, since Interface… is there. The tools of a hidden tab are still in Commands… and in the keyboard shortcuts.

**Dialogs.** **Use the new dialog frame** (in the same dialog) shows the door and window configurator, Materials, the type dialogs and the libraries in a frame of three zones instead of one long form, and the other dialogs follow one by one (the wall, floor, stair, structure and furniture types are in it now, and so are Visibility / Graphics and the schedule dialogs (the schedule list, the field schedule's editor and the templates)). At the left a narrow rail of icons chooses what the list beside it shows (the project's types, or the styles); the list hides with the button at the foot of the rail, and the rail stays. In the middle the settings are in tabs (**Geometry**, **Look**, **Facade items**, **2D**, **Data**), and in each tab in groups by part (frame, sash, panels, glass, sills…) that open and close; a closed group says in one line what is inside, such as `70 × 60 · PVC`. A group whose values no longer match the type's style carries a dot and a button that takes the style's values back. At the right the preview is the engine's own drawing, in tabs (elevation, plan, section, 3D); a click on a pane or on the frame in the elevation brings up that part's settings. The dialog can be resized by its corner and rolled up to its title bar with the button beside the cross, and it remembers its tab and which groups were closed. The frame is the default (since the audit of 24.12.2026): untick **Use the new dialog frame** to have the old dialogs back, and Lapin keeps your choice.

**The buttons at the foot of a dialog** follow one rule. A dialog whose changes apply as you make them (Visibility / Graphics, Sections, Links, Versions…) has a single **Close**. A dialog that asks first has **Cancel** and, last at the right, a button named for what it does (**Apply**, **Save**, **Import**, **Convert**…); Enter in a one-line field presses that last button. Extra actions (Reset, Import…) are at the left.

**Pin as panel.** A resizable dialog that you tune while watching the plan (**Materials** and **Visibility / Graphics** for now) has a **Pin as panel** button beside its cross. It leaves the modal layer and becomes a tab of the Properties dock, its changes applying as you make them, so the plan shows the effect while you work; the dock widens to fit it, and you can drag it wider. **Open as a dialog** in the tab's head, or choosing the same dialog from a menu, takes it back; the cross at the tab's corner closes it. One dialog is pinned at a time.

![Visibility / Graphics pinned beside the plan](shots/pinned-panel.webp)

Lapin keeps your choice on this computer, for you. The desktop app and the browser keep theirs apart.

## The ribbon's density

Each ribbon group holds large tools and, beside them, small ones. **Essentials** shows a group's large tools and gathers its small ones under one **More ▾**, which opens them as a list (with their keys); a group with a single small tool keeps it in sight. **All** shows every tool, as the ribbon always did. The role cards on the start screen (Architect, Structural engineer, MEP engineer, Roads & site) begin in Essentials; Drafting 2D, All disciplines and every copy that already existed stay on All. Switch it in **File → Preferences → Interface → Ribbon density**; once you have, a role card no longer changes it.

![The Architecture tab in Essentials](shots/ribbon-essentials.webp)

When the window is too narrow for every tab, the tabs that do not fit go under **More**, but the two tabs you used last stay in sight beside the current one and **View**, instead of always the first ones.

## Flow and its extras

Lapin starts in **Comfortable**, the full interface, with the **Flow extras** below turned on. **Flow** is the lighter alternative: the view first, the ribbon dropping from its tabs and both side panels folded to rails, while the quick tools' rail (left) and the general tools' rail (right) stay, as in every mode. Pick it on the start screen, under **Workspace**, or in **View → Interface…**. Unticking **Flow** on the start screen turns the extras off and brings Comfortable back. The floating row of quick tools at the bottom of the view is still there as a choice under **Quick tools** in the same dialog, but no mode uses it. A copy of Lapin that had Flow chosen keeps Flow, with the quick tools' rail docked; one that had never chosen a mode starts in Comfortable.

Flow is also the fourth mode of **View → Interface…**: picking it turns the extras on too, and choosing another mode afterwards leaves them as they are. Each extra can be switched on or off by itself in **File → Preferences… → Interface → Flow extras** (**Turn all on** and **Turn all off** are there too). Lapin keeps your choice.

- **ViewCube in the 3D view**: a small cube at the top right of the 3D view; click the middle of a face to look straight at it (Top, Bottom, the four sides), a band along an edge to look at that edge at 45°, or a corner for an isometric view from that corner; the view turns there smoothly. **ISO** gives the south-west isometric view, and **PERSP**/**ORTHO** switches the projection. Drag the cube to orbit the view; **↶** and **↷** turn it 90° left or right. It stands left of the key plan, or of its button, so both stay within reach.
- **The same controls in every view** (forum topic 551): **Fit** and a **Zoom** menu at the top right of a plan, a section, an elevation and the 3D view, beside the view's toolbar and its scale, so nothing drawn is covered at the foot (forum topic 661); in 3D a **Display** menu at the top, beside the mode and level card. See *The 3D view* in Views.
- **Selection toolbar over the view**: with something selected and no tool on, one small toolbar at the bottom right: the fixed commands first, always in the same order (**Move**, **Copy**, **Rotate**, **Mirror**, **Delete** and **Properties**, which shows while the Properties panel is closed), a divider, then the tools you usually press next (**Suggest tools**, below). A command that does not apply to the selection is not shown (no Mirror for a selection that cannot be edited). Its tooltips show your own keys (Keyboard shortcuts…). Delete does what the <kbd>Delete</kbd> key does. Its tag says the class of what is selected and how many (*Door · 2*); a selection of different classes, a wall and a door, says *2 elements* (the classes in its tooltip). **Right-click it** to move a button earlier or later, add a divider, remove a button, **Add a command** (Offset, Isolate, Hide, Zoom selection…) or **Reset the toolbar**; the same Reset is in **View → Interface… → Selection toolbar**. Everything it offers is also in the **Modify** tab, whole.

![The selection toolbar: fixed commands, a divider, a suggested tool](shots/selection-toolbar.webp)
- **Model health in the status line**: a pill that counts very short walls, walls lying on top of each other (each pair once, worked out by the engine: [Walls on top of each other](walls.md#drawing-walls)), columns at the same point and elements on no level; click it for the list, and the crosshair beside an entry selects it and zooms to it.
- **A shortcut tip after the same ribbon tool is clicked three times**: once per tool, a notice with its keys.
- **Walk and Plan + 3D buttons before the view tabs**: Walk starts walking in 3D (in the active level's first room, else where the 3D view looks); Plan + 3D splits the view into the plan and the 3D view, and a second click closes that split. A split you made yourself is left alone.
- **Keys shown as keycaps in the tool hint**: Shift, Space, Enter, Esc… drawn as keys, lit while held.
- **Volume preview while placing in 3D**: walls and floors drawn in 3D show their height as a see-through volume before the click.
- **Hold X in 3D to look through in X-ray**: hold <kbd>X</kbd> for a moment and the 3D view turns X-ray until you let go; a quick tap of X still goes to the command line (EXPLODE), and the held key types nothing more.
- **Drag a field's unit to change its value**: drag left or right on the unit after a length or number field (or <kbd>Alt</kbd>-drag in the field); <kbd>Shift</kbd> is finer, <kbd>Ctrl</kbd> coarser, and the value is kept once, as one undo step, when you let go. A field of whole numbers stays whole.
- **Role cards on the start screen**: Architect, Structural engineer, Roads & site, MEP engineer, Drafting 2D or All disciplines, the mode, the mouse style and **Guided sandbox** (a small started model with **Help → Interactive missions…** for that role, one undo step).

Two more stand on their own, off until chosen there: **Quick tools chosen for the workspace** (each workspace's 1–9 tools picked for that discipline; on when you pick a role card; the slots you filled yourself stay), and **Tactile feedback sounds (snap, place, undo)**; while they are on, a speaker in the status line mutes them.

Whatever the mode, Commands… (<kbd>Ctrl</kbd> <kbd>K</kbd>) holds **Radial menu** (<kbd>Alt</kbd> <kbd>Q</kbd>: the common tools, or the selection's actions, in a ring at the pointer), **Pick & create similar** (<kbd>Alt</kbd> <kbd>I</kbd>: the selected element's tool with its type), **Build replay (time-lapse)** and the camera bookmarks: <kbd>Alt</kbd> <kbd>Shift</kbd> <kbd>1</kbd>–<kbd>4</kbd> keeps the 3D view in a bookmark, <kbd>Alt</kbd> <kbd>1</kbd>–<kbd>4</kbd> goes back to it. All of them can be bound to other keys in Keyboard shortcuts….

### Small touches that help everywhere

- **Words from other programs.** In **Commands…** type the word you know from Revit, Archicad, AutoCAD or SketchUp (*grid*, *xref*, *zone*, *push pull*, *visibility graphics*…): the command comes up by its Lapin name, and its row says which word found it (*Revit: grid →*). About 170 such words are known; none replaces a name, a shortcut or a typed command.
- **Enter accepts a dialog.** In a one-line field of a dialog, <kbd>Enter</kbd> does what the dialog's main button does (<kbd>Ctrl</kbd> <kbd>Enter</kbd> in a text box). A field that uses <kbd>Enter</kbd> for itself (a table cell, a search box) keeps it. <kbd>Esc</kbd> closes, as before.
- **Hints with no tool on.** The banner over the view also names the keys that work now: with a selection, <kbd>Delete</kbd>, <kbd>Esc</kbd> and <kbd>Tab</kbd> held; over a grip, <kbd>Shift</kbd> and <kbd>Ctrl</kbd>; over a grip several elements share, <kbd>Tab</kbd> to pick the next one and <kbd>Alt</kbd> to move one alone. It is one of the Flow extras (*Keys shown as keycaps in the tool hint*).
- **What is this?** Right-click the selection toolbar, the key hint or the mode card over the view: **What is this?** opens the guide, and **Hide this** (where a Flow extra switches it) turns it off.
- **Errors in words.** A message that named an element by its code now says its name; the engine's own text is under **Details**.
- **Small windows.** On a window under 1400 × 820, the interface style dialog offers the **Compact** layout, ticked.
- **Updating…** shows in the status bar when an edit takes longer than a moment, so you know it was taken. The status bar leaves out whole chips (the last ones first) when the window is narrow, never half of one.

## The Info bar layout (optional)

**View → Interface… → Layout** offers a second arrangement beside Lapin's own: **Info bar layout**. It is off unless you turn it on, it is kept for you on this computer (the desktop app and the browser apart), and it never changes a project. The ribbon, the command line, the panels and the rails stay where they are; the layout only adds parts. **Lapin (as it is)** turns it off again.

![The Layout row of View → Interface…](shots/info-bar-choice.webp)

Its first part is the **Info bar**, a band under the ribbon that shows the settings of what you are doing, in one place:

- **A tool**, such as the Wall: its name, its **type** (the same list as Tool Properties, with **Edit types…**), what the type is (its layers and thickness), and the tool's own bar: the drawing method (line, arcs, rectangle…), the line it is drawn on, its top and the rest the command line's bar offers. A change in the bar is the tool's change, so the command line, Tool Properties and the drawing methods palette show it at once.
- **A command** typed on the command line (LINE, MOVE…): its name and its options.
- **A selection**: its class and how many are selected (*2 elements* when they are of different classes), its name and its main fields (the ones the selection card shows in Focus mode, and a few more of the same list), edited as in Properties: a change goes to every selected element of that kind, in one undo step.

At the right end the bar says what the command line asks now. While the Info bar is open, a tool's options stand in it once, and the tool's prompt is not repeated in a banner over the view (fold the bar and they return to the command line). The buttons of the tool's bar keep their own width in it, in one row that wraps only when the window is narrow. The command line stays the place where a command's follow-up options are typed: every option the bar shows can also be chosen there, by its letter or a value, as before. The arrow at the bar's left end folds it to one line (the tool's or the selection's name and the prompt); Lapin remembers it.

### Use for new

Beside a type or style list, in **Tool Properties**, the Info bar and the command line's bar, a small **★ Use for new** button makes the choice shown the project's default for new elements: the wall type a new wall takes, the dimension style of new dimensions, the text style of new texts, the pattern of new hatches, the line type of new drafted lines, the Wall tool's exterior side, and (in a sheet's properties, **New sheets**) the paper and orientation of new sheets. The default is kept with the project and saved in it, so every session of it, and everyone who opens it, starts with it; pressing the button is one step to undo. Lit, the choice shown is already the default (with no default kept, the built-in choice is shown lit: Standard, LINES45, By layer, the exterior on the right); press it lit to go back to the built-in default. A choice made in the list without the star holds for the session only, as before. What was drawn before never changes: a default is only what a new element takes when nothing else is said. A type or style that is later deleted stops being the default, and the built-in one comes back.

![Tool Properties while the Wall tool is on: the type and its ★ Use for new, lit](shots/use-for-new-type.webp)

![The Info bar while the Wall tool is on](shots/info-bar-tool.webp)

The layout's other parts are the **Tool column**, the **Project map** and the **Classic menus**, each a separate tick in the same row.

## Interface text size

If the ribbon, the panels and the rails are too small to read, **View → Interface…** has **Interface text size**, a slider from 90 % to 150 % in steps of 5 (100 %, the default, is the interface as it always was). It scales the ribbon, the project browser and Properties, the tool rails and the tool column, the dialogs and the status bar at once; the drawing itself (the plan, the 3D view, sheets) is not scaled, and the panels grow with their text. The keyboard does it too: <kbd>Ctrl</kbd> <kbd>=</kbd> makes the text bigger, <kbd>Ctrl</kbd> <kbd>-</kbd> smaller and <kbd>Ctrl</kbd> <kbd>0</kbd> goes back to 100 %, and the status line says the new size. Lapin keeps it on this computer, the same for every project.

## The drawing methods palette

While a drawing tool that has several ways of drawing is on, its methods float over the view as icons, as Archicad's pet palette does: a wall, a beam, a strip footing or a room separation line offers **Line**, **Arc (3-point)**, **Arc / Circle (Centre)**, **Arc (Tangent)** and **Arc (2 Tangents + Pt)**; a floor, a ceiling, a floor opening, a room by outline, a terrain, a hardscape or a balcony offers **Polygon** (with **Arcs**, <kbd>Space</kbd>), **Rectangle**, **Rotated rectangle** (three clicks: the start, a point giving the direction and the first side, then the width), **Circle**, **Ellipse** where the tool has it, **Inside walls**, **From drawn shape** and **From room**; **Rectangle** (RECTANGLE) offers **Rectangle** and **Rotated rectangle**; **Polyline** (PLINE) offers **Line** and **Arc**, and in arc mode the arc's **Angle**, **Direction**, **Second point**, **Radius** and **Centre**. A click on an icon chooses the method, exactly as the list or the buttons in the command line's bar do (they are the same choice: change it in one and the other follows); hover an icon for what it asks for and its key. A tool with only one way of drawing shows no palette.

**Parallel and Perpendicular.** A tool or command that draws straight segments in a plan (a wall, a beam, a strip footing, a room separation line, a floor's or a room's outline, a polyline, **LINE**, **PLINE**) also has two buttons in the palette, **Parallel** (<kbd>Alt</kbd> <kbd>P</kbd>) and **Perpendicular** (<kbd>Alt</kbd> <kbd>Shift</kbd> <kbd>P</kbd>), as Archicad's pet palette has. Click one, then click a straight edge in the plan: a wall's side or axis, a drafted line, a polyline's side, a slab's or a room's edge, or a side of what you are drawing. The edge is drawn dashed in magenta with ∥ or ⊥, and the segment being drawn is held parallel or square to it from its last point; click its end, or type its length. The hold is for that one segment: once its end is placed it lets go, so each segment can take its own reference, and the other methods (an arc after it, tangent) go on as before. It can be chosen before the first point too; it holds from that point. The button again, or <kbd>Esc</kbd>, drops it. Clicked where there is no straight edge, it waits for one.

![A wall held square to a sloping wall picked with Perpendicular](shots/ref-perpendicular.webp)

![The Wall tool's methods palette over the plan while a wall is drawn](shots/method-palette.webp)

- Drag it by its grip (the dots on its left) and it stays there, for every tool, on this computer.
- The pointer button beside the icons makes it **follow the cursor**: it then stands beside the last point you clicked, so the methods are always a short move away; click it again to keep it in one place.
- The double arrow folds it to a single icon, the method on; click that icon to see them all again.
- The cross hides it. **View → Drawing methods palette** shows it again (and hides it), and **Preferences → Drawing → Drawing methods palette** has the same switch and the choice between fixed and following the cursor.

![Folded to the method on](shots/method-palette-folded.webp)

## Quick tools

The quick tools are a rail of slots at the window's far left edge, left of the project browser (View → Interface… can float the first nine at the bottom of the view instead, or turn them off). The keys <kbd>1</kbd>–<kbd>9</kbd> start the first nine; the rail is not limited to nine: it lists as many slots as you fill, as many as fit the window's height, and a **⋯** button at its foot opens the rest as a menu. The tools after the ninth have no number key. Four more stand after the ninth, for every workspace: **Script** (the Python editor), **Graphs**, **Text** (the annotation text) and **Table** (a table on the view, like the one on the Draft tab), when your edition has them; they have no number key, and their tooltips give their names and keys (<kbd>TX</kbd>, <kbd>TT</kbd>). A rail you set yourself keeps its tools as they are; **Reset quick tools** brings these back. Each workspace has its own: they start as your edition gives them, and you choose them yourself:

![The quick tools rail at the right edge](shots/quick-tools-edge.webp)

- drag a tool from the ribbon onto a slot. A tool stands in one slot only, so it leaves the one it was in;
- drag one slot onto another to swap them;
- right-click a slot: **Choose a tool…**, **Empty this slot**, **Reset quick tools** or **Move the quick tools to the right edge** (**View → Interface… → Quick tools edge** does the same; the rail stands at a window edge, never over the drawing);
- **Tools → Quick tools…** sets the slots from lists (**Add a slot** gives it one more, up to 40), and **Reset to the edition's** brings back your edition's own.
- a tool that places elements of a type (a wall, a door, a floor, a stair…) can hold one of the project's types: choose it in the slot's right-click menu, or beside the tool in **Tools → Quick tools…**. The slot then shows the type's name, and pressing it starts the tool with that type, so one slot can hold the brick walls and another the partitions. The type is kept by its name: the slot works in every project with a type of that name, and in one without it the tool takes its current type.

Floating at the bottom, each of the nine slots shows its tool's name; on the rail, the tool's name and keys are in its tooltip. An empty slot after the last waits for a tool. Lapin keeps your quick tools on this computer, for you.

The arrow at the rail's foot hides the quick tools; a thin handle stays at the window's edge and brings them back. They are hidden apart in the model's views (plans, 3D, sections) and in sheets and schedules, so you can keep them off the documents and on the drawings.

![The quick tools: a wall type in slot 3, the stair in slot 7, slot 2 empty](shots/quick-tools.webp)

![Tools → Quick tools…](shots/quick-tools-dialog.webp)

## General tools

The general tools are a second rail, at the window's far right edge, right of the Properties panel. It holds the whole **Modify** group, which the ribbon shows on the **Architecture** tab only. The most used are single buttons: **Move**, **Copy**, **Rotate**, **Mirror**, **Scale**, **Align**, **Trim/Extend elements** and **Delete**. The rest sit in groups that fold in place: **Transform** (Stretch, Array, Offset element), **Edit** (Align and distribute, Split element, Match properties), **Element** (Pin, Unpin, Structural, Not structural, Create similar, Center on host, Move to storey, Copy to storeys, Convert to native) and **Solid operations** when the edition has Studio. A group is a button with its own icon and a small arrow; click it and its tools list right below it, each a button of its own, and they stay there until you click the group again, so you can leave several open and see the tools. **Transform** and **Edit** start open, the others folded; what you leave open is remembered. Right-click a group's button for **Unfold all** and **Fold all**. If the open groups do not fit the height, the rest go under the **⋯** button (a group that does not fit whole is shown folded, with its tools in that button's list). Dragging a group's button moves the whole group; its tools are not dragged out one by one. The rail behaves like the quick tools' rail: real buttons with the tool's name and keys in the tooltip, as many as fit the height with a **⋯** button for the rest. The list is the same in every workspace. Set it in the second half of **Tools → Quick tools…** (**General tools**), by dragging a ribbon tool onto a slot, by dragging one slot onto another to swap them, or from a slot's right-click menu (**Hide this rail** is there too). Any tool, a group included, can stand in any slot, so you can take a tool out of a dropdown by putting it in a slot of its own. A list you set stays yours; **Reset the general tools** brings back the default, also to get the new default if you set the list before the whole Modify group moved here.

**View → Interface… → General tools** shows or hides the rail. **General tools position** (in the same dialog) keeps it at the right edge, as before, or moves it to the left, beside the quick tools' rail, so editing sits with the quick tools instead of across the window; it is kept per workspace, like the ribbon's position. The rail's right-click menu has the same choice (**Move the general tools beside the quick tools** / **to the right edge**). It is on in every preset. If you hide it, the Modify tools stay in **Commands…**, on the command line, on their keys and on the Architecture tab.

**Collapse, hide and fold are three different things.** The arrow at the foot of **either** rail **collapses** it to a full-height strip at the window's edge, which gives the view its width back; click anywhere on the strip (it has a chevron, lights up under the pointer and says what it does) to expand it again, and Lapin remembers it for the next session. The left rail is collapsed apart for the model's views and for sheets and schedules; the right rail has one state. **Hiding** a rail is the setting in **View → Interface…**, which turns it off altogether (a collapsed rail is still on, just narrow). **Folding** is what a group's button does inside the rail, and what the project browser's and Properties' own buttons do to their panels.

## Hiding ribbon buttons

Every ribbon tab ends with a **⚙** button. It opens **Ribbon tools**, the list of the tab's tools, grouped as the ribbon groups them, each with a checkbox: ticked is shown, unticked is hidden. A pulldown or split button (Wall ▾, Roof ▾) can be hidden whole or one variant at a time (open it with the arrow beside its name); hide all its variants and it goes whole. A group with no tool left disappears. The search box at the top finds a tool by name, and the **Tab** menu moves to another tab's list. A small dot on the ⚙ says that something is hidden on that tab.

- A tool is hidden **by its name, in every tab** that has it: hiding Move in the Modify group hides it wherever the ribbon shows it; the rails do not follow it.
- Hiding is **only visual**. A hidden tool stays in **Commands…** (Ctrl K), on the command line with its aliases, under its shortcut, in **My tools** and on the side rails. The two rails keep lists of their own, and a tool can be on a rail and hidden in the ribbon, or the reverse.
- The list is **one for the whole application**: the same in every workspace and project, kept between sessions (in the desktop app and in the browser). The Interface modes (Comfortable, Compact, Focus, Flow) never change it. A tool that an update adds shows up by default.
- **Reset this tab** shows the tab's tools again; **Reset all tabs** shows every tool. The ⚙ itself cannot be hidden.

## My tools

<!-- video my-tools -->

**My tools** is a ribbon tab of your own, the first in the tab row: you put in it only the tools you use, taken from any tab, in groups you name.

- **Put tools in.** Right-click any tool in the ribbon → **Add to My tools**, **Add to My tools in…** a group, or **Add to a new group in My tools**. Or drag a tool from another tab onto the **My tools** tab: held over it for a moment, the tab opens, and you drop the tool where a line shows it will land.
- **Order them in the ribbon itself.** Drag a tool before or after another, in its group or into another group; drag a group by its name to move it among the groups. A line shows where it will land, the others slide aside, and dropping anywhere else changes nothing. Double-click a group's name to rename it. Right-click a tool for **Make small** or **Make large**, **Move earlier**, **Move later** and **Remove from My tools**; right-click a group's name for **Rename group**, **Delete group**, **New group** and **Undo the last change**. By keys, <kbd>Alt</kbd> <kbd>←</kbd> or <kbd>→</kbd> moves the tool focused and <kbd>Delete</kbd> removes it.
- **Customize My tools…** (the gear at the end of the tab, View → Interface, or Commands…) shows every tool of the application on the left, searched and grouped by tab, and your tab on the right. Drag tools across, or press **+** (or <kbd>Enter</kbd>) to add one; drag within the right side to reorder; drag a tool back to the left to take it out. Each row also has buttons to move it up or down, to show it as a large or small tool, a list to move it to another group, and **×** to remove it. By keys, <kbd>Alt</kbd> <kbd>↑</kbd> <kbd>↓</kbd> move the tool focused (across the ends of its group too), <kbd>Alt</kbd> <kbd>←</kbd> <kbd>→</kbd> move it to the group before or after, <kbd>Delete</kbd> removes it and <kbd>Ctrl</kbd> <kbd>Z</kbd> undoes the last change. **Undo** and **Reset** are at the bottom, so a wrong drop loses nothing.
- **Export…** and **Import…** save the tab as a small file you can take to another computer or give to a colleague.

Lapin keeps My tools on this computer, for you (the desktop app and the browser apart). A tool your edition lacks is hidden, not lost: it comes back with its module.

**More than one tab of your own.** **New custom tab…** (in the My tools dialog, in the menu of a tool or of the tab's band, or in a tab's right-click menu) makes another tab, named as you like: *Interiors*, *Site*… The new tabs stand after the workspace's tabs, each with its own groups and tools; right-click one, or double-click its name, to rename it in place; its menu also moves it left or right and deletes it (after asking: **Undo** in My tools brings it back). **My tools**, the first, can be renamed but not deleted. A tool's right-click menu offers **Add to a custom tab…**. A tab made by an older version stays the first. The mouse wheel scrolls these tabs sideways when they are wider than the window, as the other tabs do.

![My tools](shots/my-tools-empty.webp)

![My tools](shots/my-tools-menu.webp)

![My tools: two groups, Walls and Openings](shots/my-tools-tab.webp)

![View → Interface → Customize My tools…](shots/my-tools-dialog.webp)

**Architecture → Opening** is every opening: its first choice is what to put, by host (a door, a window, a bay window or an opening of a shape in a wall; a floor opening; a roof window or a dormer), and the old tools (Door, Window, Bay window, Wall opening, Floor opening, Roof window, Dormer) start it set to their kind, with their letters. **Join walls** (<kbd>JW</kbd>) joins two walls; Draft's **Join**, **Trim** and **Extend** work on drafted lines, and the Linework group's **Join linework**, **Trim linework** and **Extend linework** on the lines a view draws of the model.

**Manage → All types** lists the types dialogs of every tab (Wall types, Floor types, Doors & windows, Structure types, Furniture types…) in one place; each tab keeps its own Types group.

### Enter and Esc

One rule in every view, for every tool and command:

- <kbd>Enter</kbd> **finishes**: it closes an outline (a floor, a room, a floor opening: three points or more), ends a polyline or a run, ends a chain (walls, beams: the pieces drawn stay), ends a tool that picks an element and then a point at the pick, and ends a drafting command. A right-click while you draw does the same; with nothing placed yet it opens the view's menu.
- <kbd>Esc</kbd> **cancels the step in progress**: the points of what is not made yet go, what a chain or a command already made stays. With nothing in progress, <kbd>Esc</kbd> leaves the tool; with no tool on, it lets the selection go.

## The Place catalogue

**Manage → Place from catalogue…** is one window for everything that can be put in a view, from every module of the edition: the project's **Types** (as the Library below), the **Symbols** (Lapin's, the project's with the blocks a DXF file brought, this computer's), the **Components** and apartment types, the **Parts** (Studio's parts, once families), the **Furniture** (the project's types, My furniture, Lapin's kinds) and the **MEP equipment**. One search at the top looks through all of them (every word you type must be in the name, the group or the description); the chips under it show one source. A card starts placing it, with its tool. **Symbols…** (Manage and Annotate), **Components** (Manage), **Parts…** (Studio) and **My furniture…** (Interior) open the catalogue on their source; its button at the top right (**Symbols…**, **Components…**, **Parts…**, **My furniture…**) opens the dialog that makes and edits them.

![The Place catalogue: one search over the symbols, the furniture and the MEP equipment](shots/place-catalogue.webp)

## The Library

The project browser's **Library** tab (called Catalog before) shows the project's types for each tool that places typed elements: walls, doors, windows, floors, curtain walls, stairs, ramps, ceilings and skirtings. Each type is drawn small (a wall's layers as its plan cut, a floor's as its section, a door's or window's elevation, a skirting's profile), with what it is in a few words.

- click a card to place elements of that type: the tool starts with it;
- drag a card onto a quick slot to keep the tool with that type there;
- **Parts**, the last chip, lists the project's parts as cards (see [Parts](studio-parts.md#the-librarys-parts)): **New part**, **Place**, **Open in Parts editor**, **Duplicate** and **Save to library**; the kept parts are under **From the libraries**, where a part can be placed straight from its card.
- **Edit types…**, at the end of the row of kinds, opens the dialog where those types are made and changed; right-click a card for **Edit type…** (the dialog opened on that type) and **Duplicate**.

![The Library: the wall types](shots/catalog.webp)

![The window types, drawn by their elevation](shots/catalog-windows.webp)

**From the libraries** at the top of the tab lists what can be added to the project from every source: Lapin's own, **This computer**, the **firm folders** and the installed **extensions**. There are entries for types, symbols, line types, drafting standards, rule packs, bar shapes, shared parameters, hatch patterns and families, with a search, a kind and a source filter, the symbols drawn small, and each entry's source and licence. **Add to project** brings it in through the library's own import, in one step to undo; a type brings what it is made of (materials, profiles).

![The Library's libraries: the firm folder's line types and symbol](shots/catalog-libraries.webp)

### Firm folders in the library dialogs

Each library's dialog (**Symbols…**, **Type packs…**, **Line types** in Drafting standards, **Drafting standards**, **Rules…**, **Bar shapes…**, **Shared parameters**, **Materials** for `.pat` files, **Price lists…**, **Studio → Parts…**, **Manage → Project settings… → Title blocks…** and **Interior → My furniture…**) has a **Firm folders** block that lists the files of its kind in your firm folders. A click reads the file through the one import preview, with the same choices as **Import…** (see below). **Save to firm folder…** writes the library's own export into a writable folder, replacing a file of the same name. The small disk button keeps a copy of a file on this computer.

![Symbols: the firm folder's file beside This project and This computer](shots/symbols-firm-folder.webp)

### Importing a library file: one preview, the same choices

Every library file comes in the same way, whichever dialog, firm folder or Library entry brings it: symbols, type packs, the wall and floor types' JSON, drafting standards, `.lin` line types, `.pat` hatches, rule packs, shared parameters, field names, title blocks, bar shapes, parts (and the older families), and My furniture's `.lapinlib`. When all of it is new to the project, or already there the same, it comes straight in. When something is there already but made otherwise, the **Import preview** lists the file, item by item: **New**, **The same**, **Same name** (another item of that name) or **Same item, changed** (the same style, line type, parameter, bar shape or furniture entry, edited since), with what differs. For each one that differs, choose:

- **Keep both**: the file's comes in beside the one there, with (2) after its name (*Bubble (2)*). The default for an item of the same name.
- **Replace**: the one there takes the file's in place; what uses it follows (the symbols placed, the walls of a type, the sheets of a title block). The default for the same item changed.
- **Skip**: the one there stays as it is.

**Apply to all…** sets one choice for every item that offers it (a bar shape is named by its code, so it is replaced or skipped, never kept twice; a type pack's material keeps the project's by default). **Import** brings the file in, in one step to undo, and a notice counts what was added, updated, kept and skipped, and what was kept beside under a new name.

![The import preview: a rule pack the project has under the same name, kept both by default](shots/library-import-preview.webp)

A file written by this version says at the top who wrote it: *Written by Lapin 0.1.1300 on 2026-11-16, from Bloc P+4* (the project it came from). A file saved before this version has no such line (*Written by an earlier Lapin*) and reads as it always did. A file from a newer Lapin is refused with a sentence: update Lapin to read it.

### Save to library at a type configurator

The dialogs that make types (wall, floor, door and window, stair, curtain wall, column and beam, steel and furniture types, room finishes) have **Save to library**: the chosen type is written as a `.lapintypes` with its layers, materials, profiles and parameters, to **This computer** or a writable firm folder. It then appears in the Library, ready to add to another project in one click.

![Save to library in the wall types](shots/save-type-library.webp)

## Folding the side panels

In every mode, the project browser and the properties panel fold to a thin rail on their side:

- the button at the top right of the panel folds it, and the arrow on its rail unfolds it;
- double-click the edge between the panel and the view;
- <kbd>Ctrl</kbd> <kbd>B</kbd> folds or unfolds the browser, <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>B</kbd> the properties, and <kbd>Tab</kbd> both.

Click an icon on a folded panel's rail to open the panel over the view without unfolding it. It goes away with <kbd>Esc</kbd> or a click elsewhere; its pin keeps it open. Drag the edge of a panel to make it wider; Lapin remembers the width.

![A folded browser opened over the view from its rail](shots/browser-overlay.webp)

## Panels on either side

**View → Panels** (one button with the choices in its list; **View → Interface…** has the same four) puts the project browser and the properties panel where you want them, as in Revit: **Browser left, Properties right** (the default), **Browser right, Properties left**, **Both panels on the left** or **Both panels on the right**. With both on one side they stand one under the other; drag the divider between them to share the height (double-click it to halve), and drag the side's edge to make it wider. Each panel still folds, on its own: a folded one is a thin bar in the stack, or a rail when both are folded. The assistant tab (desktop) stays with the properties. Lapin remembers the arrangement on this computer. The same four choices are in **View → Interface…**, under **Panel sides**, beside the other parts of the interface.

**Moving a panel with the mouse.** Drag a panel by its header (the empty part of the title bar or of the tab row): zones light up where it can land. Over the other panel, its upper half puts the dragged panel above it and its lower half below it; at the left or right end of the view, the panel docks on that side (above or below what already stands there); anywhere else over the view, it floats. Release to drop; <kbd>Esc</kbd> cancels. A **floating panel** is a window over the view: drag its header to move it, its lower-right corner to resize it, and press its dock button (or drag it onto a zone) to put it back on a side. It takes no room from the view, and Lapin keeps it inside the window when you resize that. Lapin remembers where every panel stands, and the four layouts above are presets that put things back in order. Without a mouse, **View → Panels → Float or dock the project browser** (and **…the properties**) does the floating, and the four layouts do the rest.

**Bars that fit their row.** A bar over a view stays on one row and keeps the drawing free: the plan's bar (underlay, scale, view range, rotate, DXF…) and the Parts editor's sketch bar put what no longer fits, the less used first, under a **⋯** (**More**) button, which opens a small panel with them; the room is measured, so a wider window or panel brings them back. The Parts editor's sketch bar stands at the foot of the view, over the tool's prompt, so it never covers the top of the drawing. The project browser's four tabs (**Project**, **IFC**, **Library**, **Groups**) become four icons, with the word in the tooltip, when the panel is too narrow for their words; drag the panel wider and the words return. **Organize** stays at the row's end.

![Browser and properties stacked on the left](shots/panel-layouts.webp)

![Dragging the properties by its header: the lower half of the browser lights up](shots/panel-drag.webp)

![The properties floating over the view](shots/panel-float.webp)

### The project map

**View → Panels → Project map** (or **View → Interface…**, under **Panel sides**, **Show the project map**; or the command **Project map: show or hide** in **Commands…**) opens a window over the view that shows the whole project as one tree: the **Levels**, each with its floor plan, then the **Sections**, **Elevations**, **3D views**, **Schedules**, **Sheets** (each with the views placed on it, folded under it) and the **Site**. It is the project browser seen another way, not a second list: it reads the same views, sheets and levels and sends the same commands, so a rename or a new view shows in both. The project browser stays as it is.

- **Double-click** a row (or select it and press Enter) to open it; the view that is open is marked. A click on a level makes it the active one.
- **F2** renames the selected row, as in the browser.
- **Drag** a plan, section, elevation or schedule from the map onto an open sheet to place it there, as from the browser.
- The **+** on a group's header makes what the browser's **+** makes: a level, a section line, the four elevations, a 3D view from the camera as it is now, a sheet, a schedule or a site drawing. The arrow beside a group folds it.
- The search field above the tree keeps the rows whose name has what you type, with the level or sheet they belong to; Esc clears it.

Drag the window by its title bar and resize it from its corner; Lapin remembers where it was, whether it was shown, and which groups were folded. With the optional **Info bar layout** on (**View → Interface…**, **Layout**), the map is shown by default, and its tick there hides it again; once you have shown or hidden it yourself, your choice stays.

![The project map over the view](shots/project-map.webp)

### The tool column (optional)

**View → Panels → Tool column** (or the command **Tool column: show or hide**, or **View → Interface… → Tool column**) puts a narrow column of tools at the window's left edge, beside the quick tools. It has no tools of its own: it is the ribbon's tools arranged by what they are for, so it lists the same commands as the ribbon, with the ones you hid with the ⚙ left out and the ones a module adds included.

- **Select** holds the Modify, Edit, Group and Select groups; **Design** the modelling and drafting tabs (Draft, Architecture, Structure, Site, MEP…); **Document** the Annotate tab and the View tab's Views and Cut; **Organise** the Manage tab, the planning tabs and the rest of View.
- A group is one button until you open it; opening it shows its tools in **sections**, one for each ribbon group (Build, Draw…), and a section opens with its name. Only the first section of a group, and the one with the tool that is on, are open until you open others. Lapin remembers what you opened.
- The tool that is on is marked. Hover a tool for its name and its key; where two tabs have a command of the same name (Move on Draft and on Architecture), the tip says which tab it comes from.
- Click a tool as in the ribbon. What it asks next is asked where it always was: in the command line and the options bar. **Right-click** a tool for the ribbon's menu, with **Add to the floating toolbar**; right-click the column's background to hide it.
- A tool with its own drawn icon (wall, door, window, floor, column, beam, roof, stair, room, dimension, text, line, polyline, rectangle, circle, hatch, section, elevation, 3D, move, copy, rotate, mirror, trim, offset) shows it; any other keeps the icon its ribbon button has.

A new installation never shows the column, in Comfortable or any other style: it appears only when you turn it on, or with the layout below. With the optional **Info bar layout** on (**View → Interface…**, **Layout**), the column is shown by default and its tick there hides it; once you have shown or hidden it yourself, your choice stays. The ribbon is not hidden: it works as before, and the ribbon's own place (**Ribbon position**, or the Focus mode) is still yours to set.

![The tool column with the Design group open](shots/tool-column.webp)

### The Classic menus (optional)

With the optional **Info bar layout** on, **View → Interface… → Layout** offers **Classic menus**, off until you tick it: a menu bar over the ribbon with **File, Edit, View, Design, Document, Options, Window** and **Help**. The menus hold no commands of their own: they are the same ones as the ribbon, the File menu and the Commands list, in another order, so each command is in one menu only, shows the keys it has in the active shortcut preset, and is greyed out when it cannot be used now (Undo with nothing to undo, a tool that needs a selection).

- **File** is the File menu. **Edit** has Undo and Redo, the select commands, Delete and the Modify and Group tools. **View** has the View tab's groups and the zoom. **Design** has one submenu for each modelling tab your edition has (Architecture, Structure, Interior, Studio, MEP, Site…), the ribbon's groups as headings; an edition without those modules has no Design menu. **Document** has Draft, Annotate (dimensions, text, sheets), Construction, the project's files, issue and phases, and **Schedules**, the schedule tools of every module in one place. **Options** has Preferences, Interface…, Keyboard shortcuts…, the project's settings and standards. **Window** has the panels, the workspaces, the layout's choices, the views that are open and the next and previous view. **Help** is the ? menu of the top bar.
- With the mouse: click a menu's name to open it; while one is open, pointing at another name opens that one. A submenu opens when you point at its item and stays while you move into it, even across the items below on the way. The menu stays open when the pointer leaves it, as in any menu bar: it closes when you choose a command, press <kbd>Esc</kbd>, or click outside it.
- With the keyboard: <kbd>Alt</kbd> and the underlined letter of a menu's name opens it (a letter that an Alt shortcut already has is passed over); <kbd>↑</kbd> <kbd>↓</kbd> move, <kbd>→</kbd> opens a submenu or goes to the next menu, <kbd>←</kbd> closes it or goes back, <kbd>Enter</kbd> runs the command, <kbd>Esc</kbd> closes.
- A menu bar under a ribbon is a menu inside a menu, so the ribbon stays unless you choose otherwise: tick **Menus instead of the ribbon** (in the same row, or in **Window**) and the ribbon's tabs and tools are hidden, the menus take their place in the same row, and the brand, Open, Save, Undo, Redo, Commands… and the theme stay. Untick it, or choose **Window → Menus instead of the ribbon** again, and the ribbon is back; turning the layout or the Classic menus off also brings it back, so there is never a window with neither.

![The Design menu with its submenus](shots/classic-menus-design.webp)

![Menus instead of the ribbon](shots/classic-menus-instead.webp)

### The menus in the macOS menu bar

On a Mac, the desktop app puts the menus in the menu bar at the top of the screen, as every Mac application does, and not in the window, so the window gives the work area the row they took (forum topic 573). The menu bar holds the **Lapin** menu (About Lapin, Preferences…, Services, Hide, Quit) and then the same menus as the Classic menus above: **File, Edit, View, Design, Document, Options, Window** and **Help**, made from the same commands, with their keys, greyed out when a command cannot be used now, ticked when it is a choice that is on, and in the language of the interface. The Edit menu ends with the system's **Cut**, **Copy** and **Paste** for the text fields; **Window** ends with **Minimize** and **Zoom**. The keys <kbd>⌘</kbd> <kbd>A</kbd>, <kbd>C</kbd>, <kbd>X</kbd>, <kbd>V</kbd> and <kbd>Z</kbd> stay with the text field you are typing in, and a key that is a letter or an <kbd>⌥</kbd> chord is not shown in the menu bar but works as before. **Quit** asks about unsaved work, as closing the window does. To have the menus in the window again, as on Windows and Linux, untick **Preferences → Interface → Use the macOS menu bar for the menus**; it takes effect at once. Windows, Linux and the browser version always have their menus in the window. If the menu bar cannot be set up, Lapin keeps the menus in the window, unticks that box so it does not try again at every start, and tells you once; you can tick it to try again.

## The ribbon at a side, and the floating toolbar

**The ribbon at the left or right.** **View → Interface… → Ribbon position** puts the ribbon **At the top** (the default), **On the left** or **On the right**, for the workspace you are in (each workspace remembers its own). At a side the tabs become a strip of icons beside the view: hover one for its name, click it and its groups open as a flyout beside the strip; the flyout folds after a tool, on <kbd>Esc</kbd> or a click elsewhere. The top bar keeps the brand, the workspace, Commands… and the rest. It works in every mode, Flow and Comfortable included.

**The floating toolbar.** Right-click any ribbon tool → **Add to the floating toolbar** (or drag a tool onto the bar). A small bar appears over the view with the tools you chose: drag it by its grip to move it, press the chevron to collapse it, right-click a tool to take it out, or **×** to close it: the bar goes, its tools stay, and **View → Interface… → Show the floating toolbar** brings it back (so does adding a tool to it). Right-click the bar → **Remove the floating toolbar** empties it. Lapin keeps it per workspace, on this computer. It is off until you add a tool.

**Dividers, groups and tabs on the floating toolbar.** Right-click the bar, or a tool on it, to shape it (forum topic 454). **Add a divider** puts a line between tools, as many as you want; **Add a named divider…** puts a line with a heading, which names the group of tools after it (a tool's own menu offers both **after** that tool). Right-click a divider to **Rename** it or **Remove** it. **New tab…** adds a tab of its own to the bar, with its own tools and dividers: the tabs stand at the bar's side, a click brings one forward, a right-click on one **Rename**s or **Remove**s it, and tools you drag or add go on the tab in front. The first tab is called **Tools** until you rename it. A tool can be on several tabs; **Remove from the floating toolbar** in the ribbon's menu takes it off all of them. Everything is kept per workspace with the bar. Several bars, colours, exporting a bar and cloning **My tools** into a tab are not built yet.

**Suggest tools.** In **View → Interface… → Selection toolbar**, tick **Suggest tools** and the selection toolbar adds, after its divider, the tools you usually press next: after the kind of element selected (Move, Copy… with a wall selected) and after the last tool (Door after Wall), most used first; a command already in its fixed part is never suggested again. Tick **Near the cursor when something is selected** and a small bar of them also opens by the cursor when you select, and folds by itself. What it learns is counted on this computer only (nothing is sent) and **Forget what it learned** clears it. Both are off by default. Suggest tools and the selection toolbar used to be two settings (the suggestions stood on the floating toolbar); a setting saved with either on keeps the toolbar on. **Classic bars** in the same row brings the old arrangement back for now: the seven-button toolbar, and the suggestions on the floating toolbar.

**Icon colours.** In **View → Interface… → Icon colours**, **By discipline** tints the stroke of the icons of a discipline's tools: in the ribbon (every mode), My tools, the side rails, the floating bar and the command palette. It is off by default, so nothing changes until you choose it. Only the stroke is tinted, never a background, the shapes stay what tells one icon from another, and the general tools (drafting, annotation, view, modify, Studio, planning, cost) keep their usual colour, so a colour always means a discipline. A tool's discipline comes from the module that owns it, and a general tool that sits in a discipline's group (Mitre, Butt and Swap in Architecture's Joins) takes the group's, so a group is one colour; the Modify and Group groups, and the Manage, View, Annotate and Draft tabs, stay as they are. In MEP, from the service its name speaks of (ducts and fans mechanical, outlets and lights electrical, pipes and fixtures plumbing, detectors, sprinklers and hydrants fire, data outlets and network points telecom). Modules added from elsewhere have none. A second choice picks the palette: the default, or one chosen to stay apart for people who see colour differently. Every tint is at least 3:1 against the panel in each theme (7:1 in the high contrast theme).

**Compact Properties.** In **View → Interface… → Compact Properties**, the Properties panel takes the same rows and groups as the configuration dialogs: rows 18 pixels high, groups that fold and, folded, say in one line what is inside (the first dimensions, the level and elevation), and a dot with a reset button on a value that differs from its type's, which brings the type's value back. The element's own groups and the type's (**Type parameters**) stay apart, as before, and the filter finds rows in both. It is off by default, so the panel stays as it is until you choose it.

**The tab stays.** Properties keeps the tab you last used while you click from one element to the next: choose **Data / Info** on a wall and the next wall, a door or a slab opens on **Data / Info** too, so a run of elements can be checked or edited on the same kind of data without clicking the tab each time. A view has a tab of its own to remember (it opens on **2D / View** until you choose another). Lapin forgets the choice when it closes, and starts on **Model (3D)** again.

| Discipline | Light themes | Graphite | Colour-blind safe (light) |
|---|---|---|---|
| Architecture | blue `#2a63b0` | `#6fa3e8` | blue `#0060a8` |
| Structure | slate `#4f5864` | `#aab3bf` | grey `#505050` |
| Mechanical | green `#2c7d3f` | `#6cc47f` | green `#007a5a` |
| Electrical | olive-gold `#8a6d00` | `#e8c040` | olive `#7a6a00` |
| Plumbing | teal `#0a7690` | `#4cc3dc` | purple `#a8467f` |
| Civil and site | violet `#7a3fb0` | `#b690f0` | violet `#7a45c8` |

![The ribbon as a strip at the left, a tab open as a flyout](shots/ribbon-rail.webp)

![The floating toolbar over the view](shots/floating-toolbar.webp)

![The floating toolbar with a row of suggested tools](shots/floating-suggested.webp)

## Light, dark, Classic and High contrast

The moon at the right end of the ribbon turns the interface dark (graphite); the sun turns it back to the light theme you used last (paper, Classic or High contrast). In the dark theme plans, sections and elevations lie on the dark background, their black pens in light ink; sheets stay paper. The configurators' small drawings (a door's or window's plan, section and elevation, a roof's, a balcony's, an elevator's, a hall's, a stair's…) and the previews of tags, title blocks and materials are drawn on a light paper card in both themes, so their lines, texts and dimensions read as on a printed drawing.

The theme is kept: Lapin starts again in the one you left it in. **File → Preferences…** lists **Light theme**, **Dark theme**, **Classic theme**, **High contrast theme** and **As the system**, which follows the computer's own light or dark setting. Below it, **Viewport** sets the look of the drawing areas on their own (3D, plans, sections, elevations, sheets and the buttons, grips and markers that sit on them): **Same as the panels** (the default), **Paper (light)** or **Graphite (dark)**. So you can keep dark panels around a white viewport, or the other way round; it changes at once. Printing, sheets, PDF and exports stay on paper whatever you choose.

**Classic** is a neutral grey desktop look, and it suits users coming from other desktop BIM tools: grey ribbon, tabs and dialogs, white panels, a white plan and section canvas with black lines, a blue accent and selection, the system's own font a little smaller, square corners and plain labels.

![A plan with a wall selected in the Classic theme](shots/theme-classic.webp)

**High contrast** is white and black with a deep blue accent. All text and borders reach a contrast of 7:1 or more, keyboard focus is a 3 px outline, a selected element is drawn heavier in plans and in 3D, and the grid stays quiet but visible. Underlays and halftones stay readable.

![The same plan in the High contrast theme](shots/theme-contrast.webp)

![Preferences → Appearance: the theme list](shots/theme-list.webp)

## Preferences

**File → Preferences…** (<kbd>Ctrl</kbd>+<kbd>,</kbd>, also in **View → Interface**) holds your own settings, kept on this computer for every project and applied at once, in eight pages. A search box at the top finds every place a word appears (type *line* and see the grid's heavier line, the snap markers' line, the cursor, the outline being edited…); a click on a result opens its page and lights the setting. Two groups of fields are saved in the project, not on the computer, and say so with **Saved in the project**: the **Diagram colours** and **The project's points**. The settings of the open project are in [Project settings](#project-settings).


- **Language and new projects**: the language, the project template and material standard File → New starts from, the profile standards a new project offers, autosave and how many undo steps are kept.
- **Appearance**: the theme (light, dark, Classic, High contrast, or as the system), the viewport, **Display quality…**, the **Diagram colours**, the selection colours, the outline being edited and the colour swatches (below).
- **Interface**: **Interface style…**, **Interface…** (the workspaces, presets, rails and panel sides), whether Properties opens by itself, and the Flow extras.
- **Keyboard and commands**: **Letter shortcuts (Revit-style)**, **Keyboard shortcuts…** and, besides, **A click outside an input box accepts it** (off by default): with a value typed in the box beside the cursor (a length, an angle, a width) or on the command line, a left click elsewhere takes the value as <kbd>Enter</kbd> does, and that click is used up, so it places no point of its own; <kbd>Esc</kbd> or a right click throws the typed value away instead. In a plan or a drawing the click on the view already takes a typed length, with the click giving the direction, whichever way this is set. Fields in the Properties panel take their value when you click away, always.
- **Drawing**: the plan's grid, adaptive or fixed, snapping to it, which object snaps the cursor takes, and the polar tracking angle (see [Snaps and helpers](drafting.md#snaps-and-helpers)). Under **Mouse and navigation → Cursor** you choose what the cursor looks like: while a tool is on, the system's crosshair or **A thin precise cross** (one mark, exactly at the pointer), and over elements in 3D and over a temporary dimension, the pointing hand or **The arrow only** (as before: the hand and the crosshair). With **The arrow only** an element's nodes (its grips in a plan and in 3D: the edge, flip, slope and axis grips and a sketch's) show the arrow too, not the hand; the grips that move, turn or resize keep the cursor that says so. **Crosshair across the whole view** stays a separate switch. Under **Snap markers** you set how the snap markers and their callouts look over the views: the callout's **Text size** (empty: as before), **Text colour**, **Bold**, an **Outline** round its letters with its colour and opacity (it keeps the callout readable over a busy drawing), and the marker's **size**, **line** thickness and **colour**; a sample shows the result and **As before** goes back to the green markers. Under **Temporary dimensions**, **Show temporary dimensions** (on, as before) turns every temporary dimension off when you do not want them over your drawing: none is drawn, so none can be clicked or typed into; the command **Temporary dimensions on or off** in the command palette (Ctrl+K) switches them without opening the dialog. Below it, the same choices as **Annotate → Temporary dimensions…**: where the temporary dimensions of walls, columns and beams measure from and to (**Centrelines**, **Faces**, **Centre of core**, **Faces of core** or **Reference line**), and those of doors and windows (**Centrelines** or **Openings**); see [Dimension reference](walls.md#dimension-reference-core-face-to-core-face).
- Also under **Drawing**, **Coordinates**: what the status line reads at the cursor, whether the project's points are shown (saved in the project), the UCS (see [Real coordinates](site.md#real-coordinates)), and **Elevations at points**: what a terrain point, a terrain outline's corner or a hardscape corner writes when you pick or click it, **Relative to ±0.00**, its **Altitude (absolute)** (the tie in Manage → Location) or **Both** (see [Site](site.md#the-terrain-boundary-slopes-and-grading)).
- **Mouse and navigation**: the navigation style, the orbit speed, the 3D switches (the wheel zooms to the cursor, orbit round the selection, drag to move, drill into assemblies, SketchUp's keys), the double click, the cursor and the nudge. The switches of View → Graphics for the grid, thin lines, drafts and DXF in 3D are under **Drawing**. On **Appearance**, under **Selection and preselection**: **Preselection highlight** lights up what the cursor is over before you click, in plans, sections, sheets and 3D (drafted shapes, dimensions, tags, symbols, inset views and sheet views too; it is off while a tool is waiting for a point), and the **Preselection colour** and **Selection colour** are yours to choose; **Default colours** brings back the theme's. Under **Outline being edited**, the **Colour** and **Thickness** of the outline you are editing: the one whose corner or side the cursor is on, that you drag, or whose edge palette is open is drawn over in them (magenta, 2.5 px by default), so you see whether you edit a terrain's boundary or its parcel, a floor or the room under it; **Default** brings them back.
- **Appearance → Colour swatches**: the swatches the colour fields offer, below.
- **Language and new projects → Standards a new project offers**: the profile standards a new project offers and those the pickers show (see [Profile libraries](profiles.md#standards)).
- **Libraries and sharing** (desktop app): the **firm folders**, any number of local, network or synced folders that hold library files (symbols, types, line types, standards, rule packs, bar shapes, parameters, hatches, price lists, profiles, parts). Tick **writable** to let Lapin save into a folder. The library dialogs and the Library read them (below).

- **Advanced**: **Developer extras** (the Script panel), the Python it runs (see [Python](python.md)) and the external editor. The sharing relay and the local-network port (see [Sharing](sharing.md)) are under **Libraries and sharing**.

### Colour swatches

Every colour field in Lapin (materials, layers, room colours, hatches, view shadows, schedules…) is the system's colour input with a small arrow beside it. The arrow opens the swatches: type a hex colour, or pick one of

- **Recent**: the colours you chose lately, kept for you automatically.
- **Project palette**: swatches kept in the project, so everyone who opens it sees them. Each change is one undo step.
- **Your palettes**: any number, kept on this computer for every project.

The **+** beside a palette adds the colour in the field to it. **Edit palettes…** (also **File → Preferences → Appearance**) creates, renames, moves and deletes your palettes, adds or removes a colour in a palette and reorders its colours (select a swatch, then the arrows), and **Add the colours of the materials in use** puts every colour of the materials the project uses into a palette. Palettes of your own are not part of the standards file (`.lapinstandards`); to share a set of colours with a team, put them in the project palette.

A palette can also be filled from a file: a colour book (`.acb`, AutoCAD's or Adobe's), an Adobe swatch file (`.ase`), or a `.csv` or `.txt` file of `#rrggbb` or `R,G,B` values. Click **Import colours from a file…** under the palette in **Edit palettes…** (the project's or one of yours), or drop the file on the palette; the colours are added to the end of it. The colour books AutoCAD ships encrypted (some licensed ones) cannot be read: Lapin says it found no colours.

![The colour swatches: recent colours, the project palette and a palette of your own](shots/colour-swatches.webp)

![File → Preferences → Appearance: the selection and preselection colours](shots/preferences-highlight.webp)

![File → Preferences → Libraries and sharing: a firm folder](shots/preferences-libraries.webp)

![File → Preferences: grid and snaps](shots/preferences.webp)

## The Edit, Project and Tools menus

**File**, **Edit**, **Project** and **Tools** stand in the same row as the tabs, before them; their lists open downward over the ribbon. The last three are menus of their own. They hold what is not a drawing tool and open what the ribbon, **Commands…** and the keyboard already run, so nothing in them is new behaviour and they work the same when you hide a ribbon button with its ⚙.

![The Edit menu](shots/menu-edit.webp)

- **Edit**: Undo and Redo (with the name of the step), Undo history… and Redo history…, Adjust last operation (<kbd>Shift</kbd>+<kbd>F9</kbd>), Copy the selection (<kbd>Ctrl</kbd>+<kbd>C</kbd>), Paste (<kbd>Ctrl</kbd>+<kbd>V</kbd>) and Paste in place (<kbd>Ctrl</kbd>+<kbd>⇧</kbd>+<kbd>V</kbd>), Select all, Select similar in this view, Select the previous selection, Quick select, Find by GlobalId, Find in project browser, Delete, the command line's Prompt history (<kbd>F2</kbd>) and Preferences… (<kbd>Ctrl</kbd>+<kbd>,</kbd>).
- **Project**: Project information, Project settings…, Levels, Location, Drafting standards, Materials, Profiles, Links, Versions, Phases (where your edition has them), Check and Save as template…
- **Tools**: Commands… (<kbd>Ctrl</kbd>+<kbd>K</kbd>), the Script and Graphs panels (where your edition has them), Customize My tools, Quick tools, Extensions…, Interface… and Keyboard shortcuts….

Each entry shows the keys it has now, including the ones you changed. Open a menu with the mouse, or focus its name and press <kbd>↓</kbd>; <kbd>↑</kbd>, <kbd>↓</kbd>, <kbd>Home</kbd> and <kbd>End</kbd> move between entries, <kbd>Enter</kbd> runs one and <kbd>Esc</kbd> closes the menu. An entry your edition does not have is left out. In a shared session a guest sees only what selects, copies, finds and (for an editor) pastes, undoes or deletes; the Project and Tools menus are the host's. **Keyboard shortcuts…** is also in the **?** menu.

## Project settings

**Manage → Settings → Project settings…** (also in the command palette, <kbd>Ctrl</kbd>+<kbd>K</kbd>) is one window that lists the project's settings in groups and opens the one you pick: **Project** (information, location, units, new levels, phases, sun defaults, display precision), **Drafting standards** (text, dimensions, grid axes, tags, layers, dimension rules, object styles and pens, hatch patterns, view styles and filters, cut order), **Materials and profiles** (materials, graphics sets, standards, profiles and their libraries, types, symbols, title blocks, document templates), **Naming and rules** (field names, mark rules, classifications, rules, project folder), **Export and mapping** (DXF export profiles, layers by IFC class, imported types) and **Disciplines** (thermal settings, rebar, work calendar, stages, price lists). The search box at the top finds an entry by its name or by what it holds (*pens*, *prefix*, *calendar*). The window keeps nothing itself: each entry opens the same dialog its button always opened, which says under it where it keeps its values. What is yours, kept on this computer, is in **Preferences…**, a button at the foot of the window. Under Project are also the project's **links**, **components**, **versions**, **documents** and **reference documents**. Under Drafting standards, **Lines and markers** gathers every place that sets how a line is drawn or what a marker looks like: object styles and pens, layers, line types, line ends, frame lines, the section and elevation marker symbols, the door and window markers (in Tags) and the axis bubbles (in Grid axes); search *weight* or *marker* to see them. The snap markers of the cursor are yours, not the project's: they stay in Preferences → Drawing. The buttons that only opened one of these settings (field names, mark rules, thermal settings, imported types, type packs, DXF export profiles, layers by IFC class, cut order, document templates, title blocks, symbols, rules, classifications, project folder) are no longer on the **Manage** ribbon: they are listed here, and **Commands…**, My tools, quick slots and shortcuts still reach them. Each of their dialogs says under it that Project settings lists it too. **Display precision** is the project's, a dialog of its own; the rest of View → **Display quality** (rendering, resolution and effects while moving) stays on the computer, and links to it. **Sun defaults** are the day and hour a 3D view shows until it chooses its own: each 3D view keeps its own sun, and its render preset, with it in the project (View → **Sun and shadows**, View → **Render settings**).

Every settings dialog says at the foot of the screen where it keeps what it sets: *Kept on this computer, for every project*, *Kept in this project*, or, for the ones with an exchange file (Drafting standards, DXF export profiles, Field names, imported types, type packs), *Kept in this project; exchange files carry copies to other projects*. **Temporary dimensions…** (Annotate) is yours, not the project's. **Drawing language** is now **Project language (drawings)**, to tell it from the language of the application.

## View tabs and windows

Three quick buttons stand before the tabs: **3D** opens the 3D view, **Section** (<kbd>SE</kbd>) starts the section tool and **Measure** (<kbd>ME</kbd>) the measure tool, so the three most used views and tools are one click away from any view.

Each view opened has a tab above the view. Drag a tab to put the view somewhere else. Dragged out of the window, or onto its edge, it opens in a **window of its own** where you drop it, for a second screen (desktop app). Dropped on the right or bottom quarter of a view, it splits the view and opens beside it or under it. Dropped on the other pane, it opens there. While you drag, the place it would go is lit and named. A click on a tab still just opens it.

<kbd>Ctrl</kbd> <kbd>Tab</kbd> brings the next tab in front and <kbd>Ctrl</kbd> <kbd>Shift</kbd> <kbd>Tab</kbd> the one before (also <kbd>Ctrl</kbd> <kbd>Page Down</kbd> and <kbd>Page Up</kbd>), going round from the last to the first; on a Mac it is the <kbd>Control</kbd> key, since <kbd>⌘</kbd> <kbd>Tab</kbd> belongs to the system. They do nothing while you type in a field. They are commands (**Next view tab**, **Previous view tab**) you can reassign in the shortcuts.

**Tab over overlapping elements.** In a plan, section, elevation or the 3D view, when more than one element lies under the pointer (a wall over a slab over a room; in 3D, the wall in front and whatever stands behind it along the pointer's line), <kbd>Tab</kbd> lights the next one and <kbd>Shift</kbd> <kbd>Tab</kbd> the one before, going round; the status line says which ("2 of 3: Slab Floor 1"), and a click selects the lit one. Move the pointer and it goes back to picking what is under it. In the 3D view the lit element takes the preselection colour (even with preselection off), nearest first and then deeper along the pointer's line, whatever a section box or a cut hides left out. With nothing or one element under the pointer, <kbd>Tab</kbd> works while a tool or a command is picking elements too (Move, Copy, Split element, a tool that picks a wall or a slab); while it waits for a point or a typed value, <kbd>Tab</kbd> keeps its other meanings: it folds the panels, and over a grip shared by several elements it goes through them. While you are dragging it is the autohold key (below). **Light the previous element under the pointer** is the command to reassign if you want another key.

**Keeping an end's angle.** While you drag an end grip, hold <kbd>Ctrl</kbd> (<kbd>⌘</kbd> on a Mac) to keep it on the element's own line, and type the change in length (or `=` and the total); see [Walls](walls.md#keep-its-angle-while-you-stretch).

![Tab lighting the second of two elements under the pointer in a plan](shots/tab-cycle.webp)

![Tab in the 3D view: the element behind the front wall lit](shots/tab-cycle-3d.webp)

**Hold Tab for the list.** A tap of <kbd>Tab</kbd> lights the next element, as above. **Hold** it a quarter of a second instead and a small list opens beside the pointer with every element under it: the current one is filled in blue and marked with an arrow, the others are outlined. Turn the mouse wheel to move through the list (wheel down: the next), move the pointer and the list follows it, and let go of <kbd>Tab</kbd> to take the current element as a click would: it is selected, or handed to the tool that is picking. With only one element under the pointer when you press it there is no list and <kbd>Tab</kbd> works as before. Once the list is open it stays open while you hold the key, even if the pointer slips off the elements (it then shows what is under the pointer now, or *Nothing under the pointer*, and fills again as you move back); let go over nothing and nothing is taken. The list belongs to selecting and picking: during a drag <kbd>Tab</kbd> means autohold.

**Drag without holding the mouse button (autohold).** Once you have begun a drag (the body of a selection, or a grip), press <kbd>Tab</kbd>: the drag goes on as if the button were still down, and follows the pointer; the box at the pointer says **Autohold**. Let go of the button and move on.
- A left click drops the drag where the pointer is (with its snap), or at the values you typed.
- <kbd>Tab</kbd> again goes through the fields of the live input box (length, angle, the angle to the reference), as it does when you draw a segment; type the exact values with the pointer set down, and the preview follows the numbers.
- <kbd>Enter</kbd> accepts: at the typed values, or at the pointer when nothing was typed. A click outside the boxes accepts too. <kbd>Esc</kbd> cancels the drag.

So <kbd>Tab</kbd> in the live input box is the next field everywhere, except at the very start of a drag, where the first one switches autohold on. Drags made by command (Move, Copy, with their two clicks) never needed the button; this is for dragging the selection or a grip.


A 3D tab keeps its state while you work in another view: the camera (where it looks from, perspective or orthographic) and the **section box**, on or off and where you left it, are as they were when you come back from a plan or a sheet. Each 3D view (the plain 3D and every saved one) keeps its own, for as long as the project is open; a saved view's own camera and box open it when nothing was kept yet.

A right click on a tab offers the same: **Open in a new window**, **Split: open beside**, **Split: open below** (or **Open in the other pane** when the view is split), **Close** and **Close the others**. The window button at the right of the tabs, and **View → New window**, open the view in front in a window of its own. The windows share the model, the selection, the storey and the tool; each keeps its own zoom. With two 3D views side by side, each keeps its own camera: its view cube, ORTHO/PERSP and the key plan show and turn only that view, and the keys, Zoom and Fit act on the view you last clicked.

## Adjust the last operation

After **Offset**, **Move**, **Copy**, **Rotate**, **Scale**, **Array**, **Fillet**, **Chamfer**, **Push/Pull**, **Extrude** or a **Light string**, a small panel opens at the bottom left of the view with the values the command used: the offset's distance, the array's count and step, the rotation's angle, the copy's displacement (X, Y, Z), the fillet's radius, the string's count, spacing and sag. Type another value and press **Enter** (or leave the field, or drag on its unit with drag-to-scrub on) and the command is done again from where it started, in its place: the result changes in the view, it is still **one** undo step, and what the command made keeps its identity, so a tag, a dimension or a schedule that names a copy still finds it. Lengths are in the project's units; you can type another unit (240cm, 2.4m).

![The Adjust last operation panel after an array](shots/adjust-last.webp)

The panel folds to its title (the arrow), and **Shift+F9** (**Adjust last operation**, in the shortcuts) opens it again with the cursor in its first field (F9 stays the grid snap). It goes when you do anything else to the model, undo or redo, or select another element; a click in empty space keeps it. In a shared session each person adjusts only their own last step, and only while nobody has changed the model since. A value the command refuses (a fillet too large for its lines) is said, and the step stays as it was.

## What a click selects

**Ctrl+A** (**Select all**) selects everything the view in front shows that a click could take: in a plan, a section, an elevation or a drawing view, all that a selection window over the whole view would take; in 3D, the elements shown (not those hidden by the view or put away with Hide / Isolate). In a text field it selects the field's text, as usual.

With a tool on that places elements of one class, **Ctrl+A** selects only those the view shows: start the **Wall** tool and press **Ctrl+A**, and every wall in the view is selected; the tool ends, so you can work on them at once. The same goes for doors, windows, floors, columns and the other tools that place a type.

A click, a selection box or a lasso takes only what the view shows, in plans, sections, elevations, sheets' views and 3D. An element the view's Visibility / Graphics hides (its category, a subcategory, a filter), one put away with Hide / Isolate or by the view's phase, one outside the view range or crop, on a level, link or group not shown, or cut away by a section box, is passed over: the click takes what is drawn under it, and the element under the cursor that lights up is one you can see. With **Drill into assemblies** on, a click inside a whole still steps into its parts. With the modelling lines shown instead of the drawing (the pen button at the top of the plan), everything on the screen can be picked. The project browser, a schedule, a link in the properties panel and the dependencies still select an element by its name, hidden or not; the properties panel then says *Not shown in this view*.

### The Select menu: what can be picked

The **Select** button in the status bar, at the bottom of the window, opens the selection filter: what a click, a selection window or crossing, a lasso, <kbd>Tab</kbd>'s cycle and **Select all** may take, in plans, sections, elevations, drafting views, sheets and 3D. What it leaves out is passed over: a click takes what lies under it.

- **BIM elements**, **CAD drafting** and **Annotations**, each on at first. BIM elements are the model: walls, floors, doors, rooms, furniture, structure, MEP, room separators. CAD drafting is what is drawn on a view: lines, polylines, arcs, circles, splines, hatches, regions, symbols and pictures. Annotations are texts, dimensions, tags, tables, legends, plan regions, the marks of sections, elevations and callouts, and the datums: **grids, levels and reference planes count as annotations**, as Visibility / Graphics lists them. Turn BIM elements off to pick only the dimensions on a busy plan, or annotations off to draw a window over the walls without taking their tags.
- **Linked elements**, off at first. On, the elements of a linked model (an IFC or Lapin link, a link held apart) can be picked to read their properties and tag them; they stay read-only, and the modify tools still refuse them. The Tag tool takes them either way. A linked DXF is not one of them: it is an underlay you place, so a click picks it as CAD drafting (to move or pin it) with the defaults, and a point cloud is picked as a BIM element.
- **Pinned elements**, on at first. Off, a pinned element cannot be selected at all, so a window over a plan leaves the pinned grid and walls where they are.
- **Prefer building elements over background references**, on at first. A click in a plan takes a wall, a slab or a door lying over the terrain, an orthophoto, a DXF underlay or a point cloud before them, so a reference under the building never takes the click; <kbd>Tab</kbd> still steps to it. Off, the click takes what the plan draws first, as before. A command that asks for one kind (Join walls, Fillet, Trim) looks only for that kind, in the click and in <kbd>Tab</kbd>: a terrain under the walls is never in its way.
- **Selection level** (as Tekla's): how deep a click goes into what is made of parts. A group or an array is the top; below it come the wholes an element is part of (a steel hall, its frame, an assembly read from an IFC file, a Studio assembly), then the element, then, in 3D, a part of the element.
  - **Top: whole group**, the default: a click on a member selects its whole group or array, as before.
  - **Step in by clicks**: the first click selects the whole at the top and each further click inside it goes one level deeper (the same as **View → Drill into assemblies**, see [Groups](groups.md#drilling-into-assemblies)).
  - **Level 1**, **Level 2**, **Level 3**: the whole that many levels below the top, at once (a frame of a hall that is in a group: level 2); an element whose chain is shorter is picked itself.
  - **Element**: the element itself, without opening its group. A member picked this way is an ordinary element: its properties show and change, and it can be tagged, hidden, isolated, moved or deleted, as it can with **Edit group** (a component's instance still follows the rules of its component). Double-click to edit the group as before.
  - **Part**: in 3D, a part of an element: a steel connection's plate, bolt, anchor or anchor plate, a roof's timber member, a panel. The part is read-only: the properties panel shows its name, material, the properties IFC writes on it (a bolt's size and grade in `Lapin_SteelPart`), its quantities and volume, with **Select the element** and **Isolate the element**; changes are made on the element. In plans and sections a click takes the element.

  <kbd>Alt</kbd>+<kbd>↓</kbd> and <kbd>Alt</kbd>+<kbd>↑</kbd> step the selection one level down or up over what you clicked, whatever the choice: click a member of a group, then <kbd>Alt</kbd>+<kbd>↓</kbd> selects the whole it is in, again the element, and in 3D the part you clicked on (a bolt of a connection). A breadcrumb over the view names the levels; click one to select it. The keys can be changed in the keyboard shortcuts (**Selection level: one down**, **one up**).
- **By face…** opens the 3D view's faces and edges filter bar (Studio), and **Quick select…** the Quick select dialog.

When any choice differs from the default, the button is highlighted and says **Filtered** with how many choices differ; its tooltip names them, so a click that seems to take nothing tells why. **Reset** goes back to the defaults. The choices are kept on this computer. Tools are not filtered (a tool takes what it asks for), and **Quick select** and **Select similar** are explicit, by a rule or by what is selected, so they ignore the filter.

![The Select menu in the status bar: annotations off, the button highlighted](shots/select-filter-menu.webp)

![A bolt of a steel connection picked at the Part level, its size and grade in the properties](shots/select-part-bolt.webp)

## The Modify tab

Select something and a **Modify** tab appears after the other tabs, coloured apart as the tabs of an edit mode are. It holds every command that applies to what you selected, in groups: **Move and copy** (Move, Copy, Rotate, Mirror, Offset, Stretch, Scale, Array, Create similar, Copy to storeys…), **Shape and edit** (what the class itself offers: Flip and Reverse direction for walls, Edit sketch, Finish edges, Explode…), **Properties and type** (Edit type…, Select similar, Previous selections…), **Arrange and group** (Create group, Pin or Unpin, Save as part…, Export selected objects…), **View and visibility** (Hide, Isolate, Zoom selection, Make drawing…) and **Delete**. The tab goes when nothing is selected.

- It only **appears**: the tab you are on stays in front, and a click on **Modify** opens it. To have it open by itself on every selection, tick **Go to Modify when I select** in **View → Interface… → Modify tab**; untick **Show the Modify tab when something is selected** there to go without it.
- A command that does not apply is **not shown** rather than greyed: a wall's Flip is not there for a column, a plan's Offset is not there in 3D, and nothing that edits is there when part of what you selected is a link, a reference or a locked element (a note, **Why fewer commands?**, says so).
- The right-click menu, the radial menu and the Quad read the same list, so they offer the same commands as the tab for the same selection.
- **Pin** and **Unpin** follow what is selected: **Unpin** when it is all pinned, **Pin** when none of it is, both for a mix. A grid's axes selected in a plan pin or unpin their grid.
- The tab works from the classes and the view, not from every element, so it stays as quick with a hundred thousand elements selected.

![The Modify tab with a wall selected](shots/modify-tab.webp)

## The arrangement from before

The Modify tab and the merged selection toolbar are the new way; the way before stays one choice away for a while. **View → Interface… → Arrangement → The arrangement from before** removes the Modify tab and brings back the seven-button selection toolbar and the suggestions on the floating toolbar, apart; **The new arrangement** brings the new one back. Each part also has its own setting (**Modify tab**, **Selection toolbar**, **Classic bars**), so you can mix them. The **Tool column** and **Compact Properties** are separate settings in the same dialog and stay as they are in both arrangements.

## Right-click on a selection

A right click on a selected element (in a plan, a drawing or the 3D view) offers what applies to it:

- **Modify** is the first entry of the menu for what you have selected, in a plan, a section, an elevation and 3D: **Move**, **Copy**, **Rotate**, **Mirror**, **Offset**, **Stretch**, **Scale**, **Array** and **Delete**, each with its keys. Each starts the same tool as the Modify rail and the ribbon, on the selection, so it works the same way. Only the commands that apply are listed: **Offset** for a line or an element along a line (a wall, a beam, a railing, a drafted line) and **Stretch** are offered in plans only; nothing is listed for what cannot be edited (a linked model's elements).
- **Select similar in this view** and **Select similar in the whole project** select the elements of the same class and the same type (those of the same class when the element has no type; a drafted shape, a dimension or a text, the same kind: a circle's are the circles, not the lines, dimensions and texts beside them). In the view, only what the view shows counts, and in a plan only the level you are on. **Select similar in this view** has a key too: <kbd>Ctrl</kbd> <kbd>Shift</kbd> <kbd>A</kbd> (changeable in **Keyboard shortcuts**).
- **Select all with the same…** opens a list of what the element is told apart by. Its first entry, **Same class, in this view**, selects every element of the class the view shows whatever its type (all the walls, all the columns); the others are its type, its width, its core material, its material, its storey. Each entry shows the element's value; choosing it selects every element of the class that has the same one, whatever the rest.
- **Edit type…** opens the types dialog of the element's type (the one **Edit types…** opens) straight on that type, made the current one: a door or window opens **Doors and windows** on its own type, not the first of the list, and so do floors, stairs and ramps, ceilings, skirtings, curtain walls, columns, beams and footings (**Structure types**), furniture, sunshades, gates, exhaust fans, scaffolds and formwork. The gear button beside **Type** in an element's properties does the same.
- **Previous selections** lists the last ten selections, the newest first. A selection goes in the list when you clear it or pick something else; one that was taken again moves to the front, and elements that are gone drop out. Click one to select it again. The command **Select the previous selection** (<kbd>Ctrl</kbd> <kbd>Alt</kbd> <kbd>Z</kbd>, changeable in **Keyboard shortcuts**) takes the newest one without the menu.
- In 3D, **Hide**, **Isolate** and **Show all** (HH, HI, HR) work as in Revit, for now.

## The Quad

The **Quad** is a panel at the cursor for what is selected, in four parts:

![The Quad over a selected wall](shots/quad.webp)

- **Properties** (top left): the element's class, its name (type a new one and press <kbd>Enter</kbd>), its level and up to four of its key properties, edited right there as in the Properties panel (a wall's height or thickness, a door's width).
- **Edit** (top right): the commands that change it: Move, Copy, Rotate, Mirror, Scale and Delete, then what a right click would also offer for it (the context menu's entries; one with a ▸ opens its own list).
- **Recent**: the commands you ran from the Quad lately, newest first.
- **Selection**: what to do with the selection as a whole: Create group, Select similar, Hide and Isolate.

Open it with <kbd>Shift</kbd> <kbd>F12</kbd> (changeable in **Keyboard shortcuts**, as **Quad**): it opens at the pointer for the current selection, and the same key closes it. It also closes with <kbd>Esc</kbd>, a click elsewhere or when the window changes size. A command you click runs and closes it.

The right click is not changed: it opens the context menu as always. If you prefer the Quad there, tick **Preferences → Mouse and navigation → Quad → A right click on a selection opens the Quad** (off by default); the menu's entries then sit in the Quad's Edit part. With nothing selected the right click always opens the menu.

### Levels, the Quad editor and learning

![The Quad in its first level, then the Quad editor](shots/quad-editor.webp)

By default the Quad shows everything at once, as above. Three settings in **Preferences → Mouse and navigation → Quad** change that, each off until you tick it:

- **The Quad opens small and widens as the pointer stays or hovers.** It opens with the first level only: the element's properties and Move, Copy and Delete. If the pointer stays for about half a second, or you move over the panel, the second level comes (Rotate, Mirror, Scale, what a right click would also offer, and the Recent part); after about a second and a half, or a little longer of hovering, the third (the Selection part). **More…** at the bottom widens it by one level by hand. It never narrows again until it is closed.
- **The Quad puts the commands I choose most first.** The Quad counts, for each class of element (walls, doors, windows…), how often you choose each command from it, and lists the most chosen first within each part. The counts stay on this computer. **Forget what the Quad learned** clears them.
- **Quad editor…** opens the editor: pick a **Class** (or **All classes**) and give each command a **Level** (1, 2 or 3) or **Hidden**. **Add a command…** adds any command of the drawing vocabulary (Line, Trim, Offset…) to a class's Edit or Selection part at a level. A class lists the Quad's own commands and those its Quad has shown, so open the Quad once on an element of a class to see its other commands there. Only your changes are saved, on this computer; **Reset this class** and **Reset all** return to what the Quad showed before, and **Export…** and **Import…** move the settings as a file (`lapin-quad.json`) to another computer.

Without the levels, hidden commands stay hidden and added commands appear in their part, so the editor works either way.

### On sheets and in drawings

![The Quad on a view placed on a sheet](shots/quad-sheet-view.webp)

The Quad works on sheets and in sections, elevations and drafting views too. With **A right click on a selection opens the Quad** ticked:

- a right click on a **view placed on a sheet** opens the view's own Quad: the view, its scale and its sheet, and **Open the view**, **Pin to the sheet** (or **Unpin**) and **Take off the sheet**, with the right click's own entries (hide or show its title, crop to a shape, place it again at another scale). Move and Delete are not offered there: a view is moved by dragging it on the sheet;
- a right click on the **bare paper** opens the Quad of the **sheet and its title block**: **Draw on the sheet**, **Title blocks…** and **Export PDF**;
- on a sheet's paper (**Annotate**) and in drawings, a **text**, a **dimension** or a **drafted shape** has its own class in the Quad, so each can be given its own commands and levels.

<kbd>Shift</kbd> <kbd>F12</kbd> on a sheet opens the Quad for the view you last clicked on it.

The editor lists these classes too (**View on a sheet**, **Sheet and title block**, **Text**, **Dimension**, **Drafted shape**), with their commands already there. A text, a dimension or a drafted shape takes what you set for all annotations unless you set it for its own class.

### Keeping the sets in the project

![The Quad editor with its sets kept in the project](shots/quad-editor-project.webp)

At the top of the editor, **Keep these sets** chooses where they are saved:

- **For me, on this computer** (the default): your own sets, as above;
- **In the project, for everyone who opens it**: your sets are copied into the project and saved with it; from then on everyone who opens the project has the same Quad, and each change in the editor is one undo step. Choosing **For me, on this computer** again takes them out of the project, and everyone has their own again (yours as you left them).

What the Quad learned (the order by use) always stays on each computer.

## Double-click to edit

A double click on an element opens what it is edited in, in a plan, a section, an elevation or the 3D view alike:

- a **floor**, a **ceiling**, a floor **opening**, a drawn **room**, a **platform** or a **hardscape**: its outline as a sketch (the same as right-click → **Edit sketch**), on a view of its own, finished with **Finish sketch**;
- a **roof** or a **balcony**: its configurator;
- a **stair** drawn by sketch: its sketch; another stair or a ramp, a **door** or a **window**: its type's dialog, on its type (as **Edit type…**);
- a **curtain wall**: its **Panels, doors and windows**;
- a **terrain**: its points, to drag or give a height (as **edit in 3D** in its properties);
- a **Studio** solid or part: its edit mode (a second double click on it opens its sketch);
- a member of a **group** or of a component's instance: the group, for editing;
- a section's, elevation's or callout's mark: its view; a **dimension**: its value; a **text** or a text tag: its words; a table: its editor.

A double click on empty space, or on something outside the edit mode you are in, leaves the edit mode, as <kbd>Esc</kbd> and **Done** do. **Preferences → Mouse and navigation → A double click on an element opens its edit mode** turns this off: a double click then opens only a group, a view's mark, a dimension and, in 3D, a Studio solid, as before.

![A double click on a floor opens its outline as a sketch](shots/double-click-edit.webp)

## Several elements at once

Select several elements (Shift-click, or drag a box) and the properties panel shows the last one picked, with **N selected** beside its class. A value they share is shown; one that differs reads *varies*. Change a field and every selected element that has it takes the new value, in one step that **Undo** takes back: the height and base offset of walls, the type of every selected wall, door or beam, the sill of windows, the phases of every selected element whatever its class, the layer and colour of drafted lines, the style of texts. What is each element's own stays its own: a room's number, a wall's length, a door's place along its wall.

## The properties panel

The top of the properties panel stays put while its fields scroll: the element's class and name, its mark, **Filter properties**, and three quick actions, **Match properties (MA)**, **Isolate selection** and **Select similar**. Tabs down its side sort what it shows:

- **Model (3D)**: the element's own sections, **Dimensions** (with a small drawing naming them for walls, doors, windows and floors), **Placement**, **Type parameters**, and what fewer need under **Advanced** (folded at first: **Join automatically**, **Array**, **Group**, lights).
- **2D / View**: how the view in front draws it: **Graphics in view**, **Hatch origin**, a view's own settings. A view selected opens on this tab.
- **Data / Info**: **Parameters**, **Classification**, the dependencies and the discipline sections (thermal, structural, analysis).
- **4D / 5D**: phases, planning, quantities and cost.
- **IFC**: the same for every element: its **IFC class** and predefined type, the property sets it brought from an IFC file, its GlobalId and its type.

**Basic and Advanced.** The **Model (3D)** tab of a wall, a door, a window, a roof and a floor is built from small files, one saying what each property is (its label, kind, unit, what it resets to) and one saying where it goes (forum topic 571). It has two main categories: **Basic**, with the same groups for every element (**General**, **Geometry**, **Location**), and **Advanced**, with what is the element's own (a wall's **Ends**, **Joins**, **Construction**; a roof's **Structure**, **Wall plates**, **Deck and falls**, **Eaves**, **Gutters**; a floor's **Slopes** and **Edges**). A section a module adds and the file does not place shows under **Advanced**, or on its tab as before; a field no row places shows under **Advanced → More**, so nothing goes missing. Every row has the same layout: a value that differs from its type's or from its default has a dot and a reset arrow. A group with a picture has a button on its header that shows it, with the letters on the rows it measures. The other elements keep the panel described above until they get a file of their own.

**Names and values in two columns.** A slim bar above the rows says **Name** and **Value**, and the line between them is the one divider of the whole panel. Drag it to give the names more room or the values more; double-click it, or press <kbd>Home</kbd> on it, to go back to the default. The arrow keys move it too (<kbd>Shift</kbd> for bigger steps). Lapin remembers its place on this computer. When the panel is made narrow, the two columns stack: each name stands above its value and the bar goes away; widen the panel and they part again. Compact Properties (**View → Interface…**) is still there, and takes the divider too.

![A roof's Properties with the divider moved right, names and values in two columns](shots/props-columns.webp)

**My properties and Arrange.** Hover a row and a star appears at its left: click it and the row is also shown under **My properties**, above **Basic**, while it stays in its own place. **Arrange** (above the rows) shows a star on every row and lets you drag a row into another group of the same tab, **hide** it with its eye button, or give a length, a number or an angle its own **drag step** (how far one step of a drag moves it, when **Drag to scrub** is on in Preferences). What you change is kept on this computer for the class, as only the difference from the default, so what a later Lapin adds to the panel still arrives. **Back to the default** puts the panel back as it comes; a hidden row is listed under **Hidden** while you arrange, and a click brings it back.

![A roof's pitch starred: it is under My properties and still in Geometry](shots/props-my-properties.webp)

**It opens by itself.** A folded properties panel unfolds when you select something or start a tool with settings, so its values can be changed before you go on. Fold it again and it stays folded until the next selection; **File → Preferences → Interface → Open Properties when something is selected or a tool starts** turns this off.

A filter typed in the box looks through every tab: a tab that holds a matching field is marked with a dot.

## When a command is refused

When Lapin cannot do what was asked, a box over the view says why in plain words, with the element's name and no internal ids: for example, *“Wall 1” is pinned: unpin it first (Modify → Unpin, or untick Pinned in its properties).* Under the message:

- **Show** selects and frames the elements the refusal is about, so you can see which one it means. It appears only when the message names elements.
- **Details** (click to open) holds the engine's own text, the one to quote in a report.

Click the box to close it. Nothing was changed: a refused command leaves the model as it was.

## Why is it like this?

Select an element and the properties panel may open with a **Why is it like this?** box under its name. It lists what makes the element look or behave as it does in the view in front of you, each reason with the one click that changes it:

![Why is it like this? in the properties panel](shots/why-line.webp)

- **Hidden**: by **Hide in view**, a category or class turned off in Visibility / Graphics, a filter, a phase filter, a design option, a layer or a group. **Show** (or the link beside the reason) opens the place where it is turned off.
- **On another storey** than the plan in front: **Open its plan**.
- **Cut, below or above the plan's cut plane**, at the height it names: **View range** opens the plan's range.
- **A wall end that is not joined**: it does not join automatically (**Join automatically** turns it back on), it meets a wall on another storey or at other heights, or the join cannot be made.
- **Pinned**: **Unpin**.
- **From a link**: read-only here; **Manage links**.
- **A reference from a file**: **Convert to native** to edit it.
- **A body that could not be built**, with the reason.

The box is worked out again each time you select something or change the view, and shows nothing when there is nothing to explain.

## Hide in a plan or a section

A right click in a plan, a section or an elevation, with something selected, offers to put it away:

- **Hide in view** hides the selection in this view for good, as Revit's *Hide in view*: it is kept with the project, and the view's sheets, PDF and DXF leave it out too. Each hide is one undo step. A level's default plan becomes its plan view when something is hidden in it. Annotations go the same way: a text, a dimension, a tag, a level's mark, another view's section or elevation marker, a north arrow, and one grid axis alone (only that axis, in this view only).
- **Hide for now** (<kbd>HH</kbd>) and **Isolate for now** (<kbd>HI</kbd>) hide the selection, or everything else, in this view only until **Reset temporary hide/isolate** (<kbd>HR</kbd>). Isolate takes what is drafted on the view too (lines, polylines, placed symbols, texts): what you isolate stays, the rest is hidden. What you draw while something is isolated is shown, taken into the isolation. They are not saved or undone, and they print nothing differently. The same keys in 3D hide and isolate in the 3D view, as before.
- **Keep the isolate in this view** keeps what is isolated for now as the view's own subject: saved with the view, drawn so on its sheets and in the PDF, and one step to undo. A view that keeps one offers **Rest of the model faded** (the rest drawn in halftone instead of left out) and **Show the whole model again**. A level's own plan keeps none until it is saved as a plan view of its own (**Hide in view** does that).
- **Fix the sketch plane here**, on an elevation, fixes the plane its sketches stand on where the elevation is drawn now, so what you sketch there stays put when the model grows. Studio fixes it by itself the first time a solid is sketched on the elevation.
- **Reveal hidden** draws what the view hides in magenta, so it can be picked: select it and choose **Unhide in view** to show it again. Choose **Reveal hidden** again to turn it off.

## Quick select

**Quick select…** (in the right-click menu of a view, or **View → Select → Quick select**, <kbd>QS</kbd>) selects elements by rules, as AutoCAD's QSELECT and Revit's filters do. Its rules are written in the same editor as the view filters, the clash search sets, a field schedule's filter and a task's rule: each rule picks a field (an element's **IFC class**, **Type**, **Storey**, **Material**, **Name**, **Category**, **Group**, **Linked file**, **Phase created** or **Phase demolished**, **Predefined type**, a **Parameter (as text)** by its name, such as a fire rating, or any field of the project, its quantities among them) and compares it: is, is not, contains, does not contain, starts with, is less than, is at most, is greater than, is at least, is between (either end may stay empty), is one of, is none of, has a value, has no value. A list takes its values by commas. The value box suggests the values the model has. **GlobalId** finds elements by their IFC GlobalId, exactly as written (capitals count): with **is one of**, paste the ids a checker or another program reports, one a line or separated by commas. Elements must match **all the rules** or **any of the rules**. **Look in** chooses what the view in front shows (its crop, what it hides and what is hidden for now count) or the whole project. The count of elements found follows as you type; **Select** selects them, or adds them to the selection with **Add to the selection** ticked.

**Find by GlobalId…** (**View → Select**, and the right-click menu of a view) takes one GlobalId, or several pasted from a checker's report (one a line, or separated by commas or spaces), selects those elements and zooms to them in the view in front. When none of them is visible there (cropped, hidden, on another storey), it says so and offers **Open it** for the first view that shows them: the plan of the element's storey, then 3D, then the other plans. Ids the project does not hold are listed under **Not in the project**.

![Quick select: the walls of one type in the whole project](shots/quick-select.webp)

## Mouse navigation styles

The status bar, at the bottom, names the mouse navigation style in use (*Lapin* to begin with). Click it to choose another: **Revit-like**, **AutoCAD-like**, **ArchiCAD-like**, **SketchUp-like**, **Blender-like** or **Rhino-like**, each listed with its main gestures. **File → Preferences → Mouse and navigation** sets it too. It is kept for you, on this computer, for every project, and it applies to the 3D view and to plans, sections, elevations and sheets alike.

![The status bar's menu of navigation styles](shots/nav-styles-menu.webp)

| Style | Orbit (3D) | Pan | Zoom | Select | Region |
|---|---|---|---|---|---|
| Lapin | left drag | right drag (also Shift or Ctrl + left drag) | wheel; middle drag | click; <kbd>Shift</kbd> toggles; <kbd>Ctrl</kbd> picks the part | <kbd>Alt</kbd> + left drag |
| Revit-like | <kbd>Shift</kbd> + middle drag | middle drag | wheel | <kbd>Ctrl</kbd> adds, <kbd>Shift</kbd> removes | left drag |
| AutoCAD-like | <kbd>Shift</kbd> + middle drag | middle drag | wheel | <kbd>Shift</kbd> removes, <kbd>Ctrl</kbd> adds (a plain click too, if set in Preferences) | left drag |
| ArchiCAD-like | <kbd>Shift</kbd> + middle drag | middle drag | wheel | <kbd>Shift</kbd> adds or removes | left drag |
| SketchUp-like | middle drag | <kbd>Shift</kbd> + middle drag | wheel | <kbd>Ctrl</kbd> adds, <kbd>Shift</kbd> toggles, <kbd>Ctrl</kbd> + <kbd>Shift</kbd> removes | left drag |
| Blender-like | middle drag | <kbd>Shift</kbd> + middle drag | wheel (to the middle of the view); <kbd>Ctrl</kbd> + middle drag | <kbd>Shift</kbd> toggles | left drag (a box) |
| Rhino-like | right drag | <kbd>Shift</kbd> + right drag | wheel | <kbd>Shift</kbd> adds, <kbd>Ctrl</kbd> removes | left drag |

**Lapin** is the way Lapin always worked and stays the default: nothing changes until you choose another. In the others a left drag that starts on empty space (or on an element that is not selected) draws a selection region in the 3D view, as it does in plans: dragged to the right, a window (a solid outline) takes the elements whose whole visible geometry lies inside it; dragged to the left, a crossing (dashed) takes every element it touches. Blender-like always takes what the box touches, whichever way it is dragged. <kbd>Space</kbd> while dragging turns the box into a lasso. The keys in the table's *Select* column say how the region joins the selection: with <kbd>Ctrl</kbd> in Revit-like it adds, with <kbd>Shift</kbd> it takes out; held with no key it replaces. Pressing on a selected element, holding a moment and dragging still moves it, in every style. Only what the view shows counts: an element hidden, isolated out, cut away by a section box or on another phase is never taken, and a group or an assembly is taken as a click would take it.

**Selecting in plans, drawings and 3D.** In Lapin's own style <kbd>Shift</kbd> pressed on empty space leaves the selection as it is (only a plain click on nothing lets go), and a region (a box or a lasso) drawn with <kbd>Ctrl</kbd> (<kbd>⌘</kbd> on a Mac) takes what it meets out of the selection, as <kbd>Shift</kbd> adds to it; a click with <kbd>Ctrl</kbd> still picks the part. A press that moves only a few pixels is a click at the place you pressed, not a box, and a box that takes nothing never lets the selection go. In plans and drawings the element a click would select lights up under the cursor and the cursor is a pointing hand; the snap marker shows only where a command asks for a point. <kbd>Esc</kbd> ends what is running first (a command, a tool); with nothing running it steps up out of a drilled-in selection, and then clears the selection. **Shift + click and the mouse style:** in Lapin's own style, and in the ArchiCAD-like, SketchUp-like, Blender-like and Rhino-like ones, <kbd>Shift</kbd> + click adds the element to the selection (or takes it out again if it was in), for walls, slabs, drafted shapes and texts alike, and repeated clicks keep adding. In the Revit-like and AutoCAD-like styles it is <kbd>Ctrl</kbd> that adds and <kbd>Shift</kbd> that takes out, as in those programs; a <kbd>Shift</kbd> + click on something not selected changes nothing there and the status line says so. In the AutoCAD-like style you can also make a plain click add, as AutoCAD's PICKADD does: tick **Click adds to the selection** in **File → Preferences → Mouse and navigation** (off by default, and only the AutoCAD-like style reads it). A click on an element then adds it (clicking one already selected keeps it), <kbd>Shift</kbd> + click takes it out, <kbd>Ctrl</kbd> + click still adds, a click on empty space clears the selection, and a box still replaces it. Pick the style that suits you in the table above.

**Drag moves an element without selecting it first.** In **File → Preferences → Mouse and navigation**, tick *Drag moves an element without selecting it first* (reports #275 and #313; off by default, and always on in the Revit-like style) and, in a plan, section, elevation or drafting view, pressing on an element that is not selected and dragging selects it and moves it in one gesture, as in Vectorworks. A filled area, a hatch and a text count as the element: press anywhere on them. A press on empty space still draws the selection window; <kbd>Shift</kbd> and <kbd>Alt</kbd> keep their meaning, so <kbd>Alt</kbd> + drag is still the window in Lapin's own style; <kbd>Ctrl</kbd> or <kbd>⌘</kbd> held while dragging copies, as it does for a selection; the grips of a selected element work as before, and so does selecting first and then dragging. A press that does not move is a plain click. The 3D view is not affected.

![A crossing dragged over the house in 3D with the Revit-like style](shots/nav-3d-crossing.webp)

In plans, sections, elevations and sheets the style chooses which button pans and which keys add to or remove from the selection; a left drag still draws a window or a crossing, and the middle button pressed twice still fits the view (in 3D too, in Revit-like and AutoCAD-like). The other styles assume a mouse with three buttons: on a trackpad, with no middle button, keep Lapin's. Only the controls are borrowed: the names are plain labels, and nothing else of those programs is imitated.

## Modify in the right rail, Joins on two tabs

The **Modify** group (Move, Copy, Rotate, Mirror, Array, Delete, Pin, **Create similar**, Match properties and the rest) is in the right-hand rail, see [General tools](#general-tools), and on the **Architecture** tab, which is the one ribbon tab that has it. Draft and Studio keep their own Modify groups (Draft: Scale, Array and Erase; Studio: Move 3D, Rotate 3D, Mirror 3D and its own Array, which makes the solid's parametric array). The **Group** panel stays on the tabs that have it. **Create similar** works on anything a tool places: it starts that tool set up like the selected element (a wall's or a column's type, a beam's arc, a piece of furniture's kind and type, an MEP node's role, a run's system, a road's template, a bar's shape, a placed part's part and values, a load's value). It is greyed out until the selection is something it can start from.

The **Joins** group (**Mitre**, **Butt**, **Swap**) is the same on Architecture and Structure and acts on what is selected: the corners of the selected walls, beams and strip footings. Steel's own **Mitre** and **Fit** join two members and stay on the Steel tab.

A tool that was several buttons is one with a choice in the command line's bar: **Wall**, **Beam**, **Strip footing** and the room **separation line** have **Line** / **Arc**; **Path** has **Path** / **Road**; **Place furniture** (Interior) and **Place node** (MEP) choose the kind of piece or node. The old names (Curved wall, Road, Sofa, Radiator…) still work as quick slots, My tools entries, shortcuts and in saved interfaces: they start the same tool already set to that choice.

## Match properties

**Modify → Match properties** (<kbd>MA</kbd>, or `MATCHPROP` on the command line as in AutoCAD; Revit calls it Match Type) gives other elements what one element has. Select the element to copy from, or start the command and click it first; then click each element that should take its properties. The element under the cursor lights up before you click, in plans, sections and 3D. Each click is one step that **Undo** takes back. **Apply to the selection** gives them to every other selected element at once. Press <kbd>Enter</kbd> or <kbd>Esc</kbd> when you are done.

The gear in the command line's bar lists what is carried, and Lapin remembers your choice: **Type** (to an element of the same class), **Dimensions and settings** (height, offsets, materials, cut priority, a text's style, a door's or window's frame position and sill; to another class only the fields it has too), **Parameters** (your own; a standard set's only to the same class), **Phases**, **Layer, colour and hatch** (drafted shapes), **Graphics in views** (what **Graphics in this view…** set for it, in every view and the 3D; a view where the source has none takes the target's away) and **Name** (off at first). Where an element stands, its shape and its GlobalId are never carried. A pinned element still takes them: a pin keeps an element in place, not its settings.

![Match properties in plan: the wall copied from, the wall under the cursor lit, and what is carried](shots/match-properties.webp)

To remove a whole property set from an element or a type, use the button named after the set under its parameters in **Properties → Parameters** (the set's name beside a bin): every parameter in that set goes in one undo step.

## Parameters worked out by formulas

A parameter of your own that is a number, a length, an area, an angle, a yes/no or a text (not a choice) can be worked out instead of typed. In **Properties → Parameters**, press the **Σ** button before its value: the value becomes a **formula** field. Type the formula and press <kbd>Enter</kbd> (or leave the field) to keep it. Under the field Lapin shows what the formula gives, *= 21*, or why it does not read; a formula that does not read is not kept. Press **Σ** again to go back to a value: the last result stays as the value.

![A Studs parameter worked out from the wall's length and a Spacing parameter](shots/param-formula.webp)

A formula is kept as written and worked out every time it is asked for, so it follows the element: change the wall's length or the *Spacing* and *Studs* changes with them. Tags, schedules and the IFC export read the result. What a formula may use:

- **Names**: the element's other parameters and its type's, and the element's own numbers (*Height*, *Width*). A name with spaces may be written without them: *Fire rating* or *FireRating*. A parameter may use another that is a formula.
- **Quantities**, when the element has them: *Length*, *Width*, *Height*, *GrossArea*, *NetArea*, *GrossVolume*, *NetVolume*.
- **Functions**: *min*, *max*, *round*, *floor*, *ceil*, *sqrt*, *sin*, *cos*, *tan*, *atan2*, *if* and *clamp*, with + − × ÷ and brackets. Decimals are written with a dot; arguments are separated by a comma or a semicolon.

**Names and functions** under the field lists the names this element offers. A yes/no formula is yes when its result is not zero (*if(Height > 3, 1, 0)*).

![A formula that does not read says why](shots/param-formula-error.webp)

The same language works in the live text of [symbols and tags](drafting.md), written `{= attr.w * 2 | 0.00}`.

### Texts worked out

A text parameter's formula gives a text. Write it in either of two ways:

- **A text with fields in braces**, as a tag writes them: `{storey.code}.{Hall}.{Flat}.{number}` gives *K1.A.3.1* for a room numbered 1 with the parameters *Hall* = A and *Flat* = 3 on a storey whose *code* is K1. Whatever is outside the braces is written as it is.
- **An expression with texts**: texts in quotes (`"K"` or `'K'`), joined by `&` (`storey.code & "." & number`) or by *concat* (`concat(storey.code; "."; number)`).

The functions for texts: *text(x; "00")* writes a number as a format says (*7* → *07*; `"0.00"` two decimals), *pad(x; 3)* fills it to three characters with zeros in front, *upper*, *lower*, *trim*, *left(x; n)*, *right(x; n)* and *len*. Two texts compare as texts, case aside: `if(storey.code == "K1"; "basement"; "upper")`. A formula given to a new parameter with no kind makes it a text when it gives one.

### Reading other elements: the storey, the project, the host, the rooms

A name may read another element's parameter or field, written before a dot:

- `storey.…` the storey the element stands on (`storey.code`, `storey.name`, `storey.elevation`); `building.…` and `site.…` above it;
- `project.…` the project's information (`project.number`, `project.client`) and its own parameters;
- `type.…` the element's type; `group.…` the group it is in; `assembly.…` the whole it is a part of;
- `host.…` a door's or window's wall (`host.FireRating`);
- `room.…` the room the element stands in (a door's or window's on its interior side); `fromRoom.…` and `toRoom.…` the rooms on a door's exterior and interior side (they change sides when the door is flipped).

**The project's own parameters are global.** Add them in **Manage → Project information…**, under **The project's own parameters** at the bottom (a key, a label, a type and a value): any element's formula or tag reads one by its key alone (`zone`), or as `project.zone`.

Nothing of this is stored on the element: it is read every time it is asked for. Change the storey's *code* from K1 to K2 and every room's formula, stamp, tag, schedule and the IFC export say K2 at once. A formula that reads itself, directly or through others, gives no value and says so.

![A room's index worked out from its storey's code and its own parameters](shots/param-scopes.webp)

### The Parameters inspector

Which names can an element read? **Properties → Parameters → Parameters inspector** lists every one, with its value now: the fields every element has (`{name}`, `{mark}`, `{type}`, `{class}`), its attributes (a room's `{number}`, a wall's `{height}`), what its module works out (a room's `{finish.floor}`), its quantities, its own parameters, the standard IFC properties of its class, the project's parameters by their key, and then, group by group, what it reads through its storey, building, site, the project, its type, group, assembly, host and rooms (`{storey.code}`, `{project.number}`, `{room.name}`, `{host.FireRating}`…). Type in **Search the fields** to narrow it down; hover a field for what it is. Click one to copy it, then paste it into a tag, a title block, a symbol's text or a formula.

![The Parameters inspector of a room: its own fields, then its storey's and the project's](shots/fields-inspector.webp)

While a formula is open, the **{ }** button beside it (**Insert field…**) opens the same list under it: a click puts the field where the cursor is, `{storey.code}` in a text with fields, the bare name (`storey.code`, *FireRating*) in an expression. A quantity is read only by formulas: in a text it goes in as `{= NetArea}`.

## Keyboard shortcuts

**Tools → Keyboard shortcuts…** (<kbd>KS</kbd>; also in the **?** menu) lists every command the keyboard can reach, by tab. Each row shows the command's shortcuts.

![The keyboard shortcuts, searched for "wall"](shots/shortcuts-dialog.webp)

- **Search** by a command's name or by a key.
- **+** adds a shortcut: press a combination (<kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>W</kbd>, <kbd>F4</kbd>), or type up to three letters and press <kbd>Enter</kbd>. <kbd>Esc</kbd> stops.
- If another command already has the shortcut, Lapin says which one. **Reassign** takes it from that command, **Keep both** leaves it to both (the first in the list wins), **Cancel** changes nothing.
- **×** removes a shortcut. The arrow at the end of a row puts that command back as the preset has it, and **Reset all** does it for every command.
- **Preset** chooses the set you start from: **Revit-style** (the default: Revit's usual letters, where Lapin has the command) or **Lapin classic** (Lapin's own letters from before).
- **ArchiCAD-like** is a third preset: ArchiCAD's default keys where Lapin has the command. <kbd>Ctrl</kbd> <kbd>D</kbd> moves, <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>D</kbd> copies, <kbd>Ctrl</kbd> <kbd>E</kbd> rotates and <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>E</kbd> rotates a copy (as in every preset); <kbd>Ctrl</kbd> <kbd>M</kbd> mirrors, <kbd>Ctrl</kbd> <kbd>H</kbd> stretches, <kbd>Ctrl</kbd> <kbd>U</kbd> is Array (ArchiCAD's Multiply), <kbd>Ctrl</kbd> <kbd>G</kbd> and <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>G</kbd> group and ungroup, <kbd>Alt</kbd> <kbd>C</kbd> is Pick & create similar and <kbd>Ctrl</kbd> <kbd>Alt</kbd> <kbd>C</kbd> Match properties (ArchiCAD's pick up and inject parameters), <kbd>Ctrl</kbd> <kbd>'</kbd> zooms to fit, <kbd>Ctrl</kbd> <kbd>L</kbd> opens Layers, <kbd>F2</kbd> shows the plan and <kbd>F3</kbd> the 3D view. So in this preset <kbd>F2</kbd> and <kbd>F3</kbd> no longer open the prompt history or switch the object snap (the SNAP button under the view and **Commands…** still do). ArchiCAD gives its tools no letters by default, so the tools keep Lapin's (<kbd>WA</kbd>, <kbd>DR</kbd>…). Left unmapped, as Lapin has them: Resize (<kbd>Ctrl</kbd> <kbd>K</kbd> stays **Commands…**), previous zoom (<kbd>Ctrl</kbd> <kbd>[</kbd> stays the draw order's), zoom to the selection, repeat last command (<kbd>Ctrl</kbd> <kbd>B</kbd> stays the browser's fold), and the commands Lapin does not have (Elevate, Split and others). In the browser build, the browser may keep some of these keys (<kbd>Ctrl</kbd> <kbd>L</kbd>, <kbd>Ctrl</kbd> <kbd>H</kbd>, <kbd>Ctrl</kbd> <kbd>U</kbd>) for itself; the desktop app has them all.
- **Export…** writes your shortcuts to a file, and **Import…** reads one, for another computer or a colleague.

Tooltips, the menus and the command palette (<kbd>Ctrl</kbd> <kbd>K</kbd>) always show the shortcuts as they are now.

### Function keys

The function keys follow AutoCAD and BricsCAD where Lapin has the same thing; each one is a command like the others, so it can be changed here:

| Key | Command |
| --- | --- |
| <kbd>F1</kbd> | Help: Ask Lapin |
| <kbd>F2</kbd> | Command line: Prompt history |
| <kbd>F3</kbd> | Object snap on and off |
| <kbd>F4</kbd> | Insertion anchor: next (<kbd>Shift</kbd> <kbd>F4</kbd>: previous) |
| <kbd>F6</kbd> | Temporary reference point at the cursor |
| <kbd>F7</kbd> | Grid |
| <kbd>F8</kbd> | Ortho |
| <kbd>F9</kbd> | Grid only: only the grid's axes, crossings and ends snap (the GRID button under the view) |
| <kbd>F10</kbd> | Polar tracking |
| <kbd>F12</kbd> | Dynamic input (<kbd>Shift</kbd> <kbd>F12</kbd>: the Quad) |

<kbd>F5</kbd> (isometric plane) and <kbd>F11</kbd> (object snap tracking on and off) are free: Lapin has no isometric drawing planes, and its tracking guides are always on.

### Letters and the command line

There are two ways to type a command. **Letters** such as <kbd>WA</kbd> work when no field has the focus and the command line is empty: type them over the view. The command runs at once. When a command line command starts with the same letters (<kbd>DI</kbd> and <kbd>DIMADD</kbd>), Lapin waits a moment: keep typing to write the longer command, or press <kbd>Enter</kbd> or <kbd>Space</kbd> to run the shorter one now. While a command asks for a point or a value, letters and digits go to it. **Command line** commands such as <kbd>L</kbd>, <kbd>M</kbd> or <kbd>TRIM</kbd> followed by <kbd>Enter</kbd> work in every preset. <kbd>Esc</kbd> always cancels.

As you type, a list opens above the command line with what the word may be: each row shows the name, what it does, the word that types it (<kbd>LINE</kbd>, <kbd>L</kbd>, <kbd>WA</kbd>) and its keys, and the tab or part of Lapin it comes from. The best match is first: a word that is exactly an alias, a shortcut or the name; then names and aliases that start with it; then names that contain it; then descriptions and tabs. Commands you ran lately come first among equals. The list covers the command-line commands, every tool of the ribbon (a tool you hid from the ribbon is still found) and the app's commands, each once. Press <kbd>↑</kbd> or <kbd>↓</kbd> to choose a row, <kbd>Tab</kbd> to type its word into the line, <kbd>Enter</kbd> to run the chosen row, or click a row. **Nothing runs from a partial word on its own**: <kbd>Enter</kbd> with no row chosen runs exactly what you typed, as before. That word may also be a command's whole name as the list shows it in the interface's language: in Italian, *testo* and <kbd>Enter</kbd> runs **Testo** (Text), as picking its row does. While a command asks for a point or a value, the list stays closed. Click the prompt (or press <kbd>`</kbd>) and the empty line lists the commands you ran last and, with something selected, what the selection offers.

The line remembers the last 50 commands you ran, one each, for you on this computer (the web build too, in the browser's storage). With the line given all the typing (<kbd>`</kbd>), <kbd>↑</kbd> and <kbd>↓</kbd> on an empty line walk them as AutoCAD does, putting each in the line to run with <kbd>Enter</kbd>. Under a 2D view the log above the prompt shows the commands, prompts and messages; drag the grip on its top edge to make it taller (up to about 40 % of the window) or shorter (one row at least), double-click the grip for the default two rows, or focus it and use <kbd>↑</kbd> and <kbd>↓</kbd> (<kbd>Home</kbd>, <kbd>End</kbd>). The height is kept between sessions. The single-line command line of the compact and focus modes has the suggestions and the history but no log.

When the two collide, choose how they share the keyboard:

- **Letter shortcuts (Revit-style)**, in this dialog and in **Preferences → Keyboard and commands**, is on by default. Turn it off to keep only the command line: every letter you type goes to it, and <kbd>Enter</kbd> or <kbd>Space</kbd> runs a command, an alias of yours, or, when the text is neither, the command whose letters it is (<kbd>WA</kbd> <kbd>Enter</kbd> still starts the wall). Chords (<kbd>Ctrl</kbd> + a key, the function keys, <kbd>Delete</kbd>) and the number keys of the quick tools keep working.
- The <kbd>`</kbd> key (the one left of <kbd>1</kbd>, found by its place on any layout, and a shortcut like the others: **Command line: take all typing**) gives the command line all the typing, with the letters on or off. The command line is outlined and says so; no letters start a tool, no number picks a quick tool. <kbd>Enter</kbd> runs what you typed and gives the typing back, unless a command then asks for a point or a value: the mode stays until that command ends. <kbd>Esc</kbd> or the same key leaves it.

### Command aliases

The **Command aliases** page of the dialog holds names of your own for commands. Type 1 to 12 letters or digits (the first a letter), find the command in the list (a command line command such as <kbd>LINE</kbd>, or any ribbon or app command), and press **Add alias**. Type the alias in the command line and press <kbd>Enter</kbd> or <kbd>Space</kbd>. Yours come before the built-in names. The page says what an alias replaces: a built-in command line name, a shortcut with the same letters, or a shortcut it makes wait (with the letters on, a shortcut that is an alias, or the start of one, waits a moment so you can type on and press <kbd>Enter</kbd>). Aliases are kept with your shortcuts, in **Export…** and **Import…** too.

![Command aliases, with what an alias shadows](shots/shortcuts-aliases.webp)

### The default shortcuts

These are the Revit-style shortcuts, as Lapin has them now:

<!-- shortcuts -->

The number keys <kbd>1</kbd>–<kbd>9</kbd> pick the quick tools.

Four more are on the Modify tools in both presets: <kbd>Ctrl</kbd> <kbd>D</kbd> drags (Move), <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>D</kbd> drags a copy (Copy), <kbd>Ctrl</kbd> <kbd>E</kbd> rotates (Rotate) and <kbd>Ctrl</kbd> <kbd>⇧</kbd> <kbd>E</kbd> rotates a copy (**Rotate a copy**, the same with Copy already on). Move and Copy switch into each other while they run: type <kbd>C</kbd> and <kbd>Enter</kbd> at the base point or the second point, and the banner over the view says which one is on, so a move started with <kbd>Ctrl</kbd> <kbd>D</kbd> can still leave the original where it was. On a Mac, <kbd>⌘</kbd> takes the place of <kbd>Ctrl</kbd>. Change them like any other shortcut.

### Other keyboard layouts

Shortcuts follow your keyboard's layout, as the system has it: a letter is the one printed on the key. On a German, Swiss or Czech (QWERTZ) keyboard <kbd>Ctrl</kbd> <kbd>Z</kbd> undoes and <kbd>Ctrl</kbd> <kbd>Y</kbd> redoes, and on a French (AZERTY) keyboard <kbd>Ctrl</kbd> <kbd>A</kbd>, <kbd>Ctrl</kbd> <kbd>W</kbd> and the others are where their letters are; typed letters such as <kbd>WA</kbd> always were. On a layout without Latin letters (Russian, Greek, Bulgarian…) a shortcut takes the key where a QWERTY keyboard has its letter, as other programs do. Two exceptions go by the key's place: the <kbd>`</kbd> key of the command line and the walk's keys in 3D. On a Mac, <kbd>⌥</kbd> types other characters (<kbd>⌥</kbd> <kbd>B</kbd> types ∫); the desktop app then takes the key's place on a QWERTY keyboard, so with QWERTZ <kbd>⌥</kbd> <kbd>Z</kbd> and <kbd>⌥</kbd> <kbd>Y</kbd> are swapped there (Lapin in Chrome or Edge reads the layout and has no such exception). If one of those shortcuts falls on an awkward key, give it another in this dialog.

## Moving a dialog

Every dialog moves by its title bar, as a window does: press on the title and drag, with the mouse or a finger. It stays inside the window, opens again where you left it for as long as the program is open, and a double click on the title puts it back in the middle. That way you can move a dialog off the part of the model you are working on, or look at the model behind it.

## Quick controls in the status bar

At the right of the status bar, two buttons show what the view in front uses and switch it without a dialog. Each opens a small list above the bar; the arrow keys move in it, **Enter** or **Space** picks, **Esc** closes.

- **Layers: All** (or *3/5* when some are hidden) lists the drafting layers. Tick a layer to show it, clear it to hide it, or press **Make current** to put new shapes on it. **Layers…** opens the full Layers dialog.
- **Visibility / Graphics: None** names the view's graphics: the shared set it takes, *Own* when the view overrides things itself, or *None*. Its list has two groups: **View style** (by the discipline, or one of the project's styles) and **Graphics set** (the view's own, or a set shared by several views). **Visibility / Graphics…** and **View styles…** open the full dialogs; the view's filters are edited there. Each choice is one undo step.

In a narrow window the buttons shorten to their icon and value, then to their icon; the tooltip says the rest. **View → Interface… → Status bar** shows or hides each one (both shown to begin with); it is kept for you and does not depend on the presets. Design options will join them when they exist.

In Hebrew the interface is mirrored: the project browser and the properties panel swap sides and text, menus and dialogs read from right to left, while the views, drawings, numbers and the command line stay left to right; choosing another language restores the usual layout at once.
