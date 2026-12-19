import { describe, expect, it } from 'vitest';
import { buildNativeMenu, helpEntries, tidy, toAccelerator, type HelpActions, type NativeDeps, type NativeEntry } from './nativeMenu';
import type { ClassicMenu } from './classicMenuModel';

const noop = () => undefined;
const help: HelpActions = {
  ask: noop, missions: noop, guide: noop, shortcuts: noop, report: noop, forum: noop, forumTopic: noop, community: noop, site: noop, agent: noop, updates: noop,
  languages: [{ id: 'en', name: 'English' }, { id: 'ro', name: 'Română' }], language: 'ro', setLanguage: noop, safeOn: false, safeToggle: noop, resetPreferences: noop,
};
const keys: Record<string, string> = { 'app.save': 'Ctrl+S', 'app.undo': 'Ctrl+Z', 'app.redo': 'Ctrl+Shift+Z', 'app.zoomFit': 'ZF', 'app.grid': 'F7', 'app.preferences': 'Ctrl+,', 'a.alt': 'Alt+B', 'a.bare': 'W', 'a.dup': 'Ctrl+S', 'a.new': 'Ctrl+Shift+N' };
const deps = (over: Partial<NativeDeps> = {}): NativeDeps => ({ appName: 'Lapin', tr: (x, c) => (c ? `${x}|${c}` : `~${x}`), bindingOf: (id) => keys[id], help, about: noop, preferences: noop, quit: noop, ...over });

describe('toAccelerator', () => {
  it('turns Cmd chords and function keys into the menu bar\'s accelerators', () => {
    expect(toAccelerator('Ctrl+S')).toBe('CmdOrCtrl+S');
    expect(toAccelerator('Ctrl+Shift+N')).toBe('CmdOrCtrl+Shift+N');
    expect(toAccelerator('Ctrl+Alt+K')).toBe('CmdOrCtrl+Alt+K');
    expect(toAccelerator('F7')).toBe('F7');
    expect(toAccelerator('Shift+F7')).toBe('Shift+F7');
    expect(toAccelerator('Ctrl+]')).toBe('CmdOrCtrl+]');
  });
  it('leaves what typing or the application menu owns, and what the menu bar cannot hold', () => {
    for (const b of ['Ctrl+A', 'Ctrl+C', 'Ctrl+X', 'Ctrl+V', 'Ctrl+Z', 'Ctrl+Shift+Z', 'Ctrl+Q', 'Ctrl+H', 'Ctrl+M', 'Ctrl+,']) expect(toAccelerator(b), b).toBeUndefined();
    for (const b of ['W', 'Delete', 'Escape', 'Shift+W', 'Alt+B', 'ZF', 'Ctrl+Delete', 'Ctrl+Plus', undefined, '']) expect(toAccelerator(b as string), String(b)).toBeUndefined();
  });
});

describe('tidy', () => {
  it('keeps separators between entries only, and drops empty submenus', () => {
    const item = (id: string): NativeEntry => ({ kind: 'item', id, label: id, enabled: true });
    const out = tidy([{ kind: 'sep' }, item('a'), { kind: 'sep' }, { kind: 'sep' }, { kind: 'sub', label: 'x', items: [] }, { kind: 'sep' }, item('b'), { kind: 'sep' }]);
    expect(out.map((e) => e.kind)).toEqual(['item', 'sep', 'item']);
  });
});

describe('buildNativeMenu', () => {
  const run = { n: 0 };
  const menus: ClassicMenu[] = [
    { id: 'file', label: 'File', entries: [
      { id: 'app.save', label: 'Save', source: 'command', keys: 'app.save', run: () => { run.n++; } },
      { id: 'a.dup', label: 'Duplicate key', source: 'command', keys: 'a.dup', run: noop },
      { sep: true },
      { id: 'a.off', label: 'Off', source: 'command', run: noop, enabled: () => false },
    ] },
    { id: 'edit', label: 'Edit', entries: [
      { id: 'app.undo', label: 'Undo', source: 'command', keys: 'app.undo', run: noop },
      { id: 'app.redo', label: 'Redo', source: 'command', keys: 'app.redo', run: noop },
    ] },
    { id: 'view', label: 'View', entries: [
      { head: 'Display' },
      { id: 'app.grid', label: 'Grid', source: 'command', keys: 'app.grid', run: noop, checked: () => true },
      { id: 'sub:v', label: 'Project A', source: 'sub', ctx: 'tab', items: [{ id: 'p', label: 'Mine', source: 'view', raw: true, run: noop }, { id: 'q', label: 'Wall', source: 'command', run: noop }] },
      { id: 'sub:empty', label: 'Nothing', source: 'sub', items: [] },
    ] },
    { id: 'window', label: 'Window', entries: [{ id: 'app.nextTab', label: 'Next tab', source: 'command', run: noop }] },
    { id: 'help', label: 'Help', entries: [], custom: 'help' },
  ];

  it('makes the menus, their translated labels, accelerators, states, and an id per item that runs it', () => {
    const { spec, runs } = buildNativeMenu(menus, deps());
    expect(spec.menus.map((m) => [m.label, m.role])).toEqual([['File|menu', null], ['Edit|menu', 'edit'], ['View|menu', null], ['Window|menu', 'window'], ['Help|menu', 'help']]);
    const file = spec.menus[0].items as Extract<NativeEntry, { kind: 'item' }>[];
    expect(file[0]).toMatchObject({ label: '~Save', accel: 'CmdOrCtrl+S', enabled: true });
    expect(file[1].accel).toBeUndefined(); // the first item keeps a chord
    expect(file[3]).toMatchObject({ kind: 'item', label: '~Off', enabled: false });
    runs.get(file[0].id)!();
    expect(run.n).toBe(1);
    // The system's own undo chords stay with the text fields.
    expect((spec.menus[1].items as { accel?: string }[]).map((i) => i.accel)).toEqual([undefined, undefined]);
    const view = spec.menus[2].items;
    expect(view[0]).toMatchObject({ kind: 'item', label: '~Display', enabled: false });
    expect(view[1]).toMatchObject({ label: '~Grid', accel: 'F7', checked: true });
    const sub = view[2] as Extract<NativeEntry, { kind: 'sub' }>;
    expect(sub.kind).toBe('sub');
    expect(view.length).toBe(3); // the empty submenu is gone
    expect(sub.items.map((i) => (i as { label: string }).label)).toEqual(['Mine', 'Wall|tab']); // raw names stay; the tab's meaning goes down
  });

  it('has the application menu: its own ids for About, Preferences and Quit, and Cmd+, from the binding', () => {
    let about = 0, quit = 0, prefs = 0;
    const { spec, runs } = buildNativeMenu(menus, deps({ about: () => { about++; }, quit: () => { quit++; }, preferences: () => { prefs++; } }));
    expect(spec.appName).toBe('Lapin');
    expect(spec.app).toMatchObject({ about: '~About Lapin', preferences: '~Preferences…', preferencesAccel: 'CmdOrCtrl+,', quit: '~Quit Lapin', services: '~Services' });
    runs.get('app:about')!(); runs.get('app:quit')!(); runs.get('app:preferences')!();
    expect([about, quit, prefs]).toEqual([1, 1, 1]);
    expect(spec.cut).toBe('Cut|menu');
  });

  it('always has an Edit menu, for the system\'s Cut, Copy and Paste', () => {
    const { spec } = buildNativeMenu(menus.filter((m) => m.id !== 'edit'), deps());
    expect(spec.menus.find((m) => m.role === 'edit')?.items).toEqual([]);
    expect(spec.menus[1].role).toBe('edit');
  });

  it('leaves out a menu the edition has nothing in', () => {
    const { spec } = buildNativeMenu([{ id: 'design', label: 'Design', entries: [] }, ...menus], deps());
    expect(spec.menus.some((m) => m.label.startsWith('Design'))).toBe(false);
  });
});

describe('the Help menu', () => {
  it('lists the same entries as the in-app Help menu, the language ticked, Messages only when it is offered', () => {
    const c = { d: deps(), reg: new (class { runs = new Map<string, () => unknown>(); n = 0; add(f: () => unknown) { const id = `n${this.n++}`; this.runs.set(id, f); return id; } })(), accels: new Set<string>() };
    const list = helpEntries(help, c as never);
    const labels = list.map((e) => (e.kind === 'sep' ? '-' : e.label));
    expect(labels).toEqual(['~Ask Lapin…', '~Interactive missions…', '~User guide', '~Keyboard shortcuts…', '~Report an issue…', '-', '~Forum', '~Ask on the forum…', '~Community (Skool)', '~lapinbim.com', '-', '~Connect an AI agent…', '~Check for updates…', '-', '~Language', '~Troubleshoot']);
    const lang = list.find((e) => e.kind === 'sub' && e.label === '~Language') as Extract<NativeEntry, { kind: 'sub' }>;
    expect(lang.items.map((i) => (i as { checked?: boolean }).checked)).toEqual([false, true]);
    expect(helpEntries({ ...help, messages: noop }, c as never).some((e) => e.kind === 'item' && e.label === '~Messages…')).toBe(true);
  });
});
