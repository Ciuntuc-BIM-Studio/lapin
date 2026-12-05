/** The edge palette's buttons (forum topic 375, decision 1135): one per choice, its icon and tooltip, disabled where it cannot be. */

import { afterEach, describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { closeEdgePalette, EdgePalette, EdgePaletteView, ICONS, openEdgePalette, useEdgePalette } from './EdgePalette';

describe('the edge palette', () => {
  afterEach(() => closeEdgePalette());

  it('draws nothing until a click opens it, then a button for each choice', () => {
    expect(renderToStaticMarkup(<EdgePalette />)).toBe('');
    openEdgePalette({
      x: 100, y: 100, kind: 'vertex', choose: () => undefined,
      items: [
        { id: 'move', label: 'Move point', title: 'Move point: click where it goes, or type the length and angle' },
        { id: 'fillet', label: 'Fillet', title: 'Fillet: only where two straight sides meet', disabled: true },
      ],
    });
    const html = renderToStaticMarkup(<EdgePaletteView open={useEdgePalette.getState().open!} />);
    expect(html).toContain('data-testid="edge-palette"');
    expect(html).toContain('data-kind="vertex"');
    expect(html.match(/data-edge-action=/g)).toHaveLength(2);
    expect(html).toMatch(/data-edge-action="fillet"[^>]*disabled=""|disabled=""[^>]*data-edge-action="fillet"/);
    closeEdgePalette();
    expect(useEdgePalette.getState().open).toBeNull();
  });

  it('has an icon for every choice', () => {
    for (const id of ['insert', 'curve', 'tangent', 'straight', 'offset', 'offsetAll', 'move', 'fillet', 'chamfer', 'remove', 'elevation', 'switch'] as const) expect(ICONS[id]).toBeTruthy();
  });

  it('writes a corner\'s number and elevation before its icons, and a switch that is on pressed (forum topic 230)', () => {
    const html = renderToStaticMarkup(<EdgePaletteView open={{
      x: 10, y: 10, kind: 'vertex', caption: '3 · +1.25', choose: () => undefined,
      items: [{ id: 'elevation', label: 'Elevation', title: 'Elevation' }, { id: 'switch', label: 'Kerb on this edge', title: 'Kerb', pressed: true }],
    }} />);
    expect(html).toContain('data-testid="edge-palette-caption"');
    expect(html).toContain('3 · +1.25');
    expect(html).toMatch(/class="method-btn on"[^>]*data-edge-action="switch"/);
    expect(html).toContain('aria-pressed="true"');
  });
});
