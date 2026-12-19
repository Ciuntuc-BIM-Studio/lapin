/**
 * Where the command line's suggestions come from, and how they are kept up to date: the command-line commands, the ribbon's
 * tools (hidden ones too: hiding is only visual) and the app's commands, one candidate each, with the selection's own
 * suggestions on an empty line. The ranking itself is suggest.ts; the arrow keys' actions are here too.
 */

import { bindingText, commands, current, runCommand as runRegistry } from '../../app/commands';
import { useKeymap } from '../../app/shortcuts';
import { useUi } from '../../app/store';
import { selectionItems } from '../../shell/selectionMenu';
import { findTool } from '../../platform/modules';
import { extraToolsRev } from '../../platform/extraTools';
import { t, useLang } from '../../i18n';
import { rhinoAliasesOf } from './vocabulary';
import { COMMANDS, TOOL_WORDS, findCommand, setLabelFallback, startCommand, useCad } from './session';
import { emptySuggestions, exactMatch, foldTwins, mergeCandidates, rankSuggestions, type Candidate } from './suggest';
import { noteCommand, noteOwnText, ownedText, setTypedRecorder, useCmdHistory, useSuggest, walkHistory } from './cmdline';

const LETTERS = /^[A-Z]{1,3}$/;
/** The tool words the command line takes beside the commands (MEASURE for the Measure tool), by the tool's id. */
const WORDS_OF = new Map<string, string[]>();
for (const [word, id] of Object.entries(TOOL_WORDS)) WORDS_OF.set(id, [...(WORDS_OF.get(id) ?? []), word]);

/** Every command once, whichever way it is reached. */
export function buildCandidates(): Candidate[] {
  const bindings = current().bindings;
  const aliasesOf = (target: string) => Object.entries(useKeymap.getState().aliases).filter(([, to]) => to === target).map(([a]) => a);
  const out: Candidate[] = [];
  const all = commands();
  // A pulldown that carries the name of one of its own tools (Wall, Join walls) is that tool: one row, with the words of both.
  const mirror = new Map<string, string>();
  for (const c of all) {
    const item = findTool(c.id)?.items?.find((x) => x.label === c.label && x.id !== c.id);
    if (item && all.some((x) => x.id === item.id)) mirror.set(c.id, item.id);
  }
  const alsoCalled = (id: string) => [...mirror].filter(([, to]) => to === id).flatMap(([from]) => {
    const own = all.find((x) => x.id === from);
    return [...(own?.defaults ?? []), ...(current().bindings[from] ?? [])].filter((b) => LETTERS.test(b)).concat(aliasesOf(from));
  });
  for (const c of all) {
    if (c.id.startsWith('hotbar.') || c.id === 'app.palette' || c.id === 'app.commandLine' || mirror.has(c.id)) continue;
    const cad = c.same ? findCommand(c.same) : undefined;
    const letters = [...(c.defaults ?? []), ...(bindings[c.id] ?? [])].filter((b) => LETTERS.test(b));
    const aliases = [...(cad?.names ?? (c.same ? [c.same] : [])), ...(cad ? rhinoAliasesOf(cad.names) : []), ...letters, ...(WORDS_OF.get(c.id) ?? []), ...aliasesOf(c.id), ...alsoCalled(c.id), ...(cad ? aliasesOf(`cad:${cad.names[0]}`) : [])];
    out.push({
      key: c.same ? `cad:${cad?.names[0] ?? c.same}` : `cmd:${c.id}`,
      label: t(c.label), names: c.label !== t(c.label) ? [c.label] : undefined,
      aliases, description: findTool(c.id)?.tooltip, shortcut: bindingText(c.id) || undefined,
      source: [t(c.category), c.group ? t(c.group) : ''].filter(Boolean).join(' · '),
      run: cad ? () => startCommand(cad.names[0]) : () => runRegistry(c.id),
    });
  }
  for (const c of COMMANDS) {
    out.push({
      key: `cad:${c.names[0]}`, label: t(c.label), names: c.label !== t(c.label) ? [c.label] : undefined,
      aliases: [...c.names, ...rhinoAliasesOf(c.names), ...aliasesOf(`cad:${c.names[0]}`)], source: t('Command line'), run: () => startCommand(c.names[0]),
    });
  }
  return foldTwins(mergeCandidates(out), [t('Command line'), t('Other')]);
}

let cache: { sig: unknown[]; list: Candidate[] } | null = null;
/** The candidates, made again only when the commands, the bindings, the aliases or the language changed. */
export function candidates(): Candidate[] {
  const sig = [commands(), current().bindings, useKeymap.getState().aliases, useLang.getState().lang, extraToolsRev(), COMMANDS.length];
  if (cache && cache.sig.every((x, i) => x === sig[i])) return cache.list;
  cache = { sig, list: buildCandidates() };
  return cache.list;
}

const recentKeys = (): string[] => useCmdHistory.getState().list.map((e) => e.key);

/** What the selection offers on an empty line (its right-click menu's own entries, the plain ones). */
function forSelection(): Candidate[] {
  if (!useUi.getState().selected.length) return [];
  try {
    return selectionItems().filter((i) => !i.disabled && !i.submenu).slice(0, 4)
      .map((i) => ({ key: `sel:${i.label}`, label: i.raw ? i.label : t(i.label, i.ctx), aliases: [], shortcut: i.shortcut, source: t('Selection'), run: i.onSelect }));
  } catch { return []; }
}

/** The list for what is typed now (nothing while a command asks for something: that typing is its answer). */
export function suggestionsFor(buffer: string, takeAll: boolean, step: unknown): Candidate[] {
  if (step) return [];
  if (buffer) return rankSuggestions(buffer, candidates(), recentKeys());
  return takeAll ? emptySuggestions(candidates(), recentKeys(), forSelection()) : [];
}

function recompute(): void {
  const cad = useCad.getState();
  const own = ownedText();
  const cur = useSuggest.getState();
  // The line changed by something else than the arrows: their choice and walk end.
  const reset = cad.buffer !== own && (cur.chosen !== -1 || cur.walk !== null);
  if (cad.buffer !== own) noteOwnText(null);
  const list = suggestionsFor(cad.buffer, cad.takeAll, cad.step);
  if (!reset && list.length === 0 && cur.list.length === 0) return;
  useSuggest.setState({ list, chosen: reset ? -1 : Math.min(cur.chosen, list.length - 1), walk: reset ? null : cur.walk });
}

useCad.subscribe((s, p) => { if (s.buffer !== p.buffer || s.step !== p.step || s.takeAll !== p.takeAll) recompute(); });
useUi.subscribe((s, p) => { if (s.selected !== p.selected && useCad.getState().takeAll && !useCad.getState().buffer) recompute(); });
useCmdHistory.subscribe(recompute);

// ─── What the arrows, Tab and Enter do ─────────────────────────────────────

/** The arrow keys over the list: down from nothing chooses the first, up the last; they wrap. */
export function moveChosen(by: 1 | -1): void {
  const { list, chosen } = useSuggest.getState();
  if (!list.length) return;
  useSuggest.setState({ chosen: chosen === -1 ? (by > 0 ? 0 : list.length - 1) : (chosen + by + list.length) % list.length });
}

/** The word that types a candidate (the alias the line starts, else the first). */
const fillOf = (c: Candidate, typed: string): string | null => {
  const q = typed.toUpperCase();
  return c.aliases.find((a) => q && a.startsWith(q)) ?? c.aliases[0] ?? null;
};

/** Tab: the chosen row (else the first) is typed into the line; a row with no word of its own is only chosen. */
export function takeChosen(): void {
  const { list, chosen } = useSuggest.getState();
  const at = chosen >= 0 ? chosen : 0;
  const c = list[at];
  if (!c) return;
  const word = fillOf(c, useCad.getState().buffer);
  if (!word) { useSuggest.setState({ chosen: at }); return; }
  noteOwnText(word);
  useSuggest.setState({ chosen: -1, walk: null });
  useCad.setState({ buffer: word });
}

/** Starts a command from the list (Enter on the chosen row, a click): what was typed is dropped, the command runs as it does everywhere. */
export function runSuggestion(c: Candidate): void {
  if (!c.key.startsWith('sel:')) noteCommand({ key: c.key, text: c.aliases[0] ?? '', label: c.label });
  noteOwnText(null);
  useSuggest.setState({ chosen: -1, walk: null });
  useCad.setState({ buffer: '' });
  void Promise.resolve(c.run()).finally(() => { if (!useCad.getState().step) useCad.setState({ takeAll: false }); });
}

export function runChosen(): void {
  const { list, chosen } = useSuggest.getState();
  if (list[chosen]) runSuggestion(list[chosen]);
}

/** Up and down on an empty line (or one the arrows filled): the commands run before, as AutoCAD walks them. */
export function walkInto(dir: 'older' | 'newer'): void {
  const r = walkHistory(useCmdHistory.getState().list, useSuggest.getState().walk, dir);
  noteOwnText(r.text);
  useSuggest.setState({ walk: r.at, chosen: -1 });
  useCad.setState({ buffer: r.text });
}

// A word typed and run with Enter that is exactly a command: kept in the history like a command picked from the list.
setTypedRecorder((text) => {
  const c = exactMatch(text, candidates());
  if (c && !c.key.startsWith('sel:')) noteCommand({ key: c.key, text: text.trim().toUpperCase(), label: c.label });
});

// A word typed and run with Enter that is a command's name as the list shows it, in the interface's language ("testo" in Italian:
// in-app report #255, where picking the row worked and Enter said nothing): the first row of that exact name runs, as a click on it does.
setLabelFallback((text) => {
  const q = text.trim().toLowerCase();
  if (!q) return false;
  const hit = rankSuggestions(text, candidates(), recentKeys()).find((c) => !c.key.startsWith('sel:') && [c.label, ...(c.names ?? [])].some((l) => l.trim().toLowerCase() === q));
  if (!hit) return false;
  runSuggestion(hit);
  return true;
});
