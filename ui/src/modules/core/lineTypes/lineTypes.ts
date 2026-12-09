/** The engine's line types (docs/plan-user-extensibility.md §3.6): the list the project has, kept fresh, and the dashes the screen draws with. */

import { useEffect, useState } from 'react';
import { query, useSession } from '../../../engine/session';
import { ask, runOk as run } from '../LibraryChoices';
import { DASHES } from '../../../viewport/planDetail';
import { MODEL_PREVIEW_SCALE, type LineElement, type LineSizing, type LineTypesDto, type ReadLineType } from './lineTypeModel';

/** The project's own line types' dashes added to the table the plan draws with (and the ones of removed types taken out). */
let own: string[] = [];
function share(lt: LineTypesDto): void {
  for (const n of own) delete DASHES[n];
  own = lt.own.map((o) => o.name);
  for (const o of lt.own) DASHES[o.name] = o.dashes;
}

export const lineTypes = () => query<LineTypesDto>('standards.lineTypes');

/** The line types of the project and Lapin's; refreshed whenever the project changes. */
export function useLineTypes(): LineTypesDto | null {
  const version = useSession((s) => s.version);
  const [lt, setLt] = useState<LineTypesDto | null>(null);
  useEffect(() => {
    let live = true;
    void lineTypes().then((r) => { if (live && r) { share(r); setLt((was) => (was && JSON.stringify(was) === JSON.stringify(r) ? was : r)); } });
    return () => { live = false; };
  }, [version]);
  return lt;
}

export const setLineType = (args: { name: string; dashes?: number[]; description?: string; newName?: string; elements?: LineElement[]; repeat?: number | null; sizing?: LineSizing | 'paper' }) =>
  run<{ name: string }>('standards.setLineType', args);

/** A line type laid by the engine as it prints (decision 1110): strokes, fills and texts in paper mm, y up. */
export interface LinePreview { strokes: number[][]; fills: number[][]; texts: { x: number; y: number; text: string; height: number; angle: number; anchor: string; baseline: string; font?: string }[] }
const previews = new Map<string, Promise<LinePreview | null>>();
/** The engine's preview of a pattern along a line `length` mm long (with a bend when `corner`), kept by what it shows. */
export function previewLineType(def: { dashes: number[]; elements?: LineElement[] | null; repeat?: number | null; sizing?: LineSizing }, length: number, corner = false): Promise<LinePreview | null> {
  const key = JSON.stringify([def.dashes, def.elements ?? null, def.repeat ?? null, def.sizing ?? null, length, corner]);
  let hit = previews.get(key);
  if (!hit) {
    if (previews.size > 200) previews.clear();
    hit = query<LinePreview>('standards.lineTypePreview', { def: { dashes: def.dashes, elements: def.elements ?? [], repeat: def.repeat ?? null, sizing: def.sizing ?? null }, length, corner, scale: MODEL_PREVIEW_SCALE }).catch(() => null);
    previews.set(key, hit);
  }
  return hit;
}
export const removeLineType = (name: string) => run<unknown>('standards.removeLineType', { name });
export const readLin = (text: string, units: 'mm' | 'in') => ask<{ lineTypes: ReadLineType[]; skipped: string[] }>('standards.readLin', { text, units });
export const importLin = (args: { text: string; units: 'mm' | 'in'; names?: string[]; choices?: Record<string, string>; all?: string }) =>
  run<{ added: number; updated: number; skipped: number }>('standards.importLin', args);
export const exportLin = (names?: string[]) => ask<{ text: string; file: string }>('standards.exportLin', names ? { names } : {});
