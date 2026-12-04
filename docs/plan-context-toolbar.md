# The context toolbar: the tools a situation asks for, beside the cursor

Decision 1056 (forum topic 354, 03.12.2026). Proposed; nothing of it is built.

## 1. The request

Andras (an Archicad and BricsCAD user) asks for an optional floating toolbar that changes with the situation, as BricsCAD's **Quad** does: hover or select something and a small panel near the cursor offers what you most likely want to do with it. He suggests it could be combined with the drawing methods palette (decision 1021), and that it could learn: the most probable or most used tools for each situation first. The aim is less travelling between the ribbon's tabs and modules.

## 2. What Lapin has already

Several pieces of this exist, each doing one part of the job; none is selection-kind aware near the cursor.

| Piece | Where | What it does | What it lacks for this request |
|---|---|---|---|
| **Drawing methods palette** (decision 1021) | `ui/src/shell/MethodPalette.tsx`, `ui/src/platform/drawMethods.ts` | While a drawing tool is on, its methods as icons over the view; fixed (dragged, kept) or following the last point clicked; foldable; View → Drawing methods palette. | Only while a tool or command with methods runs; nothing for a selection. |
| **Selection toolbar** (Flow extra, `selectionToolbar`, on by default) | `ui/src/shell/SelectionCard.tsx`, `.sel-mini-bar` | Move, Copy, Rotate, Pick & create similar, Isolate, Hide, Delete for any editable selection. | Fixed in the view's bottom-right corner; the same seven actions for every kind of element. |
| **Right-click menu** | `ui/src/shell/ContextMenu.tsx`, `ui/src/shell/selectionMenu.ts`, each view's `openContextMenu` | Per selection: grips' corner items, draw order, symbol items, rooms, dimensions, groups, copy/move to storeys, Make drawing, Edit type, Edit sketch, history… | A list, opened by a click; text, not icons; long. Already the most complete "what applies to this" source. |
| **Radial pie menu** (Alt+Q) | `ui/src/shell/PieMenu.tsx` | Eight sectors at the cursor, two sets: something selected, or nothing. | Not per element kind; fixed contents. |
| **Quick tools** (1–9) | `ui/src/shell/ViewportHud.tsx`, `QuickToolsDialog.tsx` (decision 259) | Nine user-chosen slots per workspace, floating or docked. | Chosen by hand; the same whatever is selected. |
| **Commands… (Ctrl+K)** | `ui/src/shell/CommandPalette.tsx` | Every command, recent first (`lapin.palette.recent`, local). | A search box, not a toolbar; recency is global, not per situation. |
| **Ribbon** | `ui/src/shell/Ribbon.tsx` | Tools with `enabled` greyed by the selection. | No contextual tab appears for a selection (no "Modify | Walls" as in Revit). |
| **Grip menus** | `menu?` on a grip (`ui/src/platform/module.ts`) | Actions on one grip (a corner's fillet, an end's join). | Grip-level only. |

So Lapin already knows *what applies* to a selection (the right-click menu's builders, the ribbon's `enabled`), and already has the floating, placeable panel (the methods palette). The context toolbar joins the two and adds an order learned from use.

## 3. What it is

One floating panel, the **context toolbar**, that shows icons for the situation at hand:

- **A drawing tool or command is on**: its methods (the methods palette's contents, unchanged), then a few of the tool's own options when it has them (a wall's location line, a slab's type). The methods palette *is* this situation; it stays the same component and keeps its preference, so nothing users know today changes.
- **Something is selected**: the actions that apply to that kind of selection, as icons, most used first (§5).
- **Nothing is selected and no tool is on**: nothing, or (optional) the user's most used tools in this view kind; off by default, because an empty view should stay empty.

It never replaces the right-click menu, the ribbon or the selection toolbar; it is another face of the same actions, as the methods palette is another face of the command line's bar.

### 3.1 What a selection shows, by kind

The situation key is `(view kind, selection kind)`: view kind is plan, section/elevation, 3D, drawing/sheet; selection kind is the IFC class (or Lapin class) when the selection is one class, `mixed` otherwise, plus `draft` for drafted shapes and `annotation` for dimensions and tags. The candidate actions come from what exists, never a second list of rules:

| Selection | Candidates (examples, from existing commands) |
|---|---|
| Wall(s) | Move, Copy, Rotate, Mirror, Split element, Trim/Extend elements, Fillet (walls), Edit type, Change type, Add door, Add window, Join / Unjoin, Offset copy, Create similar |
| Floor / ceiling / roof | Edit sketch, Offset outline…, Make arc / Make straight (an edge), Add opening, Edit type, Copy to storeys… |
| Door / window | Flip hand, Flip side, Change type, Edit type, Move along wall |
| Room | Tag, Edit outline, Area plan, Finishes |
| Drafted shape(s) | Offset, Trim, Extend, Fillet, Chamfer, Join, Explode, Convert to elements |
| Dimension / tag | Edit text, Reset position, Add segment |
| Group / component | Edit group, Ungroup, Open component |
| Mixed | The common ones: Move, Copy, Rotate, Mirror, Isolate, Hide, Delete, Copy to storeys… |

The actions come from three registries that already exist, read in this order:

1. **Modules**: a new optional field on the module contract, `contextActions?: (sel: NodeDto[], view: ViewKind) => ContextAction[]`, each `{ id, label, icon, run, enabled? }`, where `id` is a ribbon tool id or a command name so it is counted and shown with its shortcut. A module that does not give it adds nothing.
2. **The right-click menu's builders** (`selectionItems()` and the views' own) adapted once to give `ContextAction`s with icons where the entry has one; an entry without an icon is left to the right-click menu.
3. **Ribbon tools** whose `enabled(selection)` says they apply, filtered to those marked `contextual: true` (so the toolbar never offers twenty tools because they are all technically enabled).

## 4. Where it stands (shared with the methods palette)

The palette already has the two placements users asked for in topic 352: **Fixed** (where it was dragged, kept per user) and **Follow** (beside the last point clicked). The context toolbar uses the same component and the same three preferences (`methodPaletteFollow`, `methodPaletteFolded`, `methodPalettePos`), renamed in the interface to *Context toolbar* once stage 1 lands, with the preference keys kept so nobody's choice is lost (extend, never break). For a selection, *Follow* means beside the selection's screen box (its top right corner, flipped at the window's edge by the palette's `besidePoint`), not under the cursor, so it does not cover what was just clicked. BricsCAD's hover mode (it appears when the cursor rests on an element, before any click) is offered as a third placement later (stage 4), because it costs a hover pick on every pause and can get in the way while drawing.

When both a selection and a tool are present (a tool that edits the selection, such as MOVE), the tool's methods win.

The selection toolbar in the corner stays as it is; once stage 2 lands, Preferences says which of the two a user wants (or both), and the context toolbar is off by default until the user turns it on (View → Context toolbar), as the methods palette was.

## 5. Most used first: learning, locally

- **What is counted**: each time an action is run from anywhere (the ribbon, a shortcut, the command line, the right-click menu, the context toolbar), one count for its id under the current situation key. The command dispatcher and the ribbon already pass through one place (`runCommand` / `startCommand`); a counter there sees every route.
- **Where it is kept**: in this browser/app only (`localStorage`, key `lapin.contextUse.v1`), per situation key, as `{ id: { n, last } }`; never sent anywhere, never in the project file, no telemetry. A private window or blocked storage just means the default order.
- **The order**: a score of frequency with a decay (a count halves after 30 days of not being used), so a habit that changes is followed within weeks; ties broken by the module's own order. The first *N* (default 8, a preference from 4 to 12) are shown; the rest are under a **More…** that opens the right-click menu's list.
- **Pinned**: a right-click on an icon offers **Pin here** (always shown first for this kind) and **Never show here**; pinned and hidden ones are kept with the counts.
- **Reset**: Preferences → Context toolbar → **Forget what I use** (all, or this situation only). The defaults (the module's order) come back.
- **Predictability**: the order is recomputed when the situation changes, never while the toolbar is shown, so an icon does not move under the cursor.

This is the "self-learning" Andras asks for, done the way Lapin's other personal settings are: local, private, resettable.

## 6. Stages

1. **One component**: the methods palette becomes the context toolbar's tool face (no visible change); `ContextAction` and `contextActions?` on the module contract; the situation key; the counter in `runCommand` / `startCommand` (counting only, nothing shown). Tests: the key for each selection kind; counts survive a reload and a blocked storage.
2. **Selection face**: candidates from the modules (architecture, structure, drafting, core first), the right-click builders and `contextual` ribbon tools; the default order; Fixed and Follow placement beside the selection; View → Context toolbar and Preferences. Guide page in `docs/user/interface.md` (and `ro/`), a scene with a wall and a drafted line selected.
3. **Most used first**: the decayed order, Pin here / Never show here, Forget what I use, the size *N*. Tests on the order (pure functions).
4. **Hover placement** (optional): the BricsCAD-like Quad that appears when the cursor rests on an element, with a delay preference; off by default.
5. **The other modules** (MEP, site, Studio, planning) give their `contextActions` as they come; extensions can too (the store's modules get the same field).

## 7. What it does not do

- It does not replace the ribbon, the right-click menu or the command line; every action in it is reachable without it.
- It does not send usage anywhere; there is no "learning" on a server and no shared model of users.
- It does not guess actions that have not been registered: an action appears only if a module, the right-click builders or a `contextual` ribbon tool offers it.

## 8. Open questions, with recommended answers

1. **One toolbar for methods and selection, or two?** Recommended: one component and one set of placement preferences (Andras's suggestion, and it keeps the screen calm); the tool's methods win while a tool is on.
2. **On by default?** Recommended: off, turned on from View → Context toolbar (as the methods palette started); the corner selection toolbar stays on by default until users have had a release to try both.
3. **Follow placement for a selection: beside the selection or beside the cursor?** Recommended: beside the selection's screen box, so it does not cover the element just clicked.
4. **Hover (BricsCAD Quad) mode?** Recommended: later (stage 4), opt-in, with a delay of 400 ms, never while a tool is drawing.
5. **How many icons before More…?** Recommended: 8, adjustable 4–12.
6. **Learning per project or per user?** Recommended: per user on this computer, all projects together; a project-specific habit is rare and would make the order jump between projects.
7. **Decay?** Recommended: a count halves after 30 days unused; no decay would freeze old habits, a faster one makes the order restless.
8. **Should ribbon tools be offered automatically when `enabled`?** Recommended: only those marked `contextual: true` by their module, so the toolbar stays short and chosen.

## 9. The requester's answer (forum topic 354, 03.12.2026)

Andras wants the basic tools of drafting, modelling and annotating, with a section of the last or most used tools, and learning that is aware of the situation:

- "in this situation you usually used this tool after what you are doing now" (the next tool after the current one);
- "if you select that element you usually do this" (per selected element kind);
- "if you select these kinds of elements, the most logical next step is that" (per selection mix).

So the first use shows a predefined set based on general BIM logic, and the set then becomes personal from use. This matches stages 1–3 above. It adds one input to §5: counts keyed by the previous command as well as by the selection kind (a first-order "what came next"), still local and resettable.
