import { afterEach, describe, expect, it } from 'vitest';
import { doubleClickEdit } from './doubleClickEdit';
import { doubleClickHandlers, useScope } from '../platform/scope';
import { setPrefs } from '../app/prefs';
import { useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, parentId: null, px: 0, py: 0, props: props as NodeDto['props'], editable: true, module: 'architecture', storeyId: 's' });
const tick = () => new Promise((r) => setTimeout(r, 0));

describe('a double click opens the element\'s edit mode (forum topic 383, decision 1167)', () => {
  afterEach(() => { useScope.setState({ scope: null }); setPrefs({ doubleClickEdits: true }); });

  it('asks the modules\' handlers in turn with the view it was in, the first that takes it ends it', () => {
    const seen: string[] = [];
    const a = (id: string | null, view: string) => { seen.push(`a:${id}:${view}`); return id === 'slab'; };
    const b = (id: string | null, view: string) => { seen.push(`b:${id}:${view}`); return true; };
    doubleClickHandlers.add(a); doubleClickHandlers.add(b);
    try {
      useSession.setState({ nodes: new Map([['slab', node('slab', 'IfcSlab')], ['wall', node('wall', 'IfcWall')]]) });
      expect(doubleClickEdit('slab', 'plan')).toBe(true);
      expect(seen).toEqual(['a:slab:plan']);
      seen.length = 0;
      expect(doubleClickEdit('wall', '3d')).toBe(true);
      expect(seen).toEqual(['a:wall:3d', 'b:wall:3d']);
    } finally { doubleClickHandlers.delete(a); doubleClickHandlers.delete(b); }
  });

  it('in the 3D view, nothing for an element no module takes', () => {
    useSession.setState({ nodes: new Map([['wall', node('wall', 'IfcWall')]]) });
    expect(doubleClickEdit('wall', '3d')).toBe(false);
    expect(doubleClickEdit(null, '3d')).toBe(false);
  });

  it('leaves an edit mode on a double click on nothing or outside it, as Esc does; not inside it, nor while it holds Esc', async () => {
    useSession.setState({ nodes: new Map([['in', node('in', 'IfcWall')], ['out', node('out', 'IfcWall')]]) });
    let holds = false;
    const scope = { id: 'g', label: 'Group 1', includes: (n: NodeDto) => n.id === 'in', holdsEsc: () => holds };
    useScope.setState({ scope });
    holds = true;
    expect(doubleClickEdit(null, 'plan')).toBe(false);
    expect(useScope.getState().scope).toBe(scope);
    holds = false;
    // Off in the preferences: the mode stays (the old behaviour).
    setPrefs({ doubleClickEdits: false });
    doubleClickEdit(null, '3d');
    await tick();
    expect(useScope.getState().scope).toBe(scope);
    setPrefs({ doubleClickEdits: true });
    expect(doubleClickEdit('out', '3d')).toBe(true);
    await tick();
    expect(useScope.getState().scope).toBeNull();
    useScope.setState({ scope });
    expect(doubleClickEdit(null, 'drawing')).toBe(true);
    await tick();
    expect(useScope.getState().scope).toBeNull();
  });
});

describe('what a double click opens on an architecture element', () => {
  it('a roof\'s or a balcony\'s configurator, a curtain wall\'s panels, a door\'s, window\'s or stair\'s type; nothing on a reference', async () => {
    const { doubleClickAction } = await import('../modules/architecture/doubleClickAction');
    expect(doubleClickAction(node('r', 'IfcRoof'), true)).toBe('roof');
    expect(doubleClickAction(node('b', 'LapinBalcony'), true)).toBe('balcony');
    expect(doubleClickAction(node('c', 'IfcCurtainWall'), true)).toBe('curtainCells');
    expect(doubleClickAction(node('d', 'IfcDoor'), true)).toBe('type');
    expect(doubleClickAction(node('w', 'IfcWindow'), true)).toBe('type');
    expect(doubleClickAction(node('s', 'IfcStair'), true)).toBe('type');
    expect(doubleClickAction(node('r', 'IfcRoof', { reference: true }), true)).toBeNull();
    expect(doubleClickAction({ ...node('r', 'IfcRoof'), editable: false }, true)).toBeNull();
    // A stair drawn by sketch opens its sketch, where the edition has Studio.
    expect(doubleClickAction(node('s', 'IfcStair', { sketch: {} }), true)).toBe('stairSketch');
    expect(doubleClickAction(node('s', 'IfcStair', { sketch: {} }), false)).toBe('type');
    // A straight wall opens its profile (forum topic 487, decision 3101); a curved one, a reference or a wall not editable nothing.
    expect(doubleClickAction(node('x', 'IfcWall'), true)).toBe('wallProfile');
    expect(doubleClickAction(node('x', 'IfcWall', { arc: { bulge: 0.5 } }), true)).toBeNull();
    expect(doubleClickAction(node('x', 'IfcWall', { reference: true }), true)).toBeNull();
    expect(doubleClickAction({ ...node('x', 'IfcWall'), editable: false }, true)).toBeNull();
  });
});

describe('the outlines a double click opens as a sketch', () => {
  it('a floor, a ceiling, an opening, a drawn room, a platform and now a hardscape; not a room found by itself nor a reference', async () => {
    const { isOutlineElement } = await import('../modules/studio/outlineSketch');
    const c = { contour: [[0, 0], [1, 0], [1, 1]] };
    expect(isOutlineElement(node('h', 'LapinHardscape', c))).toBe(true);
    expect(isOutlineElement(node('f', 'IfcSlab', c))).toBe(true);
    expect(isOutlineElement(node('r', 'IfcSpace', { ...c, auto: false }))).toBe(true);
    expect(isOutlineElement(node('r', 'IfcSpace', { ...c, auto: true }))).toBe(false);
    expect(isOutlineElement(node('h', 'LapinHardscape', { ...c, reference: true }))).toBe(false);
  });
});
