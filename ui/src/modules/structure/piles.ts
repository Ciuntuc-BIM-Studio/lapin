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

/** How a pile's head is held in its footing (decision 1026): pinned (articulated, the default) or fixed. */
export type PileConnection = 'pinned' | 'fixed';
export const PILE_CONNECTIONS = [['pinned', 'Pinned'], ['fixed', 'Fixed']] as const;
/** A head's connection as said, else pinned. */
export const connectionOf = (v: unknown): PileConnection => (v === 'fixed' ? 'fixed' : 'pinned');
/**
 * How far the intact concrete head goes into the footing when neither the pile nor its type says (m): NP 123 9.4.4, indicative,
 * 5 cm for a pinned head (9.4.4.1), 15 cm for a fixed one (9.4.4.2); the engine's Piles.DefaultEmbed.
 */
export const defaultEmbed = (c: PileConnection): number => (c === 'fixed' ? 0.15 : 0.05);
/** The type dialog's placeholder for an embedment left to the code. */
export const defaultEmbedHint = (c: PileConnection): string => `${Math.round(defaultEmbed(c) * 100)} cm (NP 123)`;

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
  /** How the head is held in the footing. */
  connection: PileConnection;
  /** How far the head goes into the footing (m); null: NP 123 9.4.4's by the connection. */
  embed: number | null;
}

export const NEW_PILE: PileDraft = { shape: 'circle', width: 0.6, depth: 0.6, length: 12, kind: 'BORED', construction: 'CAST_IN_PLACE', bell: null, connection: 'pinned', embed: null };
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
    connection: connectionOf(t.props.connection),
    embed: typeof t.props.embed === 'number' && Number.isFinite(t.props.embed) ? t.props.embed : null,
  };
}

/**
 * What createPileType (or updateType, with the id) is sent: the section (unless a library profile is given instead), the length,
 * kind and construction, the bell (round piles only; null takes it away on a save), the head's connection, its embedment (left out
 * for the code's default; null on a save takes the type's own away), the material by name when one is given.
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
  out.connection = d.connection;
  if (d.embed != null) out.embed = d.embed;
  else if (opts.save) out.embed = null;
  if (opts.material?.trim()) out.material = opts.material.trim();
  return out;
}

/** What is wrong with a draft before it goes to the engine (the engine says it too); null when nothing is. */
export function pileProblem(d: PileDraft): string | null {
  if (!(d.length > 0)) return 'A pile\'s length must be positive.';
  if (d.embed != null && !(d.embed >= 0)) return 'A pile\'s head goes into its footing, not out of it.';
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

/** The least anchorage of a pile's longitudinal bars into its footing (NP 123 9.4.4), as structure.pileLevel gives it: information, Lapin models no pile bars. */
export interface BarAnchorage { metres?: number | null; diameters?: number | null; rule: string }

/** A pile's level as the engine works it out (structure.pileLevel): absolute elevations. */
export interface PileLevel {
  top: number;
  bottom: number;
  /** cap: its head in the footing it carries; storey: its level's elevation plus its top offset. */
  rule: 'cap' | 'storey';
  length: number;
  cap?: { id: string; name: string };
  /** How far its head goes into the footing (m): its own, its type's, else NP 123 9.4.4's by the connection. */
  embed?: number;
  connection?: PileConnection;
  barAnchorage?: BarAnchorage;
}

/** How far a pile's head goes into its footing (m): its own, else its type's, else NP 123 9.4.4's by its type's connection. */
export function embedOf(pile: NodeDto, type?: NodeDto | null): number {
  if (typeof pile.props.embed === 'number') return pile.props.embed;
  if (typeof type?.props.embed === 'number') return type.props.embed;
  return defaultEmbed(connectionOf(type?.props.connection));
}

/** Whose the embedment is: the pile's own, its type's, or the code's default (NP 123 9.4.4). */
export const embedSource = (pile: NodeDto, type?: NodeDto | null): 'own' | 'type' | 'code' =>
  typeof pile.props.embed === 'number' ? 'own' : typeof type?.props.embed === 'number' ? 'type' : 'code';

/**
 * The bars' least anchorage in a few parts the properties show: the amount ("25 cm", "20 Ø"), whether it is by calculation (a fixed
 * head: EN 1992-1-1 8.4.4, lbd, not under the amount), and the clause it comes from.
 */
export function anchorageParts(a: BarAnchorage | null | undefined): { amount: string; calculated: boolean; clause: string } | null {
  if (!a) return null;
  if (typeof a.metres === 'number') return { amount: `${Math.round(a.metres * 100)} cm`, calculated: false, clause: 'NP 123 9.4.4.1' };
  if (typeof a.diameters === 'number') return { amount: `${a.diameters} Ø`, calculated: true, clause: 'EN 1992-1-1 8.4.4' };
  return null;
}
