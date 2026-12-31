# Sfinții Trei Ierarhi, Iași: the dimensions behind the model

The numbers `trei_ierarhi.py` builds from, the register id behind each, and whether it is **measured** (a value of the
dimension register, with its confidence A, B or C), **derived** (worked out from measured values) or an **estimate** (a
recommendation of the uncertainty register, or the model's own choice, read from the photos). No value is presented as
measured that is not.

## Scope

- **The building:** the church of the Three Holy Hierarchs (Vasile Lupu, 1637–1639) in its **present state**, after
  André-Émile Lecomte du Noüy's restoration of 1882–1887 (UNC-008): the towers rebuilt taller and sharper, the wall
  between pronaos and naos replaced by three arches on two pillars, the roof and eaves reshaped. Every element carries
  `HistoricLayer` = "present state, after the 1882–1887 restoration (UNC-008)".
- **Sources:** the user's documentation in `trei_ierarhi/` (outside git): `research/dimension_register.csv` (DIM-001..022),
  `research/uncertainty_register.md` (UNC-001..008), `research/source_register.csv` (SRC-001..010),
  `architecture/coordinate_system_proposal.md`, `building_hierarchy.md`, `architectural_systems.md` and 21 photos
  (Wikimedia Commons, mixed licences: they are not in the repository).
- **Coordinates `TI_GLOBAL`:** the origin on the finished floor in the middle of the naos, under the main tower; +x toward
  the altar (liturgical east), +y north, z up. The project's base point stands at DIM-001/002, its north angle −22°: Lapin
  keeps the angle from the project's north (+y) to true north, counter-clockwise, and +x must point 68° east of north
  (DIM-003): 68° − 90° = −22°. (The documentation calls this "TrueNorth 68°": 68° is the axis's azimuth.)

## Values

| Parameter | Value | Register | Kind | Note |
|---|---|---|---|---|
| `latitude`, `longitude` | 47.15970° N, 27.58443° E | DIM-001, DIM-002 | measured (A) | OSM way 42251470's centroid |
| `axis_azimuth` | 68° | DIM-003 | measured (A) | the project's north angle −22° (above) |
| `L01`…`L05` | 5.50, 11.20, 14.50, 16.50, 23.50 m | coordinate_system_proposal §4; UNC-002 | estimate | each storey as high as the gap to the next |
| `X01`…`X07` | −18.50, −14.00, −10.25, −6.50, 0, 5.00, 12.00 m | coordinate_system_proposal §3.1; UNC-003 | estimate (derived from DIM-004) | see "A conflict in the documentation" |
| Y01…Y09 | ±6.50, ±5.00, ±3.80, ±1.30, 0 | coordinate_system_proposal §3.2 | derived | from the widths and the wall thickness |
| total length | 30.50 m (X01 to X07) | DIM-004 (30–32 m) | measured (B) | the check allows 30–32 m |
| `body_width` | 10.00 m | DIM-005 | measured (B) | |
| `triconch_width` | 13.00 m | DIM-006 | measured (B) | the lateral apses' outsides at ±6.50 m |
| `t_wall` | 1.20 m | DIM-009 (> 1.0 m); UNC-001 | estimate | UNC-001's recommendation for the body |
| `t_apse` | 1.05 m | UNC-001 (1.00–1.10 m) | estimate | in the middle of a facet |
| `t_porch_wall` | 1.00 m | UNC-003 | estimate | the wall between porch and pronaos, its east face on X02 |
| `apse_sides` | 5 facets | DIM-011; photo 04 | photo | five facets seen on the altar apse |
| altar apse | centre x = 7.245 m, inside radius 3.705 m, facets 3.09 m | DIM-004, DIM-011, UNC-001 | derived | the polygon's end corners flush with the body's faces, its apothem reaching X07 |
| lateral apses | centred on the naos's inner faces (y = ±3.80), inside radius 1.65 m, facets 1.75 m | DIM-006, DIM-011, UNC-001 | derived | shallow: see "What the registers force" |
| `niche_w`, `niche_h`, `niche_d` | 2.20 × 2.60 m, 0.55 m deep, two each side | SRC-003, SRC-004 | estimate | the funerary niches; their number and sizes are not in the sources read |
| `pillar_y` | ±1.30 m | DIM-013; grid Y04/Y06 | measured (A) for the count; position from the grid | |
| `pillar_size`, `pillar_h`, `capital_h`, `capital_w` | 0.95 m square, 3.60 m, 0.45 m, 1.25 m | DIM-012, DIM-013; photo 19 | estimate | arches spring at 4.05 m, spans 1.87, 1.35, 1.87 m |
| bay | 7.60 m square (the inside width) | derived from DIM-005, UNC-001 | derived | both towers' bays |
| great arches | spring at 7.40 m, crown at L02 = 11.20 m | SRC-006; UNC-002 | derived | so that the oblique arches spring at L02 (coordinate_system_proposal §4) |
| oblique arches, lower | 4, on a square turned 45° through the great arches' crowns, crown 13.89 m | DIM-016; SRC-006; photo 20 | measured (A) count, derived geometry | `t_oblique` 0.40 m estimate |
| oblique arches, upper | 8, on an octagon round the drum, 14.19 → 15.14 m | DIM-017; SRC-006; photo 20 | measured (A) count, derived geometry | `t_oblique2` 0.35 m estimate |
| `t_pendentive` | 0.60 m | SRC-006 | estimate | spherical, through the bay's corners |
| `drum_r_in` | 1.95 m (3.90 m across) | UNC-006 (3.80–4.20 m) | estimate | |
| `conch_spring_lateral` | 6.00 m | UNC-002 | estimate | the lateral apses' conches; the altar's springs with the great arches |
| `ridge` | 15.00 m | DIM-008 | measured (B) | the roof's pitch is solved on the built roof so its top reaches it (35.5°); photo 02 shows a flatter roof, which would need the eaves higher than UNC-002's 11.20 m |
| `roof_overhang` | 0.60 m | photo 01, 09 | estimate | |
| `tower_base`, `base_top` | 8.00 m square, top at 15.60 m | UNC-002 (14.00–16.50 m) | estimate | |
| star plinth | two steps, 16 corners (two squares turned 45°) | DIM-015; photo 07, 08 | estimate | |
| `drum_R`, `drum_recess` | 2.60 m to the points (5.20 m across, UNC-006's lower bound), faces set back 0.15 m | DIM-015 (16 corners, A); UNC-006 (5.20–5.60 m) | estimate | drum from L04 to L05; photo 02 shows drums slimmer still (about twice as high as wide) |
| `spire_overhang`, `spire_flare` | 0.40 m, 0.45 m | photo 08 | estimate | spire 4.90 m high, octagonal, bell-cast foot |
| `cross_top` | 30.00 m | DIM-007 | measured (B) | the main tower's cross |
| `cross_h` | 1.60 m | photo 01, 08 | estimate | ball and cross |
| `tower2_drop` | 0.60 m | UNC-002 ("slightly dominant or equal") | estimate | the pronaos tower's cross at 29.40 m |
| `buttress_w`, `buttress_proj` | 0.90 m, 1.20 m, three set-backs | UNC-004 (0.85–1.00 × 1.10–1.40 m, 2–3 set-backs) | estimate | 14 buttresses; their places from photo 01, 05, 07 |
| `apse_win_w` × `apse_win_h`, sill | 0.70 × 2.60 m, 1.90 m | DIM-018 (count, A); UNC-005 | estimate | three per apse in the middle facets, under the belt (photo 01, 12) |
| `tower_win_w` × `tower_win_h` | 0.50 × 2.20 m, sill 1.90 m over the drum's foot | UNC-005 | estimate | 8 per drum |
| `upper_win_w` × `upper_win_h`, sill | 0.80 × 2.80 m, 6.85 m | UNC-005; photo 05 | estimate | pronaos (2 each side), porch (1 each side), west (1), naos (1 each side): count and places estimated |
| `door_w` × `door_h` | 1.40 × 2.50 m | DIM-019 (count, A); UNC-005 | estimate | the porch's north and south doors, each in a pointed Gothic portal of three stepped orders with a tympanum (photo 13; 1.98 m wide, so it fits the narrow porch) |
| `plinth_top` | 0.80 m | UNC-002 | estimate | |
| `belt_low`, `belt_high` | 5.20, 5.80 m | DIM-021; UNC-002 | estimate | |
| `arcature_low`, `cornice_low` | 10.00, 10.80 m | photo 01, 07 | estimate | the blind arcade and the cornice under the eaves |
| `registers_lower`, `registers_upper` | 12, 14 | DIM-020 (> 30, A) | estimate (split) | 33 bands round the building in all (below) |
| `relief_min`, `relief_max` | 0.03, 0.08 m | UNC-007 | estimate | the registers' relief |
| `belt_pitch`, `belt_cord` | 0.30 m, 0.11 m | photo 12, 16 | estimate | the rope's twist and thickness |
| `arcature_pitch` | 0.90 m | photo 01, 07 | estimate | niches 0.46 m wide |
| `iconostasis_h`, `iconostasis_t` | 7.00 m, 0.40 m | SRC-004; photo 21 | estimate | on X06 |

### The registers (DIM-020)

Round the building, bottom up: the plinth; twelve lower registers (the last one in dark stone, photo 01 and 07); the
median belt: a lower band, a dark ground, the twisted rope, an upper band; fourteen upper registers; the blind arcade; the
cornice. That is 33 bands and the rope, against "more than 30" (DIM-020). Each band's profile is one of seven families
(layered panel, half-round, sawtooth, cavetto, beads, chamfer, three fillets), taken in turn so that no two neighbours are
alike (SRC-005: "no band repeats the motif of the next"), its relief between 3 and 8 cm (UNC-007). Each drum carries four
registers and each square base two (a register and a cornice). The carved motifs themselves are not modelled (UNC-007).

## A conflict in the documentation

UNC-003 places the compartments on a 30.50 m body from x = −15.25 to +15.25 m (porch −15.25..−10.75, pronaos −10.75..−3.25,
naos −3.25..+8.25, altar +8.25..+15.25). `coordinate_system_proposal.md` and `building_hierarchy.md` put the origin in the
middle of the naos under the main tower and use X01 = −18.50 … X07 = +12.00 (the same lengths, 4.50 + 7.50 + 11.50 +
7.00 m, shifted by 3.25 m). The model follows the coordinate system (its origin is the one the task names); the
compartments' lengths are the same either way.

## What the registers force

- **The lateral apses are shallow.** With the body 10.00 m wide, walls 1.20 m thick and the triconch 13.00 m across, an apse
  centred on the naos's inner face has 2.70 m from that face to its outside; less its 1.05 m wall, 1.65 m inside. The real
  apses look larger in plan sketches. If a survey gives DIM-006 larger (for example 14–15 m), change `triconch_width`: the
  apses, their windows, the conches, the roof and the registers follow.
- **The altar apse's facets** come out 3.09 m long; DIM-022 (OSM, confidence C) gives 4.7–6.2 m, which with five facets
  would make the apse far wider than the body. Photo 04 shows five facets: the model keeps five and notes DIM-022 as a
  conflict.
- **The towers' square bases** must stand above the ridge (15.00 m) to be seen as in photo 01: their tops are at 15.60 m
  (UNC-002: 14.00–16.50 m).

## Simplifications

- The carving of the registers (rosettes, interlaces, vases, arcatures' colonnettes) is not modelled (UNC-007, LOD 250).
- The buttresses do not carry the registers on their faces (photo 10 shows them carved too).
- The arcade's spandrel ends at the great arches' springing; above it the naos's west vault is open to the pronaos.
- The vaults over the porch and the pronaos's west part are simple barrels; the bays' lunettes between the pendentive
  ring and the oblique arches are the tower base's flat underside.
- The roof is one hip roof; the real one is "broken" (pantă frântă) with a profiled eave. It is not cut round the towers'
  bases (FINDINGS.md): inside them its deck crosses the vaults' void, seen from below and in the longitudinal section.
- The registers stand 2 mm off the walls' faces (FINDINGS.md), and the median belt's rope is not quite closed (32 open edges).
- Window and door sizes, the niches, the iconostasis and the places of the porch's, pronaos's and naos's windows are
  estimates.
- The bell tower (1654), the Gothic Hall and the monastery's precinct are not modelled.

## Sources

The register ids above point to the user's `research/source_register.csv`:

- SRC-001: Wikipedia (ro), Mănăstirea Sfinții Trei Ierarhi din Iași.
- SRC-002: Wikipedia (en), Trei Ierarhi Monastery.
- SRC-003: Monumente Iași (DJC Iași), the monument's record.
- SRC-004: Mănăstirea Sf. Trei Ierarhi, official site.
- SRC-005: CIMEC / INP, the national heritage database.
- SRC-006: Gheorghe Balș, *Bisericile moldovenești din veacurile al XVII-lea și al XVIII-lea* (1933).
- SRC-007: UAUIM, the Tzigara-Samurcaș archive (not read).
- SRC-008: OpenStreetMap, way 42251470.
- SRC-009: Wikimedia Commons, the church's category (the photos).
- SRC-010: Iași tourist and architecture guides (CNGI, Iași Travel, Doxologia).
