---
title: MEP systems
order: 57
summary: Draw heating, water, drainage, electrical, ventilation, gas and fuel oil systems as schematics on the plan, with sources, endpoints and the runs between them, the gas supply in the street, and export them as an IFC network.
---

The **MEP** tab draws the building's services the way an engineer sketches them: a system per service, its **source** (a boiler, a water meter, a stack, a consumer unit, a fan), its **endpoints** (radiators, basins, WCs, outlets, lights, diffusers) and the **runs** between them. Every node is a real IFC element with its ports; every run is a pipe, duct or cable segment; the connections hold when you move things.

![The MEP tab](shots/ribbon-mep.webp)

## A system in one click

The MEP tab gathers its tools in three groups: **System** (**New system** ▾ with the services, **Edit system**, **Systems…**, **MEP plan**, **Open ports**, **Tag system** and the **Schedules** ▾), **Runs** (**Run**, **Place node**, the run edits, **Close the loop** and the **Street** ▾) and **Carriers and fans** (**Cable tray**, the **Fans** ▾, **Lay in carrier**, **Duct to outlet**, **Fan types**). A button with ▾ opens its list; each tool keeps its letters, and **Commands…** and **My tools** find it as before.

Under **New system**, choose the service (**Heating**, **Water**, **Hot water**, **Drainage**, **Electrical**, **Ventilation**) and click in the plan. Lapin places the whole system: the source where you clicked, a first endpoint a few metres away, and the run between them. The system opens for editing.

![A heating system on the ground floor plan: the boiler, two radiators under the windows and the runs between them](shots/mep-plan.webp)

In the edit mode everything that is not the system is faded, and only the system's nodes and runs can be picked. Drag the source and the endpoint where they go: their run follows. Add endpoints with **+ Radiator**, **+ Wash basin**… in the properties panel, or with **Nodes → Place node**, which puts down any role you choose in the command line's bar (heating, plumbing, electrical, air, fittings, gas, fuel oil, fire alarm, fire hydrants; each role keeps its own letters, such as <kbd>RA</kbd> for a radiator): each new endpoint joins the system by a run of its own, from the nearest free port of the source, or from the nearest run (a tee). An outlet or a light is looped on from the nearest one of its kind already wired (or from the consumer unit or a switch, whichever is nearer), never by a tee: an electrical box takes several cables. **Done** (or <kbd>Esc</kbd>) leaves the edit mode and tells you how many bends and tees the system makes and what is still open. **Edit system** (<kbd>ES</kbd>) opens it again.

## Runs

**Run** (<kbd>RN</kbd>) draws a run point by point; press <kbd>Enter</kbd> to finish. An end that lands on a port that can take it connects to it; an end that lands on a run of the same system branches off it. Where two ports of a node are about as near (a switch's *in* and *out*), the run takes the node's first available port the right way: a run leaving a node takes a port that gives out, a run arriving takes one that takes in.

### Ports first

While **Run** is on, the ports come first. Bring the cursor near a port that can take one more run (of the run's service, in any system) and it snaps there before any wall, edge or face, with a round marker and the node's and port's names beside it (**503 1 · top**). In a 3D view a port is taken even where a wall stands in front of it, so a box set in a wall is reached from either side, and a box's **top** and **bottom** ports, one above the other, are told apart by where you click. An end placed on a port goes onto that port. Dragging a run's end grip onto a port (within 15 cm) connects it there, one undo step; hold <kbd>Shift</kbd> to drag it freely.

**Port names** (Runs group) writes every port's name beside it in the 3D views, so you see which port is which before you draw; press it again to hide them. The choice is kept on this computer.

![Run on: the cursor by a flush box in the wall snaps to its port, named](shots/mep-port-snap.webp)

![Port names on: each box's ports named in 3D](shots/mep-port-names-3d.webp)

### Several runs on one node

A pipe or duct port takes one run: a branch is a tee. An **electrical** port (a consumer unit's, an outlet's, a light's, a switch's) takes **several runs**, as a box takes several conduits through its knock-outs: draw the feed into an outlet, then the next run out of the same outlet to the next one, and the outlets are looped on one after the other with no tee. A consumer unit's *out* takes every circuit leaving it. In the properties panel such a port is marked ⧉ and says how many runs are on it (**connected ×3**). A fire alarm loop stays one run in and one out of each device.

### Drawing in height

A run lies on a plane of its system: the floor, the ceiling or the wall, each at the elevation **Systems…** sets for it (by default 0.20 m, 2.40 m and 1.10 m above the level). While you draw, the box beside the cursor shows the length and angle of the leg and, after them, the plane and its elevation (**ceiling +2400**); on a level that is not at the project's zero it also shows the elevation from zero (**±0 +5400**). The command line's bar sets the plane a new run starts on (**as the system**, **floor**, **ceiling**, **wall**, or an **elevation** you type).

Once the first point is placed, press a key to change the plane of the leg you are drawing:

| Key | The leg from the last point |
|---|---|
| <kbd>F</kbd> | on the floor |
| <kbd>C</kbd> | on the ceiling |
| <kbd>W</kbd> | on the wall |
| <kbd>E</kbd> | at an elevation you type, then <kbd>Enter</kbd> (<kbd>Esc</kbd> drops it) |

These letters are the tool's options while it draws, as a command's options are: they do not start another tool then (before the first point they are the usual shortcuts). After a typed length, a unit's letter stays the unit's: 2400c is 2400 cm.

When the plane changes after some legs are drawn, the run rises or drops at the last point you placed: a vertical leg there, with a bend at each end. The box shows the step (**↑ +2200**). It is still one run, made in one undo step, and the plan marks the place with the rise / drop sign: a ring with a dot where the run goes up, a cross where it goes down. **Redraw path** takes the same keys for the new path.

![Drawing a run: after the second point C takes the next leg to the ceiling; the box shows the plane, its elevation and the rise](shots/mep-run-heights.webp)

![The same run in 3D: on the floor, straight up at the corner, on along the ceiling](shots/mep-run-rise-3d.webp)

A run's legs are kept square to the plan's axes unless its material has laying rules (with MEP Pro: copper at 45° steps, PVC turning 45° at most). Turn off **Ortho** in the bar to draw at any angle. A length or an angle typed in the box is taken as typed, as it is for walls.

A run lies in its plane (floor, ceiling, wall) or at its elevation and goes up or down to a port at each end. Tick **Port to port** in the bar to draw it **straight from port to port** instead: its ends go onto their ports as they are and its height goes evenly from one port to the other, with no drop to its plane, so two boxes in a wall at the same height are joined by one level conduit (turn off **Ortho** too for a slanting one). A run already drawn changes the same way with **Straight from port to port** in its properties.

### Open ends

**Connect** joins a run's end to a node or to another run; **Disconnect** frees it. On a node, Connect takes its first available port. **Open ports** selects everything still unconnected.

To move a run's end to **another port** of the same node, select the run: in the properties panel each end on a node has a list of the node's ports it may go to (the free ones, and those that take several runs); choose one and the run follows it, in one undo step. Scripts do the same with `mep.connect` and the port named.

While a system is in its edit mode, every free port and every run end that is not connected has a small red mark. The edit bar counts them (**2 open ends**); click the count to select them. Other systems' open ends are not marked in your plans, so unfinished work elsewhere does not clutter them; **Open-end marks** (System group) switches to every system's marks in the plans of the MEP discipline, and back. The marks are shown on the screen only. Sheets, the PDF and exports never show them.

![A system in its edit mode: its two open ends marked, their count in the bar](shots/mep-open-ends.webp)

## Reshaping a run

Select a run: its handles sit on the line as it is drawn, even after you move the nodes it connects.

- **Drag a handle** to move that corner freely.
- **Drag the middle of a leg** to slide the leg sideways; the legs next to it stretch, so a square route stays square. Slide the first or the last leg and Lapin adds a jog there, so the end stays on its port.
- **Ctrl-click** a handle to take it out, or the middle of a leg to add one; **Add handle** puts one where you click.
- **Detour** (<kbd>DU</kbd>) takes a run round something in the way: click the run where the detour starts, click where it ends on the same leg, then move to the side it goes and click (or type the distance). The run goes out, along and back, with four new corners; it keeps its connections.
- **Redraw path** (<kbd>RP</kbd>) gives a run a new route: select it (or start on it) and draw the path point by point, <kbd>Enter</kbd> to finish. The run keeps its system, its size and its connections, and its ends go back onto their ports.
- **Modify → Split element** cuts a run in two where you click: a **coupling** (an inline fitting, IfcPipeFitting CONNECTOR) joins the two parts at the cut, their ends at its middle, so their lengths add up to the run's. The second part takes what the run's end was on, and each branch stays on the part it joins. A paired run (supply and return) is left with two open ends there. **Modify → Trim/Extend elements** brings a run's end to a boundary (the end lets go of the port it was on), and **Offset** copies a run parallel. A branch on the part a trim cuts away refuses.
- **Continue path.** Right-click the grip on an end of a railing, an MEP run, a path, a road or a retaining wall → **Continue path** (or type **CONTINUE** with it selected and click near an end): the next clicks add points beyond that end, with typed lengths and angles as any point takes them, and **A** draws the next ones as arcs going on tangent to the line (**L** back to straight lines, **U** takes back the last point). **Enter** adds them all at once, one undo step; **Esc** drops them. The element keeps its identity: a railing's posts are laid along the whole line, a run's branches stay where they were along it (its end lets go of the port it was on), a path's stations go on (continued from its start, it starts earlier). Walls, beams and other elements of one segment are drawn on from an end with their own tool, as before.

![A radiator run taken round an obstacle with Detour: out, along and back](shots/mep-detour.webp)


## Nodes

Each node has a **role**: a boiler, a radiator, a manifold, a water meter, a basin, a sink, a WC, a shower, a bath, a stack, a cleanout, a consumer unit, an outlet, a light, a switch, a fan, a diffuser, an extract grille, a valve, a rise/drop, a cap. The role gives it its IFC class, its ports, its size and its symbol on the plan. A valve, a meter or a switch dropped on a run splits it and sits in the middle. A **rise/drop** takes a run to another elevation or to the storey above.

![A radiator's properties: its system, its role and duty, its ports and their connections](shots/mep-radiator-properties.webp)

In the properties panel a node shows its system, its role and its ports (open or connected, and how many runs where a port takes several); a run shows its two ends, with the port each is on. Both take the system's defaults unless you set a value on them: size, elevation, the plane they run in (floor, ceiling, wall), paired or single, material, slope.

A **light** placed now lights the Medium and Realistic 3D views, 1000 lm at 3500 K out of its underside; its **Light** section sets its lumens, colour temperature, kind (point, spot, panel) and distribution, an IES file among them. See [Lights and the night](views.md#lights-and-the-night).

### Nodes of your own: a part with its ports

A node is not limited to Lapin's roles' boxes. Model its body in the **Parts editor** (a cabinet, a junction box, a manifold of your maker's), then in **MEP → Device types…**, under **From a part**, choose the part and the **role** it plays (a consumer unit, an outlet, a valve, a boiler…: the role gives its IFC class and what it is in its system) and **New node type**. The type takes the part as its body, its size from the part, and its role's ports moved onto the part's box; **Body** changes the part of any device type later.

Ports go **anywhere on the body**: select a node in a 3D view, **Add port** in its properties (or **MEP → Add port**) and click its face where the conduit or pipe comes in; the port faces out of that face, takes the system's service and both ways. On a node of a type it goes on the **type**, placed once for every node of it; on a node without a type, on that node alone. In **Device types…** the **Ports** list edits each one (key, service, in, out or both, its place across, back and up from the bottom, the way it faces, its size, and **⧉**, several runs on it); **Own ports** starts the type's list from its role's, **The role's** goes back to them. A port taken out lets go of the runs on it (their ends stay open); everything is one undo step. A node given a size of its own (**Width**, **Depth**, **Height**) takes its ports with its body: a port on a face stays on that face in proportion (a consumer unit made taller keeps its top port on its top), one beyond the body keeps its distance from it, and the runs on them follow.

Your node types are your **library**: **Manage → Project settings… → Type packs…** exports the chosen types to a `.lapintypes` file, their parts and ports with them, and brings them into any other project.

### Your own data on a node

A node carries data of your own for loads, bills of materials or a plugin's calculation: in its properties panel, **Parameters** → add a parameter (a name, its kind: number, length, text, yes/no, choice) and type the **property set** it goes in, such as `Acme_Electrical` with *Rated current* and *Circuits*. A set of yours never starts with `Pset_` (IFC keeps that prefix for its standard sets); without a set it goes in `Lapin_Parameters`. On a **device type** (select a device, then its type's parameters) a parameter is the type's for every device of it, or, with **Instance default** ticked, what each device placed with the type starts with and then keeps as its own (a socket's load, changed on one socket alone). A formula works it out from the node's other values.

The IFC export writes each set with its name on the element (the type's on the IfcOutletType…), and the network that scripts, MCP clients and plugins read (`mep.network`) gives each node its `properties` by set and its `typeId`, so a plugin sums the loads of a circuit or counts the articles without opening the file.

### The IFC class and property sets

Every node, mounting box, consumer unit, run, cable tray and part used as a node is written to IFC as its role's class (a box an IfcJunctionBox, a cable run an IfcCableSegment). To write it as another, select it and open the **IFC** tab: **IFC class** offers IFC4's distribution elements that make sense for it (for a node: IfcOutlet, IfcSwitchingDevice, IfcElectricDistributionBoard, IfcProtectiveDevice, IfcLightFixture, IfcSensor, the fittings…; for a run or a carrier: IfcCableSegment, IfcCableCarrierSegment, IfcPipeSegment, IfcDuctSegment), **Predefined type** the class's own (POWEROUTLET, CONDUITSEGMENT…), and *USERDEFINED* asks for the **Object type** that names it. The element stays what it is in Lapin: its role, ports, system, body and GlobalId do not change, only the file says the class you chose; **Back to its own class** undoes it. A device of a type takes its type's class: change it in the type's parameters (or on the type selected in the project browser), and every device of the type follows; its predefined type may still be its own. **Parameters** then offers the standard properties of the class chosen (*Add a standard property…*: Pset_OutletTypeCommon's NumberOfSockets, Pset_SwitchingDeviceTypeCommon's NumberOfGangs…), only with the names IFC gives them; a standard value the new class does not take is removed when the class changes (Undo brings it back). The pencil beside a parameter renames it, the one beside a set renames the set or moves its parameters into another (into a standard set only when each is one of its properties), and the **Set** field of a new parameter makes a set of your own. The IFC export writes the class, predefined type, object type and sets on the element and on its type (an IfcOutletType for an outlet's type), and a file read back into Lapin keeps them. Each standard value is written with the data type IFC4 gives its property: a number of sockets as an integer, a wattage in watts, a yes or no as a boolean, and **Status** or a mounting type as one of IFC's listed values (*NEW*, *EXISTING*…; a word of your own that IFC does not list is written as *OTHER*, with your word beside it). The class you chose is also the one the 3D exports (glTF, GLB, OBJ, COLLADA, USD, Fragments, BOS) and **Layers by IFC class** use, and the class a DXF layer map reads.

![The IFC group on the IFC tab of a mounting box's type: written as an IfcOutlet, POWEROUTLET](shots/mep-ifc-class.webp)

![The type's Parameters: Pset_OutletTypeCommon, a standard set of the class chosen, with a value](shots/mep-ifc-params.webp)

## Lights, switches and outlets

A light, a switch, an outlet, a diffuser, a sprinkler or a detector can sit **on a host**: a wall's face, a ceiling, or a floor. **MEP → Devices → Device** (DV) places one with a click: in its bar choose what it places, its **Host** (Auto puts a light, a terminal or a detector under the ceiling over the click, and any other device on the wall face nearest the click, within 0.6 m), its **Height**, and **Flush box** for a box cut into the wall behind it. With no host there, it stands free.

![A switch by the door and outlets on the walls' faces, two lights under the living room's ceiling, the switch's leg drawn to them](shots/mep-devices-plan.webp)

A device on a wall keeps its back on the face and its front to the room, at its **mounting height**: to its centre over the finished floor of the room it is in (outlets 0.30 m, switches 1.10 m by default; **Height from** can make it the storey's level, **Height to** its bottom). Under a ceiling it hangs against the ceiling's underside, or as far under it as its mounting height says (a pendant). It follows its host: move or turn the wall and it goes with it, make the wall thicker and it stays on its face, split the wall and it stays on its part, trim the wall and it stays where it is. Move the device itself and it slides along its wall; move it up or down and its mounting height changes. Delete the host and the device stays where it was, unhosted.

On the plan a wall device's symbol touches the face and opens into the room, the same size on paper at every scale. A reflected ceiling plan shows the lights and terminals under the ceiling and the switches that switch them, not the outlets.

**Sidewall registers and grilles.** A diffuser or an extract grille is **mounted on** the ceiling (face down, its connection on top), a **wall** (face upright towards the room, its connection at its back) or a **floor** (face up, its connection under it). Place one with the Device tool and **Host: Wall** (or click a wall's face in 3D), or change **Mounted on** in Properties: it moves onto the wall face nearest it, its top 150 mm under the ceiling unless you give it a height, and follows the wall like an outlet. On a wall its **Width** is across the face, its **Height** up it and its **Depth** into the wall (a 600 × 150 ceiling diffuser turned to the wall stays 600 × 150). The plan draws it against the face with an arrow the way the air goes (out of a supply register, into an extract grille); an MEP symbol set of your own can give the wall terminals their own symbols (**Sidewall register**, **Sidewall grille**). In IFC a supply terminal on a wall is an IfcAirTerminal REGISTER, an extract grille a GRILLE, a ceiling diffuser a DIFFUSER.

**Switch lights** (SWL) draws a **switch leg**: click a switch, then the lights it switches (Esc ends). The plan draws a dashed arc from the switch to the nearest light, then from light to light, with the leg's letter by each (2.5 mm on paper, 2 mm up and to the right; select the switch and set **Letter size** and **Letter offset** in Properties: an empty field is that default, shown in grey, and the arrow beside them puts the letter back); move a light and its arc follows. In Properties a device shows what it is **mounted on** (Flip side, Unhost, or Pick host when it has none) and a switch its leg (Unswitch). Moved along its wall, a device takes the **Host** snap's places (the wall's middle, the clear span's middle and ends, equal gaps between its neighbours), and **Center on host** and Align and distribute's host modes line several up on their walls (see [Along the wall](doors-windows.md#along-the-wall-host-snaps-eq-center-on-host)); deleting its wall leaves it where it is with *Unhosted: was on …* on its Why line.

**Device types.** What the Device tool places is a type: Lapin's socket outlet, double socket, one-way, two-gang, two-way and intermediate switches, push-button, dimmer, downlight, LED spotlight, pendant, linear luminaire, track light, LED ceiling panel, wall light, emergency exit light and outdoor floodlight (indicative), or one of the project's. **Device types…** lists the project's types: a new one from a kind, a duplicate, and for each its mounting (wall, ceiling, floor), size, mounting height and what it is measured from, flush box, gangs, power, and a **symbol** of your own (draw it, **Save as symbol**, pick it here) that draws the type on plans instead of the MEP symbols. A device's own value wins over its type's; change the type and every device of it moves. A device placed can take another type of the same role: select it and choose it under **Type** in its Properties (or with **Change type**); it takes the type's body, ports and symbol, in one undo step. Each kind has its body in 3D (a plate with its sockets or rockers, a downlight's trim, a pendant's cable and shade) and its symbol on plans. **Delete** takes out a type made by mistake (Undo brings it back); one still in use asks for another type of its role to take its devices (**Replace and delete**): they keep their ids and take that type's body, ports and symbol, in one undo step.

![The Device types dialog: a double socket's mounting, size, height, flush box and gangs](shots/mep-device-types.webp)

**Device on a face** places by clicking a wall's face, a ceiling or a floor in the 3D view: the device goes on what you clicked, its height where you clicked (to 5 mm). In 3D a selected device has a **height grip**: drag it up or down to change its mounting height. **Tag devices** tags every device on the plan with its height, all but those flat against a ceiling or floor ("h=1.10 FFL", the tag type *MEP device height*, yours to change; `{mepMountLevel}` writes it over ±0.00). **Two-way switch**: pick a switch, then a second one; both switch the leg's lights and an arc joins them.

**Layout** has **Devices along a wall** (pick a wall on the side they go: a number spread evenly, or @ and a spacing), **Lights in a room** (click in a room: rows × columns under its ceiling) and **Devices above the cut** (each click: drawn whole, dashed, or hidden on this plan). Visibility / Graphics has MEP subcategories, **Lighting**, **Power**, **Switching** and **Switch legs**, so a power plan can hide the lights and a lighting plan the outlets.

**Schedules → Lights, switches and outlets** lists every device with its room, what it is mounted on, its height ("1.10 FFL") and its switch leg. In IFC a device keeps its class (IfcOutlet, IfcSwitchingDevice, IfcLightFixture…), says what it is mounted on with an IfcRelConnectsElements named "Mounted on", and each switch leg is an IfcDistributionCircuit of type LIGHTING grouping the switch and its lights; a Lapin file read back has its devices hosted again.

### Mounting boxes first, equipment after

An electrician's drawing for the builder shows what goes into the walls: the **mounting boxes** (flush boxes, back boxes, mounting frames) and the conduits between them. What sits in each box is a second drawing or a list. Lapin works the same way:

1. Place the boxes with **Devices → Mounting box** (MB): it starts **Device** set to a box (your project's box type if it has one, else Lapin's 3-module flush box), which you can change in its bar. **Device** (DV) still places one too, choosing **Mounting box** or one of Lapin's flush boxes (round, 3, 4 or 7 modules; indicative). On a wall a box is sunk into it, its front on the face, its recess as deep as it.
2. Join the boxes with conduits: **Run** with **Port to port** gives a level conduit between two boxes at their height. A box's **top** and **bottom** ports each take any number of conduits.
3. Select a box: Properties shows its **Modules** (used / available) and its **Equipment**. **Add device…** puts a socket, a switch, a dimmer or a light (a type of the project, one of Lapin's, or a plain one) into it. Each device takes its slot along the box, turns and moves with it, and goes when the box is deleted; **Take out of the box** (the cross) lets it stand on its own again. A box given more modules than it has says **over**.
![A mounting box selected: its modules used and the socket and switch fitted into it](shots/mep-frame-properties.webp)

4. **Layout → Equipment plan** makes a plan of the storey that draws each box's devices in a row in front of it; the plans you had still show the boxes and conduits only. **Frames or equipment** switches the plan in front between the two. **Schedules → Frames and their equipment** lists every box with its room, height and modules, and the devices in it.

![An equipment plan: the boxes on the front wall with the conduit between them, the socket and the switch drawn in front of the first box](shots/mep-equipment-plan.webp)

Placing a device on its own works as before; such a device is drawn on every plan and can be fitted into a box later (`mep.fitDevice` with its id moves its runs onto the box). In IFC a box is an IfcJunctionBox (POWER) and its devices are its parts (IfcRelAggregates).

### Electrical calculation: loads, currents and voltage drop

Lapin works out each electrical circuit from the model, every time you look, never stored: change a run, a load or a value and the numbers follow.

- A **board** is a consumer unit (or a node of your own of that role). Each run leaving it starts a **circuit**: everything reached from that run through runs, tees, mounting boxes and switches, up to another board (a sub-board counts as one load, its own demand).
- A device's **load** is its Duty, else its type's power, else its role's; a box's load is its devices'.
- Select the circuit's first run (its *home run*) to see the circuit in Properties: connected load, demand (× its **demand factor**), current, its **voltage drop** at the farthest load and the check against its **limit** (shown in red when over). There you set its **name**, **use** (lighting, power, other; Auto: lighting when every load is a light), single or three phase, **cos φ**, demand factor, **cross-section** and conductor (copper, aluminium), and its own limit. Any other run shows its current, length and drop, and may have its own cross-section. A board shows its circuits and its demand with its **diversity** (its own, else by its number of circuits). A box or a device shows its load, its circuit and the drop where it is. Setting a circuit's data on its first run makes it a circuit of its own (below), its numbers unchanged.
- **Cables**: each circuit and each run checks its current against what its cross-section carries (the system's cable table, copper or aluminium; a section between two rows takes the row under it) and says the smallest section that carries it: *10 A ≤ 20 A · 1.5 mm² would do*, or in red *30.4 A > 20 A · 6 mm² needed*. A board takes a **Rated current** (its main switch or incoming device): its demand current over it shows **overloaded**. The suggestion looks at the current only; the voltage drop is checked on its own.
- **Installation and protection**: what a cable carries as laid, **Iz**, is its table's current × its **installation method**'s factor × the **grouping** factor (the circuits laid together with it) × the ambient factor √((θmax − θa) / (θmax − θref)). Set them on the circuit's home run (**Installation method**: the method, the circuits grouped, the ambient), or on any run laid otherwise; left empty, the system's first method, one circuit and its ambient keep the table's current as it is. Under **Device** give the circuit's protective device: a **circuit breaker (MCB)**, an **RCBO** or a **fuse**, its rated current **In** (the placeholder is the smallest of the system's ratings that carries the current), its curve or class (B, C, D, K, Z, gG, aM), its breaking capacity (kA) and residual current (mA). **Protection** then checks *Ib ≤ In ≤ Iz* against the circuit's weakest cable and *I2 ≤ 1.45 Iz* (I2 = 1.45 In for a breaker, 1.6 In for a fuse), and the breaking capacity against the board's **Fault current** (kA, the prospective short-circuit current you give the board); with a device the suggested section carries In too. In IFC the device is an IfcProtectiveDevice in its board (`Lapin_ProtectiveDevice`).
- The formulas: I = P / (U₀ cos φ), three phase P / (√3 U cos φ); ΔU = b (ρ₁ L / S cos φ + λ L sin φ) I with b = 2 single phase and 1 three phase (IEC 60364-5-52, Annex G), L each run's length as built. Each piece of a run carries the current of what lies beyond it.
- **MEP → Electrical calculation…** holds the system's values: U₀ 230 V, U 400 V, cos φ 0.9, ρ₁ 0.0225 (copper) and 0.036 (aluminium) Ω mm²/m, λ 0.08 mΩ/m, limits 3 % lighting and 5 % other uses, demand factors (lighting 1, power 0.5, other 1), default cross-sections, the board diversity table (1:1, 2:0.9, 4:0.8, 6:0.7, 10:0.6) and the cable currents (written section:current; Lapin's are a conservative ladder of its own, copper 1.5:16, 2.5:20, 4:25, 6:32, 10:50…, not the standard's table: enter your installation's from the norm, for its installation method, grouping and temperature); the **installation methods** (name:factor, the first the default: clipped 1, conduit 0.85, insulated wall 0.7, tray or free air 1, buried in a duct 0.85), the **grouping factors** (1:1, 2:0.75, 3:0.65, 4:0.6, 6:0.5, 9:0.45, 12:0.4), the ambient 30 °C against the tables' 30 °C and the conductor's 70 °C, the devices' rated currents (6, 10, 13, 16, 20, 25, 32, 40, 50, 63, 80, 100, 125 A) and I2 / In (1.45 breakers, 1.6 fuses, at most 1.45 Iz). Lapin's methods and grouping factors are cautious round values of its own, not the standard's tables. Lapin's values are marked **indicative**: the norms and factors are yours to check and change for the project.
- **Schedules → Electrical circuits** lists every circuit under its board with its loads, demand, current, cross-section, the current it carries, the section suggested, length, ΔU and the check (ΔU, cable or both over), and each board's totals with its rated current; then the method, the correction factor, Iz, the device, the suggested In and the check *Ib ≤ In ≤ Iz*. In IFC each circuit is an IfcDistributionCircuit, and the results go out as Lapin's own property sets (`Lapin_ElectricalCircuit`, `Lapin_ElectricalRun`, `Lapin_ElectricalBoard`, `Lapin_ElectricalFrame`).

![A run selected: the two circuits it carries, each with its current there and its voltage drop, and how the run is laid](shots/mep-circuit-properties.webp)

#### Circuits of your own: several on a run

A **circuit** can be a record of its own, apart from the runs: an IfcDistributionCircuit with its name, the **electrical system** it belongs to (a system such as *Kitchen* holds several circuits: the kitchen's lights, the oven's line), the **board** it leaves and its own data (use, phases, **nominal voltage**, cos φ, demand factor, cable, drop limit, installation, protective device). A **run carries several circuits**, anywhere, not only where it leaves a board; a **device** (or a mounting box, whose devices then take it) is assigned to one circuit.

- **MEP → Circuits…** lists the circuits by system: **New circuit** (C1, C2… or a name you type, in the current electrical system), rename one in place, move it to another electrical system, **Select** it, or delete it (its runs and devices let go of it).
- Select a run: **Circuits** lists every circuit it carries, each with the current it carries there and its ΔU; **Add a circuit…** puts one more on the run (or **New circuit**), the cross takes one off. A run leaving a board that carries no circuit of yours still starts a circuit worked out from it, as before; **Make it a circuit** turns it into a record, its data and its GlobalId kept.
- Select a device or a box: **Assigned circuit** chooses its circuit. A device assigned to none counts in the circuit whose runs alone reach it.
- Select a circuit (by its name in a run's list, or **Select** in Circuits…): its **load** is its devices' summed, its **length** the lengths of the runs that carry it summed, its current and its voltage drop along **its own runs** from its board; a device assigned to it that its runs do not reach is counted in its load and said (*not on its runs*). Its data are set there, each over its system's values; its nominal voltage, left empty, is the system's (U₀, or U three phase).
- A run carrying several circuits groups them: the grouping factor of its cable is at least the number of circuits on it. Its own cross-section counts only while it carries one circuit.
- **Schedules → Electrical circuits** gives each circuit's system, its number of runs and its voltage too. In IFC each circuit is an IfcDistributionCircuit under its own GlobalId, its runs, devices and protective device its members, **aggregated by its system**, with `Lapin_ElectricalCircuit` on it; a run of several circuits writes one `Lapin_ElectricalRun` naming them. Cables converted from an IFC file (**Convert to MEP runs**) bring the circuits their file assigns them to, with their GlobalIds.
- A project saved by an older build opens with each circuit whose data were set on its first run made a circuit of its own, with the same numbers and GlobalIds.

![A circuit selected: its load, length, current and voltage drop along its own runs, its system, board and data](shots/mep-circuit-record.webp)

### Water supply and drainage: flows, sizes, pressure and slopes

Lapin works out each cold water, hot water and drainage system from the model, every time you look, never stored. **MEP → Plumbing calculation…** holds the system's values; Lapin's are its own, marked **indicative**: the norms and factors are yours.

- **Water**: the supply is the system's source, else a node that gives the water out (a water heater in hot water), else a meter whose way in is free, else a run starting on nothing. A fixture's **loading units** (LU) are its own, else its flow over one unit's 0.1 L/s (a basin 1, a sink or a shower 2, a bath 3, a WC 1). Each piece of a run carries the **design flow** of the fixtures beyond it, read from the system's curve of ΣLU (Lapin's: the sum of their flows up to 4 units, then 0.2 √ΣLU: 1:0.1, 4:0.4, 10:0.63, 100:2 L/s…), never over their summed flows nor under the largest. A water heater draws from the cold what its hot fixtures draw.
- Select a water run: its LU, flow, size, **velocity** against the limit (2 m/s cold, 1.5 m/s hot), the friction gradient R (Darcy–Weisbach, Colebrook–White, plastic pipe 0.007 mm) and its losses (friction plus fittings: ζ 0.5 each corner, 1.5 each branch), and the smallest size of the system's list within the velocity. A fixture shows the pressure it needs at the supply: the losses on its way + ρ g Δz + its least pressure (100 kPa); the one needing most is the critical fixture (★). Give the system the **pressure available at the supply** and it is checked.
- **Drainage**: a fixture's **discharge units** (DU, L/s) are its own, else by its waste's size (40 mm 0.5, 50 mm 0.8, 75 mm 1.5, 110 mm 2.5). A drain carries Q = K √ΣDU of what drains through it (K 0.5), never under its largest fixture's. Its **capacity** at its slope, half full, is Manning's (n 0.010); its slope is checked against the least for its size (75 mm 2 %, 110 mm 1 %, larger 0.5 %), a drain smaller than a waste it takes is flagged, and the smallest size that carries the flow is suggested. A **stack** shows its flow against its capacity (Lapin's table: 75 mm 1.2, 110 mm 3, 125 mm 4.5, 160 mm 7.5, 200 mm 12 L/s) and its vent's size (the stack's).
- A fixture's own LU, DU and least pressure are set in its Properties (**Fixture units**).
- **Schedules → Water supply** and **Schedules → Drains and stacks** list every run with its units, flow, size and check; IFC carries Lapin's own sets (`Lapin_WaterRun`, `Lapin_WaterFixture`, `Lapin_DrainageRun`, `Lapin_DrainageStack`).

![A water run selected: its loading units, flow, velocity, friction and the size that would do](shots/mep-plumbing-properties.webp)

![Plumbing calculation…: the water system's values, Lapin's marked indicative](shots/mep-plumbing-settings.webp)

### Ventilation: room air, ducts and the fan

Lapin works out the rooms' air and each supply and extract air system from the model, every time you look, never stored. **MEP → Ventilation calculation…** holds the current air system's duct values and the project's table of what each room use needs; Lapin's values are its own, cautious and marked **indicative**: the norms are yours.

- **Rooms**: a room takes the row of the table of its function, else of its name, else *Any other use*. It needs as supply the largest of its people × the supply a person, its floor × the supply a m² and its volume × the air changes, and as extract the larger of its use's extract and its volume × the extract air changes (Lapin's: living and dining rooms 7 L/s a person at 10 m² each, bedrooms 7 L/s a person at 6 m² each, offices 10 L/s a person at 10 m² each, at least 0.5 air changes; a kitchen's extract 30 L/s or 6 air changes, a bath's 15 L/s or 8, a WC's 7 L/s or 6). Add a use of your own (a classroom) and give any row your values. What its diffusers, grilles and exhaust fans give is set against it; the rooms of one **department** (an apartment) are checked for supply and extract in balance (within 10 %).
- Select a room: its use, people and volume, the supply and extract it needs and gets, its department's balance. Its own people, supply and extract are set there (**Room's own**).
- **Ducts**: the terminals' flows add along the ducts from the fan (else from the free duct end that reaches the most terminals). Select a duct: its flow, size, **velocity** against the limit (3 m/s a branch, 5 m/s a trunk feeding several terminals), the friction gradient R (Darcy–Weisbach, Colebrook–White on the hydraulic diameter, galvanised steel 0.15 mm) against the **friction rate** (1 Pa/m; 0 sizes by velocity alone), its losses (friction plus fittings: ζ 0.3 each corner, 0.7 each branch) and the smallest size of the list within both (a rectangular duct keeps its height, its width is chosen). A terminal shows the pressure it needs at the fan (the losses to it plus its own 30 Pa); the one needing most is the critical terminal (★).
- **The fan** shows its duty: the system's flow against its own, the critical terminal's pressure with a 10 % reserve, and the power it takes (Q Δp / η, η 0.5). A fan placed in an extract system draws the extract air.
- **Schedules → Ducts** and **Schedules → Room air flows** list every duct and room with their checks and each department's balance; IFC carries Lapin's own sets (`Lapin_DuctRun`, `Lapin_AirTerminal`, `Lapin_Fan`, `Lapin_SpaceVentilation`).

![A supply duct selected: its flow, size, velocity, friction and the size that would do](shots/mep-ventilation-properties.webp)

![A room selected: its use and people, the supply and extract it needs and gets, its apartment's balance](shots/mep-ventilation-room.webp)

![Ventilation calculation…: the duct values and the rooms' table, Lapin's marked indicative](shots/mep-ventilation-settings.webp)

### Heating: room heat loss, emitters, pipes and the pump

Lapin works out each room's heat loss and each heating system from the model, every time you look, never stored. **MEP → Heating calculation…** holds the current heating system's values, the project's heat values and each room use's design temperature; Lapin's are its own, cautious and marked **indicative**: the norms are yours.

- **A room's heat loss** (EN 12831 in spirit): through each part of its envelope, U × A × (θi − the temperature across it), the parts being the energy model's (the same as **File → Export → Energy model…**: walls by what is across them, floors, roofs, windows and doors, the U from their layers or the window's own); a pitched roof at its sloped area (its covering's pitch over the room, not the room's plan), the ground's at the **ground factor** (0.5), what faces outdoors or the ground with 0.1 W/m²K more for its thermal bridges, nothing counted to a warmer room. Its air: 0.34 × (n × V + its supply terminals' flow, less what **heat recovery** gives back) × (θi − θe), n 0.5 air changes. Rooms are at 20 °C (a bath 24, circulation 18, storage 15, a garage 5; a balcony is not heated), outdoors −15 °C. A part whose layers have no λ is named and not counted (**U missing**).
- Select a room: its temperature, transmission plus air loss and the output of the radiators in it. Its own temperature and air changes are set there (**Room's own heat**).
- **An emitter** gives its rated output (its duty, else the radiator's 1200 W, at 75/65/20 °C) times (ΔTlm / ΔTlm,rated)^1.3 at the system's 70/55 °C in its room. Its flow carries its share of its room's load (else its own output) at ΔT 15 K.
- **Pipes**: the flows add from the boiler; select a pipe: its heat, flow, size, velocity against 0.7 m/s, R against 200 Pa/m (Colebrook–White, flow and return both), its losses and the smallest size within both. An emitter needs its circuit's losses plus 10 kPa for itself and its valve; the one needing most is the critical emitter (★), and the **pump** takes its circuit with a 10 % reserve. Every other emitter's valve takes what is left over: its pressure drop and the **Kv** to preset it to.
- The boiler shows the heat it gives against its duty, the flow and the pump's head.
- **Schedules → Room heat loss**, **Heating pipes** and **Emitters and valves** list the rooms, pipes and emitters with their checks; IFC carries Lapin's own sets (`Lapin_SpaceHeatLoss`, `Lapin_HeatingRun`, `Lapin_SpaceHeater`, `Lapin_HeatSource`).

![A heating pipe selected: its heat, flow, velocity, friction and the size that would do](shots/mep-heating-properties.webp)

![A room selected: its temperature, transmission and air losses against its radiator](shots/mep-heating-room.webp)

![Heating calculation…: the system's values, the project's and the rooms' temperatures, Lapin's marked indicative](shots/mep-heating-settings.webp)

## Systems

**Systems…** lists the systems of the project and the defaults of the current one: the size, the plane and the elevations of each plane, the slope (drainage), whether runs are drawn as a pair (heating: supply and return) and how far apart, the material and the insulation. Change a default and every node and run without a value of its own follows.

**Insulation.** A run is wrapped in its system's insulation, or its own: a selected run's **Insulation** in the properties panel sets the thickness round each of its pipes or ducts (0: none; empty again: the system's). The insulation is a body of its own round the pipe, hollow, following its bends, and round a rectangular duct a box grown on every side: the 3D view, sections and the clash check see the run's real outside, the cut order cuts the opening round it, and the IFC export writes it as an **IfcCovering** (WRAPPING). The run's quantities give its **InsulationThickness** and **InsulationLength**. A fuel pipe takes no insulation (it goes in sleeves), and a run without a system none.

Each system also has its **plan graphics**: the colour and line type of its line (**Supply line** and **Return line** for a paired system), and the line type its runs take **over the cut**, on the ceiling. Each service starts with the usual ones, chosen so that a plan still reads when printed in black and white:

| Service | Colour | Line | Over the cut |
|---|---|---|---|
| Heating supply / return | red / blue | solid / dashed | overhead dashes / dash dot dot |
| Cold water | green | centre line | dotted |
| Hot water | magenta | dash dot | dotted |
| Drainage | brown, heavier | solid | overhead dashes |
| Gas | yellow | dash dot dot | dotted |
| Fuel oil | brown | dash dot dot | dotted |
| Electrical | orange | short dashes | dotted |
| Supply air / extract air | blue / green, heavier | solid / dashed | overhead dashes / dash dot dot |
| Fire alarm | red | dash dot | dotted |
| Fire hydrants | dark red, heavier | centre line | dotted |

**Service's colours** puts them back. A view's **Visibility / Graphics** still wins: a colour or a line given to the MEP category, a filter or an element there draws over the system's.

![The Systems dialog](shots/mep-systems.webp)

## Plans, lists and IFC

**MEP plan** makes a plan of the MEP discipline for the level, filed under the MEP set in the browser. In it the walls, doors, furniture and everything else that is not MEP draw grey (halftone), the services over them in their colours. Turn it off with **Other disciplines halftone** in the view's settings (or for every MEP view in **View styles**); a colour you give a category in **Visibility / Graphics** wins over the grey.

On every plan a run that lies wholly over the plan's cut (on the ceiling) is drawn dashed, as overhead elements are, in its system's line type over the cut; one under the level (under the floor) is drawn as what lies beyond. Equipment and fittings over the cut are dashed the same way; terminals on the ceiling (lights, diffusers, detectors) keep their symbols whole, as MEP plans draw them. A plan cut higher (**View range…**) draws the ceiling runs as seen.

The symbols of valves, meters, switches, outlets, lights, detectors, sprinklers, rises and drops, and the marks of tees and sleeves are sized on paper, as text is: a plan at 1:100 prints them the same size as one at 1:50 (they are drawn at their 1:50 size and grow with the scale). What a plan draws at its real size stays so at every scale: boilers, radiators, manifolds, sanitary fixtures, cookers, water heaters, meter boxes and gas meters, panels, diffusers and grilles, tanks, pumps and hydrant cabinets, and flexible connectors along their length.

**Tag system** tags the plan in front: each run with its material and size, and its slope where it falls (`PP-R 20`, `PVC 110` / `i=2 %`), each rise or drop with the elevation it goes to (`↑ +2.40`), each radiator, terminal or appliance with its power or flow (`P=1200 W`). It tags the system you edit (else the current one; with neither, every system), skips what has a tag on this plan already, and is one undo step. Each tag goes where its text, and a node's leader, cross the least of the plan: walls, windows, runs, symbols and the other tags; drag one where you want it. The tags are Annotate's, of three tag types it adds to the project, **MEP run**, **MEP rise / drop** and **MEP terminal**: change their text in **Drafting standards → Tag types** with the fields `{mepSize}`, `{mepSlope}`, `{mepRise}` and `{mepDutyText}` or any other. Like every tag, they follow their element when it moves.

![An MEP plan: the house halftone, the heating supply red and the return blue dashed, each run tagged with its size and each radiator with its power](shots/mep-plan-tags.webp) The **Equipment list** and the **Run list** under **System → Schedules** are schedules like any other: they go on sheets and export with them.

### MEP symbols

**MEP symbols…** (the System group) chooses the set every plan of the project draws its MEP symbols with. Lapin's set follows ISO 4067 for pipework and ducts and IEC 60617 for electrical devices; it is the default and draws what the plans drew before.

To draw a role with a symbol of your own, draw it with the Drafting tools (at its printed size, or at its real size for an appliance), select it and choose **Save as symbol…** from the right-click menu: its base point is where the node stands, its angle the node's direction, and its scale says whether it is sized on paper (**Annotation**) or on the model (**Model**). Then in **MEP symbols…** choose it in the role's row. The project gets a set of its own, **Project symbols**, which falls back on Lapin's for every role you leave as it is. The plans draw your symbol in its system's colour, as they draw Lapin's; choosing **as the set it falls back on** again, or deleting the symbol, brings Lapin's back. A rise and a drop take a symbol each, for the rise nodes and for the rises and drops inside runs.

**New set** makes another set; **Falls back on** chooses the set it borrows the roles it does not draw from. **Export…** writes the set with its symbols as a `.lapinsymbols` file, which another project or office brings in with **Import…** (Manage → Project settings… → Symbols… reads the same file for the symbols alone).

Lapin does not draw the Romanian STAS symbols yet. **Start a Romanian (STAS) set** makes a set of that name that falls back on ISO, for you to give each role the symbol your office draws after the standard.

![MEP symbols: the valve drawn by a symbol of the project's, every other role by Lapin's ISO set](shots/mep-symbols.webp)

### MEP legend

**MEP legend** (the System group) places a legend where you click, on a plan or on a sheet: the line of each service its view draws, in its system's colour and line type (a paired run's supply and return apart), then the symbol of each role it draws, as the project's set draws it (a rise and a drop apart). It lists only what the view shows and changes as the model does. On a sheet it lists the sheet's views; **Of the view** in its properties names one view instead. Its words are written in the interface's language when it is placed; **Language** in its properties changes them. **Lists** also turns a sheet's legend of materials or lines into an MEP legend.

![An MEP plan with its legend: the heating's supply and return, the cold water, the radiators, the meter and the valve drawn by the project's symbol](shots/mep-legend.webp)

In an IFC export each system is an IfcDistributionSystem, every node and run has its IfcDistributionPorts, and the connections are written between the ports, so the network arrives in another program connected from the source to the last endpoint. A port with several runs is written as one IfcDistributionPort per run (the first run on the port's own, the others on `in/<run>`), since IFC connects a port to one other port.

### Ducts and pipes from an IFC file

Ductwork and pipework another program wrote (FreeCAD, a fabricator's model) come in as references: they look right in 3D but have no route to edit. **Convert to MEP runs…** (the System group) makes them runs: the selected ones, or every duct, pipe and cable segment the project holds as a reference when nothing is selected.

It first lists what it read, and draws each centreline in the 3D view (green: converts; orange: to review): each segment's section (a round one's diameter, a rectangular one's width and height), the height of each end over its storey (a level run, a sloped one, a vertical riser), the system the file puts it in, and its tag. Segments joined through their ports, directly or through a fitting, share a chain number. What it cannot make a run of stays a reference and says why: a transition (its ends of two sizes), a bend or any body that is not straight, a hollow section (a pipe drawn with its wall), a rectangular duct turned about its axis, a cable carrier (made with **Cable tray**), a fitting. A port whose other side is not in the project is flagged; its segment still converts.

**Convert** makes the listed ones runs in one step (one undo). Each stays the same element: its GlobalId, name, class, storey and group, its Tag as its mark, its property sets, type and material as the file wrote them. Its system is the file's, made a Lapin system with the file's name and GlobalId (ventilation as supply air, exhaust as extract air, waste water as drainage…; a file without systems gets one per service, named `… (from IFC)`). Its ports keep their GlobalIds at its ends, so the IFC export writes the file's connections again, to the fittings left as references too. Each run is measured against the file's body as an import is: one that would differ by more than 1 mm or 0.5 % is put back as the reference it was and listed under **Left as references**. A run made so is edited as any other: drag its ends, add handles, connect it to equipment.

![Convert to MEP runs: the main, the riser and the branch convert, the transition is to review](shots/mep-convert-runs.webp)

![The centrelines read, drawn over the references in the 3D view](shots/mep-convert-runs-3d.webp)

The same is open to scripts and to the assistant: `mep.convertPreview` lists what it reads, `mep.convertToRuns` converts (`ids`, else all; `systemId` to put them all in one system of yours).

## Gas and fuel oil

**Gas** and **Fuel oil** are services of their own under **New system**. A gas system says its gas (**Natural gas** or **LPG**) and its **Pressure class** (low inside the house, medium in the street) in **Systems…**; its pipes default to black steel on the walls at 2.1 m, and may be copper, multilayer or **PE 100** for what is buried. Fuel oil runs in copper.

A house's gas installation starts at the **meter box** on the facade. Click **New system → Gas**: the meter box goes where you click and a **gas boiler** inside, joined by a run. On the way, the tools under **Gas** drop the **gas regulator**, the **gas meter**, the **main gas shut-off valve**, the **appliance gas valves** and **flexible connectors** on the run, which they split as any fitting does; the **gas cooker** and the **gas water heater** join the installation by a run of their own. Where a gas or fuel oil pipe crosses a wall it goes through a **sleeve**, drawn and counted with the run. A gas boiler drawn in the heating system as its source joins the gas installation from its properties (the **+** button with the gas system's name).

![A house's gas installation: the meter box, the regulator and the meter outside, the boiler and the cooker in the kitchen](shots/mep-gas-plan.webp)

Each appliance keeps its **consumption** (m³/h) and its **appliance type** by its flue (A without a flue, B open flue, C room-sealed), for the lists and the sizing.

**Fuel oil** places a **fuel oil tank** (indoor, outdoor or buried) and an **oil boiler**; the **fill point** and the **vent cap** join the tank's own fill and vent, and the **oil filter** sits on the supply.

### The supply in the street

Under **Runs → Street**, **Gas main along…** (<kbd>GM</kbd>) lays a gas main along what you click — a road, an alignment, a drafted line, a wall — at the **offset** from it and the **depth (cover)** set in the command line's bar; under a terrain the depth is taken from the ground, else from the level. **Gas main** draws one point by point. The main goes in a medium-pressure gas system of PE pipe, with its **warning tape**.

**Service connection** (<kbd>GS</kbd>): click the main, then the meter box. Lapin puts a **tapping tee** on the main, lays the service pipe square off it at its cover and on to the box, and rises into the box there.

![The service connection from the street's main to the meter box, selected](shots/mep-gas-street.webp)

![The main and the service connection under the ground, the installation on the facade](shots/mep-gas-3d.webp)

![A service connection's properties: its system, from the tapping tee to the meter box](shots/mep-gas-service-properties.webp)

![A gas system's defaults: its gas and its pressure class](shots/mep-gas-systems.webp)

**Gas and fuel oil bill of materials** under **System → Schedules** lists, system by system, the pipes by material and size with their length (and of it the risers), the bends, tees and wall sleeves, the warning tape, the valves, meters and boxes, and the appliances with their installed consumption and heat output. In IFC a gas system is an IfcDistributionSystem of type GAS and a fuel oil one FUEL; the meter box is an IfcDistributionChamberElement, the meter an IfcFlowMeter GASMETER, the valves IfcValve, the cooker an IfcBurner, the tank an IfcTank.

![The gas and fuel oil bill of materials](shots/mep-gas-list.webp)

Sizing the pipes from the appliances' consumption and checking the pressure drop are engineering, in the **Lapin MEP** edition.

## Fire protection

**Fire alarm** and **Fire hydrants** are services of their own under **New system**, their devices put down with **Place node**, and the loop closed with **Close the loop** in the **Runs** group.

**New system → Fire alarm** places the **fire alarm control panel** where you click and a first **smoke detector** beside it, joined by the loop's cable. Every device you place after that (**Smoke detector** <kbd>SD</kbd>, **Heat detector** <kbd>HD</kbd>, **Manual call point** <kbd>MC</kbd>, **Sounder**, **Sounder beacon**) joins the loop's open end, the device placed before it. The cable runs from one device to the next in the order you place them. **Close the loop** brings the cable from the last device back to the panel's return, so the loop is fed from both ends. The cable is a fire-resistant cable on the ceiling.

![A fire alarm loop: the panel by the entrance, detectors with their coverage, a call point and a sounder, the loop closed back to the panel](shots/mep-fire-plan.webp)

Each detector has its **coverage**, a pale circle round it. By default only the selected detectors show it, on the screen, so the plan stays readable; **Systems… → Coverage circles** draws it on every device of the system (printed too) or on none, and **This plan → Coverage circles** sets it for one plan over the systems'. By default the radius comes from the planning table for a flat ceiling up to 6 m: 5.8 m for a smoke detector, 3.6 m for a heat detector. Set a detector's own **Coverage radius** in its properties when the room, its height or its ceiling asks for another value.

**New system → Fire hydrants** places a **fire pump set** and a first **internal hydrant** joined to it by a galvanised steel pipe (DN 50 by default). Each hydrant placed after it tees onto the network. The **fire water reserve** feeds the pump by the pump's own suction port, and the **fire brigade inlet** is joined by hand with **Run**. **External hydrant** and **Sprinkler** complete the network. An internal hydrant has its reach, a coverage circle like a detector's (here set to every device): its **Hose length** (20 m by default) plus its **Compact jet** (6 m). Set both as the norm asks for the building.

![Internal hydrants fed from the pump set, their reach drawn on the plan](shots/mep-fire-hydrants.webp)

![The fire alarm loop and the hydrants in 3D](shots/mep-fire-3d.webp)

**Fire protection bill of materials** under **System → Schedules** lists, system by system:

- the panels, detectors, call points and sounders;
- the loop's cable with its length, and whether each loop is closed;
- the reserve, the pump sets, the hydrants and the sprinklers;
- the pipes by material and size, with their bends and tees.

In IFC both systems are of type FIREPROTECTION. The panel is an IfcUnitaryControlElement ALARMPANEL, the detectors IfcSensor (SMOKESENSOR, HEATSENSOR), the call points and sounders IfcAlarm, the hydrants and sprinklers IfcFireSuppressionTerminal, and the loop's cable IfcCableSegment.

![The fire protection bill of materials](shots/mep-fire-list.webp)

Placing the detectors room by room from the planning table and checking that every room is covered by detectors and hydrants are engineering, in the **Lapin MEP** edition.

## Exhaust fans

**Fans** (in the **Carriers and fans** group of the MEP tab) places bathroom and kitchen extract fans as elements of their own, each of a type you configure:

- **Wall fan** (<kbd>VF</kbd>): an axial fan on a wall, blowing straight out through it;
- **Ceiling fan**: a fan under the ceiling with a duct out of its side;
- **Inline duct fan**: a tube fan in the ceiling void, on the duct;
- **Window fan**: a fan set in a window's glazing;
- **Ceiling fan with light**: a ceiling fan with a light in its grille;
- **Fan with louvre panel**: a wall panel with louvres beside the fan and a cover under it.

Choose a tool and click. A wall, window or louvre panel fan goes on the face of the wall nearest the click (within 600 mm), its front to the room, its middle 2.1 m above the floor (a window fan 1.9 m). A ceiling fan goes where you click, under the room's ceiling; an inline fan 250 mm above it. The command line's bar chooses the type the tool puts down, from the project's types or Lapin's built-in ones (a wall fan Ø100 with a humidity sensor, a ceiling fan with a light and a motion sensor, an inline fan for two bathrooms…).

A wall fan cuts a round opening through its wall, 20 mm wider than its duct: the wall's provision, as an MEP run's (it shows as an opening void in plans and goes into IFC as an opening of the wall). It is found by where the fan stands, so a fan moved along the wall takes its opening with it. A window fan sits in the glazing and cuts nothing.

![A bathroom with a wall fan, a ceiling fan with a light ducted out through the wall, and a fan with a louvre panel](shots/fans-plan.webp)

Plans draw a fan by its MEP symbol: a circle with its blades, its face on the wall, its sleeve dashed through the wall and an arrow the way the air goes; a ceiling fan's grille dashed, as it is above the cut. Ceiling plans, sections, elevations and 3D draw the bodies.

**Duct to outlet** takes a ceiling or inline fan's air out: click the fan, then where the duct goes out. The duct is a run of the project's **Bathroom extract** system (made with the first duct; it cuts the walls it goes through), as wide as the fan's duct, at the height of its spigot. It ends in a hood on the wall's outside, or, with **Through the roof** on in the bar, in a pipe rising to a cowl. Moved or raised, the fan takes the duct's start with it.

![The fans in 3D: the duct to the hood outside, the wall fan's grille on the facade](shots/fans-3d.webp)

### Fan types

**Fan types** opens the types: the project's, and the built-in ones to add with a click. A type sets:

- its **mounting** (the ones its kind takes) and its **duct size** (Ø100, 125, 150 or 200 mm);
- its grille's **shape** (round or square), **size**, **pattern** (louvres, slots, rings or plain) and **finish** (white, silver, black, stainless or chrome);
- its **airflow** (m³/h) and **power** (W);
- its **control**: a switch, a humidity sensor, a timer, both, or a motion sensor;
- a **backdraft shutter**, and a ceiling fan's **light**, an inline fan's body length, a louvre panel's width and height, shown only where they apply.

The preview beside them is the engine's: the plan symbol above, the face below. Every fan of a type follows a change.

![The fan types with a louvre panel's preview](shots/fans-types.webp)

Select a fan to change its type, its **height above the floor**, its turn and, once it has a duct, its **outlet** (wall or roof) and how far the outlet rises above the duct. Drag the grip in its middle to move it, the one in front of it to turn it.

![A ceiling fan's properties](shots/fans-properties.webp)

### Schedules, cost and IFC

The **Fan schedule** lists every fan with its room, kind, size, airflow, mounting, control, height and outlet, and the total airflow. The **Room extract check** lists every room whose use needs an extract (and every room with a fan) with its volume, the extract it needs and what its fans give. What it needs is the rooms' table of **MEP → Ventilation calculation…**, the same values ventilation reads (a room's own extract first): Lapin's are a bathroom 8 air changes an hour and at least 15 L/s (54 m³/h), a WC 6 and 7 L/s (25.2 m³/h), a kitchen 6 and 30 L/s (108 m³/h). These are indicative values; check them against the norm you design to.

A new type has the cost article `LAP-FAN`, counted per fan (Construction → Map articles… changes it).

IFC writes a fan as an **IfcFan** of an **IfcFanType** with its predefined type (PROPELLORAXIAL for a wall or window fan, CENTRIFUGALRADIAL for a ceiling fan, TUBEAXIAL for an inline one) and **Pset_FanTypeCommon** (NominalAirFlowRate, NominalPowerRate); the wall's opening as an IfcOpeningElement. Lapin reads them back as its own fans.

## Cable trays and trunking

The **Carriers and fans** group on the MEP tab draws what cables lie in: **cable ladders**, **perforated** and **solid trays**, **trunking** (a closed box with its lid) and **conduit**.

**Cable tray** (<kbd>CT</kbd>) draws a carrier as a run is drawn: click its points on the plan, Enter (or a click on the last point) finishes it. Its legs are laid at 45° steps, so it turns by 45° or 90°. The command line's bar chooses its type and its **elevation** (2.4 m above the storey by default). The types are the project's own and Lapin's built-in ones, grouped by kind: trays 100×60, 200×60, 300×60 and 400×100, a solid tray 200×60, ladders 300×100 and 600×100, trunking 40×40, 60×40 and 100×60, conduit Ø20, Ø25 and Ø32. The built-in sizes and limits are indicative: check them against the manufacturer's.

An end that lands on another carrier joins it: inside its length a **tee** (a **cross** where two meet it across from each other), at its end a **reducer** when the sizes differ. Each corner is a **bend** of the type's inside radius. Fittings are worked out from the carriers, never drawn by hand: move a carrier and they follow.

![A tray along the corridor turning north, a branch off it into the east room, trunking along the north wall](shots/mep-carriers-plan.webp)

Plans draw a carrier's outline and its dash-dotted centreline; a vertical leg's section crossed. Tags (Annotate → Tag) name its type, as for any element.

Select a carrier to change its type, its **elevation**, or a size of its own (**Width** and **Height**, a conduit's **Diameter**); **Save size as a type** keeps that size as a type of your own. Drag its handles to reshape it. Under **Levels** each point can take a level of its own (empty: the carrier's elevation): the carrier goes up or down there in a vertical leg, with a bend each way. Right-click an end's handle: **Connect to the carrier nearby** joins it to the trunk it touches (a tee there, and it follows the trunk when the trunk moves), **Disconnect this end** lets it go. The pencil beside its type edits the type itself (its name and size) for every carrier of it; a type Lapin shipped becomes your own.

**Cables in a carrier.** A cable run says which carrier it lies in: choose it under **Carrier** in the run's properties, or select the cable runs and use **Lay in carrier**, then click the carrier. The carrier shows its **fill**: the cables' cross-sections (each run's size is its cable's diameter) over the carrier's usable area, against its type's limit (indicative: 50 % for trays and ladders, 45 % for trunking, 40 % for conduit). A fill over the limit is marked.

![A tray's properties: its type, size and fill](shots/mep-carriers-properties.webp)

![The trays and the trunking in 3D: the open U of the trays with their bends and tee, the trunking's lid](shots/mep-carriers-3d.webp)

The **Cable carriers schedule** lists each carrier with its type, kind, size, storey, length, bends, tees, crosses and reducers and its fill, with totals by type. IFC writes a carrier as an **IfcCableCarrierSegment** (CABLELADDERSEGMENT, CABLETRAYSEGMENT, CABLETRUNKINGSEGMENT or CONDUITSEGMENT) of an **IfcCableCarrierSegmentType**, its fittings as **IfcCableCarrierFitting**s (BEND, TEE, CROSS, REDUCER) aggregated in it, its ports (CABLECARRIER) and their connections. The clash checks and opening voids see carriers as the other MEP elements.

## Coordination: opening voids and clash checks

Every opening in a wall, floor or roof can be a **void** of its own: a solid as large as the opening, through the whole thickness of its host, finishes included. Clash programs (Navisworks, Solibri, BIMcollab) test MEP against such voids with "completely inside": a pipe, duct or cable tray wholly inside a void passes, one that sticks out of it, or crosses a wall where there is none, is a clash. Lapin runs the same check itself.

**Manage → Clash detection → Openings for MEP** (one window with the clash tests) runs the check only when asked: nothing runs it by itself, neither an edit nor **Manage → Check**. Its **Settings** tab sets what the voids are made for (wall, door, window, floor and roof openings), how much bigger or smaller than their openings they are (**Void offset**), and the **Clearance** an MEP element must keep from a void's sides. **Run clash check** goes once through every pipe, duct and cable carrier — Lapin's runs and the segments of an imported MEP model alike, and an MEP model's own provisions for voids — and keeps what it found as the project's **clash report**, with the date it ran, until it is run again. When the model changes after that, the report says it is **out of date**. Its problems are grouped by kind and numbered, each number kept from one run to the next:

- **No opening**: it goes through the host where there is none;
- **Not cut: load-bearing or cut order**: no opening, because the runs' own openings (below) do not cut that host;
- **Opening too small**: it goes through an opening but stands out of it, the clearance included; **Short by** says by how many millimetres on the worst side;
- **Empty void** (with **Empty voids** ticked in **Settings**): a wall or floor opening nothing goes through (a stairwell is never one).

![The clash report: no opening, an opening too small and an empty void, each numbered](shots/mep-voids-check.webp)

Each problem is **To fix**, **Resolved** or **Ignored**, with a comment. A click on a row shows the pair in 3D, both selected (**alone in 3D** hides the rest for now); the arrows go to the previous and the next one. **Mark in view** (also **View → Clash marks**) draws each open problem in the plan, section or elevation in front as a red cloud with its number, on the screen only.

![The plan with the clashes marked: red clouds with their numbers](shots/mep-voids-clouds.webp)

**Make opening** cuts a bare opening round the element in the wall (round for a pipe or a cable, rectangular for a duct) or in the floor, its sides the clearance away and its size rounded up as the cut order's MEP rule says; **Enlarge opening** grows the opening that is too small. **Fix selected** does it for every ticked row, **Ignore** and **Reopen** set their status; each is one step to undo. The report then says it is out of date: run it again, and what is fixed is listed **Resolved** (**show resolved**). Its line then says at which run it was found resolved and how it is now: the opening it goes through and the run's size in it (**Resolved at the run of 04.11.2026 15:20: opening V1 200 mm, run 160 mm.**), or that the run no longer goes through; each run after that updates the sizes.

![Run again after the fixes: the two clashes resolved](shots/mep-voids-fixed.webp)

**BCF** turns the open clashes into remarks of type **Clash** with their viewpoints (**Manage → Model remarks…**) and saves them as a BCF file; run again, it updates the same remarks. **CSV** and **PDF** save the report as a list. **Manage → Check** only reads the report: its open clashes are warnings, and so is a report out of date.

### Runs that cut their own openings

The cut order (**Manage → Project settings… → Cut order**) holds MEP runs too, over walls, floors and roofs. With **Runs cut walls, floors and roofs** on, a run that crosses a wall, a floor or a roof cuts its own opening there: round for a pipe or a cable going square through, rectangular for a duct or a run at a slant, as large as the run's outside (its insulation, a gas pipe's sleeve) and the **Clearance** round it, rounded up to the step, never under the **Smallest opening**. The opening is not kept apart: it moves and grows with the run, and goes when the run goes or no longer crosses. It is a void like any opening (drawn, listed, checked), and the IFC export writes it as an **IfcOpeningElement** with **Lapin_ProvisionOpening** (and as a provision for void with **Opening voids** ticked), so a check run again finds nothing to report. A wall, floor or roof that ranks over the runs in the cut order (by its class or its material) is not cut, nor a load-bearing one (LoadBearing in its Pset_…Common) unless **cut them too** is ticked: the clash check reports them as **Not cut**. A demolished run cuts nothing, and where a run already passes through an opening none is cut. A system can say otherwise in **MEP → Systems…** (**Runs cut walls, floors and roofs**: as the cut order, yes, no). It is on in a new project; a project made before keeps it off until it is switched on.

In a curved wall the opening is found where the run meets the arc, its width measured along it; a rectangular one has radial sides, as a door's or a window's. In a roof it is cut in the slope the run passes through: upright for a pipe standing up (a vent), drawn out along its travel for one at a slant, as in a floor; the purlins and the ridge beam under the slope are not cut, and the clash check reports a run through them. Moving or resizing a run builds again only the walls, floors and roofs it crossed or crosses now, however large the model. Lapin's own IFC read back does not take these openings again when their runs come too (the runs cut them again, never twice); without their run (left out of the import, or a project whose runs cut nothing) each comes in as an opening of its host, so nothing is lost.

![MEP runs in the cut order](shots/mep-voids-cut-order.webp)

The **Voids** tab lists every void with its mark (V1, V2… storey by storey), its host, the door or window in it, its size and depth; a click selects its opening.

![The voids listed with their marks and sizes](shots/mep-voids-list.webp)

**View → Opening voids** with the 3D view in front draws them in 3D, translucent violet with their marks; a click on one selects its opening.

![The voids in the inner wall and the floor, with the pipes through them](shots/mep-voids-3d.webp)

With a plan, section or elevation in front, **View → Opening voids** draws them in that view instead, as a coordination drawing shows provisions for voids: cut where the view cuts them (a wall's opening through the wall's thickness, a floor's through the slab), seen where it sees them (a floor opening below the plan's cut, a wall's opening on the face an elevation looks at), dashed when a wall's opening lies under the cut or a floor's above it; each crossed corner to corner, with its mark and, under it, its size and a wall opening's bottom level (**400×200 +0.90**, **Ø200**). The engine draws them with the rest of the drawing, so sheets, the PDF and DXF (layer **VOIDS**) print them as the screen shows them.

![The plan with the voids: cut through the walls, the floor opening seen, each crossed and marked](shots/mep-voids-plan.webp)

A void's label stands beside it across its wall, clear of what is already drawn there: a door's swing, the door's or window's marker, other labels. Where both sides of the wall are taken it moves along the wall past the opening, else further out.

![A door's void: its label clear of the swing and of the door's marker](shots/void-label.webp)

To move a label, click it (or the void): that selects the opening, whose label shows a square grip to move it and a round one to turn it. Ctrl/⌘-click a grip to put the label back where it stands by default, or level again. A moved label is kept by that view, along and across the wall from the void's middle, so it follows the opening when the wall moves; sheets and PDF print it where you put it.

![The void's label moved by its grip](shots/void-label-moved.webp)

It is a setting of the view, also in its properties (**View → View settings**): **Opening voids**, and **Void sizes** for the size under the mark. Views draw none by default; the **Coordination** view style (**Manage → View styles**, chosen as the view's **Style**) draws them in every view that takes it. Their lines are the **Voids** category: their pens and colours in **Manage → Object styles** (cut, projection, hidden, overhead lines), shown or hidden per view in **View → Visibility / Graphics…**.

To hand the voids to a clash program, tick **Opening voids** in **File → Export → Export IFC, Fragments or BOS…** (or **Export 3D…**). In IFC each void is an **IfcBuildingElementProxy** of type **PROVISIONFORVOID** with **Pset_ProvisionForVoid** (Shape, Width, Height, Diameter for a round one, Depth) and Lapin's **Lapin_OpeningVoid** (its mark, kind, host, opening and offset), related to its host; the openings themselves stay IfcOpeningElements as always. Each void keeps its GlobalId from one export to the next, so the clash program follows it. In a mesh export they are a group of their own, **Opening voids**. Without the box ticked, the exports are as they were.

## MEP Pro

The engineering on the network — the demand each run carries and the size that takes it, the checks (open ends, tight bends, drainage falls, overloaded sources), the laying rules by material (copper at 45° steps, PVC turning 45° at most), radiators proposed under windows, routes suggested around the walls, a run's profile and a system's isometric — is in the **Lapin MEP** edition, which adds the **Engineering** and **Assist** groups to this tab.
