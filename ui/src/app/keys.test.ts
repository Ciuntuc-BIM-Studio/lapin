import { describe, expect, it } from 'vitest';
import { carryOut, handleKeydown, keyIntent, openDialog, valueKey, type KeyIntent, type KeyPress, type KeySnapshot } from './keys';
import { claimValue, valueOwner } from './valueOwner';
import { resolveKeymap, type CommandDef } from './shortcuts';
import { useCad } from '../viewport/cad/session';

const cmd = (id: string, defaults: string[], same?: string): CommandDef => ({ id, label: id, category: 'test', defaults, same, run: () => undefined });
const COMMANDS = [
  cmd('app.undo', ['Ctrl+Z']), cmd('app.redo', ['Ctrl+Y', 'Ctrl+Shift+Z']), cmd('app.new', ['Ctrl+N']), cmd('app.open', ['Ctrl+O']),
  cmd('app.copy', ['Ctrl+C']), cmd('app.paste', ['Ctrl+V']), cmd('app.pasteInPlace', ['Ctrl+Shift+V']),
  cmd('app.save', ['Ctrl+S']), cmd('app.saveAs', ['Ctrl+Shift+S']), cmd('app.delete', ['Delete', 'Backspace']),
  cmd('app.ortho', ['F8']), cmd('app.zoomIn', ['Plus', '=']), cmd('app.zoomOut', ['-']), cmd('app.zoomSelection', ['Shift+Z']),
  ...Array.from({ length: 9 }, (_, i) => cmd(`hotbar.${i + 1}`, [String(i + 1)])),
  cmd('app.commandLine', ['Backquote']),
  cmd('architecture.wall', ['WA']), cmd('view.layers', ['VV']), cmd('drafting.dimension', ['DI'], 'DIMALIGNED'), cmd('modify.copy', ['CO'], 'COPY'),
];
const bindings = Object.fromEntries(COMMANDS.map((c) => [c.id, c.defaults ?? []]));
const KEYMAP = resolveKeymap(COMMANDS, bindings, [
  { name: 'DIMALIGNED', command: 'DIMALIGNED' }, { name: 'DIMADD', command: 'DIMADD' }, { name: 'COPY', command: 'COPY' }, { name: 'CO', command: 'COPY' },
]);

const press = (key: string, more: Partial<KeyPress> = {}): KeyPress => ({ key, ctrlKey: false, metaKey: false, shiftKey: false, inField: false, inDialog: false, ...more });
const state = (more: Partial<KeySnapshot> = {}): KeySnapshot => ({
  screen: 'workspace', dialog: null, tool: null, selected: [], buffer: '', step: null, hasLast: false, hotbar: 5,
  keymap: KEYMAP, ...more,
});

describe('keyIntent', () => {
  it('Ctrl+C copies elements only when some are selected, else it is the browser\'s text copy; a field keeps both keys (forum topic 435)', () => {
    const c = press('c', { ctrlKey: true, code: 'KeyC' });
    expect(keyIntent(c, state({ selected: ['w1'] }))).toEqual({ kind: 'command', id: 'app.copy' });
    expect(keyIntent(c, state())).toBeNull();
    expect(keyIntent({ ...c, inField: true }, state({ selected: ['w1'] }))).toBeNull();
    expect(keyIntent(press('v', { ctrlKey: true, code: 'KeyV' }), state())).toEqual({ kind: 'command', id: 'app.paste' });
    expect(keyIntent(press('V', { ctrlKey: true, shiftKey: true, code: 'KeyV' }), state())).toEqual({ kind: 'command', id: 'app.pasteInPlace' });
    expect(keyIntent(press('v', { ctrlKey: true, code: 'KeyV', inField: true }), state())).toBeNull();
  });

  it('Backspace takes a point back while a tool has points placed and nothing is typed (issue 206)', () => {
    const drawing = (more: Partial<KeySnapshot> = {}) => state({ tool: 'architecture.wall', chainBack: true, ...more });
    expect(keyIntent(press('Backspace'), drawing())).toEqual({ kind: 'chainBack' });
    // Even over a selection, which Backspace would otherwise delete.
    expect(keyIntent(press('Backspace'), drawing({ selected: ['w1'] }))).toEqual({ kind: 'chainBack' });
    // Typing keeps its Backspace: the live box, the command line, a 3D value, a running command.
    expect(keyIntent(press('Backspace'), drawing({ live: { active: true, text: '24', typed: true } }))).toEqual({ kind: 'liveBack' });
    expect(keyIntent(press('Backspace'), drawing({ live: { active: true, text: '', typed: true } }))).not.toEqual({ kind: 'chainBack' });
    expect(keyIntent(press('Backspace'), drawing({ buffer: 'WA' }))).toEqual({ kind: 'backspace' });
    expect(keyIntent(press('Backspace'), drawing({ step: { want: 'point' } }))).not.toEqual({ kind: 'chainBack' });
    expect(keyIntent(press('Backspace'), drawing({ value: { text: '3' } }))).toEqual({ kind: 'valueBack' });
    // Inside a field it is the field's; with no points placed it deletes the selection as before.
    expect(keyIntent(press('Backspace', { inField: true }), drawing())).toBeNull();
    expect(keyIntent(press('Backspace'), state({ tool: 'architecture.wall', selected: ['w1'] }))).toEqual({ kind: 'command', id: 'app.delete' });
  });

  it('leaves fields, the start screen and unknown keys alone', () => {
    expect(keyIntent(press('Delete', { inField: true }), state({ selected: ['w1'] }))).toBeNull();
    expect(keyIntent(press('Delete'), state({ screen: 'start', selected: ['w1'] }))).toBeNull();
    expect(keyIntent(press('F7'), state())).toBeNull();
    expect(keyIntent(press('ArrowUp'), state())).toBeNull();
  });

  it('goes back to the open project on Escape from the start screen, and only then', () => {
    expect(keyIntent(press('Escape'), state({ screen: 'start', project: true }))).toEqual({ kind: 'backToProject' });
    expect(keyIntent(press('Escape'), state({ screen: 'start' }))).toBeNull();
    expect(keyIntent(press('Escape', { inField: true }), state({ screen: 'start', project: true }))).toBeNull();
    expect(keyIntent(press('Escape'), state({ screen: 'start', project: true, dialog: 'join' }))).toBeNull();
    expect(keyIntent(press('Escape'), state({ project: true }))).toBeNull();
  });

  it('gives the keys to an open dialog: Escape closes it, saving still works, nothing reaches the model', () => {
    const open = state({ dialog: 'materials', selected: ['w1'] });
    expect(keyIntent(press('Escape'), open)).toEqual({ kind: 'closeDialog' });
    expect(keyIntent(press('Delete'), open)).toBeNull();
    expect(keyIntent(press('Backspace'), open)).toBeNull();
    expect(keyIntent(press('w'), open)).toBeNull();
    expect(keyIntent(press('Enter'), open)).toBeNull();
    expect(keyIntent(press('s', { metaKey: true }), open)).toEqual({ kind: 'command', id: 'app.save' });
    expect(keyIntent(press('z', { metaKey: true }), open)).toBeNull();
    // A dialog that keeps its own state (not the store's): the keys still stay with it.
    expect(keyIntent(press('Delete', { inDialog: true }), state({ selected: ['w1'] }))).toBeNull();
    expect(keyIntent(press('Escape', { inDialog: true }), state())).toBeNull();
  });

  it('closes a dialog on Escape from inside one of its fields, unless an input method is composing', () => {
    const open = state({ dialog: 'materials' });
    expect(keyIntent(press('Escape', { inField: true, inDialog: true }), open)).toEqual({ kind: 'closeDialog' });
    expect(keyIntent(press('Escape', { inField: true, inDialog: true, composing: true }), open)).toBeNull();
    expect(keyIntent(press('Escape', { inField: true }), state())).toBeNull();
    expect(keyIntent(press('a', { inField: true, inDialog: true }), open)).toBeNull();
  });

  it('does not let a dialog id with nothing on the screen hold the keys', () => {
    expect(openDialog('materials', true)).toBe('materials');
    expect(openDialog('materials', false)).toBeNull();
    expect(openDialog(null, true)).toBeNull();
    expect(keyIntent(press('Delete'), state({ dialog: openDialog('gone', false), selected: ['w1'] }))).toEqual({ kind: 'command', id: 'app.delete' });
  });

  it('runs the Ctrl/Cmd shortcuts', () => {
    expect(keyIntent(press('z', { ctrlKey: true }), state())).toEqual({ kind: 'command', id: 'app.undo' });
    expect(keyIntent(press('Z', { metaKey: true, shiftKey: true }), state())).toEqual({ kind: 'command', id: 'app.redo' });
    expect(keyIntent(press('y', { ctrlKey: true }), state())).toEqual({ kind: 'command', id: 'app.redo' });
    expect(keyIntent(press('n', { metaKey: true }), state())).toEqual({ kind: 'command', id: 'app.new' });
    expect(keyIntent(press('o', { metaKey: true }), state())).toEqual({ kind: 'command', id: 'app.open' });
    expect(keyIntent(press('s', { metaKey: true, shiftKey: true }), state())).toEqual({ kind: 'command', id: 'app.saveAs' });
    expect(keyIntent(press('k', { metaKey: true }), state())).toBeNull();
  });

  it('deletes the selection, but Backspace edits the command line first', () => {
    expect(keyIntent(press('Delete'), state({ selected: ['w1', 'w2'] }))).toEqual({ kind: 'command', id: 'app.delete' });
    expect(keyIntent(press('Delete'), state())).toBeNull();
    expect(keyIntent(press('Backspace'), state({ selected: ['w1'] }))).toEqual({ kind: 'command', id: 'app.delete' });
    expect(keyIntent(press('Backspace'), state({ selected: ['w1'], buffer: '12' }))).toEqual({ kind: 'backspace' });
  });

  it('types into the command line and starts a tool on its two letters', () => {
    expect(keyIntent(press('w'), state())).toEqual({ kind: 'type', buffer: 'w' });
    expect(keyIntent(press('a'), state({ buffer: 'w' }))).toEqual({ kind: 'command', id: 'architecture.wall' });
    expect(keyIntent(press('A'), state({ buffer: 'W' }))).toEqual({ kind: 'command', id: 'architecture.wall' });
    expect(keyIntent(press('x'), state({ buffer: 'w' }))).toEqual({ kind: 'type', buffer: 'wx' });
    // While a command runs, its letters are input, not shortcuts.
    expect(keyIntent(press('a'), state({ buffer: 'w', step: { want: 'point' } }))).toEqual({ kind: 'type', buffer: 'wa' });
    expect(keyIntent(press('@'), state({ step: { want: 'point' } }))).toEqual({ kind: 'type', buffer: '@' });
    expect(keyIntent(press(' '), state({ step: { want: 'text' }, buffer: 'ab' }))).toEqual({ kind: 'type', buffer: 'ab ' });
    expect(keyIntent(press('!'), state())).toBeNull();
  });

  it('waits on letters a longer command starts with, and runs at once when only its own command does', () => {
    // DI: DIMADD starts with it too, so it waits (typing on writes DIMADD).
    expect(keyIntent(press('i'), state({ buffer: 'd' }))).toEqual({ kind: 'pending', id: 'drafting.dimension', buffer: 'di' });
    expect(keyIntent(press('m'), state({ buffer: 'di' }))).toEqual({ kind: 'type', buffer: 'dim' });
    // CO: only COPY, which is the command itself.
    expect(keyIntent(press('o'), state({ buffer: 'c' }))).toEqual({ kind: 'command', id: 'modify.copy' });
    // After something else was typed, the letters are not a shortcut.
    expect(keyIntent(press('a'), state({ buffer: '2w' }))).toEqual({ kind: 'type', buffer: '2wa' });
  });

  it('gives a step with its own Space (a symbol turning) the Space, and Enter and Esc finish it', () => {
    const placing = state({ step: { want: 'point', space: true } });
    expect(keyIntent(press(' '), placing)).toEqual({ kind: 'stepSpace' });
    expect(keyIntent(press('Enter'), placing)).toEqual({ kind: 'submit' });
    expect(keyIntent(press('Escape'), placing)).toEqual({ kind: 'cancel' });
    // Typed text goes on as before.
    expect(keyIntent(press(' '), state({ buffer: 'r', step: { want: 'point', space: true } }))).toEqual({ kind: 'submit' });
  });

  it('submits with Enter or Space, except when a plan gesture or nothing is waiting', () => {
    expect(keyIntent(press('Enter'), state({ buffer: 'line' }))).toEqual({ kind: 'submit' });
    expect(keyIntent(press(' '), state({ hasLast: true }))).toEqual({ kind: 'submit' });
    expect(keyIntent(press('Enter'), state())).toBeNull();
    expect(keyIntent(press('Enter'), state({ hasLast: true, tool: 'architecture.slab' }))).toBeNull();
    expect(keyIntent(press('Enter'), state({ step: { want: 'point' }, tool: 'architecture.slab' }))).toEqual({ kind: 'submit' });
  });

  it('zooms the view in front with + and −, and to the selection with Shift+Z, only while nothing is typed', () => {
    expect(keyIntent(press('+'), state())).toEqual({ kind: 'command', id: 'app.zoomIn' });
    expect(keyIntent(press('='), state())).toEqual({ kind: 'command', id: 'app.zoomIn' });
    expect(keyIntent(press('-'), state())).toEqual({ kind: 'command', id: 'app.zoomOut' });
    expect(keyIntent(press('Z', { shiftKey: true }), state({ selected: ['w1'] }))).toEqual({ kind: 'command', id: 'app.zoomSelection' });
    // A minus inside a running command is the start of a coordinate; a Z is typed.
    expect(keyIntent(press('-'), state({ step: { want: 'point' } }))).toEqual({ kind: 'type', buffer: '-' });
    expect(keyIntent(press('+'), state({ buffer: '@2' }))).toEqual({ kind: 'type', buffer: '@2+' });
    expect(keyIntent(press('z'), state())).toEqual({ kind: 'type', buffer: 'z' });
  });

  it("gives a drawing tool its option letters once a point is placed (an MEP run's F, C, W, E), not the shortcuts", () => {
    const drawing = (text = '', more: Partial<KeySnapshot> = {}) => state({ tool: 'mep.run', toolLetters: 'FCWE', live: { active: true, owner: 'tool', text, typed: !!text }, ...more });
    expect(keyIntent(press('c'), drawing())).toEqual({ kind: 'toolLetter', key: 'C' });
    expect(keyIntent(press('W'), drawing())).toEqual({ kind: 'toolLetter', key: 'W' });
    expect(keyIntent(press('e'), drawing())).toEqual({ kind: 'toolLetter', key: 'E' });
    // After a typed length a unit's letter is the unit's (2400c: cm, 10f: ft); a letter the tool does not take goes on as before.
    expect(keyIntent(press('c'), drawing('2400'))).toEqual({ kind: 'liveType', key: 'c' });
    expect(keyIntent(press('w'), drawing('2400'))).toEqual({ kind: 'toolLetter', key: 'W' });
    expect(keyIntent(press('a'), drawing())).toEqual({ kind: 'type', buffer: 'a' });
    // Before the first point (no box) and with Shift, the letters are the shortcuts' (WA: Wall).
    expect(keyIntent(press('w'), state({ tool: 'mep.run', toolLetters: 'FCWE' }))).toEqual({ kind: 'type', buffer: 'w' });
    expect(keyIntent(press('W', { shiftKey: true }), drawing())).not.toEqual({ kind: 'toolLetter', key: 'W' });
    // Something typed on the command line keeps the letters there.
    expect(keyIntent(press('c'), drawing('', { buffer: 'W' }))).toEqual({ kind: 'type', buffer: 'Wc' });
  });

  it('sends digits to the live length while a segment is drawn and the command line is empty', () => {
    const live = (text = '', typed = false) => state({ live: { active: true, text, typed }, hotbar: 9 });
    expect(keyIntent(press('3'), live())).toEqual({ kind: 'liveType', key: '3' });
    expect(keyIntent(press('.'), live('3'))).toEqual({ kind: 'liveType', key: '.' });
    expect(keyIntent(press('m'), live('3'))).toEqual({ kind: 'liveType', key: 'm' });
    expect(keyIntent(press('m'), live())).toEqual({ kind: 'type', buffer: 'm' });
    expect(keyIntent(press('-'), live())).toEqual({ kind: 'command', id: 'app.zoomOut' });
    expect(keyIntent(press('Tab'), live())).toEqual({ kind: 'liveFocus' });
    // A rectangle: Space switches length/angle with width/height; a comma in width/height goes on to the height; elsewhere Space is not the box's.
    const rect = (mode: 'polar' | 'rect') => state({ live: { active: true, text: '2000', typed: true, rect: true, mode }, hotbar: 9 });
    expect(keyIntent(press(' '), rect('polar'))).toEqual({ kind: 'liveMode' });
    expect(keyIntent(press(','), rect('rect'))).toEqual({ kind: 'liveFocus', field: 'ang' });
    expect(keyIntent(press(','), rect('polar'))).toEqual({ kind: 'liveType', key: ',' });
    expect(keyIntent(press(' '), live())).not.toEqual({ kind: 'liveMode' });
    // A negative width or height can be typed from an empty field in width/height (elsewhere a minus is zoom out).
    expect(keyIntent(press('-'), state({ live: { active: true, text: '', typed: false, rect: true, mode: 'rect' }, hotbar: 9 }))).toEqual({ kind: 'liveType', key: '-' });
    expect(keyIntent(press('<'), live('2400'))).toEqual({ kind: 'liveFocus', field: 'ang' });
    expect(keyIntent(press('Enter'), live('2400', true))).toEqual({ kind: 'liveCommit' });
    expect(keyIntent(press('Escape'), live('2400', true))).toEqual({ kind: 'liveClear' });
    expect(keyIntent(press('Backspace'), live('24', true))).toEqual({ kind: 'liveBack' });
    // A unit after the length, typed out in full.
    for (const typed of ['2400mm', '240cm', '24dm', '2.4m', '96in', '10ft', "10'", '42"', "3'6\""]) {
      let text = '';
      for (const k of typed) {
        expect(keyIntent(press(k), live(text, !!text)), `${typed} at ${text}`).toEqual({ kind: 'liveType', key: k });
        text += k;
      }
    }
    expect(keyIntent(press('M'), live('2400m'))).toEqual({ kind: 'liveType', key: 'm' });
    // Not a unit: the command line's.
    expect(keyIntent(press('x'), live('2400'))).toEqual({ kind: 'type', buffer: 'x' });
    expect(keyIntent(press('m'), live('2400mm'))).toEqual({ kind: 'type', buffer: 'm' });
    expect(keyIntent(press('"'), live("3'"))).toBeNull();
    // Something on the command line (@2,3): the digits stay there.
    expect(keyIntent(press('3'), state({ live: { active: true, text: '', typed: false }, buffer: '@2,' }))).toEqual({ kind: 'type', buffer: '@2,3' });
  });

  it('cancels a running command with Escape, toggles with the F keys, picks the hotbar with digits', () => {
    expect(keyIntent(press('Escape'), state({ step: { want: 'point' } }))).toEqual({ kind: 'cancel' });
    expect(keyIntent(press('Escape'), state())).toBeNull();
    // Nothing running: Esc lets the selection go (after a tool ends, not with it).
    expect(keyIntent(press('Escape'), state({ selected: ['w1'] }))).toEqual({ kind: 'deselect' });
    expect(keyIntent(press('Escape'), state({ selected: ['w1'], tool: 'architecture.wall' }))).toBeNull();
    expect(keyIntent(press('Escape'), state({ selected: ['w1'], buffer: 'ab' }))).toEqual({ kind: 'cancel' });
    expect(keyIntent(press('Escape'), state({ selected: ['w1'], step: { want: 'point' } }))).toEqual({ kind: 'cancel' });
    expect(keyIntent(press('Escape'), state({ selected: ['w1'], dialog: 'x' }))).toEqual({ kind: 'closeDialog' });
    expect(keyIntent(press('F8'), state())).toEqual({ kind: 'command', id: 'app.ortho' });
    expect(keyIntent(press('3'), state())).toEqual({ kind: 'command', id: 'hotbar.3' });
    expect(keyIntent(press('9'), state())).toBeNull();
    expect(keyIntent(press('3'), state({ buffer: '1' }))).toEqual({ kind: 'type', buffer: '13' });
  });
});

describe('imperial fractions typed at the cursor and on the command line (forum topic 547)', () => {
  const typeAll = (typed: string, snap: (text: string) => KeySnapshot) => {
    let text = '';
    for (const k of typed) {
      const i = keyIntent(press(k), snap(text));
      expect(i, `${typed} at "${text}"`).toEqual({ kind: 'liveType', key: k });
      text += k;
    }
  };
  it('takes the slash, the space of a mixed number and the marks in the live box of a project in feet and inches', () => {
    const live = (text: string) => state({ live: { active: true, text, typed: !!text }, hotbar: 9, imperial: true });
    for (const t of ['9/16"', "3'-4 1/2\"", '5 3/8', "5' 6-1/2\"", "5'6.5\"", '1/2']) typeAll(t, live);
  });
  it('leaves a metric project as it was: no slash, Space not the box\'s', () => {
    const live = (text: string) => state({ live: { active: true, text, typed: !!text }, hotbar: 9 });
    expect(keyIntent(press('/'), live('9'))).not.toEqual({ kind: 'liveType', key: '/' });
    expect(keyIntent(press(' '), live('5'))).not.toEqual({ kind: 'liveType', key: ' ' });
  });
  it('a rectangle keeps Space for its mode; a 3D value takes the space of a mixed number', () => {
    expect(keyIntent(press(' '), state({ live: { active: true, text: '5', typed: true, rect: true, mode: 'polar' }, hotbar: 9, imperial: true }))).toEqual({ kind: 'liveMode' });
    expect(keyIntent(press(' '), state({ value: { text: '5' }, hotbar: 9, imperial: true }))).toEqual({ kind: 'valueType', key: ' ' });
    expect(keyIntent(press(' '), state({ value: { text: '5' }, hotbar: 9 }))).not.toEqual({ kind: 'valueType', key: ' ' });
  });
  it('the command line takes the slash and the marks in a project in feet and inches', () => {
    let buffer = '@';
    for (const k of "3'-4/2\"") {
      const i = keyIntent(press(k), state({ buffer, step: { want: 'point' }, imperial: true }));
      buffer += k;
      expect(i).toEqual({ kind: 'type', buffer });
    }
    expect(keyIntent(press('/'), state({ buffer: '@3', step: { want: 'point' } }))).toBeNull();
  });
});

describe('a value a 3D tool waits for (decision 378)', () => {
  /** A keydown on the window with no field focused (target: the page), through the real handler. */
  const keydown = (key: string, did: KeyIntent[]) => {
    let prevented = false;
    handleKeydown({ key, code: '', ctrlKey: false, metaKey: false, shiftKey: false, altKey: false, defaultPrevented: false, target: null, preventDefault: () => { prevented = true; } },
      () => state({ hotbar: 9, value: (() => { const o = valueOwner(); return o ? { text: o.text() } : null; })() }),
      (i) => { did.push(i); if (i.kind.startsWith('value')) carryOut(i); });
    return prevented;
  };

  it('takes "600" after a Line\'s first point: the value has it, no quick tool starts, no character is lost', () => {
    let text = '';
    let entered = 0;
    const release = claimValue({ text: () => text, set: (t) => { text = t; }, enter: () => { entered++; } });
    const did: KeyIntent[] = [];
    for (const k of ['6', '0', '0']) expect(keydown(k, did)).toBe(true);
    expect(text).toBe('600');
    expect(did.some((i) => i.kind === 'command')).toBe(false);
    // A length with its unit, a pair, an angle, a CAD point, a radius; Backspace and Enter.
    for (const k of ['m', 'm', ',', '3', '0', '0']) keydown(k, did);
    expect(text).toBe('600mm,300');
    keydown('Backspace', did);
    expect(text).toBe('600mm,30');
    keydown('Enter', did);
    expect(entered).toBe(1);
    release();
    // Let go: the digit is a quick tool again.
    const after: KeyIntent[] = [];
    keydown('6', after);
    expect(after).toEqual([{ kind: 'command', id: 'hotbar.6' }]);
  });

  it('types = into the live length only while an end grip is kept on its line (decision 865); Tab, < and Alt unchanged', () => {
    const locked = (text = '') => state({ live: { active: true, text, typed: !!text, lock: true }, hotbar: 9 });
    expect(keyIntent(press('='), locked())).toEqual({ kind: 'liveType', key: '=' });
    expect(keyIntent(press('='), locked('3'))).not.toEqual({ kind: 'liveType', key: '=' });
    expect(keyIntent(press('='), state({ live: { active: true, text: '', typed: false }, hotbar: 9 }))).not.toEqual({ kind: 'liveType', key: '=' });
    expect(keyIntent(press('-'), locked())).toEqual({ kind: 'command', id: 'app.zoomOut' });
    expect(keyIntent(press('Tab'), locked())).toEqual({ kind: 'liveFocus' });
    expect(keyIntent(press('<'), locked('2400'))).toEqual({ kind: 'liveFocus', field: 'ang' });
    expect(keyIntent(press('Alt'), locked())).not.toEqual({ kind: 'liveType', key: 'Alt' });
  });

  it('knows a value\'s keys', () => {
    for (const k of ['0', '9', '.', ',', '-', '+', '<', '@', ';', '*', '/']) expect(valueKey('', k), k).toBe(true);
    expect(valueKey('', 'r')).toBe(true);
    expect(valueKey('300', 'r')).toBe(false);
    expect(valueKey('1200', 'x')).toBe(true);
    expect(valueKey('', 'x')).toBe(false);
    expect(valueKey('25', 'c')).toBe(true);
    expect(valueKey('', 'l')).toBe(false);
    expect(valueKey('', 'Enter')).toBe(false);
  });

  it('leaves a focused box its own keys, and the command line its typed text', () => {
    const release = claimValue({ text: () => '', set: () => undefined, enter: () => undefined });
    expect(keyIntent(press('6', { inField: true }), state({ value: { text: '' } }))).toBeNull();
    expect(keyIntent(press('6'), state({ value: { text: '' }, buffer: 'L' }))).toEqual({ kind: 'type', buffer: 'L6' });
    release();
  });
  it('gives Space to a tool that takes it, unless something is typed', () => {
    expect(keyIntent(press(' '), state({ tool: 'architecture.door', toolSpace: true }))).toEqual({ kind: 'toolSpace' });
    expect(keyIntent(press(' '), state({ tool: 'architecture.door', toolSpace: true, buffer: 'WA' }))?.kind).toBe('submit');
    expect(keyIntent(press(' '), state({ tool: 'architecture.wall', toolSpace: false }))).toBeNull();
  });
});

describe('the command line, letters off, and the user\'s aliases (decision 473)', () => {
  it('with the letter shortcuts off, letters are typed and never run a tool by themselves', () => {
    expect(keyIntent(press('w'), state({ letters: false }))).toEqual({ kind: 'type', buffer: 'w' });
    expect(keyIntent(press('a'), state({ letters: false, buffer: 'w' }))).toEqual({ kind: 'type', buffer: 'wa' });
    expect(keyIntent(press('Enter'), state({ letters: false, buffer: 'wa' }))).toEqual({ kind: 'submit' });
    expect(keyIntent(press('w'), state())).toEqual({ kind: 'type', buffer: 'w' });
    expect(keyIntent(press('a'), state({ buffer: 'w' }))).toEqual({ kind: 'command', id: 'architecture.wall' });
  });

  it('leaves the chords and the quick tools alone when the letters are off', () => {
    expect(keyIntent(press('z', { ctrlKey: true }), state({ letters: false }))).toEqual({ kind: 'command', id: 'app.undo' });
    expect(keyIntent(press('3'), state({ letters: false }))).toEqual({ kind: 'command', id: 'hotbar.3' });
    expect(keyIntent(press('F8'), state({ letters: false }))).toEqual({ kind: 'command', id: 'app.ortho' });
  });

  it('the ` key is found by its place, whatever character the layout types, and toggles the mode', () => {
    expect(keyIntent(press('`', { code: 'Backquote' }), state())).toEqual({ kind: 'cmdMode' });
    expect(keyIntent(press('Dead', { code: 'Backquote' }), state())).toEqual({ kind: 'cmdMode' });
    expect(keyIntent(press('~', { code: 'Backquote', shiftKey: true }), state())).toEqual({ kind: 'cmdMode' });
    expect(keyIntent(press('`', { code: 'Backquote' }), state({ takeAll: true, buffer: 'DI' }))).toEqual({ kind: 'cmdMode' });
    expect(keyIntent(press('`', { code: 'Backquote', inField: true }), state())).toBeNull();
  });

  it('in the mode, every key goes to the command line: no sequence, no quick tool', () => {
    const on = { takeAll: true };
    expect(keyIntent(press('w'), state(on))).toEqual({ kind: 'type', buffer: 'w' });
    expect(keyIntent(press('a'), state({ ...on, buffer: 'w' }))).toEqual({ kind: 'type', buffer: 'wa' });
    expect(keyIntent(press('3'), state(on))).toEqual({ kind: 'type', buffer: '3' });
    expect(keyIntent(press('-'), state(on))).toEqual({ kind: 'type', buffer: '-' });
    expect(keyIntent(press('Enter'), state({ ...on, buffer: 'wa' }))).toEqual({ kind: 'submit' });
    expect(keyIntent(press('Backspace'), state({ ...on, selected: ['w1'] }))).toBeNull();
    expect(keyIntent(press('Escape'), state(on))).toEqual({ kind: 'cancel' });
    expect(keyIntent(press('Enter'), state(on))).toEqual({ kind: 'cancel' });
    // Chords are the app's still.
    expect(keyIntent(press('z', { ctrlKey: true }), state(on))).toEqual({ kind: 'command', id: 'app.undo' });
  });

  it('the mode stays while a command asks for input, and a value or live length goes to the line', () => {
    expect(keyIntent(press('5'), state({ takeAll: true, step: { want: 'point' }, value: { text: '' } }))).toEqual({ kind: 'type', buffer: '5' });
    expect(keyIntent(press('5'), state({ takeAll: true, step: { want: 'point' }, live: { active: true, text: '', typed: false } }))).toEqual({ kind: 'type', buffer: '5' });
  });

  it('carries the mode out: toggled by the key, left by Esc', () => {
    useCad.setState({ takeAll: false, buffer: '', step: null });
    carryOut({ kind: 'cmdMode' });
    expect(useCad.getState().takeAll).toBe(true);
    carryOut({ kind: 'cancel' });
    expect(useCad.getState().takeAll).toBe(false);
  });

  it('a user alias that is a shortcut, or starts one, makes the shortcut wait', () => {
    const aliases = { WAL: 'cad:LINE', VV: 'cad:LAYER', ON: 'cad:MOVE' };
    const map = resolveKeymap(COMMANDS, bindings, [{ name: 'COPY', command: 'COPY' }], aliases);
    expect(map.waits.WA).toBe(true);
    expect(map.waits.VV).toBe(true);
    expect(map.waits.DI).toBeUndefined();
    expect(keyIntent(press('a'), state({ buffer: 'w', keymap: map }))).toEqual({ kind: 'pending', id: 'architecture.wall', buffer: 'wa' });
    // Typing on reaches the alias.
    expect(keyIntent(press('l'), state({ buffer: 'wa', keymap: map }))).toEqual({ kind: 'type', buffer: 'wal' });
    // An alias that is the same command as the shortcut does not make it wait.
    const same = resolveKeymap(COMMANDS, bindings, [{ name: 'COPY', command: 'COPY' }], { CO: 'cad:COPY' });
    expect(same.waits.CO).toBeUndefined();
    // Another command with those letters does.
    expect(resolveKeymap(COMMANDS, bindings, [], { CO: 'cad:LINE' }).waits.CO).toBe(true);
  });
});

describe('Tab in the workspace (forum #125)', () => {
  it('runs the Tab command even while a tool step is waiting, unless something is typed', () => {
    const map = resolveKeymap([cmd('app.togglePanels', ['Tab'])], { 'app.togglePanels': ['Tab'] });
    expect(keyIntent(press('Tab'), state({ keymap: map, step: { want: 'point' } }))).toEqual({ kind: 'command', id: 'app.togglePanels' });
    expect(keyIntent(press('Tab'), state({ keymap: map, buffer: 'L', step: { want: 'point' } }))).toBeNull();
  });

  it('prevents browser UI focus navigation on Tab in the workspace when unbound, but leaves fields and dialogs alone', () => {
    const emptyMap = resolveKeymap([], {});
    const send = (target: HTMLElement | null, s: KeySnapshot) => {
      let prevented = false;
      handleKeydown({ key: 'Tab', code: 'Tab', ctrlKey: false, metaKey: false, shiftKey: false, altKey: false, defaultPrevented: false, target, preventDefault: () => { prevented = true; } }, () => s, () => undefined);
      return prevented;
    };
    expect(send(null, state({ keymap: emptyMap }))).toBe(true);
    expect(send(null, state({ keymap: emptyMap, dialog: 'shortcuts' }))).toBe(false);
    expect(send({ closest: () => ({}) } as unknown as HTMLElement, state({ keymap: emptyMap }))).toBe(false);
  });
});

describe('Shift+Tab while a tool picks (forum topic 149)', () => {
  const map = resolveKeymap([cmd('app.pickCycleBack', ['Shift+Tab'])], { 'app.pickCycleBack': ['Shift+Tab'] });
  it('runs the previous-candidate command with a step waiting or a tool active, not with text typed', () => {
    const k = press('Tab', { shiftKey: true });
    expect(keyIntent(k, state({ keymap: map }))).toEqual({ kind: 'command', id: 'app.pickCycleBack' });
    expect(keyIntent(k, state({ keymap: map, step: { want: 'pick' } }))).toEqual({ kind: 'command', id: 'app.pickCycleBack' });
    expect(keyIntent(k, state({ keymap: map, tool: 'wall', step: { want: 'pick' } }))).toEqual({ kind: 'command', id: 'app.pickCycleBack' });
    expect(keyIntent(k, state({ keymap: map, buffer: 'L', step: { want: 'point' } }))).toBeNull();
  });
});

describe('dynamic input toggle and absolute/relative coordinates (forum topic 295)', () => {
  it('switches to abs on comma or # and rel on @ in the cursor box', () => {
    const live = (more: Partial<NonNullable<KeySnapshot['live']>> = {}) => state({ live: { active: true, owner: 'cad', text: '', typed: false, mode: 'polar', focus: 'len', ...more }, hotbar: 9 });
    expect(keyIntent(press('#'), live())).toEqual({ kind: 'liveCoord', coord: 'abs' });
    expect(keyIntent(press('@'), live())).toEqual({ kind: 'liveCoord', coord: 'rel' });
    expect(keyIntent(press(','), live({ text: '10', typed: true }))).toEqual({ kind: 'liveCoord', coord: 'abs', keepLen: true });
    expect(keyIntent(press(','), live({ text: '10', typed: true, mode: 'abs' }))).toEqual({ kind: 'liveFocus', field: 'ang' });
    expect(keyIntent(press('-'), live({ mode: 'abs' }))).toEqual({ kind: 'liveType', key: '-' });
    expect(keyIntent(press('-'), live({ mode: 'rel' }))).toEqual({ kind: 'liveType', key: '-' });
  });

  it('keeps the comma a decimal comma while measuring or kept on its line', () => {
    const live = (more: Partial<NonNullable<KeySnapshot['live']>> = {}) => state({ live: { active: true, owner: 'cad', text: '1', typed: true, mode: 'polar', focus: 'len', ...more }, hotbar: 9 });
    expect(keyIntent(press(','), live({ measure: true }))).toEqual({ kind: 'liveType', key: ',' });
    expect(keyIntent(press(','), live({ lock: true }))).toEqual({ kind: 'liveType', key: ',' });
    expect(keyIntent(press('#'), live({ lock: true, text: '', typed: false }))).not.toEqual({ kind: 'liveCoord', coord: 'abs' });
  });

  it('sends typing straight to the command line when dynamic input is off', () => {
    const off = state({ dynamicInput: false, step: { want: 'point' }, live: { active: true, owner: 'cad', text: '', typed: false, mode: 'polar', focus: 'len' }, hotbar: 9 });
    expect(keyIntent(press('1'), off)).toEqual({ kind: 'type', buffer: '1' });
    expect(keyIntent(press('#'), off)).toEqual({ kind: 'type', buffer: '#' });
    expect(keyIntent(press('@'), off)).toEqual({ kind: 'type', buffer: '@' });
  });
});

describe('the command line’s suggestion list', () => {
  const list = (more: Partial<NonNullable<KeySnapshot['suggest']>> = {}) => ({ rows: 3, chosen: false, walking: false, history: 4, ...more });
  it('takes the arrows while something is typed, ahead of the nudge', () => {
    expect(keyIntent(press('ArrowDown'), state({ buffer: 'LI', suggest: list(), nudge: true }))).toEqual({ kind: 'suggestMove', by: 1 });
    expect(keyIntent(press('ArrowUp'), state({ buffer: 'LI', suggest: list(), nudge: true }))).toEqual({ kind: 'suggestMove', by: -1 });
  });
  it('walks the history on an empty line that has the typing, and goes on walking once it has begun', () => {
    expect(keyIntent(press('ArrowUp'), state({ takeAll: true, suggest: list() }))).toEqual({ kind: 'historyWalk', dir: 'older' });
    expect(keyIntent(press('ArrowDown'), state({ buffer: 'MOVE', suggest: list({ walking: true }) }))).toEqual({ kind: 'historyWalk', dir: 'newer' });
    expect(keyIntent(press('ArrowUp'), state({ takeAll: true, suggest: list({ history: 0, rows: 0 }) }))).toBeNull();
  });
  it('leaves the arrows to the view when nothing is typed and the line has not the typing, or a command asks for an answer', () => {
    expect(keyIntent(press('ArrowUp'), state({ suggest: list() }))).toBeNull();
    expect(keyIntent(press('ArrowUp'), state({ buffer: '5', step: { want: 'point' }, suggest: list() }))).toBeNull();
  });
  it('types the row on Tab, runs a chosen row on Enter, and otherwise submits what is typed as ever', () => {
    expect(keyIntent(press('Tab'), state({ buffer: 'LI', suggest: list() }))).toEqual({ kind: 'suggestTake' });
    expect(keyIntent(press('Enter'), state({ buffer: 'LI', suggest: list({ chosen: true }) }))).toEqual({ kind: 'suggestRun' });
    expect(keyIntent(press('Enter'), state({ buffer: 'LI', suggest: list() }))).toEqual({ kind: 'submit' });
  });
});
