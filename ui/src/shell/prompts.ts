/**
 * The questions the interface asks, in Lapin's own box (shell/AskBox.tsx), never the browser's: in the macOS desktop app
 * (WKWebView) `window.prompt` shows nothing and answers null, and Tauri's dialog plugin makes `window.confirm` answer a
 * Promise, read as yes whatever was clicked (in-app report #255; decision 1820). So each helper here is async and awaited.
 * Every text goes through the language chosen first (audit U3, I3). A text may hold `{name}` places filled from `vars`
 * after it is translated, so a phrase with a name or a number in it is one phrase in the language files
 * (`Delete the template „{name}”…`), not a sentence built in English.
 */

import { t } from '../i18n';
import { formatLength, parseLength, unitName } from '../engine/unitsStore';
import { ask } from './AskBox';

/** The phrase in the language chosen, its `{name}` places filled. */
export function phrase(text: string, vars?: Record<string, string | number>): string {
  const out = t(text);
  return vars ? out.replace(/\{(\w+)\}/g, (m, k: string) => (k in vars ? String(vars[k]) : m)) : out;
}

/** OK / Cancel: true only for OK. */
export async function confirmAction(text: string, vars?: Record<string, string | number>): Promise<boolean> {
  return (await ask('Lapin', [], { message: phrase(text, vars) })) !== null;
}

/** A line of text; null when cancelled. */
export async function promptText(text: string, initial?: string, vars?: Record<string, string | number>): Promise<string | null> {
  const r = await ask('Lapin', [{ key: 'v', label: '', value: initial ?? '', text: true }], { message: phrase(text, vars) });
  return r ? String(r.v) : null;
}

/** A length asked in the project's unit (`initial` in metres), metres back; null when cancelled or not a length. */
export async function promptLength(text: string, initial?: number, vars?: Record<string, string | number>): Promise<number | null> {
  const r = await ask('Lapin', [{ key: 'v', label: '', value: initial == null ? '' : formatLength(initial), text: true }], { message: `${phrase(text, vars)} [${unitName()}]` });
  return r ? parseLength(String(r.v)) : null;
}
