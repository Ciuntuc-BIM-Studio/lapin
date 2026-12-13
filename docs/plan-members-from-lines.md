# Members from lines: trusses and frames drawn as lines

Decisions 3262–3266 (13.12.2026). Forum topic 502 (Kaoru, 13.12.2026): "is there a way to make custom trusses using 2D lines
and assigning certain profiles to them, like Archicad and Revit? The built-in framing system inside the roof tool is quite
limiting." The user asked for a plan of trusses drawn from lines and, in general, of a tool that makes members of lines, and
then for its first stage built end to end.

Status: stage M1 built (decision 3266, branch `feat/members-from-lines`); M2–M4 proposed.

## 1. The capability

**Members from lines.** Draw lines on a view that lies on a plane (a section, an elevation, a reference plane, or a plan);
each line becomes a member of a profile from the project's profiles (a timber section with its grade, a steel section of the
profile libraries, any section of the structure module), cut where it meets the others (butt, mitre, square), set off its
line when it should be (justification), and all of them together are **one element**: an assembly with stable GlobalIds,
which can be

- (a) placed once, where it was drawn;
- (b) repeated at a spacing (along its normal: a run of trusses along a ridge or a building, a row of frames);
- (c) edited by editing its lines (numerically in Properties, or by drawing them again and replacing), every repeat following.

The truss is the first use. The same element covers: bracing (a cross-braced bay, wind bracing in a roof plane drawn on a
sloped reference plane), lattice girders (Warren, Pratt, Howe girders of steel angles or tubes), portal and rigid frames of
members, beam grids and horizontal lattices (drawn in plan), trellises and pergola frames, scaffolding and formwork frames,
furniture and joinery frames (a bench's or a shelf's frame of battens). Space frames (members out of one plane) are a later
stage (§8, M4).

## 2. What exists, and what is reused

| Existing | What it is | Used as |
|---|---|---|
| Roof tool's `trusses` structure (`Lapin.Architecture/Roofs`, docs/plan-roof-framing.md) | Parametric trusses inside a roof: fixed patterns, IfcElementAssembly TRUSS per truss | Kept as is. Its IFC shape (assembly of IfcMember CHORD/MEMBER) and its timber cutting list are the model the frame follows. A roof's own trusses stay the roof's. |
| Draft tools + **Convert to…** (`LineworkConversion`, `LineworkConverter.Together`, `drafting.convert`, docs/plan-user-extensibility.md §7.4) | Drafted lines on any 2D view made elements by a module's converter; one undo step; preview shape by shape | **The drawing flow.** A new converter `memberFrame` takes the selected lines together and makes one frame. No new drawing tool. |
| `Views.PlaneOf` / `WorkPlane` (reference planes, sections, elevations, plans) | Where a view's 2D lies in the world | Maps the lines to the world; the frame keeps that plane as its placement. |
| `Section` (`Lapin.Structure/Frames.cs`), built-in profile library, project profiles (`LapinSectionProfile`, docs/plan-profile-libraries.md) | Rectangles, I, U, T, L, RHS, CHS, C, Z, Σ, outlines; names like IPE 200, L 60×60×6 | **The profiles.** A member's section is a `Section` (by name or JSON). Timber sizes are rectangles named "45x145 mm"; the roof's grades (C14…GL30c) and steel grades. |
| Steel → Convert to member (`steel.convertSketch`) | One closed band outline → one steel member with end cuts | Not used: a frame's lines are axes, not outlines; a single steel member from an outline stays there. |
| Open-web joists (`LapinSteelJoist`, decision 827) | A parametric Warren joist as one IfcBeam JOIST | Not used: a fixed pattern. Its "one element, members as its body" choice is the joist's for ordering reasons; a frame is an assembly of members, as a truss is delivered and as the roof's trusses are written. |
| Parts/family editor (decision 1068) and Studio sketches | Sketched solids of a family, parametric | Not the base (§3). Families draw solids, not member axes with profiles and joints; a member frame has its own rules for cuts and cutting lists. A later stage may let a family hold a frame (M3). |
| `Prism.ExtrudeClipped` | A profile swept and cut by half-spaces, caps closed | **The member body**: each member's section swept along its axis and cut by its end planes. |
| `GeometryPart.Ifc` + `IIfcExportKind` (contract 1.4) | A module's element written over its parts, each part its own IFC class | **IFC**: the frame an IfcElementAssembly, each member an IfcMember of its role. |
| Wood module's Timber schedule (`TimberSchedule`, `RoofTimberSchedule.Part`) | Walls', floors' and roofs' timber as a cutting list and a field schedule | **Timber cutting list**: a timber frame's members are listed beside the roofs' (element, member, section, grade, length, pieces, volume). |
| `python/examples/truss_over_room.py` (docs/plan-external-geometry.md) | A script's truss as a body of its own | Stays an example of scripted bodies; a script can now call `structure.placeFrame` with a saved template instead. |

So there is no parallel system: the lines are drawn with the Draft tools, converted with Convert to…, the profiles are the
structure module's sections, the cuts are `Prism.ExtrudeClipped`, IFC goes through the parts contract.

## 3. Decisions

### 3.1 Where the lines live (decision 3262)

Three places were weighed:

1. **A view's drafted shapes, kept and linked.** The frame would read its view's lines live. Rejected: drafted shapes belong
   to a view (deleting the view or editing its drafting would break the model), one set of lines cannot drive many repeats in
   other places, and a section view is not where the user expects the model to live.
2. **A sketch of a part/family (decision 1068).** Rejected for this stage: a family sketch draws closed regions for solids
   with constraints, not axes with profiles, ranks and joints; schedules, IFC and repeats of families do not know members.
   Kept as M3: a family that holds a frame.
3. **A new element whose type holds the lines (chosen).** `LapinMemberFrameType` (a type, structure module) holds the lines
   in its own 2D (u along, v up, metres) with each line's profile, grade, role, offset and joints; `LapinMemberFrame` (an
   element on a storey) holds where it stands (an origin and its plane's two axes). The drafted lines are read once and go
   (kept on request, as every conversion). The type is the **template**: every frame of it follows its lines and profiles;
   a frame placed elsewhere or repeated is another occurrence of the same type, as a truss type is in Revit and Archicad.

Editing the lines: numerically in Properties (each member's ends), or **Edit lines**: the type's lines are drawn back into a
view as drafted lines (on its plane where a frame of the type stands), edited with the Draft tools, then **Replace lines**
takes the selected drafted lines into the type. Lines are matched to the members they were (by their ends), so a member
moved keeps its key and its GlobalId; a new line gets a new key.

### 3.2 Profiles, roles, joints (decision 3263)

- **Profile assignment** is stored on each member (`section`: a name, "45x145 mm", "IPE 200", "L 60×60×6", or a section's
  JSON from a library), its `grade` beside it (none: the type's grade). At conversion: the options' chord and web profiles,
  or the profile a line's **layer** is named after (a line on the layer "45x195 mm" or "RHS 100×100×5" takes that profile:
  the "layer/colour class" of Archicad's and Revit's line-to-member workflows). In Properties each member's profile, grade
  and role are chosen in a table, one step each.
- **Roles** at conversion, from the lines' shape: lines along the outline (convex hull) whose outside faces down are bottom
  chords, up top chords, sideways (vertical ends) posts; inside lines are webs (vertical ones posts). The role names the IFC
  type (CHORD, MEMBER, POST, BRACE, RAFTER, STRUT, COLLAR, PURLIN) and the schedule's member column, and sets the member's
  **rank**: chords and rafters 2, the rest 1 (a member's own rank overrides).
- **Nodes**: ends within 1 mm are one node; an end lying on another member (within 1 mm, not at its ends) is a node that
  member passes through.
- **Joints (`auto`)**, at each end:
  - members of the same rank ending at the node cut each other on their bisector planes (two: a mitre; in line: a square
    splice at the node; three or more: each between its neighbours);
  - a member of lower rank is cut by the near face of each higher-ranked member at the node (ending there or passing): a
    web butts against the chord's face; a king post under an apex is cut by both top chords' faces;
  - a member passing through a node is not cut there.
  - Other joints per end: `butt` (cut by the near faces of all the others there, whatever their rank: a top chord sitting on
    a bottom chord at the heel, rather than mitred), `square` (cut square at the node point, overlapping the others).
- **Justification**: the line is the member's axis (its section's centre); `offset` moves the member across its line in the
  frame's plane (positive: to the left of its start → end, "up" for a line drawn left to right), as a top chord drawn along
  its top edge. The section's depth lies in the frame's plane, its width across it.
- **Length** is the cut member's overall length along its axis (the cutting length), to the millimetre; volume the body's.

### 3.3 Schedules, quantities, IFC, drawings (decision 3264)

- **Timber schedule** (wood): a frame whose type is of timber lists its members beside the walls', floors' and roofs': the
  frame's name (its type's), member, section, grade, length (to 10 mm), pieces, total length and volume; repeats add pieces.
  The field-schedule source `timber` gives them as parts too.
- **Member frames schedule** (structure, `memberFrames`): every frame of any material, by frame, member, profile, grade and
  length: pieces, total length, volume, with totals per profile and grade. (Steel frames joining the Steel members list with
  marks and cut angles: M2.)
- **Quantities** (`Lapin_FrameQuantities`): members, their total length, net volume, span and height of the frame.
- **IFC**: an `IfcElementAssembly` of the type's kind (TRUSS by default; BRACED_FRAME, GIRDER, RIGID_FRAME, BEAM_GRID,
  USERDEFINED), written over its parts; each member an `IfcMember` of its role's predefined type, its own GlobalId derived from
  the frame's and the member's key (stable through profile changes, line edits that keep the member, and rebuilds), the type's
  material, a `Lapin_FrameMember` set (Role, Section, Grade, Length). Bodies as B-rep (cut members); swept-area bodies and an
  `IfcElementAssemblyType`, and reading such a file back as a native frame: M2.
- **Drawings**: plans, sections and elevations draw the members' bodies (cut and seen) as any element. A framing-plan symbol
  (one line and the type's name over a vertical frame): M2.

### 3.4 Large models, templates, upgrades, guests, catalogue (decision 3265)

- **Large models.** A frame's member bodies are built once per type in the type's own frame (cached on the type's entity:
  a new edit of the type builds them again) and moved into place for each frame, so a run of 40 trusses costs one build and 40
  transforms. The node search runs over one type's lines only, never over the model. Frames are plain parts: they merge in the
  3D view (`mergeable`) with no reason of their own; instanced GPU drawing of identical frames is not needed while merged
  (docs/plan-instancing.md: merged windows were enough) and stays for later.
- **User-configurable.** The user draws a frame once and its type is the template: placed again (`structure.placeFrame`),
  repeated, kept by project templates as every type. Shipped coded patterns are not added: the roof's parametric trusses stay
  the built-in default, unchanged. Formula-driven templates (named parameters, span and height as `{= …}` formulas over the
  lines' ends) and type libraries of frames: M3.
- **Project upgrades**: none (new classes). The type keeps `rev` (1) for a later change of its members' schema.
- **Guests**: the new commands are ordinary edits, open to a shared session's editors through `doc.execute` (no host files,
  no scripts); nothing to add to `EngineDispatcher.AllowedRemote`.
- **Catalogue**: the commands and the query are in `catalogue.json` (`node scripts/command-catalogue.mjs`).
- **One undo step** for each command: converting (the drafting removed with it), a member's change, a repeat (all copies),
  replacing lines.

## 4. Commands (structure module)

| Command | What it does |
|---|---|
| `structure.createFrame {viewId, lines: [{a, b, layer?}], chordProfile?, webProfile?, grade?, assembly?, profilesFromLayers?, name?}` | A frame type of the lines (view 2D) and a frame where they were drawn. What the converter `memberFrame` runs. |
| `structure.placeFrame {typeId, storeyId?, origin, xAxis?, yAxis?}` | Another frame of a type (a template), its origin storey-relative, upright along x by default. |
| `structure.repeatFrame {id, spacing, count, reverse?}` | count − 1 copies at the spacing along the frame's normal (reversed on request), each its own element. Move, Copy, Rotate, Mirror and Array (`element.transform`, `element.array`, along a ridge's line too) carry frames through `IElementPlacement`. |
| `structure.updateFrameMember {id \| typeId, keys, role?, section?, grade?, offset?, rank?, startJoint?, endJoint?, a?, b?}` | A member's profile, grade, role, offset, rank, joints or ends, on the type (every frame follows). |
| `structure.replaceFrameLines {id, viewId, ids, keep?}` | The type's lines replaced by the drafted lines chosen (in the frame's place), members matched by their ends. |
| `structure.frameLinesToDrafting {id, viewId}` | The type's lines drawn as drafted lines on the view, at the frame (layers by role). |
| `structure.setFrameType {ids, typeId}` | Frames given another type. |
| query `structure.frameMembers {id}` | Each member: key, role, section, grade, length, volume, its ends' cuts. |

## 5. Interface

- **Structure tab → Truss from lines** and **Wood tab → Truss from lines**: open Convert to… on the selected drafted lines,
  on "Member frame (truss)", its options (chord and web profiles, grade, profiles from layers, kind of assembly).
- **Properties** of a frame: its type, the kind of assembly, the members' table (role, profile, grade, length), each row
  changed in one step; Repeat (spacing, count, reversed); Edit lines (into the view in front); Replace lines (with the drafted
  lines selected).
- Wood tab → Timber schedule lists timber frames; Structure → Member frames schedule.

## 6. The forum answer's promise (stage M1 only)

Draw the truss's lines with the Draft tools on a section, an elevation or a reference plane (put chords and webs on layers
named after their sections if you like), select them, Structure (or Wood) → Truss from lines: each line becomes a member of
the profile chosen (timber with its grade, or a steel section), cut at the joints, all as one truss element. Change any
member's profile or grade in Properties; repeat the truss at a spacing along the building; edit its lines and replace them.
It is listed in the Timber schedule and exported to IFC as an IfcElementAssembly TRUSS of IfcMembers. Nothing beyond this.

## 7. Tests (M1)

`MemberFrameTests`: a Howe truss (span 8 m, rise 2 m) of 45×145 chords and 45×95 webs from lines on a section: roles, member
lengths to 0.1 mm, the apex mitre (a plumb cut), the web butting a chord's face at a known angle; a Fink and a Warren from
lines; repeat at 600 mm (positions, ids, one undo step); a profile change rebuilds with the same keys and GlobalIds; replacing
lines keeps the moved member's key; the timber schedule's rows; IFC (one IfcElementAssembly TRUSS, IfcMember CHORD and
MEMBER, GlobalIds stable across exports); undo of the conversion is one step (lines back, no frame).

## 7a. What was built (M1) and what was not run

Built and tested (`MemberFrameTests`, 8 tests; with the wood, roof framing, linework conversion, steel and catalogue tests: 132 passing): §3–§7 as written. Not done in M1: the user guide's scene in `scripts/user-docs/scenes.mjs` (the pages' text is written, en and ro; the picture waits for a scene), and the app was not run by hand (the interface is typechecked and unit-tested only).

## 8. Stages

- **M1 (built now, decision 3266)**: §3–§7: the classes, Convert to… "Member frame (truss)", auto/butt/square joints,
  profiles from options, layers and Properties, offsets, repeat, edit and replace lines, the per-type body cache, the
  Timber schedule and the Member frames schedule, quantities, IFC assembly of members, the Structure and Wood tabs, Properties,
  the guide (en, ro).
- **M2**: a framing-plan symbol; steel frames in the Steel members list (marks, cut angles); IfcElementAssemblyType, swept-
  area bodies for uncut members, IFC read back as a native frame (recognition); lap joints (members side by side across the
  plane, offset out of plane) and gusset/nail plates (IfcPlate, IfcMechanicalFastener) at nodes; repeat along a path or a
  roof's slopes (frames turned to follow it); girder trusses (plies); trusses trimmed to a roof's planes.
- **M3**: parametric templates (span, height, pitch, panel count as parameters, line ends as `{= …}` formulas), a starter
  set of templates drawn as user-editable frames (Howe, Fink, Warren, Pratt, scissor, attic) offered beside the roof's coded
  patterns, type libraries of frames, a family (decision 1068) holding a frame.
- **M4**: analytical members for the FEM solver (members and nodes from the frame, releases from the joints); space frames
  (lines on several planes, nodes in 3D); scaffolding and formwork frames from templates.
