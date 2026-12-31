# Worked example: seismic analysis of a reinforced concrete frame

A three-storey reinforced concrete frame analysed by modal response spectrum after P100-1/2013, with the slabs as shells and the bars checked after EN 1992-1-1. It is the model of the video tutorial "Seismic analysis: concrete frames" (`lapin-film/themes/structural-analysis-3.mjs`, which builds it by commands), saved here as `seismic-frame.lapin` (open it in Lapin, then Structure → Load cases… → Run analysis). Every value is indicative: the site's ag and TC, q and the results are for checking the software, not for a design.

## The model

- **Grid:** 5 m, 3 bays along X by 2 along Y (15 × 10 m), 12 columns per storey.
- **Storeys:** ground floor 0 m, first floor 3 m, second floor 6 m (3 m each), roof slab at 9 m; pad footings under the columns.
- **Sections:** columns C45x45 (0.45 × 0.45 m), beams B30x50 (0.30 × 0.50 m) on every grid line of every storey (17 per storey), slabs 15 cm over each storey, the outline 0.225 m outside the grid (the columns' outer faces).
- **Material:** Concrete C25/30, density 2500 kg/m³ (set in Manage → Materials → Data).
- **Loads:** the standard cases (Add standard cases): G1 self weight, G2 finishes, Q-A imposed load (category A), S snow, W wind, with the default CR 0-2012 combinations.
- **Seismic (Results… → Seismic):** P100-1/2013, ag = 0.30 g, TC = 1.6 s, importance class II (γI,e = 1.2), q = 6.75 (5 · αu/α1 with αu/α1 = 1.35, a multi-storey multi-bay frame of high ductility). Defaults kept: ξ = 5 %, CQC, the 30 % rule, accidental eccentricity 0.05, concrete cracked × 0.5, no imposed diaphragm (the shell slabs tie each floor), drift limits 0.005 h (SLS) and 0.025 h (ULS), ν = 0.5.

## Results (main, 08.12.2026)

| | X | Y |
|---|---|---|
| Fundamental period T1 | 0.3777 s (mode 2) | 0.3851 s (mode 1) |
| Effective modal mass of T1 | 85.7 % | 85.4 % |
| Base shear (CQC, with torsion) | 361.3 kN | 360.5 kN |
| Base shear, lateral force method | 344.2 kN | 344.2 kN |

- **Mass:** 309.71 t on the free nodes, 8.88 t on the supports. Slabs meshed into 1800 quads (0.5 m).
- **Modes:** 1 sway Y 0.385 s, 2 sway X 0.378 s, 3 torsion 0.321 s (no translational mass), 4 and 5 second sway modes 0.123 / 0.122 s; 90 % of the mass reached in both directions by mode 5.

| Storey | Mass (t) | SLS drift X / Y (m) | θ X / Y |
|---|---|---|---|
| Ground floor | 106.12 | 0.0066 / 0.0068 | 0.037 / 0.038 |
| First floor | 106.35 | 0.0085 / 0.0088 | 0.038 / 0.040 |
| Second floor | 97.24 | 0.0056 / 0.0059 | 0.019 / 0.020 |

Every drift is within its limit (0.015 m SLS, 0.075 m ULS) and θ < 0.1, so second-order effects are neglected.

- **EN 1992 checks:** 36 columns, utilisation at most 0.175 (axial force and biaxial bending, G1 + AEd); 51 beam pieces, at most 0.196 (torsion with shear, EN 1992-1-1 6.3, G1 − AEd; the slabs twist the beams); the slabs at most 0.263 (slab shear without shear reinforcement, G1 + AEd). Punching (6.4) is not checked at its columns: beams frame into every one of them both ways, so the slabs are beam-and-slab floors (decision 1692), and each slab's notes name the columns and the reason. Before that fix the slabs showed a false punching failure of 1.31–1.38.

The values are pinned by `engine/tests/Lapin.Engine.Tests/SeismicFrameExampleTests.cs`, which builds the same model by commands.

## What the example does not show

Capacity design (strong columns, weak beams; shear from the beams' capacity), ductility classes (q is a number the user gives), P-Δ in the seismic combination and nonlinear (pushover) analysis are not in Lapin yet (docs/plan-fem.md).
