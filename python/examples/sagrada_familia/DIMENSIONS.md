# The Sagrada Família: the dimensions behind the model

The numbers `sagrada_familia.py` builds from, where each comes from and how sure it is. **The model is a geometric study
from public information, not an official or authoritative record of the basilica.** Nothing in it is a survey.

- **A**: stated by the Fundació Junta Constructora (its booklets and blog) or a peer-reviewed paper.
- **B**: a secondary source (Wikipedia, WikiArquitectura, the press), or worked out from A values.
- **C**: an estimate: the model's own choice where nothing is published, read from photographs or from the module.

`DIM-0nn` are the ids of the user's dimension register of 20.12.2026 (`sagrada_familia/research/dimension_register.csv`,
outside git); the values were checked again on 22.12.2026 against the sources below, and three of them corrected.

## Sources

| Id | Source | URL |
|---|---|---|
| B4 | Fundació Junta Constructora, *Booklet 4: Architecture* | https://sagradafamilia.org/documents/20142/1000561/Booklet_04.pdf/5eb8514a-7bd2-77d0-15dc-9c9c0315cf23 |
| B7 | *Booklet 7: The Passion façade* | https://sagradafamilia.org/documents/20142/1000561/Booklet_07.pdf/1d9c8f31-1c73-d9bd-4eee-024a935ecac4 |
| B9 | *Booklet 9: Interior of the Basilica* (EN; ES *Cuaderno 9*) | https://sagradafamilia.org/documents/20142/1000561/Booklet_09.pdf/283a74b1-9c07-cedb-6211-cf3cb4db7aad, https://sagradafamilia.org/documents/20142/1000558/Cuaderno_09.pdf/a66d843c-8318-2b75-3461-cab8619716fe |
| B10 | *Booklet 10: Bell towers, lanterns and sacristies* (February 2026) | https://sagradafamilia.org/documents/20142/1693659/SF_Booklet_10_20260227_digital_AF.pdf/b2061581-3ab8-b179-44b6-7825004f4162 |
| BLOG | The Basílica's blog, *Sagrada Família columns: the geometry, mechanics and materials of a stone forest* (11.07.2025) | https://blog.sagradafamilia.org/en/columnes-sagrada-familia-geometria-mecanica-materials-bosc-pedra/ |
| MAS | Masriera et al., *Les roques del Temple de la Sagrada Família*, Treballs del Museu de Geologia de Barcelona 13 (2005), 83–113 (peer-reviewed) | https://museucienciesjournals.cat/tmgb/issue/13-2005-tmgb/les-roques-del-temple-de-la-sagrada-familia-un-itinerari-petrografic-a-traves-dels-seus-elements-arquitectonics-i-ornamentals.pdf |
| ADELL | J. M. Adell, on the Sagrada Família Schools, *Informes de la Construcción* (2005) (seen through its abstract only) | — |
| WP | Wikipedia (EN, ES, CA) *Sagrada Família* | https://en.wikipedia.org/wiki/Sagrada_Fam%C3%ADlia |
| IMG | The user's reference photographs from Wikimedia Commons (IMG-001..IMG-010 of the source register, `sagrada_familia/references/`, outside git; CC BY / CC BY-SA, authors in the register). Read for proportions only: IMG-002 (the whole building from Plaça de Gaudí) scaled by the Nativity's 98 m towers, IMG-004 (the finials), IMG-001 and IMG-008 (Glory and Passion) | — |
| REG | The user's registers of 20.12.2026 (`research/`, `architecture/`; outside git): SRC-001..SRC-012, UNC-001..UNC-009 | — |

Not reached for this model: Mark Burry's and Josep Gómez-Serrano's papers on Gaudí's geometry (their figures would
replace several C values below), the booklets' Catalan *Quaderns*, the blog's column table (it is an image).

## Values

| Parameter | Value | Register | Source | Conf. | Note |
|---|---|---|---|---|---|
| `latitude`, `longitude` | 41.40369° N, 2.17433° E | DIM-003, DIM-004 | WP | B | the crossing |
| ground | 46 m above sea level; the floor about 4 m above the street | DIM-005, new | WP-CA; MAS | B / A | the block's paving is 4 m below the floor |
| `axis_azimuth` | 315° (+y, toward the apse, north-west) | DIM-006, UNC-009 | REG; MAS (Glory to the south, Nativity east, Passion west, the plan turned with the Cerdà grid) | C | the project's north angle −45°; the grid's exact azimuth (~43.6°) is not used |
| `block_side`, `block_chamfer` | 113.3 m, 20 m | DIM-001, DIM-002 | REG (Pla Cerdà) | B | not checked again |
| `M` | 7.5 m | DIM-007 | B9, B4 | A | every vault height and the Jesus tower are multiples of it |
| length, Glory facade to apse | 90 m (from y = −45 to +45) | DIM-008 | B9 (ES), MAS | A | the English booklet swaps 45 and 60 m: an error of that edition |
| transept | 60 m long, 30 m wide | DIM-009, DIM-016 | B9 (ES), MAS | A | |
| nave | 45 m across five aisles: 15 m + 4 × 7.5 m | DIM-010..DIM-012 | B9 (ES: "30 m the side naves, 15 m the central"), MAS | A | |
| `nave_bays` | 4 bays of 7.5 m | DIM-048 | REG (UPC) | B | |
| apse | centre at y = +22.5 m, presbytery columns on 7.5 m (second pass: on the central nave's lines; first pass 9 m), ambulatory 15 m, chapels to 22.5 m | DIM-018, UNC-005 | REG | C | the radii are the model's (UNC-005) |
| chapels | 7 round the apse, 3 m inside radius, 18 m high | DIM-018 | SRC-011 | A (count), C (size) | |
| presbytery | ten columns | new | B9 ("delineated by ten columns, raised two metres") | A | the platform's 2 m are not modelled |
| `t_wall`, `wall_h` | 1.20 m, 33 m (first pass 30 m) | DIM-101 | the aisles' vaults at 30 m (DIM-022) and their roofs over them; IMG-002 | C | |
| `choir_z` | 15 m | DIM-021 | B9 ("the choir on the side naves is 15 metres high", "15 to 20 metres") | A | |
| `aisle_vault` | 30 m | DIM-022 | B9 | A | |
| `nave_vault` | 45 m | DIM-023 | B9 | A | the transept's central arm takes the same (B9: same heights) |
| `crossing_vault` | 60 m | DIM-024 | B9 | A | |
| `apse_vault` | 75 m | DIM-026 | B9 ("the large hyperboloid that covers the apse") | A | |
| hyperboloids' throats and depths | 0.9, 1.4, 2.6 m; 4.5–14 m deep | UNC-007 | — | C | not published (UNC-007) |
| foundations | strips 3.0 × 1.5 m, pads 4 × 4 × 1.5 m | — | — | C | no foundation drawings are public |

### The columns

| Order | Points | Base Ø | Register | Source | Conf. | Material |
|---|---|---|---|---|---|---|
| porphyry | 12 (three squares) | 2.10 m | DIM-039, DIM-040 | MAS ("quatre columnes … diàmetre 2,10 m … pòrfir vermell"), BLOG, B9 | A | red Iranian porphyry; the four at the crossing |
| basalt | 10 (two pentagons) | **1.75 m** (register 1.40) | DIM-041, DIM-042 | MAS ("vuit columnes de base decagonal i diàmetre 1,75 m … basalt") | A | the eight round the crossing, under the Evangelists |
| granite | 8 (two squares) | **1.40 m** (register 1.05) | DIM-043, DIM-044 | MAS (octagonal, Ø 1.40 m, granite), BLOG, B9 | A | central nave, transept, presbytery |
| sandstone | 6 (two triangles) | **1.05 m** (register 0.70) | DIM-045, DIM-046 | MAS (hexagonal, Ø 1.05 m, Montjuïc stone) | A | side aisles, ambulatory |

The laws, all from BLOG (A): the column's whole height is, in metres, twice its points (12, 16, 20, 24 m); the base is as
high as its points in decimetres (0.6–1.2 m); the shaft is ten times the column's **inner** diameter and is its first
three sections; each section doubles the points by taking half the height and half the turn of the one before; the
column is the intersection of two helicoidal twists, one left and one right. DIM-047 read the 1:10 as base diameter to
pitch; BLOG's wording (inner diameter to shaft) is used.

Worked out by the model (B, from A values): the inner diameter is the star's after rounding (`inner_d`: 0.67, 1.12,
1.53, 1.78 m), so the shafts are 6.70, 11.18, 15.25, 17.79 m and the first sections 3.83, 6.39, 8.72, 10.16 m. The
model's choices (C): Ø across the star's tips before rounding; each prism turns ±90°/n over the first section (the two
differ by half a point's spacing at the knot, which is what doubles the points; BLOG gives no angle); the corners rounded
by two Chaikin passes (BLOG: "tangential parabolic arches"); the knot an ellipsoid as high as the capital and 1.5 times
the shaft's top radius; the branches six-pointed stars of 0.6 Ø, four per column (six for porphyry), leaning so their
tops stand 3 m out (`branch_spread`), reaching 0.5 m under their vault. The positions: on the module's crossings (B),
the presbytery's ten on a half circle of 9 m and the ambulatory's seven on 15 m (C). The total, 49 columns, is not
published (DIM-038's 36 free-standing columns could not be confirmed: C).

### The towers

| Parameter | Value | Register | Source | Conf. | Note |
|---|---|---|---|---|---|
| towers | 18: 12 apostles, 4 Evangelists, Mary, Jesus | DIM-027 | B10 | A | |
| `jesus_top` | 172.5 m (23 × 7.5) | DIM-028 | B10, B4 | A | finished 20.02.2026 (WP-ES) |
| `cross_h`, `cross_span` | 17 m, 13.5 m; four arms | DIM-029, DIM-030 | press (Euronews, Domus; PopSci gives 13 m) | B | not in B10 |
| `central_base_d` | 18 m (Jesus, Mary and the sacristy alike) | new | B10 ("all roughly eighteen metres") | A | |
| `mary_top` | 138 m, a twelve-pointed crown | DIM-031 | B10 | A | the star 7 m across (DIM-116, WP: "a 7 m twelve-pointed illuminated crystal star", B); the tower stands on the ambulatory's roof (45.5 m), round the apse's hyperboloid |
| `evangelist_top` | 135 m (18 × 7.5) | DIM-032 | B10, B4 | A | B10: bridges to Jesus at 85 m (not modelled), eight ribs |
| `evangelist_base_d` | 10 m (first pass 12 m) | DIM-110 | IMG-002, IMG-001 (a little wider than an apostle's) | C | not published; centres on the diagonals at 13.2 m from the crossing's middle, their feet on the roofs at 45.5 m, clear of the crossing's vault and the clerestory |
| Nativity apostles | 98.4, 107.0, 107.0, 98.4 m | DIM-034, DIM-035 | WP-EN (98 and 107 m); B10 (98.5–120 m) | B | finished 1925–1930 |
| Passion apostles | 107.4, 112.2, 112.2, 107.4 m | DIM-036, DIM-037 | WP-EN (107 and 112 m) | B | finished 1977 (B10) |
| Glory apostles | 112, 117, 117, 112 m | DIM-033 (corrected) | WP-EN, WP-CA (Andrew and James 112 m, Peter and Paul 117 m); B10's 120 m is the range's top | B | projected |
| `apostle_base_d` | 8 m | DIM-112 | IMG-002 (8.7 m against the 98 m tower) | C | not published |
| tower form | a paraboloid of revolution over a cylinder from 45 % of the height | new | B10 ("tower tops are parabolic") | A (form), C (proportion) | B10's ribs (12, 14, 20) and the facades' sections (square, rhomboid, decagonal) are not modelled |
| openings | slots 0.7 m wide in 8–12 columns and 8–12 rows | — | photographs | C | |
| the towers' spiral stairs | a double helicoid, 1.1 m wide round a 0.35 m core, 3.2 m a turn | — | photographs | C | |

### The facades and the Schools

| Parameter | Value | Source | Conf. | Note |
|---|---|---|---|---|
| Nativity portals | Hope 7 × 16 m, Charity 9 × 22 m, Faith 7 × 16 m, 6 m deep, parabolic arches | the portals' names: B4, WP | A (names), C (sizes) | no dimensions published |
| Passion narthex | six columns leaning inward, 20 m, 8° | B7 ("held up by six columns that slant inwards") | A (count), C (size, lean) | B7: eighteen more above them, not modelled |
| stained glass | three windows 4 × 18 m in each nave wall, 4 × 10 panes | photographs | C | |
| Glory narthex hypars | four, 7.5 × 3.75 m, 3 m of saddle | — | C | Gaudí's hyperbolic paraboloids, placed by the model |
| `schools_l`, `schools_w` | 24 × 12 m | ADELL ("unos 12 × 24 m") | B | the register's 10 × 20 m is not confirmed |
| `schools_h`, `schools_wave` | 5 m at the beam, walls' tops 3.8 ± 0.9 m, a sine of 1.5 waves | — | C | the conoid's form is ADELL's; its amplitude is not published |

## Second pass (22.12.2026): the roofs, the facades and the tower cluster

The first pass's model had no roofs over its naves, columns' branches through them and a bare central tower; the second
adds what makes the building read as itself. Almost nothing below is published as a number: the values are read from the
photographs (IMG) against the published heights, or follow from the plan, and are marked C.

| Id | Parameter | Value | Source | Conf. | Note |
|---|---|---|---|---|---|
| DIM-101 | `wall_h` | the outer walls 33 m | IMG-002; the aisles' vaults at 30 m (DIM-022) | C | |
| DIM-102 | `clere_top` | the clerestory from 30 to 50 m over the central nave's and the transept's column lines, the arms' upper end walls 33–50 m | B9 (central naves 45 m) | C | |
| DIM-103 | `nave_ridge` | the central roofs' ridges at 60 m, gabled from the eaves at 50 m | IMG-002, IMG-001 (no higher than the crossing's foot) | C | the real roof is a field of hyperbolic paraboloids and lanterns (Arup); here one prism |
| DIM-104 | `aisle_roof_high` | the side aisles' lean-to roofs from 33 m at the outer walls to 35.5 m at the clerestory | IMG-002 | C | low, so the clerestory's windows (36.3–44.5 m) stand clear of them |
| DIM-105 | — | the ambulatory under a half cone from the apse wall (33 m) to the Virgin Mary's tower (45.5 m) | — | C | |
| DIM-106 | `gable_h` | a gable 16 m high over each bay of the outer walls, a rose window 4 m across, a fruit finial | IMG-002 (the nave's side: four gables with fruit baskets) | C | |
| DIM-107 | — | the chapels' pinnacles 11 m, a tapered octagon turned 45°, a ball | IMG-002 | C | |
| DIM-108 | — | windows: two tiers in each bay of the outer walls (4–14 m, 17–29 m), one in each bay of the clerestory (36.3–44.5 m), 4.2 m wide, elliptical heads | IMG-005, IMG-007 | C | Joan Vila-Grau's glass as panels |
| DIM-109 | — | the choir galleries at 15 m over the side aisles of the nave and of the transept, parapets 1.1 m | B9 (choirs at 15 m, "15 to 20 metres") | A (height), C (extent) | the upper tier of balconies (IMG-005) is not modelled |
| DIM-110 | `evangelist_base_d` | 10 m | IMG-002, IMG-001 | C | |
| DIM-112 | `tower_inner`, `tower_outer` | the apostles' towers in pairs, centres at ±8.5 and ±22.5 m along each facade, 0.1 m clear of its wall | IMG-002 scaled by the 98 m towers: the central portal ~10 m between the inner towers, ~6 m between the towers of a pair | C | the facades are wider than the transept and the nave (WP-ES: 117 × 82.5 m overall) |
| DIM-113 | — | Jesus Christ's stepped base: three octagonal tiers 45–60 m (22 m across the flats), 60–72 m (20.4 m), 72–85 m (18.8 m) | IMG-001, IMG-003 | C | the bridges to the Evangelists at 85 m are B10's |
| DIM-114 | `pinnacle_share` | each apostle's finial the top 22 % of its height: a white spire with two rings of mosaic knots, a neck, two crossed red rosettes ringed with gold balls | IMG-004 | C | |
| DIM-115 | `symbol_h` | the Evangelists' symbols 9 m high, simple massing (the winged man, the bull, the lion, the eagle) | WP (the symbols); IMG-002 | C (size) | |
| DIM-116 | `mary_star` | 7 m | WP | B | |
| DIM-120 | — | the Nativity's portals: Charity 8.9 × 24 m, Hope and Faith 5.9 × 17 m, 10.1 m deep, gables to 1.9 × their height | IMG-002 | C | |
| DIM-121 | `cypress_top` | the cypress over the Charity portal to 60 m | IMG-002 (60–68 m against the 98 m towers) | C | |
| DIM-123 | — | the Passion's canopy: from 0.4 m in front of the towers 8.6 m out, falling 1 m outward, 1.5 m thick; the six columns 20 m, leaning 8° toward the facade | IMG-008; B7 | C | |
| DIM-124 | — | the pediment's chevron 42 m wide and 20 m high over eighteen bone columns 0.8 m across | B7, WP (eighteen columns); IMG-008 | A (count), C (size) | |
| DIM-125 | `glory_portico_z` | the Glory portico 60 × 16 m, its roof at 28 m | WP ("the portico", "seven large columns"); IMG-001 | C | projected; the staircase over Carrer de Mallorca is not modelled |
| DIM-126 | — | its seven columns hyperboloids of revolution, 1.1 m at the waist, 26 m | — | C | |
| DIM-127 | — | sixteen lanterns 13 m high on the portico | B10 ("the sixteen lanterns"), WP | A (count), C (size) | |
| DIM-128 | `glory_gable_top` | the Glory's central gable to 80 m between the inner towers, its window 5.2 × 16 m | — | C | projected; Gaudí's drawings show a far richer front |
| DIM-129 | — | seven doors in the Glory wall (the central triple), 2.8–3.2 × 9 m | WP (five naves, seven doors) | A (count), C (size) | |
| DIM-130 | — | the cloister round the apse: 6 m wide, 10 m high, 27.7–33.7 m from the apse's centre, 140°, sixteen arches | B7 ("Passion façade, cloister and sacristy": the cloister round the temple) | A (form), C (size) | only its apse half, where it shapes the silhouette |

## Disagreements kept open

1. Booklet 9's English text gives 45 m for the transepts; its Spanish text, MAS and WP give 60 m (used).
2. The Glory towers: 120 m in the register (B10's range top) against 112/117 m in WP (used, B).
3. The cross's span: 13.5 m (Domus, used) against 13 m (PopSci).
4. The porphyry column: 24 m by BLOG's law (used) against 25 m (Architonic).
5. The plan's size: 90 × 60 m on the axes (used) against 117 × 82.5 m overall with the porticoes (WP-ES); with the second pass's
   facades and porticoes the model measures about 126 × 89 m overall (the Glory portico to the cloister, the Passion's canopy to the Nativity's portals).
