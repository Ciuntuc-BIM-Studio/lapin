/**
 * Send to renderer (docs/plan-render-bridge.md, decision 1009, R3): the project's render links as the interface holds them.
 * A link is a live file the engine rewrites after each save (`render.link`, R2): Twinmotion reimports a GLB, D5 Render reloads
 * an FBX (the FBX extension's), at the same path, keeping what was set there; Godot shows the GLB in Lapin's viewer project the
 * engine writes beside it (`viewer`, its project.godot), which reloads by itself. The links are asked of the engine
 * (`render.links`) when the project opens and whenever a link node changes (an undo of a link command too); each write's state
 * comes as a `render.linkState` event. What the dialog and the status bar's chips decide is here, testable without a window.
 */

import { create } from 'zustand';

export type RenderTarget = 'twinmotion' | 'd5' | 'godot' | 'other';
export type LinkStateName = 'none' | 'writing' | 'written' | 'unchanged' | 'failed';

/** A write's state, as `render.links` gives it per link and `render.linkState` sends it. */
export interface RenderLinkState {
  id: string;
  state: LinkStateName;
  at: string | null;
  writtenAt: string | null;
  message: string | null;
  notes: string[];
  reparented: string[];
  path: string;
  exists: boolean;
  bytes: number | null;
}

/** A link, as the engine gives it. */
export interface RenderLinkDto {
  id: string;
  name: string;
  target: RenderTarget;
  format: string;
  path: string;
  file: string;
  viewId: string | null;
  phase: string | null;
  origin: string;
  lights: boolean;
  cameras: boolean;
  sun: boolean;
  sunDate: string | null;
  sunHour: number | null;
  flat: boolean;
  live: boolean;
  /** How the plantings go (R5): the realistic view's plants, or their simple bodies to replace in the renderer. */
  plants?: PlantsChoice;
  renamedMaterials: number;
  /** A link to Godot: the project.godot of Lapin's viewer beside the file; null for the other renderers. */
  viewer?: string | null;
  state: RenderLinkState;
}

/** How a link's file carries the plantings (docs/plan-render-bridge.md R5). */
export type PlantsChoice = 'realistic' | 'simple';

export interface RenderLinksState {
  /** False in the browser: no file can be kept up to date there. */
  available: boolean;
  links: RenderLinkDto[];
  /** Each link's last state, by its id: from `render.links`, then from the events. */
  states: Record<string, RenderLinkState>;
}

export const useRenderLinks = create<RenderLinksState>(() => ({ available: true, links: [], states: {} }));

export const TARGETS: RenderTarget[] = ['twinmotion', 'd5', 'godot', 'other'];

/** A renderer's name as the interface shows it. */
export const targetName = (t: string): string => (t === 'twinmotion' ? 'Twinmotion' : t === 'd5' ? 'D5 Render' : t === 'godot' ? 'Godot' : 'Other (GLB)');
/** The short name a chip shows. */
export const chipName = (t: string): string => (t === 'twinmotion' ? 'Twinmotion' : t === 'd5' ? 'D5' : t === 'godot' ? 'Godot' : 'GLB');

/** The FBX extension's entry in the store (docs/plan-render-bridge.md §6). */
export const FBX_EXTENSION = 'lapin-fbx';

/** The format a renderer is sent: D5 reads FBX (an extension's), Twinmotion, Godot and the others GLB. */
export const formatOf = (t: RenderTarget): string => (t === 'd5' ? 'fbx' : 'glb');

/** Whether the engine can write FBX here: an extension registered it (`mesh.formats`). */
export const hasFbx = (formats: readonly { id: string }[]): boolean => formats.some((f) => f.id === 'fbx');

/** A renderer as the dialog offers it: D5 only with the FBX extension. */
export interface TargetChoice { id: RenderTarget; label: string; enabled: boolean; reason: string | null }
export function targetChoices(formats: readonly { id: string }[]): TargetChoice[] {
  const fbx = hasFbx(formats);
  return TARGETS.map((id) => ({ id, label: targetName(id), enabled: id !== 'd5' || fbx, reason: id === 'd5' && !fbx ? 'Needs the FBX extension' : null }));
}

/** The link the dialog edits for a renderer: the first one sending to it, if any. */
export const existingLink = (links: readonly RenderLinkDto[], target: RenderTarget): RenderLinkDto | null =>
  links.find((l) => l.target === target) ?? null;

/** Where a new link's file goes by default: beside the project file, `<project>.render.glb`; null for a project not saved yet. */
export function defaultRenderPath(projectPath: string | null | undefined, target: RenderTarget, ext = formatOf(target)): string | null {
  if (!projectPath) return null;
  const cut = Math.max(projectPath.lastIndexOf('/'), projectPath.lastIndexOf('\\'));
  if (cut < 0) return null;
  const dir = projectPath.slice(0, cut + 1);
  const title = projectPath.slice(cut + 1).replace(/\.[^.]+$/, '') || 'project';
  return `${dir}${title}.render.${ext}`;
}

/** What the dialog's options say: the protocol's arguments of render.link and render.update. */
export interface RenderOptions {
  viewId: string | null;
  phase: string | null;
  origin: string;
  lights: boolean;
  cameras: boolean;
  sun: boolean;
  sunDate: string | null;
  sunHour: number | null;
  flat: boolean;
  live: boolean;
  plants: PlantsChoice;
}

/** Whether a format carries the realistic plants (instanced nodes): GLB and glTF; FBX takes the plantings' bodies. */
export const carriesPlants = (format: string): boolean => format === 'glb' || format === 'gltf';

/** What OK does: a new link (`render.link`), the existing one changed and written (`render.update`, `render.write`), or nothing. */
export type SendPlan =
  | { kind: 'unavailable'; reason: string }
  | { kind: 'create'; args: Record<string, unknown> }
  | { kind: 'update'; id: string; args: Record<string, unknown> };

export const DESKTOP_ONLY = 'Needs the desktop app';

function optionArgs(o: RenderOptions): Record<string, unknown> {
  return {
    viewId: o.viewId ?? '', phase: o.phase ?? '', origin: o.origin, lights: o.lights, cameras: o.cameras, sun: o.sun,
    ...(o.sun ? { sunDate: o.sunDate, sunHour: o.sunHour } : {}), flat: o.flat, live: o.live, plants: o.plants,
  };
}

/**
 * The plan for OK: in the browser nothing; D5 without the FBX extension nothing; a renderer already linked (and no new link
 * asked for) its link updated, never a second one; else a new link at the path given.
 */
export function planSend(input: {
  available: boolean; links: readonly RenderLinkDto[]; formats: readonly { id: string }[]; target: RenderTarget;
  path: string; newLink: boolean; options: RenderOptions;
}): SendPlan {
  if (!input.available) return { kind: 'unavailable', reason: DESKTOP_ONLY };
  if (input.target === 'd5' && !hasFbx(input.formats)) return { kind: 'unavailable', reason: 'Needs the FBX extension' };
  const existing = input.newLink ? null : existingLink(input.links, input.target);
  if (existing) return { kind: 'update', id: existing.id, args: { id: existing.id, ...optionArgs(input.options) } };
  const path = input.path.trim();
  if (!path) return { kind: 'unavailable', reason: 'Choose where the file goes.' };
  return { kind: 'create', args: { target: input.target, format: formatOf(input.target), path, ...optionArgs(input.options) } };
}

/** A link's options, as the dialog starts from them when it edits it. */
export function optionsOfLink(l: RenderLinkDto): RenderOptions {
  return { viewId: l.viewId, phase: l.phase, origin: l.origin, lights: l.lights, cameras: l.cameras, sun: l.sun, sunDate: l.sunDate, sunHour: l.sunHour, flat: l.flat, live: l.live, plants: l.plants === 'simple' ? 'simple' : 'realistic' };
}

const EMPTY_STATE = (id: string): RenderLinkState => ({ id, state: 'none', at: null, writtenAt: null, message: null, notes: [], reparented: [], path: '', exists: false, bytes: null });

/** A state as received, made whole (a field missing or of another kind is its empty value). */
export function stateOf(raw: unknown): RenderLinkState | null {
  const r = raw as Partial<RenderLinkState> | null;
  if (!r || typeof r !== 'object' || typeof r.id !== 'string' || !r.id) return null;
  const strings = (x: unknown) => (Array.isArray(x) ? x.filter((s): s is string => typeof s === 'string') : []);
  const states: LinkStateName[] = ['none', 'writing', 'written', 'unchanged', 'failed'];
  return {
    ...EMPTY_STATE(r.id),
    state: states.includes(r.state as LinkStateName) ? (r.state as LinkStateName) : 'none',
    at: typeof r.at === 'string' ? r.at : null,
    writtenAt: typeof r.writtenAt === 'string' ? r.writtenAt : null,
    message: typeof r.message === 'string' ? r.message : null,
    notes: strings(r.notes),
    reparented: strings(r.reparented),
    path: typeof r.path === 'string' ? r.path : '',
    exists: r.exists === true,
    bytes: typeof r.bytes === 'number' ? r.bytes : null,
  };
}

/**
 * The states after a `render.linkState` event. A write that starts (`writing`) keeps what the last one said (its time, its
 * notes, the elements that changed storey) until it ends; one that ends replaces it. An event of no link is ignored.
 */
export function reduceLinkState(states: Record<string, RenderLinkState>, event: unknown): Record<string, RenderLinkState> {
  const next = stateOf(event);
  if (!next) return states;
  const prev = states[next.id];
  if (next.state === 'writing' && prev)
    return { ...states, [next.id]: { ...prev, state: 'writing', at: next.at ?? prev.at, message: null, path: next.path || prev.path } };
  return { ...states, [next.id]: { ...next, writtenAt: next.writtenAt ?? prev?.writtenAt ?? null } };
}

/** `render.links`' answer taken into the store: the links, and their states (an event newer than the answer kept). */
export function takeLinks(answer: unknown): void {
  const a = answer as { available?: unknown; links?: unknown } | null;
  const links = Array.isArray(a?.links) ? (a!.links as RenderLinkDto[]).filter((l) => l && typeof l.id === 'string') : [];
  const was = useRenderLinks.getState().states;
  const states: Record<string, RenderLinkState> = {};
  for (const l of links) {
    const s = stateOf({ ...(l.state ?? {}), id: l.id }) ?? EMPTY_STATE(l.id);
    const old = was[l.id];
    states[l.id] = old && (old.state === 'writing' || (old.at ?? '') > (s.at ?? '')) ? old : s;
  }
  useRenderLinks.setState({ available: a?.available !== false, links, states });
}

/** The hour a state shows: the last real write's (or, for none written yet, when it got there), as HH:MM local time. */
export function timeOf(s: RenderLinkState | undefined): string {
  const iso = s?.writtenAt ?? s?.at;
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  return `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
}

/** A text with `{name}` places, filled after it is translated (shell/prompts.ts, `phrase`). */
export interface Phrase { text: string; vars?: Record<string, string> }

/** What a chip says of a state: its look, its tooltip, and the warning of elements that changed storey. */
export interface ChipLook { tone: 'busy' | 'ok' | 'failed' | 'idle'; title: Phrase; warning: Phrase | null }
export function chipLook(link: RenderLinkDto, s: RenderLinkState | undefined): ChipLook {
  const reparented = s?.reparented ?? [];
  const warning = reparented.length
    ? { text: 'These elements changed storey; {renderer} resets what you changed on them: {names}', vars: { renderer: targetName(link.target), names: reparented.join(', ') } }
    : null;
  const file = { file: link.file };
  switch (s?.state) {
    case 'writing': return { tone: 'busy', title: { text: 'Writing {file}…', vars: file }, warning };
    case 'written': return { tone: 'ok', title: { text: '{file} written: click for its menu', vars: file }, warning };
    case 'unchanged': return { tone: 'ok', title: { text: '{file} is up to date: nothing it carries changed', vars: file }, warning };
    case 'failed': return { tone: 'failed', title: { text: s.message || 'The file could not be written.' }, warning };
    default: return { tone: 'idle', title: link.live ? { text: '{file} is written at the next save', vars: file } : { text: '{file} is not kept up to date: Write now rewrites it', vars: file }, warning };
  }
}

/** A signature of the project's link nodes: when it changes (a link made, changed, removed, an undo of one), the links are asked again. */
export function linkSignature(nodes: Iterable<{ id: string; type: string; name: string; props: unknown }>): string {
  const parts: string[] = [];
  for (const n of nodes) if (n.type === 'LapinRenderLink') parts.push(`${n.id}|${n.name}|${JSON.stringify(n.props)}`);
  return parts.sort().join('\n');
}

/** The link the dialog was opened to edit (a chip's Edit…), taken once by the dialog. */
let editing: string | null = null;
export const requestEdit = (id: string | null): void => { editing = id; };
export function takeEdit(): string | null { const id = editing; editing = null; return id; }
