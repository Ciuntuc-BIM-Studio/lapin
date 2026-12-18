# National packs (Sweden first): plan

Asked on 25.11.2026 in forum topic 261 (Slawomir: automating the design of houses to Swedish building standards; the same topic asked for Swedish, now added, and for a SpaceMouse, see docs/plan-3d-mouse.md).

**Order: 5 of 6** (angle lock, structural usage, level datums, leaning walls, national packs, 3D mouse). Stages N0 and N1 first; N2–N7 follow their own order.
**Status: N0 and N1 done (25.11.2026, branch `feat/national-packs-n1`, decision 869); N2 and N3 done (25.11.2026, branch `feat/national-packs-n2-n3`, decision 869); N4–N7 proposed. 30.11.2026 (decision 929, GitHub #161 India and #170 Thailand): the user decided Lapin's built-in values become a country-neutral base with Romania an optional pack; stages P1–P9 in the section "A country-neutral base" at the end; the user answered its three questions the same day (Romanian interface proposes Romania, no stair limits in the base, P3 before P7).** **07.12.2026 (decisions 1380–1383): P1 (notation in a pack), P3 (stacked packs) and P4 (listed combinations) done, with the contributors' template (P5 in part); see "How to author a pack now" at the end. P2, P6–P9 and the `collection` kind still proposed.**

N1 as built: the section `loads` (`Lapin.Analysis/LoadRuleSection.cs`) holds `sets` (each: `label`, `gammaGSup`, `gammaGInf`, `gammaQ`, `expression`, `xi`, `psi` by category, `snowPsi` zones `{from: s0,k, psi}`, `safetyClasses` `{class: γd}`) and `imposed` (qk by category); a project picks `set` and `safetyClass` with `analysis.setCombinationOptions`; γd multiplies the unfavourable ULS actions. A pack also carries `country`, `edition`, `language`, `sources`. The store schema needed no change.

N2 as built: the section `climate` (`Lapin.Analysis/ClimateRuleSection.cs`) holds `regionLabel` (Kommun, County) and `regions` (each `name`, `sk`, `vb0` or `qb`, `note`; at most 500); qb = ½ · 1.25 kg/m³ · vb,0². `analysis.setClimate {region}` fills s0,k and qb from the region, keeping Ce, Ct, the terrain and the importance factors, and stores `climate.region`, named while the values are still the region's. Loads → Snow and wind shows "Pick from the pack's list" when the pack lists regions. Lapin's pack lists none.

N3 as built: the section `accessibility` (`Lapin.Architecture/AccessibilityRuleSection.cs`) holds `doorClearWidth`, `corridorWidth`, `turningDiameter` (each null: not checked), `checkRamps` (against the stairs' set `ramp`: its `maxSlope` and `minWidth`), `corridorFunctions` (default Circulation) and `turningFunctions` (default living, bedroom, kitchen, bath, WC, circulation). Its check: a door's clear width (`Joinery.ClearOpening`), a corridor's least width at its narrowest to its finishes (`RoomWidths.Least`: from points along every wall of 0.3 m or more straight across), the largest circle a room holds (`RoomWidths.LargestCircle`, polylabel), a ramp's slope and width. Lapin's pack checks nothing, so no project changes and no upgrade is needed.

## What exists today

- **Rule packs.** `engine/src/Platform/Lapin.Platform/RulePacks.cs`: modules register an `IRuleSection` (key, default, `Check`) and an `IRuleCheck`. Four sections: stairs (`Architecture/Stairs/StairRuleSection.cs`), rebar, roofs, bolts. The built-in pack is `builtin:rules:ro`, "Romania (indicative)", read only. Users duplicate it, edit it, export it as `.lapinrules` (`lapin-rules` v1) and import it again. Checks list findings and never refuse. Guide: `docs/user/rules.md`.
- **Store.** `docs/plan-extensions.md` §3.1: kind `rules`, `"indicative": true` required, packages Ed25519-signed; submissions by pull request to `lapin-extensions` (`manifest.ts`/`packs.ts`, `tools/lib.mjs`).
- **Loads.** `Lapin.Analysis/CombinationSettings.cs` has two factor sets written in code, `en` and `cr0`: a third country means a code change. The imposed qk can be overridden per project; snow s0,k and wind qb are typed by hand, no maps shipped (`docs/user/loads.md`).
- `Thermal.cs` works out U-values from indicative λ; the standard psets carry `FireRating`, `ThermalTransmittance`, `Compartmentation`. Notation domains with country presets exist (`Notations.cs`, decision 864) but the presets are written in code. `StandardsLibrary` reads `.lapinstandards`. A Swedish interface exists (`ui/src/i18n/sv.ts`).

## Options for the mechanism

- **A (chosen).** Add sections to `.lapinrules` (loads, climate, accessibility, fire, energy) plus metadata (`country`, `edition`, `sources`, `language`): reuses the dialog, export, import, store kind, signing and checks.
- B. A new bundle kind (zip of rules, standards, types, notations): richer, but a new format, installer and CI rules. Later only if A proves too narrow.
- C. A script per country: code, not reviewable data, not editable in the dialog. Rejected.

## Stages

| Stage | Content | Effort |
|---|---|---|
| N0 | Docs only: a guide section "A pack for your country" (duplicate, edit, export, submit to the store as kind `rules`, licence CC0 or CC-BY-4.0, `languages: ["sv"]`). A Swedish user can already do this today for stairs, ramps, rebar, roofs and bolts | S |
| N1 | Loads as data (engine, Opus): a `loads` section (factor sets γG,sup, γG,inf, γQ, the expression, ξ, ψ per category, ψ by snow zone; the imposed qk table; a **γd per safety class**, new in the combinations, needed because EKS puts safety classes 1–3 on the load side). EN and CR 0 become built-in data with the same output (a golden test), so no upgrade; `CombinationSettings` reads the factor set from the pack in use | M |
| N2 | Climate: a `climate` section with a list of regions (for Sweden, the kommun) giving sk and vb,0; Loads → Snow and wind gains "Pick from the pack's list"; typing stays | M |
| N3 | Accessibility: least door clear width (from JoineryData), least corridor width, steepest ramp (the stair set `ramp`), turning circle; checks on doors, ramps, rooms | M |
| N4 | Fire: the offered `FireRating` classes as a pick list (EI/REI 30/60…) and the building class (Br0–Br3); check: an element with `Compartmentation` = true whose rating is below the requirement | M |
| N5 | Energy: U-limits per element category checked against `Thermal.Of` (envelope Umedel later, L) | M |
| N6 | Notation presets from a pack (data, not only code): for Sweden the decimal comma, a level sign, the rebar style `Ø12 s200`; expose `rules.section` and the check in the command catalogue for Python and graphs. **Done**: the `notation` section in packs (P1, decision 1381), its texts and preset typed per domain in Manage → Rules → Notation (decision PLACEHOLDER-NOTATION); `rules.check`, `rules.effective` and `rules.update {section}` are in the catalogue. Not built: a decimal comma (no number-format domain yet) | S |
| N7 | The Swedish pack itself, to `lapin-extensions` by pull request: written by the Swedish user, or prefilled by us only from Boverket's free texts; Claude reviews, the user approves | S |

A first Swedish pack holds: stair and ramp limits from BBR, door and corridor widths, safety-class γd and ψ from EKS, sk and vb,0 per kommun, the fire classes offered, U-limits per element category. **Out of scope:** primary energy (EP), daylight, acoustics, fire design, Swedish capacity-side factors (γM), seismic, permit forms, map polygons.

## Legal notes (to confirm with the user's own advice)

- Swedish authority regulations (Boverket's BBR and EKS) are generally not protected by copyright (Upphovsrättslagen §9).
- The SS-EN Eurocodes and SS 91 42 21 (accessibility) are SIS-copyrighted: never copy their text or tables.
- Single values typed by users are facts; bulk-extracting a whole table can infringe the EU database right, so packs stay small and their sources are named.
- Every pack is marked indicative ("check against the edition in force"); norms and prices are the user's own (CLAUDE.md).
- Boverket is moving from BBR/EKS to new regulations with a transition period: a pack names its edition.

## Tests first

Each section's `Check` refuses bad values and fills missing ones from the defaults; golden `CombinationTests` (EN and CR 0 as data give exactly today's results); a Swedish example (6.10a/b with γd); the checks' findings; `.lapinrules` round trip; manifest validation identical in `manifest.ts` and `lib.mjs`; vitest for the new tabs.

## Guide and i18n

`docs/user/rules.md` and `loads.md` (EN and RO); a scene in `scripts/user-docs/scenes.mjs` for every new tab; strings in all languages of `ui/src/i18n`.

## The user's answers (25.11.2026)

The user accepted every recommendation:

1. Extend `.lapinrules` (not a new bundle kind). **Yes.**
2. The Swedish user enters the Swedish values; we provide the structure and at most values from Boverket's free texts, marked indicative. **Yes.**
3. Add the γd safety class to the combinations now, in N1. **Yes.**
4. Zones by a kommun list now; map polygons later if at all (open boundary data, its licence checked). **Yes.**
5. Energy: U-limits only; Umedel later; EP out of scope. **Yes.**

## A country-neutral base, Romania an optional pack (decision 929, 30.11.2026)

Asked on GitHub #161 (India, IS 456 / IS 875 / NBC, "take only what you need") and #170 (Thailand, SR24/SD40, RB/DB notation, WSD/USD). Analysis: `docs/plan-backlog-2026-11-30.md` (round C). **The user decided (30.11.2026): Lapin's built-in values become a country-neutral base; Romania becomes an optional pack, like India, Thailand or Sweden.** Status: proposed; nothing built.

### What "country-neutral" means

The base holds only what no single country owns: **EN recommended values without a national annex** (EN 1990 factors 1.35/1.0/1.5 and the ψ table, EN 1992-1-1 mandrel 4Ø/7Ø, hook tails, the EN 1991 imposed qk), the B500B/B500C steels of EN 10080, ISO 128 drawing conventions, metric units, the `{count}Ø{d}` notation Lapin has always written. Romanian values (CR 0-2012, the `PC52`, `OB37`, `BST 500S` steels, the Romanian stair limits, the MN75 levels datum, Romanian practice notes) move into the pack **`ro`**. The base's name changes from "Romania (indicative)" to "Lapin base (EN recommended values, indicative)".

### What changes for a project

- **A new project** starts on the base, or on a country chosen at start (the start screen's new-project dialog and the project template get a "Country standards" list: Base, Romania, and installed packs). The interface language proposes a default (Romanian interface → Romania) but never chooses silently: the list shows what will be used.
- **An existing project keeps Romanian values**: an `IProjectUpgrade` (`RulePackBaseUpgrade`, marker `rulesBaseRev` on the IfcProject, a new project has it from the start) sets `rulePack` to the built-in `ro` pack on every project that has no pack of its own (the ones that today fall back to `builtin:rules:ro`). The id **`builtin:rules:ro` is kept for the Romanian pack**, so a project naming it keeps working with no change; the base gets the new id `builtin:rules:base`. A project with its own pack (a duplicate of Lapin's) keeps it; the values it already holds are copies, so nothing moves. Golden test: every existing test project opens with the same stairs, rebar, loads and notation output before and after.
- Where today's built-in values are already EN (most of them), the base and `ro` agree; the differences are listed in the `ro` inventory below.

### Stacked packs per project (P3)

`rulePack` becomes an ordered list `rulePacks: [base, country parts…, office, project edits]` (a string stays valid: a list of one). Each section, and each value inside a section, is read from the topmost pack that has it, then the next, down to the base (`Check` already fills missing values from defaults, so this generalises it). Manage → Rules shows, beside each value, the pack it comes from, and the stack with up/down and remove. A project's own edits go into a project pack on top, never into an installed one. This is what "take only what you need" means: an Indian user stacks `in-loads` and `in-rebar` without `in-stairs`.

### Store: kinds, tags, collections (P5)

- A national part is a `rules` extension (sections) or a `standards` extension (`.lapinstandards`: line types, text and dimension styles, layers, material hatches), as today; `indicative: true` stays required for `rules`.
- **Country tag first**: manifests carry `country: "in"` (ISO 3166-1 alpha-2) and the tag `country-in`; the store gets a country filter. No schema change.
- **A `collection` kind later** (S–M, in `manifest.ts` and `lapin-extensions/tools/lib.mjs`, same validation in both): a manifest listing part ids (`parts: [{id, default: true|false}]`), installed with checkboxes, stacked in the listed order. Built only when the tag proves too thin.

### What a pack holds beyond today's sections

- **Notation presets in a pack** (P1 = N6): a `notation` section `{domain: {key: template}}` (domains `rebar`, `levels`, …, decision 864), applied as a preset under the project's own values. Today the presets `ro`, `uk`, `us`, `cc` are written in `RebarNotation.cs`; they stay the built-in presets with the same output.
- **The symbol by steel** (P2): the rules' `steels` accept objects `{name, symbol?, fyk?, ductility?}` beside plain strings (a string stays valid), so `SR24 → RB`, `SD40 → DB` and `4-DB16` work with no formula; the diameter template also gets a `steel` token for `{= …}` users.
- **Load combinations as an explicit list** (P4): a `loads` set may give `combinations: [{name, kind: ULS|SLS, factors: {G: 1.5, Q: 1.5}}, {name, factors: {G: 1.2, Q: 1.2, W: 1.2}}…]` instead of the EN expression; IS 456 Table 18 and Thai WSD/USD are lists. Golden `CombinationTests` keep EN and CR 0 identical.
- **fyk linked to a steel** (P6): with P2's `fyk`, the concrete design takes fyk from the bar's steel when the project says so (`DesignSettings.fykFrom: "steel" | "setting"`, default `setting`, today's 500 MPa unchanged).

### Stages (engine work in order, S ≤ 1 day, M a few days)

| Stage | Content | Effort |
|---|---|---|
| P1 | N6: notation presets in a pack (`notation` section), the built-in presets as data with the same output (golden). **Done 07.12.2026 (1381)**: the built-in presets stay in code, a pack's notation sits under the project's | S |
| P2 | Steels as objects (`symbol`, `fyk`, `ductility`), the symbol by steel in labels and schedules; `steel` token. **Done 07.12.2026 (1384)** in labels; the schedule's heading keeps the notation's symbol. The diameter template's `steel` token for `{= …}` users: **done 18.12.2026 (PLACEHOLDER-NOTATION)** | S |
| P3 | Stacked packs per project (`rulePacks` list, value-level fallback, source shown in Manage → Rules). **Done 07.12.2026 (1380)** | M |
| P4 | Explicit load combinations in `loads` sets. **Done 07.12.2026 (1382)** | M |
| P5 | Store: `country-xx` tag and filter; the `examples/national-pack/` template in `lapin-extensions` (manifest + a `.lapinrules` with every section empty and commented). **In part 07.12.2026 (1383)**: the template is in lapin-pro's `docs/examples/national-pack/` (JSON has no comments: example values marked as such), validated by `lapin-extensions/tools/lib.mjs`; the tag is used, the store's country filter is not built | S |
| P6 | fyk from the bar's steel (opt-in). **Done 07.12.2026 (1385)**: `fykFrom: steel` takes the project's bar steel's fyk | M |
| P7 | **The split**: `builtin:rules:base` (neutral) and `builtin:rules:ro` (Romania) as two built-in packs, `RulePackBaseUpgrade`, the country list on a new project; golden tests over the test projects | M |
| P8 | Romanian content moved into `ro` beyond rules (notation preset `ro`, MN75, Romanian hatches set if any differs from ISO, indicative prices in `cost`), each item checked against the inventory | S–M |
| P9 | The `ro` pack also published in the store as `ro.lapinbim.rules-ro` (so a stack can take it), and the Indian and Thai packs from their contributors (N7-like) | S |

P1–P2 first (one branch, #170 phase 1). P7 waits for P3, because the split is cleanest when a project is a stack (`[base, ro]`).

### What moves into the `ro` pack (inventory to confirm in P7)

| Item | Where today | In base | In `ro` |
|---|---|---|---|
| Load factor set CR 0-2012 | `CombinationSettings.Cr0Set` | — | yes (EN stays in base) |
| Steels PC52, OB37, BST 500S | `RebarShapes.Steels` | B500B, B500C | all five, default B500C |
| Stair, ramp limits | `StairRules.Residential/Public/Entrance/Ramp` | **none** (decided 30.11.2026; see "Stairs without limits") | today's values |
| Imposed qk | `Categories.All` | EN 1991-1-1 recommended | Romanian annex values where they differ |
| Rebar notation preset `ro` | `RebarNotation.cs` | `{count}Ø{d}` (same text) | `ro` preset |
| Levels datum MN75 | levels domain (decision 867) | none | MN75 |
| Roof least pitches, bolt grades | `RoofRuleSection`, `BoltRuleSection` | today's (manufacturer/EN values) | same unless Romanian-specific |
| Climate regions, accessibility | `climate`, `accessibility` | none (as today) | Romanian zones later, if sourced |

### Contribution workflow and licences

As for Sweden: the country's user enters the values; Lapin supplies the structure, the template (P5) and the review. Duplicate a pack in Manage → Rules, edit, export `.lapinrules`, open a pull request to `lapin-extensions` with a manifest naming `country`, `edition`, `language`, `sources` and `indicative: true`; the pack's licence CC0-1.0 or CC-BY-4.0; Claude reviews, the user approves, `tools/publish.mjs` signs. Licence rules: **values only** (single values typed with their source named are facts), never the standards' text or tables copied whole (BIS for IS codes and the NBC, TISI and EIT for Thai standards, SIS for Swedish SS-EN, ASRO for SR EN); government regulations (Boverket, Royal Gazette, MoHUA guidelines, Romanian ministerial orders) are cited with their edition; profile tables are never shipped, users import a producer's table they are licensed to use; every pack and the base say **indicative** ("check against the edition in force").

### Risks for current users

- A Romanian user starting a **new** project on the base gets EN factors and the reduced steel list: mitigated by the country list at creation and a Romanian interface proposing Romania.
- Scripts, graphs and MCP clients that read `rulePack` as a string: kept valid (string = list of one); `rules.active` still returns the top pack's id.
- Projects sent to someone on an older build: an older build reads `rulePack` and ignores `rulePacks`; P3 writes both (the top pack in `rulePack`) until older builds age out.
- The `cr0` set name stays readable in projects that chose it; it simply comes from `ro` now. Golden tests guard every output.
- Guide pages (`docs/user/rules.md`, `loads.md`, `rebar.md`, EN and RO) and Ask Lapin answers that say "Lapin's rules are Romanian" change at P7.

### The user's answers (30.11.2026)

- Q1. **A Romanian interface proposes Romania** for a new project (preselected in the "Country standards" list, which still shows it; any other language proposes the base).
- Q2. **No stair limits in the country-neutral base**: the `ro` pack brings today's limits.
- Q3. **P3 before P7**: the split is made on stacked packs (`[base, ro]`).

### Stairs without limits (the base, after P7)

**What changes for users who are not on `ro`.** Today every project, in any language, checks stairs against the Romanian limits (STAS 2965, NP 063, P118: riser 15–18 cm, tread 26–32 cm, 2h + b 60–64 cm, least width 0.90 m, at most 18 risers, headroom 2.00 m for `residential`; `StairRules`, `StairSpec.cs:20–28`). After P7 a **new** project on the base has no limits: the stair's checks show no failures, the health list says nothing about risers or headroom, the accessibility check of ramps (N3 `checkRamps`, which reads the `ramp` set's `maxSlope` and `minWidth`) is off. Existing projects keep `ro` by the upgrade, so nothing changes in them; a project made with a Romanian interface gets `ro` as proposed. This is a visible change for users elsewhere who relied on the warnings without knowing they were Romanian; the release notes and the guide (`docs/user/stairs.md`, `rules.md`, EN and RO) say so in one sentence, with "add your country's pack or type your own limits in Manage → Rules".

**What the stair tool does without limits.** The solver needs **targets** to size a stair, not limits: it takes the number of risers from the height and `riserTarget` and the tread from `treadTarget` or the step rule's middle (`StairSolver.cs:111–118`, `StairRules.TreadFor`). So the rules are split in two kinds:

- **Design defaults** (kept in the base, not checked): `riserTarget` 0.17, `treadTarget` 0.28, the step rule's middle 0.62 for `TreadFor` (Blondel's 2h + b ≈ 0.63, a design habit common to every country, not a limit), `minRisers` 1 (a single step allowed), `aimTread`. They are what a new stair is drawn with, so a stair drawn on the base looks as it does today.
- **Limits** (none in the base): `riserMin/Max`, `treadMin/Max`, `stepMin/Max`, `minWidth`, `maxRisers`, `headroom`, `maxSlope` become **nullable**; null = not checked. In `StairRules` the fields become `double?`/`int?` (a stored number stays valid, so no project changes meaning); `StairRuleSection.Read` accepts null and an absent key keeps the pack below's value (P3's fallback).
- The solver with null limits: no `RiserMax` cap (the count is `round(height / riserTarget)`, at least `minRisers`, at most `StairSolver.MaxRisers` = 400, the physical guard that stays); the tread within the field's physical range (0.10–0.60 m) only; no split into flights forced by `maxRisers` (a landing is the user's, as now when drawn). Ramps: the slope is what the user draws; no `maxSlope` check.
- The checks list (`StairSolver` checks, the configurator's check rows): a row whose bound is null is shown as "no limit" in grey, never as passed or failed; the health list gives nothing for it. The configurator shows, above the rows, "No limits in this project's rules (Manage → Rules, or add your country's pack)".
- `architecture.stairRules {set}` returns the nulls; `StairTypesDialog` shows an empty limit field as "—" and lets the user type one (stored in the type, and offered for the project pack by Apply).
- `applyStairRules` and the out-of-step check compare nulls as values (a type with Romanian numbers on a base project is reported as differing from the project's rules, which it does).

**Tests first** (in P7): a new project on the base draws a 2.80 m storey stair with 16 risers of 0.175 and treads of 0.28 (the same as today) and reports no failed checks even with a 0.20 riser typed; the same project with `ro` stacked fails that riser; an existing test project opens with `ro` and identical stair output (golden); a stored number in a type reads back unchanged; `checkRamps` is silent on the base and fires on `ro`.

## How to author a pack now (07.12.2026, decisions 1380–1383)

What was built for #161 and #170, and the path a contributor follows. Lapin ships the structure, never a country's values.

**Stacks (P3, 1380).** The project keeps `rulePacks` (ids, bottom to top) beside `rulePack` (the top one, what older builds read; one pack: `rulePack` alone, as before, so no upgrade). `RulePacks.RawSection` merges the stack: objects key by key, lists and numbers whole, an explicit null overrides; every module reads through it, so each section's `Check` completes what no pack gives with Lapin's values. Packs now store their sections as given (checked, not completed), so a part holds only what it changes; packs saved before keep their full copies. `rules.setStack {ids}`, `rules.effective` (`from`: each dotted path → pack id), `rules.list.stack`, `rules.get.own`. If an older build changes `rulePack` to another pack, the stack becomes that pack alone.

**Notation in a pack (P1, 1381).** Section `notation`: `{domain: {preset?, values?: {key: text}}}`, the project's own shape. Order: Lapin's default → the packs' preset and texts → the project's preset → the project's own texts. Texts a domain cannot read are left out and reported by the rules' check. `notation.describe` gives each key's `from`; `rules.notationFromProject {id}` copies the project's notation into a pack. Domains today: `rebar` (symbol, count, diameter, step, length, steel, schedule headings) and `levels`. Dimension and text styles and line types are drawing standards (`.lapinstandards`, store kind `standards`), not rules.

**Listed combinations (P4, 1382).** In a `loads` set: `combinations: [{name, kind?, factors: {G?, Q?, S?, W?}}]`, kind `uls` (default), `sls-characteristic`, `sls-frequent` or `sls-quasi`; factors 0–3; at most 40. With a list the ULS combinations are the list's (`uls/list/<n>`, one per snow or wind alternative), the EN expression, uplift and γd are not used; without SLS lines the SLS ones still come from ψ. Seismic combinations stay the project's own. WSD design checks do not exist: a WSD list gives combinations only.

**Contributor's path.**

1. Start from `docs/examples/national-pack/example-part.lapinrules` (or Manage → Rules → Duplicate). Keep only the sections your part changes; replace every value with one you read from the edition in force; name the edition and sources; keep `"indicative": true`.
2. Check it in Lapin: Manage → Rules → Import…, Stack on top, Where each value comes from, Check the project (the notation's findings say what a domain cannot read). For notation, set it in the Notation blocks (Rebar settings, Levels) and use Take the project's notation, then Export….
3. Copy `docs/examples/national-pack/manifest.json` into `lapin-extensions/extensions/<id>/`, fill it in (kind `rules`, `indicative: true`, licence CC0-1.0 or CC-BY-4.0, tag `country-xx`, `languages`), and open a pull request with the `.lapinrules`; `node tools/validate.mjs` must pass. One part per package (`in-loads`, `in-stairs`, `th-rebar-notation`…), so users take only what they need.
4. Never copy a standard's text or tables; single values with their source named.

**Still to build:** P7–P9 (the base split, the `ro` pack), the store's country filter and the `collection` kind.

### Steels with their own symbol and fyk (P2, P6; 07.12.2026, decisions 1384–1385)

- **In a pack.** The `rebar` section's `steels` may hold objects beside names: `{name, symbol?, fyk?, ductility?}` (symbol at most 8 characters, no tokens; fyk in MPa, 100–1000; ductility a short text, for the record). Checked, they read back as the names in `steels` and the rest in `steelInfo: {name: {symbol, fyk, ductility}}`, which a pack may also give directly (an office pack over a country's may give only `steelInfo`). A pack of names only has no `steelInfo`, so Lapin's pack and every pack before read as they did. `Lapin.Platform.ReinforcingSteels` reads it from the model alone (the analysis has no reference to the rebar module).
- **The symbol by steel.** A bar's label takes its steel's symbol in the notation's diameter template (`{symbol}{d}`), over the notation's own symbol (the steel's is what tells plain and deformed bars apart), so `4-RB9` and `4-DB16` sit in one project; a steel without a symbol keeps the notation's. Every label kind goes through it (bars, runs, distributions, type stirrups, column bars). The bar bending schedule's diameter heading keeps the notation's symbol.
- **fyk from the steel.** `analysis.setDesign {fykFrom: "steel" | "setting"}` (default `setting`: the project's fyk, 500 MPa as before). With `steel`, the concrete checks (Eurocode and ACI 318) take the fyk of the steel the project's bars take (Rebar settings, else the rules' default steel): the pack's, else Lapin's for its own steels (B500 500, PC52 345, OB37 235, the values the piles' anchorage always used, now in one place); a steel with no fyk known leaves the project's, and the run's notes say which. Per-bar fyk in a check is not possible yet: the design sizes reinforcement for a member, not for the bars drawn.
- No project changes and no upgrade: without a pack that says these, labels and checks are as before (golden tests).

