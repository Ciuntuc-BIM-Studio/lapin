# SolidCraft ↔ Lapin: parametric parts brought in as families (proposed 29.12.2026; the owner's answers the same day)

The owner's decision (29.12.2026): "a bridge between SolidCraft and Lapin, so that elements made there come into Lapin as
parametric; what is missing there for BIM, we configure in Lapin."

SolidCraft (`github.com/tangency-labs/solidcraft`, MIT OR Apache-2.0; the name and logo under a separate brand licence, so
Lapin names it and never shows its marks) is a parametric mechanical CAD in Rust, desktop and web: sketches with constraints,
a feature timeline, parameters with expressions, components and joints, sheet metal, weldments. Lapin takes from it what a
building needs: parametric parts (furniture, joinery, fittings, steel nodes, equipment), as Lapin families, with their BIM
meaning (IFC class, category, materials, properties, plan symbols) given in Lapin.

Sources read 29.12.2026: the repo's README, `docs/features.md`, `docs/design-container.md`, `docs/native-brep.md`,
`crates/format/README.md`; docs.solidcraft.io guide pages getting-started, ui-tour, sketching, files, parameters, timeline-2d,
features, cli-reference, mcp (part). No `.sc` sample was found in the repo; the JSON keys of `document.json` are not documented
in prose (see §6).

## 1. What a SolidCraft design is

- **`.sc` is a ZIP** (`.scprt` and `.scasm` are the same bytes; `.solidcraft` legacy; plain `.json` also a design): `container.json`
  (`"format": "solidcraft-container/1"`), `document.json` (the parametric document, `"format": "solidcraft/N"`, upgraded on open
  by numbered migration steps), `blobs/<sha256>.<step|mesh|png|jpeg>` (imported payloads), and an optional, disposable
  `cache/` (`model.json`, `bodies.bin`: every feature's B-rep, keyed to the document's SHA-256; `thumbnail.png` 512×384).
- **The geometry rebuilds from the timeline** on open; the cache is used only when its key matches.
- **The timeline**: ordered features, each an id, a name and a command with JSON parameters (`solid.extrude {distance, direction,
  operation, to, thin, taper…}`), in groups, suppressible, with a rollback marker. `timeline.export_script` writes the design as a
  replayable script: user parameters first, then units, rules, materials, then each feature with `timeline.add`, "same ids, names
  and parameter names".
- **Parameters**: model parameters (`d1`, `d2`…, every dimension and input) and user parameters (name, unit, expression,
  comment, groups `servo.width`); units mm cm m in ft…, deg rad, g kg lb, areas and volumes; functions `sin … hypot`, `if(c, a,
  b)`, comparisons `lt le gt ge eq ne`, operators `+ - * / ^ %`; text parameters; cycles reported; renames follow.
- **Components**: inside one design (Fusion-like), or linked `.sc` files, with placements; a part used several times is one
  component with occurrences. Joints and motion studies on top.
- **Attributes**: a `metadata` object (`project`, `part_number`, `revision`, `author`, `organization`, `description`, `license`,
  reverse-DNS keys for other tools), colours (feature > body > component), physical materials (name and density, carried into
  STEP), body folders (STEP layers).
- **Geometry kernel** `solidcore` (in-tree); B-rep schema 4 in an `SCBREP05` envelope, public in `docs/native-brep.md` (planes,
  cylinders, cones, spheres, tori, sweeps, blends, B-splines and NURBS; pcurves; canonical ordering; millimetres, Z up).
- **Headless**: `solidcraft-cli run <design> --param NAME=EXPR --out x.step`, `eval` (volume, area), `script` (design → replayable
  script), `snapshot`; an MCP server.

## 2. The approach

**Native translation, checked against SolidCraft's own geometry; nothing of SolidCraft's runs inside Lapin.** Lapin reads
`.sc` and `.json` designs after their published descriptions (CLAUDE.md: exchange formats written after public specifications,
with no dependency) and translates each component into a **Lapin part** (the Parts editor's family: a sketch, steps,
parameters, formulas), its parameters becoming the part's parameters and its expressions Lapin formulas. Every translation is
checked against SolidCraft's evaluated body (its cache, or a STEP the user exported beside it): the same gate as the BIM bridge
(`docs/plan-bim-bridge.md`) and IFC recognition, 1 mm on extents and 0.5 % on volume. What does not translate, or does not pass,
comes in as a **reference body** (exact B-rep, named, with the reason), never as a wrong parametric part.

A component that passes is a Lapin family like any other: its parameters edited in Properties, its type and instances, its
quantities, its IFC export, its drawings from the engine. SolidCraft stays the place where its mechanical history is authored;
re-importing updates it in place.

## 3. What Lapin adds: the BIM side

SolidCraft has no BIM meaning. **By default every component comes in as `IfcBuildingElementProxy`** (the owner's answer,
29.12.2026), with its category *Generic models*, so an import asks nothing; the user **remaps it afterwards in Lapin**, on the
part's type (one change for every instance), and the choice is kept as a translation profile for the next import:

- **IFC class and predefined type** (IfcFurniture, IfcDoor, IfcMember, IfcPlate, IfcMechanicalFastener, IfcFlowTerminal…), the
  **Lapin category** and subcategory (for Visibility / Graphics, Object styles, schedules).
- **Materials**: SolidCraft's physical material names mapped to Lapin materials (a table kept as a project or library map, as the
  BIM bridge's name maps), so hatches, quantities and the U-value follow Lapin's own.
- **Properties**: SolidCraft's `metadata` (part number, revision, author, description) into a Lapin property set of its own
  (`Lapin_Source`, never `Pset_`), and the user's choice of which parameters are **type** and which **instance** parameters, which
  show in schedules and tags.
- **Plan and section symbols per LOD** (`docs/plan-multiview-symbols.md`): the engine's cut by default; a symbol the user draws
  for LOD 100/200 where the true cut is too busy at 1:100.
- **Hosting** where it applies (a fitting on a wall face, a door or window into a wall: the host system of `docs/plan-hosting.md`),
  insertion point and the axis that stands up.
- **Translation profiles**: these choices saved by component name or part number, so the next import of the same part, or of a
  library of them, comes in already mapped; a part with no profile comes in as the proxy.
- **Remapping later** never loses anything: the type's class, category, materials and properties change in Properties (or in a
  table of the imported types, several at once), the part's GlobalIds and parameters stay, and an update from the source (SC4)
  keeps the remapping.

## 4. Stages

| Stage | What | Checked by |
|---|---|---|
| **SC0** (built 29.12.2026, in `../lapin-solidcraft`, not published) | Samples and reading: the container (ZIP, limits, refusing ZIP64, traversal and duplicate names as SolidCraft does), `document.json` read by its format number, refusing a newer one with its number named; the list of components, parameters, features and metadata shown before importing | Real `.sc` files from the owner and designs made from the repo's MIT `examples/*.json` scripts on a local bench (the CLI never shipped) |
| **SC1** | Reference import: each component's evaluated body (from `cache/bodies.bin`'s `SCBREP05` B-rep, else a STEP beside the file through Lapin's STEP import) as a static part type, occurrences as placed instances (instanced), names, colours, materials, folders; the BIM dialog of §3 with translation profiles | Extents, volumes and instance counts against the source |
| **SC2** | Parameters: the user and model parameters into the part's parameters, expressions into Lapin formulas (`,` → `;`, `lt…ne` → comparisons, units, groups as prefixes); what a formula cannot say kept as a read-only value with the reason | Each parameter's value equal to SolidCraft's after translation |
| **SC3** | Features: sketches (lines, arcs, circles, rectangles, polygons, slots, splines where Lapin's sketch has them) with their constraints and dimensions into Lapin's constrained sketch; extrude (distance, to, thin, taper), revolve, sweep, loft, fillet, chamfer, shell, combine, mirror, patterns into the part's steps | The fidelity gate at the design's values and at two other values of each parameter (SolidCraft's body for them from the user's exports or the bench) |
| **SC4** | Updating: re-importing a changed `.sc` updates its parts in place, GlobalIds and the BIM choices kept, parameters changed in Lapin kept as Lapin's overrides and listed when SolidCraft changed them too | Ids before and after, a changed and an unchanged component |
| **SC5** | Lapin → SolidCraft (proposed): a Lapin part written as a SolidCraft script (`{"commands": [...]}`, the public command form), to detail or fabricate it there | The script replayed on the bench gives the part's volume |
| **SC6** | Live evaluation through `solidcraft-cli` (rebuilding an untranslatable component at the family's values): **not now** (the owner's answer, 29.12.2026); kept here only as a possible later stage | — |

Joints, motion, sheet-metal unfolding, weldment cut lists and SolidCraft's drawings are not taken: Lapin's own steel, timber and
drawing modules cover what a building needs.

## 5. Where it lives

**A store extension, not in Lapin by default** (the owner's answer, 29.12.2026), on the model of Converge IFC (decision 952): a
repository of its own, `../lapin-solidcraft`, with an engine half (`Lapin.SolidCraft`, through the extension contract) and a UI
half (File → Import → SolidCraft design… once installed), Lapin's own MIT code with no SolidCraft code or dependency, published
through `lapin-extensions`. lapin-pro gets only the generic hooks the extension needs (an import format registered by an
extension, a part type built by an extension), if the contract does not already have them. Its user page lives with the
extension.

## 6. Open questions for the owner

1. Sample files: real `.sc` designs of the parts to be used (the on-disk keys of parameters, timeline entries, components and
   materials are not described in prose; reading them from real files is surer than from the Rust source).
2. ~~Which kinds of parts first~~ answered: every part comes in as a proxy and is remapped in Lapin.
3. ~~Open module or a store extension~~ answered: a store extension, not installed by default.
4. ~~SC6~~ answered: not now.

## 7. SC0, built (29.12.2026)

In the local repository `../lapin-solidcraft` (extension `ro.ciuntucbimstudio.solidcraft`, module `solidcraft`, desktop, contract
and SDK 1.1; not on GitHub, not in the store). A local bench (`../_bench/solidcraft`, SolidCraft 0.77.0, commit 5b040d1d, never
published) made 14 samples, 11 from SolidCraft's MIT examples and 3 of Lapin's own, each with its STEP, volume and area, and 7
runs with other parameter values as the later stages' fidelity references. What is on disk is written down in the extension's
`docs/format-sc.md` (format `solidcraft/108`: features stored by `type`, four kinds of parameters, occurrences with 4×4
transforms, materials and appearances, the cache's `SCBREP05` bodies). `ScContainer` reads the ZIP within SolidCraft's bounds
(ZIP64, several disks, encryption, traversal and duplicate or case-ambiguous names refused; CRC-32 and blob SHA-256 checked);
`ScReader` reads formats up to 108, refuses a newer one with its number and reads an older one with a warning; the query
`solidcraft.inspect` (host only) and File → Import → SolidCraft design… show the design (components and placements, the
parameters with their expressions, the timeline with suppressed and rolled-back steps, materials, colours, what SC1 will bring as
proxies), Import disabled until SC1. 68 xUnit tests, 5 vitest. SC1 will likely need two generic hooks in lapin-pro: an extension
creating a part type from a B-rep or mesh and placing its instances, and reaching Lapin's STEP import.

**SC1** (built 29.12.2026, extension commit a5c5644, local; hooks on main ef9a72f93, contract 1.5, decisions 5015–5016) brings each
component as a proxy part type through the STEP beside the design, occurrences as placed instances, remapped by translation
profiles. A body whose mesh does not close comes in as nothing, the reason shown before import. **Round parts come in** even when
the STEP import's tessellation leaves them short of SolidCraft's volume by more than the fidelity gate's 0.5 % (the torus −3.1 %,
2 mm pins −1.3 % at SC1): the user's choice of 30.12.2026. A foreign design brought as a reference is not gated like an IFC
recognition; the user guide says round parts may come in slightly smaller. The tessellation itself follows `Chords` once the
STEP reader's round faces are fixed.

**SC2 and SC3** (built 01.01.2027 in `../lapin-solidcraft`, local; hook on main, contract 1.6, decision 5309). SC2: each component's
parameters (those its features read, with what their expressions read) become its part type's, the expressions Lapin formulas
(metres, degrees; a bare number beside a length in the design's unit, as SolidCraft reads it; `atan`/`asin`/`acos` through
`atan2`, `hypot` as a root); what a Lapin formula cannot say (`exp`, `ln`, `log`, texts built by formula) keeps its value and says
why. SC3: a component's sketches (origin and offset planes; lines, arcs, circles; points met by position) and features (box,
cylinder, sphere, extrude, revolve, cuts and joins, fillet and chamfer on straight edges, mirror, move) become its part's own
sketches, bodies and steps, built by Lapin through `IPartImports.Evaluate` and gated against the STEP's bodies (1 mm, 0.5 %);
any other feature, or a body off the gate, keeps the whole component static with why, its parameters said to drive nothing.
Parametric on the samples: the shelf (three types), the bracket, the material card, the rolled shelf, the shallow cuts, the
Chebyshev linkage's four parts; static: planes of their own (holder lip, mirror lid, ring rib, tumblers), a loft, a revolve
about a world axis, sketch dimensions driven by parameters (sensor enclosure, which needs Lapin's solver for SolidCraft's
constraints). A parameter changed in Lapin rebuilds the part as SolidCraft does at that value (the bracket's width 80 mm, the
shelf's W 800 mm, against the bench's evaluations). Each type keeps its own copy of the parameters; placements stay static
numbers, as SolidCraft keeps them. Left: sketches on custom planes, patterns, shell, loft, sweep, parameter-driven sketch
dimensions, design parameters shared across types (SC4 can keep them in step on re-import).
