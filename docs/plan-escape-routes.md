# Escape routes: travel distances, dead ends and exit widths

Forum topic 410 (Andras, 07.12.2026; Rychlas: "a very welcome addition"). Fire safety documentation asks storey and
building questions no single element answers: is the travel distance from the most remote point of every room to a
storey or final exit within the limit; are dead ends within theirs; do a storey's exits together give the clear width its
occupant load needs; does every room have a usable route at all. Proposed in decision 1672; nothing built yet.

## What exists to build on

- **Rooms** (`IfcSpace`, `docs/rooms.md`): their outline found from the walls, area, function, colour schemes; the room
  a door opens into (`RoomOpenings`, the door's swing side).
- **Area plans** (`docs/plan-area-plans.md`): areas by kind and storey, with totals — the place for occupant loads by area.
- **Doors**: the clear opening inside the frame (`Joinery.ClearOpening`, the `{clearWidth}` field), the door and window data
  layer (`FireRating`, extras), `Pset_DoorCommon` in IFC (which has `FireExit`).
- **Stairs**: flights, landings and their walking line, widths; the stairs section of the rule pack.
- **Rule packs** (`docs/plan-user-extensibility.md` §5.4, `docs/plan-national-packs.md`): a module's section of values the
  user owns (`IRuleSection`), checked by the **Check against rules** report (`IRuleCheck`: findings per element, clickable
  to select it). The accessibility section (`AccessibilityRuleSection`: least door clear width, corridor width, turning
  circle) is the nearest model: Lapin's own pack checks nothing until a pack's values say so.
- **Design checks** (analysis): pass / fail per element with colours in plan and 3D, a schedule of the results.

## The rules as data (the user's own, nothing normative shipped)

A new rule-pack section `egress`, every limit empty in Lapin's own pack (nothing checked until the user's pack fills it;
any example values marked indicative):

- per room function (or area kind): occupant density (m² per person) or a fixed count; the greatest travel distance with
  one way out and with more than one; the greatest dead-end length; an optional speed (m/s) and time so a limit can be
  given as time × speed (assisted evacuation, e.g. an operating theatre);
- exits: width per person (mm/person) for doors and for stairs, the least clear width of an exit door, of a stair;
  how stairs take the storeys they serve (all at once, or the largest storey, or two storeys, as the user's code says);
- how distance is measured: along the walking route (default), or straight line × a factor (some codes use the direct
  distance);
- whether sprinklers change the limits (a factor or a second set of limits).

## The model

- **Exits**: a door is a *storey exit* or a *final exit* (a flag on the door, written as `Pset_DoorCommon.FireExit` plus
  `Lapin_Egress.ExitKind`); a stair is *protected* (a flag on the stair, `Lapin_Egress`; reaching it ends the storey's travel
  distance); a room may be a *safe area* (a protected lobby, outside).
- **Occupant load**: per room, typed or worked out from its area and its function's density (derived on every ask, never
  stored), written as `Pset_SpaceOccupancyRequirements.OccupancyNumber`.
- **The route graph** (derived, never stored): nodes are rooms, doors, openings without a door, stair ends; edges are
  walks inside a room between its doors (and from any point of the room to them), through doors, and along a stair's walking
  line between storeys. Doors that do not count (a lift door, one marked not an escape door) are left out.

## The geometry

- Inside a room the walking distance between two points is the shortest path in its outline (walls and columns as
  obstacles): a visibility graph over the outline's reflex corners, offset by a clearance (e.g. 0.3 m) from walls, so a route
  does not hug them. Furniture is not an obstacle by default (an option later).
- The most remote point of a room: the outline sampled on a grid (e.g. 0.25 m, refined near the far corners) and each
  sample's walking distance to the nearest exit through the graph; the worst sample is the room's travel distance and the
  route drawn from it.
- Dead ends: walking from a point, the length until a place is reached from which two routes to exits are possible that
  share no door or corridor stretch (two node-disjoint paths in the graph); that length is the dead end.
- Stairs: their walking-line length (with the factor a code may give) joins storeys; a protected stair ends the
  storey's distance, an open one carries it on to the storey below.

## Stages

- **E1 — exits, occupant load, widths (no geometry).** The `egress` rule section; exit flags on doors and stairs (and a
  safe-area flag on rooms); occupant load per room (typed or from density); per storey: occupants against the sum of the
  clear widths of its exits, each exit door against the least width; stairs against the storeys they serve. Findings in
  Check against rules, clickable. Schedule **Escape capacities** per storey. IFC: FireExit, OccupancyNumber, `Lapin_Egress`.
- **E2 — reachability.** The route graph from rooms and doors; a room whose doors reach no exit is reported (red in plan).
- **E3 — travel distances and dead ends.** The geometry above; per room its travel distance, the exit it reaches, its
  dead end; pass / fail against the room function's limits; findings and a schedule **Escape routes** per room.
- **E4 — on the plan.** A view option (Visibility / Graphics → Analysis) draws each room's worst route as a line (green
  within the limit, amber dead end over its limit, red no route or over the limit) and the exits' symbols, drawn by the engine
  so sheets and the PDF show it; a legend.
- **E5 — across storeys.** Stair capacity from the storeys above (the pack's rule), discharge at the final exits, the
  travel distance carried down open stairs.
- **E6 — IFC round trip.** Results on `IfcSpace` in `Lapin_Egress` (travel distance, dead end, exit reached, status), exits
  and occupant loads in the standard sets; reading them back on import (the flags and loads; results are always worked out
  again).

## Open questions for the user

1. Which code to try it on first (the poster's, or the Romanian P118)? Recommended: write the section neutral and test
   with two packs (Romanian and the poster's) made as user packs, nothing normative shipped.
2. Straight-line or walking distance by default? Recommended: walking, with straight × factor as a pack option.
3. Clearance from walls for the routes (0.3 m)? Recommended: a pack value, 0.3 m by default.
4. E1 alone first (capacities, no geometry), as a quick win? Recommended: yes; E2–E4 follow as one piece of work.
5. Open (non-protected) stairs: does the distance run on to the storey below? Recommended: yes, per the pack.
