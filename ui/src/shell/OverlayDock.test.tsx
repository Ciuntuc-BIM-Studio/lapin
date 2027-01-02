import { describe, expect, it } from 'vitest';
import { readFileSync } from 'node:fs';
import { renderToStaticMarkup } from 'react-dom/server';
import { DOCK_SLOTS, attachDocks, registeredDocks, Docked, OverlayDocks, MEDIUM_MAX, SQUEEZE_AT, footRoom, isMedium, pickHost, squeezes } from './OverlayDock';

const css = readFileSync(new URL('../theme.css', import.meta.url), 'utf8');

describe('the overlay docks (audit P25)', () => {
  it('registers every dock again when the layout effect is set up again (StrictMode in dev keeps the refs, so empty docks stood until the first view switch)', () => {
    const els = DOCK_SLOTS.map((at) => ({ at, getAttribute: (n: string) => (n === 'data-dock' ? at : null) }));
    const root = { querySelectorAll: () => els } as unknown as HTMLElement;
    let off = attachDocks(7, root);
    expect(registeredDocks(7).sort()).toEqual([...DOCK_SLOTS].sort());
    off(); // StrictMode's simulated unmount
    expect(registeredDocks(7)).toEqual([]);
    off = attachDocks(7, root); // and its second setup: the refs are not called again
    expect(registeredDocks(7).sort()).toEqual([...DOCK_SLOTS].sort());
    off();
  });

  it('shares out what a tall command line leaves of a short view, so the foot squeezes before it passes the view (the Missions pill left a 527 px view)', () => {
    expect(footRoom(527, 0)).toBe(527);
    expect(footRoom(527, 191)).toBe(336);
    expect(footRoom(527, 500)).toBeCloseTo(527 * SQUEEZE_AT);
    // The wall tool's line (191 px) under the plan with the replay, a notice and a hint on: 193 px of stack is over its 40 % of 336.
    expect(squeezes(193, footRoom(527, 191), SQUEEZE_AT)).toBe(true);
    expect(squeezes(193, 527, SQUEEZE_AT)).toBe(false);
  });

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

  it('docks every module card built on .sel-card (it carries no position of its own since the docks: decision 4563)', () => {
    // The finish painter's panel lay over the 3D Display chip, its Done button out of the mouse's reach; the analysis, mode, task, simulation and scan cards stood in the flow.
    for (const f of ['architecture/FinishPainterPanel', 'analysis/AnalysisCard', 'analysis/Mode3D', 'planning/SelectionToTask', 'planning/SimulationView', 'scan/ScanMap3D']) {
      const src = readFileSync(new URL(`../modules/${f}.tsx`, import.meta.url), 'utf8');
      expect(src, `${f} puts its card in a dock`).toMatch(/<Docked at="(tl|bl)"[^>]*>\s*<div data-overlay="[a-z-]+" className="sel-card/);
    }
    expect(css).not.toMatch(/^\.sel-card\.[a-z-]+ \{[^}]*(^|[;\s{])(position|left|right|top|bottom)\s*:/m);
  });

  it('moves the live bar and the tool prompt to the bottom edge in medium views (520-900 px), where the top banners lay over the plan', () => {
    expect(css).toContain(`@container (max-width: ${MEDIUM_MAX}px)`);
    expect([519, 520, 700, 900].map(isMedium)).toEqual([true, true, true, true]);
    expect([901, 1000, 1600].map(isMedium)).toEqual([false, false, false]);
    for (const f of ['viewport/LiveBox', 'shell/ViewportHud']) {
      const src = readFileSync(new URL(`../${f}.tsx`, import.meta.url), 'utf8');
      expect(src, `${f} moves to the bottom dock at medium widths`).toMatch(/<Docked at="tc"[^>]*medium=\{\{ at: '(bl|bc)'/);
    }
    // The bar (bl) shares its row with the zoom (br) when both fit, else the zoom stands over it; the prompt's stack (bc) is a row of its own over both.
    expect(readFileSync(new URL('../viewport/LiveBox.tsx', import.meta.url), 'utf8')).toMatch(/medium=\{\{ at: 'bl', order: 0 \}\}/);
    const medium = /@container \(max-width: 900px\) \{([\s\S]*?)\n\}/.exec(css)?.[1] ?? '';
    expect(medium).toMatch(/\.odock-bottom > \.odock-bc \{[^}]*order: 1;[^}]*flex: 1 1 100%/);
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
