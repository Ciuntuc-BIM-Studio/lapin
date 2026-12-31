/**
 * The interface's language (English, Romanian, Spanish, German, French,
 * Danish, Italian, Polish, Brazilian Portuguese, Lao, Simplified Chinese, Greek, Swedish, Thai, Russian, Ukrainian, Lithuanian, Japanese, Hebrew or Vietnamese). The interface is
 * written in English; in another language a translator walks what it shows
 * (texts, titles, placeholders) and puts each phrase it knows into that
 * language, keeping the English to put back. Drawings (SVG) and what the user
 * types are left as they are. Each language is one file (`ro.ts`, `es.ts`,
 * `de.ts`, `fr.ts`, `da.ts`, `it.ts`, `pl.ts`, `pt.ts`, `lo.ts`, `zh.ts`, `el.ts`, `sv.ts`, `th.ts`, `ru.ts`, `uk.ts`, `lt.ts`):
 * its phrase list and its patterns; a phrase not in it stays English. A
 * language is loaded when it is chosen (`loadLanguage`), so the app carries
 * only the one it shows; main.tsx loads the stored one before the first draw.
 *
 * One English word with two meanings (Join: a shared session or the wall-join
 * tool) gets a context: an element marked `data-i18n-ctx="session"` looks up
 * `session|Join` before `Join`.
 */

import { create } from 'zustand';
import { rebrand } from '../platform/brand';

/** A language's phrases: the exact ones, and those with a number or a name in them. */
export interface Language {
  dict: Record<string, string>;
  patterns: [RegExp, (m: RegExpExecArray) => string][];
}

/** Each language's file, fetched the first time it is wanted. */
const LOADERS = {
  ro: () => import('./ro').then((m) => ({ dict: m.RO, patterns: m.RO_PATTERNS })),
  es: () => import('./es').then((m) => ({ dict: m.ES, patterns: m.ES_PATTERNS })),
  de: () => import('./de').then((m) => ({ dict: m.DE, patterns: m.DE_PATTERNS })),
  fr: () => import('./fr').then((m) => ({ dict: m.FR, patterns: m.FR_PATTERNS })),
  da: () => import('./da').then((m) => ({ dict: m.DA, patterns: m.DA_PATTERNS })),
  it: () => import('./it').then((m) => ({ dict: m.IT, patterns: m.IT_PATTERNS })),
  pl: () => import('./pl').then((m) => ({ dict: m.PL, patterns: m.PL_PATTERNS })),
  pt: () => import('./pt').then((m) => ({ dict: m.PT, patterns: m.PT_PATTERNS })),
  'pt-PT': () => import('./pt-PT').then((m) => ({ dict: m.PT_PT, patterns: m.PT_PT_PATTERNS })),
  lo: () => import('./lo').then((m) => ({ dict: m.LO, patterns: m.LO_PATTERNS })),
  zh: () => import('./zh').then((m) => ({ dict: m.ZH, patterns: m.ZH_PATTERNS })),
  el: () => import('./el').then((m) => ({ dict: m.EL, patterns: m.EL_PATTERNS })),
  sv: () => import('./sv').then((m) => ({ dict: m.SV, patterns: m.SV_PATTERNS })),
  th: () => import('./th').then((m) => ({ dict: m.TH, patterns: m.TH_PATTERNS })),
  ru: () => import('./ru').then((m) => ({ dict: m.RU, patterns: m.RU_PATTERNS })),
  uk: () => import('./uk').then((m) => ({ dict: m.UK, patterns: m.UK_PATTERNS })),
  lt: () => import('./lt').then((m) => ({ dict: m.LT, patterns: m.LT_PATTERNS })),
  ja: () => import('./ja').then((m) => ({ dict: m.JA, patterns: m.JA_PATTERNS })),
  he: () => import('./he').then((m) => ({ dict: m.HE, patterns: m.HE_PATTERNS })),
  vi: () => import('./vi').then((m) => ({ dict: m.VI, patterns: m.VI_PATTERNS })),
} satisfies Record<string, () => Promise<Language>>;

export type Lang = 'en' | keyof typeof LOADERS;

/** The languages loaded so far. */
const TABLES: Partial<Record<Exclude<Lang, 'en'>, Language>> = {};

/** Loads a language's phrases (at once for English or one already here). */
export async function loadLanguage(lang: Lang): Promise<void> {
  if (lang === 'en' || TABLES[lang]) return;
  const table = await LOADERS[lang]();
  TABLES[lang] ??= table;
  mergeAdded(lang);
}

/** What extensions add to a language (docs/plan-extension-modules.md §3.3), kept until the language is loaded. */
const ADDED: Partial<Record<Exclude<Lang, 'en'>, AddedPhrases[]>> = {};

/** An extension's phrases for one language (ui/i18n/<lang>.json): exact phrases, and patterns whose template takes the groups as {1}, {2}… */
export interface AddedPhrases { phrases?: Record<string, string>; patterns?: [string, string][] }

/** A pattern's template filled with the groups matched ({1} the first; a group not matched is empty). */
export function fillTemplate(template: string, m: RegExpExecArray): string {
  return template.replace(/\{(\d+)\}/g, (_, n: string) => m[Number(n)] ?? '');
}

/**
 * Adds an extension's phrases to a language: merged now when it is loaded, else when it loads. A phrase the host already
 * translates keeps the host's translation; the patterns come after the host's. English and unknown languages are ignored
 * (false), as are entries that are not text and patterns that are not valid expressions.
 */
export function addPhrases(lang: string, table: AddedPhrases): boolean {
  if (lang === 'en' || !(lang in LOADERS) || !table || typeof table !== 'object') return false;
  const l = lang as Exclude<Lang, 'en'>;
  (ADDED[l] ??= []).push(table);
  mergeAdded(l);
  return true;
}

function mergeAdded(lang: Exclude<Lang, 'en'>): void {
  const table = TABLES[lang];
  const added = ADDED[lang];
  if (!table || !added?.length) return;
  ADDED[lang] = [];
  for (const a of added) {
    for (const [en, tr] of Object.entries(a.phrases ?? {})) {
      if (typeof tr === 'string' && en.trim() && !(en in table.dict)) table.dict[en] = tr;
    }
    for (const p of Array.isArray(a.patterns) ? a.patterns : []) {
      if (!Array.isArray(p) || typeof p[0] !== 'string' || typeof p[1] !== 'string') continue;
      let re: RegExp;
      try { re = new RegExp(p[0]); } catch { continue; }
      const template = p[1];
      table.patterns.push([re, (m) => fillTemplate(template, m)]);
    }
  }
  if (lang === useLang.getState().lang) retranslate();
}

/** Every language, for the tests that compare them. */
export async function loadAllLanguages(): Promise<void> {
  await Promise.all((Object.keys(LOADERS) as Lang[]).map(loadLanguage));
}

/** The languages offered, each named in itself. */
export const LANGUAGES: { id: Lang; name: string }[] = [
  { id: 'en', name: 'English' },
  { id: 'ro', name: 'Română' },
  { id: 'es', name: 'Español' },
  { id: 'de', name: 'Deutsch' },
  { id: 'fr', name: 'Français' },
  { id: 'da', name: 'Dansk' },
  { id: 'it', name: 'Italiano' },
  { id: 'pl', name: 'Polski' },
  { id: 'pt', name: 'Português (Brasil)' },
  { id: 'pt-PT', name: 'Português (Portugal)' },
  { id: 'lo', name: 'ພາສາລາວ' },
  { id: 'zh', name: '简体中文' },
  { id: 'el', name: 'Ελληνικά' },
  { id: 'sv', name: 'Svenska' },
  { id: 'th', name: 'ไทย' },
  { id: 'ru', name: 'Русский' },
  { id: 'uk', name: 'Українська' },
  { id: 'lt', name: 'Lietuvių' },
  { id: 'ja', name: '日本語' },
  { id: 'he', name: 'עברית' },
  { id: 'vi', name: 'Tiếng Việt' },
];

const isLang = (x: unknown): x is Lang => LANGUAGES.some((l) => l.id === x);

function stored(): Lang {
  try { const v = localStorage.getItem('lapin.lang'); return isLang(v) ? v : 'en'; } catch { return 'en'; }
}

export const useLang = create<{ lang: Lang }>(() => ({ lang: stored() }));

/** The stored language, loaded: main.tsx draws the interface once it is here (English if it cannot be fetched). */
export const languageReady: Promise<void> = loadLanguage(useLang.getState().lang).catch(() => { useLang.setState({ lang: 'en' }); });

/** Languages written right to left (Hebrew now; Arabic and Persian could join): the interface's chrome mirrors in them, the views and drawings do not. */
const RTL_LANGS = new Set(['he', 'ar', 'fa', 'ur']);

/** Whether a language is written right to left (a region or script after a hyphen is ignored). */
export const isRtl = (lang: string): boolean => RTL_LANGS.has(lang.toLowerCase().split(/[-_]/)[0]);

/** The page says its language, so the browser hyphenates and reads it as such; and its direction, so the chrome mirrors in a right-to-left one. */
export const mark = (lang: Lang) => {
  if (typeof document === 'undefined') return;
  document.documentElement.lang = lang;
  document.documentElement.dir = isRtl(lang) ? 'rtl' : 'ltr';
};

/** Chooses the interface's language; done once its file is loaded and the interface redrawn in it. */
export function setLang(lang: Lang): Promise<void> {
  try { localStorage.setItem('lapin.lang', lang); } catch { /* the choice lasts this session */ }
  return loadLanguage(lang).then(() => {
    useLang.setState({ lang });
    mark(lang);
    retranslate();
  });
}

/** What every language loaded so far calls a phrase (lower case, English not included): for typed words that any language may give. */
export function wordsOf(text: string): string[] {
  return Object.values(TABLES).map((tb) => tb?.dict[text]?.trim().toLowerCase()).filter((w): w is string => !!w);
}

/** A phrase in a language, the one chosen unless given (null: it stays as it is); `ctx` picks a meaning (`ctx|phrase`) first. */
export function translate(text: string, lang: Lang = useLang.getState().lang, ctx?: string | null): string | null {
  if (lang === 'en') return null;
  const core = text.trim();
  if (!core) return null;
  const table = TABLES[lang];
  if (!table) return null;
  const { dict, patterns } = table;
  const exact = (ctx ? dict[`${ctx}|${core}`] : undefined) ?? dict[core];
  if (exact != null) return text.replace(core, exact);
  for (const [re, f] of patterns) {
    const m = re.exec(core);
    // A replacer function: a string would be read for $&, $$, $` and $', and a pattern's translation holds names the model's users typed.
    if (m) { const out = f(m); return text.replace(core, () => out); }
  }
  return null;
}

/**
 * A language's exact phrases (English → the language), for a page that translates without this code: the page Lapin
 * exports for the browser (decision 482) carries them. Empty for English, or a language not loaded.
 */
export function phraseBook(lang: Lang = useLang.getState().lang): Record<string, string> {
  if (lang === 'en') return {};
  const dict = TABLES[lang]?.dict ?? {};
  // A phrase with a context (session|Join) is for the interface's own words: the page has none of them.
  return Object.fromEntries(Object.entries(dict).filter(([k]) => !k.includes('|')).map(([k, v]) => [k, rebrand(v)]));
}

/** For code that builds a phrase itself (a notice): the phrase in the language chosen. */
export function t(text: string, ctx?: string): string {
  return rebrand(translate(text, undefined, ctx) ?? text);
}

const ATTRS = ['title', 'placeholder', 'aria-label'];
const originals = new WeakMap<Node, string>();
const attrOriginals = new WeakMap<Element, Record<string, string>>();
let root: HTMLElement | null = null;
let observer: MutationObserver | null = null;
let busy = false;

/** Whether `now` is `english` or its translation in a language loaded (the one shown before a switch, too). */
const shows = (now: string, english: string, ctx?: string | null) => now === english || now === rebrand(english) || (Object.keys(TABLES) as Lang[]).some((l) => {
  const x = translate(english, l, ctx);
  return x != null && (now === x || now === rebrand(x));
});

/** The meaning an element's phrases take (`data-i18n-ctx` on it or around it). */
const ctxOf = (el: Element | null) => el?.closest('[data-i18n-ctx]')?.getAttribute('data-i18n-ctx') ?? null;

/**
 * Where the translator leaves phrases alone: what is typed in (a textarea, an editable box), what opts out, and a drawing's own
 * marks (an SVG's text and titles are the engine's). An HTML control standing in an SVG's `foreignObject` (a sheet's view
 * buttons, forum topic 648) is the interface's, so it is translated.
 */
export function skipsTranslation(el: { closest: (selector: string) => unknown } | null): boolean {
  if (!el) return false;
  if (el.closest('textarea, [contenteditable], [data-no-i18n]')) return true;
  return !!el.closest('svg') && !el.closest('foreignObject');
}
const skip = (el: Element | null) => skipsTranslation(el);

function textNode(n: Text) {
  if (skip(n.parentElement)) return;
  const now = n.nodeValue ?? '';
  const known = originals.get(n);
  const ctx = ctxOf(n.parentElement);
  // The English it shows now (React may have written new English since).
  const english = known != null && shows(now, known, ctx) ? known : now;
  originals.set(n, english);
  const want = rebrand(translate(english, undefined, ctx) ?? english);
  if (want !== now) n.nodeValue = want;
}

function attributes(el: Element) {
  if (skip(el)) return;
  const saved = attrOriginals.get(el) ?? {};
  const ctx = ctxOf(el);
  for (const a of ATTRS) {
    const now = el.getAttribute(a);
    if (now == null) continue;
    const english = saved[a] != null && shows(now, saved[a], ctx) ? saved[a] : now;
    saved[a] = english;
    const want = rebrand(translate(english, undefined, ctx) ?? english);
    if (want !== now) el.setAttribute(a, want);
  }
  attrOriginals.set(el, saved);
}

function walk(node: Node) {
  if (node.nodeType === Node.TEXT_NODE) { textNode(node as Text); return; }
  if (node.nodeType !== Node.ELEMENT_NODE) return;
  const el = node as Element;
  if (el.tagName === 'TEXTAREA') return;
  // A drawing's marks are left alone; only the interface's controls it holds (foreignObject) are translated.
  if (el.tagName === 'svg') { el.querySelectorAll('foreignObject').forEach((f) => { attributes(f); for (const c of Array.from(f.childNodes)) walk(c); }); return; }
  attributes(el);
  for (const c of Array.from(el.childNodes)) walk(c);
}

function retranslate() {
  if (!root) return;
  busy = true;
  try { walk(root); } finally { busy = false; }
}

/** Keeps everything under `el` in the language chosen, as it changes. */
export function startTranslator(el: HTMLElement): void {
  root = el;
  mark(useLang.getState().lang);
  observer?.disconnect();
  observer = new MutationObserver((records) => {
    if (busy) return;
    busy = true;
    try {
      for (const r of records) {
        if (r.type === 'characterData') textNode(r.target as Text);
        else if (r.type === 'attributes') attributes(r.target as Element);
        else r.addedNodes.forEach(walk);
      }
    } finally { busy = false; }
  });
  observer.observe(el, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ATTRS });
  retranslate();
}
