---
title: What Lapin does, and what it does not
order: 11
summary: An honest list, by area, of what Lapin does fully, what it does with limits we name, and what it does not do yet.
---

# What Lapin does, and what it does not

This page is a list meant to be honest. Choosing a modelling program costs months of work, so you should know before you start what Lapin does well, where it has limits, and what it does not do at all. Where the guide describes a limit, the table repeats it in a few words and links to the page that explains it.

Each row has a **State**:

- **yes**: it works as the guide describes it.
- **simpler**: it works, with the limits named in the notes: a smaller version of what other programs offer, or a first stage.
- **no**: Lapin does not do it.

Something missing, or a limit that stops your work? Tell us. Post it on the [forum](https://forum.lapinbim.com), in the **Ideas** category, or send a report from inside Lapin (**Help → Report an issue…**). Requests from users decide what is built next.

## Walls and openings

| Area | State | Notes |
|---|---|---|
| [Straight and curved walls](walls.md), joins, layers, types | yes | Layered types, automatic joins, bevelled and shaped ends, sweeps and reveals. |
| Leaning, tapered and varying-thickness walls | yes | Drawn by a profile, or by setting the top and the thickness along the wall. |
| Walls under a roof, on what lies under them | yes | The top follows the roof, the bottom follows the terrain or the floor below. |
| Curtain walls | yes | Grid, members and panels, editable after generation. |
| Curtain grids on sloped planes (glazed roofs, pergolas) | simpler | Built for glazed roofs, canopies and pergolas; some of the curtain wall's finer settings are not shared with them yet. |
| [Doors and windows](doors-windows.md) from a configurator | yes | Panes, mullions, leaves, handles, sills, shutters, garage doors, louvres, bay, bow and box windows. |
| Openings without a door or window, openings through several walls | yes | |
| Thermal resistance and U-value of a wall | yes | EN ISO 6946, condensation by Glaser. |
| U-value with studs bridging a layer | simpler | Layers with studs are counted; a full bridged-layer calculation of every assembly is not done. |
| Wall types shared with a library | yes | Types are in the project and can be shared as extensions. |
| Walls from a scan | simpler | A scan can suggest walls, slabs, doors and windows; you check what it finds. |

## Floors, roofs and ceilings

| Area | State | Notes |
|---|---|---|
| [Floors](floors-roofs.md) by outline, curved edges, openings | yes | Fillets, arcs, trace building from walls. |
| Sloped floors, falls to a drain | yes | |
| Beam-and-block floors | yes | |
| Roofs: hip, gable, half-hip, shed, mansard, barrel, flat | yes | Rules per edge (eave or gable, pitch, overhang). |
| Roof cut-outs, split and trim | yes | |
| Timber roof framing | yes | |
| [Roof panels](roof-panels.md) (metal tile, standing seam) | yes | What to buy by length, offcuts in valleys, accessories. |
| [False ceilings](ceilings.md) | yes | Tile grid or plasterboard, with light panels and diffusers. |
| Skirtings | yes | |
| Domes and free-form roofs | simpler | Made in Studio as solids or SubD; they are Studio solids, not roofs with a roof's rules. |

## Stairs, ramps, railings

| Area | State | Notes |
|---|---|---|
| [Stairs](stairs.md): straight, L, U, dog-leg, spiral, curved, split | yes | By landing or winders; ready-made types. |
| Four-flight stair round a square well | simpler | All three corners turn the same way, on landings or on winders (the winder count can differ per corner); a landing at one corner and winders at another is not possible. |
| Stair by sketch | yes | |
| Stair to any height, entrance steps | yes | |
| Stair meets beam, floor or wall | yes | The stair stops at the face of the structure it runs into. |
| Tread and riser schedule, numbered steps | yes | |
| Ramps | yes | |
| Railings (posts, balusters, glass, cables, solid) | yes | Arcs, fillets, chamfers. |
| Balconies | yes | |
| [Elevators](elevators.md), escalators and moving walkways | simpler | Sized after EN 81-20 and EN 115-1 with indicative values; no lift traffic calculation. |

## Structure

| Area | State | Notes |
|---|---|---|
| [Columns, beams, footings](structure.md) and their types | yes | |
| Sloped beams and leaning columns | simpler | A curved beam cannot slope; a leaning column with a capital, finish layers or steel ends stands plumb. |
| Trusses and frames drawn as lines | simpler | First stage. Not yet: lap joints, gusset and nail plates, trusses that follow a roof's slopes on their own, parametric templates. |
| Piles, pile caps, strip footings | yes | |
| [Steel](steel.md) members, ends, copes, mitres, connections | yes | |
| [Wood](wood.md): timber-frame walls | yes | Studs on a module, plates, noggins, openings framed by rule. |
| [Rebar](rebar.md): bars on sections, plans, schedules | simpler | Simple reinforcement for drawings and bar schedules; rebar sets are not exported to IFC. |
| [Loads](loads.md), cases and combinations | yes | CR 0-2012 or EN 1990, with your own factors. |
| [Structural analysis](analysis.md): linear static, slabs and walls as shells, modes, earthquake | simpler | Checks to EN 1992, EN 1993 and the page's other norms, with the limits the page lists; for a case outside them, use a dedicated structural program. |
| Fire and escape routes | simpler | Occupant capacities and exit widths by rule; routes, travel distances and dead ends are not worked out yet. |
| [Earth walls](earth.md) | simpler | Experimental; indicative values. |

## Rooms and areas

| Area | State | Notes |
|---|---|---|
| [Rooms](rooms.md) by a click, names, numbers, colours, legends | yes | |
| Room separation lines, outdoor spaces | yes | |
| Room finishes and the finish painter | yes | |
| Area plans with coefficients and targets | yes | |
| Rooms from an IFC file | yes | |
| [Space layout](space-layout.md), [Shell](shell.md), [ideation board](ideation.md) | simpler | Rooms and the building's body from rough sketches; the Shell's body has straight sides only for now. |
| [Daylight studies](daylight.md) | yes | Sun hours, daylight factor, illuminance. |
| Energy model export | simpler | gbXML and EnergyPlus IDF; curved walls follow their room's chords, curtain walls are written opaque, a pitched roof over a room is written flat. |

## Site and terrain

| Area | State | Notes |
|---|---|---|
| [Real coordinates](site.md), survey, parcel, neighbours | yes | From DXF, CSV, GeoJSON, CityJSON and a georeferenced image. |
| Terrain from points and contours, grading | yes | Platforms, slopes, feature lines, channels, kerbs. |
| Roads, paths and their junctions | yes | |
| Hardscape | yes | |
| Site plans and location plans | yes | |
| Trees, shrubs, people, cars | yes | Coloured, maquette, or detailed in the realistic view. |
| Gates | yes | |
| [Site works](site-works.md): scaffolding and formwork | yes | |
| [Garden and small farm](garden.md) | simpler | Experimental; crops common in Romania. |

## Drafting, annotation and dimensions

| Area | State | Notes |
|---|---|---|
| [Command line](drafting.md) with AutoCAD's or Rhino's words | yes | One set of [commands](commands.md) for Draft and Studio. |
| Snaps, measuring, selecting, copying | yes | |
| Lines, arcs, polylines, hatches, text | yes | |
| Dimensions: aligned, linear, chains, from a temporary dimension | yes | |
| Exterior dimensions and room dimensions | yes | Written by rules, so they follow the model. |
| Dimensions that regenerate on one line per side, with groups | no | Not yet. |
| Tags, tables, grid axes | yes | |
| Rich text | simpler | Bold, italic, lists and fields in place on a drawing; not a full word processor. |
| Symbols you draw, symbol editor | yes | |
| Line types and drafting standards | yes | Your own standards as a library. |
| Tracing over a PDF or an image | yes | |
| Constraints in a sketch | simpler | Horizontal, tangent, equal, fixed and dimensions, in [sketches](sketch-constraints.md) of solids and parts; plain drafting keeps them off. |
| Host-aware snaps and equal spacing (EQ) | no | Not yet. |

## Views, sections, sheets, PDF

| Area | State | Notes |
|---|---|---|
| Plans, [sections](views.md), elevations, 3D views | yes | |
| Section box, X-ray, one storey at a time, walking in a room | yes | |
| View range, crop, plan regions, inset views, detail callouts | yes | |
| Visibility / Graphics | yes | Per category, per view, with links and imports. |
| Rotating a plan | yes | |
| Sun shadows and realistic 3D | yes | |
| [Render](render.md) of the 3D view | yes | Light traced as it bounces. |
| [Material graphics](material-graphics.md): hatches and fills | yes | |
| [Sheets](sheets.md) with title blocks | yes | |
| PDF and DXF output | yes | |
| DWG output | no | Lapin reads DWG (AutoCAD 2004 to 2018) and writes DXF. |
| Publish sets | yes | |
| [Shop drawings](shop-drawings.md) of an element | yes | |
| Design options | yes | Alternatives in one project, per view and schedule. |
| A 3D mouse | yes | |

## Schedules and quantities

| Area | State | Notes |
|---|---|---|
| [Schedules](schedules.md) of doors, windows, rooms, anything | yes | Rows and columns of your own, formulas, filters. |
| Quantities, including imported IFC elements | yes | |
| Charts from a table | yes | |
| Import tables from a spreadsheet | yes | [Import tables](tables.md). |
| [Classifications](classifications.md): Uniclass, OmniClass, CCI, your own | yes | |
| [Cost estimate](cost.md) | simpler | Your price lists times the takeoff; the prices Lapin ships are indicative. |
| [Planning](planning.md), a Gantt chart | simpler | Critical path and links with lags; not a replacement for a full project-management program. |
| [Documents](documents.md): reports and specifications from templates | yes | DOCX, ODT and PDF. |

## Groups, components, links, federation

| Area | State | Notes |
|---|---|---|
| [Groups](groups.md) | yes | |
| Components, detail sets, apartment types, arrays | yes | A change to a component changes all its copies. |
| Links to another Lapin project, a DXF, a point cloud | yes | |
| Very large federated models as separate, tiled models | no | Not yet; a linked Lapin project comes in as a read-only module of the project. |
| Hide for now, select by region or lasso in 3D | yes | |
| [Levels](levels.md), copy to storeys | yes | |
| Trace of another level under a plan | simpler | One level under the plan, with a colour and an opacity; any view as a reference is not offered yet. |

## Studio and the Parts editor

| Area | State | Notes |
|---|---|---|
| [Studio](studio.md) solids: extrude, push-pull, round, hollow, split, repeat | yes | |
| Moving edges and vertices of a solid in 3D | yes | |
| SubD solids and cage editing | yes | |
| NURBS surfaces | no | |
| Meshes from other programs | simpler | Imported as references; they are not edited as solids. |
| STEP files | simpler | Surfaces are read; what Lapin draws only approximately is counted when it comes in. |
| Booleans | yes | |
| From 3D to BIM: a solid becomes an IFC element | yes | |
| [Parts editor](studio-parts.md) and [families](families.md) | simpler | Parts from sketches and formulas, with parameters; joins to walls outside the part are not kept when it is rebuilt, and an imported element or a Studio solid cannot be added. |
| [Cutter bodies](cutter-bodies.md) | simpler | The ghost of a part's own body cannot be hidden on its own yet; View → Cutters hides all. |
| Furniture from parametric types | yes | [Furniture](furniture.md). |

## MEP

| Area | State | Notes |
|---|---|---|
| [Systems as schematics](mep.md): heating, water, drainage, electrical, ventilation, gas | yes | Sources, endpoints and runs, as real IFC elements. |
| Cable trays, fans | yes | |
| Flows, sizes, velocities and pressure of water, drainage and duct runs | simpler | Worked out from fixture units and terminal flows after the page's rules, to check a layout; not a full hydraulic design program. |
| Clash detection with BCF | yes | [Clash detection](clash.md). |

## Interoperability

| Area | State | Notes |
|---|---|---|
| IFC export, IFC4 and IFC4X3 | yes | [Import and export](import-export.md); names, types, layers, GlobalIds and quantities kept. |
| IFC import, recognising walls, floors, columns, beams, doors, windows | yes | What is not recognised comes in as a reference. |
| IFC import: editing what is not recognised | simpler | A reference can be moved, turned and copied, not reshaped. |
| IFC checks (IDS 1.0) | yes | [IDS checks](ids.md). |
| BCF remarks | yes | |
| Fragments, BIM Open Schema | yes | |
| DXF import and export, DWG import | yes | |
| Point clouds (LAS, LAZ, E57, PLY, XYZ, PTS, CSV) | yes | Open formats only. |
| Gaussian splats | simpler | Shown and measured; not exported with the model. |
| 3D export: GLB, glTF, USD, USDZ, DAE, OBJ | yes | |
| Mesh import: OBJ, STL, glTF, PLY, DAE | yes | As references. |
| [Speckle](import-export.md#speckle): send and receive | yes | Desktop app only. |
| [Archicad](archicad.md) through the Tapir add-on | simpler | Desktop app only; Lapin does not run GDL scripts; library parts are listed, not made. |
| Revit files (.rvt, .rfa) read directly | no | Use IFC or Speckle. |
| SDNF, JG Structures | yes | |
| COBie | no | |
| [Send to Twinmotion or D5](send-to-renderer.md), to Blender | yes | Desktop app only. |
| Lapin for the browser (one .html file) | yes | A snapshot: readers cannot change the project. |

## Collaboration and CDE

| Area | State | Notes |
|---|---|---|
| [Live sharing](sharing.md) of the open project | yes | Encrypted end to end; undo is your own. |
| [Project folder and issues](cde.md), ISO 19650 naming, transmittals | yes | |
| Working on a [CDE server](cde-server.md) | simpler | You need your own server; Lapin does not host one for you. |
| [Reference documents](reference-documents.md) register | yes | |
| Versions and recovery after a crash | yes | [Files](files.md). |

## Scripting and AI

| Area | State | Notes |
|---|---|---|
| [Python scripts](python.md) in a notebook | yes | Desktop app only; your own Python 3.11 or newer. |
| Record what you do as a script | yes | |
| [Visual graphs](graphs.md) | simpler | Nodes from Lapin's own commands; a graph does not run code or read files. |
| [Connect an AI agent](mcp.md) (MCP) | yes | Desktop app only. |
| [Model assistant](assistant.md) | simpler | A local model; it proposes values for you to approve. Desktop app only. |
| [Extensions](extensions.md) and extension modules | simpler | Extension modules run in the desktop app only. |

## Platforms and languages

| Area | State | Notes |
|---|---|---|
| macOS desktop app | yes | Signed and notarized. |
| Windows desktop app | simpler | Each build is tested by hand on Windows before it is published. |
| Linux desktop app (.deb, .rpm, AppImage) | simpler | On NVIDIA graphics, Lapin sets switches the window needs; the AppImage can be slower. |
| Updates | yes | Desktop app only. |
| [In the browser](getting-started.md) | simpler | The same app, a little slower; the features marked "desktop app only" are missing. |
| [Interface languages](help.md) | yes | Over twenty, from Romanian and English to Japanese, Hebrew and Thai; this guide exists in a dozen of them. |
| Free, open source | yes | MIT licence. |
