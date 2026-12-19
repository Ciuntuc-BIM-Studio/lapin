/**
 * The keyboard. Which key runs which command is the shortcuts' registry's
 * (shortcuts.ts, commands.ts): chords (Ctrl+S, F3, Delete, 1–9) and the
 * letters typed while nothing is in a field (WA for Wall). What is not a
 * binding is the command line's: typing goes to it (CAD commands and
 * coordinates, Enter or Space to run, Escape to cancel); a sequence is
 * matched against what it holds since it was empty, and only while no
 * command asks for input (the rule is in shortcuts.ts). While a segment is
 * drawn its length and angle are typed at the cursor.
 *
 * While a dialog is open the keys belong to it: Escape closes it, Ctrl/Cmd+S
 * still saves, and nothing else reaches the model (no Delete on the selection
 * behind it, no tool started by two letters). `keyIntent` decides, without
 * touching anything, so it can be tested; `useShortcuts` carries it out.
 */

import { useEffect } from 'react';
import { useSession } from '../engine/session';
import { select, useUi } from './store';
import { findTool, hotbarIds, useToolTick } from '../platform/modules';
import { keyReach } from './hotbar';
import { cancel, dropCommandDatum, spaceStep, submit, useCad } from '../viewport/cad/session';
import { recordTyped, useCmdHistory, useSuggest } from '../viewport/cad/cmdline';
import { moveChosen, runChosen, takeChosen, walkInto } from '../viewport/cad/suggestSources';
import { liveAcceptAtCursor, liveClear, liveCommit, liveFields, liveSwitchCoord, liveToggleMode, useLive, type LiveField, type LiveMode } from '../viewport/liveInput';
import { usePrefs } from './prefs';
import { unit } from '../engine/unitsStore';
import { chordOf, isBareKey, matchSequence, PendingSequence, readKeyboardLayout, type Keymap } from './shortcuts';
import { keymap, runCommand } from './commands';
import { useKeymap } from './shortcuts';
import { valueOwner } from './valueOwner';
import { installClickOut } from './clickOut';
import { autoholdCancel, autoholdOn, autoholdTab, enterEffect, tabMeaning } from './autohold';
import { isNudgeCommand, nudgeReady, OWN_KEYS } from './nudge';
import { editTextInPlace, isEditableText } from '../viewport/inPlaceText/store';
import { nudgeState } from '../viewport/nudge';
import { holdCancel, holdPointer, holdWheel, tabHoldDown, tabHoldUp } from '../viewport/tabHold';
import { chainLetters } from '../viewport/chainClose';
import { askChainBack, useChainBack } from '../viewport/chainTrail';

/** What `keyIntent` needs to know about the key press. */
export interface KeyPress {
  key: string;
  code?: string;
  ctrlKey: boolean;
  metaKey: boolean;
  shiftKey: boolean;
  altKey?: boolean;
  /** The target is an input, select or textarea: the key is theirs. */
  inField: boolean;
  /** The target sits inside an element with role="dialog". */
  inDialog: boolean;
  /** The target is a tree, a list, a menu, a slider… (app/nudge.ts OWN_KEYS): the arrows are its own. */
  inWidget?: boolean;
  /** An input method is composing text: its Escape is the method's. */
  composing?: boolean;
}

/** What `keyIntent` needs to know about the interface. */
export interface KeySnapshot {
  screen: 'start' | 'workspace' | 'join';
  /** The open dialog's id, if any. */
  dialog: string | null;
  /** The active tool, if any. */
  tool: string | null;
  selected: string[];
  /** The command line's text. */
  buffer: string;
  /** The running command's step: what it wants ("text" takes any character). */
  step: { want?: string; space?: boolean } | null;
  /** Whether the active tool takes Space (a door's other hand). */
  toolSpace?: boolean;
  /** Whether a command ran before (Enter or Space repeats it). */
  hasLast: boolean;
  /** How far the number keys reach: up to the last quick slot holding a tool. */
  hotbar: number;
  /** The bindings in force (shortcuts.ts). */
  keymap: Keymap;
  /** Letters typed over the view start a tool (default true); off, they only go to the command line (decision 473). */
  letters?: boolean;
  /** The command line takes all typing (the ` key). */
  takeAll?: boolean;
  /** Dynamic input at the cursor is enabled (F12, forum topic 295); false sends typing straight to the command line. */
  dynamicInput?: boolean;
  /** A segment being drawn from a base: its length and angle can be typed (the focused field's text). */
  live?: { active: boolean; /** Who owns the box: "drag" and "grip" are drags (autohold, issue 86). */ owner?: string | null; /** A drag is held by autohold. */ autohold?: boolean; text: string; typed: boolean; /** A rectangle tool: Space switches length/angle with width/height. */ rect?: boolean; mode?: LiveMode; focus?: LiveField; /** Measuring (Scale image): the one field is the true distance. */ measure?: boolean; /** An end grip is kept on its own line (decision 865): `=` types a total length. */ lock?: boolean };
  /** The letters the active tool takes as its options now (ToolDef.letters), while its segment is drawn. */
  toolLetters?: string;
  /** A 3D tool waits for a typed value (valueOwner.ts): what is typed so far. */
  value?: { text: string } | null;
  /** The arrow keys are the nudge's now (app/nudge.ts nudgeReady): a selection in a view that moves it, nothing else asking for the keys. */
  nudge?: boolean;
  /** A project is open behind the start screen (it has a file or edits): Escape goes back to it. */
  project?: boolean;
  /** The project's lengths are in feet and inches or inches: a typed length takes '/', the marks and a mixed number's space (forum topic 547). */
  imperial?: boolean;
  /** The selection is one text that can be edited on the drawing (forum topic 409): Enter edits it. */
  textSelected?: boolean;
  /** The view in front has a tool with points placed and can take the last one back (Backspace, issue 206; viewport/chainTrail.ts). */
  chainBack?: boolean;
  /** The command line's suggestion list (viewport/cad/suggest.ts): its rows, whether the arrows chose one, whether they walk the history, how many commands it remembers. */
  suggest?: { rows: number; chosen: boolean; walking: boolean; history: number };
}

export type KeyIntent =
  | { kind: 'command'; id: string }
  /** Letters that are a sequence something longer starts with: typed, and run if nothing more comes. */
  | { kind: 'pending'; id: string; buffer: string }
  | { kind: 'toolSpace' }
  /** A letter the active tool takes as an option (an MEP run's plane). */
  | { kind: 'toolLetter'; key: string }
  /** The ` key: the command line takes all typing, or gives it back. */
  | { kind: 'cmdMode' }
  /** Escape on the start screen with a project open: back to the project. */
  | { kind: 'backToProject' }
  /** Enter on a selected text: its words edited on the drawing (forum topic 409). */
  | { kind: 'editText' }
  /** The command line's list: the arrows choose a row (up or down) or walk the commands run before, Tab types the row, Enter runs the chosen one. */
  | { kind: 'suggestMove'; by: 1 | -1 } | { kind: 'historyWalk'; dir: 'older' | 'newer' } | { kind: 'suggestTake' } | { kind: 'suggestRun' }
  | { kind: 'closeDialog' } | { kind: 'deselect' } | { kind: 'cancel' } | { kind: 'submit' } | { kind: 'stepSpace' } | { kind: 'backspace' }
  | { kind: 'type'; buffer: string }
  | { kind: 'valueType'; key: string } | { kind: 'valueBack' } | { kind: 'valueEnter' }
  /** Tab in a drag: autohold on (issue 86); the box's next field comes with the next Tab. */
  | { kind: 'autohold' } | { kind: 'liveAccept' }
  | { kind: 'liveType'; key: string } | { kind: 'chainBack' } | { kind: 'liveBack' } | { kind: 'liveFocus'; field?: 'len' | 'ang' | 'rel' } | { kind: 'liveClear' } | { kind: 'liveCommit' } | { kind: 'liveMode' } | { kind: 'liveCoord'; coord: 'abs' | 'rel'; keepLen?: boolean };

/** The units a typed length may end in (parseLength reads them). */
const UNIT_SUFFIXES = ['mm', 'cm', 'dm', 'm', 'in', 'ft', "'", '"'];

/** Whether `key` goes on a live length as (part of) its unit: 2400m → 2400mm, 240c → 240cm, 3' → 3'6", 10f → 10ft. */
export function unitKey(text: string, key: string): boolean {
  if (key.length !== 1) return false;
  const m = /\d([a-z]*)$/i.exec(text);
  if (!m) return false;
  const suffix = (m[1] + key).toLowerCase();
  return UNIT_SUFFIXES.some((u) => u.startsWith(suffix));
}

/**
 * Whether a typed length is where a mixed number's space may come (forum topic 547): after a whole number (5 3/8) or the
 * feet's mark (5' 6), not twice, not after a decimal or a fraction.
 */
export function mixedSpace(text: string): boolean {
  return /(^|[^\d./])\d+$/.test(text) || /\d'$/.test(text);
}

/** Whether `key` is a fraction's slash in a typed length: after a whole number, one per number (forum topic 547). */
export function slashKey(text: string, key: string): boolean {
  return key === '/' && /(^|[^\d./])\d+$/.test(text);
}

/**
 * Whether a key goes on a value a 3D tool waits for (decision 378): digits, the decimal marks, '+', '-', the angle's '<',
 * CAD's '@', a pair's ';' or 'x' after a number, 'r' (a radius) to begin with, a row's '*' or '/' after a copy in 3D
 * (decision 1082), and a unit's letters after a number.
 */
export function valueKey(text: string, key: string, imperial = false): boolean {
  if (key.length !== 1) return false;
  if (/^[0-9.,+\-<@;*×'"/]$/.test(key)) return true;
  if (key === ' ' && imperial && mixedSpace(text)) return true;
  if ((key === 'r' || key === 'R') && !text.trim()) return true;
  if ((key === 'x' || key === 'X') && /\d\s*$/.test(text)) return true;
  return unitKey(text, key);
}

/** The open dialog's id when one is on the screen: an id with nothing rendered (a dialog that drew nothing) does not hold the keys. */
export function openDialog(id: string | null, rendered: boolean): string | null {
  return id && rendered ? id : null;
}

/** The commands a chord still runs while a dialog is open. */
const IN_DIALOG = new Set(['app.save', 'app.saveAs']);

/** What a key press means, given the interface's state; null when it means nothing here. */
export function keyIntent(e: KeyPress, s: KeySnapshot): KeyIntent | null {
  // Escape closes a dialog from inside one of its fields too, unless the field took it first (a cell putting its text back
  // prevents the default) or an input method is composing.
  if (e.inField && e.key === 'Escape' && s.dialog && s.screen === 'workspace' && !e.composing) return { kind: 'closeDialog' };
  if (e.key === 'Escape' && s.screen === 'start' && s.project && !s.dialog && !e.inField && !e.inDialog && !e.composing) return { kind: 'backToProject' };
  if (e.inField || s.screen !== 'workspace') return null;
  const chord = chordOf(e);
  if (!chord) return null;
  const mod = e.ctrlKey || e.metaKey || !!e.altKey;
  const bound = s.keymap.chords[chord];
  if (s.dialog || e.inDialog) {
    if (e.key === 'Escape') return s.dialog ? { kind: 'closeDialog' } : null;
    return bound && IN_DIALOG.has(bound) ? { kind: 'command', id: bound } : null;
  }
  // The command line's list (T6): with something typed, or the line given all typing, and no command asking for an answer, the arrows
  // choose a row or walk the history, Tab types the row's word, and Enter runs a row the arrows chose (else what is typed, as ever).
  if (s.suggest && !s.step && (s.buffer || s.takeAll) && !mod && !e.shiftKey) {
    const sg = s.suggest;
    if (chord === 'ArrowUp' || chord === 'ArrowDown') {
      if ((!s.buffer || sg.walking) && sg.history > 0) return { kind: 'historyWalk', dir: chord === 'ArrowUp' ? 'older' : 'newer' };
      if (sg.rows > 0) return { kind: 'suggestMove', by: chord === 'ArrowUp' ? -1 : 1 };
      return null;
    }
    if (chord === 'Tab' && s.buffer && sg.rows > 0) return { kind: 'suggestTake' };
    if (e.key === 'Enter' && sg.chosen) return { kind: 'suggestRun' };
  }
  // The nudge's arrows (and their Ctrl and Shift forms) are the nudge's only while it is ready: else the key is nobody's here.
  if (isNudgeCommand(bound)) return s.nudge && !e.inWidget && !e.composing && !e.altKey ? { kind: 'command', id: bound! } : null;
  // Ctrl+C copies elements only when some are selected (forum topic 435); with none it is the browser's own text copy.
  if (bound === 'app.copy') return s.selected.length && !s.buffer ? { kind: 'command', id: bound } : null;
  // Chords with Ctrl, Alt or Cmd, and the function keys: whatever is typed.
  if (mod || /^(Shift\+)?F\d+$/.test(chord)) return bound ? { kind: 'command', id: bound } : null;
  // The command line's key: it takes all typing (and gives it back), whatever is typed.
  if (bound === 'app.commandLine') return { kind: 'cmdMode' };
  const all = !!s.takeAll;
  // A 3D tool waiting for a value takes the value's keys, before the quick tools (1–9) and the shortcuts (not while the command line takes all).
  if (s.value && !s.buffer && !all) {
    if (e.key === 'Enter') return { kind: 'valueEnter' };
    if (e.key === 'Backspace' && s.value.text) return { kind: 'valueBack' };
    if (valueKey(s.value.text, e.key, s.imperial)) return { kind: 'valueType', key: e.key };
  }
  // Drawing a segment, nothing on the command line: its length, angle or coordinates are typed at the cursor (when Dynamic input is on).
  if (s.live?.active && s.dynamicInput !== false && !s.buffer && !all) {
    if (e.key === 'Tab') return tabMeaning(s.live.owner, !!s.live.autohold) === 'autohold' ? { kind: 'autohold' } : { kind: 'liveFocus' };
    if (e.key === '<') return { kind: 'liveFocus', field: 'ang' };
    // Explicit absolute (#x,y) or relative (@dx,dy) coordinate entry in the cursor box (forum topic 295).
    // Not while measuring or kept on its line (those have one field): there a comma stays the decimal comma of 1,5.
    const coordOk = !s.live.measure && !s.live.lock;
    if (e.key === '#' && coordOk && !s.live.typed) return { kind: 'liveCoord', coord: 'abs' };
    if (e.key === '@' && coordOk && !s.live.typed) return { kind: 'liveCoord', coord: 'rel' };
    // A rectangle: Space switches length/angle with width/height; in width/height or X/Y coordinate mode a comma goes on to the second field.
    if (e.key === ' ' && s.live.rect) return { kind: 'liveMode' };
    // Feet and inches (forum topic 547): a fraction's slash, and the space of a mixed number (5 3/8, 3'-4 1/2").
    if (s.imperial && (slashKey(s.live.text, e.key) || (e.key === ' ' && mixedSpace(s.live.text)))) return { kind: 'liveType', key: e.key };
    if (e.key === ',' && (s.live.mode === 'abs' || s.live.mode === 'rel' || (s.live.rect && s.live.mode === 'rect'))) return { kind: 'liveFocus', field: 'ang' };
    // Typing `10,10` in polar mode (non-rectangle): comma switches the cursor box to absolute X,Y coordinates (forum topic 295).
    if (e.key === ',' && coordOk && !s.live.rect && (!s.live.mode || s.live.mode === 'polar') && s.live.text && s.live.focus !== 'ang') return { kind: 'liveCoord', coord: 'abs', keepLen: true };
    if (e.key === 'Enter' && s.live.typed) return { kind: 'liveCommit' };
    // A drag held by autohold, nothing typed: Enter drops it where the pointer is.
    if (e.key === 'Enter' && enterEffect(!!s.live.autohold, s.live.typed) === 'pointer') return { kind: 'liveAccept' };
    if (e.key === 'Escape' && s.live.typed) return { kind: 'liveClear' };
    if (e.key === 'Backspace' && s.live.text) return { kind: 'liveBack' };
    if (e.key === '=' && s.live.lock && !s.live.text) return { kind: 'liveType', key: '=' };
    if (/^[0-9.,+]$/.test(e.key) || (e.key === '-' && (s.live.text || s.live.mode === 'abs' || s.live.mode === 'rel' || (s.live.rect && s.live.mode === 'rect')))) return { kind: 'liveType', key: e.key };
    if (unitKey(s.live.text, e.key)) return { kind: 'liveType', key: e.key.toLowerCase() };
    // The tool's option letters (a run's F, C, W, E), once a point is placed: after a unit's letter (2400c is cm), before the shortcuts.
    if (s.toolLetters && s.live.owner === 'tool' && !e.shiftKey && /^[a-z]$/i.test(e.key) && s.toolLetters.includes(e.key.toUpperCase())) return { kind: 'toolLetter', key: e.key.toUpperCase() };
  }
  const typing = s.buffer.length > 0 || !!s.step;
  // Esc: first the running command (or what is typed), then, with nothing on, the selection lets go (a drilled one steps up first: DrillCrumbs).
  if (e.key === 'Escape') return s.step || s.buffer || all || useCad.getState().snapOverride || useCad.getState().snapCompound || useCad.getState().gridOnly ? { kind: 'cancel' } : !s.tool && s.selected.length ? { kind: 'deselect' } : null;
  if (e.key === ' ' && !typing && s.toolSpace) return { kind: 'toolSpace' };
  // A step with a Space of its own (a symbol's turn) takes it when nothing is typed; Enter then finishes.
  if (e.key === ' ' && !s.buffer && s.step?.space) return { kind: 'stepSpace' };
  // Enter on one selected text, nothing typed and no tool on: its words edited where it is (forum topic 409).
  if (e.key === 'Enter' && !typing && !s.tool && !all && s.textSelected) return { kind: 'editText' };
  if (e.key === 'Enter' || (e.key === ' ' && (typing || s.hasLast) && s.step?.want !== 'text')) {
    // Plan gestures (a floor's outline) take their own Enter.
    // The command line given all typing: Enter with nothing typed gives it back.
    if (!typing && !s.hasLast) return all ? { kind: 'cancel' } : null;
    if (!typing && s.tool && !all) return null;
    return { kind: 'submit' };
  }
  if (e.key === 'Backspace' && s.buffer) return { kind: 'backspace' };
  if (all && e.key === 'Backspace') return null;
  // Backspace with nothing typed anywhere, a tool with points placed: the last point goes back (a chain's last piece is undone), issue 206.
  if (e.key === 'Backspace' && s.chainBack && s.tool && !s.buffer && !s.step && !all && !s.live?.typed && !s.value?.text) return { kind: 'chainBack' };
  // Delete (or Backspace with nothing typed): the selection, when there is one.
  if (bound === 'app.delete') return s.selected.length && !s.buffer ? { kind: 'command', id: bound } : null;
  // Named keys (Tab, the arrows…) and the bare keys (1–9, +, −, Shift+Z): only while nothing is typed (Tab still runs while a tool step is waiting, as long as nothing is typed).
  if (bound && (!typing || (e.key === 'Tab' && !s.buffer)) && (all ? e.key.length > 1 : isBareKey(chord) || e.key.length > 1)) {
    const slot = /^hotbar\.(\d)$/.exec(bound);
    if (slot && Number(slot[1]) > s.hotbar) return null;
    return { kind: 'command', id: bound };
  }
  // A text step takes any character; otherwise letters, digits and the coordinate signs.
  // Feet and inches also take the marks and a fraction's slash (forum topic 547; the space still runs: 5-3/8 there).
  const allowed = s.step?.want === 'text' ? e.key.length === 1 : /^[\w@#<.,\-+]$/.test(e.key) || (!!s.imperial && /^['"/]$/.test(e.key));
  if (!allowed) return null;
  const buffer = s.buffer + e.key;
  // Letters that are a shortcut's sequence start its command (when no command is running).
  if (!s.step && !all && s.letters !== false) {
    const m = matchSequence(buffer, s.keymap);
    if (m.kind === 'fire') return { kind: 'command', id: m.id };
    if (m.kind === 'wait') return { kind: 'pending', id: m.id, buffer };
  }
  return { kind: 'type', buffer };
}

/** The command Tab runs (commands.ts): the one a tap of Tab keeps. */
export const TAB_COMMAND = 'app.togglePanels';

/** The tool at the start of a key press, before a view's own Esc handler ends it: that Esc ends the tool and does no more. */
let toolAtKeydown: string | null = null;

function snapshot(): KeySnapshot {
  const ui = useUi.getState();
  const cad = useCad.getState();
  return {
    screen: ui.screen, dialog: openDialog(ui.dialog, !!document.querySelector('[role="dialog"]')), tool: ui.tool ?? toolAtKeydown, selected: ui.selected, toolSpace: !!(ui.tool && findTool(ui.tool)?.space),
    buffer: cad.buffer, step: cad.step ? { want: cad.step.want, space: !!cad.step.space } : null, hasLast: !!cad.last,
    hotbar: keyReach(hotbarIds()), keymap: keymap(), letters: useKeymap.getState().letters, takeAll: cad.takeAll, dynamicInput: usePrefs.getState().dynamicInput,
    live: (() => { const l = useLive.getState(); return { active: !!l.owner, owner: l.owner, autohold: autoholdOn(), text: l[l.focus], typed: !!(l.len || l.ang || l.rel), rect: !!l.rect, mode: l.mode, focus: l.focus, measure: !!l.measure, lock: !!l.lock }; })(),
    value: (() => { const o = valueOwner(); return o ? { text: o.text() } : null; })(),
    // The tool's option letters, and C for a chain that can close (forum topic 373).
    toolLetters: (ui.tool ? chainLetters(findTool(ui.tool))?.keys : undefined) || undefined,
    chainBack: useChainBack.getState().available,
    nudge: nudgeReady(nudgeState()),
    project: (() => { const d = useSession.getState().doc; return !!d && (!!d.path || d.canUndo); })(),
    suggest: (() => { const g = useSuggest.getState(); return { rows: g.list.length, chosen: g.chosen >= 0, walking: g.walk !== null, history: useCmdHistory.getState().list.filter((x) => x.text).length }; })(),
    imperial: unit() === 'ft-in' || unit() === 'in',
    textSelected: ui.selected.length === 1 && isEditableText(useSession.getState().nodes.get(ui.selected[0])),
  };
}

const pending = new PendingSequence();

// The command line given all typing keeps it while a command asks for input, and gives it back when the command ends.
useCad.subscribe((cur, prev) => { if (cur.takeAll && prev.step && !cur.step) useCad.setState({ takeAll: false }); });

export function carryOut(intent: KeyIntent): void {
  if (intent.kind !== 'pending') pending.clear();
  switch (intent.kind) {
    case 'command': useCad.setState({ buffer: '' }); runCommand(intent.id); break;
    case 'pending': {
      useCad.setState({ buffer: intent.buffer });
      pending.arm(intent.id, intent.buffer, Date.now());
      setTimeout(() => {
        const cad = useCad.getState();
        const id = pending.due(Date.now(), cad.buffer, !!cad.step);
        if (id) { useCad.setState({ buffer: '' }); runCommand(id); }
      }, pending.delay + 10);
      break;
    }
    case 'toolLetter': { const t = useUi.getState().tool; if (t) chainLetters(findTool(t))?.take(intent.key); break; }
    case 'toolSpace': { const t = useUi.getState().tool; if (t) findTool(t)?.space?.(); useToolTick.setState((s) => ({ n: s.n + 1 })); break; }
    case 'backToProject': useUi.setState({ screen: 'workspace' }); break;
    case 'editText': { const id = useUi.getState().selected[0]; if (id) editTextInPlace(id); break; }
    case 'closeDialog': useUi.setState({ dialog: null }); break;
    case 'deselect': select(null); break;
    case 'cancel':
      // An armed snap override (forum topic 154) is what Esc lets go of first; the command keeps running.
      if (useCad.getState().snapOverride || useCad.getState().snapCompound) { useCad.setState({ snapOverride: null, snapCompound: null }); break; }
      // From's reference point held for a command (forum topic 538): Esc drops it, the command goes on.
      if (dropCommandDatum()) break;
      // "Grid only" ends with the Esc that has no command left to cancel.
      if (useCad.getState().gridOnly && !useCad.getState().step && !useCad.getState().buffer && !useCad.getState().takeAll) { useCad.setState({ gridOnly: false }); break; }
      cancel(); useCad.setState({ takeAll: false }); break;
    case 'cmdMode': useCad.setState((c) => ({ takeAll: !c.takeAll })); break;
    case 'submit': {
      const had = !!useCad.getState().step;
      // A word that is exactly a command goes into the history of the commands run.
      if (!had) recordTyped(useCad.getState().buffer);
      // The command line given all typing keeps it while a command asks for input; when what was typed ran and nothing asks for more, it is given back.
      void submit(useCad.getState().buffer).then(() => { if (!had && !useCad.getState().step) useCad.setState({ takeAll: false }); });
      break;
    }
    case 'suggestMove': moveChosen(intent.by); break;
    case 'historyWalk': walkInto(intent.dir); break;
    case 'suggestTake': takeChosen(); break;
    case 'suggestRun': runChosen(); break;
    case 'stepSpace': void spaceStep(); break;
    case 'backspace': useCad.setState((s) => ({ buffer: s.buffer.slice(0, -1) })); break;
    case 'type': useCad.setState({ buffer: intent.buffer }); break;
    case 'valueType': { const o = valueOwner(); if (o) o.set(o.text() + intent.key); break; }
    case 'valueBack': { const o = valueOwner(); if (o) o.set(o.text().slice(0, -1)); break; }
    case 'valueEnter': valueOwner()?.enter(); break;
    case 'liveType': useLive.setState((l) => ({ [l.focus]: l[l.focus] + intent.key })); break;
    case 'chainBack': askChainBack(); break;
    case 'liveBack': useLive.setState((l) => ({ [l.focus]: l[l.focus].slice(0, -1) })); break;
    // A measuring gesture has its one field, the true distance.
    // Tab: the next field (length → angle → the angle to the reference, when there is one: decision 738).
    case 'liveFocus': useLive.setState((l) => { const fs = liveFields(l); return { focus: intent.field && fs.includes(intent.field) ? intent.field : fs[(fs.indexOf(l.focus) + 1) % fs.length] }; }); break;
    case 'liveClear': liveClear(); break;
    case 'liveCommit': liveCommit(); break;
    case 'autohold': autoholdTab(); break;
    case 'liveAccept': liveAcceptAtCursor(); break;
    case 'liveMode': liveToggleMode(); break;
    case 'liveCoord': liveSwitchCoord(intent.coord, intent.keepLen); break;
  }
}

/** A key event as the window listener gets it (the fields read). */
export type KeyEventLike = Pick<KeyboardEvent, 'key' | 'code' | 'ctrlKey' | 'metaKey' | 'shiftKey' | 'altKey' | 'defaultPrevented' | 'target' | 'preventDefault'>;

/** The window's keydown: what the key means here, carried out (the state and the doing given for tests). */
export function handleKeydown(e: KeyEventLike, snap: () => KeySnapshot = snapshot, act: (i: KeyIntent) => void = carryOut): void {
  // A view or a panel that took the key first (Tab over a shared grip) keeps it. Autofill and some IMEs send a keydown with no key (report 208).
  if (e.defaultPrevented || typeof e.key !== 'string') return;
  const target = e.target as HTMLElement | null;
  const press: KeyPress = {
    key: e.key, code: e.code, ctrlKey: e.ctrlKey, metaKey: e.metaKey, shiftKey: e.shiftKey, altKey: e.altKey,
    inField: !!target?.closest?.('input, select, textarea, [contenteditable="true"]'),
    inDialog: !!target?.closest?.('[role="dialog"]'),
    inWidget: !!target?.closest?.(OWN_KEYS),
    composing: !!(e as { isComposing?: boolean }).isComposing,
  };
  const cur = snap();
  // The OS autorepeat of a held Tab is not a new press (forum topic 215): it never cycles, folds panels or steps through fields.
  if (e.key === 'Tab' && (e as { repeat?: boolean }).repeat && cur.screen === 'workspace' && !press.inField && !press.inDialog && !cur.dialog) {
    e.preventDefault();
    return;
  }
  const intent = keyIntent(press, cur);
  // Tab held over several elements opens their list (issue 110); a tap runs the Tab command when it comes up (keyup, below).
  if (e.key === 'Tab' && !e.shiftKey && intent?.kind === 'command' && intent.id === TAB_COMMAND && tabHoldDown(!!(e as { repeat?: boolean }).repeat) === 'swallow') {
    e.preventDefault();
    return;
  }
  if (!intent) {
    // Outside fields and dialogs, Tab never wanders through the workspace UI buttons (forum #125).
    if (e.key === 'Tab' && cur.screen === 'workspace' && !press.inField && !press.inDialog && !cur.dialog) e.preventDefault();
    return;
  }
  e.preventDefault();
  act(intent);
}

export function useShortcuts(): void {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') { holdCancel(); if (autoholdCancel()) { e.preventDefault(); toolAtKeydown = null; return; } } handleKeydown(e); toolAtKeydown = null; };
    const first = () => { toolAtKeydown = useUi.getState().tool; };
    window.addEventListener('keydown', first, true);
    window.addEventListener('keydown', onKey);
    // The keyboard layout's letters where the browser tells them (Alt shortcuts on a Mac with QWERTZ, decision 1120); read again on focus, since the layout may have changed.
    void readKeyboardLayout();
    const onFocus = () => { void readKeyboardLayout(); };
    window.addEventListener('focus', onFocus);
    // Holding Tab (issue 110): a tap acts when the key comes up; a hold's list takes what is lit then. The wheel moves through the list.
    const onUp = (e: KeyboardEvent) => { if (e.key === 'Tab' && tabHoldUp() === 'tap') runCommand(TAB_COMMAND); };
    const onWheel = (e: WheelEvent) => { if (holdWheel(e.deltaY)) { e.preventDefault(); e.stopPropagation(); } };
    const onMove = (e: PointerEvent) => holdPointer(e.clientX, e.clientY);
    window.addEventListener('keyup', onUp);
    window.addEventListener('blur', holdCancel);
    window.addEventListener('wheel', onWheel, { capture: true, passive: false });
    window.addEventListener('pointermove', onMove, true);
    const offClickOut = installClickOut();
    return () => { window.removeEventListener('keydown', first, true); window.removeEventListener('keydown', onKey); window.removeEventListener('focus', onFocus); window.removeEventListener('keyup', onUp); window.removeEventListener('blur', holdCancel); window.removeEventListener('wheel', onWheel, true); window.removeEventListener('pointermove', onMove, true); offClickOut(); };
  }, []);
}
