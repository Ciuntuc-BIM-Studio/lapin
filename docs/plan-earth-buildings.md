# Earth buildings: design and checks (rammed earth, adobe, cob, CSEB, earth plasters)

Proposed 06.12.2026 (decision 1211). Stage S1 built on 06.12.2026 (decision 1225, branch `feat/earth-s1`; see "S1 as built" below). The user's request, summarised: implement the easy parts first, and in
the medium and long term as much support as possible for:

- the German rules (Lehmbau Regeln, DIN 18940–18948);
- the Eurocodes by analogy (EN 1996, EN 1998, EN 1997);
- New Zealand's NZS 4297/4298/4299;
- Australia's HB 195 and CSIRO Bulletin 5;
- the USA's ASTM E2392 and 14.7.4 NMAC;
- Peru's E.080;
- research-based methods: nonlinear FE, limit analysis of no-tension material, and suction-dependent strength.

This plan says, for each source:

- what it checks;
- what is public and what is paywalled;
- what that means for Lapin's licence;
- in what order to build it, so that each stage fits the existing `analysis` module (docs/plan-fem.md §12, docs/plan-aci-aisc.md).

## 0. In short

- **Earth is checked like masonry, with its own material and its own safety formats.** Lapin's masonry checks already work like this (`MasonryDesign`, `WallForces`, docs/plan-fem.md §12.5):
  - forces per wall, per storey and per combination;
  - compression with slenderness, sliding shear, in-plane bending with axial force;
  - a walls table and colours by utilisation.

  Earth adds the following:
  - a material family (`Lapin_Earth`);
  - three safety formats: allowable stress, capacity reduction φ, and partial factors γM;
  - prescriptive rules: thickness, slenderness, openings, wall density, plinth, bond beam;
  - later: seismic mechanisms, moisture and erosion, nonlinear FE and foundations.
- **No code's values ship as Lapin's.** Every code becomes a **profile in the project's rule pack** (`earthCodes`, like `concreteNdps`, decision 869):
  - The user enters the code's values from their own copy.
  - Lapin ships only a **"Generic earth (indicative)"** profile built from public research. It also ships **empty templates** per code, which hold the parameters' names and units, never the norm's values, tables or clause text.
  - Two codes are official legal texts, free in their gazettes: Peru's E.080 and New Mexico's 14.7.4 NMAC. They *could* ship as indicative presets with their citation. That is open question Q3.
- **Easy first.** S1 covers the material, wall checks over the existing analysis, and the prescriptive rules. S2 makes code profiles editable data. After that come seismic, moisture, nonlinear FE and foundations.
- **Shipping:** one open MIT module, `earth`, registered into `analysis`'s design dispatch through a small hook. This follows decision 742: nothing of structural analysis is premium.

## 0.1 Position (the user's decision, 06.12.2026)

- **The `earth` module is clearly experimental.** Its `module.json`, its ribbon group, its dialog, its property section and its schedule say "experimental".
- **All values are indicative; the methods are public engineering methods** taken from the general approach of the international codes (no-tension stress blocks, Coulomb friction, slenderness reductions, bearing), never a code's text.
- **Lapin takes no responsibility for the results**: the user or the engineer verifies them. Every result table, report, schedule, the colouring's legend and the guide page carry the notice: "Experimental. Indicative values and public methods; not a substitute for a design by a qualified engineer; Ciuntuc BIM Studio accepts no responsibility for the results." (in every language of the interface).
- **No copyright-protected material** is taken or specified: no norm text, no tables, no clause numbers, no protected values. Check names and notes cite methods ("no-tension section, Φ = 1 − 2e/t", "Coulomb, τ = c + μσ") and public research, not clauses. Where a method needs a code's constants (the simplified Φs = a − b (hef/t)², a k table), the user enters them.
- **What follows for the open questions:**
  - **Q3 (presets of official legal texts):** answered **no** for now: no code values are shipped, E.080 and 14.7.4 NMAC included, unless the user later decides otherwise. S2's profiles ship the generic indicative profile and empty templates only.
  - **Q10 (EN 1997 partial factors):** user-entered only, no shipped values (as recommended).
  - **Q7 (flexural tension):** no by default; the project may let a tested ft count (`useFt`).
  - **Q6 (behaviour factor q):** no default, as recommended (S3).

## 1. The landscape per code

Researched 06.12.2026 with web searches. The marks mean:

- "verified" means the fact was read in the cited public text;
- "unverified" means it comes from a search summary, memory or a secondary source.

**A rule for the whole plan:** this document is in a public repository, so it repeats no table of a copyrighted code. The few numbers quoted come only from:

- public research;
- official legal texts (E.080, NMAC).

They are quoted only to plan tests.

| Code | Edition | Availability | What it checks | Licence consequence |
|---|---|---|---|---|
| **Lehmbau Regeln** (Dachverband Lehm) | 3rd ed. 2009, Vieweg+Teubner | Paid book. On the DIBt list since 1998 (verified from the TU Wien dissertation, Rischanek 2023, repositum.tuwien.at) | Global safety concept σ ≤ σ_zul = σ_k/γ. Storeys, storey height and minimum thicknesses by technique (rammed earth, blocks). Slenderness of non-load-bearing walls. Plinth and details (dissertation, verified as topics; values not copied) | User-entered values only. Lapin ships the allowable-stress format and an empty template. |
| **DIN 18940** (load-bearing earth-block masonry) | 2023-06, +A1 | Paywalled (DIN Media) | Load-bearing earth-block masonry up to building class 4, outside flood areas. Design after the **simplified method of ordinary masonry** (EN 1996-3 style) with partial safety factors. Thick-bed mortar, filled head joints, first course hydraulically bound (verified from baunetzwissen.de) | Partial-factor format and the EN 1996-3-type Φs formula (general engineering, Lapin's own code). γM, strengths and limits are entered by the user. |
| **DIN 18945 / 18946 / 18947 / 18948** (earth blocks, masonry mortar, plaster mortar, earth boards) | 18945:2024-03 (+A1:2026-06); others unverified | Paywalled | Product standards: strength classes and application classes AK Ia/Ib/II/III by exposure (verified as names); test methods | Lapin stores the class *name* the user types (`StrengthClass`, `ApplicationClass`). No class limits are shipped. |
| **EN 1996-1-1 / EN 1996-3** | 2005 + national annexes | Paywalled national publications | Masonry: Φ by slenderness and eccentricity, shear fvk0 + μσ, flexure, simplified rules. Earth is not in scope | Already implemented as equations in `MasonryDesign` (Annex G Φm), applied to earth **by analogy**, stated in every note. A public example of EN 1996-3 applied to earth blocks is in the TU Wien dissertation (γM 2.10, verified; see §2.1 tests) |
| **EN 1998-1** (seismic) | 2004 | Paywalled | Behaviour factor and rules for unreinforced masonry. Earth is not in scope | The existing `analysis` S3 response spectrum is reused. q for earth is the user's own value (no default, Q6). |
| **EN 1997-1** (geotechnical) | 2004 (2nd generation coming) | Paywalled | Design approaches DA1/DA2/DA3, partial factors on actions, materials and resistances | The partial factors are entered as project data. Bearing and sliding formulas are classic soil mechanics (Terzaghi, Meyerhof, Brinch Hansen), written in Lapin's own code. |
| **NZS 4297 / 4298 / 4299** | **2024** (2020 superseded); 1998 editions on CodeHub | **Free to read** (MBIE-sponsored, from Standards NZ). Still copyrighted, so free access is not a right to redistribute (verified from standards.govt.nz news, Jan 2025). The public consultation draft DZ 4297 (April 2024) was read | 4297 (engineering design) has:<br>- capacity reduction factors φ per action (compression, flexure, shear, connections);<br>- design strengths for standard and special grade (from tests);<br>- compression with a slenderness/eccentricity factor k from a table taken from AS 3700;<br>- shear as cohesion plus friction (zero friction at damp-proof courses);<br>- maximum slenderness by seismic hazard factor Z;<br>- serviceability minimum thickness ratios.<br><br>4298 covers materials, tests and workmanship: compression and flexural acceptance, erosion (spray and drip tests), drop test. 4299 covers non-specific (prescriptive) design. 2024 added structural light adobe and cob, and moved unreinforced earth to an appendix (all verified as topics from the draft) | Capacity-reduction format. The k(Sr, e/t) table is **user-entered data** (the table is AS 3700's and NZS's, not ours). As a built-in alternative, Lapin computes Φ by its own EN 1996-type formula, stated as "not NZS". |
| **HB 195** (Australian Earth Building Handbook) | 2002, Standards Australia (Walker) | Paywalled (about AUD 149 at Intertek; cheaper from EBAA; marked "pending revision") | A guidance handbook, AS 3700-style capacity design with φ (unverified: content not read) | User-entered, capacity-reduction format |
| **CSIRO Bulletin 5** (Earth-wall construction) | 4th ed. 1987 | Out of print. No free copy found. Dropped from the BCA in 2008 as obsolete (verified from sa.gov.au) | Construction practice, the spray test and wall rules (unverified) | Cited for history only. The spray-test *procedure* lives on in NZS 4298 |
| **ASTM E2392/E2392M** | -24 | Paywalled (US$72, verified from store.astm.org) | A design **guide** (not a code) for adobe, rammed earth, cob and cast earth, with structural, durability and sustainability aspects | User-entered values. Lapin ships no preset |
| **14.7.4 NMAC** (New Mexico Earthen Building Materials Code) | 2021, amended 14.07.2023 | **Free**: official state register (srca.nm.gov; amendment PDF read) | Adobe and rammed earth:<br>- unit compression and modulus of rupture acceptance;<br>- stabilised-adobe water-absorption test;<br>- maximum storeys;<br>- maximum unsupported wall height by thickness and S_DS (a table);<br>- lateral support spacing;<br>- minimum thickness per storey;<br>- foundation and stem wall;<br>- **bond beams** on all bearing walls;<br>- lintels;<br>- rammed-earth thickness, piers and the stabilised first lift (verified) | A state regulation (government edict). Shipping its values as an indicative preset with citation is likely lawful, but this is the user's decision (Q3). US units (psi, inches) |
| **IRC Appendix AU (cob)** | 2021 IRC (2024 edition carries it) | Free to *read* on codes.iccsafe.org. ICC copyright | Cob:<br>- one storey;<br>- seismic design categories A–C without engineering;<br>- thickness range;<br>- compression and MOR acceptance on cubes;<br>- a bearing-capacity expression;<br>- unrestrained height by thickness;<br>- openings;<br>- bond beams;<br>- braced wall panel types (verified from the public RB299-19 proposal, not the adopted text) | User-entered values. The bearing expression's *form* (capacity from strength × thickness minus self-weight) is general |
| **E.080 Peru** ("Diseño y construcción con tierra reforzada") | RM 121-2017-VIVIENDA, El Peruano, 7 April 2017 | **Free** in the official gazette (a full copy of the separata was read; the ministry's own link was not found) | Reinforced earth (adobe, rammed earth), the unreinforced forbidden:<br>- storeys by seismic zone;<br>- minimum thickness;<br>- vertical and horizontal slenderness with an interaction;<br>- spacing of cross walls and buttresses;<br>- minimum wall density by use;<br>- seismic force as a product of coefficients times weight (H = S·U·C·P);<br>- minimum tested strengths (cubes, wallettes, diagonal compression, flexure);<br>- allowable stresses as fractions of tested values with a safety factor;<br>- reinforcement (ropes, cane, geomesh) spacing;<br>- field tests (all verified) | An official legal text. The Peruvian copyright law is believed to exclude legal and regulatory texts (unverified). The indicative preset is likely lawful, to be confirmed by the user (Q3). |
| Others | IS 1725:2023 (India, CSEB; 1982 edition free on law.resource.org), IS 13827:1993 (earthen buildings, seismic), ARS 670–683 (African CEB standards; Rwanda's DRS 513/514 drafts free), UNE 41410:2008/2023 (Spain, CEB), NBR 16814:2020 (adobe), NBR 17014:2022 (taipa), SAZS 724 (Zimbabwe), KS 02-1070 (Kenya), NBC 204 (Nepal), NEC-SE-VIVIENDA (Ecuador) | Mostly paywalled. Titles are verified from the publishers' pages; content is unverified | Mainly product and test standards (CSEB) and prescriptive rules | Templates only, on request (S7) |

**What the codes check, together.** These are the checks the module needs. Each is a general engineering formula or a geometric measure, so it can be written in Lapin's own code:

1. **Compression with slenderness and eccentricity.** N_Rd = Φ(λ, e/t) · f_d · A, with f_d from the profile's safety format.
2. **In-plane shear** (Coulomb, sliding on a bed or a lift): V_Rd = (c_d + μ_d σ_d) · t · l_c, with a cap. Some codes take μ = 0 at a damp-proof course.
3. **In-plane bending with axial force** (no-tension block): M_Rd = N (l − x)/2, x = N/(α f_d t).
4. **Out-of-plane bending:**
   - no tension: the eccentricity is limited, Φ carries it;
   - with a flexural tensile strength f_t entered: m_Rd = f_t,d t²/6 + N t/6 per metre (Q7);
   - with slenderness limits.
5. **Bearing** under beams, lintels and bond beams.
6. **Prescriptive geometry:**
   - minimum thickness;
   - h/t and L/t (and an interaction);
   - storeys;
   - storey and gable height;
   - unsupported length between cross walls or buttresses;
   - openings: width, sum per wall, distance to corners, pier width;
   - wall density per direction;
   - bond beam present and of a minimum size;
   - plinth or stem wall height above grade;
   - stabilised first course or lift.
7. **Seismic:** an equivalent lateral force (a coefficient formula × W), distribution to walls, pier rocking, sliding and toe crushing, out-of-plane mechanisms.
8. **Moisture and durability:**
   - strength as a function of moisture or RH;
   - erosion test results (spray or drip) against a user limit;
   - plinth, eaves and splash zone;
   - salts;
   - stabiliser content.
9. **Foundations:** footing bearing, sliding and overturning, with the EN 1997 partial factors or allowable bearing.

**Three safety formats** (the profile chooses one):

- `allowable`: σ ≤ f/FS (Lehmbau Regeln, E.080, NMAC-type);
- `capacityReduction`: S* ≤ φ R (NZS, HB 195, AS 3700-style, ASTM, IRC);
- `partialFactors`: E_d ≤ R_k/γM, with actions factored by the project's combinations (DIN 18940 and EN analogy).

The analysis combinations already exist: CR 0 / EN 1990 / ASCE 7 (decisions 747, 1179). For the `allowable` format, the checks read the **service** combinations, which the analysis already derives.

## 1b. Public research: parameter ranges (for the indicative generic profile and the tests)

Only these values may seed Lapin's "Generic earth (indicative)" profile. Each one is shown as a range in the interface, with its source.

| Quantity | Value | Source |
|---|---|---|
| Unstabilised rammed earth, UCS | 0.9–1.35 MPa (aged and new walls, perpendicular to layers); E 98–263 MPa; ν 0.22 | Bui & Morel 2014, PMC5455227. Verified, lightly (read through a summary) |
| Rammed earth, UCS by compaction and water | 3.8 MPa at ρd 2020 kg/m³ and w 8 %; about 1.4 MPa at ρd 1732 kg/m³ | Gerard et al. 2015, Constr. Build. Mater., orbi.uliege.be. Verified |
| Rammed earth, E in design | 150–500 MPa, strongly scattered; strength and E can differ by about ×4 between the as-built and the dry state | A review quoted in a search summary. Unverified |
| Adobe units, UCS | 0.32–2.46 MPa; tensile strength about 20 % of UCS | Varum et al., ria.ua.pt I_064.pdf. Verified |
| Adobe wallets | compression 0.77–1.57 MPa; shear 0.05–0.19 MPa; G and shear strength about 1/10 of E and fc; in-situ dynamic E 101 and 316 MPa | Varum et al. Verified |
| Pressed adobe | 3–4.5 MPa at 25 % clay; pressed about 50 % stronger than poured; saturation softens | Kouakou & Morel 2009, pure.coventry.ac.uk. Verified |
| Cob | fc about 1.45–1.6 MPa; ρ about 1676 kg/m³ | Plymouth theses. Unverified (search summary) |
| CSEB | dry 3–7 MPa and wet (24 h immersion) 1.5–4 MPa, by class | Auroville Earth Institute. Unverified (search summary) |
| Saturated intrinsic strength of a rammed-earth soil | φ' = 36.5°, c' = 6.2 kPa (M = 1.483, k = 12.365 kPa); Bishop χ = Sr^2.08 | Gerard et al. 2015. Verified |
| Suction from RH (Kelvin, 20 °C) | RH 97 % → 4.17 MPa; 92 % → 11.43; 85 % → 22.29; 75 % → 39.46; 40 % → 125 MPa; 1 % RH error near saturation ≈ 1.4 MPa | Gerard et al. 2015. Verified. The formula is s = −(ρw R T/Mw) ln RH |
| Field erosion, cement-stabilised rammed earth (7.5 % cement), 32 years | 7.5–9.4 mm, i.e. 0.15–0.19 mm/yr at about 350 mm/yr rain | Beckett & Ciancio 2015, pure.ed.ac.uk. Verified |
| Lime-stabilised vs unstabilised, 20 years | about 2.0 mm vs 6.4 mm average erosion | Bui et al. 2009, quoted by Beckett & Ciancio. Unverified |
| Direct-shear scale effect | lab direct-shear values divided by ≥ 3.4 for full-scale walls | MDPI Buildings 15(5):689, abstract. Unverified |

These are not code values. None comes from a paywalled table.

## 2. Stages, easiest first

Every stage follows these rules:

- Tests are written first, from public worked examples or hand calculations with the same numbers, put in the test's comment (as in plan-fem §12.8).
- Each command is one undo step and is listed in `EngineDispatcher.AllowedRemote` where a guest may run it.
- New commands go into the catalogue (`node scripts/command-catalogue.mjs`).
- Results are derived on every ask, never stored.
- Every interface string goes in all the languages of `ui/src/i18n`.
- The user guide pages are `docs/user/earth.md` and `docs/user/ro/earth.md`, with scenes in `scripts/user-docs/scenes.mjs`.
- A project without earth opens and computes exactly as before: extend, never break.

### S1: earth as a material, and the wall checks over the existing analysis (effort: medium)

**Engine (C#).**

- **The material family.** `StructuralMaterials` learns `earth` as a kind, beside `masonry`, `concrete`, `steel` and `timber`. Two things make a material earth:
  - its name or category: rammed earth, pisé, Stampflehm, adobe, mud brick, Lehmstein, cob, bauge, CSEB, CEB, BTC, tapial, taipa, chirpici, pământ bătut, light earth / Leichtlehm (non-structural);
  - its `Lapin_Earth` property set.
- **The `Lapin_Earth` property set** is Lapin's own, so it carries no `Pset_` prefix. All strengths are in MPa. Its fields:
  - `Technique`: `rammedEarth`, `adobe`, `cob`, `cseb`, `lightEarth`, `wattleDaub`, `earthPlaster`;
  - `fc`: characteristic or tested compressive strength;
  - `ft`: flexural tensile strength; 0 or empty means no tension;
  - `c` and `mu`: bed or lift cohesion and friction coefficient;
  - `E`;
  - `Density`;
  - `Stabiliser` (`none`, `cement`, `lime`, `other`) and `StabiliserPercent`;
  - `StrengthClass` and `ApplicationClass`: free text, e.g. the user's DIN class name;
  - `Tested`: whether the values come from tests (special grade) or are untested (standard grade);
  - `MoistureState`: `dry`, `ambient`, `wet`, or an RH.
- **Standard IFC sets** take what they can hold: `Pset_MaterialCommon.MassDensity`, `Pset_MaterialMechanical.YoungModulus` and `PoissonRatio`, `Pset_MaterialHygroscopic` (S4). As in §11.1 of plan-fem, the material's own values come before the indicative defaults.
- **The analysis model.** Earth walls become shells, as masonry walls do (S3-0). Their material is linear and elastic with no tension, which is said in the notes, and E is taken from the material. With no E given, E = K_E · fc, where K_E is a user value. The indicative default is chosen from the research ratios (E/fc about 100–300 for rammed earth from Bui & Morel's numbers, verified lightly) and marked as such. `WallForces` gives N, V, M and m per wall and storey, unchanged.
- **The checker.** `EarthDesign` (in the module `earth`, registered through a hook: see "Hooks" below) takes the `WallForces` sets and the project's earth profile. It returns `Check`s with key, name, utilisation, values and note:
  - **compression**: N_Rd = Φ f_d A. Φ comes from one of three methods, chosen by the profile:
    - (a) `masonryAnnexG`, the existing `MasonryDesign` Φm and Φi;
    - (b) `simplified`, the EN 1996-3-type Φs as a function of hef/tef;
    - (c) `table`, a user-entered k table on (slenderness, e/t), interpolated bilinearly.
  - **sliding shear**: V_Rd = (c + μ σ_d) t l_c / factor, with a user cap and μ = 0 at a course marked as a damp-proof course.
  - **in-plane bending with N**: the no-tension rectangular block.
  - **out-of-plane**: the eccentricity m/N within Φ, plus m_Rd with f_t when the profile allows it.
  - **bearing** under bars resting on the wall (from the analysis bar ends).
- **The safety formats** of §1: `allowable` reads the service combinations, and the other two read the ultimate ones.
- **Prescriptive rules** (`EarthRules`, derived from geometry, analysis not needed). Each rule is measured on the model's walls, openings, storeys and zones:
  - thickness;
  - h/t, with h the clear storey height between the slab or bond beam and the floor;
  - L/t between cross walls or buttresses; cross walls are found from the wall joins: a wall joined at an angle ≥ 60° of at least a profile length;
  - storeys;
  - height;
  - openings: width, the sum of widths over wall length, distance to a corner, pier width between openings;
  - wall density per direction: the area of walls in X and Y over the floor area, ±30° as in `analysis.walls`;
  - bond beam: a ring beam piece on the wall's top zone, or a beam bearing on it;
  - plinth: the wall's bottom zone of a non-earth material reaches a height ≥ the profile's value above the terrain or the floor.

  Zoned walls and ring beams already exist (`zone:*`, `downstand:*`; the ring beam is an `IfcBeam` USERDEFINED "Ring beam", docs/spec-ifc.md), so an earth wall on a concrete plinth with a timber or concrete bond beam is an ordinary zoned wall type.
- **Queries:**
  - `earth.checks {storeyId?}` gives the walls table: each wall with its prescriptive rules and design checks, each check with utilisation, governing combination, profile, source text and `indicative: true`;
  - `earth.check {id}` gives one wall in detail.

  `analysis.checks` lists earth walls in its walls table, through the hook.
- **Commands:**
  - `earth.setProject {profile, …}`: the project's earth profile and its options, one undo step, allowed remote;
  - materials are set by the existing material commands.

**Hooks (what changes outside the module).**

- `DesignRun` gets a registry of material checkers: `IDesignCheckerProvider`, keyed by material kind. Today's dispatch picks `SteelDesign`/`AiscDesign`, `ConcreteMembers`/`AciDesign`, `TimberDesign` and `MasonryDesign` by kind. With the registry, a loaded module adds a kind. An absent module costs nothing: an earth wall is then checked as unclassified masonry, with a note (docs/overrides.md "Content of an absent module").
- `StructuralMaterials` gets a kind registry for names and property sets in the same way.

**UI.**

- Materials dialog: an **Earth** section shown when the kind is earth, with technique presets that fill indicative ranges (the user's numbers always win).
- The wall-type library gets indicative types:
  - "Rammed earth 450 on concrete plinth";
  - "Adobe 400 + earth plaster 2 × 20";
  - "Cob 500";
  - "CSEB 300 + lime plaster".
- The analysis results' **Checks** section gets an **Earth walls** table: prescriptive rules, then design checks, with Pass/Fail and utilisation. Earth walls are coloured by utilisation in plan and 3D, as the existing checks are. Properties gets "Earth checks" for the selected wall.
- A printable report (the drawing engine's schedule on a sheet, like other schedules), so it lands on sheets and in the PDF. Every table carries "indicative".

**BIM data.**

- Walls stay `IfcWall` (SOLIDWALL). The earth layer is an `IfcMaterialLayer` with the earth `IfcMaterial`; plasters are layers of their own (Category "Plaster"). Plinths and bond beams use the existing zones and ring beams.
- Export writes `Lapin_Earth` on the material, as Lapin's other material sets are written.
- Import: an IFC material whose name matches is recognised as earth for the checks only. Nothing is added to the imported elements (the IFC fidelity principle).

**Tests first.**

1. **Hand calculation, compression:** a 0.45 m rammed-earth wall, 3.0 m storey, fc = 1.3 MPa, with a user factor set. Check Φ, f_d and N_Rd for each Φ method, with numbers in the comment.
2. **A public worked example:** the TU Wien dissertation's EN 1996-3 example applied to earth blocks (fk = 1.44 N/mm², γM = 2.10, t = 0.37 m, h = 2.75 m, hef = 0.75 h, φs = 0.82; N_Ed 90.4 kN/m ≤ N_Rd 101.5 kN/m; verified from repositum.tuwien.at).

   **Caution:** a quick recomputation, φs · fk/γM · t = 0.82 · 0.686 · 370, gives about 208 kN/m, not 101.5. The thesis applies a further factor or a different area that this research did not read. The test is written after reading its derivation. Until then it is marked "pending".
3. **Coulomb sliding:** c = 0.05 MPa, μ = 0.5, σ_d known, l_c from e. Closed form.
4. **No-tension block:** the existing masonry cantilever test (N = ρ g t L H, V = P, M = P H) re-run with earth E, then M_Rd = N(l − x)/2 by hand.
5. **Prescriptive rules on a small house:** each rule's measure by hand: h/t, L/t between two cross walls, opening sum, wall density in X and Y, plinth height, bond beam found or not.
6. **Extend, never break:** the existing golden tests of the analysis pass unchanged with the module loaded and unloaded.

**Guide.** "Earth walls: material, checks and rules". Scene `earth`: a one-storey rammed-earth house, the Earth material section, the walls table and the colours.

**Risks.**

- Earth's very low E makes the shell model soft. Concrete slabs on earth walls then attract more of the load, which is correct but surprising, so it is said in the notes.
- Some codes define slenderness on the clear height, others on an effective height; the profile names which.
- Cross-wall detection from joins can miss buttresses modelled as columns or as walls not joined. The rule lists what it took.

#### S1 as built (06.12.2026, decision 1225)

- Engine module `engine/src/Modules/Structure/Lapin.Earth` (`earth`, requires `core` and `analysis`): `EarthMaterial` (recognition by name or the `Lapin_Earth` set, the techniques' indicative values from §1b with their sources, `earth.setMaterial`), `EarthSettings` (the project's `earthDesign`: format, factors, Φ method, K_E, α, shear cap, damp-proof course, `useFt`, ρ, ea, bearing length, bracing length, the rules' limits; `earth.setProject`), `EarthDesign` (the checks), `EarthRules` (the prescriptive rules, from the modules' analytical walls), `EarthModule` (queries `earth.checks`, `earth.check`, `earth.settings`, `earth.materials`; the schedule `earthWalls`).
- Hooks: `StructuralMaterials.RegisterKind(IMaterialKind)` (a kind registry, asked before Lapin's own kinds; `MasonryLike`/`BearsWalls` used by the shells, the unsaid walls and the seismic cracked stiffness) and `IWallChecker` (a service per kind in `DesignRun`: the forces at foot, middle and head in the ultimate and, on demand, the characteristic combinations, and the bars bearing on the wall; its checks' keys name the walls' table's resistances; its `Notice` goes into `analysis.checks.notices`, shown under the checks and the colouring's legend).
- Deviations from the plan above: no code constants anywhere (the position above), so the defaults are Lapin's own round values (γM 2.0, K_E 150 from Bui & Morel's E/fc, α 0.85, ea = t/30, ρ = 1, the clear height) and the simplified method's a and b are the user's; `earth.setMaterial` was added (a merge of the `Lapin_Earth` values, checked, one undo step) beside `material.setData`; cross walls are found geometrically (a wall whose end meets the axis, or whose axis the end meets, at 60° or more), not from the join relations; the plinth is the type's bottom zones of another material (a plinth modelled as a wall of its own is not read); an absent module leaves the earth walls unchecked with a note rather than checking them as masonry (a product without the module never registers the kind, so its materials read as before); `lapin-architecture-structure` does not get `earth` yet, since it has no `analysis` and adding `earth` would bring the whole analysis module into that edition (Q1 left to the user for that edition); the TU Wien NRd (101.5 kN/m) stays pending, its Φs = 0.82 is tested.

### S2: code profiles as user-editable data (effort: small–medium)

**Engine.** `EarthRuleSection : IRuleSection`, key `earthCodes`, like `NdpRuleSection`.

- The section holds `{profiles: [{name, label, source, format, phiMethod, values: {…}, rules: [{key, limit, label?}], kTable?}]}`, at most 20 profiles.
- `values` covers:
  - φ per action, or γM per action, or FS;
  - the strength fractions (allowable = fraction × tested);
  - the cap on shear;
  - μ at a damp-proof course;
  - the slenderness definition (`clear` or `effective` with ρ);
  - the eccentricity limit.
- `rules` covers the prescriptive measures of S1, each with its limit. A rule may hold a formula (§4): for example a height limit that depends on thickness and a seismic parameter, written as an expression over `{t}` and `{SDS}`, instead of a table.
- `source` is the user's free text: which code and edition. Lapin never fills it for a paywalled code.
- Lapin ships:
  - **"Generic earth (indicative)"**, built from §1b only;
  - **empty templates** that name the format and the parameters each code needs, without values: "DIN 18940 (enter your values)", "Lehmbau Regeln", "NZS 4297", "HB 195", "ASTM E2392", "IRC AU (cob)";
  - for **E.080** and **14.7.4 NMAC**, filled indicative presets *if* the user agrees (Q3). Each value then carries its article reference, and the profile says "official text, verify against the current publication".
- Validation refuses an unknown key, a value out of bounds, a duplicate name, or a template's name redefined. As with `recommended` in `concreteNdps`, the generic profile cannot be redefined, only duplicated.
- Units: stored in SI. The NMAC/IRC preset is entered and shown in psi and inches when the project's units say so (Q5).

**UI.** Manage → Rules… → **Earth codes**: a table per profile (duplicate, edit, import or export as `.lapinrules`), and the project's choice in the analysis options.

**Tests first.**

- A profile round-trip (section, edited pack, imported file).
- The generic profile cannot be redefined.
- The same wall checked under the three formats gives the hand values.
- The E.080 seismic-force structure (§S3) and its slenderness interaction rule (λv, λh), with numbers from the gazette text if Q3 is yes; otherwise with made-up user values.

**Guide.** "Earth codes: entering your code's values". The text says plainly that Lapin does not ship the codes.

**Risks.**

- Users may expect presets for the paywalled codes. The answer is the licence, and the template plus a pack the user's office shares (`.lapinrules`) is the way around it.
- Formulas in rules need the expression engine's list functions for some rules (S2 can start without them).

### S3: seismic (effort: large)

**Engine.**

- **Equivalent lateral force.** The profile holds the base-shear expression as a formula over named coefficients that the user enters:
  - E.080 form: `{S}*{U}*{C}*{P}`;
  - other forms: `{Sa}/{q}*{W}`, or NZ-style with Z and a structural performance factor, as the user writes it.

  P/W is the seismic weight from the analysis's mass, the same as the S3 modal analysis takes. The force is distributed to the walls of each direction:
  - by their in-plane stiffness from the shell model, using the existing static seismic case;
  - or, in the code-prescriptive way, by plan area (wall density), chosen in the profile.

  Alternatively the existing **response spectrum** of `analysis` S3 is used, with the profile's q (no default, Q6).
- **Piers and spandrels.** Walls with openings are cut into piers (the parts between openings over the opening height) and spandrels. Per pier:
  - rocking: V_r ≈ N · l/(2 h0) · (1 − N/(α f l t));
  - sliding (Coulomb, S1);
  - diagonal cracking: a Turnšek–Čačovič-type expression with the user's f_t;
  - toe crushing.

  These are the standard unreinforced-masonry pier formulas. Their public source is FEMA 356 (2000, a US government document, free; to be re-read before coding, unverified here) and the research literature. The governing mode is reported.
- **Out-of-plane mechanisms by limit analysis.** Rigid blocks, a no-tension material, an optional finite compressive strength (a hinge shifted inward by the crushed zone), and friction on the side cracks. The kinematic theorem gives the load multiplier α0 = Σ(stabilising work) / Σ(overturning work) for the mechanisms:
  - simple overturning about the base or a storey;
  - vertical flexure (three hinges);
  - horizontal flexure between cross walls;
  - corner and gable overturning.

  The restraints come from the model: a bond beam or a slab at the top, cross walls, ties.

  The method is the one in the Italian practice for masonry (as published in the research literature: Misseri, Palazzi & Rovero 2020 for earth with timber; the Getty GSAP and Tolles et al. reports for adobe, free from getty.edu; unverified content). The demand comes from the profile, as a spectral acceleration at the wall's height. The result is an α0 / demand ratio per wall and mechanism.
- **User-drawn mechanisms (§4):** the user draws crack lines on a wall's elevation, Lapin forms the blocks and computes α0 for that mechanism.
- **Rocking of slender walls:** a displacement-based check is a later step (NZ "Seismic assessment of existing buildings" C8 method, free from MBIE, not read in this research).

**BIM data.** Nothing new is stored. The restraints come from existing elements (ring beams, slabs, wall joins, ties as `IfcMember` or rebar).

**Tests first.**

- α0 for simple overturning of a free-standing wall: b/h for a block on its edge, with a top load at eccentricity. Closed form.
- Vertical flexure of a wall with its top restrained: a classic hand result.
- Pier rocking, sliding and diagonal formulas on one pier with hand numbers.
- E.080-style base shear on a 6 × 4 m house with user coefficients, distribution by area against the stiffness distribution.
- Validation against a published shaking-table or cyclic test (Tarque et al. 2014, PUCP; Bossio, Blondet & Rihal 2013) only where its numbers are public (Getty GSAP reports).

**UI.**

- A seismic section in the Earth walls table: piers with the governing mode, and mechanisms per wall with α0 and the ratio.
- A mechanism view on the wall's elevation: blocks and hinges drawn by the drawing engine.

**Guide.** "Earth walls in earthquakes" (EN and RO), scene `earth-seismic`.

**Risks.**

- Large effort, and the methods are less standard than the static checks. Every result says which method and which assumptions it used.
- Out-of-plane demand at height needs floor accelerations. The first version takes the profile's value; later it comes from the modal analysis.
- Unreinforced earth is forbidden in high-hazard zones by some codes (E.080; NZ moved it to an appendix). The check says so, but Lapin does not forbid.

### S4: moisture, suction-dependent strength, erosion and durability, plasters (effort: medium)

**Engine.**

- **Strength as a function of moisture.** Per material, either:
  - (a) a user table fc(RH) or fc(w), interpolated; or
  - (b) the unsaturated-soil model: Kelvin's law s(RH, T), a retention curve Sr(s) (van Genuchten parameters, user), Bishop's χ = Sr^a, and the intrinsic c' and φ'. It gives fc from the Mohr–Coulomb circle at σ3 = 0 with σ' = σ + χ s (Gerard et al. 2015; Jaquin et al. 2009 for the principle; Fredlund's φb form as an alternative).

  The design state per wall is the **exposure zone** (interior, exterior protected, exterior exposed, splash zone up to the plinth height). Each zone takes the profile's design RH or w. Checks are run in the zone's state: the base of a wall in the splash zone gets the wet strength.
- **Erosion and durability.**
  - The material records test results: spray erosion depth rate, drip pit depth, test method, stabiliser. The profile's limit per exposure decides pass or fail. Lapin ships **no test limit** (they are NZS 4298's and Bulletin 5's).
  - Prescriptive durability rules (in the S2 rules): plinth height above grade, eaves overhang over wall height (from the roof's overhang, measured), stabilised first lift, soluble salts (entered).
  - An **erosion allowance** estimate: an indicative mm/yr from §1b times the design life, shown beside the thickness. Optionally, the reduced thickness is used in the checks (Q8).
- **Plasters.** Plaster layers on earth walls are checked for:
  - compatibility: a warning when a cement plaster lies on an unstabilised earth layer (stiffer and less vapour-open than the substrate; general building practice, not a code value);
  - thickness and coats against the user's rules;
  - the application class the user enters (DIN 18947's, by name only).

  The plaster's hygric data go into `Pset_MaterialHygroscopic` for later hygrothermal work (S7).

**Tests first.**

- Kelvin's suctions at 20 °C: RH 97 %, 92 %, 85 %, 75 % and 40 % give 4.17, 11.43, 22.29, 39.46 and 125 MPa (Gerard et al. 2015, verified).
- Gerard's criterion: φ' 36.5°, c' 6.2 kPa, χ = Sr^2.08. With a retention point from the paper, it reproduces the paper's UCS at that state (the numbers are taken from the paper when the test is written).
- fc(RH) table interpolation.
- The splash zone takes the wet strength.
- Erosion allowance: 0.17 mm/yr × 50 years = 8.5 mm, with hand numbers.

**Guide.** "Moisture and durability of earth walls", scene `earth-durability`.

**Risks.**

- Suction-based strength is research, not a code method. It is labelled "research method" and is never the default.
- Retention curves need lab data that users rarely have, so option (a), the table, is the practical default.

### S5: nonlinear FE for earth walls with openings (effort: large, the largest)

**Engine** (in the in-house solver, `Lapin.Analysis/Solver`, MIT, no new dependency).

- **A plane-stress continuum element** for in-plane walls: a 4-node quad with full or selective integration, then 8-node, on the existing mesher, which already meshes walls around openings for shells.
- **Material models**, each with its return mapping and consistent tangent:
  - Drucker–Prager with a tension cut-off, matched to Mohr–Coulomb (c, φ, ψ);
  - Mohr–Coulomb (multi-surface);
  - an isotropic scalar damage model in tension and compression with regularisation by fracture energy over the element size (crack band), as the simplest concrete-damaged-plasticity-like model.
- **The solution:**
  - load control, then displacement control and an arc-length method for softening;
  - a pushover of a wall or a storey under gravity plus a lateral load pattern;
  - the result is a capacity curve, the crack and damage map, and the peak and ultimate.
- **Calibration library:** published test campaigns entered as data with their sources:
  - geometry, loads, material values and the measured capacity curve's key points;
  - the user can add their own lab tests;
  - candidates: Tarque et al. 2014 (adobe wall, PUCP), Miccoli, Drougkas & Müller 2016 (rammed earth, cyclic shear-compression), Oliveira et al. 2022, Bui et al. (compression), Illampas et al.;
  - only values readable in open copies are entered. Several are paywalled, so the user may enter them from their copies (Q9).

**Tests first** (closed forms before any calibration):

- return mapping on known stress paths: uniaxial compression reaches fc, uniaxial tension reaches ft, pure shear reaches the Drucker–Prager or Mohr–Coulomb surface;
- a patch test;
- a homogeneous panel in compression reaches the analytical peak;
- a cantilever pier's pushover peak lies between the S3 rocking and sliding closed forms within a tolerance;
- energy dissipation is mesh-objective (two meshes, same dissipated energy within a few per cent);
- then a published benchmark within a stated band.

Goldens use `GoldenFile.Check`, never exact doubles.

**UI.** "Nonlinear wall analysis" on a selected wall or storey: the capacity curve, a damage map on the elevation, the load step slider, Stop. Off by default.

**Guide.** "Nonlinear analysis of earth walls", scene `earth-nonlinear`.

**Risks.**

- Large effort: softening convergence, mesh dependence and run time. The solver's parallelism and factor reuse help (decisions 760, 774, 779).
- Calibration claims must be humble: results are labelled "research method, calibrated against <test>".
- Out-of-plane nonlinear analysis (shells with plasticity) is not in S5.

### S6: foundations, plinths, retaining and earth-reinforced walls (effort: medium–large)

**Engine.**

- **Strip footings under earth walls** (the existing footings and the walls' bottom zone):
  - bearing capacity by the general formula (Terzaghi / Meyerhof / Brinch Hansen factors; classic soil mechanics, own code);
  - sliding and overturning;
  - the design approach's partial factors (DA1-C1/C2, DA2, DA3) as **project data entered by the user** (EN 1997-1's values are paywalled; Q10);
  - an alternative allowable bearing pressure for the allowable-stress profiles;
  - the plinth or stem wall checked as concrete or masonry by the existing checkers.
- **Retaining walls** (`Lapin.Civil/RetainingWalls`, exported as `IfcWall` RETAININGWALL) with an earth material (rammed-earth or earthbag gravity walls):
  - active and passive pressure by Rankine or Coulomb;
  - overturning, sliding, bearing, and internal compression and sliding at lifts.
- **Reinforced-soil walls** (geogrid or geotextile layers):
  - internal stability: rupture and pull-out per layer;
  - external stability.

  FHWA-NHI-10-024 (MSE walls) is a US government document, free; to be read before coding, unverified here. The reinforcement layers are modelled as `IfcReinforcingMesh` or, in IFC4X3, the soil as `IfcReinforcedSoil`; the export choice is to be checked against the schema when coding (unverified).

**Tests first.**

- A bearing-capacity hand example: strip footing, c'–φ' soil, the factors' closed forms.
- A Rankine gravity wall: overturning and sliding by hand.
- An MSE layer's pull-out and rupture with hand numbers.

**Guide.** "Foundations and retaining walls for earth buildings", scene `earth-foundations`.

**Risks.**

- It overlaps with a future general geotechnical module. The formulas should live where both can use them: `Lapin.Analysis` or `Lapin.Civil`, not in `earth`.

### S7: more codes and research methods (ongoing; each item small–medium)

- Templates for IS 1725 and IS 13827, ARS 670–683, UNE 41410, NBR 16814/17014, SAZS 724, NBC 204, and NEC-SE-VIVIENDA's base shear form, on request.
- E.080's reinforcement details as rules (rope and cane spacing, geomesh), measured on the reinforcement modelled with `rebar`.
- **Vaults and domes** (Nubian vaults, adobe domes): a thrust-line / limit analysis of arches and domes on Studio solids (Heyman's approach, public in the research literature).
- **Light earth and timber-frame infill** (wattle and daub, Leichtlehm) with the `wood` module: as infill, not load-bearing.
- **Earthbag / superadobe:** gravity checks as for rammed earth with the bag's friction.
- **Hygrothermal simulation** (moisture transport over time, for S4's design state): a 1D transient model per wall layer, research grade.
- **Embodied carbon** of earth versus fired masonry, with `cost`'s quantities: indicative factors entered by the user.

## 3. How it ships

**Recommendation: one open module `earth` (MIT), in this repository.**

- Engine: `engine/src/Modules/Structure/Lapin.Earth` (`module.json` requires `core` and `analysis`).
- UI: `ui/src/modules/earth`.
- It is added to the `lapin` and `lapin-architecture-structure` products (Q1 on products).

Reasons:

1. **Decision 742:** all of structural analysis, the code checks and the nonlinear analysis are open and free. An earth checker is the same kind of thing as `MasonryDesign` and `TimberDesign`.
2. **Licence:** Lapin ships formulas and research ranges, never code values, so nothing in it needs protecting. The value a premium version could add (code values) is exactly what Lapin may not ship.
3. **The audience:** earth building is strongest where budgets are small (self-builders, NGOs, the global South) and among heritage specialists. A free tool fits Lapin's helpware line.

**Hooks only, in shared code:**

- the material-checker registry in `DesignRun`;
- the kind registry in `StructuralMaterials`.

Both are useful to any later material: glass, bamboo, straw bale.

**If the user wants a premium part (not recommended),** the only natural candidate is a **service**, not code: curated, legally licensed code value packs (a `.lapinrules` per code, licensed from the publisher) or the calibration library with lab data. That would be a store extension (docs/plan-extensions.md, a paid extension of type `rules`) or part of the private platform. The open module never depends on it.

## 4. User extensibility (docs/plan-user-extensibility.md)

- **Code values as data:** `earthCodes` profiles in the rule pack (S2), shared by an office as `.lapinrules`.
- **Rules and limits as formulas:** any limit may be an expression (`Expressions.cs`), evaluated on every ask, over named variables:
  - the wall's `{t}`, `{h}`, `{L}`, `{storeys}`, `{openingsWidth}`;
  - the material's `{fc}`, `{ft}`, `{c}`, `{mu}`, `{rho}`;
  - the project's seismic `{SDS}`, `{Z}`, `{ag}`;
  - the profile's own values.

  Example: a height limit depending on thickness and hazard, written by the user instead of a table.
- **User-written checks:** a check is a name, a demand expression, a capacity expression, a filter (technique, storey, exterior or interior) and the user's source text. It is reported in the same table as Lapin's own checks (marked "user check"), like the best practices of plan-fem §12.12.
- **Characteristic values from test results:** the user's lab results per material as a list (pasted or imported CSV), and the characteristic value as the profile's formula over the list:
  - a fractile: mean − k·s;
  - "the mean of the best n of m";
  - "the lowest of 5".

  This needs list functions (`mean`, `stdev`, `sort`, `take`) in the expression language: a small, general addition.
- **User-drawn mechanisms (S3):** crack lines drawn on a wall elevation define the blocks of an out-of-plane mechanism.
- **User-drawn sections and profiles:** buttresses, piers and bond beams drawn as shapes in the parts editor become the restraints the rules find.
- **Extend, never break:** the coded generic profile stays the default, with the same output.

## 5. Open questions for the user (each with a recommendation)

1. **Products.** Should `earth` be added to the `lapin` edition (all modules) and `lapin-architecture-structure`, or stay off until asked?
   **Recommendation:** add it to both. It costs nothing when no earth material is used.
   **S1:** added to `lapin`. `lapin-architecture-structure` has no `analysis`; adding `earth` would bring the analysis module in with it, so that edition waits for the user.
2. **The first code.** Which code goes first after the generic profile?
   **Recommendation:** **E.080** if Q3 allows (free, complete, with seismic), then **DIN 18940** as an empty template for the German market, then **NZS 4297** (free to read, so users have the values).
3. **Shipping the values of official legal texts** (E.080, 14.7.4 NMAC) as indicative presets with citations?
   **Recommendation:** yes, after the user's legal check, each value with its article reference and "verify against the current official text". Paywalled codes: templates only, always.
   **Answered 06.12.2026 (§0.1):** no code values are shipped, these included, unless the user decides otherwise later.
4. **Primary market.** Romania and Europe (DIN and EN analogy), Latin America (E.080), or Oceania (NZS)? It decides the guide's examples and the scene's house.
   **Recommendation:** Europe first for the guide (a rammed-earth house on a concrete plinth, DIN-style partial factors), with E.080 as the seismic example.
5. **Units.** NMAC and IRC are in psi and inches.
   **Recommendation:** store SI and show the project's units. US presets are entered in US units by the editor, which converts on save.
6. **The behaviour factor q for unreinforced earth in the response-spectrum path.**
   **Recommendation:** no default. The check refuses to run until the user enters q, with a note that unreinforced earth is usually designed elastic (q close to 1).
7. **Flexural tension.** Should a tensile strength count by default?
   **Recommendation:** no. The default is no tension. The profile may enable f_t, and only for tested material.
8. **Erosion allowance.** Should the reduced thickness after the design life be used in the strength checks?
   **Recommendation:** report it beside the thickness by default. Using it in the checks is a project option, off.
9. **Calibration data from paywalled papers** (S5).
   **Recommendation:** ship only benchmarks whose numbers are in open copies. The user may add others from their copies as project data.
10. **EN 1997 partial factors** (S6).
    **Recommendation:** user-entered per design approach, with no shipped values. The Romanian national annex values are the user's to enter, as with the other national-annex values.
    **Answered 06.12.2026 (§0.1):** as recommended: user-entered, nothing shipped.
11. **Earth plasters and lime or cement stabilisation in scope?**
    **Recommendation:** yes. Stabilisation is a material parameter (S1) that changes the durability rules (S4). Plasters are layers checked for compatibility and recorded for hygrothermal work (S4). Lime plaster on earth is in scope; cement plaster on earth is a warning, not a refusal.
12. **Light earth, wattle and daub, earthbags, vaults** (S7): after S4, or only on users' requests?
    **Recommendation:** on request. Vaults go first among them, because Studio already makes the shapes.
13. **A Romanian name** for the module and the guide ("Construcții din pământ")? And should "chirpici", "pământ bătut" and "vălătuci" be recognised as material names?
    **Recommendation:** yes to all three names.

## 6. Sources (public; as read on 06.12.2026)

- Rischanek, A. O. (2023), *Normierung und Regelwerke in der Lehmbaupraxis*, dissertation, TU Wien (repositum.tuwien.at). Lehmbau Regeln and DIN topics, EN 1996-3 applied to earth blocks with a worked example.
- baunetzwissen.de, "Tragendes Lehmsteinmauerwerk" (the scope of DIN 18940).
- Standards New Zealand, the news release on NZS 4297/4298/4299:2024 (free access, sponsored by MBIE); the public consultation draft DZ 4297 (April 2024). Topics only are used here.
- New Mexico 14.7.4 NMAC, amendment PDF (srca.nm.gov).
- ICC proposal RB299-19, IRC Appendix U Cob construction (cobcode). Topics only.
- E.080 *Diseño y construcción con tierra reforzada*, RM 121-2017-VIVIENDA, El Peruano separata, 7 April 2017.
- Gerard, P. et al. (2015), Constr. Build. Mater. (orbi.uliege.be): Kelvin suction, Bishop χ, the criterion.
- Bui, Q.-B., Morel, J.-C. et al. (2014), the ageing of rammed earth (PMC5455227).
- Varum, H. et al., adobe properties (ria.ua.pt).
- Kouakou, C. H. & Morel, J.-C. (2009), adobe and pressed adobe (Coventry repository).
- Beckett, C. & Ciancio, D. (2015), the durability of cement-stabilised rammed earth (Edinburgh repository).
- Jaquin, P. A. et al. (2009), Géotechnique 59(5):487–490. Abstract only.
- Champiré, F. et al. (2016), Constr. Build. Mater. 110:70. Abstract only.
- Tarque, N. et al. (2014), Earthq. Struct. 6(6):627.
- Miccoli, L., Drougkas, A. & Müller, U. (2016), Eng. Struct.
- Misseri, G., Palazzi, N. & Rovero, L. (2020), Eng. Struct. 215:110663.
- Getty Conservation Institute GSAP reports (free).
- FEMA 356 (2000) and FHWA-NHI-10-024 (US government, free). Named for S3 and S6, not read in this research.
