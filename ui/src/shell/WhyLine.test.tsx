import { afterEach, describe, expect, it, vi } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';

const executed: { command: string; args: unknown }[] = [];
vi.mock('../engine/session', async (orig) => {
  const real = await orig<typeof import('../engine/session')>();
  return { ...real, execute: vi.fn(async (command: string, args: unknown) => { executed.push({ command, args }); return {}; }) };
});

import { WhyList, runWhyAction, whyText, whyViewId, type WhyReason } from './WhyLine';
import { useUi } from '../app/store';

const reasons: WhyReason[] = [
  { kind: 'hidden-category', text: 'Hidden in this view: its category “{category}” is turned off in Visibility / Graphics.', args: { category: 'walls' }, action: { label: 'Show', command: 'view.graphics', args: { id: '3d', category: 'walls', value: null } } },
  { kind: 'cut', text: "Cut by this plan's cut plane at {height}.", args: { height: 1.2 }, action: { label: 'View range', dialog: 'viewRange' } },
];

describe('"Why is it like this?" in Properties (audit P18)', () => {
  afterEach(() => { executed.length = 0; useUi.setState({ dialog: null }); });

  it('lists each reason, its placeholders filled, with its way out', () => {
    const html = renderToStaticMarkup(<WhyList reasons={reasons} />);
    expect(html).toContain('data-testid="why-line"');
    expect(html).toContain('its category “Walls” is turned off');
    expect(html).toContain('data-testid="why-action-hidden-category"');
    expect(html).toContain('data-kind="cut"');
    expect(renderToStaticMarkup(<WhyList reasons={[]} />)).toBe('');
  });

  it('runs a command, opens a dialog, opens a storey plan', () => {
    runWhyAction(reasons[0].action!);
    expect(executed).toEqual([{ command: 'view.graphics', args: { id: '3d', category: 'walls', value: null } }]);
    runWhyAction(reasons[1].action!);
    expect(useUi.getState().dialog).toBe('viewRange');
    runWhyAction({ label: 'Open its plan', storeyId: 's2' });
    expect(useUi.getState()).toMatchObject({ view: 'plan', storeyId: 's2' });
  });

  it('fills a phrase after translating it', () => {
    const say = (p: string) => (p === "Cut by this plan's cut plane at {height}." ? 'Tăiat de planul de secționare al acestui plan la {height}.' : p);
    expect(whyText(reasons[1], say)).toMatch(/^Tăiat de planul de secționare al acestui plan la .*1[.,]2/);
  });

  it('names the view in front: a storey plan, the 3D view, none for a sheet', () => {
    useUi.setState({ view: 'plan', storeyId: 's1', planViewId: null });
    expect(whyViewId(new Map())).toBe('plan:s1');
    useUi.setState({ view: '3d', view3dId: null });
    expect(whyViewId(new Map())).toBe('3d');
    useUi.setState({ view: 'sheet' });
    expect(whyViewId(new Map())).toBe('');
  });
});
