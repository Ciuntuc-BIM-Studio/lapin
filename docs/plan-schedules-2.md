# Schedules, second round (forum topic 121, benlungu's wishlist; proposed)

Status: **approved** 28.12.2026 (§3, decision 4880); S1 built (decision 4862). Source: forum topic 121, post 7 (28.12.2026): a prioritised wishlist of
schedule features, taken from daily BIM documentation and from what Revit users have asked for for years. The freeze he met (the
field choices in the schedule's properties becoming unselectable) is a bug, fixed apart (agent N, same round).

Where schedules live: field schedules `engine/src/Modules/Architecture/Lapin.Architecture/Schedules/FieldSchedule.cs`
(options, `Table`), the table editor `ui/src/viewport/ScheduleView.tsx`, the field editor
`ui/src/modules/architecture/FieldScheduleDialog.tsx`, sheets `SheetSchedule.cs`, user guide `docs/user/schedules.md`.

## 1. What the wishlist asks, against the code

| Wish | State | Where / what is there |
|---|---|---|
| Multi-level sort and grouping, ascending/descending | **exists** | Field schedule editor: **Group by**, **Sort by** (each ascending or descending). `docs/user/schedules.md`, "Schedules of any field". |
| Group footers with subtotals | **partial → built (S1)** | **Subtotals by** gave a totals line per value, but all after the last row. **Totals under each group** (S1) puts each under its rows. |
| Subtotals and grand totals inside formulas (percent of total, waste factor on a group sum) | **missing** | Column formulas are per element (`{= …}`, text and number functions exist in `Expressions.cs`); they cannot see a group's sum or the total. |
| Parameter filter with AND / OR, grouped | **exists** | Editor **Which elements**: rules, all or any, **Add a group** for nested AND/OR; operators is, contains, starts with, greater than, between, one of, has a value… |
| Hide columns on the sheet only | **missing** | A column is shown everywhere or removed. No per-column "hidden on sheet" flag. |
| Filter by sheet (only the elements seen in the views on that sheet) | **missing** | A schedule filters by its own rules; a duplicate with a storey rule is the workaround (`docs/user/schedules.md`, "Duplicate a schedule"). |
| Built-in schedules editable | **partial** | Field schedules (and the shipped templates, **From template…**) are fully editable and duplicable. The fixed ones (joinery cards, bar bending, formwork, estimate forms) are not; they are listed in the guide as staying as they are. |
| Direct editing of a cell writes the model | **partial** | Any cell can be typed over (kept on the schedule). In **Rooms** schedules a number, name, function, department, finish or height typed goes into the room; the sheet index writes number, title, discipline; a joinery row typed goes into the type. Other fields (Mark, Comments, Fire rating of any element, custom parameters) stay on the schedule. |
| Drag row height | **missing** | Rows grow to fit text (**Wrap text**); no manual height. |
| Multiline text in a cell | **partial** | Long text wraps; no explicit line break typed with Shift+Enter. |
| Copy/paste ranges, to and from Excel | **missing** | The editor's cells are single inputs, no range selection or paste. Export: CSV and XLSX. |
| Drag-to-fill with auto-increment (D01, D02…) | **missing** | |
| Bulk edit of several selected cells | **partial** | A merged cell typed writes every row it spans; no free multi-cell selection. |
| Freeze header rows and left columns | **missing** | |
| Merge and unmerge header cells, rotated headers | **partial** | Repeated *values* merge (**Merge repeated values**); header cells do not merge, and header text is not rotated. |
| Text and system parameters in formulas (concatenation, IF, UPPER, substrings, Family, Type, Level, Phase) | **exists** (to confirm by testing the tokens) | `{= …}` has `concat`, `text`, `upper`, `lower`, `trim`, `left`, `right`, `len`, `pad`, `if`; the field picker offers type, storey, phase, material. |
| Row-level conditional formatting | **missing** | No colour rules in schedules (Visibility/Graphics colours elements, not rows). |
| Automatic 2D previews in cells | **partial** | **Joinery** schedules draw each door and window type as a card with its drawing (interior view), always in step with the geometry. Other schedules have no picture column. |
| Highlight and zoom to the element from a row, and back | **missing** | |
| Split a long schedule across sheets, headings repeated | **partial** | A table longer than its frame goes on over more pages (the sheet says so; **place it on a new sheet** continues it); splitting by rule via duplicates. Heading repetition on each page to confirm. |
| Native Excel/CSV export, and re-import | **partial** | **CSV** and **XLSX** export (merged cells kept in XLSX). Re-import exists only for the 4D progress workbook; none for schedule data. |

## 2. Stages

By value and effort. Each is its own decision when taken; none starts before the user's answers (section 3), except S1.

- **S1 Group footers (built, decision 4862).** `subtotalsUnder` in the field schedule's options (the editor's **Totals under each group**, shown once a subtotal field is set): each subtotal line directly under the rows of its value, the grand total last; rows of a value are kept together in the order **Sort by** gives. Carried by templates, the engine's `FieldScheduleOptions`, tests in `ScheduleFooterTests`. Not yet: footers under *nested* groups (a storey line and a type line under it).
- **S2 Nested footers and group headings.** Subtotals by several fields give a footer at each level (storey, then type under it), and an optional heading row per group. Small, extends S1.
- **S3 Group sums in formulas.** Names for a group's sum, the schedule's total and the row's share, usable in a column's formula (`{= area / @total}`, `{= @groupSum * 1.1}`): worked out in the engine's `Table` after the buckets are made (two passes), never stored. Medium; the formula language gets two kinds of names.
- **S4 Hide on sheet only.** A per-column flag (eye-slash) kept in the column's options: shown greyed in the editor, left out of the sheet, PDF and DXF (and optionally of CSV/XLSX). Small to medium; touches `SheetSchedule.cs` and the layout.
- **S5 Editable built-in schedules.** Offer every fixed schedule as a field schedule made from a shipped template (the way the sunshade, gate and timber ones already are) and keep the old one beside it; first the ones users ask for (doors/windows lists without cards, rooms, wall types). Medium each; one decision per schedule.
- **S6 Filter by sheet.** A rule kind "the elements the views on sheet X show" (or "this sheet", for a schedule placed on one sheet): resolved by the engine from each view's visible element set (`VisibilityGraphics`), on every ask. Medium to large; the resolver cost per view has to be measured on a big model.
- **S7 Cell editing writes the model.** For fields that are one element's own parameter (Mark, Comments, a Pset property, a custom parameter): a cell typed in a one-element-per-row schedule goes into the element (one undo step each, as the rooms' cells do); a grouped row asks before writing many. Medium; needs a field → writer map.
- **S8 Spreadsheet habits in the editor.** Range selection, copy/paste to and from Excel (tab-separated text), fill-down with auto-increment, bulk typing into the selected cells, multiline cells (Shift+Enter), frozen headings and first columns, manual row height. Large (the editor's cells become a grid component); done in pieces: paste and fill first, freeze next.
- **S9 Presentation.** Row-level conditional formatting (a rule on a field, colour for the row, text rules included), merged and rotated headings. Medium.
- **S10 Pictures in cells.** A picture column for any one-element-per-row schedule (a window's elevation, a wall's section) drawn by the engine, scale-true, live. Large; the joinery cards' drawing code is the start.
- **S11 Row ↔ element links.** A selected row selects and zooms to its elements in open views, and the selection in a view marks its rows. Small to medium; a UI wiring over what a row's ids already carry.
- **S12 Re-import.** Read a CSV/XLSX exported from a schedule back (by the row's GlobalId column), show a preview of the changes, write them in one undo step (the Import preview used for libraries is the model for the dialog). Medium to large, after S7.

## 3. Questions for the user

Answered 28.12.2026: accepted recommendations (decision 4880).

1. Order: build S2 → S6 first (nested footers, group totals in formulas, hide on sheet only, editable built-ins, filter by sheet).
   S7 (direct cell editing) and S8 (Excel paste) come after, not in this round.
2. S5: doors and windows (without the cards), rooms and wall types first, as field schedule templates giving the same output as
   today's fixed ones. The old fixed schedules stay beside them unchanged (extend, never break).
3. S7 (later): typing into a grouped row writes every element behind it after a confirmation, in one undo step.
4. S3: `{= … }` with `@total` and `@group` names inside the formula columns, not separate computed rows.
5. S6: filter by what the sheet's views *show*, resolved by the one VisibilityGraphics resolver (the standing principle), cached
   per model revision so it stays cheap.
6. S10 (later): pictures first only for doors, windows, and wall and floor types.

The questions as they were asked:

1. Order: the wishlist puts footers, formulas on totals, hide-on-sheet, filter by sheet and editable built-ins first. Is that the order to build (S2–S6), or is direct editing (S7) and Excel paste (S8) more urgent?
2. S5: which fixed schedules should become editable field schedules first (doors and windows without the cards, rooms, wall types)? And do the old fixed versions stay beside them?
3. S7: when a grouped row is typed (several elements behind one cell), write all of them after a confirmation, or refuse and ask for the ungrouped list?
4. S3: is a `{= … }` with `@total` and `@group` names the right way, or should totals be separate computed rows?
5. S6: "filter by sheet" by what the views on the sheet *show* (visibility-resolved), or by what they *contain* (the plan's storey and crop)? The first is closer to Revit and more costly.
6. S10: acceptable to ship pictures first only for doors, windows and wall/floor types?
