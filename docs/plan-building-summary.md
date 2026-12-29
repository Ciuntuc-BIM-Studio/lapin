# The building summary (forum topic 200, Rychlas; proposed 29.12.2026, stage 1 started)

Rychlas asked on 21.11.2026 for "a summary of building information … and a schedule out of it", the figures a permit submission
needs (Poland's MPZP checks, PN-ISO 9836), and was promised it the same day; he asked again on 29.12.2026 ("necessary to use
Lapin for professional work") and the owner put it in the work session.

## 0. What exists

- **Area schemes** (`docs/user/rooms.md`, decision 1192 and after): Gross floor area and FAR area schemes, area types counted,
  exempt or excluded, walls measured by role, the **site area** (typed or a parcel), the **footprint** (the ground floor's outline
  from the walls, or areas of a type ticked Footprint), coefficients, caps, totals and **targets** as formulas, the area schedule
  and legend, `Lapin_AreaScheme` on the scheme's IfcZone.
- **Rooms**: net areas to the finished faces; outdoor spaces (terraces, loggias, balconies, porches) counted apart from the
  usable area.
- **Site**: parcels, hardscapes with types (build-ups), platforms, the garden extension's plants.
- **Assembly data** (`docs/plan-assembly-data.md`): a wall type's U-value from its layers.
- **Apartment types** (`docs/plan-units.md`).

What is missing is **one place** that gathers the building's figures, and several of the figures themselves.

## 1. The summary

A **Building summary**: one derived set of figures for the project's building (never stored; worked out on every ask, as the
estimate and the critical path are), shown three ways: a **schedule** (*Building summary*, placeable on sheets, CSV and
workbook like any schedule), a panel in **Project → Building summary**, and a property set **`Lapin_BuildingSummary`** on the
IfcBuilding in an IFC export. Every figure says how it was measured and can be overridden by a typed value (then marked as
typed). Rules differ by country: what counts where is the user's (presets indicative, as the area schemes' are), and figures
use the same formula names as the area schemes so targets can check them (`coverage <= maxCoverage`).

| Figure | How Lapin works it out |
|---|---|
| **Footprint** P_b | The vertical projection of the building's above-ground envelope onto the ground (PN-ISO 9836), parts below ground, steps, ramps and open balconies left out by default (each a switch); or the area scheme's footprint as today |
| **Gross floor area** | Per storey to the outside face of the walls, summed; switches for basements, attics, underground garages, terraces and balconies; per storey in the schedule |
| **Usable floor area** P_u | The rooms marked usable (a room property **Usable**: yes, no, or by its function: technical rooms, shafts and circulation no by default), to the inside faces |
| **Outdoor areas** | Balconies, terraces, loggias, porches (the outdoor spaces) and gardens, each apart |
| **Gross volume** V | The volume inside the building's outer faces, slabs and roof included (the envelope's closed solid per storey, summed) |
| **Height** H | From a reference ground level (the main entrance's ground, picked or the entrance door's sill) to the highest point of the roof covering, ridge, cornice or parapet (which one counts is a choice); cornice and parapet heights apart |
| **Storeys** | Above ground and below ground (by each storey's level against the reference ground level) |
| **Front facade width** | The width of the facade facing the road: the parcel's edge marked as the front, or a facade picked |
| **Roof pitch** | Each roof's pitch, least and greatest |
| **Site figures** | Site area, coverage ratio (footprint / site), paved areas by category, **biologically active area** |
| **Envelope** | Areas of exterior walls (net), windows, doors, roof and ground slab; the area-weighted U-value of each kind |
| **Energy** EU, EK, EP | Not calculated by Lapin (an energy certificate's method): fields to type them from the certificate, shown with the rest |
| **Units and parking** | The number of units by use with their areas (apartment types), and the parking spaces in the building and on the plot |

## 2. Stages

| Stage | What |
|---|---|
| **S1** (built 29.12.2026, decisions 5011–5014) | The summary's engine and schedule with the geometric figures: footprint (PN-ISO 9836 and the area scheme's), gross floor area with its switches, usable area with the room's Usable property, outdoor areas, gross volume, height with the reference ground level, storeys above and below, roof pitch, site area and coverage; the schedule kind, the Project panel, `Lapin_BuildingSummary` in IFC; overrides; tests first |
| **S2** | The site: a **category** on hardscape types and on drafting hatches (sidewalk, road, parking, paved, cobbled, terrace, plus the user's own marks), paved areas by category, the biologically active area (site area less footprint and paved areas, plus a share of green roofs and terraces, the share a user coefficient; Poland's 50 % shipped as indicative), the front facade width from the parcel's front edge |
| **S3** | Envelope and thermal: the envelope areas and area-weighted U per kind; the typed energy figures; units by use and the parking spaces |
| **S4** | Presets (indicative): Poland (MPZP, PN-ISO 9836), Romania (POT, CUT, Ac, Ad, Au), each a set of switches and targets the user edits; the guide's page and scene |

## 3. Principles kept

Derived on every ask, never stored; one rule per figure, the same as quantities and schedules use; norms are the user's (presets
marked indicative); an IFC import stays as the file is (the summary reads it, adds nothing to its elements); new strings in every
language; the user guide updated with each stage (EN, RO).
