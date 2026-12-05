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
    for (const id of ['insert', 'curve', 'tangent', 'straight', 'offset', 'offsetAll', 'move', 'fillet', 'chamfer', 'remove'] as const) expect(ICONS[id]).toBeTruthy();
  });
});
