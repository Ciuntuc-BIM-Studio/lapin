# ACI 318-25 and AISC 360-22 as project design standards

Issue #190 (buildsmart888), decision 1179. Proposed 05.12.2026; stage 1 built.

The request: let a project check its reinforced concrete by **ACI CODE-318-25** and its steel by **ANSI/AISC 360-22**
(LRFD first), chosen independently, the standard and edition shown in the results, each governing check with its location,
combination, concurrent forces, capacity or required reinforcement and clause, the modelled reinforcement beside the
requirement, the scope's limits said, and the checks verified against the author's fixtures and independent worked examples.

Lapin's design checks were Eurocode only (`Lapin.Analysis/Design`: `SteelDesign` EN 1993-1-1, `ConcreteMembers` and
`ConcreteDesign` EN 1992-1-1 with its NDP profiles as rule-pack data, decisions 1064 and 1129; `TimberDesign`,
`MasonryDesign`; `DesignRun` derives them from the analysis on every ask; docs/plan-fem.md §12).

## 1. Licence and wording

The standards are copyrighted. Lapin implements their **published equations** from the clause numbers, in its own code and
words; no text of either standard is copied beyond an equation's reference (H1-1b, Table 22.5.5.1, F2-2…). The results are
**indicative**, as every Lapin check; the edition's errata (AISC's revisions page, ACI's errata) are the engineer's to
apply. Fixtures from users (issue #190's ZIPs) are read as data only; they are not committed (their licence is the
author's), so the tests feed their numbers in.

## 2. Architecture: a standard per material

- `DesignStandard` (key, material, label, edition, what it checks, what it does not) and `DesignStandards` (the registry:
  `EC2`, `ACI318-25` for concrete; `EC3`, `AISC360-22` for steel, the Eurocode first and the default).
- The project's choice lives in its `analysisDesign` (`concreteStandard`, `steelStandard`), set by `analysis.setDesign`
  (one undo step; null back to the Eurocode). A project that names none — every project before this — checks exactly as
  before: the Eurocode paths are untouched (the design tests pass unchanged).
- `DesignRun.Bars` dispatches by the member's material to the standard's checker: `SteelDesign` or `AiscDesign`,
  `ConcreteMembers` or `AciDesign`. A checker takes the member's geometry, materials and lengths as a record of its own
  (`SteelMember`, `AiscMember`, `ConcreteMember`, `AciBeam`) and the design sets (`ForceSet`: a combination's forces at the
  stations) and returns `Check`s (key, name, clause, utilisation, values, note, done) and, for concrete, `Required`.
  `Checks.Worst` keeps each check's worst set, so the governing combination and station come with every check.
- What a standard leaves out is said twice: in the run's notes (from `DesignStandard.NotChecked`) and on the element
  (a check with `done: false`, as a column under ACI in this stage, or a section AISC's stage does not cover).
- Results: `analysis.checks` has `standards` {concrete, steel} and each member its `standard`; `analysis.check` the same
  per element; the table shows a **Standard** column and the line above it the run's standards; each check's clause
  names its standard (`ACI 318-25 22.5, 9.6.3, 9.7.6.2.2`, `AISC 360-22 H1.1 H1-1b`).
- A further standard (CSA, AS, a national code) is a checker and a registry row; the dispatch is the only place that
  knows them. A national pack can later choose the default standard per material (as it chooses NDP profiles).

## 3. ACI 318-25 (SI)

Units: the checkers work in N and mm, the engine in kN, m and m²; f'c from the concrete (Lapin's fck is a specified
cylinder strength, the same quantity), fy and fyt from the project's **fyk** (default 420 MPa, Grade 60), fyt for shear at
most 420 MPa (20.2.2.4), normal-weight concrete (λ = 1).

Stage 1, beams (`AciDesign`, `AciBeam`):

- **Flexure** (22.2): the Whitney block, β1 by Table 22.2.2.4.3, φ by the net tensile strain (Table 21.2.2: 0.65 at εty,
  0.90 from εty + 0.003); a beam must reach εt ≥ εty + 0.003 (9.3.3.1), which gives As,max of a singly reinforced section;
  As,min = max(0.25√f'c, 1.4) bw d/fy (9.6.1.2). The axial tension of the same station is taken (moments about the gross
  centroid), a compression is not (on the safe side). Each face's governing station is reported; with modelled bars,
  Mu/φMn and εt; without, the need over As,max.
- **Shear** (22.5): Vc by Table 22.5.5.1 — (a) 0.17λ√f'c and (b) 0.66λρw^⅓√f'c with Av ≥ Av,min, (c) with λs without —
  plus Nu/6Ag (≤ 0.05 f'c), Vc ≤ 0.42λ√f'c bw d; Vs = Av fyt d/s; the section's limit Vs ≤ 0.66λ√f'c bw d (22.5.1.2);
  Av,min/s (9.6.3.4) where Vu > 0.5φVc; the spacing limits d/2 and 600 mm, or d/4 and 300 mm where Vs > 0.33√f'c bw d
  (9.7.6.2.2). Each station with its own N and the bars its moment's sign puts in tension.
- **Torsion**: the threshold Tth = 0.083λ√f'c Acp²/pcp (22.7.4.1(a), with the axial tension's reduction); below φTth
  torsion may be neglected (22.7.1.1); above it the check says so and is not verified.
- **Minimum depth** (Table 9.3.1.1, × (0.4 + fy/700)) by the span system Lapin already finds (simple, end, interior,
  cantilever), and the **clear cover** against 40 mm (20.5.1.3.1).
- **Provided against required**: the beam's type stirrups (zones, diameter, cover, as the rebar module lays them) give
  Av/s and s per zone; the rebar module's bars hosted by the beam (`LapinRebar`, layer Top/Bottom) give As per face (count
  × copies across; a face's bars summed as if all cross one section — laps not told apart) and the bar diameter that
  sets d. **Bars provided** and **Stirrups provided** compare them with the requirement (As,min included; 9.6.1.3's 4/3
  waiver not taken).

Not in stage 1 (said in the notes and on the element): columns (axial with biaxial bending, slenderness 6.6.4, ties
25.7.2), slabs (one-way and two-way flexure, one-way shear, punching 22.6), walls, torsion design (22.7.6), development
and splices (25.4, 25.5), crack control (24.3.2), deflections by calculation (24.2), deep beams (Chapter 23), seismic
(Chapter 18). The concrete slabs and walls are left out of the run's reinforcement under ACI rather than shown by EC2.

## 4. AISC 360-22, LRFD

E = 200 000 MPa and G = 77 200 MPa as the specification sets them (the analysis keeps the material's E). Axes: AISC's x
(major) is Lapin's local 3 (I33, Mz, Vy along the depth), y (minor) local 2 (I22, My, Vz). Fy from the material; Fu from
the EN grade (EN 1993-1-1 Table 3.1: S235 360, S275 430, S355 510 MPa…), else the rupture limit is not checked.

Stage 1, members (`AiscDesign`, `AiscMember`): doubly symmetric rolled I shapes, rectangular and round HSS.

- **Tension** (D2): yielding 0.9 Fy Ag; rupture 0.75 Fu Ae with Ae = Ag (no holes, U = 1; the note says so).
- **Compression** (E3, E4): Fe per axis from Lc/r (k·L, the user's or the ends'), and for an I shape torsional buckling
  Fe = (π²ECw/Lcz² + GJ)/(Ix + Iy) with Lcz the minor axis' length; Fcr by E3-2/E3-3; slender elements by Table B4.1a
  flagged (E7 not applied: not verified).
- **Flexure, major axis**: F2 (Lp, Lr, F2-2, F2-3 with rts and c = 1), F3-1 for a noncompact flange; F7 (yielding,
  flange and web local buckling) for rectangular HSS, F8 for round HSS. Lb is the member's unrestrained length (Lapin's
  `llt`: 0 where a slab braces it, else the member's length); Cb by F1-1 from the moment at the quarter points when Lb is
  the member's length (1.0 for a shorter segment), or the member's own `cb` (element design value, 1 to 3).
- **Flexure, minor axis**: F6 (min(Fy Zy, 1.6 Fy Sy), F6-2 for a noncompact flange), F7, F8.
- **Shear**: G2.1(a) (φv = 1.0, Cv1 = 1.0 where h/tw ≤ 2.24√(E/Fy)) or G2.1(b) for the web; G6 for an I's flanges; G4
  (h = H − 3t, kv = 5) for rectangular HSS; G5 (Lv = L/2) for round HSS.
- **Combined** (H1.1, H1.2): H1-1a/H1-1b at every station with that station's own N, Mx and My; Pc the compression or the
  tension strength by the sign of N.

Not in stage 1: channels, angles, tees, built-up and slender sections (E5, E6, E7, F4, F5, F9–F13), torsion and combined
stresses (H3), Chapter C stability (the direct analysis method, B1/B2; the forces are first order unless the analysis'
P-Δ is on), H1.3, net section and block shear, connections (Chapter J), web local yielding and crippling (J10),
serviceability, ASD. The αcr buckling lengths (EN 1993-1-1 5.2.2) are not used by AISC (k·L only).

## 5. Load combinations

ACI 318-25 (5.3.1) and AISC 360-22 (B2) take the strength combinations of **ASCE/SEI 7-22 §2.3.1**. A new built-in set
of factors **ASCE/SEI 7-22 §2.3.1 (LRFD)** (`asce7`, beside `en` and `cr0`, chosen like them in the combinations'
factors) generates: (1) 1.4D; (2) 1.2D + 1.6L + 0.5(Lr or S); (3) 1.2D + 1.6(Lr or S) + (L or 0.5W); (4) 1.2D + 1.0W + L
+ 0.5(Lr or S); (5) 0.9D + 1.0W. Mapping: D the permanent cases; Lr the variable cases of category H (roofs); S snow (its
arrangements alternatives); W wind (its directions alternatives); L every other variable case. L keeps 1.0 in (3) and (4)
(the 0.5 that 2.3.1's exception allows is the engineer's to write as their own combinations, the generated ones switched
off). Serviceability: D + L + (Lr or S), and D + 0.5L as the long-term one. Rain (R), the seismic combinations (6, 7)
and §2.5's extraordinary events are not made. When a project checks by ACI or AISC with another set, the run says so.

## 6. Stages

1. **Built (this change)**: the standards' registry and selection, ASCE 7 combinations, ACI 318-25 beams (flexure,
   shear, the torsion threshold, minimum depth, cover, provided against required), AISC 360-22 LRFD members (D2, E3/E4,
   F2/F3/F6/F7/F8, G2/G4/G5/G6, H1), the UI (two lists under Design values of the project, the Standard column, a bar's
   Cb), the guide (Analysis → Design standards).
2. ACI columns: P–M interaction by strain compatibility (22.4, the biaxial by the reciprocal load or the load contour),
   slenderness (6.6.4, the moment magnifier), ties and spacing (25.7.2), the longitudinal limits (10.6.1); ACI torsion
   design (22.7.6: At/s, Al, the combined stress limit) — the fixture's eight torsion beams and its column table.
3. ACI slabs: Wood–Armer moments (as the Eurocode path), As,min of 7.6.1/8.6.1 (0.0018 Ag), one-way shear, punching
   (22.6, the slab–column connections the analysis already finds), the provided slab bars (#176) — the fixture's slab tables.
4. AISC: channels, angles and tees (E4/E5, F9–F11), slender elements (E7, F4/F5), B1 amplification (Appendix 8) when
   P-Δ is off, H3 torsion for HSS; ASD as a second method (Ω instead of φ, ASCE 7 §2.4 combinations).
5. Reports: the design tables' export with the standard's columns (the fixture's CSV layout as a template).

## 7. Verification

- **Fixtures** (issue #190): fed the same forces, K = 1, Cb = 1, Lb = L, the tests reproduce RF-X 6,4's H1-1b ratio
  **0.220504** (4 decimals), its φcPn 204.232 kN, φbMnx 21.555 kN·m, φbMny 5.5206 kN·m, Lp 0.94669 m, Lr 3.75196 m,
  Fe,y 134.21 and Fe,z 464.13 MPa, the hip's compression ratio 0.196534, the 2.0 m and 3.0 m members' strengths, D2's
  425.018 and 542.576 kN, G2/G6's 112.8 and 154.006 kN; for concrete B L1 X 0,4's flexural steel with axial tension
  (296.2154 and 292.4230 mm², As,min 337.75), its Vc 94.913 kN, φVn 148.795 kN and ratio 0.28188, B G X 0,0's φVn
  211.8465 kN, φTth 2.8138 kN·m and Av,min/s 218.75 mm²/m (`AciAiscDesignTests`).
- **Independent examples**: the AISC Manual's W18×50 (Lp 5.83 ft, Lr 16.9 ft, φbMn 302 kip·ft at Lb 11.7 ft with Cb =
  1, φbMp 379 kip·ft); F1-1's Cb of a uniform load, 1.136; a textbook rectangle (b 300, d 500, 3Ø25, f'c 28, fy 420:
  a 86.6 mm, εt 0.0117, φMn 254.2 kN·m); β1, φ in the transition, As,max and Table 9.3.1.1 by hand.
- **On models**: the concrete frame of the analysis tests under ACI and an IPE 300 column under AISC with the ASCE 7
  combinations; the Eurocode report unchanged after a round trip of the choice (undo).
- **End to end** (`Issue_190_the_fixture_model_end_to_end_when_its_folder_is_given`, run when `LAPIN_ISSUE190_DIR` names
  the kit's folder; the fixture is not committed): the author's `.lapin` opened by Lapin's own loader, analysed by Lapin's
  solver, checked under the **ASCE 7** set (whose (1)–(3) are the fixture's G1–G3: LL_ROOF is category H, so Lr), the
  model's own combinations switched off and RF-X 6,4's Cb = 1: its H1-1b is **0.2205 under (3) = G3 at x = 2.236 m**, as the
  fixture says. B L1 X 0,4 by ACI: shear 0.276 against the fixture's 0.2819 (Lapin's d is 394 mm from the type's cover
  and stirrups and the modelled Ø16, the fixture's 386 mm from the bars' drawn position; ASCE's (2) keeps 0.5Lr where the
  fixture's governing G2-no-Lr drops it). Run on 05.12.2026: passed.
- **Left**: a member of two analytical pieces is checked per piece with the piece's length (RF-X 6,4's second piece is
  0.50 m long); per-element lengths are question 2 below.

## 8. Open questions, with recommended answers

1. **Edition text checks.** Lapin's ACI equations follow 318-19's SI forms, which 318-25 keeps for these clauses as far
   as the public summaries show; the Av,min trigger is taken as Vu > 0.5φVc (9.6.3.1). *Recommended*: the user (or the
   issue's author, who holds the standard) confirms 9.6.3.1's trigger and Table 22.5.5.1 against the 318-25 text before
   stage 2; the code names the clause so a change is one line.
2. **Physical members or pieces.** AISC's Lb and Lc are a physical member's, the analysis splits members at nodes. *Recommended*:
   check per element (sum the pieces' lengths for Lb and Lc when the pieces are collinear and unbraced between them), as
   the αcr lengths already compare with the element's whole length; stage 2.
3. **Default fy for ACI.** The project's `fyk` is shared with the Eurocode (default 500 MPa). *Recommended*: ACI takes
   the project's fyk when given, else 420 MPa (Grade 60), as built; a separate `fyAci` is not worth the confusion.
4. **ASCE 7's L factor 0.5** in (3) and (4). *Recommended*: keep 1.0 (always safe), the exception the engineer's own
   combinations; a project switch later if users ask.
5. **Which standard a new project starts with.** *Recommended*: the Eurocodes, unless the product or the national pack
   says otherwise (a later `defaults.concreteStandard` in a rule pack, like `concreteNdp`).
6. **Committing the fixtures.** *Recommended*: ask the author to put them under MIT (or CC0) in a pull request to
   `engine/tests/Lapin.Engine.Tests/Fixtures/issue-190/`; until then the tests keep their numbers only.
7. **Seismic (ACI Chapter 18, AISC 341).** *Recommended*: out of scope until stages 2–3 are done and a user asks.
