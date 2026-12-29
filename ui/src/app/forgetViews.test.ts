import { beforeEach, describe, expect, it } from 'vitest';
import { emptyPane, forgetViews, useUi } from './store';

/** A view whose node went leaves no tab and no pane behind (audit 24.12.2026, finding 1). */
describe('forgetViews', () => {
  beforeEach(() => {
    const p = emptyPane('plan');
    useUi.setState({ screen: 'workspace', panes: [p], pane: 0, viewTabs: [], storeyId: 's1', ...p }, true as never);
  });

  it('closes the tab of a deleted section and puts the pane back on a plan', () => {
    useUi.setState({ view: 'plan', storeyId: 's1' });
    useUi.setState({ view: 'drawing', drawingViewId: 'sec1' });
    expect(useUi.getState().viewTabs.some((t) => t.drawingViewId === 'sec1')).toBe(true);
    forgetViews(new Set(['sec1']));
    const s = useUi.getState();
    expect(s.drawingViewId).toBeNull();
    expect(s.view).toBe('plan');
    expect(s.viewTabs.some((t) => t.drawingViewId === 'sec1')).toBe(false);
    expect(s.panes[0].drawingViewId).toBeNull();
  });

  it('forgets a deleted plan view, a 3D view, a sheet and a schedule', () => {
    useUi.setState({ view: 'plan', planViewId: 'pv' });
    forgetViews(new Set(['pv']));
    expect(useUi.getState().planViewId).toBeNull();
    useUi.setState({ view: '3d', view3dId: 'v3' });
    forgetViews(new Set(['v3']));
    expect(useUi.getState().view3dId).toBeNull();
    useUi.setState({ view: 'sheet', sheetId: 'sh' });
    forgetViews(new Set(['sh']));
    expect(useUi.getState().sheetId).toBeNull();
    expect(useUi.getState().view).toBe('plan');
    useUi.setState({ view: 'schedule', scheduleId: 'sc' });
    forgetViews(new Set(['sc']));
    expect(useUi.getState().scheduleId).toBeNull();
    expect(useUi.getState().view).toBe('plan');
  });

  it('leaves other views alone', () => {
    useUi.setState({ view: 'drawing', drawingViewId: 'keep' });
    forgetViews(new Set(['other']));
    expect(useUi.getState().drawingViewId).toBe('keep');
  });

  it('closes the plan tab of a deleted storey (audit 28.12.2026)', () => {
    useUi.setState({ view: 'plan', storeyId: 's1' });
    useUi.setState({ storeyId: 's2' });
    expect(useUi.getState().viewTabs.map((t) => t.storeyId)).toEqual(['s1', 's2']);
    // The storey went (its creation undone, or deleted): the session clears the active storey, then forgets what went.
    useUi.setState({ storeyId: null });
    forgetViews(new Set(['s2']));
    const s = useUi.getState();
    expect(s.viewTabs.some((t) => t.storeyId === 's2')).toBe(false);
    expect(s.view).toBe('plan');
  });
});
