# DWG import and export: feasibility

Asked on 01.12.2026: could Lapin import and export DWG? This page sets out the facts, the options and a recommendation. Nothing is decided yet; the decision number is given when the user chooses.

What exists today:

- DXF 2D import (`docs/dxf-import.md`). Text DXF is read by `Lapin.Drawing/Import/DxfReader.cs` into a `DxfDocument`, and placed by `Lapin.Drafting/Cad/DxfImport.cs`.
- DXF R2000 export of views and sheets (`Lapin.Drawing/Export/DxfWriter.cs`).
- A DWG file is refused by `DxfReader.Kind` (the `AC10nn` signature) with "Save it as DXF".

How to read the sources below: **[v]** means checked in the cited source on 01.12.2026; **[u]** means not verified (from search summaries, memory or inference).

## 1. Legal and licence

**The ODA specification.**

- *Open Design Specification for .dwg files*, version 5.4.1 [v], is a free PDF on the ODA's guest downloads: <https://opendesign.com/files/guestdownloads/OpenDesign_Specification_for_.dwg_files.pdf>. It is linked from <https://www.opendesign.com/guestfiles.md>, with no sign-up asked.
- Its notice reads "Copyright © 1998-2026 Open Design Alliance, Inc. All rights reserved", "furnished for informational use only", "as is" [v]. It grants **no licence** and states no restriction on implementing the format. Chapters 2–8 cover R13–R2018, and chapter 29 covers proxy entity graphics [v].
- What this means for Lapin [u, not legal advice]:
  - Copyright protects the text and its code listings, not the format's facts. So Lapin's code is written from the described layout, and the C snippets (CRC, decompression, Reed-Solomon) are never pasted.
  - LibreDWG has worked from the same specification since its start ([librearts 2012](https://librearts.org/2012/01/whats-up-with-dwg-adoption-in-free-software/)) [u].
  - **Patents:** a search found no patent claimed on the DWG format, and no litigation over one [u: not searched in patent databases].

**The "DWG" name.**

- The USPTO refused to register DWG for Autodesk as descriptive (2011). The TTAB affirmed in 2013, and *Autodesk v. Lee* (E.D. Va., 30.10.2014) affirmed again: "Autodesk has not adequately demonstrated consumer perception that DWG, standing alone, signifies an Autodesk product" ([TTABlog](https://thettablog.blogspot.com/2014/11/ed-va-affirms-ttab-dwg-lacks-acquired.html)) [v on the blog; primary opinion not read].
- In the ODA settlement of 09.04.2010, Autodesk "does not preclude ODA from developing interoperable software" and allows the `.dwg` extension ([RTTNews](https://www.rttnews.com/1265276/autodesk-agrees-to-settle-dwg-trademark-disputes-with-open-design-alliance-update.aspx)) [v].
- In the SolidWorks case, by contrast, the parties stipulated that DWG is Autodesk's mark ([.dwg on Wikipedia](https://en.wikipedia.org/wiki/.dwg)) [u].
- Rule for Lapin: use "DWG" only to name the file type ("Import DWG", "opens .dwg files"). Never use "TrustedDWG", Autodesk's logos or any hint of endorsement. Keep the ODA's own footnote style: "DWG is the native format of AutoCAD®, a trademark of Autodesk, Inc.".

**Libraries and tools.**

| | Licence | DWG | Usable by Lapin? |
|---|---|---|---|
| **ODA Drawings SDK** (formerly Teigha) | Commercial membership: $3,000 the first year with redistribution "Limited (up to 100 copies)", $7,500 unlimited, $37,500 with source ([ODA membership](https://www.opendesign.com/oda-membership.md)) [v] | Full | **No.** A closed native C++ library: it cannot be in an MIT repo, it caps a free download at 100 copies, and it does not fit the browser build. |
| **LibreDWG** | GPL-3.0-or-later ([GitHub](https://github.com/LibreDWG/libredwg)) [v] | Reads all versions; the README says it writes all of them too [v] | **No.** Copyleft fails `check:licenses`, and its code may not even be read as a model for Lapin's. It is fine as a *dev-only* validator (`dwgread`), never shipped. |
| **libdxfrw** (LibreCAD) | GPL-2.0-or-later ([SourceForge](https://sourceforge.net/p/libdxfrw/)) [u] | Reads R14–2015, described as "rudimentary" [u] | No, for the same reason. |
| **ACadSharp** (C#) | **MIT**, © 2021 Albert Domenech ([LICENSE](https://github.com/DomCR/ACadSharp)) [v] | Reads and writes AC1014–AC1032 by its README's table [v]. NuGet 3.8.35 of 28.10.2026, net8/net10, no dependencies on net8+ ([NuGet](https://www.nuget.org/packages/ACadSharp)) [v] | **Licence-wise yes.** Managed code, so it would also run in the browser. But it breaks the house rule "exchange formats … with no dependency" (see §6). |
| **libopencad** (GDAL's CAD driver) | Planned as X/MIT ([GSoC 2016](https://wiki.osgeo.org/wiki/GDALDWG_SoC_2016)) [u: the licence file was not read] | R2000 only, read [u] | A small C++ reference at most. |
| **ezdxf** (Python) | MIT [u] | None of its own: its `odafc` add-on runs an installed ODA File Converter ([docs](https://ezdxf.readthedocs.io/en/stable/addons/odafc.html)) [v] | No. |

**ODA File Converter.** It is a free download for Windows, macOS and Linux ([ODA](https://www.opendesign.com/guestfiles/oda_file_converter.md)) [v].

- The ODA says of it and the ODA Viewer: "if you are not an ODA member, you can use them for **non-commercial applications only**", and "We do not distribute ODA File Converter" ([ODA FAQ](https://www.opendesign.com/node/3218)) [v].
- So Lapin may not bundle it.
- Recommending it to architects for paid work is also doubtful. The help pages must say so plainly, not present it as the free answer.
- Free routes for commercial users [u]:
  - LibreCAD (GPL app, any use) opens DWG and saves DXF.
  - Autodesk DWG TrueView (Windows) has DWG Convert. Whether it outputs DXF is contradictory in Autodesk's own pages ([help](https://help.autodesk.com/cloudhelp/2024/ENU/DWGTrueView/files/GUID-3B781BF9-BE26-4E33-854E-BE5C6BCF8243.htm) vs [solutions page](https://www.autodesk.com/solutions/dwg)).

## 2. Technical scope by version

From the specification's chapters [v unless marked]:

| Version | Container | Notes |
|---|---|---|
| R13/R14 (AC1012/1014) | Plain sections: header, classes, object map (`AcDb:Handles`), objects | Bit-level coding (B, BS, BL, BD, MC, MS, handle refs, 8-bit CRC with seed and XOR) |
| **R2000 (AC1015)** | Same as R14, plus a second file header | The simplest target. It is the version Lapin already writes as DXF. |
| **R2004 (AC1018)** | Paged: a file header XOR-"encrypted" with a fixed sequence (given in the spec), a page map, a section map, an LZ77-variant compression, 32-bit CRC | The data pages can carry encryption flags (security flags 0x0001/0x0002); password-protected files stay unreadable. |
| R2007 (AC1021) | Its own pages: Reed-Solomon (255,239) coding, different compression, UTF-16 strings, separate data, string and handle streams | The hardest container, and the rarest in practice [u] |
| **R2010/2013/2018 (AC1024/1027/1032)** | "File header, page map, section map, compression are the same as in R2004", with the bit coding of R2007 and a new object-type encoding. R2013 adds `AcDb:AcDsPrototype_1b` (ACIS data). R2018 is "structurally identical" to 2013. | AC1032 is still the format of AutoCAD 2026 and 2027 ([Arkance](https://ukcommunity.arkance.world/hc/en-us/articles/34449643190802-AutoCAD-2027-What-s-New), [Autodesk dev blog](https://blog.autodesk.io/autocad-2027-interoperability-for-customization/)) [u: secondary sources], so **AC1032 is most of what arrives today**. |

**What a reader needs.**

- The container: header, page map, section map, decompression, the R2007 Reed-Solomon coding.
- A bit reader for every coded type.
- The header variables, of which Lapin needs only `$INSUNITS`, the codepage and the control-object handles.
- The classes section, which maps custom type numbers (≥ 500) to names such as LWPOLYLINE, HATCH, MESH, IMAGE and the AEC objects.
- The object map: handle → offset.
- Object parsing with the common entity data: layer handle, colour (CMC, and true colour from R2004), linetype, owner.
- The tables reached through handles: LAYER, LTYPE, STYLE, BLOCK_HEADER, BLOCK/ENDBLK.
- Model space told from paper space by the owner block record.

**Entity coverage**, mapped onto what `DxfImport` uses today:

- **Must have:** LINE, LWPOLYLINE, POLYLINE_2D with its VERTEX, CIRCLE, ARC, TEXT, MTEXT (same `\P \f` codes as DXF), INSERT and MINSERT with ATTRIB, block definitions, HATCH (with the pattern lines), DIMENSION (all kinds, with their anonymous `*D` block), ELLIPSE, SPLINE, SOLID/TRACE, LEADER.
- **Later:** 3DFACE, POLYLINE_MESH and PFACE, MESH (the DXF importer skips them too), proxy entity graphics (spec ch. 29). Proxy graphics is the only way to show AutoCAD Architecture and Civil 3D objects without their object enablers.
- **Opaque:** ACIS solids, regions and bodies (3DSOLID, REGION, BODY: SAT/SAB data, and from R2013 in `AcDsPrototype_1b`) cannot be read without an ACIS kernel. They are counted and left out, as the DXF importer does.

## 3. Import and export

**Import plugs in below `DxfDocument`.** `DxfReader` returns plain records (`DxfLine`, `DxfPolyline`, `DxfText`, `DxfHatch`, `DxfInsert`, `DxfDimension`…, `DxfLayer`, `DxfBlock`), and everything above them is format-free.

- A new `Lapin.Drawing/Import/DwgReader.cs` (or its own assembly `Lapin.Dwg`, see §4) returns the **same `DxfDocument`**.
- `DxfReader.Read(byte[])` dispatches to it where `Kind` now refuses a DWG.
- Every caller then gets DWG unchanged:
  - `drafting.importDxf` and `drafting.dxfInfo` (`DxfImport.Read`)
  - the DXF links (`EngineDispatcher`, `link.kind == "dxf"`)
  - `ProfileLibraries`
  - `GeoImportCommands` (Civil)
- Handles stay inside the reader: `DxfDocument` needs names, not handles.
- Around the engine:
  - The UI's file filter and labels ("Import DXF/DWG…") and the i18n strings.
  - The refusal message becomes "This DWG uses a version/feature Lapin cannot read yet".
  - The command catalogue, the user-guide pages (EN/RO) and their scene.

**Export.**

- `DxfWriter` builds text from a template skeleton plus entity pairs, so none of it carries over to a binary writer.
- A valid R2000 DWG needs:
  - the full header-variable block (hundreds of fields, in order)
  - the classes
  - every control object and the required objects: block records for `*Model_Space` and `*Paper_Space`, the named-object dictionary, layouts, plot settings, `ACAD_GROUP`, `ACAD_MLINESTYLE`
  - a consistent handle seed
  - the object map with its CRCs
  - the second header
- AutoCAD is less forgiving of a bad DWG than of a bad DXF, and Autodesk applications flag files not last saved by Autodesk software (TrustedDWG, [Autodesk](https://www.autodesk.com/solutions/dwg)) [u].
- **Checking on a Mac without AutoCAD:**
  - ODA File Converter round trip (its licence is in question for anything but non-commercial use)
  - LibreDWG `dwgread` (dev-only, local)
  - ACadSharp as a dev-only test oracle (cf. the Fragments precedent: an outside library only as a dev check)
  - LibreCAD, FreeCAD (DWG through ODA or LibreDWG) [u]
  - BricsCAD's and AutoCAD for Mac's 30-day trials, for a final manual check [u]
  - None of these proves "AutoCAD opens it without a recovery prompt": only AutoCAD does.
- The gain over DXF R2000 is small: every CAD program that reads DWG reads that DXF too.

## 4. Browser build

- The engine in the browser has no native code, no threads and a 2 GB ceiling (`docs/plan-browser-engine.md`).
- A DWG reader is plain managed code: spans, bit shifts, LZ77, Reed-Solomon over GF(256). No zlib is needed, because DWG's compression is its own. So the reader fits.
- Constraints:
  - Keep it in an assembly of its own, `Lapin.Dwg`, made a **lazy part** like `Lapin.Mesh`. It then runs in Mono's interpreter in the browser; measured lazy parts ran 1.4–2.9× slower (LAS 0.65 → 1.6–1.9 s), so expect seconds for a large DWG.
  - Write the hot loops the way the plan's profile asks: no value-tuple dictionary keys, no LINQ over structs, no delegates per bit.
  - R2004-and-older strings use ANSI codepages: `System.Text.Encoding.CodePages` is already a lazy part (204 KB).
  - The size budget (first load ≤ 20 MB) is not touched if the part is lazy.
- ACadSharp as a dependency would bring a whole DXF/DWG object model (size not measured [u]) beside Lapin's own DXF reader.

## 5. Test material

Lapin cannot ship Autodesk's samples. There are no openly licensed DWG corpora [u: none found].

- **The specification** comes with no sample files [v: none in the PDF].
- **ACadSharp `samples/`** has DWGs for AC1014–AC1032 in an MIT repository ([samples](https://github.com/DomCR/ACadSharp/tree/master/samples)) [v listing]. Their provenance is not stated [u]: use them locally (env var, as `LAPIN_DXF_SAMPLE` is used today), and commit any only after asking the author.
- **LibreDWG `test/test-data`**: a GPL repository with files of mixed origin [u]. Local use only, never committed.
- **Own fixtures**, the safe kind to commit:
  - Lapin's own DXF exports and simple DXF files written for the tests, converted to each DWG version (R2000, 2004, 2007, 2010, 2013, 2018) once, by the user, in a CAD program they are licensed for (a BricsCAD or AutoCAD trial).
  - The DXF beside each DWG is the expected result: the test asserts that `DwgReader` and `DxfReader` give equal `DxfDocument`s. That is the cheapest strong oracle.
- **Real drawings from clients:** local only, through an env var, never committed.

## 6. Options, effort, recommendation

Effort is in person-weeks of focused work by one developer. Calendar time in this repo has usually been shorter.

| Option | Effort | What it gives |
|---|---|---|
| **(a)** Do nothing in code: document the route, and sharpen the refusal message | **S**, 1–2 days | The help page says plainly that ODA File Converter is non-commercial for non-members, and offers LibreCAD (free for any use) or the sender's "Save as DXF". The UI's message links to that page. |
| **(b)** Own read-only DWG import, R2000–R2018, 2D entities, from the ODA specification; no dependency | **L**, 7–10 weeks | Staged below |
| **(c)** (b) plus R2000 DWG export | **L+**, 4–6 more weeks | Small gain over DXF R2000, and hard to verify without AutoCAD |
| **(d)** (b) built on ACadSharp as an optional *store extension*, outside the open core's rule (like Converge IFC, decision 952) | **S–M**, 1–2 weeks | Fast. But it depends on one maintainer's library, the core still says "DWG: no", and the extension must map ACadSharp's model onto `DxfDocument`. |

**Stages of (b)**, each one useful and mergeable on its own:

1. **Spike** (3 days): an AC1032 container with header, page map, section map, decompression and object map; it lists the entity types and counts of a file.
   - *Pass* when the counts equal ACadSharp's (as the dev-only oracle) on 10 real files.
   - If it fails, stop and fall back to (a).
2. **First useful milestone** (2–3 weeks): the R2004 container family (**AC1032, AC1027, AC1024, AC1018**: one container covers four versions and nearly every file sent today) with LAYER/LTYPE, LINE, LWPOLYLINE, CIRCLE, ARC, TEXT, INSERT and blocks, feeding the existing importer. A typical architect's plan opens in a view.
3. Text, dimensions and hatches (2 weeks): MTEXT, HATCH with its pattern lines, DIMENSION through its `*D` block, ATTRIB, ELLIPSE, SPLINE, SOLID, LEADER. This reaches parity with `docs/dxf-import.md`.
4. R2000/R14 (1 week): the plain container, for old archives.
5. R2007 (1.5 weeks): Reed-Solomon, its compression, UTF-16 strings. It comes last because only AutoCAD 2007–2009 saved it by default [u].
6. Hardening on real files, plus the browser part, guide pages and scene (1–2 weeks). Later, if asked: proxy graphics for AEC and Civil 3D objects.

**Recommendation.**

- Do **(a)** now: it is honest and cheap, and it fixes the advice we would otherwise give, which points commercial users at a non-commercial tool.
- Do **(b) stages 1–2** when DWG is asked for again by more than one user. Stage 1 is the gate.
- Never do **(c)**: DXF R2000 already reaches every CAD program, and DWG export cannot be verified without AutoCAD.
- Hold (d) as the fallback if the spike shows the specification costs more than planned. Keep ACadSharp in any case as a dev-only cross-check in tests (MIT; not shipped, so `check:licenses` is not involved).

**Not worth doing if:**

- the spike fails;
- users' DWGs turn out to be mostly AutoCAD Architecture, Civil 3D or Plant objects whose content is custom objects and ACIS, where proxy graphics would be the only result;
- DWG is asked for once, and the sender could just as well save as DXF.

## 7. Risks

- **Specification gaps.** The word "unknown" appears on about 200 lines of the spec [v: counted in its text]. The fields Lapin needs are well documented, and ACadSharp's code (MIT) may be consulted where the spec is wrong. Any adapted code keeps its MIT notice.
- **Files we cannot read:** password-encrypted DWGs, objects that need missing enablers, ACIS. Each one is counted and named in the result, never dropped silently, as the DXF importer does.
- **Upkeep.** AC1032 has been stable since 2018 [u]. A new format from Autodesk would mean a new container chapter, after the ODA updates its specification.
- **Legal reading.** Everything in §1 is an engineering reading of public sources, not legal advice. If DWG becomes a selling point of a paid edition, have it checked.

## Open questions for the user

1. (a) now? And who asked: one user or several, and with what kind of DWG (plain AutoCAD 2D, or AEC/Civil 3D)?
2. If (b) goes ahead, may the stage-1 spike use ACadSharp as a dev-only test oracle?
3. Can the user make the reference DWGs (§5) once in a licensed CAD program?

## Spike results (01.12.2026)

Stage 1 of (b), run on branch `spike/dwg-reader`. **The gate is passed**: on 101 real files of the R2004 family the reader gives the same entity counts per type and per layer, and the same `$INSUNITS`, as ACadSharp, with no file refused and no object left unread.

**What was built.**

- `engine/src/Platform/Lapin.Drawing/Import/Dwg/`, 1 175 lines without blanks and comments (1 384 in all), plain managed C#: no package, no `unsafe`, no `stackalloc`, no reflection, no `Reflection.Emit`.
  - `DwgBitReader.cs`: the bit codes of chapter 2 (B, BB, BS, BL, BLL, BD, DD, BT, BE, RC/RS/RL/RD, MC, MS, handles with their offset codes, TV as 8-bit text in the drawing's code page or UTF-16). Every read is bounds-checked and throws `InvalidDataException` with a sentence for the user.
  - `DwgContainer.cs`: the R2004 container (chapter 4) for AC1018, AC1024, AC1027 and AC1032:
    - the file header unmasked and its CRC-32 checked (a mismatch is a refusal);
    - the page map, the section map, and the data page headers unmasked by their address;
    - the LZ77 variant, with every back reference and run checked against its page;
    - the page checksums (a mismatch is counted, not fatal: each object's own CRC still applies);
    - the password flag refused with a sentence.
  - `DwgReader.cs`:
    - the header read in order as far as `$INSUNITS`, and the classes (types ≥ 500 named by their DXF name);
    - the object map and each object's three streams (data, strings for R2007+, handles), with the object CRC checked;
    - LAYER (colour, true colour, line weight, line type, off/frozen/locked), LTYPE (dashes), BLOCK_HEADER with its owned entities, model space and paper space told apart by their block;
    - LINE, CIRCLE, ARC, LWPOLYLINE, TEXT, MTEXT (its text, laid out by the DXF reader's own code), INSERT and MINSERT, POINT, and 3DFACE (counted, as the DXF reader does).
    - Every other type, proxies and custom objects, is counted by name in `DwgResult.Skipped` and left out.
  - It returns the same `DxfDocument` as `DxfReader`. `DwgReader.Load` also gives the counts (model space by type and by layer, skipped by type, objects unread, CRC and checksum mismatches).
- `DxfReader.MText` now calls `DxfReader.MTextRecords`, which the DWG reader shares, so an MTEXT gives the same lines from either file. DXF behaviour is unchanged: the 70 DXF tests pass, and so does the whole engine suite (6 426 tests).
- Wired on 24.12.2026 (audit A2.1): see the end of this file.
- Tests: `engine/tests/Lapin.Engine.Tests/DwgReaderTests.cs`, 16 cases.
  - The worked examples of chapter 2 (BS, BL, MC, MS, handles).
  - The mask sequence, the CRCs and the decompressor.
  - Refusals with their sentences.
  - Four small drawings of known contents (`Fixtures/dwg/synthetic_AC10nn.dwg`, about 10 KB each, written for these tests by ACadSharp's writer from content made in the oracle; no outside sample is committed). They read exactly: 100 lines on layer WALLS, 20 circles, 10 arcs, a closed polyline with its bulge, a text, a two-line MTEXT, a point and 5 inserts of a block DOOR, in millimetres.
  - Truncated and mutated copies of each: read or refused, never another exception (about 560 files a version, under a second in all).
  - With `LAPIN_DWG_SAMPLES` set to ACadSharp's `samples/` folder, each `sample_AC10nn.dwg` must read as its `sample_AC10nn_ascii.dxf` through `DxfReader`: units, layers, and every LINE, CIRCLE, ARC, LWPOLYLINE, TEXT/MTEXT line, INSERT and POINT, one for one to a micrometre, in model space and in every block. It passes for all four versions.
- The oracle: `engine/tests/Lapin.DwgOracle`, a console project referencing the NuGet package ACadSharp 3.8.35 (MIT). It is not in `Lapin.slnx` and nothing shipped references it, so `check:licenses` never sees it. It prints the gate table and also generates files, times, and fuzzes.
- ACadSharp's source was read to settle five points where the specification is unclear or wrong (below). No code was copied from it, so no NOTICE entry is needed.

**Test material** (local only, nothing committed):

- ACadSharp's `samples/`: 19 files of the family.
- LibreDWG's `test/test-data`: 82 files of the family. It is a GPL repository; its files were only read, as data.
- In all, 23 AC1018, 20 AC1024, 21 AC1027 and 37 AC1032 files.
  - 68 of them hold supported entities in model space, 1 044 entities in all.
  - The others hold only what the reader skips (AEC objects, dynamic-block parameters, rays, splines, ellipses, multilines…). They still test the container, the header, the classes, the tables and the blocks.
- 28 more files written by ACadSharp's writer: the synthetic drawing in four versions, and the DXF samples converted to each version. Their counts are equal, except for one circle in 20 of the 24 converted files.
  - That circle has a colour-book colour, which ACadSharp's writer stores in a form its own reader also drops.
  - Our reader counts it as unread. This is ACadSharp's bug, not ours, so these files are kept out of the gate.

**The gate**, per file:

- "Ours" is the best of three reads (desktop .NET 10, M-series Mac). "ACadSharp" is one cold read.
- "Entities read" counts model space's entities of the supported types.
- "Types equal" and "Layers equal" compare those counts with ACadSharp's.

| File | Version | KB | Ours (ms) | ACadSharp (ms) | Entities read | Types equal | Layers equal | $INSUNITS equal |
|---|---|---:|---:|---:|---:|---|---|---|
| ACadSharp aec_objects/AecObjects.dwg | AC1032 | 413 | 4.0 | 149 | 0 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKALIGNMENTPARAMETER.dwg | AC1032 | 34 | 0.3 | 5 | 1 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKBASEPOINTPARAMETER.dwg | AC1032 | 33 | 0.4 | 9 | 1 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKFLIPPARAMETER.dwg | AC1032 | 36 | 0.4 | 3 | 2 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKLINEARPARAMETER.dwg | AC1032 | 36 | 0.4 | 2 | 2 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKLOOKUPPARAMETER.dwg | AC1032 | 39 | 0.6 | 5 | 4 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKPOINTPARAMETER.dwg | AC1032 | 35 | 0.4 | 3 | 3 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKPOLARPARAMETER.dwg | AC1032 | 37 | 0.4 | 3 | 2 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKROTATIONPARAMETER.dwg | AC1032 | 37 | 0.4 | 3 | 4 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKVISIBILITYPARAMETER.dwg | AC1032 | 37 | 0.5 | 4 | 4 | yes | yes | yes |
| ACadSharp dynamic-blocks/BLOCKXYPARAMETER.dwg | AC1032 | 37 | 0.4 | 3 | 2 | yes | yes | yes |
| ACadSharp geolocation/geoloc.dwg | AC1032 | 45 | 0.3 | 3 | 0 | yes | yes | yes |
| ACadSharp samples/sample_AC1018.dwg | AC1018 | 1071 | 3.4 | 50 | 103 | yes | yes | yes |
| ACadSharp samples/sample_AC1024.dwg | AC1024 | 1096 | 3.7 | 34 | 103 | yes | yes | yes |
| ACadSharp samples/sample_AC1027.dwg | AC1027 | 1066 | 2.9 | 20 | 103 | yes | yes | yes |
| ACadSharp samples/sample_AC1032.dwg | AC1032 | 1056 | 3.0 | 21 | 103 | yes | yes | yes |
| ACadSharp sample_base/empty.dwg | AC1032 | 29 | 0.3 | 2 | 0 | yes | yes | yes |
| ACadSharp sample_base/sample_base.dwg | AC1032 | 1070 | 3.0 | 18 | 103 | yes | yes | yes |
| ACadSharp svg/export_sample.dwg | AC1032 | 92 | 1.6 | 8 | 20 | yes | yes | yes |
| LibreDWG 2004/Arc.dwg | AC1018 | 61 | 0.5 | 4 | 1 | yes | yes | yes |
| LibreDWG 2004/circle.dwg | AC1018 | 62 | 0.5 | 4 | 1 | yes | yes | yes |
| LibreDWG 2004/Constraints.dwg | AC1018 | 62 | 0.5 | 5 | 2 | yes | yes | yes |
| LibreDWG 2004/ConstructionLine.dwg | AC1018 | 60 | 0.5 | 5 | 0 | yes | yes | yes |
| LibreDWG 2004/Donut.dwg | AC1018 | 60 | 0.5 | 4 | 1 | yes | yes | yes |
| LibreDWG 2004/Ellipse.dwg | AC1018 | 61 | 0.5 | 5 | 0 | yes | yes | yes |
| LibreDWG 2004/HatchG.dwg | AC1018 | 58 | 0.5 | 4 | 2 | yes | yes | yes |
| LibreDWG 2004/Helix.dwg | AC1018 | 67 | 0.6 | 4 | 0 | yes | yes | yes |
| LibreDWG 2004/Leader.dwg | AC1018 | 69 | 0.6 | 4 | 3 | yes | yes | yes |
| LibreDWG 2004/Line.dwg | AC1018 | 60 | 0.5 | 5 | 1 | yes | yes | yes |
| LibreDWG 2004/material.dwg | AC1018 | 1431 | 0.8 | 5 | 0 | yes | yes | yes |
| LibreDWG 2004/Multiline.dwg | AC1018 | 64 | 0.5 | 5 | 0 | yes | yes | yes |
| LibreDWG 2004/Point.dwg | AC1018 | 59 | 0.5 | 6 | 1 | yes | yes | yes |
| LibreDWG 2004/Polygon.dwg | AC1018 | 61 | 0.5 | 4 | 1 | yes | yes | yes |
| LibreDWG 2004/Polyline.dwg | AC1018 | 61 | 0.5 | 5 | 1 | yes | yes | yes |
| LibreDWG 2004/PolyLine3D.dwg | AC1018 | 61 | 0.5 | 6 | 0 | yes | yes | yes |
| LibreDWG 2004/RAY.dwg | AC1018 | 60 | 0.5 | 3 | 0 | yes | yes | yes |
| LibreDWG 2004/Spline.dwg | AC1018 | 60 | 0.5 | 6 | 0 | yes | yes | yes |
| LibreDWG 2004/Surface.dwg | AC1018 | 159 | 1.0 | 6 | 9 | yes | yes | yes |
| LibreDWG 2004/Text.dwg | AC1018 | 60 | 0.5 | 5 | 1 | yes | yes | yes |
| LibreDWG 2004/Underlay.dwg | AC1018 | 68 | 0.6 | 6 | 0 | yes | yes | yes |
| LibreDWG 2010/Arc.dwg | AC1024 | 61 | 0.5 | 3 | 1 | yes | yes | yes |
| LibreDWG 2010/circle.dwg | AC1024 | 62 | 0.5 | 4 | 1 | yes | yes | yes |
| LibreDWG 2010/Constraints.dwg | AC1024 | 295 | 0.5 | 3 | 2 | yes | yes | yes |
| LibreDWG 2010/ConstructionLine.dwg | AC1024 | 61 | 0.5 | 3 | 0 | yes | yes | yes |
| LibreDWG 2010/Donut.dwg | AC1024 | 60 | 0.5 | 5 | 1 | yes | yes | yes |
| LibreDWG 2010/Ellipse.dwg | AC1024 | 61 | 0.5 | 3 | 0 | yes | yes | yes |
| LibreDWG 2010/gh209_1.dwg | AC1024 | 63 | 0.4 | 5 | 7 | yes | yes | yes |
| LibreDWG 2010/Helix.dwg | AC1024 | 67 | 0.5 | 3 | 0 | yes | yes | yes |
| LibreDWG 2010/Leader.dwg | AC1024 | 350 | 0.6 | 3 | 3 | yes | yes | yes |
| LibreDWG 2010/Line.dwg | AC1024 | 61 | 0.5 | 5 | 1 | yes | yes | yes |
| LibreDWG 2010/Multiline.dwg | AC1024 | 64 | 0.5 | 3 | 0 | yes | yes | yes |
| LibreDWG 2010/Point.dwg | AC1024 | 60 | 0.5 | 5 | 1 | yes | yes | yes |
| LibreDWG 2010/Polygon.dwg | AC1024 | 61 | 0.5 | 3 | 1 | yes | yes | yes |
| LibreDWG 2010/Polyline.dwg | AC1024 | 61 | 0.5 | 5 | 1 | yes | yes | yes |
| LibreDWG 2010/PolyLine3D.dwg | AC1024 | 61 | 0.5 | 3 | 0 | yes | yes | yes |
| LibreDWG 2010/RAY.dwg | AC1024 | 61 | 0.5 | 3 | 0 | yes | yes | yes |
| LibreDWG 2010/Spline.dwg | AC1024 | 60 | 0.5 | 3 | 0 | yes | yes | yes |
| LibreDWG 2010/Text.dwg | AC1024 | 61 | 0.5 | 3 | 1 | yes | yes | yes |
| LibreDWG 2013/Arc.dwg | AC1027 | 35 | 0.3 | 2 | 1 | yes | yes | yes |
| LibreDWG 2013/circle.dwg | AC1027 | 30 | 0.3 | 2 | 1 | yes | yes | yes |
| LibreDWG 2013/Constraints.dwg | AC1027 | 32 | 0.3 | 2 | 2 | yes | yes | yes |
| LibreDWG 2013/ConstructionLine.dwg | AC1027 | 31 | 0.3 | 2 | 0 | yes | yes | yes |
| LibreDWG 2013/Donut.dwg | AC1027 | 31 | 0.3 | 2 | 1 | yes | yes | yes |
| LibreDWG 2013/Ellipse.dwg | AC1027 | 31 | 0.3 | 2 | 0 | yes | yes | yes |
| LibreDWG 2013/gh109_1.dwg | AC1027 | 99 | 1.3 | 7 | 9 | yes | yes | yes |
| LibreDWG 2013/gh44-error.dwg | AC1027 | 562 | 18.2 | 99 | 143 | yes | yes | yes |
| LibreDWG 2013/Helix.dwg | AC1027 | 38 | 0.3 | 7 | 0 | yes | yes | yes |
| LibreDWG 2013/Leader.dwg | AC1027 | 51 | 0.3 | 2 | 3 | yes | yes | yes |
| LibreDWG 2013/Line.dwg | AC1027 | 37 | 0.4 | 2 | 1 | yes | yes | yes |
| LibreDWG 2013/Multiline.dwg | AC1027 | 30 | 0.4 | 2 | 0 | yes | yes | yes |
| LibreDWG 2013/Point.dwg | AC1027 | 31 | 0.4 | 2 | 1 | yes | yes | yes |
| LibreDWG 2013/Polygon.dwg | AC1027 | 31 | 0.4 | 9 | 1 | yes | yes | yes |
| LibreDWG 2013/Polyline.dwg | AC1027 | 30 | 0.4 | 2 | 1 | yes | yes | yes |
| LibreDWG 2013/PolyLine3D.dwg | AC1027 | 30 | 0.3 | 2 | 0 | yes | yes | yes |
| LibreDWG 2013/RAY.dwg | AC1027 | 36 | 0.3 | 2 | 0 | yes | yes | yes |
| LibreDWG 2013/Spline.dwg | AC1027 | 31 | 0.3 | 2 | 0 | yes | yes | yes |
| LibreDWG 2013/Text.dwg | AC1027 | 30 | 0.4 | 2 | 1 | yes | yes | yes |
| LibreDWG 2018/Arc.dwg | AC1032 | 27 | 0.3 | 3 | 1 | yes | yes | yes |
| LibreDWG 2018/circle.dwg | AC1032 | 27 | 0.3 | 2 | 1 | yes | yes | yes |
| LibreDWG 2018/Constraints.dwg | AC1032 | 28 | 0.3 | 2 | 2 | yes | yes | yes |
| LibreDWG 2018/ConstructionLine.dwg | AC1032 | 26 | 0.3 | 2 | 0 | yes | yes | yes |
| LibreDWG 2018/Donut.dwg | AC1032 | 27 | 0.3 | 1 | 1 | yes | yes | yes |
| LibreDWG 2018/Dynblocks.dwg | AC1032 | 2128 | 36.8 | 390 | 105 | yes | yes | yes |
| LibreDWG 2018/Ellipse.dwg | AC1032 | 27 | 0.4 | 2 | 0 | yes | yes | yes |
| LibreDWG 2018/Helix.dwg | AC1032 | 32 | 0.3 | 18 | 0 | yes | yes | yes |
| LibreDWG 2018/Leader.dwg | AC1032 | 33 | 0.3 | 2 | 3 | yes | yes | yes |
| LibreDWG 2018/Line.dwg | AC1032 | 27 | 0.3 | 2 | 1 | yes | yes | yes |
| LibreDWG 2018/LiveSection1.dwg | AC1032 | 39 | 0.3 | 5 | 3 | yes | yes | yes |
| LibreDWG 2018/Multiline.dwg | AC1032 | 27 | 0.3 | 2 | 0 | yes | yes | yes |
| LibreDWG 2018/Point.dwg | AC1032 | 27 | 0.3 | 2 | 1 | yes | yes | yes |
| LibreDWG 2018/Polygon.dwg | AC1032 | 27 | 0.3 | 4 | 1 | yes | yes | yes |
| LibreDWG 2018/Polyline.dwg | AC1032 | 27 | 0.3 | 4 | 1 | yes | yes | yes |
| LibreDWG 2018/PolyLine3D.dwg | AC1032 | 27 | 0.3 | 3 | 0 | yes | yes | yes |
| LibreDWG 2018/RAY.dwg | AC1032 | 27 | 0.3 | 2 | 0 | yes | yes | yes |
| LibreDWG 2018/Spline.dwg | AC1032 | 27 | 0.3 | 2 | 0 | yes | yes | yes |
| LibreDWG 2018/Text.dwg | AC1032 | 27 | 0.3 | 2 | 1 | yes | yes | yes |
| LibreDWG test-data/example_2004.dwg | AC1018 | 183 | 1.6 | 10 | 37 | yes | yes | yes |
| LibreDWG test-data/example_2010.dwg | AC1024 | 439 | 1.4 | 11 | 37 | yes | yes | yes |
| LibreDWG test-data/example_2013.dwg | AC1027 | 143 | 1.1 | 11 | 37 | yes | yes | yes |
| LibreDWG test-data/example_2018.dwg | AC1032 | 145 | 1.1 | 10 | 37 | yes | yes | yes |
| LibreDWG test-data/sample_2018.dwg | AC1032 | 19 | 0.2 | 3 | 6 | yes | yes | yes |

Totals: 101 files; types equal 101, layers equal 101, `$INSUNITS` equal 101; refused 0 (ours) and 0 (ACadSharp); objects unread 0; object CRC mismatches 0; page checksum mismatches 0.

**A large drawing.**

- The drawing: 335 000 entities on 50 layers (200 000 lines, 40 000 circles, 20 000 arcs, 30 000 eight-vertex polylines, 20 000 texts, 5 000 two-line MTEXTs, 20 000 inserts). It was written by ACadSharp as a 15 MB AC1032 DWG, a 15 MB AC1018 DWG and a 78 MB DXF.
- The DWG reader takes 0.30–0.51 s (AC1032) and 0.30–0.35 s (AC1018) to give the whole `DxfDocument` (340 000 records), counts equal to ACadSharp's.
- ACadSharp takes 2.7–3.0 s on the same files.
- Lapin's `DxfReader` takes 2.1–2.6 s on the same drawing as DXF.
- Placing it in a view (`DxfImport`) is the same work as for a DXF and was not measured again.

**Damaged files.**

- The oracle's `fuzz` read 8 000 damaged copies of the 101 files (truncated, or 1–16 random bytes changed past the masked header): 2 883 read, 5 117 refused with a sentence, **no other exception**, slowest 144 ms.
- The usual refusals: a system page past the end, a back reference leaving its page, an invalid opcode, an object read past its end.
- Allocations are bounded by what the file can hold: a section by 64 × the file, a page map by its compressed size, a block's entity list and a polyline's vertices by the bits left.

**(1) ACadSharp in the browser build.** Untested: the wasm-tools workload is not installed on this Mac (`dotnet workload list` is empty), so neither reader was run in `Lapin.Browser`. From the project and its setup:

- ACadSharp 3.8.35 for net10.0 is one assembly, `ACadSharp.dll`, 1 485 312 bytes of IL (513 KB gzip, 403 KB Brotli).
  - It has no package dependency on net8.0+ (only `System.Memory` for netstandard2.0/net48).
  - Its source is about 103 000 lines.
- It reads its DXF maps and the header by reflection over attributes (`DxfMap`, `DxfClassMap`, `PropertyReflection`, `CadHeader`), and is not marked trimmable.
  - `Lapin.Browser` publishes with `TrimMode=full`, so it would need `TrimmerRootAssembly` (keeping all 1.45 MB), or it would risk failing at run time where reflection finds nothing.
  - It would have to be a lazy, interpreted part, as `Lapin.Mesh` is, to stay out of `dotnet.native.wasm` and the first load. That would put about 0.4 MB compressed into the "every part" budget (22 MB).
- Lapin's own reader has none of these problems.
  - It is a few tens of KB of IL (estimated, not measured).
  - It uses no reflection; `System.Text.Encoding.CodePages` is already a lazy part, used only for R2004 text that is not Latin-1.
  - To ship it in the browser: its own assembly, `Lapin.Dwg`, made a lazy interpreted part.
  - Expect the interpreter's price: the measured lazy parts ran 1.4–2.9× slower, and bit-level reading may be worse. So a few seconds for the 335 000-entity drawing, against about 0.4 s on the desktop.

**(2) Where the specification (5.4.1) was unclear or wrong.** Each point was found because a real file failed, and each is settled by all 101 files. Points 1–5 were confirmed by reading ACadSharp's source.

1. §2.4 BITLONGLONG: "the first 1–3 bits indicate the length (see 2.1)". The files always carry **three** bits; read as 2.1's 1–3 bits, every R2013+ header fails.
2. §20.1: in R2010+, the object's size (MS) counts from **after** the handle-stream size (MC), not from after the MS. The handle stream begins at that point + size × 8 − the handle bits, and the CRC lies at that point + size.
3. Table entries in R2007+ (LAYER §20.4.54, LTYPE, BLOCK_HEADER…): the "64-flag B, xrefindex+1 BS, Xdep B" listed as Common are only a **BS** from R2007; its 0x100 bit is the "dependent" flag.
4. §2.11 ENC colour: two errors.
   - The RGB after the 0x8000 flag is a **BL**, not a BS.
   - With the colour-book flag 0x4000, **no RGB follows** at all (only a DBCOLOR handle in the handle stream).
5. Classes: §10.2 and §5.8 disagree.
   - R2004 has BS, RC, RC, B before the classes; R2007+ has **BL, B**.
   - Each class's "DWG version" and "maintenance version" are **BL**, not BS.
6. §20.1 string stream: "decremented by 16 bytes" means 16 **bits**.
7. §4.7 compression: the copy starts compOffset **+ 1** bytes back. Not stated, though the code would fail without it.
8. §20.4.52 BLOCK_HEADER: an external reference (xref or overlay) stores **no owned-object count**. Not stated.
9. §9 header: "R2007 Only: RL size in bits" applies to R2007 **and later**. It counts from before itself, and the strings lie at its end, found by the same flag bit as an object's.
10. Minor: where the common entity's owner handle is present (only when the entity mode is 0) is said only in the R13–R14 note.

Unclear but not needed for the spike: the many "unknown" fields; the colour-book colours themselves (DBCOLOR objects, not read: such an entity keeps the colour index stored beside the flag).

**Two faults found in the DXF reader on the way** (not fixed here; the sample test works around both on the DXF side):

- DXF writes a line feed inside a text as `^J` (caret notation). `DxfReader` keeps it as is, so an MTEXT with an embedded line feed shows "^J" instead of breaking the line. The DWG has the line feed itself.
- An AutoCAD 2018 DXF repeats each MTEXT's fields in an embedded object (`101 Embedded Object`), whose 11/21 is the insertion point. `DxfReader.MText` takes that for the text's direction, so those MTEXTs turn by 1–3°. The DWG and ACadSharp give 0°.

**(3) What is left to ship, in person-days of focused work.** The spike covered the hard part: the container, the bit streams, the object map, the classes, the tables and the blocks. What remains is mostly more objects of the same kind, two more containers, and the work around the engine.

| Work | Days |
|---|---:|
| HATCH: boundary paths (polylines, lines, arcs, ellipses, splines), pattern lines, solid fill, gradients counted | 2–3 |
| DIMENSION, all kinds (their `*D` blocks already read as blocks) | 1–1.5 |
| ELLIPSE, SPLINE | 1 |
| ATTRIB/ATTDEF, INSERT's owned attributes (R2018's MTEXT attributes) | 1 |
| POLYLINE 2D/3D with VERTEX/SEQEND, SOLID/TRACE, LEADER | 1–1.5 |
| Tables and colours: STYLE (only if text fonts are wanted), DBCOLOR book colours | 0.5–1 |
| R2000 (AC1015) and R14: the plain container (section locators, second header), their differences in the objects | 3–4 |
| R2007 (AC1021): Reed-Solomon (255,239) de-interleaving and check, its own compression and page maps | 5–7 |
| Its own assembly `Lapin.Dwg`, a lazy interpreted part, measured in the browser | 1–2 |
| Wiring: `DxfReader.Read` dispatching a DWG, `drafting.importDxf`/`dxfInfo`, DXF links, the Import DXF dialog's filter and labels, i18n in every language, the refusal sentences, the command catalogue | 2 |
| Docs: `docs/dxf-import.md`, the user guide EN/RO and its scene, history and decisions | 1.5–2 |
| Hardening on real drawings from users (xrefs, AEC/Civil 3D proxies counted, non-Latin code pages, very large files) | 3–5 |
| **Total** | **22–31** |

That is about 5–6 weeks, against the 7–10 weeks estimated in §6 for (b). The spike itself took well under its three days.

**Recommendation: (3a), continue with Lapin's own reader.**

- The gate is passed with no exception.
- The reader is 1 200 lines against ACadSharp's 103 000.
- It is 6–9× faster than ACadSharp on a large file.
- It brings no dependency, which keeps the house rule.
- It fits the browser's interpreter and trimming as ACadSharp would not without rooting 1.45 MB.
- Switching to ACadSharp (3b) would save the entity and container work (about 3 weeks), but not the wiring, docs and hardening. It would cost the rule, the browser budget, and a dependency on one maintainer.
- Stopping is not warranted.
- Suggested order:
  1. Stage 2 as in §6 (wire the R2004 family with the entities read today, plus HATCH and DIMENSION).
  2. Then R2000.
  3. Then R2007 last.
- Keep the oracle as a dev-only check. Add a few real DWGs from users through an environment variable, never committed.


## Stage 2, part 1: wired (24.12.2026, audit of 24.12.2026 A2.1)

- The reader moved into its own assembly, `engine/src/Platform/Lapin.Dwg` (namespace unchanged), referenced by `Lapin.Platform`; `Lapin.Drawing` lets it see `DxfReader.MTextRecords`. In the browser it is interpreted and loaded at start (`INTERPRETED` in `scripts/build-web.mjs`), not a lazy part (compiled code names its results). Not measured in a web build here: the wasm-tools workload is not installed on this Mac.
- `DrawingFiles.Read` (Lapin.Platform) sends a DWG to it and anything else to `DxfReader`; `DxfImport.Load` (import and dxfInfo), `DxfXrefs` (links) and `ProfileLibraries.DxfLoops` use it. `DxfDocument` gained `Format` ("DXF" or "DWG") and `LeftOut` (what the reader counted and did not bring in), which `dxfInfo` lists as unsupported and the import says in a note.
- The interface: File → Import DXF or DWG…, Link DXF or DWG…, the dialog named Import DWG / Link DWG with the format in its File row; the FAQ answer updated. Docs: `docs/dxf-import.md` (DWG), the user guide's import page (EN, RO) with the scene `dwg-step-import`.
- Still to do from the table above: HATCH, DIMENSION, ELLIPSE, SPLINE, ATTRIB, POLYLINE 2D/3D, SOLID, LEADER; 3DFACE; R2000/R14 and R2007; hardening on users' drawings.
