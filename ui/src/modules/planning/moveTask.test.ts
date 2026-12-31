import { beforeEach, describe, expect, it, vi } from 'vitest';

const execute = vi.fn(async () => null);
vi.mock('../../engine/session', async (orig) => ({ ...(await orig<typeof import('../../engine/session')>()), execute: (...a: unknown[]) => execute(...(a as [])) }));

const { useUi } = await import('../../app/store');
const { useSession } = await import('../../engine/session');
const { moveDown, moveUp, taskMenuItems } = await import('./schedule');

const task = (id: string) => ({ id, type: 'IfcTask', name: id, props: {} });

describe('a task moved up or down in the Gantt', () => {
  beforeEach(() => {
    execute.mockClear();
    useSession.setState({ nodes: new Map([['t1', task('t1')], ['t2', task('t2')]]) as never });
  });

  it('moves the one task selected by one place, one command', () => {
    useUi.setState({ selected: ['t2'] });
    moveUp();
    expect(execute).toHaveBeenCalledWith('planning.moveTask', { id: 't2', offset: -1 });
    moveDown();
    expect(execute).toHaveBeenLastCalledWith('planning.moveTask', { id: 't2', offset: 1 });
  });

  it('moves nothing with two selected, and its right-click offers the moves only for one', () => {
    useUi.setState({ selected: ['t1', 't2'] });
    moveUp();
    expect(execute).not.toHaveBeenCalled();
    expect(taskMenuItems().map((i) => i.label)).toEqual(['Indent', 'Outdent', 'Delete']);
    useUi.setState({ selected: ['t1'] });
    expect(taskMenuItems().map((i) => i.label)).toEqual(['Move up', 'Move down', 'Indent', 'Outdent', 'Delete']);
  });
});
