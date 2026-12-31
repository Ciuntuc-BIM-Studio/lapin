#!/usr/bin/env python3
"""The PDF writer's fonts (decisions 1066 and 1571): every letter a sheet or document prints, embedded so a PDF names no
font the reader must find on its machine (report 243: Windows readers said the standard Helvetica was missing). Cut out of
Liberation Sans and Liberation Serif 2.1.x (SIL OFL 1.1), metric-compatible with Helvetica/Arial and Times, and renamed, as
the OFL asks of a modified font whose originals carry Reserved Font Names (Liberation, Arimo, Tinos).

Each face holds WinAnsi's letters (printed through a simple TrueType font, the content streams' text unchanged), and the
Romanian letters WinAnsi lacks, Latin Extended-A (Polish, Czech, Hungarian, Turkish, Baltic…), Greek and Cyrillic (printed
through a Type0 font by glyph id; forum topic 209: Polish letters printed as '?').

Dev-only, run by hand when the letters change; needs fontTools (pip install fonttools) and the Liberation 2.1.x TTFs
(LibreOffice ships them: /Applications/LibreOffice.app/Contents/Resources/fonts/truetype on a Mac).

    python3 scripts/build-pdf-fonts.py [folder of the Liberation TTFs]

Writes engine/src/Platform/Lapin.Drawing/Export/Fonts/*.ttf and their hashes in pdf-fonts.json.
"""
import hashlib
import json
import os
import sys

from fontTools import subset
from fontTools.ttLib import TTFont

SRC = sys.argv[1] if len(sys.argv) > 1 else '/Applications/LibreOffice.app/Contents/Resources/fonts/truetype'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'engine/src/Platform/Lapin.Drawing/Export/Fonts')
# WinAnsi: ASCII, Latin-1 and the signs at 0x80-0x9F.
WINANSI = list(range(0x20, 0x7F)) + list(range(0xA0, 0x100)) + [ord(c) for c in '€‚ƒ„…†‡ˆ‰Š‹ŒŽ‘’“”•–—˜™š›œžŸ']
ROMANIAN = [0x0102, 0x0103, 0x0218, 0x0219, 0x021A, 0x021B]
GREEK = [ord(c) for c in 'αβγδεηθλμνπρστφψωΔΣΦΩ']
# Latin Extended-A, Greek and Coptic's Greek letters, Cyrillic (Russian, Ukrainian, Belarusian, Serbian, Bulgarian, Macedonian).
EXTENDED = list(range(0x0100, 0x0180)) + list(range(0x0384, 0x03CF)) + list(range(0x0400, 0x0460)) + [0x0490, 0x0491]
FACES = {
    'LapinSans': ('LiberationSans-Regular.ttf', 'Lapin Sans', 'Regular'),
    'LapinSans-Bold': ('LiberationSans-Bold.ttf', 'Lapin Sans', 'Bold'),
    'LapinSerif': ('LiberationSerif-Regular.ttf', 'Lapin Serif', 'Regular'),
    'LapinSerif-Bold': ('LiberationSerif-Bold.ttf', 'Lapin Serif', 'Bold'),
}
# Only the letters every face has (the engine prints a letter through whichever face the text asks for).
_common = set.intersection(*(set(TTFont(os.path.join(SRC, f[0])).getBestCmap()) for f in FACES.values()))
LETTERS = WINANSI + ROMANIAN + sorted(set(GREEK + [c for c in EXTENDED if c in _common]) - set(WINANSI) - set(ROMANIAN))

register_path = os.path.join(OUT, 'pdf-fonts.json')
files = {}
for name, (source, family, style) in FACES.items():
    font = TTFont(os.path.join(SRC, source))
    version = font['name'].getDebugName(5)
    options = subset.Options()
    options.layout_features = []
    options.hinting = False
    options.name_IDs = [0, 1, 2, 3, 4, 5, 6, 13, 14]
    options.notdef_outline = True
    options.recalc_bounds = True
    sub = subset.Subsetter(options)
    sub.populate(unicodes=LETTERS)
    sub.subset(font)
    names = font['name']
    full = family if style == 'Regular' else f'{family} {style}'
    for rec in list(names.names):
        if rec.nameID in (1, 3, 4, 6):
            names.setName({1: family, 3: f'{name}: {version}', 4: full, 6: name}[rec.nameID], rec.nameID, rec.platformID, rec.platEncID, rec.langID)
    path = os.path.join(OUT, f'{name}.ttf')
    font.save(path)
    files[name] = {'file': f'{name}.ttf', 'from': source, 'version': version, 'sha256': hashlib.sha256(open(path, 'rb').read()).hexdigest()}
    print(f'{name}.ttf: {os.path.getsize(path)} bytes, {len(font.getGlyphOrder())} glyphs, from {source} {version}')

register = {
    'licence': 'OFL-1.1',
    'licenceFile': 'OFL.txt',
    'source': 'Liberation fonts 2.1.x (https://github.com/liberationfonts/liberation-fonts), renamed: Reserved Font Names Liberation, Arimo, Tinos',
    'letters': ''.join(chr(c) for c in LETTERS),
    'files': files,
}
with open(register_path, 'w') as f:
    json.dump(register, f, ensure_ascii=False, indent=2)
    f.write('\n')
