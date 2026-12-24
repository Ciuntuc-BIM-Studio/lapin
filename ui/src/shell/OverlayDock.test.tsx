import { describe, expect, it } from 'vitest';
import { readFileSync } from 'node:fs';
import { renderToStaticMarkup } from 'react-dom/server';
import { DOCK_SLOTS, Docked, OverlayDocks, SQUEEZE_AT, pickHost, squeezes } from './OverlayDock';

const css = readFileSync(new URL('../theme.css', import.meta.url), 'utf8');

describe('the overlay docks (audit P25)', () => {
  it('has a stack for each corner and edge of a view, and a bar across the top', () => {
    const html = renderToStaticMarkup(<OverlayDocks />);
    for (const at of DOCK_SLOTS) expect(html).toContain(`data-dock="${at}"`);
    expect(DOCK_SLOTS).toEqual(['tf', 'tl', 'tb', 'tc', 'tr', 'bl', 'bc', 'br']);
  });

  it('leaves a part shown alone where it is (no docks on the screen)', () => {
    expect(renderToStaticMarkup(<Docked at="br" order={2}><b>Zoom</b></Docked>)).toBe('<b>Zoom</b>');
    expect(renderToStaticMarkup(<Docked at="br" off><b>x</b></Docked>)).toBe('<b>x</b>');
  });

  it('picks the pane\'s own dock in a pane, the active pane\'s outside one', () => {
    const el = (n: string) => ({ n }) as unknown as HTMLElement;
    const hosts = { 0: { br: el('p0') }, 1: { br: el('p1'), bl: el('p1bl') } };
    expect(pickHost(hosts, { inPane: true, pane: 1, active: 0 }, 'br')).toEqual(el('p1'));
    expect(pickHost(hosts, { inPane: false, pane: 0, active: 1 }, 'br')).toEqual(el('p1'));
    expect(pickHost(hosts, { inPane: false, pane: 0, active: 0 }, 'bl')).toBeUndefined();
    expect(pickHost({}, { inPane: true, pane: 0, active: 0 }, 'br')).toBeUndefined();
  });

  it('squeezes a stack that passes its share of the view', () => {
    expect(SQUEEZE_AT).toBe(0.4);
    expect(squeezes(200, 527, SQUEEZE_AT)).toBe(false);
    expect(squeezes(212, 527, SQUEEZE_AT)).toBe(true);
    expect(squeezes(0, 527, SQUEEZE_AT)).toBe(false);
  });

  it('keeps pixel offsets and :has() offset rules out of the overlays\' rules', () => {
    // The offsets lived in rules such as `.view-area:has(.sel-mini-bar) .render-button { bottom: 124px }`: one per combination of overlays.
    const rules = [...css.matchAll(/^([^\n{]*\.view-area:has\([^\n{]*)\{([^}\n]*)\}/gm)];
    const offsets = rules.filter((m) => /(^|[;\s])(bottom|top|left|right)\s*:/.test(m[2])).map((m) => m[1].trim());
    expect(offsets).toEqual([]);
  });

  it('has no overlay that places itself from the view\'s bottom edge', () => {
    // The overlays of a view stand in a dock (data-overlay, shell/OverlayDock.tsx); their own rule never carries a position or an offset.
    for (const cls of ['view-zoom', 'sel-mini-bar', 'sel-card', 'lights-budget', 'render-button', 'perf-hud', 'error', 'hotbar', 'view3d-modes', 'axis-drag-chip', 'mission-card', 'replay-bar']) {
      const rule = css.match(new RegExp(`^\\.${cls} \\{([^}]*)\\}`, 'm'));
      expect(rule, `.${cls} has a rule`).not.toBeNull();
      expect(rule![1], `.${cls} stands where its dock puts it`).not.toMatch(/(^|[;\s])(position|bottom|left|right|top)\s*:/);
    }
  });
});
