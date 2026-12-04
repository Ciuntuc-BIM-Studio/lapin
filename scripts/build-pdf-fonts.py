#!/usr/bin/env python3
"""The PDF writer's Romanian fonts (decision 1066): the letters the PDF standard fonts cannot print reliably
(ă Ă ș Ș ț Ț), cut out of Liberation Sans and Liberation Serif 2.1.x (SIL OFL 1.1) and renamed, as the OFL asks of a
modified font whose originals carry Reserved Font Names (Liberation, Arimo, Tinos).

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
LETTERS = [0x0102, 0x0103, 0x0218, 0x0219, 0x021A, 0x021B]
FACES = {
    'LapinRoSans': ('LiberationSans-Regular.ttf', 'Lapin Ro Sans', 'Regular'),
    'LapinRoSans-Bold': ('LiberationSans-Bold.ttf', 'Lapin Ro Sans', 'Bold'),
    'LapinRoSerif': ('LiberationSerif-Regular.ttf', 'Lapin Ro Serif', 'Regular'),
    'LapinRoSerif-Bold': ('LiberationSerif-Bold.ttf', 'Lapin Ro Serif', 'Bold'),
}

register_path = os.path.join(OUT, 'pdf-fonts.json')
register = json.load(open(register_path)) if os.path.exists(register_path) else {}
files = {}
for name, (source, family, style) in FACES.items():
    font = TTFont(os.path.join(SRC, source))
    version = font['name'].getDebugName(5)
    options = subset.Options()
    options.layout_features = []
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

register.update({
    'licence': 'OFL-1.1',
    'licenceFile': 'OFL.txt',
    'source': 'Liberation fonts 2.1.x (https://github.com/liberationfonts/liberation-fonts), renamed: Reserved Font Names Liberation, Arimo, Tinos',
    'letters': ''.join(chr(c) for c in LETTERS),
    'files': files,
})
with open(register_path, 'w') as f:
    json.dump(register, f, ensure_ascii=False, indent=2)
    f.write('\n')
