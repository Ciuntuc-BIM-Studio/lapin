/**
 * What a 3D view keeps of how it is lit and rendered (T3 step 4b, decisions 2630-2633; the engine's View3dLook.cs): its sun
 * (`sun`: on, day, hour; a day or hour it does not say is the project's default, `sunDefaults`, else today at 14:00) and its
 * render preset (`renderPreset`: the picture's size and file, depth of field, its own exposure and white balance). The project's
 * 3D view ({3D}, id "3d") keeps them in the project's `view3d`, a saved 3D view on itself. Pure readers, shared by the Sun panel,
 * the Render dialog and their tests.
 */

import type { NodeDto } from '../engine/protocol';

/** The project's 3D view's id ({3D}); a saved 3D view has its own. */
export const VIEW_3D = '3d';

/** The hour a view shows when neither it nor the project says one (View3dLook.DefaultHour). */
export const DEFAULT_SUN_HOUR = 14;

type Props = Record<string, unknown>;
const obj = (v: unknown): Props | undefined => (v && typeof v === 'object' && !Array.isArray(v) ? v as Props : undefined);

/** The project node's properties. */
export function projectProps(nodes: ReadonlyMap<string, NodeDto>): Props | undefined {
  for (const n of nodes.values()) if (n.type === 'IfcProject') return n.props as Props;
  return undefined;
}

/** A 3D view's properties: a saved one's own, {3D}'s the project's `view3d`. */
export function view3dProps(nodes: ReadonlyMap<string, NodeDto>, id: string): Props | undefined {
  if (id === VIEW_3D) return obj(projectProps(nodes)?.view3d);
  return nodes.get(id)?.props as Props | undefined;
}

const isDate = (v: unknown): v is string => typeof v === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(v) && !Number.isNaN(Date.parse(v));
const isHour = (v: unknown): v is number => typeof v === 'number' && Number.isFinite(v) && v >= 0 && v < 24;

export interface ViewSun { on: boolean; date: string; hour: number }

/** The project's default day (null: today) and hour (null: 14:00), Project settings → Project → Sun. */
export function sunDefaultsOf(project: Props | undefined): { date: string | null; hour: number | null } {
  const d = obj(project?.sunDefaults);
  return { date: isDate(d?.date) ? d.date : null, hour: isHour(d?.hour) ? d.hour : null };
}

/** A view's sun: each of on, day and hour from the view, else the project's default, else off, `today` and 14:00 (as before 4b). */
export function viewSunOf(view: Props | undefined, project: Props | undefined, today: string): ViewSun {
  const own = obj(view?.sun);
  const d = sunDefaultsOf(project);
  return {
    on: own?.on === true,
    date: isDate(own?.date) ? own.date : d.date ?? today,
    hour: isHour(own?.hour) ? own.hour : d.hour ?? DEFAULT_SUN_HOUR,
  };
}

/** The fields of the Render dialog a 3D view keeps (its preset); the rest (when a picture is done, denoising) stay on the computer. */
export const PRESET_KEYS = ['resolution', 'width', 'height', 'format', 'dof', 'fStop', 'focus', 'ev', 'wb'] as const;
export type PresetKey = (typeof PRESET_KEYS)[number];
export const QUALITY_KEYS = ['limit', 'samples', 'seconds', 'denoise'] as const;

/** A view's render preset as it keeps it, or null when it keeps none (a view of a project saved before 4b, or never changed). */
export function viewPresetOf(view: Props | undefined): Props | null {
  return obj(view?.renderPreset) ?? null;
}

/** Only the fields of a patch that a view keeps (its preset), and whether there were any. */
export function presetPart(patch: Props): Props {
  const out: Props = {};
  for (const k of PRESET_KEYS) if (k in patch) out[k] = patch[k];
  return out;
}

/** Only the fields that stay on the computer. */
export function qualityPart(patch: Props): Props {
  const out: Props = {};
  for (const k of QUALITY_KEYS) if (k in patch) out[k] = patch[k];
  return out;
}

/**
 * The arguments of `view.setRenderPreset` for a change: the changed fields; when the view keeps no preset yet, the whole preset
 * shown (what this computer had, as before 4b) goes in with it, so the view keeps the picture it showed (adopted, as 4a did).
 * `ev: null` (the view's exposure) is sent as null, which leaves no field.
 */
export function presetArgs(id: string, change: Props, shown: Props, kept: Props | null): Props {
  const base = kept ? {} : presetPart(shown);
  return { id, ...base, ...presetPart(change) };
}
