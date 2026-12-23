# Schedules: what they do, and what could come next

Asked on the forum, topic 121 "Schedule tables overhaul" (Rychlas, 16.11.2026; benlungu, 19.12.2026: "schedules are still too limited for real projects"). Rychlas listed six things: duplicate schedules, choose what they contain, sort by several fields, merge cells where a column repeats the same value (his right-hand table), filters with several rules, and splitting a schedule into smaller tables. Four already existed in field schedules; the other two were built on 23.12.2026 (decisions 4462–4464). The rest of this page compares Lapin's schedules with Revit's and Archicad's and ranks what Lapin still lacks. None of the ideas below is built; the user picks.

## What exists (23.12.2026)

Field schedules (`FieldSchedule.cs`, `FieldScheduleOptions`; guide `docs/user/schedules.md` → *Schedules of any field*):

| Rychlas's point | Where it is |
|---|---|
| 1. Duplicate | **Built 23.12.2026** (decision 4463): `architecture.duplicateSchedule {id, name?}`, the copy button on a schedule's row in the project browser and its right-click menu. Every kind of schedule. |
| 2. Choose what it contains | Columns of any field or formula, with heading, aggregate, unit, decimals, format, level format; own columns and rows; cells typed over. |
| 3. Sort by several fields | **Sort by**: a list of fields, each ascending or descending (up to 8); a column clicked in the table editor sorts by it. |
| 4. Merge repeated values | **Built 23.12.2026** (decision 4462): `merge` on a column, `mergeGroups` for the grouping columns. |
| 5. Filters with several rules | **Which elements**: kinds, types, storeys, materials, groups, phases, then rules on any field (is, contains, starts with, greater, between, one of, exists…), all or any, groups of rules inside. |
| 6. Smaller tables | A duplicate with a rule each (K1, K2, K1 and Alpha/Beta). Joinery schedules also have *tables* (parts) of their own. A schedule split into tables by a field is idea 5 below. |

Also there: group by several fields, subtotals by fields (after the rows), totals and count, every instance or grouped, parts as rows (plants, timber, steel, rebar), templates (`.lapinschedule`, shipped ones), charts, design options per schedule, text wrap, office field names (aliases), on sheets, PDF, DXF, CSV, XLSX.

## How the merge works (decision 4462)

- A column with `merge: true` (and the grouping columns with `mergeGroups: true`) writes a value repeated on consecutive rows once, in one cell spanning them, its text in the middle of their height and aligned as the column is.
- **Nested as an outline:** a column merges only inside the merged columns to its left. Apartment 1 of K1 and apartment 1 of K2 are two cells, as in Rychlas's table. A column that does not merge does not split the ones to its right (two rooms of different numbers can share one merged *Finish* cell). This is how Excel's outline and Revit's grouped headers read; the alternative (every column to the left splits a merge) was set aside because a per-row column such as *Room* would forbid any merge to its right.
- Runs follow the rows as shown: after the schedule's **Sort by** and after a column clicked in the table editor (`ScheduleGrids.Apply` sorts, then `EditableGrid.Spans` merges), and on the text shown, so a value typed over the model's merges as it reads.
- A totals line, a subtotals line, a row of the schedule's own and a group's heading break every merge. An empty cell is never a merged cell, but a run of empty cells is one group for the columns to its right.
- One computation for every output: `ScheduleMerge.Spans` on the editable grid. The table editor gets them as `grid.merges` (`rowSpan`, a text typed into a merged cell goes into every row it spans: `scheduleCell {entries}`, one step); the sheet, the PDF and the DXF draw the engine's table (`ScheduleLayout.Table(…, spans)`: the text once, no row line across the merged cell); the XLSX writes `<mergeCells>` with the value in the first cell, vertically centred (`XlsxWriter.Write(…, merges)`); the CSV keeps the value on every row, as data.
- Stored as two flags in the schedule's `fields`; a schedule made before has neither and draws as before (no project upgrade). Templates carry them.

## Ideas Lapin lacks, ranked

Value is for real projects (documentation sets, quantity work, coordination); effort is S (a day or so), M (a few days), L (a week or more). Ranked by value over effort.

| # | Idea | Seen in | What Lapin has today | Value | Effort |
|---|---|---|---|---|---|
| 1 | **Select and show a row's elements**: click a row (or a merged cell) to select its elements in the model, zoom to them, or isolate them in a view; the elements selected in a view lit in the table. | Revit *Highlight in model*, Archicad Interactive Schedule (select and zoom) | Rows keep their element ids (`ScheduleGrid.Keys`), grouped rows their bucket's ids internally; nothing in the interface uses them. | High | S |
| 2 | **Group headers and footers inline**: a heading row before each group (its value, spanning the table) and a footer after it (title, count, totals), a blank line between groups, chosen per sort or grouping field. Subtotals today all come after the rows. | Revit *Sorting/Grouping*: header, footer, blank line, grand totals | Subtotals by fields (after the rows), the sheet index's heading rows (`HeadingKey`), now merged cells. | High | S–M |
| 3 | **Split a long table on the sheet**: a schedule taller than the sheet continues in a second column (or on the next sheet) with its header repeated, the split at a height or a row the user chooses. | Revit *Split schedule table* | Pages continue under "(continued)" on new pages; one table is never split into side-by-side segments. | High | M |
| 4 | **Edit the model from the table**: a value typed in a field schedule's cell writes the element's parameter (name, mark, own parameters, a property of a native element), all the elements of a grouped row at once, one undo step; read-only fields (quantities, references) say so. | Revit (every schedule edits its elements), Archicad Interactive Schedule | `IScheduleSource.Write` exists (the room schedule writes names and numbers); a field schedule keeps typed text on the schedule only. | High | M |
| 5 | **Tables by a field in one schedule**: one table per storey (or per apartment, per phase), each under its own title, placed together or one per sheet. | Archicad schedules by storey; Rychlas's point 6 | Duplicates with a rule each (built); joinery schedules' own tables. | High | M |
| 6 | **Column appearance**: width fixed or automatic, horizontal alignment, a column hidden but still sorting or filtering, headings grouped over several columns, title and headers shown or not, header text vertical. | Revit *Appearance* and *Formatting* (hidden, group headers, alignment) | Widths from the text (`TextMeasure`), numbers right, texts left, wrap on or off. | Medium | S–M |
| 7 | **Conditional formatting**: a cell's background or text colour when its value meets a rule (area under a minimum, fire rating missing), on sheets and in the PDF. | Revit *Conditional formatting* | Rules exist for filters (`ElementFilter`); nothing colours a cell. | Medium | M |
| 8 | **Formulas on totals and percentages**: a column as a share of the total (% of the area), a running total, a formula over a group's sums (`=sum(Area) / sum(Volume)`). | Revit *Calculated value* with *Percentage* | Formulas per element (`ParamFormulas`); aggregates per column (sum, average…). | Medium | M |
| 9 | **Pictures in cells**: a type's plan symbol, elevation or 3D preview, or an image parameter, in a column (furniture, equipment, joinery lists). | Archicad Interactive Schedule (preview pictures), Revit image parameters | Joinery cards draw each type (interior, exterior, plan, section); field schedules are text only. | Medium | M–L |
| 10 | **Key schedules**: a table of keys (a room finish style: floor, walls, ceiling, skirting) that elements take by one parameter, the key's values then read as the element's fields. | Revit *Key schedules* | Types carry shared values; field names (aliases); nothing assigns a set of values by one key. | Medium | L |
| 11 | **Elements of linked projects**: a schedule that lists the elements of linked projects too, with the link as a field. | Revit *Include elements in links* | Links show in views (`docs/links.md`); schedules list the host project's elements. | Medium | M |
| 12 | **Embedded schedules**: under each row, the elements related to it (a room's doors and windows, a wall type's walls). | Revit *Embedded schedule* (rooms, spaces) | Rooms know their boundaries and openings; schedules are one level. | Medium | L |
| 13 | **XLSX round trip**: values edited in the exported workbook read back into the elements, matched by a hidden id column. | Revit add-ins, Archicad's *Properties to Excel* | XLSX and CSV export; no import. Needs idea 4 first. | Medium | M–L |

Proposed order if the user wants them: 1 and 2 together (one release), then 4, then 3 and 5, then 6–8 as one *appearance* release; 9–13 when asked again.

## Decisions

Built (23.12.2026): 4462 (merged values, the nesting rule), 4463 (duplicating a schedule), 4464 (the merges in the editor, sheets, PDF, DXF, XLSX; the CSV keeps every value). Proposed: 4465–4477, one per idea above, in its order.
