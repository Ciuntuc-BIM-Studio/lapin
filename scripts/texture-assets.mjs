#!/usr/bin/env node
// The texture sets Lapin ships (docs/plan-render.md, S1): writes each set's files (the maps found under
// ui/public/textures/<source>/<id>/) with their sizes and SHA-256 into ui/src/viewport/texture-library.json, which
// pnpm check:licenses checks. --check: only says whether the register matches the files (exit 1 if not).
//
// A new set: download its 1K-JPG zip from its source, bring each map down to 512 px on its longer side
// (sips -s format jpeg -s formatOptions 78 -Z 512 in.jpg --out Color.jpg; NormalGL → Normal, AmbientOcclusion → AO,
// Displacement → Height), add the set to the register (id, source, name, kind, size in metres), then run this.
//
// The library's higher resolution (forum topic 660, decision 5084): not shipped, fetched on demand from LIBRARY_URL
// (<id>/2k/Color.jpg, Normal.jpg, Roughness.jpg; the source's 2K-JPG maps re-encoded with sips -s formatOptions 80 -Z 2048).
// Prepared under build/texture-library/<id>/2k/: when that folder is there, each set's `hd` (its files' sizes and SHA-256,
// which the app checks after a download) is written from it, and build/texture-library/manifest.json beside them for the
// upload; without it the register's `hd` is kept as it is (--check does not need the folder). --averages (macOS: sips)
// writes each set's mean colour (its shipped Color.jpg brought down to one pixel), which tints a photographed default to
// its material's colour.
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const registerPath = join(root, 'ui/src/viewport/texture-library.json');
const MAPS = ['Color', 'Normal', 'Roughness', 'AO', 'Height'];
const HD_MAPS = ['Color', 'Normal', 'Roughness'];
const check = process.argv.includes('--check');
const averages = process.argv.includes('--averages');
const hdDir = join(root, 'build/texture-library');
const sha = (p) => createHash('sha256').update(readFileSync(p)).digest('hex');

/** The mean colour of a JPEG (#rrggbb): sips brings it down to one pixel as a BMP, whose last bytes are that pixel (BGR). */
function average(path) {
  const tmp = mkdtempSync(join(tmpdir(), 'lapin-avg-'));
  try {
    const out = join(tmp, 'p.bmp');
    execFileSync('sips', ['-s', 'format', 'bmp', '-z', '1', '1', path, '--out', out], { stdio: 'ignore' });
    const b = readFileSync(out);
    const at = b.readUInt32LE(10);
    const hex = (v) => v.toString(16).padStart(2, '0');
    return `#${hex(b[at + 2])}${hex(b[at + 1])}${hex(b[at])}`;
  } finally { rmSync(tmp, { recursive: true, force: true }); }
}

const reg = JSON.parse(readFileSync(registerPath, 'utf8'));
let differs = false;
for (const set of reg.sets) {
  const files = {};
  for (const map of MAPS) {
    const rel = `ui/public/textures/${set.source}/${set.id}/${map}.jpg`;
    const p = join(root, rel);
    if (!existsSync(p)) continue;
    files[map.toLowerCase()] = { file: rel, bytes: statSync(p).size, sha256: createHash('sha256').update(readFileSync(p)).digest('hex') };
  }
  if (!files.color) { console.error(`✗ ${set.id}: no Color.jpg`); differs = true; }
  if (JSON.stringify(files) !== JSON.stringify(set.files)) differs = true;
  set.files = files;
  if (averages && files.color) set.average = average(join(root, files.color.file));
  if (existsSync(join(hdDir, set.id, '2k'))) {
    const hd = { res: '2k', files: {} };
    for (const map of HD_MAPS) {
      const p = join(hdDir, set.id, '2k', `${map}.jpg`);
      if (existsSync(p)) hd.files[map.toLowerCase()] = { path: `${set.id}/2k/${map}.jpg`, bytes: statSync(p).size, sha256: sha(p) };
    }
    if (JSON.stringify(hd) !== JSON.stringify(set.hd)) differs = true;
    set.hd = hd;
  }
}
const dir = join(root, 'ui/public/textures');
const total = existsSync(dir) ? readdirSync(dir, { recursive: true }).map(String).filter((f) => f.endsWith('.jpg')).reduce((s, f) => s + statSync(join(dir, f)).size, 0) : 0;
if (check) {
  if (differs) { console.error('✗ ui/src/viewport/texture-library.json does not match the files: run node scripts/texture-assets.mjs'); process.exit(1); }
  console.log(`✓ ${reg.sets.length} texture sets, ${(total / 1024 / 1024).toFixed(2)} MB`);
} else {
  writeFileSync(registerPath, JSON.stringify(reg, null, 2) + '\n');
  console.log(`✓ ${reg.sets.length} texture sets written, ${(total / 1024 / 1024).toFixed(2)} MB`);
  if (existsSync(hdDir)) {
    // What the upload carries beside the maps: each set's source, licence and files, so the folder says what it is on its own.
    const manifest = {
      about: 'Lapin texture library, higher resolution (forum topic 660, decision 5084): fetched by the app on demand, verified by SHA-256 against its register (ui/src/viewport/texture-library.json).',
      url: reg.library?.url, sources: reg.sources,
      sets: reg.sets.filter((x) => x.hd).map((x) => ({ id: x.id, source: x.source, name: x.name, size: x.size, res: x.hd.res, files: x.hd.files })),
    };
    writeFileSync(join(hdDir, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n');
    const hdBytes = manifest.sets.reduce((n, x) => n + Object.values(x.files).reduce((m, f) => m + f.bytes, 0), 0);
    console.log(`✓ build/texture-library: ${manifest.sets.length} sets at 2K, ${(hdBytes / 1024 / 1024).toFixed(1)} MB, for ${reg.library?.url}`);
  }
}
