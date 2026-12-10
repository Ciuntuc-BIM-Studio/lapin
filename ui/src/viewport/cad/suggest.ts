/**
 * The command line's suggestions (docs/plan-ui-consolidation.md, T6): what a typed word may be, ranked. Pure and offline: it
 * knows nothing of the app, only the candidates it is given (suggestSources.ts makes them from the command-line commands, the
 * ribbon's tools and the app's commands) and the keys of the recent ones.
 *
 * Ranking, best first: (0) the word is exactly an alias, a shortcut or the name; (1) an alias or a word of the name starts with
 * it; (2) the name or an alias contains it; (3) the description, the tab or the shortcut's text contains it. Inside a tier the
 * recent commands go first, then the shorter name, then the alphabet.
 */

/** Something the command line can start: its name, the words one types for it, what it is, where it lives, how it runs. */
export interface Candidate {
  /** One per command, whatever it is called: the keys history and recents go by. */
  key: string;
  /** The name as shown. */
  label: string;
  /** Other names that count as its name (the English one, when the label is translated). */
  names?: string[];
  /** The words that can be typed for it, upper case: LINE, L, WA. */
  aliases: string[];
  /** What it does, in a few words (the tool's tooltip, else nothing). */
  description?: string;
  /** Its keys as the interface shows them ("WA", "Ctrl+Z"). */
  shortcut?: string;
  /** The tab and group, or the part of the app, it comes from. */
  source: string;
  /** Starts it. */
  run: () => unknown;
}

export type Tier = 0 | 1 | 2 | 3;

const norm = (s: string) => s.trim().toLowerCase();
const wordsOf = (s: string) => norm(s).split(/[^\p{L}\p{N}]+/u).filter(Boolean);

/** How well `q` (lower case, not empty) fits a candidate, or null when it does not. */
export function tierOf(c: Candidate, q: string): Tier | null {
  const names = [c.label, ...(c.names ?? [])].map(norm);
  const aliases = c.aliases.map(norm);
  const shortcut = norm(c.shortcut ?? '');
  if (aliases.includes(q) || names.includes(q) || (shortcut !== '' && shortcut === q)) return 0;
  if (aliases.some((a) => a.startsWith(q)) || names.some((n) => n.startsWith(q) || wordsOf(n).some((w) => w.startsWith(q)))) return 1;
  if (names.some((n) => n.includes(q)) || aliases.some((a) => a.includes(q))) return 2;
  if (norm(c.description ?? '').includes(q) || norm(c.source).includes(q) || shortcut.includes(q)) return 3;
  return null;
}

/** The same command once: candidates sharing a key merge (the first one's text, every alias, the first shortcut and description). */
export function mergeCandidates(list: readonly Candidate[]): Candidate[] {
  const byKey = new Map<string, Candidate>();
  for (const c of list) {
    const had = byKey.get(c.key);
    if (!had) { byKey.set(c.key, { ...c, aliases: [...new Set(c.aliases.map((a) => a.toUpperCase()))] }); continue; }
    had.aliases = [...new Set([...had.aliases, ...c.aliases.map((a) => a.toUpperCase())])];
    had.shortcut ??= c.shortcut;
    had.description ??= c.description;
  }
  return [...byKey.values()];
}

/**
 * The same command under two names, once: a candidate that only the command line (or no tab) has (`donors`: their sources) goes
 * into the one other candidate of the same name (a tab's tool: Coincident, Extrude, Mitre), its words and keys added to that row.
 * With two or more of that name, or none, it stays: they may be different commands.
 */
export function foldTwins(list: readonly Candidate[], donors: readonly string[]): Candidate[] {
  const label = (c: Candidate) => norm(c.label);
  const hosts = new Map<string, Candidate[]>();
  for (const c of list) if (!donors.includes(c.source)) hosts.set(label(c), [...(hosts.get(label(c)) ?? []), c]);
  // A name only donors have: its tool (a key `cmd:`), if it has one, takes the command line's word.
  const tools = new Map<string, Candidate[]>();
  for (const c of list) if (donors.includes(c.source) && c.key.startsWith('cmd:') && !hosts.has(label(c))) tools.set(label(c), [...(tools.get(label(c)) ?? []), c]);
  const out: Candidate[] = [];
  for (const c of list) {
    const host = donors.includes(c.source) ? (hosts.get(label(c)) ?? (c.key.startsWith('cmd:') ? undefined : tools.get(label(c)))) : undefined;
    if (host?.length === 1) {
      host[0].aliases = [...new Set([...host[0].aliases, ...c.aliases.map((a) => a.toUpperCase())])];
      host[0].shortcut ??= c.shortcut;
      host[0].description ??= c.description;
    } else out.push(c);
  }
  return out;
}

export const MAX_SUGGESTIONS = 8;

/** The candidates a typed word may be, best first (at most `limit`); the keys in `recents` (newest first) win ties. */
export function rankSuggestions(query: string, candidates: readonly Candidate[], recents: readonly string[] = [], limit = MAX_SUGGESTIONS): Candidate[] {
  const q = norm(query);
  if (!q) return [];
  const recentRank = new Map(recents.map((k, i) => [k, i]));
  const scored: { c: Candidate; tier: Tier }[] = [];
  const seen = new Set<string>();
  for (const c of candidates) {
    if (seen.has(c.key)) continue;
    seen.add(c.key);
    const tier = tierOf(c, q);
    if (tier !== null) scored.push({ c, tier });
  }
  scored.sort((a, b) => a.tier - b.tier
    || (recentRank.get(a.c.key) ?? 1e9) - (recentRank.get(b.c.key) ?? 1e9)
    || a.c.label.length - b.c.label.length
    || a.c.label.localeCompare(b.c.label));
  return scored.slice(0, limit).map((x) => x.c);
}

/**
 * An empty line's list: the recent commands first (those still known), then what the selection offers (never the same twice),
 * at most `limit` in all.
 */
export function emptySuggestions(candidates: readonly Candidate[], recents: readonly string[], forSelection: readonly Candidate[] = [], limit = MAX_SUGGESTIONS): Candidate[] {
  const byKey = new Map(candidates.map((c) => [c.key, c]));
  const out: Candidate[] = [];
  const seen = new Set<string>();
  for (const k of recents) { const c = byKey.get(k); if (c && !seen.has(k)) { seen.add(k); out.push(c); } }
  for (const c of forSelection) if (!seen.has(c.key)) { seen.add(c.key); out.push(c); }
  return out.slice(0, limit);
}

/** The candidate a typed word is exactly (an alias, a shortcut or the name), for the history of what was typed. */
export function exactMatch(word: string, candidates: readonly Candidate[]): Candidate | null {
  const q = norm(word);
  if (!q) return null;
  return candidates.find((c) => c.aliases.some((a) => norm(a) === q)) ?? null;
}
