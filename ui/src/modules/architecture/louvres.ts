/**
 * Louvred (jalousie) windows in the doors and windows configurator (forum topic 408, decision 1569): a pane whose operation is a
 * louvre bank, its blades turning together between two carriers (or fixed). The engine lays the banks out, builds and draws them
 * (LouvreBanks.cs); these are the configurator's names and rules for the settings it edits. Sizes are indicative.
 */

export const LOUVRE_OPERATIONS = ['louvre', 'louvre-fixed'] as const;
export type LouvreOperation = (typeof LOUVRE_OPERATIONS)[number];

export const LOUVRE_LABELS: Record<LouvreOperation, string> = { louvre: 'Louvre (jalousie)', 'louvre-fixed': 'Fixed louvre' };

export const BLADES = ['glass', 'aluminium', 'timber'] as const;
export const BLADE_LABELS: Record<(typeof BLADES)[number], string> = { glass: 'Glass', aluminium: 'Aluminium', timber: 'Timber' };

export const OPERATORS = ['left', 'right', 'crank', 'none'] as const;
export const OPERATOR_LABELS: Record<(typeof OPERATORS)[number], string> = { left: 'Lever on the left', right: 'Lever on the right', crank: 'Crank', none: 'None' };

/** A bank's settings as the engine keeps them (JoineryLouvre); a missing field is the engine's default. */
export interface Louvre {
  blade?: (typeof BLADES)[number]; width?: number; thickness?: number | null; overlap?: number; count?: number | null;
  angle?: number; maxAngle?: number; operator?: (typeof OPERATORS)[number]; carrierWidth?: number; carrierDepth?: number;
}

/** The engine's defaults: glass blades 152 mm lapping 12 mm, closed, opening to 85°, a lever on the left (indicative). */
export const LOUVRE_DEFAULTS: Required<Omit<Louvre, 'thickness' | 'count'>> = {
  blade: 'glass', width: 0.152, overlap: 0.012, angle: 0, maxAngle: 85, operator: 'left', carrierWidth: 0.025, carrierDepth: 0.04,
};

/** A blade's thickness when the type gives none: glass 6 mm, aluminium 12 mm, timber 18 mm. */
export function bladeThickness(l: Louvre | null | undefined): number {
  if (l?.thickness != null) return l.thickness;
  return l?.blade === 'aluminium' ? 0.012 : l?.blade === 'timber' ? 0.018 : 0.006;
}

export const isLouvre = (op: string): op is LouvreOperation => (LOUVRE_OPERATIONS as readonly string[]).includes(op);

/** Whether a type has a louvre bank. */
export function hasLouvres(spec: { panels: { operation: string }[] }): boolean {
  return spec.panels.some((p) => isLouvre(p.operation));
}

/**
 * The settings with a change, kept as the engine reads them: an angle past the largest is brought back to it (the engine refuses one
 * past it), a largest angle within 0–90°, an overlap within half the blade, a count of blades 1 or more (or none: as many as fit).
 */
export function withLouvre(l: Louvre | null | undefined, patch: Partial<Louvre>): Louvre {
  const next: Louvre = { ...(l ?? {}), ...patch };
  const width = next.width ?? LOUVRE_DEFAULTS.width;
  const maxAngle = Math.min(90, Math.max(0, next.maxAngle ?? LOUVRE_DEFAULTS.maxAngle));
  if (next.maxAngle != null) next.maxAngle = maxAngle;
  if (next.angle != null) next.angle = Math.min(maxAngle, Math.max(0, next.angle));
  if (next.overlap != null) next.overlap = Math.min(width / 2, Math.max(0, next.overlap));
  if (next.count != null) next.count = next.count >= 1 ? Math.round(next.count) : null;
  return next;
}

/** A bank's read-out as the engine works it out (joineryPreview's `louvre`). */
export interface LouvreReadout {
  banks: { blades: number; pitch: number; overlap: number; length: number; left: number }[];
  quantities: Record<string, number>;
  warning?: string | null;
}
