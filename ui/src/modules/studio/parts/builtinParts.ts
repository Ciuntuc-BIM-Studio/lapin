/**
 * Lapin's own parts in the Library (their names kept as they are, as a product's; what they are said in the interface's language) (decision 1233, docs/plan-cutter-bodies.md §4): a cabinet carcass, its shelf pin holes (a cutter)
 * and an adjustable shelf, from the engine (`studio.builtinParts`), each added to the project once (`studio.addBuiltinPart`, by its
 * key) and put in hand; and the kit **Cabinet with adjustable shelf**, the carcass placed with the shelf inserted in one step.
 * `builtinPartEntries` is the rule apart from the engine (tested in builtinParts.test.ts); the provider below asks the engine.
 */

import { notify } from '../../../app/store';
import { execute, query, useSession } from '../../../engine/session';
import { t as tr } from '../../../i18n';
import { libraryKind, type LibraryPicture } from '../../../platform/libraries';
import { registerBuiltinEntries, type CatalogEntry } from '../../../shell/catalogEntries';
import { startPlacingPart } from '../families/FamilyTools';

/** A built-in part as `studio.builtinParts` gives it: its key, name, what it is, and its .lapinpart text. */
export interface BuiltinPart { key: string; name: string; description: string; text: string }

/** The kit: a carcass with an adjustable shelf inserted, placed in one step. */
export const KIT = { key: 'kit-cabinet-adjustable-shelf', name: 'Cabinet with adjustable shelf', parts: ['cabinet-carcass', 'adjustable-shelf'] } as const;

export interface BuiltinActions {
  /** The parts of these keys in the project (added once), their ids in order; null when it could not be done. */
  add: (keys: string[]) => Promise<string[] | null>;
  /** Put in hand to place, with parts inserted into it. */
  place: (id: string, withIds?: string[]) => void;
  /** A part file's picture. */
  picture: (text: string) => Promise<LibraryPicture | null>;
  said: (text: string) => void;
}

/** The Library's entries for Lapin's parts and the kit (when its parts are there). */
export function builtinPartEntries(parts: BuiltinPart[], act: BuiltinActions): CatalogEntry[] {
  const entries: CatalogEntry[] = parts.map((b) => ({
    key: `builtin:lapinpart:${b.key}`, kind: 'lapinpart', name: b.name, detail: tr(b.description), source: 'builtin',
    add: async () => { if (await act.add([b.key])) act.said(`${tr('Part added to the project')}: ${b.name}.`); },
    place: async () => { const ids = await act.add([b.key]); if (ids?.[0]) act.place(ids[0]); },
    pictureOf: () => act.picture(b.text),
  }));
  const kit = KIT.parts.map((k) => parts.find((p) => p.key === k));
  if (kit.every(Boolean)) {
    entries.push({
      key: `builtin:lapinpart:${KIT.key}`, kind: 'lapinpart', name: KIT.name, source: 'builtin',
      detail: tr('A carcass with an adjustable shelf inserted: its pin holes drilled into the sides, following the carcass.'),
      add: async () => { if (await act.add([...KIT.parts])) act.said(`${tr('Parts added to the project')}: ${KIT.parts.map((k) => parts.find((p) => p.key === k)!.name).join(', ')}.`); },
      place: async () => { const ids = await act.add([...KIT.parts]); if (ids && ids.length === KIT.parts.length) act.place(ids[0], ids.slice(1)); },
      pictureOf: () => act.picture(kit[1]!.text),
    });
  }
  return entries;
}

/** Lapin's parts are the engine's own, the same for as long as it runs: asked once, not each time the Library is gathered. */
let known: BuiltinPart[] | null = null;

/** The Library's entries (an open project only). */
async function provider(): Promise<CatalogEntry[]> {
  if (!useSession.getState().connected) return [];
  const parts = known ?? await query<BuiltinPart[]>('studio.builtinParts');
  if (!parts?.length) return [];
  known = parts;
  return builtinPartEntries(parts, {
    add: async (keys) => {
      const r = await execute('studio.addBuiltinPart', { keys }) as { ids?: string[] } | null;
      const e = useSession.getState().error;
      if (e) { notify(e); return null; }
      return r?.ids ?? null;
    },
    place: (id, withIds) => startPlacingPart(id, withIds),
    picture: (text) => libraryKind('lapinpart')?.picture?.(text) ?? Promise.resolve(null),
    said: (text) => notify(text),
  });
}

registerBuiltinEntries(provider);
