import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { Box } from 'lucide-react';
import { DoorIcon } from './index';
import shapes from './column.json';
import { COLUMN_ICON_NAMES, COLUMN_TOOL_ICONS, columnIcon, columnToolIcon } from './column';

/** The tools the plan lists for the first drawn icons, and the column's four groups. */
const LISTED = ['wall', 'door', 'window', 'slab', 'column', 'beam', 'roof', 'stair', 'room', 'dimension', 'text', 'line', 'polyline', 'rectangle', 'circle', 'hatch', 'section', 'elevation', 'view3d', 'move', 'copy', 'rotate', 'mirror', 'trim', 'offset'];
const GROUPS = ['groupSelect', 'groupDesign', 'groupDocument', 'groupOrganise'];

describe('the tool column\'s icons', () => {
  it('has every listed tool and group', () => {
    for (const n of [...LISTED, ...GROUPS]) expect(COLUMN_ICON_NAMES, n).toContain(n);
  });

  it('renders each with a 24 viewBox, a 1.5 stroke (the weight of the other icons), round joins and one colour (currentColor)', () => {
    for (const n of COLUMN_ICON_NAMES) {
      const I = columnIcon(n);
      const html = renderToStaticMarkup(<I />);
      expect(html, n).toMatch(/viewBox="0 0 24 24"/);
      expect(html, n).toMatch(/stroke="currentColor"/);
      expect(html, n).toMatch(/stroke-width="1.5"/);
      expect(html, n).toMatch(/stroke-linejoin="round"/);
      expect(html, n).toMatch(/stroke-linecap="round"/);
      expect(html, n).toMatch(/fill="none"/);
      expect(html, n).toMatch(/<(path|rect|circle)/);
      expect(html, n).not.toMatch(/#[0-9a-f]{3,6}|rgb\(/i);
    }
  });

  it('keeps every shape inside the 24 grid, with room for the stroke', () => {
    const nums = (d: string) => (d.match(/-?\d+(\.\d+)?/g) ?? []).map(Number);
    for (const [name, nodes] of Object.entries(shapes) as [string, [string, Record<string, string | number>][]][]) {
      for (const [tag, a] of nodes) {
        if (tag === 'circle') { expect(Number(a.cx) - Number(a.r), name).toBeGreaterThanOrEqual(1); expect(Number(a.cx) + Number(a.r), name).toBeLessThanOrEqual(23); expect(Number(a.cy) + Number(a.r), name).toBeLessThanOrEqual(23); expect(Number(a.cy) - Number(a.r), name).toBeGreaterThanOrEqual(1); }
        else if (tag === 'rect') { expect(Number(a.x), name).toBeGreaterThanOrEqual(1); expect(Number(a.y), name).toBeGreaterThanOrEqual(1); expect(Number(a.x) + Number(a.width), name).toBeLessThanOrEqual(23); expect(Number(a.y) + Number(a.height), name).toBeLessThanOrEqual(23); }
        else if (tag === 'path') { const d = String(a.d); expect(/^M[\d\s.,a-zA-Z-]+$/.test(d), `${name}: ${d}`).toBe(true); if (!/[a-z]/.test(d.replace(/^M/, ''))) for (const n of nums(d)) { expect(n, name).toBeGreaterThanOrEqual(1); expect(n, name).toBeLessThanOrEqual(23); } }
      }
    }
  });

  it('is sized by the caller, and a tool without a drawn icon keeps its own', () => {
    const I = columnIcon('wall');
    expect(renderToStaticMarkup(<I size={16} />)).toMatch(/width="16" height="16"/);
    expect(columnToolIcon('cad.line', Box)).toBe(columnIcon('line'));
    expect(columnToolIcon('manage.levels', Box)).toBe(Box);
  });

  it('draws at the weight of the existing icon set', () => {
    const w = (h: string) => h.match(/stroke-width="([\d.]+)"/)?.[1];
    const Wall = columnIcon('wall');
    expect(w(renderToStaticMarkup(<Wall />))).toBe(w(renderToStaticMarkup(<DoorIcon />)));
  });

  it('draws dashes as separate strokes (no dash pattern to blur at 16 px) and the roof, section, mirror and trim as their own shapes', () => {
    for (const nodes of Object.values(shapes) as [string, Record<string, string | number>][][]) for (const [, a] of nodes) expect(a).not.toHaveProperty('strokeDasharray');
    for (const n of ['roof', 'section', 'mirror', 'trim'] as const) expect(shapes[n].length, n).toBeGreaterThanOrEqual(2);
  });

  it('shows the window for the Opening tool when its kind is window, and the door otherwise', () => {
    expect(columnToolIcon('architecture.opening', Box, 'window')).toBe(columnIcon('window'));
    expect(columnToolIcon('architecture.opening', Box, 'door')).toBe(columnIcon('door'));
    expect(columnToolIcon('architecture.opening', Box)).toBe(columnIcon('door'));
  });

  it('maps tool ids only to icons that exist', () => {
    for (const [id, n] of Object.entries(COLUMN_TOOL_ICONS)) expect(COLUMN_ICON_NAMES, id).toContain(n);
  });
});
