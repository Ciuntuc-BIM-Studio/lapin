#!/usr/bin/env node
// Publish built packages of one product on the site: as the downloads the site
// links to (fixed names, <product>/), and as an update the installed apps find
// (<product>-update/). Both folders are on the company server; the public editions are
// served from lapinbim.com (/download/<product>/, /updates/<product>/) and the manifests
// name that address; ciuntucbimstudio.ro/downloads/ serves the same folders for good (the
// apps installed before the move look for their update there). Other editions keep
// ciuntucbimstudio.ro. LAPIN_UPDATE_HOST=old forces the old address for every edition.
//   node scripts/publish-update.mjs <product or product file> <file or folder>… [--notes "what changed"] [--update-only]
// e.g. node scripts/publish-update.mjs lapin build/lapin/bundle build/lapin-linux "windows builds"
// What a folder holds is found by its names (Tauri's): <name>_<version>_….dmg and
// .app.tar.gz (macOS), -setup.exe and -portable.zip (Windows), .AppImage, .deb and .rpm (Linux x64 and arm64).
//
// Each update package is signed here with the update key (~/.tauri/lapin-updater.key,
// or LAPIN_UPDATER_KEY; its password from the macOS keychain item "lapin-updater",
// or TAURI_SIGNING_PRIVATE_KEY_PASSWORD), the signature bound to the version, so
// the key never leaves this machine and no build needs it. One manifest per
// platform and kind of package (<target>-<arch>-<kind>.json, what the app asks
// for), uploaded after its package; the installer's also as windows-x86_64-unknown.json, which
// the portable zip's app asks for. The notes default to the commit subjects
// since the version before (from the git history), shortened; given or not, they are cut
// to fit the update window of every build (scripts/update-notes.mjs, report 195).
// --update-only: the update the installed apps find, the site's downloads left as they are.
// Uploads go through ciuntucbimstudio-site/deploy/upload-downloads.sh (LAPIN_SITE_DIR).
import { spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { homedir, tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { manifestNotes } from './update-notes.mjs';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const notesAt = args.indexOf('--notes');
const notesArg = notesAt >= 0 ? args.splice(notesAt, 2)[1] : null;
const updateOnlyAt = args.indexOf('--update-only');
const updateOnly = updateOnlyAt >= 0;
if (updateOnly) args.splice(updateOnlyAt, 1);
const [productArg, ...inputs] = args;
if (!productArg || inputs.length === 0) { console.error('Usage: node scripts/publish-update.mjs <product> <file or folder>… [--notes "…"]'); process.exit(1); }
// A product of this repository by its id, or a product file given by its path (an edition kept in a sibling repository,
// as build-product.mjs takes it): the folders on the site are named by the id the file gives.
const productFile = productArg.endsWith('.json') ? resolve(root, productArg) : join(root, 'products', `${productArg}.json`);
if (!existsSync(productFile)) { console.error(`No product file ${productFile}.`); process.exit(1); }
const product = JSON.parse(readFileSync(productFile, 'utf8'));
const productId = product.id ?? productArg;
const site = resolve(process.env.LAPIN_SITE_DIR ?? join(root, '../ciuntucbimstudio-site'));
const upload = join(site, 'deploy/upload-downloads.sh');
// Where an edition's updates are found: lapinbim.com for the public editions (nginx there serves only these), else the old site.
const PUBLIC_EDITIONS = ['lapin', 'lapin-architecture', 'lapin-architecture-structure'];
const updateBase = PUBLIC_EDITIONS.includes(productId) && process.env.LAPIN_UPDATE_HOST !== 'old'
  ? `https://lapinbim.com/updates/${productId}` : `https://ciuntucbimstudio.ro/downloads/${productId}-update`;
if (!existsSync(upload)) { console.error(`No ${upload} (set LAPIN_SITE_DIR to the site's checkout).`); process.exit(1); }

// The kinds of package: how a file is recognised, its download name, the updater's target.
const prefix = productId === 'lapin' ? 'Lapin' : (product.name ?? productId).replace(/\s+/g, '-');
const KINDS = [
  { test: /\.app\.tar\.gz$/, target: 'darwin-aarch64-app' },
  { test: /\.dmg$/, download: `${prefix}-macOS-AppleSilicon.dmg` },
  { test: /-setup\.exe$/, download: `${prefix}-Windows-x64-setup.exe`, target: 'windows-x86_64-nsis' },
  { test: /-portable\.zip$/, download: `${prefix}-Windows-x64-portable.zip` },
  // Linux arm64 (issue #168), before x64 since the first kind a name matches is taken: Tauri names them _arm64.deb,
  // .aarch64.rpm and _aarch64.AppImage; the app asks for linux-aarch64-<kind>.json ({{target}}-{{arch}}-{{bundle_type}}).
  { test: /_aarch64\.AppImage$/, download: `${prefix}-Linux-arm64.AppImage`, target: 'linux-aarch64-appimage' },
  { test: /_arm64\.deb$/, download: `${prefix}-Linux-arm64.deb`, target: 'linux-aarch64-deb' },
  { test: /\.aarch64\.rpm$/, download: `${prefix}-Linux-arm64.rpm`, target: 'linux-aarch64-rpm' },
  { test: /\.AppImage$/, download: `${prefix}-Linux-x64.AppImage`, target: 'linux-x86_64-appimage' },
  { test: /\.deb$/, download: `${prefix}-Linux-x64.deb`, target: 'linux-x86_64-deb' },
  { test: /\.rpm$/, download: `${prefix}-Linux-x64.rpm`, target: 'linux-x86_64-rpm' },
];
const walk = (p) => (statSync(p).isDirectory() ? readdirSync(p).flatMap((f) => walk(join(p, f))) : [p]);
const files = inputs.flatMap((i) => walk(resolve(i))).filter((f) => KINDS.some((k) => k.test.test(f) && (!updateOnly || k.target)) && !basename(f).startsWith('.'));
if (files.length === 0) { console.error('No package found in what was given.'); process.exit(1); }

const sh = (cmd, a, opts = {}) => {
  const r = spawnSync(cmd, a, { stdio: 'inherit', ...opts });
  if (r.status !== 0) { console.error(`${cmd} failed`); process.exit(r.status ?? 1); }
};
const key = process.env.LAPIN_UPDATER_KEY ?? join(homedir(), '.tauri/lapin-updater.key');
const password = process.env.TAURI_SIGNING_PRIVATE_KEY_PASSWORD
  ?? spawnSync('security', ['find-generic-password', '-s', 'lapin-updater', '-a', 'lapin', '-w'], { encoding: 'utf8' }).stdout?.trim();
const work = mkdtempSync(join(tmpdir(), 'lapin-publish-'));

// The notes: the commit subjects (features and fixes) since the version the
// site offers now, up to this one; a version is the commit count of its commit.
const git = (a) => spawnSync('git', a, { cwd: root, encoding: 'utf8' }).stdout?.trim() ?? '';
const head = Number(git(['rev-list', '--count', 'HEAD']));
const commitOf = (version) => { const n = head - Number(version.split('.')[2]); return n >= 0 ? `HEAD~${n}` : null; };
const notesFor = async (version, target) => {
  if (notesArg) return notesArg;
  const at = commitOf(version);
  if (!at) return `${product.name ?? 'Lapin'} ${version}`;
  const before = await fetch(`${updateBase}/${target}.json`).then((r) => (r.ok ? r.json() : null)).catch(() => null);
  const since = before?.version ? commitOf(before.version) : null;
  const subjects = git(['log', '--format=%s', '--no-merges', since ? `${since}..${at}` : `${at}~10..${at}`]).split('\n')
    .filter((t) => /^(feat|fix)/.test(t)).slice(0, 15)
    .map((t) => t.replace(/^\w+(\([^)]*\))?:\s*/, '').split(/[;:(]/)[0].trim())
    .map((t) => `• ${t.length > 100 ? `${t.slice(0, 99).replace(/\s+\S*$/, '')}…` : t}`);
  return subjects.length ? subjects.join('\n') : `${product.name ?? 'Lapin'} ${version}`;
};

// The manifests name lapinbim.com, so it must already serve this edition's updates (the server's first-time setup, lapinbim-site/deploy).
if (updateBase.startsWith('https://lapinbim.com')) {
  const probe = await fetch(`${updateBase}/darwin-aarch64-app.json`, { method: 'HEAD' }).catch(() => null);
  if (!probe?.ok) { console.error(`${updateBase}/ does not answer yet: set up lapinbim.com first (lapinbim-site/deploy/README.md), or LAPIN_UPDATE_HOST=old.`); process.exit(1); }
}

const downloads = [];
const updates = [];
for (const file of files) {
  const kind = KINDS.find((k) => k.test.test(file));
  const version = basename(file).match(/_(\d+\.\d+\.\d+)_/)?.[1] ?? basename(file).match(/-(\d+\.\d+\.\d+)-\d+\.[\w]+\.rpm$/)?.[1];
  if (kind.download && !updateOnly) downloads.push(`${file}=${kind.download}`);
  if (!kind.target) continue;
  if (!version) { console.error(`${basename(file)}: no version in its name.`); process.exit(1); }
  if (!existsSync(key) || !password) { console.error(`No update key (${key}) or no password for it: the updates cannot be signed.`); process.exit(1); }
  console.log(`▸ signing ${basename(file)} (${version})`);
  sh('pnpm', ['-s', 'tauri', 'signer', 'sign', '-f', key, '--app-version', version, file], { cwd: root, env: { ...process.env, TAURI_SIGNING_PRIVATE_KEY_PASSWORD: password }, stdio: ['ignore', 'ignore', 'inherit'] });
  const published = basename(file).replace(/\s+/g, '-');
  const manifest = join(work, `${kind.target}.json`);
  writeFileSync(manifest, JSON.stringify({
    version,
    notes: manifestNotes(await notesFor(version, kind.target), updateBase.startsWith('https://lapinbim.com') ? 'https://lapinbim.com/releases/' : null),
    pub_date: new Date().toISOString(),
    url: `${updateBase}/${encodeURIComponent(published)}`,
    signature: readFileSync(`${file}.sig`, 'utf8').trim(),
  }, null, 2));
  updates.push(`${file}=${published}`, `${manifest}=${kind.target}.json`);
  // The portable zip's exe is the app as built, not marked by a bundler, so it asks for
  // windows-x86_64-unknown.json (tauri-plugin-updater): it is given the installer, which
  // installs Lapin beside it (report #132).
  if (kind.target === 'windows-x86_64-nsis') updates.push(`${manifest}=windows-x86_64-unknown.json`);
}

if (updates.length) sh(upload, [`${productId}-update`, ...updates]);
if (downloads.length) sh(upload, [productId, ...downloads]);
console.log(`✓ ${downloads.length} download(s), ${updates.filter((u) => !u.endsWith('.json')).length} update(s) of ${productId}`);

// Every published build is also kept, never served: the site's archive-builds.sh puts
// each version's packages (and the update signatures) in the server's archive/<product>/<version>/.
const archive = join(site, 'deploy/archive-builds.sh');
if (existsSync(archive) && process.env.LAPIN_NO_ARCHIVE !== '1') {
  const byVersion = new Map();
  for (const file of files) {
    const version = basename(file).match(/_(\d+\.\d+\.\d+)_/)?.[1] ?? basename(file).match(/-(\d+\.\d+\.\d+)-\d+\.[\w]+\.rpm$/)?.[1];
    if (!version) continue;
    const list = byVersion.get(version) ?? [];
    list.push(file, ...(existsSync(`${file}.sig`) ? [`${file}.sig`] : []));
    byVersion.set(version, list);
  }
  for (const [version, list] of byVersion) {
    const at = commitOf(version);
    sh(archive, [productId, version, at ? git(['rev-parse', at]) : 'unknown', ...list]);
  }
} else console.log(`(not archived: no ${archive}, or LAPIN_NO_ARCHIVE=1)`);

// The update folder keeps only what a manifest names: an older version's packages, once its
// archive holds the same bytes, are removed from <product>-update/ (06.12.2026: 15 GB of old
// updates filled the server's disk and stopped the forum). A package not archived is kept.
// LAPIN_NO_PRUNE=1 skips it. The server is the site's (DEPLOY_SERVER, else deploy/web/.env's).
if (process.env.LAPIN_NO_PRUNE !== '1' && process.env.LAPIN_NO_ARCHIVE !== '1' && existsSync(archive)) {
  const envFile = join(root, 'deploy/web/.env');
  const server = process.env.DEPLOY_SERVER
    ?? (existsSync(envFile) ? readFileSync(envFile, 'utf8').match(/^DEPLOY_SERVER=(.+)$/m)?.[1]?.trim() : undefined);
  const dir = process.env.DEPLOY_DIR ?? '/opt/ciuntucbimstudio-site';
  if (!server) console.log('(update folder not pruned: no DEPLOY_SERVER)');
  else {
    const remote = [
      `cd '${dir}/downloads/${productId}-update' || exit 0`,
      `keep=" $(grep -ohE '[0-9]+\\.[0-9]+\\.[0-9]+' *.json | sort -u | tr '\\n' ' ')"`,
      'n=0',
      'for f in *; do',
      '  case "$f" in *.json|*.txt) continue;; esac',
      `  v=$(echo "$f" | grep -oE '[0-9]+\\.[0-9]+\\.[0-9]+' | head -1); [ -n "$v" ] || continue`,
      '  case "$keep " in *" $v "*) continue;; esac',
      `  a="${dir}/archive/${productId}/$v/$f"`,
      '  if [ -f "$a" ] && cmp -s "$f" "$a"; then rm -f "$f"; n=$((n+1)); else echo "kept $f (not archived)"; fi',
      'done',
      'echo "pruned $n old update file(s)"',
    ].join('\n');
    spawnSync('ssh', ['-o', 'BatchMode=yes', server, remote], { stdio: 'inherit' });
  }
}
