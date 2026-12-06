---
title: Escalators and moving walkways
order: 44
summary: Escalators and moving walkways between two storeys or along a length, from six styles with indicative sizes after EN 115-1, with their truss, pit, steps or pallets, balustrades and handrails, the openings in the floors, plan symbols with the direction arrow, a schedule and IFC.
---

## Placing one

**Architecture → Escalator** (<kbd>EK</kbd>) takes two clicks in a plan: the escalator's lower end, then the way it climbs. It rises from the plan's storey to the storey above; its length follows from the rise and its inclination, whatever the distance between the clicks. A horizontal moving walkway is as long as the two clicks are apart.

While the tool is on, the command line's bar and the properties panel show **the style** it puts down:

| Style | Width | Inclination | Use |
|---|---|---|---|
| Escalator 1000, 30° | 1000 mm steps | 30° | two persons a step: shops, stations, airports |
| Escalator 800, 30° | 800 mm steps | 30° | offices, smaller shops |
| Escalator 600, 30° | 600 mm steps | 30° | where little room is left |
| Escalator 1000, 35° | 1000 mm steps | 35° | steeper and shorter, up to a rise of 6 m |
| Moving walkway 1000, horizontal | 1000 mm pallets | 0° | airports and long corridors |
| Inclined walkway 1000, 12° | 1000 mm pallets | 12° | trolleys between two floors |

Every size is **indicative**: the maker's data and EN 115-1 decide.

## Its parts

An escalator is built from its lower end: a landing plate (1 m), its flat steps (0.4 m each, two by default), the curve into the incline, the incline itself (the rise divided by the tangent of its inclination), and the same at the top. Under the steps runs its truss, its lower end in a pit under the floor; beside the steps the skirts and decks, then the balustrades (glass or metal) with their handrails. A moving walkway has pallets without steps.

![An escalator in 3D, climbing to the first floor through its opening](shots/escalator-3d.webp)

The floors open for it by themselves: the lower floor for its pit, the upper floor where it would leave the steps less than 2.30 m of headroom. When you move, turn, copy or change it, the openings follow; a floor drawn after it opens with **Floor openings** in its properties (or **Architecture → Shaft openings**).

## In the drawings

![An escalator in the plan of its lower storey: the steps up to the cut, the break line, the rest overhead, the arrow](shots/escalator-plan.webp)

The plan of its lower storey draws the steps up to the plan's cut, a break line, the rest of it overhead, and the arrow the way it travels (from a small circle at its tail). The plan of the storey above draws the part seen through the floor's opening, down to the upper landing, with its arrow. Sections and elevations draw its body: the truss, the steps, the balustrades and the handrails.

![The same escalator in the plan of the storey above](shots/escalator-plan-upper.webp)

## Its properties, schedule and IFC

![An escalator's properties: its style, storeys, profile and sizes](shots/escalator-properties.webp)

Select it to change its style, its lower storey and the storey it climbs to (or **None: its own rise**, with the rise typed in its fields). Its profile along its length is drawn above its sizes: the rise, the overall length and width, the inclination, the step or pallet width, the capacity in persons an hour (EN 115-1's table, indicative) and the steps on the incline. What EN 115-1 asks is said under it: 35° only up to a rise of 6 m and 0.5 m/s, three flat steps above 0.5 m/s or a rise of 6 m, 0.75 m/s at most, an inclined walkway over 6° at 0.5 m/s at most.

Its fields follow: inclination, step or pallet width, flat steps at each landing, direction (up or down), balustrade, handrail height, truss depth, pit depth, a rise of its own, a horizontal walkway's length, and its speed. Drag its lower end's grip to move it and the grip along it to turn it.

**Architecture → Escalator schedule** lists each escalator and walkway with its kind, width, inclination, rise, length, speed, capacity and storeys.

Each has a type made from its kind, width and inclination (Escalator 1000, 30°), shared by those alike, so a price article put on the type prices them all. In IFC it is an **IfcTransportElement** with the predefined type **ESCALATOR** or **MOVINGWALKWAY**, of an **IfcTransportElementType**, with **Pset_TransportElementCommon**; the floors' openings are IfcOpeningElements of the slabs. Lapin reads its own file back as a native escalator.
