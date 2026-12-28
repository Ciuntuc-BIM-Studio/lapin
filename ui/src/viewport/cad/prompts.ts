/**
 * The CAD command line's prompts in the interface's language. A prompt is a phrase with `{0}`, `{1}` for what is filled in
 * (a tool's name, a part wanted), looked up in the language tables like any other phrase; keywords (Driven, X, Y, D, R) and
 * command names are never translated. The constraint tools use it first; other commands may adopt it as they like.
 */

import { t } from '../../i18n';

/** A phrase in the language chosen, with its `{n}` filled in. */
export function tp(phrase: string, ...args: string[]): string {
  return t(phrase).replace(/\{(\d+)\}/g, (m, i) => args[Number(i)] ?? m);
}

/** Words joined by "or" in the language chosen. */
export const orList = (words: readonly string[]): string => words.map((w) => t(w)).join(` ${t('or')} `);

const OPTIONS = /\[([^\]]+)\]/g;
/** An option word the command line lists in brackets ("Close", "Undo"): shown in the language chosen. A phrase of its own, with the meaning `option` for the few words that mean something else elsewhere. */
const optionWord = (w: string): string => t(w, 'option');

/**
 * A step's prompt in the interface language (forum topic 648): its whole phrase when the language has it, else its parts: the text
 * around the `[Option/Option]` lists, and each option word. What is typed to choose an option does not change (see `keywordIn`).
 */
export function localPrompt(prompt: string): string {
  const whole = t(prompt);
  if (whole !== prompt) return whole;
  const parts = prompt.split(OPTIONS);
  if (parts.length === 1) return prompt;
  // split with one group: text, list, text, list, … ; a list holds options, or an explanation ("ALL: the whole view") kept as a phrase.
  return parts.map((p, i) => {
    if (i % 2 === 0) { const core = p.trim(); return core ? p.replace(core, t(core)) : p; }
    return `[${p.split('/').map((o) => (/:/.test(o) ? t(o) : optionWord(o))).join('/')}]`;
  }).join('');
}

const plain = (s: string): string => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toUpperCase();
/**
 * The keyword of a step that what was typed means, when it is an option word shown in the language chosen: "DESHACER" for UNDO in
 * Spanish, or its first letter when that is free ("D", while the English letters keep working on their own). Null when it is not one.
 */
export function keywordIn(typed: string, keys: readonly string[]): string | null {
  const want = plain(typed);
  const shown = keys.filter((k) => k.length > 1).map((k) => {
    const word = k[0] + k.slice(1).toLowerCase();
    return [k, plain(optionWord(word))] as const;
  }).filter(([k, w]) => w !== k);
  for (const [k, w] of shown) if (w === want) return k;
  if (want.length === 1 && !keys.includes(want)) {
    const first = shown.filter(([, w]) => w[0] === want);
    if (first.length === 1) return first[0][0];
  }
  return null;
}
