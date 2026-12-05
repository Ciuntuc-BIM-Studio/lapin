/** A curtain panel type as the engine keeps it (report #133, CurtainPanelSpec): what fills a curtain wall's cell. */
export interface PanelSpec {
  kind: 'glass' | 'solid' | 'framed' | 'empty';
  thickness: number;
  offset: number;
  frameWidth?: number;
  frameDepth?: number;
  inset?: number;
  infill?: 'glass' | 'solid';
  material?: string | null;
  frameMaterial?: string | null;
}

export const PANEL_KINDS: { id: PanelSpec['kind']; label: string }[] = [
  { id: 'glass', label: 'Glass' },
  { id: 'solid', label: 'Solid' },
  { id: 'framed', label: 'Framed infill' },
  { id: 'empty', label: 'Open (no panel)' },
];

/** What to send for a panel type: its kind's own fields only, a material only where one is chosen. */
export function panelJson(p: PanelSpec): Record<string, unknown> {
  const o: Record<string, unknown> = { kind: p.kind };
  if (p.kind === 'empty') return o;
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
