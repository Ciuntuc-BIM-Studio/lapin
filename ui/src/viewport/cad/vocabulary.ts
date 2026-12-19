/**
 * The typed vocabulary (docs/plan-unified-modelling.md, decision 3800, stage U1): every drawing and modelling command with the
 * words Rhino calls it by, beside AutoCAD's. The words are data (vocabulary.json), so the command catalogue, the guide's
 * Commands page and HELP read the same table. Rhino's words are aliases: a word an existing command already owns keeps its
 * meaning, and no AutoCAD word, shortcut or alias of the user's is ever replaced.
 */

import table from './vocabulary.json';

export interface VocabEntry {
  /** The command's first name in the command table (LINE), or its own word when a ribbon tool answers it (PUSHPULL). */
  command: string;
  label: string;
  /** AutoCAD's words for it, as the command table has them (the guide's table shows them; the test keeps the two the same). */
  autocad: string[];
  /** Rhino's words, as Rhino writes them (InterpCrv); typed in any case. */
  rhino: string[];
  /** Where it runs, in a few words. */
  where: string;
  /** Its prompts, in order (what HELP lists). */
  prompts: string[];
  /** The engine commands it ends in. */
  engine: string[];
  /** A ribbon tool that answers the word instead of a command-line command (Push/Pull). */
  tool?: string;
}

export const VOCABULARY: readonly VocabEntry[] = table.words as VocabEntry[];

const up = (s: string) => s.trim().toUpperCase();

/** Rhino's word (any case) → its entry. */
const BY_WORD = new Map<string, VocabEntry>();
for (const e of VOCABULARY) for (const w of e.rhino) if (!BY_WORD.has(up(w))) BY_WORD.set(up(w), e);

/** The entry a Rhino word names, or undefined. */
export const entryOfWord = (word: string): VocabEntry | undefined => BY_WORD.get(up(word));

/** The entry of a command (by any of its names). */
export const entryOfCommand = (names: readonly string[]): VocabEntry | undefined => VOCABULARY.find((e) => names.includes(e.command));

/** Rhino's words for a command's names, upper case, those its own names do not already have (the aliases it gains). */
export const rhinoAliasesOf = (names: readonly string[]): string[] => {
  const e = entryOfCommand(names);
  return e ? e.rhino.map(up).filter((w) => !names.includes(w)) : [];
};

/** The ribbon tool's ids a Rhino word may start (PushPull), by the upper-case word. */
export const TOOL_ALIASES: Record<string, string> = Object.fromEntries(
  VOCABULARY.filter((e) => e.tool).flatMap((e) => [up(e.command), ...e.rhino.map(up)].map((w) => [w, e.tool as string])),
);

/**
 * Who answers 3D when the selection is Studio solids: UNION, SUBTRACT and INTERSECT (and Rhino's Boolean words) act on drafted
 * shapes in a view, and on Studio's solids in 3D. Studio sets it; it returns true when it took the selection.
 */
export const solidBoolean: { run: ((op: 'union' | 'subtract' | 'intersect') => boolean) | null } = { run: null };

/**
 * EXPLODE on placed parts (stage U7: "EXPLODEPART is Explode on a placed part"): EXPLODE works on drafted shapes, and when the
 * selection is only placed parts Studio answers it with `studio.explodePart`. Studio sets it; it returns true when it took them.
 */
export const explodePlacedParts: { run: ((ids: readonly string[]) => boolean) | null } = { run: null };

/** Lines HELP writes for a word (a command's name, an alias, or a Rhino word), or null when the word is unknown. */
export function helpLines(word: string, names: readonly string[] | undefined): string[] | null {
  const e = entryOfWord(word) ?? (names ? entryOfCommand(names) : undefined);
  if (!e) return names ? [`${names[0]}: ${names.slice(1).join(', ') || 'no other words'}.`] : null;
  const all = [...(names ?? [e.command]), ...e.rhino.map(up)].filter((w, i, a) => a.indexOf(w) === i);
  return [`${e.label}: ${all.join(', ')}.`, `Runs in: ${e.where}.`, ...e.prompts.map((p, i) => `  ${i + 1}. ${p}`)];
}

/** The commands HELP lists with no word: each with its words. */
export const helpOverview = (): string[] => VOCABULARY.map((e) => `${e.label}: ${[e.command, ...e.rhino.map(up)].filter((w, i, a) => a.indexOf(w) === i).join(', ')}`);
