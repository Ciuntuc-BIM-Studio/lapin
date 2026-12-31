import { describe, expect, it } from 'vitest';
import {
  initialSettings, PRESETS, presetOf, readWorkspaceFile, visibleTabIds, withNewWorkspace, withPart, withPreset, withTab, withTabMoved, withWorkspace, withWorkspaceCopied, withWorkspaceDeleted, withWorkspaceMoved,
  withWorkspaceRenamed, workspaceFileText, workspaceIds, workspaceName,
} from './interface';

describe('the interface modes', () => {
  it('starts in Comfortable, on the desktop and the web, whatever the window, until the user chooses (decision 2620)', () => {
    expect(initialSettings(null, { web: false, height: 600 })).toMatchObject({ preset: 'comfortable', parts: PRESETS.comfortable, chosen: false });
    expect(initialSettings(null, { web: true, height: 1000 })).toMatchObject({ preset: 'comfortable', chosen: false });
    expect(initialSettings(null, { web: true, height: 700 })).toMatchObject({ preset: 'comfortable', chosen: false });
    expect(initialSettings({ chosen: false, workspace: 'mep' }, { web: false, height: 900 })).toMatchObject({ preset: 'comfortable', workspace: 'mep' });
    // Chosen once: kept, whatever the window.
    expect(initialSettings(withPreset('focus'), { web: true, height: 700 })).toMatchObject({ preset: 'focus', chosen: true });
    expect(initialSettings(withPreset('comfortable'), { web: true, height: 700 })).toMatchObject({ preset: 'comfortable' });
  });

  it('shows both tool rails in every preset (decision 2620): the quick tools docked and the general tools shown', () => {
    for (const p of Object.values(PRESETS)) expect(p).toMatchObject({ quickTools: 'docked', rightRail: 'shown' });
    const first = initialSettings(null, { web: false, height: 900 });
    expect(first.parts).toMatchObject({ quickTools: 'docked', rightRail: 'shown' });
  });

  it('moves users once at revision 4: a start nobody chose is Comfortable; Flow chosen stays Flow with its quick tools docked; the rest is left alone (decision 2620)', () => {
    const at = (parts: object, rev: number, extra: object = {}) => initialSettings({ chosen: true, rev, parts, ...extra }, { web: false, height: 900 });
    const oldFlow = { ...PRESETS.flow, quickTools: 'floating' };
    // The old default, never chosen (stored by a workspace change, chosen false): Comfortable.
    expect(initialSettings({ chosen: false, workspace: 'site', rev: 3, parts: oldFlow }, { web: false, height: 900 })).toMatchObject({ preset: 'comfortable', chosen: false, workspace: 'site' });
    // Flow chosen: Flow, the quick tools docked once; later a floating bar chosen by hand is kept.
    expect(at(oldFlow, 3)).toMatchObject({ preset: 'flow', chosen: true, parts: { quickTools: 'docked', rightRail: 'shown' } });
    expect(at(oldFlow, 0).preset).toBe('flow');
    const floatNow = withPart(withPreset('flow'), 'quickTools', 'floating');
    expect(floatNow.preset).toBe('custom');
    expect(at(floatNow.parts, 4)).toMatchObject({ preset: 'custom', parts: { quickTools: 'floating' } });
    // Compact, Focus and Comfortable chosen: untouched.
    for (const id of ['comfortable', 'compact', 'focus'] as const) expect(at(PRESETS[id], 3)).toMatchObject({ preset: id, parts: PRESETS[id] });
    // Custom parts: untouched, a floating bar in a mix of its own included (only the exact old Flow moves).
    const mine = { ...PRESETS.compact, ribbon: 'large', quickTools: 'off', rows: 'normal' };
    expect(at(mine, 3)).toMatchObject({ preset: 'custom', parts: mine });
    const mixed = { ...oldFlow, hud: 'status' };
    expect(at(mixed, 3)).toMatchObject({ preset: 'custom', parts: { quickTools: 'floating', hud: 'status' } });
    // The workspace and the user's tabs ride along.
    expect(at(oldFlow, 3, { workspace: 'mep' }).workspace).toBe('mep');
  });

  it('docks the quick tools by the browser; a floating bar kept from before is docked once, then kept if chosen again', () => {
    expect(PRESETS.comfortable.quickTools).toBe('docked');
    const old = withPart(withPreset('comfortable'), 'quickTools', 'floating');
    expect(initialSettings(old, { web: false, height: 900 }).parts.quickTools).toBe('docked');
    expect(initialSettings({ ...old, rev: 2 }, { web: false, height: 900 }).parts.quickTools).toBe('floating');
  });

  it('puts the general tools\' rail on with the docked quick tools and the panels, in every preset (Modify left the tabs for it, decision 2450); a setting kept before the rail stays its preset (decision 2430)', () => {
    expect(Object.fromEntries(Object.entries(PRESETS).map(([k, v]) => [k, v.rightRail]))).toEqual({ comfortable: 'shown', compact: 'shown', focus: 'shown', flow: 'shown' });
    for (const id of ['comfortable', 'compact', 'focus', 'flow'] as const) {
      const { rightRail: _gone, ...before } = PRESETS[id];
      expect(initialSettings({ chosen: true, rev: 2, parts: before }, { web: false, height: 900 })).toMatchObject({ preset: id, parts: { rightRail: PRESETS[id].rightRail } });
    }
    const off = withPart(withPreset('comfortable'), 'rightRail', 'off');
    expect(off.preset).toBe('custom');
    expect(initialSettings(JSON.parse(JSON.stringify(off)), { web: false, height: 900 }).parts.rightRail).toBe('off');
    expect(withPart(off, 'rightRail', 'shown').preset).toBe('comfortable');
  });

  it('turns the rail on once for Focus and Flow kept as they were with it off (before revision 3), and leaves a rail hidden by hand', () => {
    const at = (parts: object, rev: number) => initialSettings({ chosen: true, rev, parts }, { web: false, height: 900 });
    for (const id of ['focus', 'flow'] as const) {
      const was = { ...PRESETS[id], rightRail: 'off' };
      expect(at(was, 2)).toMatchObject({ preset: id, parts: { rightRail: 'shown' } });
      expect(at(was, 3).parts.rightRail).toBe('off');
    }
    expect(at({ ...PRESETS.comfortable, rightRail: 'off' }, 2).parts.rightRail).toBe('off');
    expect(at({ ...PRESETS.focus, rightRail: 'off', rows: 'normal' }, 2).parts.rightRail).toBe('off');
  });

  it('shows the tools\' keys while Alt is held by default; Always is a part of its own, and a setting kept before it still reads', () => {
    for (const p of Object.values(PRESETS)) expect(p.keyTips).toBe('alt');
    const always = withPart(withPreset('comfortable'), 'keyTips', 'always');
    expect(always).toMatchObject({ preset: 'custom', parts: { keyTips: 'always' } });
    expect(initialSettings(JSON.parse(JSON.stringify(always)), { web: false, height: 900 }).parts.keyTips).toBe('always');
    expect(withPart(always, 'keyTips', 'alt').preset).toBe('comfortable');
    const { keyTips: _gone, ...before } = PRESETS.comfortable;
    expect(initialSettings({ chosen: true, parts: before }, { web: false, height: 900 })).toMatchObject({ preset: 'comfortable', parts: { keyTips: 'alt' } });
    expect(initialSettings({ chosen: true, parts: { ...before, keyTips: 'sometimes' } }, { web: false, height: 900 }).parts.keyTips).toBe('alt');
  });

  it('sets every part from a preset; a part changed on its own makes it custom, and back', () => {
    const compact = withPreset('compact');
    expect(compact.parts.ribbon).toBe('icons');
    expect(compact.parts.commandLine).toBe('status');
    const custom = withPart(compact, 'ribbon', 'large');
    expect(custom.preset).toBe('custom');
    expect(withPart(custom, 'ribbon', 'icons').preset).toBe('compact');
    expect(presetOf(PRESETS.focus)).toBe('focus');
    expect(presetOf(PRESETS.flow)).toBe('flow');
    expect(PRESETS.flow.quickTools).toBe('docked');
    expect(PRESETS.flow.panels).toBe('bothRail');
  });

  it('reads what was kept, leaving out what it does not know', () => {
    const s = initialSettings({ chosen: true, parts: { ...PRESETS.compact, ribbon: 'huge', quickTools: 'off' } }, { web: false, height: 900 });
    expect(s.parts.ribbon).toBe('large');
    expect(s.parts.quickTools).toBe('off');
    expect(s.preset).toBe('custom');
    expect(initialSettings('garbage', { web: false, height: 900 }).preset).toBe('comfortable');
  });

  // The tabs of the full edition, as the modules give them.
  const TABS = [['draft', 10], ['architecture', 20], ['interior', 25], ['structure', 30], ['wood', 33], ['steel', 34], ['rebar', 35], ['site', 40], ['mep', 45], ['studio', 50], ['annotate', 60], ['manage', 80], ['construction', 84], ['view', 90]].map(([id, order]) => ({ id: id as string, order: order as number }));
  const shown = (s: Parameters<typeof visibleTabIds>[0], tabs = TABS) => visibleTabIds(s, tabs);

  it('shows a workspace\'s tabs in its order, every tab in All, View always, a tab the edition lacks left out', () => {
    const s = withPreset('compact');
    expect(s.workspace).toBe('all');
    expect(shown(s)).toEqual(TABS.map((t) => t.id));
    expect(shown(withWorkspace(s, 'structure'))).toEqual(['draft', 'structure', 'rebar', 'wood', 'steel', 'annotate', 'manage', 'construction', 'view']);
    expect(shown(withWorkspace(s, 'mep'))).toEqual(['draft', 'mep', 'annotate', 'manage', 'construction', 'view']);
    // An edition without Wood and Rebar (Architecture + Structure is lighter still): only what it has.
    expect(shown(withWorkspace(s, 'structure'), TABS.filter((t) => !['wood', 'steel', 'rebar'].includes(t.id)))).toEqual(['draft', 'structure', 'annotate', 'manage', 'construction', 'view']);
    // A workspace and the interface's mode are apart.
    expect(withPart(withWorkspace(s, 'site'), 'ribbon', 'large').workspace).toBe('site');
    expect(withPreset('focus', withWorkspace(s, 'site')).workspace).toBe('site');
  });

  it('makes a workspace the user\'s own when a tab is shown, hidden or moved, and keeps it', () => {
    const arch = withWorkspace(withPreset('comfortable'), 'architecture');
    // Interior is not this office's: hidden, then Structure brought in, in its usual place.
    let mine = withTab(arch, 'interior', false, TABS);
    expect(mine.workspace).toBe('mine');
    expect(shown(mine)).toEqual(['draft', 'architecture', 'studio', 'annotate', 'manage', 'construction', 'view']);
    mine = withTab(mine, 'structure', true, TABS);
    expect(shown(mine)).toEqual(['draft', 'architecture', 'structure', 'studio', 'annotate', 'manage', 'construction', 'view']);
    // Moved: Structure before Architecture; at an end it stays.
    mine = withTabMoved(mine, 'structure', -1, TABS);
    expect(shown(mine).slice(0, 3)).toEqual(['draft', 'structure', 'architecture']);
    expect(withTabMoved(mine, 'draft', -1, TABS)).toBe(mine);
    // View cannot be hidden; another workspace chosen and back, the user's own is still there.
    expect(withTab(mine, 'view', false, TABS)).toBe(mine);
    expect(shown(withWorkspace(withWorkspace(mine, 'all'), 'mine'))).toEqual(shown(mine));
    // Kept and read back; unknown entries left out.
    const back = initialSettings(JSON.parse(JSON.stringify(mine)), { web: false, height: 900 });
    expect(back.workspace).toBe('mine');
    expect(shown(back)).toEqual(shown(mine));
    expect(initialSettings({ chosen: true, parts: PRESETS.compact, workspace: 'kitchen' }, { web: false, height: 900 }).workspace).toBe('all');
  });

  it('reads a workspace kept before tabs were merged with their new ids (decision 367)', () => {
    const s = initialSettings({ chosen: true, parts: PRESETS.compact, workspace: 'mine', mine: ['draft', 'finishes', 'furniture', 'sitework', 'site', 'planning', 'cost', 'view'] }, { web: false, height: 900 });
    expect(s.workspaces).toEqual([{ id: 'mine', name: 'My workspace', tabs: ['draft', 'interior', 'site', 'construction', 'view'], hidden: [] }]);
  });

  it('reads the tabs an older Lapin kept hidden as the user\'s own workspace', () => {
    const s = initialSettings({ chosen: true, parts: PRESETS.compact, hiddenTabs: ['site', 3, 'view', 'mep'] }, { web: false, height: 900 });
    expect(s.workspace).toBe('mine');
    expect(shown(s)).toEqual(TABS.map((t) => t.id).filter((id) => !['site', 'mep'].includes(id)));
    expect(initialSettings(null, { web: false, height: 900 }).workspace).toBe('all');
  });

  describe('several workspaces of the user\'s own (forum topic 539)', () => {
    const env = { web: false, height: 900 };
    const base = () => withWorkspace(withPreset('comfortable'), 'architecture');

    it('keeps the one workspace kept before as the first of them, with its id, its tabs and nothing lost', () => {
      const s = initialSettings({ chosen: true, parts: PRESETS.compact, workspace: 'mine', mine: ['draft', 'site', 'view'] }, env);
      expect(s.workspace).toBe('mine');
      expect(workspaceIds(s)).toEqual(['all', 'beginner', 'architecture', 'structure', 'mep', 'site', 'drafting', 'mine']);
      expect(workspaceName(s, 'mine')).toBe('My workspace');
      expect(shown(s)).toEqual(['draft', 'site', 'view']);
      // A workspace kept as "mine" with every tab but the hidden ones (before workspaces had tab lists).
      const h = initialSettings({ chosen: true, parts: PRESETS.compact, workspace: 'mine', hiddenTabs: ['site'] }, env);
      expect(shown(h)).toEqual(TABS.map((t) => t.id).filter((id) => id !== 'site'));
    });

    it('edits a built-in workspace into My workspace first, then a second edit of another built-in one into a new workspace', () => {
      let s = withTab(base(), 'interior', false, TABS);
      expect(s.workspace).toBe('mine');
      expect(s.workspaces.map((w) => w.name)).toEqual(['My workspace']);
      s = withWorkspace(s, 'mep');
      s = withTab(s, 'annotate', false, TABS);
      expect(s.workspace).not.toBe('mine');
      expect(s.workspaces).toHaveLength(2);
      expect(workspaceName(s, s.workspace)).toBe('MEP (mine)');
      expect(shown(withWorkspace(s, 'mine'))).not.toContain('interior');
      expect(shown(s)).not.toContain('annotate');
    });

    it('adds, renames, copies, moves and deletes workspaces; names stay different', () => {
      const made = withNewWorkspace(base(), 'MEP costing', ['draft', 'construction', 'view']);
      const id = made.id!;
      expect(id).toMatch(/^ws-/);
      let st = made.s;
      expect(shown({ ...st, workspace: id })).toEqual(['draft', 'construction', 'view']);
      st = withNewWorkspace(st, 'mep costing', ['view']).s;
      expect(st.workspaces.map((w) => w.name)).toEqual(['MEP costing', 'mep costing 2']);
      st = withNewWorkspace(st, 'Architecture', ['view']).s;
      expect(st.workspaces[2].name).toBe('Architecture 2');
      st = withWorkspaceRenamed(st, id, 'Costing');
      expect(workspaceName(st, id)).toBe('Costing');
      expect(withWorkspaceRenamed(st, id, '  ')).toBe(st);
      expect(withWorkspaceRenamed(st, 'mep', 'X')).toBe(st);
      const copy = withWorkspaceCopied(st, 'mep', TABS, 'MEP again');
      expect(shown({ ...copy.s, workspace: copy.id! })).toEqual(['draft', 'mep', 'annotate', 'manage', 'construction', 'view']);
      st = withWorkspaceMoved(copy.s, id, 1);
      expect(st.workspaces.map((w) => w.id).indexOf(id)).toBe(1);
      expect(withWorkspaceMoved(st, 'mep', 1)).toBe(st);
      st = withWorkspaceDeleted({ ...st, workspace: id }, id);
      expect(st.workspace).toBe('all');
      expect(st.workspaces.some((w) => w.id === id)).toBe(false);
    });

    it('changes the tabs of the selected workspace in place, not the current one', () => {
      let st = withNewWorkspace(withWorkspace(withPreset('comfortable'), 'all'), 'Costing', ['draft', 'view']).s;
      const id = st.workspaces[0].id;
      st = withTab(st, 'construction', true, TABS, id);
      st = withTabMoved(st, 'construction', -1, TABS, id);
      expect(st.workspace).toBe('all');
      expect(shown({ ...st, workspace: id })).toEqual(['construction', 'draft', 'view']);
    });

    it('keeps them across a save and a read; a workspace that is gone leaves All; builtin ids and repeats are dropped', () => {
      let st = withNewWorkspace(base(), 'A', ['draft', 'view']).s;
      st = withWorkspace(st, st.workspaces[0].id);
      const back = initialSettings(JSON.parse(JSON.stringify(st)), env);
      expect(back.workspaces).toEqual(st.workspaces);
      expect(back.workspace).toBe(st.workspace);
      const odd = initialSettings({ chosen: true, parts: PRESETS.compact, workspace: 'ws-gone', workspaces: [{ id: 'mep', name: 'x', tabs: [] }, { id: 'ws-1', name: 'One', tabs: ['draft'] }, { id: 'ws-1', name: 'Two', tabs: [] }, 5] }, env);
      expect(odd.workspace).toBe('all');
      expect(odd.workspaces.map((w) => w.id)).toEqual(['ws-1']);
    });

    it('writes and reads a workspace file, merged tabs renamed and anything else refused', () => {
      const text = workspaceFileText({ name: 'Costing', tabs: ['draft', 'cost', 'view'], kept: { hotbar: ['a'] } });
      const f = readWorkspaceFile(text)!;
      expect(f.name).toBe('Costing');
      expect(f.tabs).toEqual(['draft', 'construction', 'view']);
      expect(f.kept).toEqual({ hotbar: ['a'] });
      expect(readWorkspaceFile('{"format":"lapin-my-tools"}')).toBeNull();
      expect(readWorkspaceFile('nope')).toBeNull();
    });
  });
});
