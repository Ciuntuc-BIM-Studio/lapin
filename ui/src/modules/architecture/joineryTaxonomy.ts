/**
 * Doors' and windows' classification (forum topic 313, decision 943), as the engine's `architecture.joineryTaxonomy` gives it:
 * the categories, each one's families with their codes, which operation properties apply to a family, and the panel
 * operations a family's configurator offers. A field that does not apply ("na") is not shown.
 */

import { useEffect, useState } from 'react';
import { query } from '../../engine/session';

export type Applies = 'applicable' | 'conditional' | 'na';
export interface Family { key: string; label: string; subtypes: { code: string; label: string; geometry?: boolean }[]; applies: Record<string, Applies>; operations: string[] | null }
export interface KindTaxonomy { categories: { key: string; families: string[] }[]; properties: string[]; families: Family[] }
export interface Taxonomy { categories: string[]; operationModes: string[]; lods: number[]; modelSources: string[]; door: KindTaxonomy; window: KindTaxonomy }
export interface JoineryClass { category: string; family: string; subtype?: string | null; operationMode?: string | null }
export interface PlanSymbol { name: string; symbol?: string | null; lods?: number[] | null; fit?: boolean }
export interface Model3D { name: string; source: string; lods?: number[] | null }
export interface Representations { plan?: PlanSymbol[] | null; models?: Model3D[] | null }

export const CATEGORY_LABELS: Record<string, string> = { door: 'Door', window: 'Window', assembly: 'Assembly', 'curtain-wall': 'Curtain wall' };
export const MODE_LABELS: Record<string, string> = { manual: 'Manual', automatic: 'Automatic / motorised' };

let cached: Taxonomy | null = null;

/** The engine's taxonomy, asked once per session. */
export function useJoineryTaxonomy(): Taxonomy | null {
  const [t, setT] = useState<Taxonomy | null>(cached);
  useEffect(() => {
    if (cached) return;
    let live = true;
    void query<Taxonomy>('architecture.joineryTaxonomy', {}).then((r) => { cached = r; if (live) setT(r); });
    return () => { live = false; };
  }, []);
  return t;
}

export function familyOf(tax: Taxonomy | null, kind: 'door' | 'window', key: string | null | undefined): Family | undefined {
  return tax?.[kind].families.find((f) => f.key === key);
}

/** The families a category offers a door or window type. */
export function familiesIn(tax: Taxonomy, kind: 'door' | 'window', category: string): Family[] {
  const keys = tax[kind].categories.find((c) => c.key === category)?.families ?? [];
  return tax[kind].families.filter((f) => keys.includes(f.key));
}

/** Whether a property is shown for a family: unless it does not apply. */
export function shows(family: Family | undefined, property: string): boolean {
  return (family?.applies[property] ?? 'applicable') !== 'na';
}

/**
 * The operations the configurator offers a type of its own classification: its family's, with those its panels already have
 * (so a type made before its classification loses nothing); every one when it has no classification of its own.
 */
export function offeredOperations(all: string[], family: Family | undefined, inUse: string[]): string[] {
  if (!family?.operations) return all;
  const allowed = new Set([...family.operations, ...inUse]);
  return all.filter((o) => allowed.has(o));
}

/**
 * A classification moved to another category or family: the family the category offers (the first when the old one is not
 * in it), its code kept only when the family has it, the operation mode only where it applies.
 */
export function reclassified(tax: Taxonomy, kind: 'door' | 'window', c: JoineryClass, patch: Partial<JoineryClass>): JoineryClass {
  const next = { ...c, ...patch };
  const families = familiesIn(tax, kind, next.category);
  if (!families.some((f) => f.key === next.family)) next.family = families[0]?.key ?? next.family;
  const fam = families.find((f) => f.key === next.family);
  if (next.subtype && !fam?.subtypes.some((s) => s.code === next.subtype)) next.subtype = null;
  if (!shows(fam, 'operationMode')) next.operationMode = null;
  return next;
}

/** A type's classification its panels do not make (forum topic 325): what the panels make, beside what was chosen. */
export interface Mismatch { derived: JoineryClass; chosen: JoineryClass }

/** A classification as the note names it: the code and its label, else the family's label. */
export function classLabel(tax: Taxonomy, kind: 'door' | 'window', c: JoineryClass): string {
  const fam = familyOf(tax, kind, c.family);
  const sub = fam?.subtypes.find((s) => s.code === c.subtype);
  return sub ? `${sub.code} ${sub.label}` : fam?.label ?? c.family;
}

/**
 * What the style manager offers for a classification's geometry (forum topic 325): "apply" when its code has one plain
 * geometry the engine builds (Apply its geometry), "none" when its code has none (drawn in Edit geometry…), null when no
 * code is chosen or the classification is worked out from the panels (nothing to apply).
 */
export function geometryOffer(fam: Family | undefined, c: JoineryClass | null, own: boolean): 'apply' | 'none' | null {
  if (!own || !c?.subtype) return null;
  return fam?.subtypes.find((s) => s.code === c.subtype)?.geometry ? 'apply' : 'none';
}

/** A plan symbol's LODs with one LOD given to it alone (taken from the others), or taken away from it. */
export function withLod(plan: PlanSymbol[], index: number, lod: number, on: boolean): PlanSymbol[] {
  return plan.map((p, i) => {
    const lods = (p.lods ?? []).filter((l) => l !== lod);
    return { ...p, lods: i === index && on ? [...lods, lod].sort((a, b) => a - b) : lods };
  });
}

/** A level of development as the dialog and its preview name it: 300 stands for 350 and 400 too. */
export function lodLabel(lod: number): string {
  return `LOD ${lod}${lod === 300 ? '+' : ''}`;
}
