import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { basemapTileUrl, terrariumTileUrl } from './mapTiles';

// Issue #166: the desktop window's content security policy blocked the map's tiles (img-src) and the address search
// (connect-src) in a built app, while the browser edition reached them. Each provider the map import uses is named there.
const conf = JSON.parse(readFileSync(new URL('../../../../desktop/src-tauri/tauri.conf.json', import.meta.url), 'utf8'));
const source = readFileSync(new URL('./mapTiles.ts', import.meta.url), 'utf8');
const origin = (url: string) => new URL(url).origin;
const allows = (directive: string, url: string) => (directive.split(/\s+/)).includes(origin(url));

describe('the desktop CSP and the map import (issue #166)', () => {
  const images = [basemapTileUrl('satellite', 1, 0, 0), basemapTileUrl('osm', 1, 0, 0), terrariumTileUrl(1, 0, 0)];
  const tiles = new Set(images.map(origin));
  // Every other https address in mapTiles.ts is fetched (the geocoder, OpenStreetMap's API, Overpass).
  const fetched = [...new Set([...source.matchAll(/https:\/\/[a-z0-9.-]+/gi)].map((m) => m[0]))].filter((u) => !tiles.has(u));

  for (const name of ['csp', 'devCsp'] as const) {
    const csp = conf.app.security[name] as Record<string, string>;
    it(`${name} lets the tiles in as images`, () => {
      for (const url of images) expect(allows(csp['img-src'], url), url).toBe(true);
    });
    it(`${name} lets the geocoder and the buildings' sources be fetched`, () => {
      expect(fetched).toContain('https://nominatim.openstreetmap.org');
      for (const url of fetched) expect(allows(csp['connect-src'], url), url).toBe(true);
    });
  }
});
