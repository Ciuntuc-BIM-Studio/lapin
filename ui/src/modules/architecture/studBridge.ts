/**
 * A layer bridged by studs (forum topic 412, decisions 1880–1882): the studs' material, their width and centre-to-centre spacing
 * (the fraction derived and shown), or the fraction typed as a labelled fallback; for a timber-frame wall type's core, the width and
 * spacing taken from its frame. The engine works the U-value out by EN ISO 6946 § 6.7's upper and lower limits.
 */

/** The studs as the wall types dialog edits them: material by name, width and spacing (m), the fraction (0–1) typed as a fallback. */
export interface BridgeRow { material: string; width: number | null; spacing: number | null; fraction: number | null }

/** The studs as a layer holds them (`bridge` on an IfcMaterialLayer): the material's id. */
export interface LayerBridgeJson { material: string; width?: number | null; spacing?: number | null; fraction?: number | null }

/** A new bridge: timber studs 45 mm wide at 600 mm centres. */
export const newBridge = (material = 'Timber'): BridgeRow => ({ material, width: 0.045, spacing: 0.6, fraction: null });

/** The studs' share of the layer: width / spacing when both are given, else the fraction typed; null without either. */
export function bridgeShare(b: { width?: number | null; spacing?: number | null; fraction?: number | null } | null | undefined): number | null {
  if (!b) return null;
  if (typeof b.width === 'number' && typeof b.spacing === 'number' && b.spacing > 0) return b.width / b.spacing;
  return typeof b.fraction === 'number' ? b.fraction : null;
}

/** Whether the share is worked out from width and spacing (not the fallback fraction). */
export const bridgeDerived = (b: BridgeRow) => typeof b.width === 'number' && typeof b.spacing === 'number';

export { fmtPercent } from '../core/thermal';

/** A percentage typed in a box ("7,5", "7.5 %"), as a fraction (0.075); null when it is not one between 0 and 100. */
export function parsePercent(text: string): number | null {
  const s = text.trim().replace(/\s*%$/, '').replace(',', '.');
  if (!/^\d+(\.\d+)?$|^\.\d+$/.test(s)) return null;
  const v = Number(s);
  return v > 0 && v < 100 ? v / 100 : null;
}

/** The row read from a layer, its material's name from its id. */
export function bridgeRow(b: LayerBridgeJson | null | undefined, name: (id: string) => string): BridgeRow | null {
  if (!b || typeof b.material !== 'string') return null;
  return { material: name(b.material), width: b.width ?? null, spacing: b.spacing ?? null, fraction: b.fraction ?? null };
}

/** What a command takes: the material by name, width and spacing when both are given (the fraction then worked out, not sent), else the fraction. */
export function bridgeJson(b: BridgeRow | null): { material: string; width?: number; spacing?: number; fraction?: number } | null {
  if (!b) return null;
  const material = b.material.trim() || 'Timber';
  if (typeof b.width === 'number' && typeof b.spacing === 'number') return { material, width: b.width, spacing: b.spacing };
  if (typeof b.fraction === 'number') return { material, fraction: b.fraction };
  return { material, ...(typeof b.width === 'number' ? { width: b.width } : {}), ...(typeof b.spacing === 'number' ? { spacing: b.spacing } : {}) };
}

/** A timber-frame wall type's studs (the wood module's `wood` on the type): their width along the wall (the section's first size) and spacing; null when it is not one. */
export function frameStuds(wood: unknown): { width: number; spacing: number } | null {
  if (!wood || typeof wood !== 'object') return null;
  const w = wood as { construction?: unknown; studSection?: unknown; spacing?: unknown };
  if (w.construction !== 'timberFrame') return null;
  const m = /^\s*(\d+(?:\.\d+)?)\s*x\s*(\d+(?:\.\d+)?)\s*(mm|cm)?\s*$/.exec(typeof w.studSection === 'string' ? w.studSection : '45x145 mm');
  const unit = m?.[3] === 'cm' ? 0.01 : 0.001;
  return { width: m ? Number(m[1]) * unit : 0.045, spacing: typeof w.spacing === 'number' ? w.spacing : 0.6 };
}
