import { describe, it } from 'vitest';
import assert from 'node:assert/strict';
import {
  isMacDesktop, wantsNativeMenus, makeNativeMenu, nativeActions, nativeMenuSignature, nativeMenuController,
  type MenuAction, type NativeMenu,
} from './nativeMacMenuModel';

const eligible = { macDesktop: true, chosen: true, main: true, guest: false, safe: false, classic: false, focused: true };

describe('experimental macOS native menus (forum 573)', () => {
  it('requires the macOS desktop, including Apple Silicon, not merely a Mac browser', () => {
    assert.equal(isMacDesktop(true, 'MacIntel'), true);
    assert.equal(isMacDesktop(true, 'Mac arm64'), true);
    assert.equal(isMacDesktop(false, 'MacIntel'), false);
    assert.equal(isMacDesktop(true, 'Win32'), false);
    assert.equal(isMacDesktop(true, 'Linux x86_64'), false);
  });
  it('keeps all other platforms, guest sessions, safe mode, classic menus and detached views unchanged', () => {
    assert.equal(wantsNativeMenus(eligible), true);
    for (const [name, value] of Object.entries(eligible)) {
      assert.equal(wantsNativeMenus({ ...eligible, [name]: !value }), false, name);
    }
  });
  function example(recent = [{ path: '/private/path/A.lapin', label: 'A', run: () => 'A' }]): NativeMenu {
    const a = (id: string, label: string, shown?: () => boolean, enabled?: boolean): MenuAction => ({ id, label, shown, enabled, run: () => id });
    const save = a('file.save', 'Save'), hidden = a('extra.hidden', 'Hidden', () => false), imp = a('file.importIfc', 'Import IFC'), extra = a('extra.import', 'Extension import');
    return makeNativeMenu({
      sections: [
        { ids: ['file.save', { sub: 'Open recent', recent: true }] },
        { ids: [{ sub: 'Import', ids: ['file.importIfc', 'extra.import', 'extra.hidden', 'not-installed'] }, { sub: 'Empty', ids: ['extra.hidden'] }] },
      ],
      actions: new Map([save, hidden, imp, extra].map((x) => [x.id, x])),
      groups: [
        { id: 'edit', label: 'Edit', groups: [[a('app.undo', 'Undo', undefined, false)], [a('app.redo', 'Redo')]] },
        { id: 'project', label: 'Project', groups: [[a('project.info', 'Project information')]] },
        { id: 'tools', label: 'Tools', groups: [[a('app.prefs', 'Preferences')]] },
        { id: 'absent', label: 'Absent', groups: [[]] },
      ],
      recent, t: (s) => 'PT: ' + s,
    });
  }
  it('reuses the same actions, grouping, module visibility, labels and disabled states', () => {
    const model = example();
    assert.deepEqual(model.map((m) => m.id), ['file', 'edit', 'project', 'tools']);
    const actions = nativeActions(model);
    assert.equal(actions.get('file:file.save')?.run(), 'file.save');
    assert.equal(actions.get('file:file.save')?.label, 'PT: Save');
    assert.equal(actions.get('file:extra.import')?.run(), 'extra.import');
    assert.equal(actions.has('file:extra.hidden'), false);
    assert.equal(actions.has('file:not-installed'), false);
    assert.equal(actions.get('edit:app.undo')?.enabled, false);
    assert.equal(actions.get('edit:app.redo')?.enabled, true);
    assert.equal(actions.get('recent:/private/path/A.lapin')?.label, 'A');
    assert.equal(actions.get('recent:/private/path/A.lapin')?.run(), 'A');
    assert.equal(JSON.stringify(model).includes('Empty'), false);
    assert.equal(model[0].entries.filter((e) => e.kind === 'separator').length, 1);
  });
  it('keeps recent project identity when the list is reordered and handles an empty list', () => {
    const a = { path: '/A.lapin', label: 'A', run: () => 'A' };
    const b = { path: '/B.lapin', label: 'B', run: () => 'B' };
    assert.equal(nativeActions(example([a, b])).get('recent:/A.lapin')?.run(), 'A');
    assert.equal(nativeActions(example([b, a])).get('recent:/A.lapin')?.run(), 'A');
    assert.ok(nativeMenuSignature(example([])).includes('No recent projects'));
    assert.notEqual(nativeMenuSignature(example([a, b])), nativeMenuSignature(example([b, a])));
    assert.equal(nativeMenuSignature(example([a])), nativeMenuSignature(example([{ ...a, run: () => 'new closure' }])));
  });

  function port() {
    let current = 'system';
    const closed: string[] = [];
    let fail = false;
    const control = nativeMenuController<string, string>({
      create: async (name) => { if (fail) throw new Error('create failed'); return name; },
      swap: async (name) => { const previous = current; current = name; return previous; },
      defaultMenu: async () => 'default', close: async (name) => { closed.push(name); },
    });
    return { control, current: () => current, closed, fail: () => { fail = true; } };
  }
  it('installs first, updates and restores the original application menu', async () => {
    const p = port();
    assert.equal(await p.control.request('native1'), true);
    assert.equal(p.current(), 'native1');
    assert.equal(await p.control.request('native2'), true);
    assert.equal(p.current(), 'native2');
    assert.ok(p.closed.includes('native1'));
    assert.equal(await p.control.request(null), false);
    assert.equal(p.current(), 'system');
    assert.ok(p.closed.includes('native2'));
  });
  it('leaves the standard menu selected if native creation fails', async () => {
    const p = port();
    p.fail();
    await assert.rejects(p.control.request('broken'));
    assert.equal(p.current(), 'system');
  });
  it('restores the original menu if a refresh fails', async () => {
    const p = port();
    await p.control.request('native1');
    p.fail();
    await assert.rejects(p.control.request('broken'));
    assert.equal(p.current(), 'system');
  });
  it('serializes rapid toggles; a superseded install cannot win', async () => {
    const p = port();
    const first = p.control.request('native1');
    const off = p.control.request(null);
    const last = p.control.request('native2');
    assert.equal(await first, false);
    assert.equal(await off, false);
    assert.equal(await last, true);
    assert.equal(p.current(), 'native2');
    await p.control.request(null);
    assert.equal(p.current(), 'system');
  });
  it('cancels a menu still being created while the window loses focus', async () => {
    let finish!: (menu: string) => void;
    let current = 'system';
    const released: string[] = [];
    const c = nativeMenuController<string, string>({
      create: () => new Promise((resolve) => { finish = resolve; }),
      swap: async (m) => { const previous = current; current = m; return previous; },
      defaultMenu: async () => 'system', close: async (m) => { released.push(m); },
    });
    const install = c.request('native');
    await Promise.resolve();
    const stop = c.request(null);
    finish('native');
    assert.equal(await install, false);
    assert.equal(await stop, false);
    assert.equal(current, 'system');
    assert.deepEqual(released, ['native']);
  });
});
