---
title: Getting started
order: 10
summary: The start screen, a new project, the parts of the window, moving around a drawing and choosing your units.
---

## While Lapin starts

A starting Lapin shows its logo, its version and a line saying what it is doing (loading modules, starting the engine, opening your workspace) until the start screen is ready; on a slow computer this can take several seconds. If the engine cannot start, or the start takes much longer than usual, that line says why, with where the engine log is (`lapin-host.log` in the app's log folder), and **Close** takes the splash away.

## The start screen

When Lapin opens, it shows the start screen. **New project** starts an empty building. **Open project…** opens a `.lapin` file. The projects you have opened before are listed under **Recent**, each with a small picture of its 3D view as it was when you saved it (an icon until the project has been saved once from this computer). The cross beside a project takes it off the list (a file that no longer exists, say; the file itself is not touched), and **Clear list** empties the list.

With a project open, press **Back to** *(its name)*, the first button, or <kbd>Esc</kbd>, to return to it; **New project** is then a plain button. **Workspace**, under the buttons, chooses which ribbon tabs the window shows (see [The interface and shortcuts](interface.md)). The language is chosen from the list at the foot of the screen, each named in itself; the whole interface changes at once.

**The first time Lapin starts**, it asks which interface style suits you: **Beginner** (few tabs, the view first and tips along the way; the first choice), **Revit-like** (the Architecture tabs, two-letter shortcuts such as WA, DR and WN, Revit's mouse), **AutoCAD-like** (every tab, commands typed into the command line such as L, C or TR and Enter, AutoCAD's mouse) or **SketchUp-like** (few tabs, one-letter tools such as L, R, P, M and Q, SketchUp's mouse). A style sets the interface mode, the workspace's tabs, the keyboard shortcut preset and whether typed letters start a tool, and the mouse navigation; each stays changeable on its own afterwards, and your own shortcuts and aliases are kept. **Skip** leaves everything as it is. It is asked once; **File → Preferences… → General → Interface style…** brings the choice back. The **Beginner** workspace (also in the **Workspace** list) shows Architecture, Interior, Studio, Annotate and View.

![Choosing the interface style](shots/interface-style.webp)

**Start from** gives a new project set up for its work: **Single-storey house** (foundations and a ground floor), **Two-storey house** (and a first floor), **Apartment block** (a ground floor and four floors), **Hall or frame** (one storey 6 m tall, in the Structure & rebar workspace), **Drafting only** (one level, in the Drafting 2D workspace) and **Start from an IFC** (a new project, then the IFC file to import). Each chooses its workspace too; the levels can be renamed, added or deleted later as in any project.

**New from template…** starts from a project template of your own: the types, materials, units, styles, storeys and sheets you set up once, with no element. Your templates are listed under **Start from** too, and the one chosen in **File → Preferences…** is what **New project** starts from. See [Files, versions and recovery](files.md#project-templates).

![The start screen](shots/start-screen.webp)

**Your role, and what you are used to.** Beside the recent projects, the role cards (**Architect**, **Structural engineer**, **Roads & site**, **MEP engineer**, **Drafting 2D**, **All disciplines**) choose the ribbon tabs. A second row under them, **Used to**, takes the program you come from: **Revit**, **Archicad**, **AutoCAD**, **SketchUp**, **Vectorworks** or **none**. One click sets the mouse style, the shortcut set (and whether typed letters start a tool) the way that program has them, and **Commands…** (<kbd>Ctrl</kbd> <kbd>K</kbd>) then finds a command by that program's word first (type *grid* and it offers **Axis**, naming the Lapin word). **none** puts Lapin's own back. Each stays changeable afterwards in **File → Preferences**; the window stays in Comfortable. For Architects, Structural and MEP engineers and Roads & site, the card also starts the ribbon in **Essentials** ([View → Interface](interface.md#the-ribbons-density)).

A new project already has three levels: **Foundations** (−1.50), **Ground floor** (±0.00) and **First floor** (+3.00). It opens on the ground floor's plan, ready for the first wall.

![The Used to row under the role cards](shots/used-to.webp)

**The first steps.** In a new, empty project the plan shows a strip at its top: **Draw a wall**, **Place a door**, **Add dimensions**, **Make a section**, **Put views on a sheet**. Each button arms that tool (its letters are in the tooltip). The strip is shown once: it goes away for good with the first wall you draw, or with its **×** (**Hide these suggestions**), and does not come back in other projects.

![The first steps over an empty plan](shots/first-steps.webp)

## The window

![The parts of Lapin's window](shots/workspace.webp)

1. **The ribbon tabs.** Draft, Architecture, Interior, Structure, Site, Studio, Annotate, Manage, Construction and View each group their tools. **File** opens, saves, imports and exports. Beside the Lapin name are **Open**, **Save**, **Undo**, **Redo** and **Publish…** as icons (**Undo** and **Redo** with <kbd>Ctrl</kbd> <kbd>Z</kbd>, <kbd>Ctrl</kbd> <kbd>Y</kbd>).
2. **The ribbon.** It holds the current tab's tools. Hover over a tool to see its name and its keyboard letters; hold <kbd>Alt</kbd> to see the letters of every large tool at once. When a band is wider than the window, the small tools show their icons only; make the window wider and their names come back.
3. **The project browser.** It lists the levels, plans, sections, elevations, 3D views, sheets and schedules. Double-click one to open it in a tab. A project opens on the ground floor's plan, with the 3D view in a tab beside it.
4. **The view.** This is where you draw: a plan, a section, a 3D view or a sheet. You can open several views side by side with the two buttons at the top right of the view.
5. **The hotbar.** It gives the most used tools on the number keys <kbd>1</kbd>–<kbd>9</kbd>.
6. **The command line.** Type a tool's letters here and press <kbd>Enter</kbd>. While a tool runs, the line tells you what it needs next. See [Drafting and the command line](drafting.md).
7. **The properties panel.** It shows whatever is selected. With nothing selected, it shows the view in front.
8. **Ask Me.** This is Lapin's help assistant. See [Help and feedback](help.md).

Want more room for the drawing? **View → Interface…** chooses a more compact window, and the side panels fold away. See [The interface and shortcuts](interface.md).

## Moving around

- **Zoom.** Turn the mouse wheel or pinch on a trackpad. Lapin zooms where the cursor is.
- **Pan.** Drag with the middle or the right mouse button, or with two fingers on a trackpad.
- **Orbit in 3D.** Drag with the left mouse button. With elements selected, the view turns round them; otherwise round the point of the model under the cursor. To move a selected element by dragging it, press and hold briefly on it, then drag; a plain drag always orbits.
- **Show the model.** Press the **Fit** button or double-click the middle button: the view frames the model's main body, so the building fills it even when something stands far away (a survey point kilometres off, a text an imported drawing left at its origin, a stray line). What is left out is counted in a message. <kbd>ZE</kbd> frames everything, those far things included. A plan opens framed the same way, and so does the 3D view. **ZOOM** (<kbd>Z</kbd>) on the command line takes a window of two corners, and in a plan, a section, an elevation or a drawing view the same options as CAD's: <kbd>All</kbd> (or <kbd>E</kbd>) frames everything, <kbd>S</kbd> the selection, <kbd>P</kbd> the view before, <kbd>A</kbd> the paper size, <kbd>SC</kbd> **Scale** by a factor (<kbd>2</kbd> is twice the whole drawing, <kbd>0.5X</kbd> half the view as it is), <kbd>L</kbd> and <kbd>R</kbd> **Left** and **Right** (the new view's lower-left or lower-right corner, then its height, a point or a value, Enter keeping the height it has), <kbd>D</kbd> **Dynamic** (the centre of a box shown at the view's size, then its size by a point, Enter keeping it) and <kbd>EN</kbd> **Entity** (click a drawn shape or an element: the view frames it). Left, Right and Dynamic do not work in a turned plan or on a sheet, where the command says so.

## Units

Lapin works in millimetres unless you choose otherwise. To change the units, open **Manage → Drafting standards → Project → Units**, or click **Units** in the status bar at the bottom of the window. You can choose millimetres, centimetres, metres, feet and inches, or inches. **Area rounding** on the same tab rounds room areas to 0.1, 0.5 or 1 m² ([Rooms](rooms.md#area-rounding)).

![Drafting standards, Project tab: the project's units](shots/standards-project.webp)

Every length follows this setting: the panels, the values you type while drawing, the command line and the dimensions. The model itself is kept in metres, so changing the units never changes your building. Levels and grid axes follow it too.

In millimetres, centimetres and metres, lengths are kept and shown to a tenth of a millimetre: a 12.5 mm board stays 12.5 mm (1.25 cm), and whole values are written without decimals. Feet and inches go to the nearest 1/16". Dimensions on drawings are rounded as their dimension style says.

**Typing feet and inches.** In feet and inches or inches you type a length the way it is written, with its fractions: `5'-6 1/2"`, `5' 6-1/2"`, `5'6.5"`, `6 1/2"`, `1/2"` or `9/16"`, in the panels, in the box at the cursor while you draw, on the command line and in the 3D tools. A number with no mark is in the project's unit: feet in feet and inches (`5 3/8` is 5 3/8 feet), inches in inches. Between the whole number and its fraction a space or a dash both work; on the command line, where Space runs what is typed, use the dash (`5-3/8`). A length may still name its own unit (`5 3/8in`, `240cm`), and sums such as `10 1/2+1/2` add up.

### Scales, areas and volumes in feet

In feet and inches or inches, the rest of the project follows too:

- **Scales** are written as architects and engineers write them in feet: **1/4" = 1'-0"** (which is 1:48), **1/8" = 1'-0"**, **3/16" = 1'-0"** and the rest from 1/16" to 3", and **1" = 10'-0"** to **1" = 100'-0"**. The view's scale picker offers these, and so do new views, callouts, title blocks (`{scale}`), view titles on sheets and scale bars, which measure in feet. A scale is kept as a number (1/4" = 1'-0" is 1:48), so the sheet and the PDF print exactly the scale you chose. A scale outside these is written 1:n, and you can always type one in either notation: `1/4"`, `1/4" = 1'-0"`, `1" = 20'` or `1:50`. Your own **Standard scales** may mix both.
- **Areas** are shown in square feet (ft²) and **volumes** in cubic feet (ft³): room stamps, the room schedule, the quantity takeoff, the Quantities in the properties panel, the measure tool and the areas of drawn shapes. **Area rounding** then rounds to 0.1, 0.5 or 1 ft².
- **Area unit** and **Volume unit**, on the same **Units** tab, override this when your office works otherwise: square metres in a project in feet, or **cubic yards (yd³)** for concrete. Left on **as the length unit**, they follow the units above.

The model, the quantities and the IFC file keep metres, square metres and cubic metres (IFC requires SI), so nothing is converted twice. A metric project shows exactly what it showed before. Field schedules can also show a column in ft, in, ft², yd², ac, ft³, yd³, gal or lb.

![Drafting standards, Project tab, in feet and inches: the area and volume units, the architectural scales](shots/standards-imperial.webp)

## Saving

**File → Save** (<kbd>Ctrl</kbd> <kbd>S</kbd>) writes a `.lapin` file. See [Files, versions and recovery](files.md).
