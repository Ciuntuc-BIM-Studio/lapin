/**
 * What each group of the door and window type dialog says in one line when it is collapsed (T2 of docs/plan-ui-consolidation.md):
 * sizes in millimetres, names the user chose, and the labels the dialog already shows for what is switched on (so the
 * translator, which works on what is drawn, finds each part in its own span). Pure: a spec in, lists of parts out.
 */

import { mmText } from '../../shell/dialogFrameState';

interface Sw { on?: boolean }
/** The part of a type's spec the summaries read. */
export interface SummarySpec {
  kind: 'door' | 'window'; name: string; width: number; height: number; sillHeight: number; style?: string | null;
  frame: { depth: number; width: number; mullion: number; transom: number };
  sash: { glazing?: string | null; glassThickness: number; offset?: number | null; lap?: number | null; rise?: number | null; lapTop?: number | null; shift?: number | null };
  columns: number[]; rows: number[]; panels: { operation: string }[];
  colors: { frame: string; glass: string; leaf: string };
  materials?: Partial<Record<'frame' | 'sash' | 'glass' | 'leaf' | 'board' | 'hardware' | 'blade', string | null>> | null;
  hardware?: { handle: string; height: number; color?: string | null } | null;
  lintel?: unknown;
  frameless?: unknown; bay?: unknown; garage?: unknown; louvre?: unknown;
  profile?: { system: string } | null; frameSection?: { name?: string } | null; sashSection?: { name?: string } | null;
  position?: { from: string; distance: number } | null;
  thresholdInPlan?: boolean | null; sillsInPlan?: boolean | null;
  details?: {
    reveal?: { mode: string; thickness: number } | null; lining?: Sw | null; architrave?: { inside: boolean; outside: boolean } | null; wings?: object | null;
    surround?: (Sw & { width: number }) | null; threshold?: (Sw & { height: number }) | null;
    sillInside?: (Sw & { projection: number }) | null; sillOutside?: (Sw & { projection: number }) | null;
    shutters?: Sw | null; grille?: Sw | null; windowBox?: Sw | null; canopy?: Sw | null; keystone?: Sw | null; head?: Sw | null; apron?: Sw | null;
  } | null;
}

/** What the summaries borrow from the dialog: a label for an operation, and the style's label. */
export interface SummaryWords { operation: (id: string) => string; style: (key: string) => string | null; profileSystem: (key: string) => string }

const clean = (p: (string | null | undefined | false)[]): string[] => p.filter((x): x is string => typeof x === 'string' && x.trim() !== '');
const MAX_PARTS = 4;
const take = (p: (string | null | undefined | false)[]): string[] => clean(p).slice(0, MAX_PARTS);

/** The groups of the Geometry tab, the Look tab, the Facade items and the rest, each as its parts. */
export function joinerySummaries(s: SummarySpec, w: SummaryWords): Record<string, string[]> {
  const d = s.details ?? {};
  const ops = [...new Set(s.panels.map((p) => p.operation))].map((o) => w.operation(o));
  const m = s.materials ?? {};
  const mats = [...new Set(Object.values(m).filter((v): v is string => typeof v === 'string' && v !== ''))];
  const on = (x: Sw | null | undefined) => x?.on === true;
  const dressings: string[] = [on(d.shutters) && 'Shutters', on(d.grille) && 'Grille', on(d.windowBox) && 'Window box', on(d.canopy) && 'Canopy', on(d.keystone) && 'Keystone', on(d.head) && 'Head', on(d.apron) && 'Apron'].filter((x): x is string => !!x);
  return {
    type: take([s.name, `${mmText(s.width)} × ${mmText(s.height)}`, s.kind === 'window' ? `${mmText(s.sillHeight)}` : null, s.style ? w.style(s.style) : null]),
    shape: take([s.frameless ? 'Frameless glass' : null, s.style ? w.style(s.style) : null]),
    frame: take([`${mmText(s.frame.depth)} × ${mmText(s.frame.width)}`, `${mmText(s.frame.mullion)} / ${mmText(s.frame.transom)}`, s.profile ? w.profileSystem(s.profile.system) : null, s.frameSection?.name ?? null]),
    sash: take([mmText(s.sash.offset), mmText(s.sash.lap), mmText(s.sash.rise), mmText(s.sash.lapTop), mmText(s.sash.shift)]),
    panels: take([`${s.columns.length} × ${s.rows.length}`, ...ops]),
    glass: take([s.sash.glazing ?? `${mmText(s.sash.glassThickness)} mm`]),
    materials: take(mats),
    colours: take([s.colors.frame, s.kind === 'door' ? s.colors.leaf : null, s.colors.glass]),
    hardware: take([s.hardware?.handle === 'none' ? 'None' : null, s.hardware && s.hardware.handle !== 'none' && s.kind === 'door' ? mmText(s.hardware.height) : null]),
    lintel: take([s.lintel ? 'Lintel' : null]),
    reveal: take([d.reveal?.mode === 'material' ? 'A material' : d.reveal?.mode === 'none' ? 'None' : null, on(d.lining) ? 'Lining boards in the opening' : null]),
    sills: take([on(d.sillInside) ? mmText(d.sillInside!.projection) : null, on(d.sillOutside) ? mmText(d.sillOutside!.projection) : null]),
    architrave: take([d.architrave?.inside ? 'Architrave inside' : null, d.architrave?.outside ? 'Architrave outside' : null]),
    wings: take([d.wings ? 'Frame wings over the wall' : null]),
    surround: take([on(d.surround) ? mmText(d.surround!.width) : null]),
    threshold: take([on(d.threshold) ? mmText(d.threshold!.height) : null]),
    dressings: take(dressings),
    plan: take([s.thresholdInPlan ? 'Threshold drawn in plan' : null, s.sillsInPlan ? 'Sills drawn in plan at LOD 200' : null]),
  };
}
