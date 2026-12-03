/**
 * Piles and pile caps (decision 1018): a pile type as the structure types dialog edits it and as the engine takes it
 * (structure.createPileType / updateType), a pile type in a few words, what the Pile cap and Piles under footings tools ask
 * for, and a pile's level as the engine works it out (structure.pileLevel).
 */

import type { NodeDto } from '../../engine/protocol';
import type { ModelState } from '../../engine/model';

/** IFC's IfcPileTypeEnum (USERDEFINED and NOTDEFINED aside), with the label the dialog shows. */
export const PILE_KINDS = [
  ['BORED', 'Bored'], ['DRIVEN', 'Driven'], ['JETGROUTING', 'Jet grouting'], ['COHESION', 'Cohesion'], ['FRICTION', 'Friction'], ['SUPPORT', 'Support'],
] as const;
/** IFC4's IfcPileConstructionEnum (USERDEFINED and NOTDEFINED aside). */
export const PILE_CONSTRUCTIONS = [
  ['CAST_IN_PLACE', 'Cast in place'], ['COMPOSITE', 'Composite'], ['PRECAST_CONCRETE', 'Precast concrete'], ['PREFAB_STEEL', 'Prefabricated steel'],
] as const;

export interface PileBell { diameter: number; height: number; foot: number }

/** A pile type as edited: a round or rectangular section (a library profile is sent apart), its length, kind and construction, its bell. */
export interface PileDraft {
  shape: 'circle' | 'rectangle';
  width: number;
  depth: number;
  length: number;
  kind: string;
  construction: string;
  /** Round piles only; null: none. */
  bell: PileBell | null;
}

export const NEW_PILE: PileDraft = { shape: 'circle', width: 0.6, depth: 0.6, length: 12, kind: 'BORED', construction: 'CAST_IN_PLACE', bell: null };
/** A bell's sizes when it is ticked for a shaft (twice the shaft, 0.6 m of cone on 0.3 m of foot). */
export const bellFor = (shaft: number): PileBell => ({ diameter: Math.round(shaft * 2 * 1000) / 1000, height: 0.6, foot: 0.3 });

const num = (v: unknown, fallback: number) => (typeof v === 'number' && Number.isFinite(v) ? v : fallback);

/** A pile type's values for the dialog. */
export function pileDraftOf(t: NodeDto): PileDraft {
  const s = t.props.section as { kind?: string; width?: number; depth?: number } | undefined;
  const shape = s?.kind === 'rectangle' ? 'rectangle' : 'circle';
  const width = num(s?.width, 0.6);
  const b = t.props.bell as Partial<PileBell> | undefined;
  return {
    shape, width, depth: shape === 'circle' ? width : num(s?.depth, width),
    length: num(t.props.length, 12),
    kind: typeof t.props.predefinedType === 'string' ? t.props.predefinedType : 'BORED',
    construction: typeof t.props.construction === 'string' ? t.props.construction : '',
    bell: b && typeof b.diameter === 'number' ? { diameter: b.diameter, height: num(b.height, 0.6), foot: num(b.foot, 0) } : null,
  };
}

/**
 * What createPileType (or updateType, with the id) is sent: the section (unless a library profile is given instead), the length,
 * kind and construction, the bell (round piles only; null takes it away on a save), the material by name when one is given.
 */
export function pileTypeArgs(d: PileDraft, opts: { library?: boolean; material?: string; save?: boolean } = {}): Record<string, unknown> {
  const out: Record<string, unknown> = {};
  if (!opts.library) out.section = { kind: d.shape, width: d.width, depth: d.shape === 'circle' ? d.width : d.depth };
  out.length = d.length;
  out.predefinedType = d.kind;
  if (d.construction) out.construction = d.construction;
  const bell = !opts.library && d.shape === 'circle' ? d.bell : null;
  if (bell) out.bell = bell;
  else if (opts.save) out.bell = null;
  if (opts.material?.trim()) out.material = opts.material.trim();
  return out;
}

/** What is wrong with a draft before it goes to the engine (the engine says it too); null when nothing is. */
export function pileProblem(d: PileDraft): string | null {
  if (!(d.length > 0)) return 'A pile\'s length must be positive.';
  if (d.shape === 'circle' && d.bell) {
    if (!(d.bell.diameter > d.width)) return 'A pile\'s bell is wider than its shaft.';
    if (!(d.bell.height + d.bell.foot < d.length)) return 'A pile\'s bell is shorter than the pile.';
  }
  return null;
}

/** A pile type in a few words: its section, its length, its kind (and a bell). */
export function describePile(t: NodeDto, size: (m: number) => string): string {
  const s = t.props.section as { kind?: string; width?: number; depth?: number; name?: string } | undefined;
  const section = !s ? '' : s.kind === 'circle' ? `Ø${size(s.width ?? 0)}` : s.kind === 'rectangle' ? `${size(s.width ?? 0)} × ${size(s.depth ?? 0)}` : s.name ?? s.kind ?? '';
  const bell = t.props.bell as { diameter?: number } | undefined;
  return [section, `${Math.round(num(t.props.length, 12) * 100) / 100} m`, typeof t.props.predefinedType === 'string' ? t.props.predefinedType : '',
    bell?.diameter ? `bell Ø${size(bell.diameter)}` : ''].filter(Boolean).join(' · ');
}

/** The Pile cap tool's choices: its piles along and across, the cap's depth. */
export interface CapPrefs { columns: number; rows: number; depth: number }

const count = (n: number) => Math.min(20, Math.max(1, Math.round(n)));

/** What addPileCap is sent besides the point and the storey. */
export const pileCapArgs = (p: CapPrefs): Record<string, unknown> => ({ columns: count(p.columns), rows: count(p.rows), depth: p.depth > 0 ? p.depth : 0.8 });

/** Piles under footings: the selected pad footings and pile caps (a footing at a point); null when none is selected. */
export function underFootingsIds(s: Pick<ModelState, 'nodes'>, selected: string[]): string[] | null {
  const ids = selected.filter((id) => { const n = s.nodes.get(id); return n?.type === 'IfcFooting' && Array.isArray(n.props.at); });
  return ids.length ? ids : null;
}

/** What pilesUnderFootings is sent: the footings, the pattern (1 to 20 each way). */
export const underFootingsArgs = (ids: string[], columns: number, rows: number): Record<string, unknown> => ({ ids, columns: count(columns), rows: count(rows) });

/** A pile's level as the engine works it out (structure.pileLevel): absolute elevations. */
export interface PileLevel {
  top: number;
  bottom: number;
  /** cap: its head in the footing it carries; storey: its level's elevation plus its top offset. */
  rule: 'cap' | 'storey';
  length: number;
  cap?: { id: string; name: string };
}

/** How far a pile's head goes into its footing (m): its own, else the engine's 100 mm. */
export const embedOf = (pile: NodeDto): number => num(pile.props.embed, 0.1);
