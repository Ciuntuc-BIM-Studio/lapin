import { describe, expect, it } from 'vitest';
import type { Diff, DocState } from './protocol';

// The film findings of 06.12.2026: project.open called through the engine (the MCP bridge, Python, a script) loaded the file,
// but the start screen stayed over it with only "Back to …".
const { opensAnotherProject } = await import('./session');
const { projectOpenedHooks } = await import('./projectOpened');
await import('./files');
const { useUi } = await import('../app/store');

const doc = (path: string | null): DocState => ({ canUndo: false, canRedo: false, undoLabel: null, redoLabel: null, dirty: false, path, nodeCount: 0, edgeCount: 0 });
const diff = (reset: boolean, path: string | null): Diff => ({ version: 1, reset, nodes: [], removedNodes: [], render: [], renderRemoved: [], relations: [], removedRelations: [], state: doc(path) });

describe('a project opened through the engine', () => {
  it('is a pushed reset bringing another saved project, not the first snapshot, an edit or the same file again', () => {
    expect(opensAnotherProject(doc('/a.lapin'), diff(true, '/b.lapin'))).toBe(true);
    expect(opensAnotherProject(doc(null), diff(true, '/b.lapin'))).toBe(true);
    expect(opensAnotherProject(null, diff(true, '/b.lapin'))).toBe(false);
    expect(opensAnotherProject(doc('/a.lapin'), diff(false, '/b.lapin'))).toBe(false);
    expect(opensAnotherProject(doc('/a.lapin'), diff(true, '/a.lapin'))).toBe(false);
    expect(opensAnotherProject(doc('/a.lapin'), diff(true, null))).toBe(false);
  });

  it('takes the start screen away as an Open from the interface does, and leaves the workspace and the join screen alone', () => {
    useUi.setState({ screen: 'start' });
    for (const f of projectOpenedHooks) f();
    const s = useUi.getState();
    expect(s.screen).toBe('workspace');
    expect(s.panes[s.pane].view).toBe('plan');
    expect(s.viewTabs.some((t) => t.view === '3d')).toBe(true);
    // Entering again (the interface's own Open after its pushed diff) changes nothing.
    const tabs = s.viewTabs.length;
    for (const f of projectOpenedHooks) f();
    expect(useUi.getState().viewTabs.length).toBe(tabs);
    useUi.setState({ screen: 'join' });
    for (const f of projectOpenedHooks) f();
    expect(useUi.getState().screen).toBe('join');
  });
});
