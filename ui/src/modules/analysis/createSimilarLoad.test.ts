/**
 * Create similar on a structural load keeps its zone (the zones work, pull request 258: "keep the zone on create-similar"): the
 * load tool of its kind opens with the load's value, case and zone, so the next load drawn goes into the same zone of the same
 * case; a load of the whole case opens it with no zone, whatever zone the bar held before.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { useSession } from '../../engine/session';
import { useUi } from '../../app/store';

const node = (id: string, type: string, props: NodeDto['props'], name = id): NodeDto =>
  ({ id, type, name, parentId: 's', px: 0, py: 0, props, editable: true, module: null, storeyId: 's' });

const zoned = node('case-q', 'IfcStructuralLoadCase', { code: 'Q-A', zoneGroup: ['L', 'C', 'R'] });
const loads = {
  IfcStructuralPlanarAction: { tool: 'analysis.areaLoad', drawn: { points: [{ x: 0, y: 0 }, { x: 4, y: 0 }, { x: 4, y: 3 }], expect: 'analysis.addAreaLoad' } },
  IfcStructuralCurveAction: { tool: 'analysis.lineLoad', drawn: { points: [{ x: 0, y: 0 }, { x: 4, y: 0 }], expect: 'analysis.addLineLoad' } },
  IfcStructuralPointAction: { tool: 'analysis.pointLoad', drawn: { points: [{ x: 2, y: 1 }], expect: 'analysis.addPointLoad' } },
};

beforeEach(async () => {
  const { useLoadPrefs } = await import('./prefs');
  useUi.setState({ tool: null });
  useSession.setState({ nodes: new Map([[zoned.id, zoned]]) });
  useLoadPrefs.setState({ values: { area: '2', line: '5', point: '10' }, caseId: null, zone: null, also: '' });
});

describe('Create similar on a load', () => {
  it.each(Object.entries(loads))('%s: the load drawn next lies in the same zone of the same case, with the same value', async (cls, { tool, drawn }) => {
    const { similarFor, findTool } = await import('../../platform/modules');
    const load = node('load', cls, { value: -7.5, caseId: 'case-q', zone: 'R' });
    useSession.setState({ nodes: new Map([[zoned.id, zoned], [load.id, load]]) });

    const create = similarFor(load);
    expect(create, cls).not.toBeNull();
    create!();
    expect(useUi.getState().tool).toBe(tool);

    const execute = vi.fn().mockResolvedValue(undefined);
    await findTool(tool)!.complete!({ points: drawn.points }, { storeyId: 'storey', viewId: 'view', execute });
    expect(execute).toHaveBeenCalledTimes(1);
    const [command, args] = execute.mock.calls[0];
    expect(command).toBe(drawn.expect);
    expect(args).toMatchObject({ storeyId: 'storey', value: 7.5, caseId: 'case-q', zone: 'R' });
  }, 120_000);

  it('opens a load of the whole case with no zone, not the one the bar held', async () => {
    const { similarFor, findTool } = await import('../../platform/modules');
    const { useLoadPrefs } = await import('./prefs');
    useLoadPrefs.setState({ caseId: 'case-q', zone: 'C' });
    const whole = node('whole', 'IfcStructuralCurveAction', { value: -3, caseId: 'case-q' });
    useSession.setState({ nodes: new Map([[zoned.id, zoned], [whole.id, whole]]) });

    similarFor(whole)!();
    expect(useUi.getState().tool).toBe('analysis.lineLoad');

    const execute = vi.fn().mockResolvedValue(undefined);
    await findTool('analysis.lineLoad')!.complete!({ points: loads.IfcStructuralCurveAction.drawn.points }, { storeyId: 'storey', viewId: 'view', execute });
    const [, args] = execute.mock.calls[0];
    expect(args).toMatchObject({ value: 3, caseId: 'case-q' });
    expect(args).not.toHaveProperty('zone');
  }, 120_000);
});
