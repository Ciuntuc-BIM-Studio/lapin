---
title: Structural analysis
order: 52
summary: Run a linear static analysis of the frame under your loads, read the diagrams of forces, moments and deformation in 3D, set the end releases of the bars, work out the modes and the earthquake's response, and check the bars, slabs and walls against the codes.
---

<!-- video structural-analysis -->

**Run analysis** in the **Loads** group of the **Structure** tab (and in the Loads dialog) analyses the bars, slabs and walls of the model under the loads and combinations of [Loads](loads.md), and shows the forces in them.

![The Loads group, with Run analysis](shots/ribbon-analysis.webp)

> The results are **indicative**. Loads, combinations and the analysis are yours to check before you rely on them.

## What is analysed

- **Bars** (columns, beams, steel and timber members) are analysed with their own stiffness, from their material and section. A bar's modulus of elasticity E comes from its material: from the strength class in its name (C25/30, S355, C24, GL24h, by the Eurocodes; a Spanish designation such as HA-25/B/20/IIa, HM-20 or HP-45 gives fck in MPa and the Ecm of that class), from E = 210 000 MPa for any steel (200 000 MPa for reinforcing steel), or from the material's own data: in **Manage → Materials → Data**, choose **Young's modulus E** under *Add a usual one…* and type it in MPa. A parameter you add yourself named E, Young's modulus or Modulus of elasticity is read too, its unit written after the value (`31 GPa`, `30000 MPa`, `4350 ksi`) or after the name (`E (GPa)`), else read from its size (from 500 in MPa, smaller in GPa, from a million in Pa); Pset_MaterialMechanical's YoungModulus is in pascals. Strengths are read the same way: own parameters named Yield strength, fy or fyk, and Compressive strength, fck or fc, with a unit after the value or the name, else in MPa (in Pa from a million); IFC's Pset_MaterialSteel.YieldStress and Pset_MaterialConcrete.CompressiveStrength, in pascals, come first. A material is a concrete when its name says so (a class, concrete, beton, hormigón) or when it carries IFC's Pset_MaterialConcrete or its category says concrete (its own, or the IFC category, IfcMaterial.Category, that files from other programs often give), even when its name is also a timber class such as C30, and then even when a category also says wood; a concrete that gives its fck takes Ecm by EN 1992-1-1 Table 3.1. Bars, slabs and walls of Lapin's default material, *Reinforced concrete*, which names no class, take an indicative E, C25/30's 31 000 MPa (ν = 0.2), but no fck, so the checks still ask for it, and the run's notes say so. The Data tab has no field called class: to give the material its own values, put the class in its name (*Reinforced concrete C30/37*) or add **Compressive strength** (fck, MPa) or **Young's modulus E** with *Add a usual one…* in **Manage → Materials → Data**. A slab or wall of another concrete with no E stays out of the shells, and the run's note says how to give it one. A bar whose material has no E is left out: the analysis does not start and names the material and where to give it.
- **Concrete floors and slabs** are analysed as **shells**: each is divided into small elements (a mesh, 0.5 m by default) that bend and stretch, sharing their nodes with the beams, columns and walls they meet. The slab carries its loads itself to what holds it, by its stiffness and theirs. A beam under a slab keeps its own axis below it and works with the slab as a T beam.
- **Concrete load-bearing walls** are shells too: they stand on their footings (a wall with nothing modelled under it is held along its foot, and so is one standing on a ground floor slab that nothing modelled holds: no footing and no Winkler bed under the slab; the foundations under the walls, not modelled, are taken to hold them) and carry the floors on them, and wind or other sideways loads in their plane.
- **Masonry walls** are shells too, linear elastic and isotropic, with values after EN 1996-1-1 as CR 6-2013 takes it (E = KE·fk, G = 0.4 E; see [Seismic analysis](#seismic-analysis)). Walls of other materials are supports: they hold the slabs and bars on them, but are not analysed as walls.
- **Which walls carry**: a wall's **Structural** tick in its Properties (IFC's Pset_WallCommon.LoadBearing, on the wall or its type; see [Structural or not](structure.md#structural-or-not)) decides. Ticked, the wall carries; cleared, or a wall whose IFC type is a partition (PARTITIONING), it does not, and its weight goes onto the floor under it as a partition load (see [Loads](loads.md)). A wall that **says nothing** carries when it is of masonry or concrete with a core of 10 cm or more: a note lists those walls, so you can clear **Structural** on the partitions among them. Thinner ones, and walls of other materials, stay partitions, and a note lists the thin ones. A floor, a roof, a column or a beam whose tick is cleared (or whose LoadBearing is false) is left out of the analysis too, and a note lists them.
- **Floors of other materials** (a timber floor) pass their loads to the bars and walls under them by the **45° rule**: the corners' bisectors divide the slab into the areas each side carries, and each becomes a trapezoidal or triangular load on the bar below.
- **Framed roofs** pass the load to each rafter by its **tributary width**, half way to its neighbours; snow is taken per horizontal projection.
- **Rods and ties** (a solid round bar that braces, a tie or cable) work axially: they are pinned at their ends and their weight goes to their ends, so they do not sag as beams. A bar's **Axial member** in its **Analysis** properties changes it: **By its section and use**, **Yes (a rod or tie)** or **No (a beam)**.
- **Beams of different depths** meeting a column each keep their own level; the column has one joint, and the beams are tied to it by a rigid arm.
- **Wind on the façades** goes to the beams, rails and floor edges along them; the strip at their foot goes straight to the ground and is listed apart from the bars' sums.
- The **self weight** of the bars is taken along them, and the loads you drew and the derived ones go where they find something under them. A load that finds nothing is left out and reported.

## Running it

Choose **Run analysis**. The **Analysis results** dialog opens:

![The Analysis results dialog](shots/analysis-results.webp)

- The summary: the bars, shell elements, nodes and unknowns of the calculation and how long it took.
- For each case, the **sum of its loads** against the **sum of the reactions**, and whether they **balance** (a tick) or not (a cross: do not rely on those results). Unmapped loads are listed in kN.
- What was **left out** of the analysis, and why.
- The **largest and smallest** forces, moments, the largest displacement and deflection (with its ratio to the span, L/300) of the case, combination or envelope you pick; below them, the largest and smallest values on the **slabs and walls**, and where.
- **Shells**: which slabs and walls are analysed as shells (**Slabs and walls**, **Slabs only**, **Walls only**, or **None**: the slabs by the 45° rule and the walls as supports), and the **Mesh** size in metres. A smaller mesh is more exact and slower; a narrow piece always gets at least four elements across it. A change is one undo step; **Run again** takes it.

**Run again**, **Show the diagrams** and **Close without diagrams** stay at the foot of the dialog, however far you scroll. The notes of the run (how it was made, and what to check) are folded under **Notes (n)**; those to check come first, in red.

**Show the diagrams** closes the dialog and shows the results in the 3D view.

## The diagrams in 3D

A card over the 3D view chooses what is drawn:

![The bending moment of the ultimate envelope](shots/analysis-moments.webp)

- **What**: a load case, a combination, or the **envelope** of the ultimate (ULS) or serviceability (SLS) combinations: the largest and smallest value at each point.
- **Quantity**: **N** axial force (tension positive), **Vy** and **Vz** shear forces, **T** torsion, **My** and **Mz** bending moments (**Mz** is the strong axis of a level beam, sagging positive), or the **Deformed** shape.
- **Scale**: the size of the diagram on screen; the model itself is not changed.
- **Reactions**: arrows at the supports with their values in kN.

Each bar shows its base line, the curve, hatch lines between them and the values at its extremes; red is positive, blue is negative. Moments are drawn on the side where the bar is in tension.

![The deformed shape](shots/analysis-deformed.webp)

## Slabs and walls

When slabs or walls are analysed as shells, the card has a second row of buttons, **Slabs and walls**, and the shells are coloured in bands by the quantity you choose (a second click on it takes the colours off):

![The floor's moment my, in bands](shots/analysis-slab.webp)

- **w**: the displacement across the slab or wall (up positive on a slab).
- **mx**, **my**: the bending moments in the slab's x and y directions (global X and Y on a slab; along and up a wall), in kN·m per metre. On a slab, **positive means its bottom face is in tension** (the span), negative its top face (over a support); on a wall, the face on the right of its direction.
- **mxy**: the twisting moment; **nx**, **ny**, **nxy**: the forces in the slab's plane (tension positive), in kN per metre; **vx**, **vy**: the shear forces across it.

The legend on the card gives each band's values and the unit:

![The legend of the contours](shots/analysis-legend.webp)

The same bands are drawn on the floor plan of the slab's storey, for the screen; sheets do not print them yet. For an envelope, each point shows the larger in size of its least and largest value.

## Seismic analysis

The **Seismic** section of the **Analysis results** dialog works out the modes of vibration of the structure, the earthquake's response by a response spectrum, and the storeys' shears and drifts, with the code's checks. It needs the site's values, and until you give them it only says so.

![The Seismic section](shots/analysis-seismic.webp)

**The parameters.** Each change is one undo step; **Turn off** forgets them all.

- **Code**: **P100-1/2013** (the default) or **EN 1998-1**, with its recommended values.
- **ag (g)**: the site's design ground acceleration as a fraction of g, and **TC (s)** (0.7, 1.0 or 1.6 s) with P100, or the **Ground** type A to E and the **Spectrum type** 1 or 2 with EN. **These are yours**: take them from the code's seismic zoning maps; Lapin ships no map.
- **Importance class** I to IV (its factor γ is shown) and **q**, the behaviour factor (1.5 by default). Below them, a table lists P100-1/2013 Table 8.10's factors for masonry, to be multiplied by αu/α1 of your building.
- **Modal combination** (CQC by default, or SRSS), **Directions** (the 30 % rule by default, or SRSS) and **Diaphragm**: a rigid diaphragm is only applied on levels without a shell floor; a floor analysed as a shell already gives it. **Modes' limit** is the most modes worked out.

**The modes.** The table gives each mode's period T and frequency f, its effective mass along X and Y and the sum up to it. More modes are worked out until 90 % of the mass is reached in both directions, or the limit stops them, and the dialog warns you when it does.

**The spectrum.** The chart draws the design spectrum Sd and the elastic spectrum Se against the period, with the modes' periods marked on the design spectrum and the corner periods TB, TC, TD.

The notes of the modal and seismic analysis are folded under the section's own **Notes (n)**.

**The storeys.** For each storey: its mass, shear force along X and Y, the elastic interstorey drift, and the serviceability (SLS) and ultimate (ULS, P100 only) drift checks against their limits, ticked or crossed (a failing one is red). The base shear is given with the seismic combination, and compared with the lateral force method as a check. A **θ** column gives the interstorey drift sensitivity coefficient θ = Ptot·dr/(Vtot·h) along X and Y (P100-1/2013 §4.6.2.2, dr = q·de): up to 0.1 second-order effects are neglected (green), up to 0.2 the seismic effects are multiplied by 1/(1 − θ) (amber, with the factor), up to 0.3 a second-order analysis is needed, and above 0.3 the structure is refused: stiffen it (red).

**A mode in 3D.** **Animate** on a mode's row (or the mode chosen beside **Animate** at the foot of the dialog) closes the dialog and shows its shape swinging in the 3D view: the slabs and walls as shaded surfaces and the bars as tubes, the model at rest see-through behind them. The shape is sized to be seen: its largest displacement is about 7 % of the model's size, and **Scale** on the card makes it smaller or larger (×0.25 to ×4). It tells how the structure moves, not by how much. Untick **Show undeformed** to hide the model at rest. **Stop** on the card ends it and brings back the diagrams' card as it was. It follows the model when you change it.

![A mode shape in 3D](shots/analysis-mode.webp)

**The seismic combination.** With the parameters given, the picker offers **Seismic combination** among the envelopes (G + ψ2 Q ± AEd, the least and largest of each value), and the ultimate envelope includes it. Changing a parameter changes the model, so the results go out of date: **Run again**.

**Masonry walls** are analysed as shells with values taken from the material's name (clay, hollow clay, aerated concrete, concrete block) and indicative. To give your own, set these parameters of the set `Lapin_Masonry` on the material: `UnitGroup` (clay1, clay2, aac, concrete1, concrete2), `fb`, `fm`, `fk` (MPa) and `KE`; or `YoungModulus` of `Pset_MaterialMechanical`. Masonry is linear in this version: no tension cut-off and no cracking.

> Every value here is indicative: the site's ag and TC, q and the code's numbers are yours to check.

## Design checks

After a run, the **Checks** section of the **Analysis results** dialog checks the bars, slabs and walls against the codes, with the forces of the combinations. Every check is **indicative**: the values are the Eurocodes' recommended ones (and **CR 6-2013** for masonry), not the national annexes', and the signed design stays the engineer's.

![The Checks section](shots/analysis-checks.webp)

**What is checked, by material**

- **Steel** bars (EN 1993-1-1; fy from the grade in the material's name, such as S355, or from **Yield strength fy** in MPa in Manage → Materials → Data): the section's class, the resistance to tension, compression, bending and shear, flexural and lateral-torsional buckling, and the interaction of axial force and bending (Annex A, method 1, as the Romanian national annex chooses; Annex B, method 2, if the project asks for it). The buckling lengths assume a braced frame: when the model has no wall or bracing in a direction, the notes say so, and the columns' own lengths are yours to give. Class 4 sections are reported as not checked.
- **Concrete** beams and columns (EN 1992-1-1; fck from the class in the material's name, such as C25/30 or HA-25, or from **Compressive strength** in MPa in Manage → Materials → Data, which also gives Ecm by EN 1992-1-1 Table 3.1): bending (the required reinforcement), shear and stirrups (VRd,c takes the axial stress σcp = NEd/Ac of 6.2.2(1), so a compressed section gains resistance and one in tension loses it), the minimum and maximum reinforcement, the span/depth ratio, and for columns the second-order effects with the nominal curvature. A beam that carries a slab as its compression flange also gets the **shear between web and flange** of 6.2.4: the flange's force grows with the bending as M/z, its share on one side of the web b_i/b_eff, so at the section of the sagging moment's largest shear the junction carries vEd = VEd b_i/(b_eff z h_f), z = 0.9 d, h_f the thickness of the slab over that side (a beam may meet two slabs of different depths, so each side is checked with its own), and b_i that side's overhang; up to k fctd = 0.4 fctd no transverse bars above flexure's are needed (6.2.4(6)), and past it the check works out the bars 6.2.4(4) asks for at the largest cot θf whose strut carries vEd, failing only where the strut cannot carry the shear even at cot θf = 1; combined transverse bending (6.2.4(5)), a tension flange and the anchorage of 6.2.4(7) are not taken. **Slabs and walls** analysed as shells get the reinforcement they need in each layer, by the Wood–Armer method. A concrete slab's **interior columns** also get the **punching** check (6.4): the loaded area's perimeter u0 and the basic control perimeter u1 at 2d from the column's face, the shear stress at each with β = 1.15, the simplified value of Figure 6.21N, used only where 6.4.3's conditions hold — the lateral stability does not depend on frame action between the slabs and the columns (read across the whole model — a wall or bracing working along both plan directions anywhere in it, not a check that this bracing reaches this column, which the engineer confirms) and the adjacent spans of the column do not differ by more than 25% — and otherwise the general β = 1 + k (MEd/VEd)(u1/W1) from the unbalanced moment the slab hands the column (k from Table 6.1 by the column's sides, W1 its plastic section modulus, the larger of the two plan directions governing; at a round column 1 + 0.6π e/(D + 4d), e = MEd/VEd; in the seismic combination's two bounds the moments of the column's pieces at the slab are summed mode by mode before the modes are combined, so a transfer the earthquake alone carries is read whole), the check's note saying which β it used, why, and the moment that set it, the upper limit VRd,max at the loaded area and the resistance VRd,c without shear reinforcement, which decides whether punching reinforcement is required; CRd,c, vmin and the coefficient of ν fcd in VRd,max are the ones the project's NDP profile gives. d is the mean of the two directions' effective depths, measured to the top bars the sets lay that way at their own cover, bar diameter and layer (the project's cover and bar where no set reaches the column), and the note says which it took. A rectangular column's u0 is 2(b + h), a round column's πD (its loaded area is its circle), and u1 = u0 + 4πd for both. ρl is the top steel the slab's rebar sets lay in the column's strip, the column's width plus 3d either side: top sets (T1, T2) at 0° count along x and at 90° along y, a set laid by a count of bars at the spacing that count makes. Where no set reaches the column the check keeps the top bars the design needs there, shows both ratios (ρl and ρl (required steel)), says which source each direction took, and warns when the bars laid are fewer than the design needs; a set at another angle, or one whose region does not hold the column's strip, is not read and the slab's notes say so. The check is for flat slabs: a column that beams frame into along both directions (a beam-and-slab floor) is left out, since the beams carry the slab's load to it and are checked for it, and the slab's notes name those columns; with beams along one direction only the check stays, with the column's whole reaction, on the safe side. The slab's in-plane stress σcp (6.4.4(1)) is taken: the membrane stress at the column's node (the node's value, not the full-bay mean the clause defines, so exact for a uniform membrane field), compression positive, which raises VRd,c in compression and lowers it in tension. Where it is needed, the check **designs the punching shear reinforcement** of 6.4.5 and lays it out as 9.4.3: the area of one perimeter of vertical legs and one leg's least area, the radial spacing (0.75 d at most, at least two perimeters), the legs' spacing round a perimeter (1.5 d inside u1 and 2 d outside), fywd,ef and uout, the control perimeter beyond which no leg is needed, with the outermost perimeter kd inside it (k = 1.5 unless the project's NDP profile says otherwise). With the reinforcement designed the check passes on what the concrete itself limits (vRd,max at the loaded area, and the 200 mm of depth a slab takes shear reinforcement in, 9.3.2(1)), and its note gives the layout to draw. It also reads the slab's bottom bars through each column: 9.4.1(3) asks two each way, and they are the internal tie of 9.10.2.3 (20 kN/m in each direction at each floor), which gets its own **ties** check at the thinnest column, the bars at their characteristic strength. Edge and corner columns, a column whose control perimeter an opening in the slab shortens, and columns of any other section (a profiled one, a hollow one) are left out, and the slab's notes name each one with the reason, telling two columns of one name apart by the node they stand on; a column standing on the slab counts in the reaction, while the loaded area is the column below it; column capitals and drop panels, the links as they are finally laid, and bent-up bars and stud rails are not covered yet, and the check's note says so. **Crack width** (7.3.4) is checked for concrete **beams and slabs** under the quasi-permanent SLS combination (`slsq`): the cracked transformed section gives the neutral axis and the steel stress σs, the effective tension area hc,ef = min(2.5(h − d), (h − x)/3, h/2) gives ρp,eff, and the maximum crack spacing sr,max = k3 c + k1 k2 k4 φ/ρp,eff when the implied bar spacing is at most 5(c + φ/2), otherwise sr,max = 1.3(h − x) (eq. 7.14), and the mean strain difference (εsm − εcm) = [σs − kt fctm/ρp,eff (1 + αe ρp,eff)]/Es ≥ 0.6 σs/Es give wk = sr,max (εsm − εcm) (eqs. 7.8, 7.9 and 7.11), which is compared with wmax of the project's **exposure class** (Table 7.1N: XC2 to XC4 0.3 mm, X0 and XC1 0.4 mm, by default XC2). The tension steel is the bars the bending check needs (at least As,min), the slab's in each Wood–Armer layer; a section whose quasi-permanent moment does not reach Mcr = fctm b h²/6 is reported uncracked with wk 0. Axial tension in a beam or membrane tension in a slab, bending about a beam's weak axis (My, alone or beside Mz), a demanded beam station or slab direction without usable tension steel, and invalid geometry such as an effective depth of zero or less leave the check not verified rather than passing it. Columns are not checked for crack width yet, nor is crack control without calculation (7.3.3, Tables 7.2N and 7.3N). **Deflection by calculation** (7.4.3) is checked for concrete **beams** under the quasi-permanent SLS combination (`slsq`), beside the span/depth row: with Ec,eff = Ecm/(1 + φ) (7.4.3(5), eq. 7.20; φ from the project's NDP profile, 2.0 indicative by default) the uncracked and cracked transformed sections give Mcr = fctm b h²/6, ζ = 1 − β(Mcr/M)² (0 below Mcr; eq. 7.19, β = 0.5 for sustained loads from the profile) and the interpolated curvature κ = ζ κII + (1 − ζ) κI (eq. 7.18), which is integrated along the member relative to its ends (or its fixed end for a cantilever) and compared with L/250 of 7.4.1(4), taken on 2L for a cantilever (the `deflectionLimit` of the profile). The steel is what the bending check needs at the tension face (at least As,min), with the required bars at the other face as compression steel; axial tension, bending about the beam's weak axis (My, alone or beside Mz), zero or negative effective depth, no usable steel, a source beam split into pieces by the model or a cantilever whose non-free end is not fixed leave the row not verified. The span/depth row stays shown, but where the calculated row is complete it decides the member's deflection check. Shrinkage curvature (7.4.3(6)), slabs and columns are not covered yet; a beam with a flange takes its web's section, without the compression flange, on the safe side. A rules pack without a quasi-permanent SLS combination (`sls-quasi`, `slsq` in the results) omits the beam crack-width, calculated-deflection and slab crack-width rows, so a member can report OK without them: confirm the combination and the expected rows are present.
- **Timber** bars (EN 1995-1-1, strength class from the material's name such as C24 or GL24h): bending, tension, compression with buckling, shear and lateral-torsional buckling, with kmod for the load duration and the service class (snow is a short-term action by default; a mountain site can take it as medium-term).
- **Masonry** walls (EN 1996-1-1 as CR 6-2013 takes it): the axial resistance at the foot, middle and head, shear and bending in the plane, with γM 2.2 (1.65 where the code allows it). The seismic combination uses the same resistances with its own forces.
- **Pad and strip footings** (EN 1992-1-1 9.8.2, with the guide to the Spanish Código Estructural, §9.6): a footing you model on the ground (a pad under a column, a strip under a wall) gets its bottom steel and the anchorage of its bars. The soil pressure is the geotechnical engineer's: Lapin reads it from the analysis' reactions at the footing, adds the footing's own weight (and a strip's stem) at 1.35, and takes the effective area of EN 1997-2 Annex 1 (L' = L − 2 eL, B' = B − 2 eB, σEd = NEd/(L' B')). The force in the bars is Fs = R ze/zi at the crack x = b/2 − 0.35 a from the edge (the column's load taken 0.15 a inside its face), over the pressure less the footing's weight, with zi = 0.9 d and d = h − cover − 1.5 φ. The checks are the **bottom steel** (the bars needed, at least As,min, as whole bars of the project's diameter; a pad both ways, a strip across its run, at the station that presses the ground hardest), the **anchorage past the first crack** (lb + cnom ≤ h/2; a bar over 32 mm bonds less, η2 = (132 − φ)/100), the guide's **net anchorage of bars kept to the end** (lb,net ≤ B/4, otherwise hooks) and the **least bar diameter** (8 mm; the guide reads 12 mm). A stepped pad is checked at its lowest step. A combination that lifts the footing off the ground (its column pulls up by more than the footing weighs) is left out; one that presses it but puts the resultant beyond the base is shown as a check **not verified** and the footing is not marked as checked. In an earthquake the footing's load is formed from each mode's signed reactions before the modes are combined, so a footing that rocks is read as rocking. A footing on piles (or on a pile cap whose piles have no stiffness) or on springs, one whose material gives no fck, one made from a profile (its base is not a rectangle) and one in ACI 318 are left out, and the notes say so with the reason. A strip under a wall that is not analysed as a shell (**Shells** set to **None** or **Slabs only**: the wall is a line support and its own weight goes straight to it, outside the reactions) stays in the table as **not verified**, since its pressure would lack the wall's weight. Not taken: the ground's bearing capacity (EN 1997), the footing's shear and punching (6.2, 6.4), and top steel. The bars' cover has its own field, **Footing cover (mm)** (40 mm unless you type another), among the project's design values.

**The table of members.** One row for each element (a beam made of several pieces in the analysis is one row, with its worst piece): its **utilisation** (the most loaded check divided by its resistance, as a bar and a number; more than 1 fails and is red), the **governing check** with its clause and the **governing combination**. The filters choose a **Material** or a **Storey**. A click on a row selects the element in the model. **Slabs and walls** in concrete follow with the reinforcement each layer needs, in cm²/m. **Footings** have a table of their own: each footing with its utilisation, the governing check, its clause and the governing combination.

![The footings in the Checks section](shots/analysis-footings.webp)

**The masonry walls' table.** For each storey, each wall with its direction (X or Y), length, thickness, the forces **N**, **V** and **M** (hover a value for the combination it comes from), the resistances **NRd**, **VRd** and **MRd**, its utilisation and its governing check. Under it, for each direction, **ΣV** against **ΣVRd**: the storey's wall system as a whole.

![The masonry walls of a storey](shots/analysis-walls.webp)

**Project best practices.** Beside the checks, a project can list its own **best practices**: rules an office, a client or a national practice asks for that the norms do not, each reported as **Pass** or **Fail** against the design. They are advisory: they change neither the design nor the reinforcement, and they never enter the utilisation. Lapin's own pack lists none, so nothing shows until you add one. In **Manage → Project settings… → Rules… → Best practices**, copy Lapin's pack (or a pack of your own) and **Add a best practice**: the first measure is the **lever arm z/d** of a concrete bar in bending, at a limit you give (0.95 d for an office's practice, for example: the design's own arm is reported, and a section designed with the block's arm above it reads **Fail**) and **Asked by**, the practice the limit comes from. The arm is read where the bending sets the bars: at the face (bottom in sagging, top in hogging) and the combination that ask for the most bending reinforcement. A beam whose bending needs less than As,min has its bars set by As,min, not by an arm, so its row reads **Not measured** (*As,min governs*), never **Fail**. The same data goes through the scripting API (`rules.update` with the section `bestPractices`) and in and out with a `.lapinrules` file. The checks' **Project best practices** table then lists, for each element the practice reads, its value against the limit, its result (**Pass**, **Fail** or **Not measured**) and its combination; a click on a row selects the element. Under the table, on every run, a line says what each practice reads and what it does not read yet: the lever arm is read on concrete beams in bending only, so **slabs and columns are not measured yet** and a **Pass** covers the rows listed and nothing else. A practice the model gives no value for reports nothing (the notes say so).

![The project best practices under the checks](shots/analysis-best-practices.webp)

> A best practice is the project's own, not the norm's: check the limit against the practice in force, and use **Design values** or an NDP profile when you want it to change the design instead of only reporting it.

**Design values.** The project's values (concrete cover, a footing's cover, bars' and stirrups' diameters, fyk, the masonry's fvk0 and γM, the timber's service class, the **steel interaction** method and the **snow on timber** duration) are under **Design values of the project** in the Checks section; an element's own are in its properties (below). An empty field takes the default; each change is one undo step, and **Run again** checks with it. The concrete checks take EN 1992-1-1's recommended national values, or the profile the project names in the **Concrete NDPs** list under **Design values of the project** (one profile for the whole project; an element does not choose its own). A nation's annex, a client or an office can give its own values as data: **Manage → Project settings… → Rules… → Concrete NDPs** adds a profile with a name, a label and the lever arm's cap, and the other values (CRd,c, vmin, cot θ, ν1, ρw,min, As,min, xu/d, the span table's K, γc, γs, αcc, the coefficient of ν fcd in the punching check's upper limit, 0.4 unless the profile says otherwise, σcp's k1 in VRd,c, 0.15, αct for fctd, 1.0, and the web–flange junction's k fctd factor, 0.4, with its cot θf limits, 2.0 and 1.25, and the least bar diameter in a footing, 8 mm) go in the pack's `.lapinrules` file or through **rules.update** with the section `concreteNdps`; the project then names it, through **analysis.setDesign** (`concreteNdp`) or the **Concrete NDPs** list here. A profile also carries the norm its values are an annex of (the recommended one cites SR EN 1992-1-1), and the concrete checks then cite their clauses against it. The project's own γc, γs and αcc still win over the profile's. A project without one, or with a name Lapin does not know, takes the recommended values, so an older project opens unchanged. **Exposure class** under **Design values of the project** chooses the project's concrete exposure class (X0, XC1 to XC4, XD1 to XD3, XS1 to XS3, XA1 to XA3; XC2 by default), which sets the crack-width limit wmax the crack-width check reads; a profile's wmax values for the exposure classes (`wmaxX0`, `wmaxXc1`, …, `wmaxXa3`, mm), `k1` to `k4` and `kt` can be given in the pack's `.lapinrules` file or through **rules.update** with the section `concreteNdps` (the recommended values are 0.4 for X0 and XC1, 0.3 for the rest, k1 0.8, k2 0.5, k3 3.4, k4 0.425 and kt 0.4; the 0.3 mm for XA1–XA3 is Lapin's default, not from Table 7.1N, and must be verified for the project). The deflection values go the same way: `deflectionLimit` (250, the span over it), `betaLong` (0.5; 7.4.3(3)'s β for sustained loads) and `creep` (2.0 indicative, φ(∞,t0) of 7.4.3(5); EN leaves it to the Annex B calculation or a table such as the Spanish guide's 3.1.14). **fyk from** says where the concrete checks take fyk: the fyk field (the default, 500 MPa unless you type another), or **The bars' steel**, the fyk of the steel the project's bars take (Rebar settings, else the rules' default steel) as **Manage → Project settings… → Rules → Reinforcement** gives it; Lapin's own steels keep the fyk Lapin always took (B500 500 MPa, PC52 345, OB37 235). A steel the rules give no fyk leaves the fyk field's value, and the run's notes say so.

**Steel and timber NDPs.** The steel and timber checks take their national values the same way. **Steel NDPs** under **Design values of the project** names the project's EN 1993-1-1 profile: γM0, γM1, γM2, λ̄LT,0 and β of the lateral torsional buckling of rolled sections (6.3.2.3), whether χLT is modified by f for the moment's shape, and the interaction method. **Timber NDPs** names its EN 1995-1-1 profile: γM of solid timber and of glulam (Table 2.3), kcr of shear (6.1.7), the instantaneous and final deflection limits (Table 7.2) and snow's load duration. Both start as the recommended values. A nation's annex, a client or an office adds its own in **Manage → Project settings… → Rules… → Steel NDPs** and **Timber NDPs**: one row per profile, with a name, a label and the values that differ (an empty cell takes the recommended value). The project's own γM0, γM1, γM2, interaction method, deflection limits and snow duration still win over the profile's, and the run's notes name the profile it takes.

![A steel NDP profile of the project's rules](shots/rules-steel-ndps.webp)

![Choosing the steel and timber profiles](shots/analysis-member-ndps.webp)

**Timber classes.** The timber checks know EN 338's classes C14 to C30 and EN 14080's GL classes, with the published class values, indicative. **Manage → Project settings… → Rules… → Timber classes** changes them for the project, or adds a class Lapin does not ship (a supplier's, from its declaration of performance): fm,k, ft,0,k, fc,0,k, fv,k, E0,mean, E0,05, ρk and whether it is glulam. A class of Lapin's name keeps Lapin's values for the cells left empty; a class of a new name gives them all, and a timber material takes it when its name holds the class's name (*Glulam GL32h*). Give such a material its E in **Manage → Materials → Data** so the analysis can take it.

![A supplier's class among the project's timber classes](shots/rules-timber-classes.webp)

**The design checks schedule.** **+** beside **Schedules** in the project browser → **Design checks** makes a schedule of every checked bar, slab and wall, one row each, the worst first: its storey, kind and material, the check that governs it, the clause, the combination, the utilisation and the result (**OK**, **Fails**, **Not verified**). It is worked out from the analysis each time it is shown, so it follows the model, and it can be placed on a sheet as the members' report; like the checks, it is indicative.

![The design checks schedule](shots/analysis-design-schedule.webp)

**Design standards.** The Eurocodes are the default; a project can check its concrete by **ACI CODE-318-25** and its steel by **ANSI/AISC 360-22 (LRFD)**, each chosen on its own, in **Concrete standard** and **Steel standard** under **Design values of the project** (or **analysis.setDesign** with `concreteStandard`: `EC2` or `ACI318-25`, `steelStandard`: `EC3` or `AISC360-22`). The line above the table names the standards of the run and a column **Standard** names each element's; every check gives its clause (for example *AISC 360-22 H1.1 H1-1b*) and its governing combination. What this first stage checks:

- **ACI 318-25, beams** (SI units; f'c from the concrete's class, fy and fyt from **fyk** in the design values, else 420 MPa): flexure with the Whitney stress block (22.2), φ by the net tensile strain (21.2.2), the tension-controlled limit εt ≥ εty + 0.003 (9.3.3.1) and As,min (9.6.1.2), with the axial tension of the same station; shear with Vc by Table 22.5.5.1, Vs, the section's limit (22.5.1.2), Av,min (9.6.3.4) and the stirrup spacing limits (9.7.6.2.2); the torsion threshold (22.7.4.1); the minimum depth (Table 9.3.1.1) and the clear cover (40 mm, 20.5.1.3). Where the rebar module models the bars of a beam's top and bottom faces and its type's stirrups, **Bars provided** and **Stirrups provided** compare them with what is required. Columns, slabs and walls are not checked by ACI 318-25 yet (they are said so), nor torsion past the threshold.
- **AISC 360-22 LRFD, members**: doubly symmetric rolled I shapes and rectangular and round HSS: tension (D2: yielding, and rupture with Ae = Ag, Fu from the EN grade), compression with flexural and torsional buckling (E3, E4), flexure about both axes with lateral-torsional buckling (F2, F3, F6, F7, F8; Cb by F1-1 from the moment diagram, or the bar's own **Cb** in its properties), shear (G2, G4, G5, G6) and axial force with flexure (H1.1, H1.2), with E = 200 000 MPa. Lb is the bar's unrestrained length (**LLT**), the effective lengths its k·L. Other shapes, slender sections (E7, F4, F5), torsion (H3), Chapter C's stability (direct analysis or B1/B2) and connections are not checked.
- **Combinations**: these standards take the strength combinations of **ASCE/SEI 7-22 §2.3.1**. Choose **ASCE/SEI 7-22 §2.3.1 (LRFD)** as the set of factors of the combinations (or write your own combinations): 1.4D; 1.2D + 1.6L + 0.5(Lr or S); 1.2D + 1.6(Lr or S) + (L or 0.5W); 1.2D + 1.0W + L + 0.5(Lr or S); 0.9D + 1.0W, with D the permanent cases, Lr the roofs' category H, S the snow, W the wind and L the others. A note says so when a project checks by ACI or AISC with other combinations.

![The checks by ACI 318-25 and AISC 360-22](shots/analysis-standards.webp)

![Choosing the standards](shots/analysis-standards-values.webp)

> ACI 318-25 and AISC 360-22 are implemented from their published equations and clauses, indicative as the rest; their editions' errata, the loads and the restraints are the engineer's to verify.

**Colours by utilisation.** **Colour the model by utilisation** (here, or **Utilisation** on the card over the 3D view) colours each checked bar, slab and wall from green (0) through yellow and orange (1) to red (over 1), and grey where nothing was checked; the plans of a storey show the same colours on its slabs and bars. The diagrams give way to them while it is on.

![The model coloured by utilisation](shots/analysis-utilisation.webp)

![Masonry walls coloured by utilisation](shots/analysis-utilisation-walls.webp)

**Reinforcement as contours.** The card's **Reinforcement** buttons (**asxBottom**, **asyBottom**, **asxTop**, **asyTop**) draw the reinforcement a slab needs in each layer, in cm²/m, on the ultimate envelope.

**In the properties.** Select a bar, slab, wall or footing: its **Design checks** section lists each check with its clause, utilisation and governing combination (open one for its intermediate values), the notes, and the reinforcement required. On a bar it also has the design values of the element: the **buckling length factors** ky and kz (or the lengths Lcr,y and Lcr,z in metres), the **laterally unrestrained length** LLT (a beam under a slab that carries it is taken as restrained), the timber **service class** and the concrete beam's **span system**.

![A beam's design checks and values](shots/analysis-design.webp)

A footing lists its checks and the bottom bars it needs, as whole bars each way (a strip's across it, per metre; hover a row's name for the way in full).

![A pad footing's design checks and bars](shots/analysis-footing.webp)

> The checks are indicative. Lapin takes the Eurocodes' recommended values; the national annexes' values, the loads and the design values are yours to verify before you rely on them.

**Buckling lengths from αcr.** By default the flexural buckling and the bending-and-compression checks of steel and timber bars use the lengths you give: k·L, with the factors ky and kz (or Lcr,y and Lcr,z) of the bar. **Buckling lengths** under **Design values of the project** can take them instead **From αcr**; a bar can choose its own in its properties (empty follows the project). The length about an axis is then Lcr = π√(EI/(αcr·NEd)), with αcr of the lowest buckling mode that bends the bar about that axis (the strong axis y-y, the weak axis z-z), found for the combination that governs. It is never shorter than k·L, and with **Second order (P-Δ)** on every bar keeps its k·L: the sway is then in the forces (EN 1993-1-1 5.2.2(3)b). Concrete bars only show it (EN 1992-1-1 5.8.3.2): the check keeps its l0. The checks table has a column **Lcr,y / Lcr,z** with the lengths used and their source (k, αcr, or given); hover it for both values, αcr and the mode. A bar's properties list, for each axis, k·L, the length from αcr and the one used. Run again after changing the option.

![The table with k·L](shots/analysis-lcr-k.webp)

![The same table with the lengths from αcr: the columns' utilisation rises](shots/analysis-lcr-alpha.webp)

![A column's buckling lengths in its properties](shots/analysis-lcr-props.webp)

> The lengths from αcr can be much longer than k·L (here the columns' weak-axis length goes from 3.27 m to 4.09 m and the strong-axis one to 7.71 m, the utilisation from 0.23 to 0.27; in the steel hall of this guide the rafters' in-plane length grows to about 38 m and their utilisation doubles). For steel halls the better path is second order (P-Δ) with the imperfections, which needs no buckling length for the sway.

## Second order and buckling

Two questions decide whether a frame can be analysed to first order: how far its loads are from the critical ones, and how much its sway adds. The **Stability** section of the **Analysis results** dialog answers the first, and the **Second order (P-Δ)** tick box, beside the shell options (the analysis options), the second.

![The Stability section](shots/analysis-stability.webp)

**Second order (P-Δ).** With the box ticked, each static combination is solved on its own with the bars' geometric stiffness of their axial forces, and iterated until the forces stop changing. The table lists, for each combination, the iterations, whether it settled, and the **amplification**: the largest horizontal displacement over its first-order value. The load cases stay first order. Along a bar the moment keeps its first-order shape between its ends: a bar's own buckling is its check's (EN 1993-1-1 6.3). A combination that is unstable, or a mechanism, is left out of the envelopes and the checks, and the notes say so in red.

**Global imperfections.** The **Global imperfections (±X, ±Y)** box, beside Second order, adds the sway imperfections of EN 1993-1-1 5.3.2 to every ultimate (and accidental) combination. It works with or without second order, and ticking Second order ticks it too in a project that never said anything about imperfections (unticking it is remembered). The sway is φ = φ0·αh·αm, with φ0 = 1/200, αh = 2/√h (h the height, between 2/3 and 1) and αm = √(0.5(1 + 1/m)), m being the columns of a row that carry at least half of its mean load. A bar within 10° of the vertical that is in compression is a column. Each one gets the equivalent horizontal forces: φ·NEd at its top and −φ·NEd at its foot, NEd being its force in the first-order result. Each combination is solved four times, **+X, −X, +Y and −Y**, and its results (the diagrams, the envelopes, the checks) are the envelope of the four, shown as one combination. The table adds a **Governing** column naming the variant of the largest amplification (hover for the four), the line above it gives φ as 1/N along X and Y with m, h and αh, and the checks name the governing variant in their combination. Concrete takes the same form (EN 1992-1-1 5.2) and timber follows EN 1995-1-1 5.4.4. Where the horizontal loads are at least 0.15 of the vertical ones, 5.3.2(4) would allow leaving the imperfections out: the notes say so, and Lapin keeps them, on the safe side. The shell walls' vertical load is not tilted: give theirs as loads where they matter.

**Braced by sheeting.** A roof purlin or a wall rail that carries sheeting is held straight by it across, in the sheeting's plane, so its lowest buckling modes are often its own, with an α well below the frame's. When the first modes in the buckling table are a roof purlin's own, a button **The sheeting braces the purlins** appears under it (EN 1993-1-3 10.1); it does the same as ticking **Braced by sheeting** in the **Analysis** section of each purlin or rail, which you can also do for one bar or a selection. The run then holds each braced member straight between the members it rests on, in the plane of its sheeting (along its section's width), and the Stability section says how many members are braced. The sheeting does not tie a member to another (it is not a stressed skin), and the members' own buckling checks keep their buckling lengths. Find the critical load factors again after the run to see the modes move on.

![Purlins' own modes before the sheeting braces them](shots/analysis-sheeting-before.webp)

![After: the sheeting holds the purlins](shots/analysis-sheeting-after.webp)

**The critical load factors.** **Find the critical load factors** works out, for each ultimate combination, the factor αcr that brings its loads to the ones the frame buckles under. It can take a few seconds on a big model, so it runs when you ask. The table gives the first three (α1, α2, α3), the **global αcr** (the first mode that no single member holds more than half of: the frame's own; an α marked * is one member's own buckling, and a value written ≥ is a lower bound), the **class** and the **amplifier** 1/(1 − 1/αcr). The class follows EN 1993-1-1 5.2.1(3):

- **αcr ≥ 10** (green): the first-order analysis will do.
- **3 ≤ αcr < 10** (amber): second-order effects must be taken, by second order, or by multiplying the sway effects by the amplifier.
- **1 ≤ αcr < 3** (red): a second-order analysis is required.
- **αcr < 1** (red): the loads are past the critical ones, the structure is unstable.

The lowest αcr is highlighted. Pick a combination and a mode, then **Show buckling mode** to see the shape in 3D, swinging like the natural modes (the card has the same scale and Stop). The steel checks say when αcr is below 10 and second order is off.

> The values are indicative: αcr is of the bars alone (the shells have no geometric stiffness), concrete is at its uncracked stiffness, and the judgement stays the engineer's.

## Supports on springs, and members that work one way

Select a footing, a slab on the ground, a steel column base or a pile: its properties have an **Analysis support** section.

- **Springs**: a stiffness for each of the six freedoms (kx, ky, kz in kN/m; krx, kry, krz in kN·m/rad). Empty means as the support holds it, 0 means free.
- **Winkler's bed** (footings and slabs): the modulus of subgrade reaction **ks** (kN/m³) of the ground. A pad footing takes kz = ks·B·L and the matching rotational stiffnesses, a strip footing each node its length, a slab on the ground each node its share of the area. The list under it gives typical ks values by soil, **indicative only: ks is the geotechnical engineer's to give**.
- **Compression only (lifts)**: a support that would pull is lifted off the ground, and the combination is solved again without it. The section lists the stiffness each node got in the last analysis.

The forces in the springs are reactions. A slab takes ks only; a column base takes springs only (it has no footprint).

**Piles.** A footing carried by piles rests on its piles' axial springs. Each pile's spring comes from what its type (or the pile itself) says under **Soil** (Structure types → Piles): the geotechnical study's **soil stiffness k** taken in series with its body, 1/k = 1/(E·A/L) + 1/k soil; a **static load test**'s Q/s as it is, the body's shortening already in the settlement (SR EN 1997-1 7.6.4, NP 123 ch. 7); or, when nothing is given, k = E·A/L, its body alone with the soil taken as rigid (the stiffest bound). The run's notes say how many piles took each: the study's soil stiffness, a load test, or E·A/L alone, and each pile's figures. A group under a rigid cap gives kz = Σk and Σk·d² against turning about the group's centroid (Poulos & Davis 1980, Bowles §18); ux, uy and the turn about z stay held. One pile or a single row gives no stiffness against turning across it, so those turns stay held, and the run's notes say so. Springs given on the footing replace its piles'. A pile under no footing is a support of its own, its head pinned or fixed as its type's **Head in the footing** says, on its axial spring; select it to give it springs of its own.

![A footing's Analysis support](shots/analysis-support.webp)

A bar's **Analysis** section has **Acts in**: **Both ways**, **Tension only** (a brace of a cross, a tie) or **Compression only** (a strut). A one-way bar that would work the other way is taken out of that combination, and the Stability table names the **slack members** and the **lifted supports** of each. The cases stay linear, with every member in and every support seated; so does the modal analysis. Each change is one undo step.

## End releases

Select a column, beam or member: its properties have an **Analysis** section with the **Start (i)** and **End (j)** releases.

![A beam's Analysis section](shots/analysis-bar.webp)

- **Default**: what the connection says (a cleat, a gusset or a fly brace pins the member), a timber roof member pinned about its strong axis, any other bar fixed.
- **Fixed**: the end carries moments. **Pinned**: it turns freely about both bending axes.
- **Custom**: six tick boxes, one for each freedom (displacement along the bar, along each shear axis, torsion, rotation about each bending axis); a ticked freedom is released.

A change is one undo step.

## When the model changes

Results are worked out from the model as it is, never saved. When you change the model, the diagrams go off the view and the card says so:

![The card after a change](shots/analysis-pick.webp)

**Run again** analyses the new model.

## A mechanism

If the structure can move without resistance (too many releases, or a part that nothing holds), the analysis stops and says where:

![A mechanism](shots/analysis-mechanism.webp)

It names the node, the freedom and the bars concerned; **Select the elements involved** selects them so you can fix them, usually by fixing an end or adding a support.
