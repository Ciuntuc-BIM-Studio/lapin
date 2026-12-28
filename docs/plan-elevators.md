# Elevators (testers' reports #54 and #97)

The open `transport` module (`engine/src/Modules/Transport/Lapin.Transport`, `ui/src/modules/transport`), in the `lapin`
edition, requires `core` and `architecture`. Its tools sit in Architecture → Elevators.

## The element

- `IfcTransportElement`, PredefinedType `ELEVATOR` (IFC4's and IFC 4.3's `IfcTransportElementTypeEnum`), of an
  `IfcTransportElementType` made per kind, rated load and car (`key` on the type), shared by elevators alike; a type no
  elevator uses and that carries no `articles` goes.
- Contained in its lowest stop's storey; `topStoreyId` its highest stop; `unserved` the storeys between it passes
  without stopping (the lowest and highest are always served).
- `at` the middle of the shaft's clear footprint, `rotation` with its doors on its local −y.
- Its own attributes, every one written out (so `ShowIf` reads them): `drive` (traction, mrl, hydraulic, home), `load`,
  `persons`, `speed`, `cabinWidth/Depth/Height`, `glass`, `entrances` (front, through), `doorWidth/Height`,
  `doorOpening` (centre, side), `doorPanels`, `counterweight` (left, right, back; a hydraulic lift's `jackSide`),
  `accessible` (none, type1–3), `pit`, `headroom`, `machineRoom` (top, beside, none), `shaftWallTypeId` or
  `shaftThickness`, `shaftGlass`, `fireFighting`, `fireExit`; `style` and `kind`.

## Layout (`ElevatorLayout`)

The shaft's clear size is the car with its drive's clearances, after makers' published shafts (decisions 4900–4902,
indicative): across, the car with 150 mm at its plain side and 350 mm in the counterweight's or jack's zone (a home lift
70 + 330), widened when the landing doors need more wall to slide along (a centre door 2 × its width + 150 mm, a side door
its width × (1 + 1/panels) + 250 mm, a home lift's + 100 mm); in depth, the door zone in front, the car, and 110 mm behind
(a home lift 80 mm; the counterweight's zone when it is behind), a through car the door zone at both ends; rounded up to
10 mm. That is the derived shaft: `shaftWidth` and `shaftDepth` (in-app report #389,
decisions 4843–4846) give the shaft a clear size of its own (a maker's), none stored meaning the derived one. The car stands
at its landing doors for every drive: its clear front is the door zone (`ElevatorSpec.DoorZone`: the landing door's inset
and panels, a 30 mm sill gap, the car door's panels stacked towards it, the car's wall) from the shaft's front, and the depth
left is behind it. A shaft the car does not fit in with its walls and doors is refused; one under the derived size warns
(`ElevatorLayout.ShaftChecks`). Pit under the lowest stop and headroom over the
highest default to the drive and speed (`SuggestedPit`, `SuggestedHeadroom`) and follow a change of either until typed.
Parts: the shaft (pit floor, walls with the landings' openings, cap; cut in plans: `GeometryPart.CutInPlan`), the
machine room (on the cap, or a hydraulic lift's power unit room beside the shaft at the bottom), the car at the lowest
stop (glass sides and back when panoramic), car doors, landing doors, counterweight or jack.

## EN 81

`En81`: Table 6 of EN 81-20 (rated load → largest available car area, linear between rows, 0.16 m² per 100 kg above
2500 kg), Table 8 (persons → least area, 0.115 m² each above 20), persons = load / 75 kg within the area; EN 81-70's
type 1 (1000 × 1250, door 800), type 2 (1100 × 1400, door 800), type 3 (2000 × 1400, door 900). `ElevatorSpec.Checks`
says what does not comply; the catalogue's styles all comply. Where a report's size needs a larger load than it gave
(450 kg in 1100 × 1400; 800 kg in 1350 × 1600; 1400 × 2400 or 1500 × 2300 for 1275 kg), the style takes EN 81's size
for the load and says so in its description.

## The platform

- `IStoreySpans`: an element on several storeys drawn by each plan it reaches, with that storey's symbols.
- `IIfcElementSets`: standard sets a module answers in IFC4 and 4.3 (`Pset_TransportElementCommon` merged into the
  common set, `Pset_TransportElementElevator` its own); `StandardPsets` knows both.
- The floors' openings are `IfcOpeningElement`s of the slabs (`elevatorId`, `contour` the shaft's outer footprint), kept in
  step on place, configure, Properties, move/rotate/copy (`ITransformFollowers`), a slab changed, and deletion; a floor
  drawn after the elevator opens with `transport.syncOpenings` (Architecture → Shaft openings).

## Circular vacuum lifts (tester's report #149)

A pneumatic vacuum lift for houses is the drive `vacuum` of the same element (`VacuumLift.cs`, a part of
`ElevatorLayout`), placed by the same tool and configured in the same configurator, its preview made by the same code
as its bodies. Three catalogue styles in the group Vacuum: one person (tube Ø 750, 160 kg), two persons (Ø 933, 205 kg),
a wheelchair (Ø 1300, 240 kg, a swing door); all values indicative (the maker's data and EN 81-41 decide).

- Its own attributes (`ElevatorStyles.VacuumFields`, dropped when the drive changes): `tubeDiameter` (presets 750, 933,
  1300 mm), `cabinDiameter` (the tube less 120 mm, following the tube until typed; at most 80 mm under it),
  `tubeMaterial` (polycarbonate, glass), `columns`, `columnSize`, `ringBeamHeight`, `headUnitHeight`, `baseRingHeight`,
  `doorKind` (sliding, swing, none), `doorAngle` (0° the front, 90° the right), `doorFrame`, `cabinDoor` (sliding, none),
  `frameColor`, `tubeColor`, `cabinColor`; `doorAngles` {storeyId: angle} turns a landing's door its own way. A mirror
  turns the angles the other way round. `cabinWidth`/`cabinDepth` are written as the cabin's diameter (the schedule and
  Pset_TransportElementElevator's clear size read them).
- Layout: `Wi` = `Di` the tube, `T` the floors' openings' margin round it (the ring beam, 60 mm, or the columns when
  wider), `Tc` the head unit; no pit; the tube rises the cabin's height and 250 mm over the top stop, the head unit on
  that. The floors from the lowest's (excluded) up to the head unit's top open in circles by `Chords`.
- Bodies, every one a closed prism: the tube in bands between the landings' sills and heads, whole or an arc round the
  open door; the frame (base ring, a ring beam in each floor above, the columns: two flank the lowest door, the others
  evenly round, one in another landing's door left out and said; each door's frame); the head unit; the cabin at the
  lowest stop (floor, roof, clear walls open towards the lowest door) and its curved sliding door; the landing doors (a
  curved sliding panel outside the frame, or a swing leaf in the tube's line).
- Plan: the tube and columns cut, the cabin's circle with the lift's cross, a sliding door's panel and dashed slide, a
  swing door's open leaf and swing, the cabin door's panel and slide.
- Checks: a door wider than 0.9 of the tube or higher than the cabin, over 0.15 m/s, 250 kg, 15 m or five stops, columns
  left out, a head unit rising above the next floor (which it then opens).

## A shaft's plan representation, by standard (forum topic 421, item 11; proposed, decision 1763)

Today a plan draws the lift's own symbols (`ElevatorLayout.PlanOn`): the car with its diagonal cross, the counterweight,
a hydraulic jack's circle, the landing and car doors; the shaft walls are cut as walls. Offices draw a shaft differently:
one diagonal or two across the whole shaft (DIN 1356 and most European offices), a cross only on storeys the car does not
stop at, the shaft hatched or filled, a note (`LIFT 630 kg / 8 pers.`) in the shaft. Proposed, after the extensibility rule
(docs/plan-user-extensibility.md): a project setting `shaftPlan` in Drafting standards with built-in presets (Lapin's of
today, the default and unchanged output; DIN 1356; a single diagonal; none), each a short list of what is drawn (the car's
cross, the shaft's cross, the counterweight, the doors, a fill by material key, a text with `{…}` tokens of the lift), and
a user's own saved symbol drawn in the shaft's box instead, as a door's symbols can be. A bare shaft without a lift (a
service or smoke shaft through the floors) is a separate element: today an opening drawn floor by floor; a `Shaft`
spanning storeys that opens every floor it crosses as a lift's shaft does is not built.

## Open

- A floor drawn after an elevator is not opened by itself: Architecture → Shaft openings opens it, and says how many
  openings it made or closed (forum topic 421).
- Escalators and moving walkways: built, docs/plan-escalators.md (the same class, ESCALATOR and MOVINGWALKWAY).
- Car and landing door finishes, guide rails, buffers, a machine room larger than the shaft.
- Traffic analysis (handling capacity, interval) to choose how many elevators.
