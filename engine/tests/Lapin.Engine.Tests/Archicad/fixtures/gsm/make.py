"""
Lapin's own synthetic Archicad library parts (stage AC4, decision 1061), written as LP_XMLConverter's XML and compiled to .gsm by it:
  python3 make.py && "<Archicad>/LP_XMLConverter" x2l -l UTF8 xml gsm
The XML is ours (MIT, as Lapin); the .gsm files are what the converter made of it, committed so the tests need no Archicad.
Graphisoft's subtype GUIDs name the parts' subtypes (the ancestry), as any library part does.
"""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = "F938E33A-329D-4A36-BE3E-85E126820996"      # General GDL Object
MODEL = "103E8D2C-8230-42E1-9597-46F84CCE28C0"     # Model Element
OPENING = "6ACDA889-69B2-4EC5-936C-CB1DA7032A92"   # Opening
WALL_OPENING = "F6AE9687-2BC7-4D47-88C9-8F793E1DE2D6"
WINDOW = "4ABD0A6E-634B-4931-B3AA-9BEE01F35CDF"    # Window (Wall)
DOOR = "11E85B84-8DD1-491B-A2FE-337454A91545"      # Door (Wall)
COLUMN = "ADE7F174-1585-45D7-ABEE-E84158A7C238"
BEAM = "37669729-B714-4F9B-B074-6C4DE055DAE0"
FURNISHING = "C76BC373-89AE-4368-A490-BB2485825242"


def cdata(s):
    return "<![CDATA[" + s + "]]>"


def param(tag, name, desc, value=None, fix=False, flags=(), array=None):
    out = [f'\t\t<{tag} Name="{name}">', f'\t\t\t<Description>{cdata(chr(34) + desc + chr(34))}</Description>']
    if fix:
        out.append("\t\t\t<Fix/>")
    if flags:
        out.append("\t\t\t<Flags>")
        out += [f"\t\t\t\t<{f}/>" for f in flags]
        out.append("\t\t\t</Flags>")
    if array is not None:
        rows, cols, values = array
        out.append(f'\t\t\t<ArrayValues FirstDimension="{rows}" SecondDimension="{cols}">')
        k = 0
        for r in range(1, rows + 1):
            for c in range(1, max(cols, 1) + 1):
                v = values[k]; k += 1
                v = cdata(v) if tag == "String" else v
                col = f' Column="{c}"' if cols else ""
                out.append(f'\t\t\t\t<AVal{col} Row="{r}">{v}</AVal>')
        out.append("\t\t\t</ArrayValues>")
    elif value is not None:
        out.append(f"\t\t\t<Value>{cdata(value) if tag == 'String' else value}</Value>")
    out.append(f"\t\t</{tag}>")
    return "\n".join(out)


def part(name, guid, ancestry, params, scripts=None, placeable=True, comment=None, keywords=None, raw_params=""):
    scripts = scripts or {}
    body = [
        '<?xml version="1.0" encoding="UTF-8"?>',
        f'<Symbol IsArchivable="false" IsPlaceable="{"true" if placeable else "false"}" MainGUID="{guid}" MigrationValue="Normal" Owner="0" Signature="0" Version="46">',
        '<Ancestry SectVersion="1" SectionFlags="0" SubIdent="0" Template="false">',
        *[f"\t<MainGUID>{g}</MainGUID>" for g in ancestry],
        "</Ancestry>",
        '<CalledMacros SectVersion="2" SectionFlags="0" SubIdent="0">',
        "</CalledMacros>",
    ]
    for tag in ("Script_1D", "Script_2D", "Script_3D", "Script_VL", "Script_UI", "Script_PR"):
        if tag in scripts:
            body += [f'<{tag} SectVersion="20" SectionFlags="0" SubIdent="0">', cdata("\n" + scripts[tag].strip("\n") + "\n"), f"</{tag}>"]
    body += [
        '<ParamSection SectVersion="27" SectionFlags="0" SubIdent="0">',
        "\t<ParamSectHeader>", "\t\t<AutoHotspots>false</AutoHotspots>", "\t\t<StatBits>", "\t\t\t<STBit_FixSize/>", "\t\t</StatBits>",
        "\t\t<WDLeftFrame>0</WDLeftFrame>", "\t\t<WDRightFrame>0</WDRightFrame>", "\t\t<WDTopFrame>0</WDTopFrame>", "\t\t<WDBotFrame>0</WDBotFrame>",
        "\t\t<LayFlags>65535</LayFlags>", "\t\t<WDMirrorThickness>0</WDMirrorThickness>", "\t\t<WDWallInset>0</WDWallInset>",
        "\t</ParamSectHeader>", "\t<Parameters>", *params, raw_params, "\t</Parameters>", "</ParamSection>",
    ]
    if comment:
        body += ['<Comment SectVersion="20" SectionFlags="0" SubIdent="0">', cdata(comment), "</Comment>"]
    if keywords:
        body += ['<Keywords SectVersion="1" SectionFlags="0" SubIdent="0">', cdata(keywords), "</Keywords>"]
    body += [
        '<Copyright SectVersion="1" SectionFlags="0" SubIdent="0">', "\t<Author>Lapin tests</Author>",
        "\t<License>", "\t\t<Type>MIT</Type>", "\t\t<Version>1.0</Version>", "\t</License>", "</Copyright>", "</Symbol>",
    ]
    os.makedirs(os.path.join(HERE, "xml"), exist_ok=True)
    with open(os.path.join(HERE, "xml", name + ".xml"), "w", encoding="utf-8") as f:
        f.write("\n".join(body) + "\n")


def size(a, b, z=1.0, zdesc="Height", zhidden=False):
    return [
        param("Length", "A", "Width", a, fix=True),
        param("Length", "B", "Height" if zhidden else "Depth", b, fix=True),
        param("Length", "ZZYZX", zdesc, z, fix=True, flags=("ParFlg_Hidden",) if zhidden else ()),
    ]


# A window: Graphisoft's names for its sizes, a top-hung sash with a handle, its frame's inner size worked out by formulas
# (the parameter script, the master script's locals, an IF … ELSE … ENDIF, a one-line IF over a value set before, a self-reading
# assignment, a GDL global), a value list, an array, a hidden parameter, a material index, every script kind.
part("Lapin Test Window", "B230016F-55C7-4438-9AFF-9178C3333714", [ROOT, MODEL, OPENING, WALL_OPENING, WINDOW], size(1.2, 1.4, zhidden=True) + [
    param("Title", "t_frame", "Frame"),
    param("Length", "gs_frame_width", "Frame Width", 0.068, flags=("ParFlg_Child",)),
    param("Length", "gs_frame_thk", "Frame Thickness", 0.082, flags=("ParFlg_Child",)),
    param("Length", "gs_sash_width", "Sash Frame Width", 0.077),
    param("Length", "gs_sash_thk", "Sash Frame Thickness", 0.076),
    param("Length", "gs_glass_thk", "Glass Thickness", 0.024, flags=("ParFlg_Hidden",)),
    param("String", "gs_optype_01", "Opening Type Main Sash", '"Top Hung"'),
    param("Boolean", "gs_window_handle", "Window Handle", 1),
    param("Length", "clearWidth", "Clear Width", 1.0),
    param("Length", "clearHeight", "Clear Height", 1.2),
    param("RealNum", "glassArea", "Glass Area", 1.0),
    param("Length", "sillBoard", "Sill Board", 0.2),
    param("Integer", "nPanes", "Panes", 1),
    param("Angle", "openAngle", "Opening Angle", 30, flags=("ParFlg_BoldName",)),
    param("Length", "headroom", "Headroom", 0.1),
    param("Length", "reveal", "Reveal", 0.0),
    param("String", "finish", "Finish", '"White"'),
    param("Material", "gs_frame_mat", "Frame Surface", 17),
    param("PenColor", "gs_cont_pen", "Contour Pen", 4),
    param("Length", "offsets", "Offsets", array=(3, 0, [0.1, 0.2, 0.3])),
    param("Integer", "grid", "Grid", array=(2, 2, [1, 2, 3, 4])),
    param("String", "labels", "Labels", array=(2, 0, ['"left"', '"right"'])),
    param("Length", "negOffset", "Negative Offset", -0.05),
    param("Separator", "sep1", ""),
], scripts={
    "Script_1D": """
! master: locals the parameter script reads
_inner = A - 2 * gs_frame_width
_innerH = B - 2 * gs_frame_width
IF nPanes > 1 THEN
    _gap = 0.02
ELSE
    _gap = 0
ENDIF
""",
    "Script_VL": """
VALUES "gs_optype_01" "Fixed Glass", "Side Hung", "Top Hung", "Bottom Hung"
VALUES "finish" "White", "Anthracite", "Oak"
PARAMETERS clearWidth = _inner - _gap, clearHeight = _innerH
PARAMETERS glassArea = (clearWidth - 2 * gs_sash_width) * (clearHeight - 2 * gs_sash_width)
IF gs_optype_01 = "Top Hung" THEN
    PARAMETERS openAngle = 15
ELSE
    PARAMETERS openAngle = MAX(30, ATN(1) * 2)
ENDIF
sillBoard = 0.15
IF gs_frame_thk > 0.1 THEN sillBoard = SQR(gs_frame_thk) + ROUND_INT(A) / 10
PARAMETERS headroom = WALL_THICKNESS - gs_frame_thk
reveal = reveal + 0.01
FOR i = 1 TO 3
    PARAMETERS negOffset = -i * 0.01
NEXT i
""",
    "Script_2D": "PROJECT2 3, 270, 2\nRECT2 0, 0, A, B",
    "Script_3D": "BLOCK A, gs_frame_thk, B",
    "Script_UI": 'UI_DIALOG "Lapin test window"\nUI_INFIELD "gs_optype_01", 10, 10, 200, 20',
    "Script_PR": "! properties",
}, comment="A window made for Lapin's tests: its frame worked out by formulas.", keywords="window, test, Lapin")

# A door: a side-hung leaf, hinged on its right as Archicad's opening side R says, no handle, a 45 mm leaf.
part("Lapin Test Door", "2CAE2869-246D-4B3E-9AD0-81ADDD35908D", [ROOT, MODEL, OPENING, WALL_OPENING, DOOR], size(0.9, 2.1, zhidden=True) + [
    param("String", "gs_leaf_optype", "Opening Type", '"Side Hung"'),
    param("String", "ac_OpeningSide", "Opening Side", '"R"', flags=("ParFlg_Hidden",)),
    param("String", "gs_handle_type", "Opening Handle", '"None"'),
    param("Length", "gs_leaf_thk", "Leaf Thickness", 0.045),
    param("Length", "gs_frame_thk", "Frame Thickness", 0.12),
    param("Length", "gs_frame_width", "Frame Width", 0.05),
    param("Length", "leafWidth", "Leaf Width", 0.8),
], scripts={"Script_VL": "PARAMETERS leafWidth = A - 2 * gs_frame_width", "Script_3D": "BLOCK A, gs_frame_thk, B"})

# A rectangular concrete column, 300 × 400, 2.8 m.
part("Lapin Test Column", "A5A774B8-F517-4148-BD2D-54F46B7FFCC2", [ROOT, MODEL, COLUMN], size(0.3, 0.4, 2.8) + [
    param("Length", "cover", "Concrete Cover", 0.03),
], scripts={"Script_3D": "BLOCK A, B, ZZYZX"})

# A steel beam naming its catalogue profile.
part("Lapin Test Beam IPE", "11E37573-B154-4D68-981E-C95C9F6252DB", [ROOT, MODEL, BEAM], size(4.0, 0.15, 0.3) + [
    param("String", "stCurrentProfile", "Serial Size", '"IPE 300"'),
], scripts={"Script_3D": "BLOCK A, B, ZZYZX"})

# A chair: an object (Furnishing), its body GDL's.
part("Lapin Test Chair", "0C9A18DF-C744-4609-9286-050F846E388B", [ROOT, MODEL, FURNISHING], size(0.5, 0.55, 0.85) + [
    param("Length", "seatHeight", "Seat Height", 0.45),
    param("Material", "seatMat", "Seat", 26),
], scripts={"Script_3D": "BLOCK A, B, seatHeight\nADDZ seatHeight\nBLOCK A, 0.05, ZZYZX - seatHeight"})

# A macro (not placeable) with a dictionary parameter before others: its descriptions follow the dictionaries' defaults.
DICT = '''\t\t<Dictionary Name="settings">
\t\t\t<Description><![CDATA["Settings"]]></Description>
\t\t\t<Value>
\t\t\t\t<Integer Name="show">1</Integer>
\t\t\t\t<Dictionary Name="fill">
\t\t\t\t\t<Integer Name="type">2</Integer>
\t\t\t\t</Dictionary>
\t\t\t</Value>
\t\t</Dictionary>
''' + param("Length", "after", "After The Dictionary", 0.5)
part("Lapin Test Macro", "413C6589-E3BD-4753-99FC-D363B781024D", [ROOT], size(1, 1), placeable=False, raw_params=DICT,
     scripts={"Script_2D": "LINE2 0, 0, A, B"})
