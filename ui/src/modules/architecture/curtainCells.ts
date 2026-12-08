/** A curtain panel type as the engine keeps it (report #133, CurtainPanelSpec): what fills a curtain wall's cell. */
/** A fixed louvre bank's blades (forum topic 420, U2: the engine's JoineryLouvre): blade, width, overlap, count (none: from the overlap), angle (0 closed). */
export interface LouvreSpec { blade: 'glass' | 'aluminium' | 'timber'; width: number; overlap: number; angle: number; count?: number | null; thickness?: number | null }

/** A new louvre panel's blades: glass, 152 mm, 12 mm overlap, closed. */
export const LOUVRE_DEFAULT: LouvreSpec = { blade: 'glass', width: 0.152, overlap: 0.012, angle: 0 };

export interface PanelSpec {
  kind: 'glass' | 'solid' | 'framed' | 'empty' | 'louvre';
  thickness: number;
  offset: number;
  frameWidth?: number;
  frameDepth?: number;
  inset?: number;
  infill?: 'glass' | 'solid';
  material?: string | null;
  frameMaterial?: string | null;
  /** A louvre panel's bank (kind `louvre`); none: the defaults. */
  louvre?: LouvreSpec | null;
}

export const PANEL_KINDS: { id: PanelSpec['kind']; label: string }[] = [
  { id: 'glass', label: 'Glass' },
  { id: 'solid', label: 'Solid' },
  { id: 'framed', label: 'Framed infill' },
  { id: 'empty', label: 'Open (no panel)' },
  { id: 'louvre', label: 'Louvre (fixed blades)' },
];

/** What to send for a panel type: its kind's own fields only, a material only where one is chosen. */
export function panelJson(p: PanelSpec): Record<string, unknown> {
  const o: Record<string, unknown> = { kind: p.kind };
  if (p.kind === 'empty') return o;
  if (p.kind === 'louvre') {
    const l = { ...LOUVRE_DEFAULT, ...(p.louvre ?? {}) };
    const louvre: Record<string, unknown> = { blade: l.blade, width: l.width, overlap: l.overlap, angle: l.angle };
    if (l.count != null && l.count > 0) louvre.count = Math.round(l.count);
    if (l.thickness != null && l.thickness > 0) louvre.thickness = l.thickness;
    o.offset = p.offset;
    o.louvre = louvre;
    o.material = p.material || null;
    return o;
  }
  o.thickness = p.thickness;
  o.offset = p.offset;
  if (p.kind === 'framed') {
    o.frameWidth = p.frameWidth ?? 0.05;
    o.frameDepth = p.frameDepth ?? 0.06;
    o.inset = p.inset ?? 0.01;
    o.infill = p.infill ?? 'glass';
    o.frameMaterial = p.frameMaterial || null;
  }
  o.material = p.material || null;
  return o;
}

/** The keys a reset sends: the cells chosen, and every cell's setting too when all of them are. */
export function clearKeys(keys: readonly string[], chosen: readonly string[]): string[] {
  return [...new Set([...keys, ...chosen])];
}

/** The type choice that makes a new type with the door or window. */
export const CELL_NEW = '__new';

/** A curtain wall window's sill (forum topic 380), measured in its cell. */
export const SILL_TIP = "From the face of the cell's bottom member to the window's bottom";

/** A curtain wall window's light (forum topic 380): the operations offered for a new type; the configurator has them all. */
export const CURTAIN_WINDOW_OPS: { id: string; label: string }[] = [
  { id: 'fixed', label: 'Fixed light' },
  { id: 'side-left', label: 'Side hung right (hinges at left)' },
  { id: 'tilt-turn-left', label: 'Tilt & turn right (hinges at left)' },
  { id: 'top-hung', label: 'Top hung (awning)' },
  { id: 'bottom-hung', label: 'Bottom hung (tilts in)' },
];

/** The command and its arguments that put a door or a window in the cells chosen: a type of the project's, or a new one's terms. */
export function placeArgs(kind: 'door' | 'window', wallId: string, keys: string[], typeId: string, terms: Record<string, unknown>, place: { fit: boolean; align: string; offset: number; sill: number }): { command: string; args: Record<string, unknown> } {
  const args: Record<string, unknown> = { id: wallId, keys, fit: place.fit, align: place.align, offset: place.offset };
  if (kind === 'window' && !place.fit) args.sill = place.sill;
  if (typeId === CELL_NEW) args[kind] = terms; else args.typeId = typeId;
  return { command: kind === 'door' ? 'architecture.addCurtainDoor' : 'architecture.addCurtainWindow', args };
}

/** A sash filling a cell (forum topic 420, U3): the window operations, louvres aside (those are the operable Louvre fill). */
export const SASH_OPS: { id: string; label: string }[] = [
  ...CURTAIN_WINDOW_OPS.filter((o) => o.id !== 'fixed'),
  { id: 'side-right', label: 'Side hung left (hinges at right)' },
  { id: 'tilt-turn-right', label: 'Tilt & turn left (hinges at right)' },
  { id: 'pivot-horizontal', label: 'Pivot, horizontal axis' },
  { id: 'pivot-vertical', label: 'Pivot, vertical axis' },
  { id: 'sliding-left', label: 'Sliding, runs left' },
  { id: 'sliding-right', label: 'Sliding, runs right' },
  { id: 'sliding-vertical', label: 'Sliding up (sash window)' },
  { id: 'fixed', label: 'Fixed light' },
];

/** A one-click fill (U3): a one-light curtain window of that operation filling each cell, its type made once and found again. */
export function fillArgs(wallId: string, keys: string[], operation: string): Record<string, unknown> {
  return { id: wallId, keys, fit: true, window: { lights: 1, operation, reuse: true } };
}

/** A light of a window type as the cells' window (U3): its column and row counted from 1 in the dialog, from 0 by the engine. */
export function lightArgs(typeId: string, col: number, row: number, wallId: string, keys: string[]): Record<string, unknown> {
  return { typeId, col: Math.max(0, Math.round(col) - 1), row: Math.max(0, Math.round(row) - 1), id: wallId, keys };
}
