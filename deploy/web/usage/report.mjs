#!/usr/bin/env node
// Lapin's usage counter, read from the server (decision 2580, deploy/web/usage/README.md).
//
//   node deploy/web/usage/report.mjs            # the last 14 days, today first
//   node deploy/web/usage/report.mjs --days 30
//   node deploy/web/usage/report.mjs --json     # the raw report
//   node deploy/web/usage/report.mjs --file r.json   # a report saved before (or a local test container's), no ssh
//
// It ssh-es to the server named by DEPLOY_SERVER in deploy/web/.env (never printed) and asks lapin-web for /_usage on
// its local port (127.0.0.1:3461, no Cloudflare header, so the report answers). Only totals come back.
import { readFileSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const args = process.argv.slice(2);
const json = args.includes('--json');
const di = args.indexOf('--days');
const days = di >= 0 ? Math.max(1, Math.min(400, parseInt(args[di + 1], 10) || 14)) : 14;

const fi = args.indexOf('--file');
let text;
if (fi >= 0) {
    text = readFileSync(args[fi + 1], 'utf8');
} else {
    let server = '';
    try {
        const env = readFileSync(join(here, '..', '.env'), 'utf8');
        server = (env.match(/^DEPLOY_SERVER=(.*)$/m) || [])[1]?.trim() ?? '';
    } catch { /* below */ }
    if (!server) {
        console.error('deploy/web/.env has no DEPLOY_SERVER');
        process.exit(1);
    }

    const remote = `curl -s --max-time 10 -H 'Host: lapinbim.com' 'http://127.0.0.1:3461/_usage?days=${days}'`;
    const res = spawnSync('ssh', ['-o', 'BatchMode=yes', '-o', 'ConnectTimeout=10', server, remote], { encoding: 'utf8' });
    if (res.status !== 0 || !res.stdout.trim()) {
        // ssh's own message may name the server: not shown.
        console.error(`could not read the report (ssh exit ${res.status}); is the counter applied and lapin-web up?`);
        process.exit(1);
    }
    text = res.stdout;
}
let report;
try {
    report = JSON.parse(text);
} catch {
    console.error('the server did not answer with a report (is /_usage set up? see deploy/web/usage/README.md)');
    process.exit(1);
}
if (json) {
    console.log(JSON.stringify(report, null, 2));
    process.exit(0);
}

const fixed = ['app.total', 'app.darwin', 'app.windows', 'app.linux', 'app.other', 'web', 'site', 'docs'];
const downloads = [...new Set(report.days.flatMap((d) => Object.keys(d.unique).concat(Object.keys(d.requests))
    .filter((k) => k.startsWith('download.'))))].sort();
const cols = fixed.filter((c) => report.days.some((d) => d.unique[c] || d.requests[c])).concat(downloads);

const label = (c) => c.replace(/^download\./, '↓ ');
const cell = (d, c) => {
    const u = d.unique[c] ?? 0;
    const q = d.requests[c] ?? 0;
    return u || q ? `${u}/${q}` : '·';
};
const rows = report.days.map((d) => [d.day, ...cols.map((c) => cell(d, c)), d.missed ? String(d.missed) : '']);
const head = ['day (UTC)', ...cols.map(label), 'missed'];
const width = head.map((h, i) => Math.max(h.length, ...rows.map((r) => r[i].length)));
const line = (r) => r.map((v, i) => (i === 0 ? v.padEnd(width[i]) : v.padStart(width[i]))).join('  ').trimEnd();

console.log(`Lapin usage: unique visitors / requests per UTC day (counter ${report.enabled ? 'on' : 'OFF: no salt file'})`);
console.log(`counted since ${report.since ?? '(nothing counted yet)'}; a lapin-web restart starts again from zero.`);
console.log('');
console.log(line(head));
for (const r of rows) console.log(line(r));
const k = report.usage_keys;
console.log('');
console.log(`visitor keys in memory: ${k.entries} (${Math.round(k.free / 1024)} KiB free of ${Math.round(k.capacity / 1024)} KiB)${k.full ? '; FULL today: some visitors were not counted' : ''}`);
