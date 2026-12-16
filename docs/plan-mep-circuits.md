# Electrical circuits as records of their own, runs carrying several (forum topic 451, post 7)

Decisions 3679–3683 (16.12.2026). Open module `mep`, no premium code.

## Design note

**What Mike asked (post 7).** (1) a run carries several electrical circuits, wherever it is, not only when it leaves a consumer unit;
(2) the electrical data (load, voltage, cable, protection) belong to the circuit, not to a run, and a circuit has its own record
(IfcDistributionCircuit), apart from the electrical system (IfcDistributionSystem): a system (Kitchen) holds several circuits
(the kitchen's lights, the oven's line); (3) some of a circuit's values are sums: its cable length is the lengths of the runs that
carry it, its power the devices connected to it; its nominal voltage is a fixed value; (4) a device is assigned to a circuit, not
to a system.

**What was there (decisions 3258–3260, 3269–3273, 3369–3373).** `ElectricalCalc` derived every circuit from the network on each
ask: a board (a node of role `panel`) started one circuit per run on its ports (its *home run*; a run reaching another board on an
incoming port or by its end was the feeder), with everything reached from it through runs, tees, boxes and switches up to another
board. The circuit's data (name, use, phases, cos φ, demand factor, section, conductor, drop limit, installation, protective device)
were attributes of the home run (`mep.setCircuit {runId}`); a run belonged to one circuit at most; a device to whichever circuit
reached it. IFC: an IfcDistributionCircuit per circuit, GlobalId derived from the home run (`<home>/circuit`), its protective device
an IfcProtectiveDevice (`<home>/device`); Lapin's sets on the board, the home run and each run.

### What is stored

- **A circuit record**: an entity of class `IfcDistributionCircuit` (module `mep`, a resource, not kept by templates), its id a
  GlobalId, its **name** the entity's name (`C1`, `C2`… by default, unique in the project). Attributes: `systemId` (the electrical
  system it belongs to: IFC decomposes a distribution system into circuits by IfcRelAggregates), `boardId` (the board it leaves;
  none: the board its runs reach, else none), and its own data, each over its system's values as before: `use`, `phases`, `voltage`
  (nominal, V; empty: the system's U₀ single phase, U three phase), `cosPhi`, `demandFactor`, `section`, `conductor`, `dropLimit`,
  `method`, `grouped`, `ambient`, `protection`, `rated`, `curve`, `breaking`, `residual`. `legacyHome` on a circuit made from an
  older project's home run (its protective device keeps its GlobalId).
- **Run → circuits**: a list on the run, `circuits: [circuitId…]` (any number, any electrical system's). A list rather than an
  IFC relationship in the model: `IfcRelAssignsToGroup` is the platform's group relationship, one group per element
  (`Groups.cs`), which a run in several circuits cannot be; IFC still writes the membership as IfcRelAssignsToGroup on export.
  A circuit deleted by any means leaves ids no reader counts (each read keeps the ids of live circuits only).
- **Device or node → circuit**: `circuitId` on the node (a socket, a light, a switch, an appliance; a sub-board is never a load
  of a circuit's record, it is reached). A device in a mounting box without its own takes its box's.
- A run's own `section` and `conductor` count only while it carries one circuit (on a run of several each circuit's cable is its
  own); its `method`, `grouped` and `ambient` are how the run is laid, for every circuit on it.

### What is derived (on every ask, never stored)

- A circuit's **runs**: those listing it. Its **length**: the sum of their lengths as built.
- Its **loads**: the devices assigned to it, and a load left unassigned that only its runs reach (so drawing runs, putting them on a
  circuit and placing sockets on them is enough); a load reached by several circuits' runs and assigned to none is counted by none
  and listed as unreached. Connected and demand load, current, the voltage drop **along its own runs** from its board, piece by
  piece (each piece carries the demand current of what of this circuit lies beyond it), the farthest load, the checks (ΔU, cable,
  Ib ≤ In ≤ Iz) as before. A load assigned to it that its runs do not reach counts in its load and current and is listed
  (*not on its runs*); its drop is not known.
- Its **nominal voltage**: its own, else the system's (U₀, or U three phase); the current and the drop's percentage read it.
- **Grouping**: a run carrying several circuits groups them; a cable's grouping is the run's own, else the larger of the number of
  circuits the run carries and the circuit's own.
- **Where no record exists** the old behaviour is the default (extend, never break): each run leaving a board that carries no
  circuit record still starts a derived circuit as before, with its data on its home run, its GlobalIds as before; a derived
  circuit's tree stops at runs that carry records.
- A board's circuits: the derived ones and the records whose board it is; its demand and diversity as before.

### Commands (each one undo step)

`mep.createCircuit {systemId, name?, boardId?, runIds?, ids?, fromRunId?}` (with `fromRunId`, the derived circuit whose home run it is
becomes a record), `mep.deleteCircuit {id}` (its runs and devices let go), `mep.assignCircuit {circuitId, ids}` (runs add it, nodes and
devices take it), `mep.unassignCircuit {ids, circuitId?}` (without `circuitId`: every circuit), `mep.setCircuit {circuitId | runId, name?,
boardId?, voltage?, …}` (with a derived circuit's home run, as before, the circuit becomes a record first; with any other run, only
the run's own section, conductor and installation), `mep.moveCircuit {circuitId, systemId}`; renaming is `mep.setCircuit {name}` or
the core rename. Guests: an editor guest of a shared session runs any `mep.*` command (`EngineDispatcher.AllowedRemote` lets every
`doc.execute` of an editor through, the host-only namespaces excepted); a viewer none. The command catalogue lists them.

### Older projects (`CircuitsUpgrade`, an `IProjectUpgrade`)

A project whose home runs carry circuit data (any of `circuit`, `use`, `phases`, `cosPhi`, `demandFactor`, `section`, `conductor`,
`dropLimit`, `method`, `grouped`, `ambient`, `protection`, `rated`, `curve`, `breaking`, `residual` on a run that is the home of a
derived circuit) opens with each such circuit a record: its id the GlobalId the circuit was exported with (`Step.Guid("lapin",
"<home>/circuit")`), its name the old one, `legacyHome` the home run (its device keeps `<home>/device`), the data moved off the home
run, its runs listing it, its loads assigned. The numbers stay the same (a test computes a project both ways). A circuit with no
data set stays derived, with its GlobalIds. Idempotent: no data on a home run, nothing to do.

### IFC

- Export: each record an IfcDistributionCircuit (ELECTRICAL, LIGHTING by its use), its id its GlobalId, `Lapin_ElectricalCircuit` on it,
  its members its runs, its loads and its protective device (IfcRelAssignsToGroup), and its system **aggregating** it
  (IfcRelAggregates, the system's GlobalId-derived relationship); a run of several circuits writes one `Lapin_ElectricalRun` with
  the circuits' names, their number and its length. Derived circuits as before.
- Import: a cable segment made a native run (`mep.convertToRuns`, decisions 3330–3335) brings the IfcDistributionCircuits its file
  assigns it to as records with their GlobalIds and names (LIGHTING → use lighting), in the run's system, the run listing them; a
  Lapin file exported and converted back keeps its circuits.

### Not in this stage

Editing the IFC class and properties of a mounting box, a run or a part (post 7, point 1) is a separate stage. What exists: a
node's and a node type's own parameters in property sets the user names (decisions 2323–2326, docs/user/mep.md *Your own data on a
node*), a node type's IFC class by its role (Device types…), a mounting box's role and modules, the Parts editor's parts made nodes
with ports; a run's class follows its system's service. Not yet: choosing a run's or a box's IFC class or predefined type, property
sets on runs, a box's parts' classes.

## Stages

- **(a) Engine model and commands.** `Electrical/Circuits.cs`: the record, the commands, the upgrade. xUnit `MepCircuitTests`.
- **(b) Derived values and outputs.** `ElectricalCalc` walks records along their runs; Properties (`mep.electricalOf`), the
  schedule (System and Runs columns), IFC (records, aggregation, sets), conversion from IFC.
- **(c) Interface.** A run's Properties list its circuits (add, remove, new); a device's or box's its circuit; a circuit's
  Properties (its results and data, its system, its board); MEP → Circuits… (create, rename, move to a system, delete, select);
  translations; the guide (docs/user/mep.md, ro) and its scene.
