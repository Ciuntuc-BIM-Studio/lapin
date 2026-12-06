---
title: Earth walls (experimental)
order: 52.5
summary: Experimental. Walls of rammed earth, adobe, cob and compressed earth blocks: their material, their prescriptive rules (thickness, slenderness, openings, wall density, plinth, bond beam) and their checks over the structural analysis, by public methods with your own values.
---

> **Experimental.** Indicative values and public methods; not a substitute for a design by a qualified engineer; Ciuntuc BIM Studio accepts no responsibility for the results.

**Earth walls…** in the **Earth (experimental)** group of the **Structure** tab opens the earth walls of the project: each with its prescriptive rules, measured on the model, and its design checks, worked out over the [structural analysis](analysis.md).

![The Earth walls dialog](shots/earth-walls.webp)

Lapin ships **no code's values** and no text or table of any code. The checks are public engineering methods for unreinforced masonry, applied to earth; every factor and every limit is yours, entered from the code or the guidance you design to. Where Lapin has a default, it is its own round, indicative value and says so.

## The earth material

A material is earth when its name or category says so (rammed earth, pisé, Stampflehm, pământ bătut, tapial, taipa, adobe, mud brick, Lehmstein, chirpici, vălătuci, cob, bauge, CSEB, CEB, BTC, light earth, Leichtlehm, wattle and daub, earth plaster), or when it carries Lapin's own set **Lapin_Earth**. An imported IFC material with such a name is read as earth for the checks only; nothing is added to the imported walls. Until you give an earth material a colour of your own, it is drawn in a warm ochre (#b3875c, a rammed earth wall's colour) with a rough, matt look in 3D and in renders; the colour you set in the material always wins.

The **Materials** tab of the dialog lists the earth materials and their values, each with where it was read:

![An earth material's values](shots/earth-material.webp)

- **Technique**: rammed earth, adobe, cob, compressed earth blocks (CSEB), light earth, wattle and daub, earth plaster. The last three are not load-bearing.
- **fc**: the compressive strength (MPa), characteristic or tested; **ft**: the flexural tensile strength (0 or empty: no tension); **c** and **μ**: the cohesion and the friction on the beds or lifts; **E** (MPa); the **density** (kg/m³).
- **Stabiliser** (none, cement, lime, other), **Tested**, and the strength and application classes as you name them.
- **Indicative values** fills the technique's fc and density from public research: rammed earth fc 0.9 MPa (Bui & Morel 2014: 0.9–1.35 MPa), density 1900 kg/m³ (Gerard et al. 2015: 1732–2020 kg/m³); adobe 0.77 MPa (Varum et al.: wallets 0.77–1.57 MPa); cob 1.45 MPa and 1676 kg/m³ (Plymouth theses, unverified); CSEB 1.5 MPa (Auroville Earth Institute, wet, unverified). Your own values always win.

With no E of its own, the material's E is **K_E · fc**, K_E 150 by default (Bui & Morel 2014's E/fc of rammed earth, indicative; **Earth values → K_E**). ν is 0.22 (Bui & Morel 2014). Each change is one undo step (`earth.setMaterial`).

## In the analysis

Earth walls are analysed as shells, as masonry walls are: linear elastic, isotropic, with the material's E. Earth carries no tension; the elastic shells do not model that, and the checks below take it. Earth's low E makes the walls soft, so stiffer slabs on them draw more of the load: the run's notes say so. A wall that says nothing of its load is taken as load-bearing when it is of earth, as for masonry.

The analysis' **Checks** list the earth walls in the walls' table, and **Colour the model by utilisation** colours them, the notice under the legend:

![Earth walls coloured by utilisation](shots/earth-utilisation.webp)

## The checks, and where each comes from

Each check reads the forces of each wall at its foot, mid-height and head in every combination (the ultimate ones; the characteristic ones in the allowable format), and keeps the worst.

- **Design strength** f_d by the **safety format** you choose: **Partial factors** f / γM (γM 2.0 by default: Lapin's round, indicative value, not a code's), **Capacity reduction** φ · f (φ in compression, shear and flexure: yours, no default), **Allowable stress** f / FS (FS yours, no default; it reads the characteristic combinations). Without its factor a format checks nothing and says so.
- **Compression at the head and foot**: a section that carries no tension carries N at an eccentricity e over the width t − 2e only, so N_Rd = Φ · f_d · l · t with Φ = 1 − 2e/t, e = m/n + ea (ea = t/30 by default). This is the textbook stress block of a material without tension (Heyman's analysis of masonry).
- **Compression with slenderness at mid-height**, by the **Φ method** you choose: **Elastic buckling (as masonry)**, the reduction Lapin's masonry checks use, applied to earth by analogy; **Simplified**: Φ = a − b (h_ef/t)², with your a and b; **Your k table**: Φ = k(h_ef/t, e/t), your table, interpolated. h_ef = ρ h, ρ 1 by default (the clear height).
- **Sliding** in the wall's plane: Coulomb's law of friction on a bed or a lift, τ = c + μσ over the compressed length (the whole length while e ≤ l/6, else 3(l/2 − e)); V_Rd = factor · τ · t · l_c. **Damp-proof course at the foot** takes μ = 0 there; **Shear cap** limits τ.
- **Bending in the wall's plane** with N: the compressed zone a rectangular block of α f_d (α 0.85 by default, Lapin's), x = N/(α f_d t), M_Rd = N (l − x)/2.
- **Bending out of the wall's plane**, per metre: the same block across the thickness, m_Rd = n (t − x)/2. **Let a tested ft count** adds Navier's elastic m_Rd = f_t,d t²/6 + n t/6, and the larger is taken.
- **Bearing under a bar** resting on the wall (a beam, a lintel, a joist): σ = F/(b a) ≤ f_d, with the end's whole force, b the bar's width and a the bearing length (the wall's thickness by default).

## The prescriptive rules

Measured on the model on every ask, each against the limit you give in **Earth values → Limits of the prescriptive rules** (none is shipped: empty, a rule is measured and gets no verdict):

![The earth values](shots/earth-values.webp)

- **Thickness**: the core's.
- **Slenderness h/t**: h the wall's height less its ring-beam zone.
- **Unsupported length L/t**: the longest stretch between walls that brace it (meeting it at 60° or more, at least the **Bracing wall length**); the rule names them.
- **Storeys** with earth walls, and the **Wall height**.
- **Openings**: the widest, their sum over the wall's length, the least distance to a corner, the narrowest pier between two.
- **Wall density per direction**: the earth walls' area in plan (L · t) along X and along Y (±30°) over the storey's floors.
- **Bond beam**: a ring-beam zone at the top of the wall's type, or a beam along its top; **A bond beam is required** makes it a rule.
- **Plinth height**: the type's bottom zones of a material that is not earth (a concrete plinth zone).

An earth wall on a concrete plinth under a bond beam is an ordinary zoned wall type: **Add the indicative wall types** adds four, indicative: Rammed earth 450 on concrete plinth, Adobe 400 + earth plaster 2 × 20, Cob 500, CSEB 300 + lime plaster.

## The wall's properties and the schedule

A selected earth wall shows **Earth checks (experimental)** in its properties: its rules, its checks and the notice. A schedule of the kind **Earth walls (experimental)** puts the table on a sheet and in the PDF, the notice in its last row.

All of it is derived from the model on every ask, never stored. Each change of the earth values is one undo step (`earth.setProject`); a guest of a shared session who may edit may change them too.
