import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

// Decision 3978: an extension's device driver may answer on a loopback address over HTTPS, with its own certificate.
// A CSP source cannot write an IP with a wildcard, so the desktop policy takes the `https:` scheme, as it takes `wss:`.
const conf = JSON.parse(readFileSync(new URL('../../../desktop/src-tauri/tauri.conf.json', import.meta.url), 'utf8'));

describe('the desktop CSP and a local device driver (decision 3978)', () => {
  for (const name of ['csp', 'devCsp'] as const) {
    const sources = (conf.app.security[name]['connect-src'] as string).split(/\s+/);
    it(`${name} lets an extension reach a driver on a local HTTPS address`, () => {
      expect(sources).toContain('https:');
      expect(sources).toContain('wss:');
    });
    it(`${name} keeps plain http to loopback only`, () => {
      expect(sources).not.toContain('http:');
      expect(sources).not.toContain('*');
    });
  }
});
