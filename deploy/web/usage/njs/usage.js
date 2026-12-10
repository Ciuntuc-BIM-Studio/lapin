// Lapin's usage counter (decision 2580): how many different computers use Lapin each UTC day, counted in lapin-web's
// nginx memory. deploy/web/usage/README.md has the design, the apply steps and the privacy rules.
//
// A visitor is HMAC-SHA256(file salt + the day's random key, day + CF-Connecting-IP), cut to 128 bits. The day's key
// is made in memory on the day's first counted request and forgotten after 48 h with the hashes; neither is ever
// written to a file or a log, and no IP is kept anywhere. Only plain totals per day and category outlive the 48 h.
//
// It runs in nginx's log phase, after the response is sent (js_set $usage_counted, read only by an access_log `if=`
// that is never true, so nothing is written): it never delays or changes a response, everything is in try/catch,
// nothing is logged, no body is read or buffered. Without the salt file (njs/salt.txt) it counts nothing.
// Written for njs 0.8's own engine: no for…of, no destructuring.

import fs from 'fs';
import nodeCrypto from 'crypto';

const SALT_FILE = '/etc/nginx/conf.d/njs/salt.txt';
const EDITIONS = '(?:lapin|lapin-architecture|lapin-architecture-structure)';
const UPDATE_NEW = new RegExp('^/updates/' + EDITIONS + '/([A-Za-z0-9._-]+)\\.json$');
const UPDATE_OLD = new RegExp('^/downloads/' + EDITIONS + '-update/([A-Za-z0-9._-]+)\\.json$');
const DOWNLOAD = new RegExp('^/download/' + EDITIONS + '/([A-Za-z0-9._-]+)$');
const WEB = /^\/(?:web|app)\/(?:index\.html)?$/;
const NOT_SITE = /^\/(?:web|app|docs|updates|download|downloads|api|extensions|assets|_usage)(?:\/|$)/;
const PLATFORMS = ['darwin', 'windows', 'linux'];
const LIST_MAX = 100000;

function isPage(uri) {
    const last = uri.slice(uri.lastIndexOf('/') + 1);
    return last === '' || last.endsWith('.html') || last.indexOf('.') < 0;
}

// What a request counts as: { uniques: [...], requests: [...] }, or null.
function classify(r) {
    if (r.method !== 'GET') return null;
    const s = r.status;
    const uri = r.uri;
    const ok = s === 200 || s === 304;
    let m = UPDATE_NEW.exec(uri) || UPDATE_OLD.exec(uri);
    if (m) {
        if (!ok) return null;
        const p = m[1].split('-')[0];
        const name = 'app.' + (PLATFORMS.indexOf(p) >= 0 ? p : 'other');
        return { uniques: [name, 'app.total'], requests: [name, 'app.total'] };
    }
    m = DOWNLOAD.exec(uri);
    if (m) {
        if ((s !== 200 && s !== 206) || m[1].endsWith('.txt')) return null;
        const range = r.headersIn.Range;
        const first = !range || /^bytes=0-/.test(range);
        const name = 'download.' + m[1];
        return { uniques: [name], requests: first ? [name] : [] };
    }
    if (!ok) return null;
    if (WEB.test(uri)) return { uniques: ['web'], requests: ['web'] };
    if (uri.startsWith('/docs/')) {
        if (uri.startsWith('/docs/shots/') || !isPage(uri)) return null;
        return { uniques: ['docs'], requests: ['docs'] };
    }
    if (r.variables.server_name === 'lapinbim.com' && !NOT_SITE.test(uri) && isPage(uri)) {
        return { uniques: ['site'], requests: ['site'] };
    }
    return null;
}

function readSalt() {
    try {
        const s = fs.readFileSync(SALT_FILE, 'utf8').trim();
        return s.length >= 32 ? s : null;
    } catch (e) {
        return null;
    }
}

function utcDay(r) {
    // A test hook: only a configuration that sets $usage_day_override (the test fixture) can move the day.
    try {
        const o = r.variables.usage_day_override;
        if (o && /^\d{4}-\d{2}-\d{2}$/.test(o)) return o;
    } catch (e) { /* not defined: production */ }
    return new Date().toISOString().slice(0, 10);
}

function dayKey(day) {
    const secret = ngx.shared.usage_secret;
    let k = secret.get(day);
    if (k) return k;
    const b = crypto.getRandomValues(new Uint8Array(32));
    let hex = '';
    for (let i = 0; i < b.length; i++) hex += (b[i] < 16 ? '0' : '') + b[i].toString(16);
    secret.add(day, hex); // another worker may have won: read back whichever key is kept
    return secret.get(day) || hex;
}

function incr(dict, key) {
    try { dict.incr(key, 1, 0); } catch (e) { /* the counters' zone is full: drop */ }
}

// js_set $usage_counted (log phase): counts, and always answers "" so the access_log that reads it writes nothing.
function count(r) {
    try {
        const ip = r.headersIn['CF-Connecting-IP'];
        if (!ip) return '';
        const c = classify(r);
        if (!c) return '';
        const salt = readSalt();
        if (!salt) return '';
        const counts = ngx.shared.usage_counts;
        const keys = ngx.shared.usage_keys;
        const day = utcDay(r);
        try { counts.add('since', Date.now()); } catch (e) { /* kept */ }
        for (let i = 0; i < c.requests.length; i++) incr(counts, day + '|req.' + c.requests[i]);
        const h = nodeCrypto.createHmac('sha256', salt + dayKey(day))
            .update(day + '|' + ip).digest('base64url').slice(0, 22);
        for (let i = 0; i < c.uniques.length; i++) {
            const name = c.uniques[i];
            let added = false;
            try {
                added = keys.add(day + '|' + name + '|' + h, 1);
            } catch (e) {
                incr(counts, day + '|missed'); // usage_keys is full: never evicts, so this visitor is not counted
                continue;
            }
            if (added) incr(counts, day + '|' + name);
        }
    } catch (e) { /* never fail or log a request */ }
    return '';
}

// location = /_usage: the last N days (?days=, default 14), today first. Only for requests that did not come through
// Cloudflare (no CF-Connecting-IP): on the server, curl -H 'Host: lapinbim.com' http://127.0.0.1:3461/_usage
function report(r) {
    if (r.headersIn['CF-Connecting-IP'] !== undefined) {
        r.return(404, 'not found\n');
        return;
    }
    try {
        const counts = ngx.shared.usage_counts;
        const keys = ngx.shared.usage_keys;
        let n = parseInt(r.args.days, 10);
        if (!(n >= 1)) n = 14;
        if (n > 400) n = 400;
        const today = utcDay(r);
        const t0 = Date.parse(today + 'T00:00:00Z');
        const want = {};
        const days = [];
        for (let i = 0; i < n; i++) {
            const d = new Date(t0 - i * 86400000).toISOString().slice(0, 10);
            const row = { day: d, unique: {}, requests: {}, missed: 0 };
            want[d] = row;
            days.push(row);
        }
        let since = null;
        const items = counts.items(LIST_MAX);
        for (let j = 0; j < items.length; j++) {
            const k = items[j][0];
            const v = items[j][1];
            if (k === 'since') { since = new Date(v).toISOString(); continue; }
            const i = k.indexOf('|');
            const row = want[k.slice(0, i)];
            if (!row) continue;
            const name = k.slice(i + 1);
            if (name === 'missed') row.missed = v;
            else if (name.startsWith('req.')) row.requests[name.slice(4)] = v;
            else row.unique[name] = v;
        }
        const body = {
            enabled: readSalt() !== null,
            now: new Date().toISOString(),
            since: since,
            note: 'Counted in memory since `since` (the first counted request after nginx started): a container restart '
                + 'empties everything, and a visitor seen before a restart on the same day is counted again. Unique = '
                + 'different visitors (CF-Connecting-IP, hashed with a key that changes every UTC day); requests = '
                + 'plain request counts. `missed` = new visitors (per category) not counted because usage_keys was full; one coming back is missed again.',
            days: days,
            usage_keys: { entries: keys.size(), capacity: keys.capacity, free: keys.freeSpace(), full: days[0].missed > 0 },
            usage_counts: { entries: counts.size(), capacity: counts.capacity, free: counts.freeSpace() },
        };
        r.headersOut['Content-Type'] = 'application/json';
        r.headersOut['Cache-Control'] = 'no-store';
        r.headersOut['X-Robots-Tag'] = 'noindex';
        r.return(200, JSON.stringify(body, null, 1) + '\n');
    } catch (e) {
        r.return(500, 'usage report failed\n');
    }
}

export default { count, report };
