# Escalators and moving walkways (GitHub issue #4)

Part of the open `transport` module (`engine/src/Modules/Transport/Lapin.Transport/Escalators.cs`,
`ui/src/modules/transport/escalator.ts`, `EscalatorSection.tsx`), beside the elevators (docs/plan-elevators.md). Decisions
1390–1391. Every size is indicative: the maker's data and EN 115-1 decide.

## The element

- `IfcTransportElement` with PredefinedType `ESCALATOR` or `MOVINGWALKWAY` (IFC4 and IFC 4.3), of an
  `IfcTransportElementType` per conveyor, width and inclination (`key` on the type; Escalator 1000, 30°). The class is the
  elevators'; `Escalators.Is` (the predefined type) tells them apart, and every elevator command, layout, schedule and set
  leaves them out (`TransportModule.IsLift`, `ElevatorLayout.Resolve` refuses them).
- Contained in its lower storey; `topStoreyId` the storey it climbs to (the next above when placed), else its own `rise`;
  a horizontal walkway has neither and its `length`.
- `at` the middle of its lower end on its storey's level, `rotation` the way it climbs (local +x). A mirror keeps it: it
  is the same either side of its length.
- Its own attributes (`EscalatorSpec`): `conveyor` (escalator, walkway; read-only), `inclination` (escalator 27.3–35°,
  walkway 0–12°), `stepWidth` / `palletWidth`, `flatSteps`, `speed`, `direction` (up, down), `balustrade` (glass, metal),
  `handrailHeight`, `trussDepth`, `pitDepth`, `rise`, `length`; `style` and `kind`. The elevators' fields hide on it and its
  own on elevators (`ShowIf` on `conveyor`).

## Layout (`EscalatorLayout`)

Along x: a landing plate (1.0 m), the flat steps (0.4 m each), the curve into the incline (0.6 m), the incline (the rise ÷
tan of the inclination), the same at the top: an escalator of 1000 mm, 30°, two flat steps and a rise of 4.5 m is
2 × 2.4 + 7.79 = 12.59 m long. The overall width is the step width + 0.6 m. Bodies, each closed: the truss under the
steps (its lower end in the pit, `pitDepth` under the floor; its depth `trussDepth`, vertical), the skirts and decks
beside the steps, the steps (a riser and a tread each on the incline) or the pallets (a band), the landing plates, the
balustrades (cut in plans) and the handrails.

## Floors

Each floor over its footprint opens over the span where its truss or pit goes into the floor, or where the floor would
leave the steps less than 2.30 m of headroom (`OpeningIn`, sampled every 5 cm): the lower floor for its pit, the upper one
from the headroom's line to the upper end. IfcOpeningElements of the slabs named "Escalator opening", keyed by
`elevatorId` like the elevators' and kept in step the same way (place, change, move, rotate, copy, a slab changed,
deletion, Shaft openings).

## Plans

- Its lower storey: the end, the sides, the steps' noses and the balustrades up to the plan's cut (1.20 m over the steps'
  line), a break line, the rest `overhead`, the arrow from a small circle to its head the way it travels.
- Its upper storey: from where the floor leaves the headroom to the upper end, seen, with its arrow.
- A storey between: its outline overhead. A horizontal walkway: all of it seen, the arrow its length.

## EN 115-1 (indicative)

`EscalatorSpec.Checks`: 35° only up to a rise of 6 m and 0.5 m/s; an escalator at 27.3°, 30° or 35°; three flat steps
above 0.5 m/s or a rise of 6 m (two otherwise); 0.75 m/s at most; an inclined walkway over 6° at 0.5 m/s at most.
`Capacity`: Annex H, Table H.1 (0.60 / 0.80 / 1.00 m at 0.50 / 0.65 / 0.75 m/s: 3600–8200 persons an hour), between rows
and beyond 1.00 m by the width.

## Quantities, schedule, IFC

`Lapin_EscalatorQuantities` (count, rise, overall and inclined length, width, footprint, steps). The Escalator schedule
(`escalators`, and its field template). IFC: `Pset_TransportElementCommon` (FireExit false); read back native.

## Open

- A configurator dialog with a preview like the elevators' (the Properties section draws the profile and sizes; the
  style list and the fields set everything), project styles of its own.
- Escalators in scissor or parallel pairs placed at once; a landing's comb and newel shapes, step demarcation lines.
- Traffic analysis (how many escalators for a flow).
