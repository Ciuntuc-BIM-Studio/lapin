# Archicad library parts (`.gsm`): what Lapin reads

Stage AC4 of the bridge (docs/plan-bim-bridge.md §8), decision 1061, 03.12.2026. Lapin reads a library part without Archicad
(`engine/src/Modules/Exchange/Lapin.Archicad/Gsm/GsmReader.cs`) and makes door, window, column and beam types of it (`GdlTypes`).

## How this was found (clean room)

- **Public information only.** Graphisoft publishes the GDL Reference Guide (the parameter types, flags and scripts of a library
  part, the GDL language) and documents LP_XMLConverter's XML; it does not publish the binary `.gsm` layout. Everything below about
  the binary layout comes from **observing files**: Archicad 29's own library and parts found inside saved archives, compared with
  what LP_XMLConverter writes for the same file.
- **The bench.** Archicad 29 ships `LP_XMLConverter` (`…/Archicad 29.app/Contents/MacOS/LP_XMLConverter.app`). It was used only as
  a development oracle: `l2x` (library part → XML) to check the reader, `extractcontainer` to unpack the library's `.lcf`
  containers, `x2l` (XML → library part) to compile the tests' parts from XML Lapin wrote. Lapin never runs or ships it.
- **Not used:** no Graphisoft SDK, no decompiling of Archicad, no code of other readers. Rodeo (AGPL) and similar projects were not
  read.

## The corpus (kept outside the repository)

`~/Documents/GitHub/_scratch/gsm-corpus/` (never committed; Graphisoft's library is CC BY 4.0, but it is theirs):

| Source | Parts | How |
|---|---|---|
| Archicad 29's library, 10 packages (Doors and Windows, Doors and Windows USA, Chairs, Tables, Beds, Concrete and Steel Constructions, Basic Shapes, Skylights, Plumbing Fixtures) | 952 | `extractcontainer` on each `.libpack`'s inner `.lcf` |
| Parts stored uncompressed in saved archives: Graphisoft's Hillside House sample (AC27, `~/Downloads/lapin-archicad-sample/…Hillside_House_v1.0_AC27.pla`, 25) and Tapir's `TestProject.pla` (7) | 32 | carved by their header (below); format versions 45 and 44 |
| **Total** | **984** | each with LP_XMLConverter's XML beside it (`…/gsm/x.gsm` ↔ `…/xml/x.xml`) |

By what Lapin makes of them: 139 doors, 166 windows, 29 columns, 68 beams, 209 objects, 10 skylights, 47 parts of other elements
(stairs, railings, curtain walls), 10 annotations, 306 macros. Most parts in a `.pla` are kept compressed by the archive (its own
container, AC5's work), so only the 32 stored as they are were carved. No maker's part (BIMobject) is in the corpus yet: downloading
needs an account.

## The file

Little-endian throughout. A part saved for Macintosh PowerPC (`MM` instead of `WW`) is refused, with that said.

| Offset | What |
|---|---|
| 0x00 | `WW`, then the library part format's version (u16: 46 for Archicad 29, 45 and 44 in the older parts) |
| 0x24 | the number of sections (u32) |
| 0x28 | the signature (`DSYM` a placeable part, `GSYM` others, written reversed) and the owner `GSAC` |
| 0x30 | `HEAD`: the section list's offset (u32 at 0x34) and length (u32 at 0x38, 16 bytes a section) |
| 0x48 | the main GUID (16 bytes, the usual mixed-endian GUID layout); 0x58 the revision GUID |
| 0x68 | flags (u32): bit 0 placeable, bit 1 archivable |

**Tags are written little-endian**, so `ANCS` stands in the file as `SCNA`. Each entry of the section list: tag, offset, length (all
of the section, its header included), a sub-identifier (the dark-mode pictures' index). Each section starts with a 16-byte header:
its tag again, `WW`, its version (u16), its length (u32), the sub-identifier (u32). **No section of the 984 parts is compressed**
(every header's flags are 0); an encrypted part (LP_XMLConverter's `-password`) would not read and is refused as "of a layout
Lapin does not read".

| Tag | XML | What |
|---|---|---|
| `ANCS` | Ancestry | a word, the count, 24 bytes, then per ancestor its main GUID and revision GUID (32 bytes); the most general first ("General GDL Object") |
| `MCRS` | CalledMacros | a version (u16), the count (u32), per macro its name (u16 1, u32 count of characters, UTF-16) and two GUIDs |
| `1DSC` | Script_1D | the **master script**, UTF-8 with a byte-order mark |
| `2DSC`, `3DSC` | Script_2D, Script_3D | the 2D and 3D scripts |
| `VLSC` | Script_VL | the **parameter script** |
| `UISC` | Script_UI | the interface script |
| `PRSC` | Script_PR | the properties script (no part of the corpus has one; checked on a part Lapin compiled) |
| `FMSC`, `BMSC` | Script_FWM, Script_BWM | the forward and backward migration scripts |
| `PARD` | ParamSection | the parameters (below) |
| `GIFF` | Picture | the preview: its media type, a zero, the picture (PNG in the corpus) |
| `GDLP`, `DKGP` | GDLPict, DarkGDLPict | pictures the scripts use, light and dark (not read) |
| `CTXT` | Comment | the description, UTF-8 |
| `KWRD` | Keywords | u16 1, u32 count of characters, UTF-16 |
| `CPYR` | Copyright | u16 1, then author, licence type and licence version, each u16 1, u32 count, UTF-16 |
| `MGRT` | MigrationTable | migration (not read) |
| `2DDR`, `3DBN` | Drawing, Binary3D | binary 2D drawing and 3D (not read) |
| `DESD` | DescDef | (one part; not read) |

Archicad's subtypes are named by the GUIDs its built-in templates have: Archicad 29 lists them in
`BuiltInLibPartMainGUIDs.xml` beside the application (205), kept as `Rules/archicad-subtypes.json`. A door descends from
"Door (Wall)" `11E85B84-…`, a window from "Window (Wall)" `4ABD0A6E-…` (Graphisoft's own windows through "Corner Window"
`7DDE9DC4-…`), a column from "Column" `ADE7F174-…`, a beam from "Beam" `37669729-…`, furniture from "Furnishing" `C76BC373-…`.

### The parameters (`PARD`)

Offsets from the section's data (after its 16-byte header):

- 0x00–0x30: Archicad's header (the hole and status bits the XML calls HoleBits and StatBits, the frame widths, LayFlags…); not read.
- 0x2d: the parameter block's length (u32); 0x31: **the block**, its first word the number of parameters, then 12 bytes.
- From 0x41, one **record of 72 bytes** per parameter:

| Offset | What |
|---|---|
| +0 | type and flags (u32): the low byte the type; 0x1000000 child, 0x2000000 bold name, 0x8000000 unique, 0x80000000 hidden |
| +4, +8 | an array's first and second dimensions (0 for a single value; second 0 for a list) |
| +12 | bit 0: fixed (the XML's `<Fix/>`: A, B, ZZYZX and Archicad's own) |
| +16 | the value (8 bytes): a double for lengths, angles, real numbers and colours; an int32 for the others (a yes is any number but 0) |
| +24 | the name, 32 bytes, zero-ended |
| +56 | where its own data lies (from the block's start) and its length: a text's UTF-16, an array's values row by row |

- Types: 0 Integer, 2 Length, 3 Angle, 4 RealNum, 5 LightSwitch, 6 ColorRGB, 7 Intensity, 8 LineType, 9 Material, 10 FillPattern,
  11 PenColor, 12 String, 13 Boolean, 14 Separator, 15 Title, 16 BuildingMaterial, 17 Profile (by the XML's names; 17 not met),
  18 Dictionary.
- After the block: two words (1, 1), the number of dictionary parameters, then their defaults serialised (a nested key-value format
  with a type GUID per value: not decoded; a dictionary's default is not read), then the descriptions' length in bytes (padded to 8)
  and **one UTF-16 description per parameter**, in order, empty ones included. With dictionaries before them, the reader takes the
  first place where the count of plain texts fills exactly the length said before it.

### Checked against LP_XMLConverter

`GsmBenchTests` (gated on `LAPIN_GSM_CORPUS`) compares, for each of the 984 parts: the main GUID, placeable, the ancestry, the
macros, every parameter (244 661: name, type, description, fixed and flags, value; 6 795 arrays), every script (3 918), the comment,
keywords and author. **Everything matches.** Lapin does not read the pictures but the preview, the binary 2D and 3D, the migration
table, dictionaries' defaults, and the header bits of the parameter section.

## What Lapin makes of a part

`GdlTypes` (the Revit import's B7 is its twin):

- **Doors and windows** → a joinery type of Lapin's configurator: width A and height B, the frame's width and depth, the sash's,
  the leaf's thickness, the glass, read through the **name map**; one panel opening as the part's opening type says
  (`gs_optype_01`, `gs_leaf_optype`, `ac_OpeningSide`, read as the live receive reads them, decision 973), else Lapin's default and a
  note; no handle when the part says none.
- **Columns and beams** → a column or beam type: a section of Lapin's catalogue when the part names one (`stCurrentProfile`:
  IPE 300, HEA 200…), else a rectangle (a column A × B and its height ZZYZX; a beam B × ZZYZX), or a circle by a diameter. A profile
  the catalogue lacks (British sizes such as 305x127x48, HEAA, UAP, IPN, cold-formed sections) is skipped with why.
- **Objects** (furniture, equipment) are **listed, not made**: their body is their GDL 3D script, which Lapin does not run, and a
  Lapin furniture type is one of Lapin's own kinds or a model of a body. Their elements come in with Archicad's bodies when received
  from Archicad (decision 975) or by IFC. A 2D symbol from the 2D script was looked at and left: Graphisoft's parts draw through
  macros and `PROJECT2` (the 3D projected), which needs the 3D script run.
- **Macros, annotations, skylights, parts of stairs, railings and curtain walls**: listed with why.
- **Parameters**: the visible ones of kinds Lapin holds (length, angle, number, yes or no, text; a text with a `VALUES` list of texts
  a choice), named as GDL names them; hidden ones, Archicad's attribute indices (materials, pens, fills, line types, building
  materials), arrays and dictionaries stay out, counted, unless a carried formula reads them.
- **Formulas** (`GdlFormulas`): the master and parameter scripts' assignments of parameters, translated into Lapin's formula
  language where safe (docs/plan-bim-bridge.md §8). On the corpus: 6 328 assignments in 414 placeable parts, **456 translated**.
  The rest keep their value and their GDL text (in the report and on the type, `archicadPart.gdl`), with why: after a `GOTO` (2 697:
  Graphisoft's parts jump to subroutines), reading a GDL global or a variable set elsewhere (1 457), set only under a condition
  such as `IF GLOB_MODPAR_NAME = "A" THEN PARAMETERS B = A` (661, the user's value otherwise, which no formula keeps), in a
  subroutine (553), asking Archicad (`REQUEST`, 259), a function Lapin's formulas have not (78), reading itself (23), arrays (17).
- **The corpus loaded** (`The_corpus_parts_Lapin_can_make_are_made`): 140 door, 167 window, 9 column and 42 beam types made, 45
  steel profiles skipped.

## Left

- Dictionaries' defaults; `VALUES` lists of numbers and ranges; texts worked out by GDL's text functions.
- Profiles by family and size (`RHS` + `120x80x5.0`), British and other national catalogues.
- A 2D symbol (needs a GDL 2D and 3D interpreter); an object's body.
- Makers' parts (BIMobject) in the corpus; `.lcf` containers and `.pla` archives read directly (AC5).
