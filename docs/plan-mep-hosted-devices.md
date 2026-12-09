# Hosted devices: lights, switches, outlets and equipment on walls, ceilings and floors: plan

Asked on the forum, topic 329 (mxw, 01.12.2026). He wants devices that sit on a host: lighting fixtures, switches, power outlets, and architectural or interior equipment, on walls, ceilings or floors. He also wants:

- 2D plan symbols kept in step with the model, in floor plans and in reflected ceiling plans (RCPs), shown whatever the cut-plane height;
- 3D bodies at the exact mounting height;
- automatic elevation tags;
- 2D arcs from switches to lights;
- quantity schedules;
- devices that stay in place when walls, ceilings or rooms change.

The drawings he wants out of it are lighting plans and RCPs, switch-to-light layouts, power outlet plans, and equipment and appliance layouts.

**The user's decision:** this goes in the **open `mep` module**, not in the premium `mep-pro`. The premium module gets only hooks (lux calculations and circuit sizing, later).

This is a plan, not an implementation. Nothing in `engine/` or `ui/` was changed. File references are to `main` at 35b7e7596.

**The short answer.** Most of what he asks for already exists without a host:

- the outlet, light and switch roles, with their ports and default heights;
- symbol sets, including the user's own symbols;
- reflected ceiling plans;
- tags with tokens;
- the equipment schedule;
- the exhaust fans, which already snap to a wall face or a ceiling.

What is missing is the **host relation**: a device whose place is measured on a wall face, a ceiling or a floor, and is worked out again when that host changes. Architecture already does this for balconies (`wallId` + `along`) and sunshades, using the platform's followers for split, delete and transform. Six stages build on that. The first useful one is S1 + S2: hosted lights, switches and outlets, with their plan and RCP symbols.

---

## 1. What exists today (verified)

- **Roles** (`engine/src/Modules/Mep/Lapin.Mep/Roles.cs:117-120`):
  - `outlet`: `IfcOutlet` POWEROUTLET, 80×40×80 mm, 0.30 m;
  - `light`: `IfcLightFixture` POINTSOURCE, 0.20×0.20×0.10 m, 2.40 m;
  - `switch`: `IfcSwitchingDevice` TOGGLESWITCH, 1.10 m, `inline`, with an `in` and an `out` port.

  The height is `Role.Elevation`. It is the box's **bottom** over the **storey's level** (`Nodes.Elevation`, `Nodes.ToWorld`, `Nodes.cs:31-40`).
- **A node** is an entity with `role` and `systemId` (`Nodes.IsNode`). It stores `x`, `y`, `rotation` and `elevation`. It always belongs to a system: `mep.placeNode` takes `systemId` and joins an endpoint by a run only with `connect: true` (`MepModule.cs:86-96`).
- **Exhaust fans**, our closest precedent (`Fans/ExhaustFans.cs:14-20, 100-117, 236-242, 277-300`):
  - a wall fan snaps to the face of the nearest wall within 0.6 m, front to the room, 2.1 m up;
  - a ceiling fan goes under the room's ceiling, using `Rooms.HeightOf`;
  - both are found "by where it is, never by an id". So nothing follows the wall afterwards.
- **Hosting in architecture.** These are the patterns to reuse:
  - Balconies keep `wallId` + `along` and rebuild their frame from the wall on every ask (`Balconies/BalconyModule.cs:186-266`, `BalconyBuilder.Frame`).
  - `HostedParts : ISplitFollower` puts sunshades, balconies and painted finishes on the part they fall on when a wall is split (`HostedParts.cs`).
  - `HostedOpenings : IHostedPlacement` slides a door or window along its wall, or moves it into the wall it lands in, when it is moved on its own (`HostedOpenings.cs`).
  - `Openings.FrameOf(m, wall, along)` gives start, direction, left normal, base and the faces' offsets `YMin`/`YMax`, curved walls included (`Openings.cs:498-505`).
- **Platform hooks** (`Lapin.Platform`):
  - `ISplitFollower` (`PathEdits.cs:43`);
  - `IDeletionFollowers` (`CopyLinks.cs:36`; rebar lets go of a deleted host, `Lapin.Rebar/RebarHosts.cs`);
  - `IHostedPlacement`, `ITransformFollowers` and `IElementUpdate` (`Placement.cs:64-146`);
  - `ICommandFollowUp`: after every command, in its undo step, with the edit's changes (`Module.cs:277-286`).
- **Plans.**
  - A plan item with `Heights` is drawn as overhead or beyond when it lies outside the cut's reach. Items without `Heights` are drawn whole wherever they are (`Module.cs:549-566`, `Views.cs:588-590`).
  - An RCP is a plan with `look: "up"` (`Views.cs:2046-2051`). It ignores `Heights`.
  - `IPlanInView` lets a module filter its items per view. MEP already uses it for coverage circles (`MepTags.cs:318-327`).
  - Every MEP class has one Visibility / Graphics category, `mep` (`Lapin.Drawing/LineStyles.cs:75-101`). Subcategories exist for walls, rebar and so on (`VisibilityGraphics.cs:23-29`).
- **Symbols.**
  - A symbol set maps each role to Lapin's coded drawing, to a project symbol (drawn with Drafting, then **Save as symbol**), or to a definition inside the set. Symbols are sized on paper or on the model (`MepSymbols.cs`, `SymbolSets/iso.json`, `ro-stas.json`).
  - Device symbols are already paper-sized (`docs/user/mep.md:109`).
  - Ceiling terminals keep their symbols whole over the cut (`docs/user/mep.md:107`).
- **Tags and fields.**
  - MEP tag types: `{mepSize}`, `{mepSlope}`, `{mepRise}`, `{mepDutyText}` (`MepTags.cs:12-30`). `mep.tagSystem` places them without overlaps.
  - The scopes `host.…` and `room.…` exist for fields and formulas (`ParamScopes.cs:8-40`). `host` is built in for doors, windows and openings today.
  - Levels are formatted by `Standards.FormatLevel` (`docs/plan-level-datums.md`).
- **Schedules.** `mep-equipment` (`MepSchedules.cs:9-34`) has the derived fields role, system and duty.
- **Ceilings.**
  - A false ceiling (`Ceilings.cs`) can carry light panels and diffusers in its grid cells, as **parts of the ceiling**, not as elements (`Ceilings.cs:61-70, 421-435`).
  - Rooms know their finished floor and their finished ceiling height (`Rooms.MeasuresOf`, `RoomMeasures.FinishedHeight`/`FloorFinish`, `Rooms.cs:128-155`).
- **Lights in 3D.**
  - A `light` node lights the Medium and Realistic views. Its data is its own over its type's (`Lapin.Platform/Lighting/Lights.cs:171`).
- **IFC.**
  - The writer places every element relative to its storey. Ports are nested (`IfcRelNests`), connections are `IfcRelConnectsPorts`, and systems are `IfcDistributionSystem` with `IfcRelAssignsToGroup` (`docs/plan-mep.md`, Progress, stage 1).
  - `IfcExport.Connections` writes `IfcRelConnectsElements` for an element that names another one it stands by, and reads it back (`IfcExport.cs:86-91`; used for a kerb by its hardscape).
  - `IfcDistributionCircuit` is known to the schema tables (`IfcModel.cs:171`, `Lapin.Ids/IfcAttributes.cs:48`), but nothing writes it yet.
- **Furniture** (`docs/plan-furniture.md`) snaps its back to a wall face when placed, but it is not hosted.
  - The kitchen's fridge, dishwasher and oven are units of the casework (`IfcFurniture`).
  - Architectural sanitary fixtures are furniture, written with `exportAs` as `IfcSanitaryTerminal`.

## 2. The host relation

### 2.1 What is stored

A hosted device is an MEP node, so it keeps everything nodes have: ports, system, tags, schedules and IFC class. It adds:

| Key | Meaning |
|---|---|
| `host` | The host's id: a wall, a slab, a false ceiling (`LapinCeiling`/`IfcCovering` CEILING), or a room (its finished ceiling or floor when nothing else is there). |
| `hostFace` | On a wall: `left` or `right` (of its axis, as `FrameOf.Left`). On a slab or ceiling: `under` (the soffit) or `top` (the floor). |
| `along`, `offset` | **Wall:** `along` is metres along the axis from its start; `offset` is 0 on the face (positive stands proud). **Ceiling, slab, room:** the device keeps its own `x`, `y` (a surface has no "along"). |
| `mount`, `mountFrom`, `mountAt` | **Wall devices:** the height `mount` (m). `mountFrom` is `floor` (the finished floor of the room at the device; the default), `level` (the storey's level) or `ceiling` (down from the finished ceiling). `mountAt` is `centre` (the default, the box's axis, as electricians measure) or `bottom`. **Ceiling devices:** `mount` is the drop below the underside (0 = surface; a pendant's cable length). |
| `x`, `y`, `rotation`, `elevation` | Kept, but **derived**: written back from the host after every command that changed it (§2.3). Every reader that exists today (ports, runs, `Nodes.ToWorld`, tags, schedules, the 3D) stays as it is. |

An unhosted node keeps today's meaning: `elevation` is its bottom over the storey. Nothing about it changes, so no `IProjectUpgrade` is needed. A project without hosted devices opens and saves exactly as before.

### 2.2 Where the frames come from

`Lapin.Architecture` owns walls, slabs, ceilings and rooms, and `mep` already requires it. It gets one small public API, `HostFrames`:

- `WallPoint(m, wall, face, along, offset, height, from, at)` → the world point, the rotation (the device's front off the face) and any problems: past an end, in an opening, beyond the top. It uses `Openings.FrameOf` for the face (`YMin`/`YMax` of its layers), so a thicker wall or another layer set keeps the device on its face. Curved walls go through the same frame.
- `FinishedFloorZ(m, storey, p)` and `FinishedCeilingZ(m, storey, p)`. These read the room under `p` (`RoomFinishes`, `Rooms.HeightOf`), then the false ceiling or slab above. They are read on every ask, never stored.
- `UndersideZ(m, host, p)` and `TopZ(m, host, p)` for a slab or ceiling at a plan point. Sloped floors are included (`docs/plan-floor-slopes.md`).
- `HostAt(m, storey, p, kind)` → the host a click falls on: a wall face within 0.6 m (as `ExhaustFans.FaceNear` does, which then moves onto `HostFrames`), the ceiling or slab above `p`, or the floor under it.

Furniture can use the same API later (wall cabinets, mirrors, grab bars; §8), without depending on `mep`.

### 2.3 When the host changes

The source of truth is the host-local placement. One `HostedDevices` class in `mep` registers these followers:

| What happens to the host | What the device does | Hook |
|---|---|---|
| Moved, turned, mirrored (`element.transform`) | Carried: `along` kept, `x`/`y`/`rotation` rewritten. Its runs follow through the existing refollow. When the device is in the same selection, it is not carried twice. | `ICommandFollowUp`, plus `ITransformFollowers.Before` to note which hosts move |
| Thickness, layers or face changed; wall made taller or lower; floor finish or ceiling height changed | Stays on its face at its `mount` from its reference: the absolute z moves with the finished floor. | `ICommandFollowUp` (any host in `edit`'s changes) |
| Wall end trimmed, extended or stretched, its axis on the same line | Keeps its **world** point: `along` is measured again from the new start. If it now falls off the wall, it stays at the end and shows a problem. | `ICommandFollowUp` (compares the axis before and after) |
| Wall reversed (start ↔ end) | `along` becomes `L − along`, and the face swaps sides, so it does not move. | same |
| Split | Goes to the part its `along` falls on, re-measured, as `HostedParts` does. | `ISplitFollower` |
| Deleted | **Lets go**: stays where it is, unhosted, with `elevation` frozen. It is listed under "Unhosted devices" (default; open question 3). Undo brings the host back with it. | `IDeletionFollowers` |
| Ceiling deleted, room's ceiling remains | Moves to the room's finished ceiling, then to the slab above. | `IDeletionFollowers` |
| A door or window is later placed over a wall device | A problem on the device ("in the opening of D3"), listed by Open ports' sibling check. The device is not moved. | geometry diagnostics |

The device's id and GlobalId never change: it is updated, never rebuilt. The follow-up looks only at hosts in the command's changes (`edit`), through a `host → devices` index built per revision. So it costs nothing on a command that touches no host.

The device's own moves:

- An `IHostedPlacement` like `HostedOpenings`. A move slides the device along its host, or moves it into the wall it lands on (the face nearer the point). A copy keeps the host.
- `ElementRise` changes `mount` (a 3D move up or down).
- Grips: slide along the face, and a height grip in 3D and in elevations.

### 2.4 IFC

IFC4 offers several ways to link a device to its host. We pick one and justify it:

- **`IfcRelContainedInSpatialStructure`** to the storey. This is unchanged. IFC4 lets an element be contained in one spatial structure only. The room is reached by geometry (the `room` scope), not written as containment. Writing `IfcRelReferencedInSpatialStructure` to the space as well is optional (open question 9).
- **`IfcRelConnectsElements`**, with RelatingElement the host, RelatedElement the device, and Name `Mounted on`. IFC4 defines it as a physical connection between two elements, with optional connection geometry. That is what a device screwed to a wall is, and it adds nothing to the wall's own decomposition or quantities. It goes through the existing `IfcExport.Connections` mechanism. That mechanism grows from one class and key to a list of classes, or to a small `IIfcConnections` service the module registers, so the device classes can share the key `host`. The import reads it back when `Lapin_Intent` does not name the host, as it does for kerbs.
- **Not `IfcRelNests`.** In IFC4 it is ordered decomposition (ports, parts of a whole), so it would make the device a part of the wall.
- **Not `IfcRelAggregates`.** Same problem, and the wall's quantities would take the device in.
- **Not `IfcRelVoidsElement`/`IfcRelFillsElement`.** They need an opening. They are kept for a flush box's recess, a provision opening of its own (later, §7).
- **`IfcLocalPlacement`** stays relative to the storey, as for every element Lapin writes. Placing relative to the host would be legal, but it would be the only exception in the writer, and several viewers handle nested placement badly. The host relation is carried by the relationship and by the intent.
- **`Lapin_Intent`** carries `host` (its GlobalId), `hostFace`, `along`, `offset`, `mount`, `mountFrom` and `mountAt`. A Lapin file brings the devices back native and hosted. A foreign IFC's devices stay references, by the fidelity rule (`RecognitionFidelity`). Recognising them as hosted devices is a later recognition stage.

## 3. Mounting height

- **The default reference** for wall devices is the **finished floor** of the room the device is in. A Romanian or European electrical drawing gives "h = 1.10 m" from the finished floor. Where no room or finish is found, the storey's level is used, and the properties panel says which one it used ("from the finished floor of Bedroom 2 (+0.08)").
- `mountAt: centre` is the default (the box's axis). `bottom` is offered for equipment (a wall cabinet's underside, a boiler's bottom).
- **Defaults per role or type** are data and indicative (the norms are the user's own): outlet 0.30, switch 1.10, wall light 2.00, kitchen outlet 1.10, data 0.30, TV 1.20 (`from: floor`); ceiling light 0 under the ceiling. The type holds the default (§5.1). The element may override it. The properties panel shows where each value comes from, as MEP's three levels already do.
- **An absolute level** is derived for tags: `{mountLevel}` = storey elevation + reference + mount, through `Standards.FormatLevel`, so the level datums apply.

## 4. Drawing: plans, RCPs, 3D

### 4.1 Which view shows what

- **Device plan items carry no `Heights`.** They are drawn whole at any cut-plane height, which is what he asked for. A view style option, **Devices above the cut**, can be `whole` (default), `dashed` (with `Heights` set to the device's z, so the existing overhead rule dashes them) or `hidden`.
- **RCP (`look: up`).** `MepPlanInView` already gets the view, and it filters per category:
  - ceiling-hosted devices and wall lights: shown;
  - switches: shown when the view's **Switch legs** are on (lighting layouts usually show switches with their arcs);
  - outlets, data outlets, floor boxes and appliances: hidden.

  It is a rule per Visibility / Graphics subcategory, not code per view, so a user can show outlets in an RCP too.
- **Floor plan.** Every device is shown. Ceiling devices are drawn whole, as ceiling terminals are today (`docs/user/mep.md:107`).
- **Visibility / Graphics.** The `mep` category gets subcategories: `lighting`, `power` (outlets, floor boxes), `switching` (switches, dimmers, sensors), `data`, `appliances` and `switchLegs` (the arcs). They go in `VisibilityGraphics.SubcategoriesOf`. Lighting plans, power plans and RCPs are then view styles or graphics sets:
  - **Lighting plan**: RCP, lighting + switching + switchLegs;
  - **Power plan**: floor plan, power + data + appliances, lighting halftone;
  - **Equipment layout**: floor plan, appliances + furniture.

  These ship as the built-in MEP sets beside the existing MEP view style.

### 4.2 Symbols

- **Wall devices' orientation.** A wall device's symbol has its insertion point on the face and its +x along the face. Its "front" points into the room, so IEC 60617-11 outlet and switch symbols touch the wall and open into the room, as drawn by hand. This is the node's `rotation`, derived from the face.
- **An entry per view kind.** A symbol set entry for a role may now hold a `plan` and an `rcp` entry; without `rcp`, the plan one is used. A downlight is a circle with a cross in plan and may be a filled circle in the RCP, as the set says. `MepSymbolEntry` gains one optional key, so old sets read the same.
- **Built-in symbols** (coded, ISO/IEC set, paper-sized):
  - lights: point, downlight, linear, wall light, pendant, emergency (with the self-test mark);
  - switches: one-way, two-way, intermediate, two-gang, dimmer, push button, motion sensor;
  - outlets: single, double, with earth, IP44, three-phase, cooker outlet, data (RJ45), TV, telephone;
  - floor box, junction box.

  The Romanian STAS set (`ro-stas.json`, pending) lists these roles as needed.
- **Drawn by the user** (the standing principle: configurable by drawing). This already works for any role: draw it with Drafting, **Save as symbol**, then pick it in **Symbol sets…** for the role. Two additions: a **type** may name its own symbol, which overrides the set for that type only; and a symbol's attributes may read the device's fields (`{mount}`, `{type.mark}`), so a symbol can carry its own height text if the office draws it that way.

### 4.3 3D bodies

- **A body by kind, coded, low-poly**, from the type: a switch or socket plate (86 × 86 × 9 mm, the box behind it in the wall when flush), a downlight's disc and trim, a pendant's cable and shade at its drop, a linear's profile and length, a wall light's backplate and shade, a floor box's lid, an appliance's box. This replaces today's box-with-stubs.
- **Flush or surface** (`mounting` on the type). A flush device's plate is on the face, and its box is drawn inside the wall (hidden in 3D, seen in sections). It cuts nothing until the recess stage (§7).
- **The user's own body**: a type may take a Studio solid as its body, as furniture's models do (open question 7). Its ports are placed once on the type.
- **Lights still light** the 3D views from their type's light data, as today.

## 5. Types, tags, switch legs, schedules

### 5.1 Device types

`IfcLightFixtureType`, `IfcOutletType`, `IfcSwitchingDeviceType` and, later, `IfcElectricApplianceType`, through `IfcRelDefinesByType`. A type's `spec` holds:

- kind, which picks the body and the symbol;
- size;
- mounting: `wall`, `ceiling`, `pendant` or `floor`;
- the default height and its reference;
- flush or surface;
- gangs (switches) or sockets (outlets);
- IP rating;
- power (W);
- light data: lumens, colour temperature, distribution (the existing `Lights` fields);
- an optional symbol and an optional body.

Built-in types are indicative. The user makes their own with **Device types…**: a type from a kind, or a duplicate, with the engine's preview (plan, RCP and front), as for fan types and furniture types. Roles stay what they are. The type adds data and does not replace the role, so existing nodes need nothing.

### 5.2 Elevation tags

- **New fields:**
  - `{mount}`: the height as a length, "1.10";
  - `{mountFrom}`: "FFL", "SSL" or "UCL"; the abbreviations are local notation, so the user can edit them (a standing principle);
  - `{mountText}`: "h=1.10 FFL";
  - `{mountLevel}`: "+1.18";
  - `{switchLeg}`: "a", "b";
  - `{gangs}`.

  They are registered as `DerivedFields` on the device classes. The `host` scope is extended to hosted devices, so `{host.name}` and `{host.FireRating}` work.
- **A tag type, "MEP device height"**, with the text `{mountText}`, comes with the module and is the project's own to change. Ceiling devices default to `{type.mark}`.
- **`mep.tagDevices`** (`viewId`, optional `filter`: role, type, system) tags every device in the view with no tag yet. It reuses `MepTags`' candidate placement (eight directions, fewest crossings). Tags are live: a height change reads through.

### 5.3 Switch legs (switch → light arcs)

A switch leg is a **logical switching relation**, not a cable. Cable runs stay what they are (`Runs`), drawn or not.

- **Model.** A leg is an `IfcDistributionCircuit` entity (IFC4: a subtype of `IfcDistributionSystem`, PredefinedType `LIGHTING`). Its attributes: the `letter` ("a"), `switches` (one; two for two-way; more with intermediates), and the gang each switch uses. The lights are assigned by `IfcRelAssignsToGroup`, written as is. A light may be in a leg and in its electrical system at once (IFC allows several groups).
- **IFC.** The circuit is written with `IfcRelAssignsToGroup` (switches + lights) and `IfcRelServicesBuildings`, like systems. No `IfcRelConnectsPorts` is invented: ports connect only where a cable is modelled.
- **Commands.**
  - `mep.switchLights` (`switchId`, `gang?`, `lightIds[]`, `letter?`): makes or extends a leg. The letter is the next free one in the switch's room, or the storey's.
  - `mep.unswitch`.
  - `mep.twoWay` (adds a second switch to a leg).
  - Each is one undo step. Deleting a switch or light removes it from its legs (`IDeletionFollowers`), and an empty leg goes.
- **Drawing.** Plan items of the leg, derived on every ask and never stored:
  - an arc from the switch to the nearest light, then light to light, by a shortest chain (deterministic);
  - the bulge is a fixed share of the chord, on the side away from the switch's wall (so it does not run along the wall);
  - drawn by `Lapin.Geometry/Chords`, in the `switchLegs` subcategory's pen (thin, dashed);
  - the letter beside the switch and beside each light, paper-sized.

  When a switch or light moves, its arcs follow, because they are derived. Two-way switches get an arc between the two switches as well.
- **Tool.** **Switch lights** (MEP tab, Electrical group): click a switch, then the lights (or a box around them). Enter ends it. A second gang is chosen in the bar.

### 5.4 Schedules and quantities

- **`mep-devices`**, an `IScheduleSource`. One row per device, or grouped by type, room or storey with counts:
  - type, mark, role and IFC class;
  - room (the `room` scope), storey;
  - host and face;
  - height and reference;
  - mounting;
  - power (W) and sum;
  - switch leg.
- **Templates:**
  - "Lighting schedule" (by type: count, W, lm);
  - "Power outlets by room" (room × type counts);
  - "Switches by room";
  - "Devices by storey".

  They are made through `architecture.createSchedule`, as `mep-equipment` is.
- **Cost.** A type can carry estimate items (per piece) through the `cost` module, like furniture types do.
- **Unhosted devices** and **Devices with problems** (in an opening, past their wall's end) go in a check list beside Open ports.

## 6. The interface

- **MEP tab, a new Electrical group.** The existing node tools for outlet, light and switch move into it and gain hosting: **Light**, **Switch**, **Outlet**, **Data outlet**, **Floor box**, **Appliance**, **Switch lights**, **Device types…**, **Tag devices**. Each keeps its letters. Placing does not join a run (`connect: false`).
- **The command bar** while placing:
  - the type;
  - **Host**: `auto`, `wall`, `ceiling`, `floor` or `free`;
  - the height and its reference (`from floor`, `from level`, `from ceiling`);
  - for walls, **Offset** from the face.
  - `auto` picks a wall face within 0.6 m in a floor plan, the ceiling above in an RCP, and, in 3D, the face clicked.
  - A preview shows the symbol on the face and the height label.
- **3D placing.** Click a wall face, ceiling or floor in the 3D view. The picked point gives `along` and the height directly, rounded to the snap step. This uses the face picking Studio's on-face tools already use.
- **Layout helpers** (open, plain geometry):
  - **Along a wall**: N outlets from a point at a spacing, or at the ends and every X m;
  - **Lights in a room**: rows × columns centred in the room's net outline, at the ceiling, or at the false ceiling's grid cell centres.

  Lux-driven layouts are `mep-pro`'s, through a hook `MepHooks.LightingLayout` (later).
- **Properties (the inspector's MEP section).** Host (a link that selects it, **Pick host**, **Unhost**), face (**Flip side**), along, offset, height + reference (with the resolved absolute level), type, switch legs (with Remove).
- **Grips**: slide along the face; the height in 3D and in elevations or sections; a flip arrow for the face.
- **Ports.** A device left without a cable is a normal state in a layout plan. **Open ports** gets the filter "include unwired devices", off by default, so 60 outlets are not 60 problems.
- **Strings.** Every new string goes in all the languages of `ui/src/i18n` (da, de, el, es, fr, it, lo, lt, pl, pt, ro, ru, sv, th, uk, zh, and English).
- **Platform registries.**
  - The new commands go in the command catalogue (`node scripts/command-catalogue.mjs`), so Python, MCP and the graphs get them.
  - The editing ones go in `EngineDispatcher.AllowedRemote` (a guest may place devices).

## 7. Stages

Each stage is tests first, then code; the tests are listed per stage.

| Stage | What | Effort |
|---|---|---|
| **S1** | **Hosted core (engine).** `HostFrames` in architecture. The host keys on nodes. `mep.placeDevice` (role or type, `host`/`auto`, face, along, height, reference). `mep.setHost`/`unhost`. `HostedDevices` followers (follow-up, split, delete, hosted placement, rise). `x`/`y`/`rotation`/`elevation` derived. IFC `IfcRelConnectsElements` + intent, round trip. | **M**, 4–5 days |
| **S2** | **Plans, RCP, UI.** Device symbols oriented on the face. Drawn whole at any cut, plus the style option. RCP filtering through `MepPlanInView`. The `mep` subcategories. The Electrical group, the bar, 3D placing, grips, properties. The built-in Lighting / Power / Equipment sets. Guide page and scene. | **M**, 4–5 days |
| **S3** | **Device types, bodies and symbols.** The four type classes, the `spec`, **Device types…** with the engine preview. Coded bodies by kind, flush or surface. The ISO/IEC symbols listed in §4.2, `rcp` entries, and a type's own symbol. | **M**, 4 days |
| **S4** | **Elevation tags.** The fields, the tag type, `mep.tagDevices`, `host` scope for devices. | **S**, 1–2 days |
| **S5** | **Switch legs.** `IfcDistributionCircuit` LIGHTING, `switchLights`/`unswitch`/`twoWay`, derived arcs and letters, the tool, IFC, followers. | **M**, 3–4 days |
| **S6** | **Schedules and layout helpers.** `mep-devices` and its templates, the cost hook, the check lists. Along a wall; lights in a room. | **S**, 2–3 days |
| **S7** | **Equipment and appliances.** `IfcElectricAppliance` / `IfcAudioVisualAppliance` / `IfcCommunicationsAppliance` roles and types (wall, floor, worktop). An "appliance point" on furniture's kitchen units (their fridge or oven asks for an outlet; the outlet's position is offered, not forced). Hosting furniture's wall-hung kinds, if the user wants it (open question 6). | **M**, 3–5 days |
| Later | Flush box recesses as provision openings (`IProvisionOpenings`, cut order). Lighting circuits to the consumer unit with numbering (open). Load and voltage-drop sizing and lux calculations (`mep-pro`, hooks). Recognition of foreign IFC devices as hosted. | — |

The first usable result is **S1 + S2, about 9 days**: hosted lights, switches and outlets, with their plan and RCP symbols. **S1–S6 come to about 3.5 weeks.**

The asker's first choice (forum 329, mxw, 02.12.2026): of the four plans, **switch-to-light layout plans** first, to try hosted devices and the connection arcs in practice. So after S1 + S2, the switch legs (§5.3) come before elevation tags and schedules.

### Tests per stage

They are written before the code, in `engine/tests/Lapin.Engine.Tests`, as `MepHostedDeviceTests.cs`, `MepSwitchLegTests.cs` and `MepDeviceScheduleTests.cs`, using `MepFixture`.

- **S1**
  - An outlet placed 0.30 from the finished floor on a wall's left face: its world point is on `YMax`'s face, its z is storey + floor finish + 0.30 − half its height (`centre`), and its rotation faces the room.
  - The wall moved 1 m: the device moves 1 m, and its GlobalId is the same.
  - The wall turned 90°: the device turns with it.
  - The wall thickened, or a layer added on that side: the device stays on the face.
  - The floor finish changed from 50 to 80 mm: the absolute z rises by 30 mm, `mount` unchanged.
  - The wall's end trimmed on the same line: the world point is kept and `along` re-measured. Trimmed past the device: clamped, with a problem.
  - The wall reversed: the device does not move, and its face swaps.
  - The wall split at a point before the device: it is on the second part, at `along − cut`. Split after it: it stays on the first.
  - The wall deleted: the device stays unhosted at its last z. Undo: it is hosted again.
  - A ceiling light under a false ceiling: z is the ceiling's underside. The ceiling lowered 0.2: z follows. The ceiling deleted: the light goes to the room's finished ceiling.
  - Moving the device alone slides it along its wall. Moved into another wall: it is rehosted on the nearer face.
  - Moved together with its wall: carried once, not twice.
  - A run connected to the device follows the moved wall.
  - IFC: one `IfcRelConnectsElements` (wall → outlet, Name "Mounted on"), the placement relative to the storey, and `Lapin_Intent` carrying the keys. Round trip: native and hosted again. A foreign IFC outlet stays a reference.
  - An old project's unhosted nodes read the same (`elevation` = bottom over the level).
  - A command touching no host changes no device (the follow-up is not run on them).
- **S2**
  - A switch at 1.10 in a plan cut at 1.00 is drawn whole (no `Heights`). With **Devices above the cut** set to `dashed` it is overhead.
  - RCP: a ceiling light is drawn, an outlet is not. The rule follows the Visibility / Graphics subcategory (turned on, the outlet is drawn).
  - A wall outlet's symbol touches the face and opens into the room on both faces of the same wall.
  - The paper size is the same at 1:50 and 1:100.
- **S3**
  - A type's default height is used by a new device, and the element's own height overrides it.
  - A type change updates every device of the type.
  - A flush plate lies on the face, with its box inside the wall.
  - A type's own symbol overrides the set.
  - A symbol set without `rcp` draws its plan symbol in the RCP.
- **S4**
  - `{mountText}` reads "h=1.10 FFL" in the project's notation.
  - `{mountLevel}` follows the level datum.
  - `mep.tagDevices` tags each device once, and a second run adds none.
  - A tag reads the new height after an edit.
- **S5**
  - One switch, three lights: three arcs, chained from the nearest, the same on every ask.
  - A light moved: its arc moves.
  - A two-gang switch: two letters.
  - Two-way: an arc between the switches.
  - The switch deleted: the leg goes. A light deleted: it is out of the leg.
  - IFC: an `IfcDistributionCircuit` LIGHTING with `IfcRelAssignsToGroup` of the switch and the lights.
- **S6**
  - Counts by type, room and storey are right for a fixture model (two rooms, two storeys).
  - The power sum is right.
  - An unhosted device is listed.
  - Along a wall: N outlets at the spacing, all hosted on the face.
- **S7**
  - An appliance on the floor or on a wall is hosted like any device.
  - A kitchen unit's fridge offers an outlet point at its type's height.

### Guide and scenes

- **`docs/user/mep.md`** gets a new section, **Lights, switches and outlets**, after *Nodes*: placing on walls, ceilings and floors; heights and their reference; plans and RCPs; switch legs; tags; schedules. The same goes in `docs/user/ro/mep.md`.
- **Scenes in `scripts/user-docs/scenes.mjs`:**
  - `mep-devices`: a power plan of the test house, outlets and switches on the walls, height tags;
  - `mep-rcp`: a lighting RCP with switch legs;
  - `mep-device-types`: the dialog with its preview.

  Each declares `touches: ['mep', 'architecture']`.
- **`docs/user/views.md`** gets one sentence in the RCP paragraph about which devices it shows.

## 8. Who owns what

| Thing | Owner | Why |
|---|---|---|
| Lights, switches, outlets, data, floor boxes, sensors | `mep` (open) | They are nodes of the electrical network, with ports and a load. |
| Electrical appliances standing alone (washing machine, TV, oven not in a kitchen run) | `mep`, S7 (`IfcElectricAppliance`…) | They have a load and need an outlet. They are listed with the devices. |
| Kitchen built-ins (fridge, dishwasher, oven in the casework) | `furniture`, as today | They are units of the casework's layout. They only *offer* an appliance point to `mep`. |
| Sanitary fixtures, furniture, wall cabinets, mirrors, grab bars | `furniture` | Interior. They may use `HostFrames` for wall hosting (open question 6). |
| Host frames (walls, slabs, ceilings, rooms) | `architecture` | It owns the hosts. `mep` and `furniture` both require it. |
| Grid ceiling cell light panels | `architecture` (ceiling parts), as today | See open question 4. |
| Lux, loads, circuit sizing | `mep-pro`, through hooks | It is engineering. |

## 9. Risks

- **The follow-up's cost on large models.** Mitigated by indexing devices by host per revision, and running only over hosts in `edit`'s changes. Benchmark: 2,000 devices on the Bloc-P-4 storeys; moving a wall must stay under the current command time + 5 %.
- **Double transforms.** A wall and its device moved in one selection must be carried once. This needs a test (S1) and the `ITransformFollowers.Before` set.
- **Telling a trim from a move.** "Same infinite line" is the rule for keeping the world point. A wall both moved and trimmed in one command (an offset or stretch grip) keeps `along`. This is documented, and the tests pin it.
- **Ambiguous hosts.** A ceiling light under a room with no ceiling over a sloped roof: the soffit by `UndersideZ` of what is above. If nothing is above, it uses the room's height, as `ExhaustFans` does today.
- **Old symbol sets.** The `rcp` key is optional. A user's sets keep working.
- **IFC readers that ignore `IfcRelConnectsElements`.** They still get the right placement (absolute, relative to the storey), so nothing is lost.

## Open questions for the user

1. **The height reference by default:** the finished floor (default), or the storey's structural level? Measured to the box's centre (default) or its bottom?
2. **RCPs:** show the switches with their arcs (default), or only the lights? Should outlets be hidden in RCPs (default)?
3. **A host deleted:** its devices stay, unhosted and listed (default), or go with it?
4. **Grid ceiling cell light panels:** keep them as ceiling parts (default), turn them into hosted light devices (one element per panel, counted in the lighting schedule), or offer **Convert to devices**?
5. **Appliances:** kitchen built-ins stay furniture with an appliance point (default), or move into `mep` as `IfcElectricAppliance`?
6. **Interior equipment** (wall cabinets, mirrors, grab bars, TV brackets): host them in `furniture` with the same `HostFrames` in S7 (default), or later on request?
7. **The user's own 3D body for a device type**, from a Studio solid: in S3 (default: yes, ports placed once on the type), or later? *Done 09.12.2026 (decisions 2324–2326): a part of the Parts editor as a type's body, ports placed once on the type or on a node, anywhere on the body; see `plan-mep.md`, Progress.*
8. **Symbol standard for the forum user:** the ISO/IEC 60617 set (default) is drawn first. Does mxw (or the Romanian practice) need the STAS set's electrical symbols in S3 too?
9. **IFC rooms:** also write `IfcRelReferencedInSpatialStructure` from each device to its `IfcSpace` (default: no; the room is derived), for readers that list devices by space?
10. **Lighting circuits to the consumer unit** (numbered circuits, protection), beyond switch legs: open `mep` (default: the numbering and grouping open, the sizing `mep-pro`), or all premium?

## Progress

- **07.12.2026, decisions 1500–1506**: S1 (the host keys, `mep.placeDevice`/`setHost`/`unhost`/`flipHostFace`, the followers for transform, thickness, same-line trims and reversal, split, delete, copy, 3D lift and the device's own move; `x`/`y`/`rotation`/`elevation` derived; IFC `IfcRelConnectsElements` "Mounted on" and the intent, read back), part of S2 (wall symbols on the face, the RCP filter, the Devices group with the Device and Switch lights tools, Properties rows; guide and scene `mep-devices`), S5 without `twoWay` (switch legs, arcs derived, `IfcDistributionCircuit` LIGHTING), part of S6 (the `mep-devices` schedule and its fields) and the flush box's recess (`DeviceRecesses`). Code: `engine/src/Modules/Mep/Lapin.Mep/HostedDevices.cs`, `SwitchLegs.cs`, `ui/src/modules/mep/devices.tsx`; tests `MepHostedDeviceTests` (10). The wall-host frame lives in `mep` (it uses architecture's `Openings.FrameOf`, `Ceilings.Underside`, `Slabs`), not yet a shared `HostFrames` API.
- **07.12.2026, decisions 1507, 1530–1536**: S3 (device types with bodies, symbols and the Device types dialog, without the engine preview), placing by a click on a face in 3D, the 3D height grip, S4 (height tags, `mep.tagDevices`), two-way switching (no intermediates), the MEP Visibility / Graphics subcategories, the *Devices above the cut* option (per view), S6's layout helpers. Code: `DeviceTypes.cs`, `DeviceLayouts.cs`, `ui/src/modules/mep/DeviceTypesDialog.tsx`; tests `MepDeviceTypeTests` (10).
- Earlier list of what was left: placing by a click on a face in 3D; height grips; the *Devices above the cut* style option and the `mep` Visibility / Graphics subcategories; device types with their bodies and symbols (S3); elevation tags (S4); two-way switching; layout helpers (S6); appliances (S7).
- **08.12.2026, decisions 1650–1653** (GitHub #194): air terminals take `mounting` (ceiling, wall, floor); on a wall a diffuser is a sidewall register (IfcAirTerminal REGISTER) hosted on the face like an outlet, its port at its back; symbol keys `diffuserWall`/`grilleWall` in the MEP sets. `element.setBody` on nodes not done: question 7's type body is the route. Code: `TerminalMounting.cs`; tests `MepTerminalMountingTests`.
- Left now: S7 (appliances); the engine preview in Device types…; height grips in elevations and sections; intermediate switches; FFL/SSL as the project's editable notation; *Devices above the cut* as a view style option; the `mep-devices` schedule's room × type templates and the cost hook.
