# UI consistency: one place for each thing

Forum topic 661 (Leo9idas, with ravk; 30.12.2026), with topics 571 (Properties panel) and 551 (viewport pattern) that it asks us to
take up again. Decisions 5140–5149 (proposed), built from 5150 (30.12.2026): U1, U2, U3, U4, U5 and U7 in that order, U6 (the Properties panel) by another hand. The user's answers are at the end.

## The problem

A command can be reached in many ways, and each way has its own rules:

- the ribbon (the library) and the Tool column (`ToolColumn.tsx`, decision 3763);
- the floating bar (`RibbonRail.tsx`, with *Suggest tools*, decisions 1471–1472, and the suggestions near the cursor);
- the Selection toolbar (`SelectionCard.tsx`, `.sel-mini-bar`, the `selectionToolbar` extra);
- the Modify bar (a drafting bar) and the right-click menu (`modifyMenu.ts`, `ContextMenu.tsx`), the pie menu (`PieMenu.tsx`), the
  Quad (Shift+F12), the Quick tools.

With the Selection toolbar and Suggest tools both on, Move, Copy and Rotate show twice, side by side. A new user cannot know which
of these to keep, and ravk's ask (a context menu as in Archicad or Revit) is the same problem seen from outside: they cannot see
what they can do with what they selected. The contextual ribbon tab exists as a platform feature (`Scope.tab`, `contextual` in
`platform/module.ts`, decision 3676) but only the edit scopes (Shell) use it.

In the viewport, plan, 3D and elevation put Zoom, Fit, the cube, messages and the Quick tools in different places. Each fix that
moves one button (decisions 4343, 4426: the Selection toolbar above Zoom above the floating line) makes room for the next
overlap. The Properties panel still grows a section per feature outside the wall's descriptor layout (decision 3881).

## Principles

1. **The ribbon is the library.** Everything is found there, at every stage; it is never replaced.
2. **A contextual Modify tab appears beside the other tabs** (after them, not instead of them) when something is selected, and
   goes when the selection is empty. It holds every command that applies to the selection, grouped (Move and copy; Shape and
   edit; Properties and type; Arrange and group; View and visibility; Delete), and what applies depends on the selection's class,
   view and mix. A command that does not apply is absent, not greyed, except where its absence would surprise (it then says why:
   `WhyLine`). The current tab is not switched by selecting (a click on the tab does it); an option may switch it, for users who
   want ravk's "toolbar becomes the context".
3. **One small toolbar by the object**, the helper (Archicad's pet palette, but editable): the Selection toolbar and Suggest tools
   merge into one. Fixed commands first, always in the same order, a divider, then the suggested ones (learned, local, as now);
   a command present in the first part is never suggested again. The user adds, removes and orders buttons and dividers (the
   floating bar's list already holds separators, named groups and tabs, decision 3719; the same list model).
4. **The right-click menu and the pie menu read the same command list as the Modify tab** (one function of class, view and
   selection → commands), so they cannot disagree with it.
5. **Fixed places for viewport controls, at the edges** (topic 551): top left the state card (mode, draw on, view, visibility) and
   Display, Scale, Underlay beside it; top right orientation (cube or key plan below); bottom right Zoom and Fit; bottom centre
   messages and tool hints; the Quick tools on a chosen edge, never over the drawing. The same in plan, section, elevation, 3D and
   sheets (where they apply). Nothing floats over the middle except what the user is drawing.
6. **One Properties panel**, two columns (names, values) with a resizable divider, drawn from the descriptor files (decision 3881,
   `docs/plan-properties-descriptors.md`), the same rows and value states everywhere; Compact Properties goes when the panel
   replaces it. Property ids are the ones Python and the commands use (Leo's point, answered in topic 571).
7. **Extend, never break.** Today's arrangement stays available as an interface style (View → Interface…) until the new one has
   been the default for a release; nothing is removed without a way back. All new strings in every language of `ui/src/i18n`.

## Stages

| Stage | What | Size |
|---|---|---|
| **U1** (built, decision 5150) | One command list per selection (`shell/selectionCommands.ts`, pure, tested): class, view, mix → ordered, grouped commands, built from the module tools' `appliesTo`/selection hints plus the Modify tools. `modifyMenu.ts`, the pie menu and the Quad read it. | M |
| **U2** (built, decision 5160) | The **Modify** contextual tab: `Scope`-independent contextual tab fed by U1, shown beside the tabs on selection (option to switch to it); groups as above; the module tools of the class (wall: Flip, Reverse, Wall types…, joins) appear in its own group. Guide page and scene. | M–L |
| **U3** (built, decision 5161; edited by right-click and the Interface row, no separate dialog) | The merged **selection toolbar**: fixed part + divider + suggested part; editing (add, remove, divider, reorder, reset) from its right-click and `QuickToolsDialog`-style dialog; the `selectionToolbar` and `suggestTools` options become one (migrated: either on means on); the suggestions near the cursor stay an option. | M |
| **U4** (built, decision 5162: the places named and guarded, the Quick tools edge left or right; Zoom and Fit at the top right came with E2's decision 5127; a top edge for the Quick tools is not built) | **Viewport pattern, step 1** (the quick part of topic 661): Zoom and Fit to the top right beside the percentage, Quick tools to a chosen edge (setting), a single `ViewportHud` slot map with named places so a control declares its place, not coordinates; a test that no two controls claim one place. | S–M |
| **U5** (built in part, decision 5163: Display in 3D and in plans, sections and elevations, White model and Hidden line in it, quality apart; the cube already had drag, corners and turn arrows; sheets, a state card per view kind and the quality/performance split of the dialog itself are left) | **Viewport pattern, step 2** (topic 551): the state card, Display (visual style, quality, X-ray, fog, sky as one menu; quality apart from the computer's performance), the same in plan and elevation; Hidden line and White model reachable from it; the cube with drag, corners and turn arrows. | L |
| **U6** | **Properties panel** (built 30.12.2026, decisions 5180–5183): two columns resizable (a divider stored in prefs, a narrow width stacks name above value); the descriptors' steps 3–4 (My properties and Arrange, door, window, roof, floor, an IFC tab). Compact Properties stays as an interface style until a release of both together (question 10). | L (mostly the existing plan) |
| **U7** (built, decision 5164: the old arrangement as one choice in View → Interface…, the Tool column and Compact Properties untouched and kept until after U6 plus a release; the videos are the user's to refilm) | Cleanup: the Tool column, left Quick tools and the old bars either folded into the above or left as styles; guide and videos updated; the scenes that name the old buttons. | S–M |

U1–U3 answer topic 661's section 3 and ravk; U4 is its 2.2–2.3 now; U5 and U6 are the larger asks it points back to.

## What is reused

`Scope.tab` and `contextual` (platform/module.ts); `modifyMenu.ts` (the Modify tools and `modifyToolsFor`); `app/toolSuggest.ts`
(local learning, `Forget what it learned`); the floating bar's list with separators, groups and tabs (3719) and its dialog;
`SelectionCard.tsx`; `ViewportHud.tsx`, `ViewZoom.tsx`, `ViewCube3D.tsx`; the dialog frame's rows; `shell/props/*` and the wall
descriptors; `WhyLine`; `idleHint.ts` for the hint place. The interface-style switch in `InterfaceDialog.tsx` carries the old
arrangement.

## Risks

- A Modify tab full of commands is only as good as the "applies to" data; commands without it would be missing or always shown.
  U1 starts by listing what each class offers and tests it against the ribbon so that nothing the ribbon offers for a class is
  absent from its Modify tab.
- Many ways to the same command was partly deliberate (different working styles). Removing them without the interface styles
  would hurt people used to them: hence principle 7.
- A tab that appears and disappears moves the ribbon's tab strip; it goes after the fixed tabs and has a stable width/animation
  rule so the others do not shift.
- Guide scenes drive buttons by name (`scripts/user-docs/scenes.mjs`); each stage updates them or the run fails.
- Large models: the Modify tab computes from the selection's class set, not per element (no per-element search).
- U5 touches the 3D view: `pnpm perf:guard` first.

## The user's answers (30.12.2026, "da, pornește U1–U7 cu recomandările")

All the recommendations below stand as the answers: 1 Modify is added to the Selection toolbar's role, not instead of it; 2 the Modify
tab is added, not switched to, with an off-by-default option "Go to Modify when I select"; 3 an inapplicable command is absent, with
the reason in `WhyLine` where its absence would surprise; 4 the merged toolbar's fixed commands are Move, Copy, Rotate, Mirror,
Delete, Properties, then a divider, all editable; 5 one option "Selection toolbar" with the sub-option "Suggest tools", saved settings
migrated (either on = on); 6 the Quick tools stay at the left by default with a top or right setting, never over the drawing; 7 U5
starts with 3D and plan, elevations and sections next, sheets last; 8 the Properties tabs keep their names; 10 the Tool column and
Compact Properties stay until after U6 plus one release, kept in the interface styles. The old arrangement stays available as an
interface style until the new one has been the default for a release.

## Open questions for the user (as asked)

1. **Does Modify replace the Selection toolbar's role, or live with it?** Recommend: both, with different jobs (the tab is the
   whole list, the toolbar a short helper), as Leon proposes.
2. **Select switches to Modify, or only adds it?** Recommend: only adds it (the tab appears, the current one stays); an option
   "Go to Modify when I select" for ravk's way, off by default.
3. **Absent or greyed for a command that does not apply?** Recommend: absent, with the tab's search/command palette finding
   anything with the reason in `WhyLine`.
4. **Merged toolbar: which commands are fixed?** Recommend: Move, Copy, Rotate, Mirror, Delete, Properties, then the divider; all
   editable; Suggest tools' learned part kept as is (local, never telemetry).
5. **Is the old Selection toolbar / Suggest tools option retired?** Recommend: one option "Selection toolbar" with a sub-option
   "Suggest tools"; the saved settings migrate (either on = on).
6. **Where do the Quick tools go?** Recommend: the left edge stays the default (the Tool column's place), with a setting for
   top or right and never over the drawing; Leon's 2.3 asks for better, so this follows his mockup unless you prefer otherwise.
7. **Viewport pattern: all views at once or plan first?** Recommend: U4 for all views now (small); U5 starting with 3D and plan,
   elevation and sections next, sheets last.
8. **The Properties tabs: rename to Design / Display / Data / 4D·5D / IFC?** Recommend: not yet (decision 3881 keeps today's
   tabs); revisit when three or more classes have layouts and the guide is redone once.
9. **Two columns: fixed 40/60 or user-resizable?** Recommend: resizable with the width remembered per panel, stacking under a
   minimum width.
10. **Retiring the Tool column and Compact Properties:** when? Recommend: only after U6 and one release of both together; the
    interface styles keep them for those who want them.
11. **Answer to the forum:** recommend a short reply to topic 661 once you approve the order U1→U4 first, saying Modify tab and the
    merged toolbar come next and the viewport pattern follows.
