# Hosting: host-aware snaps, EQ, a Host category and one host system for every element: plan

Asked on the forum by Leo9idas: topic 413 (07.12.2026: host-aware snaps, Align & Distribute with EQ, a Host category in Properties with From / Distance / To per axis and formulas, generated dimensions that stay up to date) and topic 329, post 6 (07.12.2026: one Host property and relationship for every element, four hosting modes, Pick New Host / Detach, a deleted host leaves its elements free-standing). Decision 1662. File references in §1 are to `main` at e86c0f5af. **Built on 02.01.2027**, in the order §2 → H4 → H1 → H2 → H3 (Ionuț asked for the host system first, because the Parts editor's P5b places hosted parts: decisions 5380–5383, 5384–5387, 5388–5390); H5 is with the dimension chains. The live generated dimensions are planned with the other automatic-dimension work in `docs/plan-dimension-chains.md` (stage D4).

## 1. What exists (verified)

**Inside an element (void-hosted): doors, windows, openings.**
- A door or window fills an opening that voids its wall or roof (`IfcRelVoidsElement`, `IfcRelFillsElement`); its place is `along` the wall's axis and its sill.
- Placing: the insertion anchor (which edge of the opening is at the cursor) with the Midpoint, Divisions and Distance from an end snaps; typeable temporary dimensions to the wall's ends, the meeting walls' faces and the neighbouring openings (decision 511), on curved walls too.
- Properties: **Along the wall** with **Measured from** (wall start, meeting wall's face, its core face) and **Measured to** (opening start, centre, end) (`AlongField.tsx`; the two choices are per user, not stored on the element), **Sill measured from**, **Frame in the wall**. Length fields take sums (`1200+300`).
- Moved on its own, an opening slides along its wall, or moves into the wall it lands in (`HostedOpenings : IHostedPlacement`), which is Pick New Host by dragging.

**At an element (face-hosted): MEP devices** (decisions 1500–1506, 1530–1536, 07.12.2026, `Lapin.Mep/HostedDevices.cs`).
- A light, switch, outlet, sprinkler or detector sits on a wall face (`left`/`right`, `along`, `faceOffset`), under a false ceiling or slab, or on a slab, at `mount` from the room's finished floor or the level, to its centre or bottom; `x`/`y`/`elevation` are derived from the host after every command that changes it.
- Followers for move, turn, thicken, trim on the same line, reverse, split, copy, 3D lift; **a host deleted lets its devices go where they are** (free-standing), which is the fallback asked for.
- Properties: **Mounted on**, **Change side**, **Detach**, **Pick host**. IFC: `IfcRelConnectsElements` "Mounted on", read back on import.
- Layout aids (`DeviceLayouts`): devices along a wall face (a count spread evenly, or a spacing from a start) and lights in a room in rows × columns.

**Also wall-hosted:** balconies and sunshades (`wallId` + `along`, `HostedParts` on split).

**Align and distribute** (decision 1270, 06.12.2026, `ui/src/viewport/cad/arrange.tsx`): Modify → Align and distribute (ARRANGE, AD) brings a selection's boxes to the left, right, top or bottom of their common box, or their centres onto one line, or spreads them at equal gaps between edges (the outer two stay) or at a typed gap; one undo step. It works on boxes in the view, so it knows nothing of hosts: no Center on host, no clear span, no alignment of sills and heads in an elevation by their values, no alignment to a chosen element.

**Not there:** room-hosted elements (furniture and fixtures anchored to a room's edge, corner or centre); one Host category shared by every hosted kind; host snaps while *moving* a placed element; an EQ toggle; a stored "measured from" choice; kept formulas in host fields; furniture and equipment hosting (sanitary fixtures and furniture are placed against walls, not hosted).

## 2. One host relation

Every hostable element gets the same small set of keys, read by one platform service; each module keeps what it has and maps onto it.

| Mode | Elements | Stored | IFC |
|---|---|---|---|
| **Inside** (void-hosted) | doors, windows, openings, skylights | as today (`along`, sill, the opening) | `IfcRelVoidsElement` + `IfcRelFillsElement` (as today) |
| **At** (face-hosted) | MEP devices (as today), wall cabinets, mirrors, wall-hung sinks and WCs, grab bars, sconces | `host`, `hostFace`, `along`, `faceOffset`, `mount`, `mountFrom`, `mountAt` (the MEP keys, moved to the platform) | `IfcRelConnectsElements` "Mounted on" (as MEP today) |
| **Room** (spatial-hosted) | furniture, equipment, ceiling lights, room fixtures | `host` = the room, `anchor` (`centre`, a corner, an edge), `dx`/`dy` from it in the room's frame, `mount` | contained in the storey (as today); `IfcRelReferencedInSpatialStructure` to the `IfcSpace` |
| **Free** (level-hosted) | anything | `x`, `y`, `elevation` on the storey (as today) | contained in the storey |

- **A platform service** `IHosts` (in `Lapin.Platform`): for an element, its mode, host, and the host's frame (`along` axis, faces, height references: the wall's start/end and the meeting walls' faces as the openings' references already are, the room's outline, its finished floor and ceiling). The architecture module answers for walls, slabs, ceilings and rooms (the `HostFrames` API the MEP plan describes), so furniture uses it without depending on `mep`.
- **Followers**, once: the MEP ones (`HostedDeviceFollowers`) generalised to every At and Room element: carried with the host, re-measured on split and trim, **let go where they are when the host is deleted** (a problem listed: "Unhosted: was on W12"), undo restoring both.
- **Room hosting** is derived on every ask from the room's outline; a room deleted or redrawn leaves its elements free at their place; **Pick host** on a free element re-anchors it to the room it stands in, keeping its place.
- No upgrade is needed: an element without the keys is Free, as today.

**Built (decisions 5380–5383):** `Lapin.Platform/Hosts.cs` (`HostMode`, the keys, `IHostFrames`, `IHostedKind`, `HostedFollowers`, the commands `host.set`, `host.detach`, `host.flipSide`, `host.center`, `host.move` and the query `host.of`), architecture's `HostFrames.cs` (MEP's finding code moved there unchanged, MEP's keys now the platform's), the problem *Unhosted: was on W12* on the Why line with Pick host. A room-hosted element keeps its own place: its anchor and distances are derived on every ask (`host.of`), not stored. A module hosts its elements by registering an `IHostedKind` (furniture now; a Studio part instance at P5b).

## 3. Stages

### H1. Host-aware snaps and Center on host

- While placing *or moving* an element that has a host (Inside or At; Room uses the room's edges), the snaps come from the host: the host's middle, the **clear span**'s middle (between the faces of the walls meeting it, a T-junction splitting the span), its ends, its divisions, a distance from an end, the edges and centres of the neighbouring openings or devices, and the place that makes the gaps either side equal. The marker says why (`host: midpoint`, `host: clear span`, `host: equal gaps`).
- A **Host** snap in the SNAP menu and in the one-point override menu (on by default); drafting snaps are unchanged; F3 turns all snaps off as today.
- **Center on host** in the right-click menu and Modify: centres the selected hosted elements in their host's clear span (a choice: whole host), one undo step.
- **Built** (decisions 5384, 5385): `ui/src/viewport/cad/hostSnaps.ts` and `hostSnapSources.ts`, the Host snap mode (HOS), `host.center`. Left: room-hosted elements' boundary snaps (§4.4), curved walls.

### H2. EQ, align and distribute for hosted elements

- Selecting an opening or device shows the two temporary dimensions either side; an **EQ** toggle between them places it so they are equal (one-shot, nothing stored).
- Align and distribute gains host modes when the whole selection is hosted on one host or on hosts in line (a facade): **Space evenly** (equal gaps between edges, the default), **Distribute centres** (equal spacing between centres), **Align** sills, heads or centres to a common height, or to a picked reference element, in an elevation, a section or Properties; **Match offset** copies the first element's host-relative place (along from the same reference, sill) to the others. The existing box modes stay as they are.
- The same family for furniture along a wall and lights in a room as soon as they are hosted (H4).
- **Built** (decisions 5386, 5387): EQ on the temporary dimensions of doors, windows and openings; ARRANGE's host modes (SE, DC, AS, AH, AC, MO, CH) through `host.move`, `ui/src/viewport/cad/hostArrange.ts`. Left: hosts in line on a facade for Space evenly and Distribute centres; EQ for devices (no temporary dimensions yet).

### H3. The Host category in Properties

- One **Host** section for every hosted element, the same three parts per axis (AutoCAD Architecture's Anchor): **Along** (from: start, end, centre, meeting face, core face; distance; to: start, centre, end of the element), **Within** (from: a face, the centre of the wall width; distance; to: a face or the centre of the element: the present Frame in the wall), **Vertical** (from: bottom of the wall, finished floor, level, ceiling; distance; to: threshold, sill, head, centre), **Orientation** (rotation, flip), and the buttons **Pick host**, **Detach**, **Change side**. The existing fields (Along the wall, Sill measured from, Frame in the wall, Mounted on) move into it; nothing is lost.
- The "from" and "to" choices are **stored on the element** (`hostRef: {along: {from, to}, vertical: {from, to}}`), so the element keeps the reference it was placed with, and a move edits the distance from that reference. Elements without it read as today.
- **Formulas in the fields:** a typed `= host.length / 2` or `= (host.clearSpan - self.width) / 2` is evaluated once into a number (as sums are today). A **Keep formula** tick (fx marker on the field) stores it (`hostFormulas`) and re-evaluates it in the follow-up when the host changes, with the project's formula language (`ParamFormulas`); a formula that fails leaves the last value and shows a problem.
- **Built** (decisions 5388–5390): `Lapin.Platform/HostRefs.cs` (`host.setRef`, `host.place`, `host.setFormula`, the follow-up), the Host section's Along / Within / Vertical rows with fx for furniture and MEP devices (`ui/src/shell/HostRows.tsx`). Doors, windows and openings keep their own fields for now (the engine's references and formulas work for them).

### H4. Face and room hosting for furniture and equipment

- The platform keys of §2 for the `furniture` module (wall cabinets, mirrors, wall-hung sanitary fixtures: At; tables, beds, equipment, ceiling lights not on a ceiling: Room), with placement by a click on a face or in a room, the followers and the IFC relations above.
- **Built** (decisions 5382, 5383): `Lapin.Furniture/FurnitureHosting.cs`; Place furniture's **HOSTED** toggle; the Host row in Properties; kitchens stay unhosted; IFC as §5.1 recommended.

### H5. Live generated dimensions

In `docs/plan-dimension-chains.md`, stage D4 (a switch in Dimension rules, off by default; a value moved by hand survives).

## 4. The open points (Leo9idas's), with recommendations

1. **Equal gaps between edges, or between centres?** Gaps by default, centres as an option (his suggestion; it is also what Align and distribute does today).
2. **Clear span when a T-junction splits the wall?** Yes, clear span is the default reference for Center on host and the host midpoint snap; whole host is the choice beside it, and both snaps are offered.
3. **Which key suspends host snaps for a moment?** None new: the SNAP menu toggle, the one-point override (Ctrl/⌘ + right-click → no Host) and F3 for all snaps; a dedicated hold key only if testers ask, since the free keys are already used by drafting.
4. **Free-standing elements get no host snaps; room-hosted ones get the room's boundary.** Agreed.
5. **Dimension text moved by hand survives a live update.** Yes (D4).
6. **Formulas kept live?** Yes, as an option per field (Keep formula), off by default: evaluated once unless ticked. This follows the project's rule that whatever can be set by formula gets that way beside the coded one.

## 5. Questions for Ionuț

1. Room hosting in IFC: contained in the storey and referenced in the space (recommended, nothing changes for other tools reading the file), or contained in the space? **Answered (02.01.2027): the recommendation, built (decision 5383).**
2. Order: H1 + H2 first (they are interface work over what exists), then H3, then H4. Recommended. **Answered (02.01.2027): the host system first (§2 and H4), then H1, H2, H3, because the Parts editor's P5b needs it (decision 5380).**

## 6. Tests

H1: `hostSnaps.test.ts` (clear span on a T-junction, equal gaps with neighbours, a free element unaffected). H2: `arrange.test.ts` host modes (sills aligned, centres distributed, match offset). H3: engine tests that a stored reference survives a host's trim and a kept formula follows a lengthened wall; Properties tests. H4: `FurnitureHostTests` (carried, split, host deleted → free in place, IFC relations written and read). Guide: doors-windows, mep, furniture, drafting (snaps); scenes for the Host section and EQ.
