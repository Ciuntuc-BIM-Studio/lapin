import { describe, expect, it } from 'vitest';
import { layerText, mapFileText, mapFromJson, mapToJson, parseDxfFile, parseLayer, parseTables, profileFileText, tablesText, copyId } from './dxfStandards';

/** Manage → DXF export profiles: rows, fields, tables and files (forum topic 361, decision 1517). */
describe('DXF layer maps as the dialog edits them', () => {
  const iso = {
    id: 'iso', name: 'ISO', indicative: true, builtIn: true,
    rows: [{ kind: 'model', layer: ['HATCH', 'FILL'], fields: [{ name: 'agent', value: '{agent}', length: 2 }, { name: 'presentation', value: 'H', length: 2 }] }, { layer: 'ROOM-TAG*', name: 'Tags', color: '1', weight: 0.25 }],
    tables: { agent: { walls: 'A', '*': 'A' } },
  };

  it('reads a map and writes it back as the engine takes it', () => {
    const m = mapFromJson(iso);
    expect(m.rows[0].when).toEqual({ layer: ['HATCH', 'FILL'], kind: ['model'] });
    expect(mapToJson(m)).toEqual({ id: 'iso', name: 'ISO', indicative: true, rows: [
      { layer: ['HATCH', 'FILL'], kind: 'model', fields: iso.rows[0].fields },
      { layer: 'ROOM-TAG*', name: 'Tags', color: '1', weight: 0.25 },
    ], tables: iso.tables });
  });

  it('edits a layer as a template or as fields', () => {
    const m = mapFromJson(iso);
    expect(layerText(m.rows[0])).toBe('agent={agent}:2 | presentation=H:2');
    expect(parseLayer('agent={agent}:2 | presentation=H:2')).toEqual({ fields: [{ name: 'agent', value: '{agent}', length: 2 }, { name: 'presentation', value: 'H', length: 2 }] });
    expect(parseLayer('{Category}-{role}')).toEqual({ name: '{Category}-{role}' });
  });

  it('edits the code tables as text, a line outside a table named', () => {
    const t = { code: { walls: 'A-WALL', doors: 'A-DOOR' }, agent: { '*': 'A' } };
    expect(parseTables(tablesText(t))).toEqual(t);
    expect(() => parseTables('walls = A')).toThrow(/Line 1/);
  });

  it('saves a map and a profile with its map as .lapinmapping files and reads them back', () => {
    const m = mapFromJson({ ...iso, id: 'office', builtIn: false });
    expect(parseDxfFile(mapFileText(m)).map?.rows).toEqual(m.rows);
    const p = { id: 'p', name: 'P', layers: 'office', colors: 'bylayer' as const, hatches: 'native' as const, xdata: false, content: 'all' as const, blocks: ['doors'], groups: true };
    const back = parseDxfFile(profileFileText(p, m));
    expect(back.profile).toEqual({ ...p });
    expect(back.map?.id).toBe('office');
    expect(() => parseDxfFile(JSON.stringify({ app: 'lapin', kind: 'layers', layers: [] }))).toThrow(/not a DXF layer map/);
    expect(copyId('iso', ['iso-copy'])).toBe('iso-copy-2');
  });
});
