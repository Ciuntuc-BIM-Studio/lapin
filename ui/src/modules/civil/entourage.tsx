/**
 * Entourage (docs/plan-visualisation.md, stage 4): people and cars that give a site its scale, after BimGo's figures
 * (docs/acknowledgements.md). The Entourage tool puts one at a click, Entourage row a line of them (cars parked
 * across it, people walking along it); the kind is chosen in the command line's bar while the tool is on, and in
 * Properties afterwards with its turn, height, height above the ground and colour. Entourage area scatters a crowd inside an
 * outline at a density; Mix picks each figure among the kinds of the chosen one's group, Vary mirrors some and varies their
 * height and turn a little, the same way every time for the same placement (GitHub #13).
 */

import { ColourField } from '../../shell/ColourField';
import { create } from 'zustand';
import { CarFront, PersonStanding, Users } from 'lucide-react';
import type { PlaceEntry, ToolDef } from '../../platform/module';
import { activate } from '../../platform/modules';
import { useUi } from '../../app/store';
import { formatLength } from '../../engine/unitsStore';
import type { NodeDto } from '../../engine/protocol';
import { execute, useSession } from '../../engine/session';
import { NumberField } from '../../shell/cells';
import { Mm } from './SiteSections';
import { sameKind } from '../../shell/params';

export const ENTOURAGE_KINDS = [
  { key: 'man', label: 'Man standing', category: 'person', height: 1.78, color: '#3e5c7a' },
  { key: 'woman', label: 'Woman walking', category: 'person', height: 1.66, color: '#b5483b' },
  { key: 'child', label: 'Child', category: 'person', height: 1.15, color: '#e0a93b' },
  { key: 'phone', label: 'Person on the phone', category: 'person', height: 1.72, color: '#6b7f5a' },
  { key: 'car', label: 'Car', category: 'car', height: 1.45, color: '#8c96a0' },
  { key: 'suv', label: 'SUV / van', category: 'car', height: 1.85, color: '#5c6e7e' },
  { key: 'van', label: 'Van, rear doors open', category: 'car', height: 2.1, color: '#e4e5e2' },
  { key: 'truck', label: 'Box truck', category: 'car', height: 3.3, color: '#d9dcdf' },
  { key: 'bus', label: 'Bus', category: 'car', height: 3.1, color: '#d0a43a' },
  { key: 'bicycle', label: 'Bicycle', category: 'bike', height: 1.05, color: '#2f6f8f' },
  { key: 'cyclist', label: 'Cyclist', category: 'bike', height: 1.68, color: '#c0503a' },
] as const;

export type EntourageKind = (typeof ENTOURAGE_KINDS)[number]['key'];

export const kindOf = (key: unknown) => ENTOURAGE_KINDS.find((k) => k.key === key) ?? ENTOURAGE_KINDS[0];

/** A kind of the project's own, made from one of its pictures (LapinEntourageKind; the engine's Entourage.PictureKind). */
export interface ProjectKind { id: string; name: string; height: number; width: number; category: string; color: string; face: 'none' | 'upright' | 'camera' }

export const PROJECT_KIND_CLASS = 'LapinEntourageKind';
/** A picture kind's height and width when it has none (the engine's Entourage.PictureHeight, PictureWidth). */
export const PICTURE_HEIGHT = 1.75, PICTURE_WIDTH = 0.7;

export function projectKinds(nodes: Map<string, NodeDto>): ProjectKind[] {
  const out: ProjectKind[] = [];
  for (const n of nodes.values()) {
    if (n.type !== PROJECT_KIND_CLASS) continue;
    out.push({
      id: n.id, name: n.name,
      height: typeof n.props.height === 'number' ? n.props.height : PICTURE_HEIGHT,
      width: typeof n.props.width === 'number' ? n.props.width : PICTURE_WIDTH,
      category: typeof n.props.category === 'string' ? n.props.category : 'person',
      color: '#c8ccd2',
      face: n.props.face === 'upright' || n.props.face === 'camera' ? n.props.face : 'none',
    });
  }
  return out.sort((a, b) => a.name.localeCompare(b.name));
}

export const useProjectKinds = () => projectKinds(useSession((s) => s.nodes));

/**
 * The kind the tools put down, kept for the session; mix: each figure one of the kinds of that kind's group (people, vehicles,
 * bicycles; a picture kind's group of pictures); vary: some mirrored, heights ±5 %, turns ±12° (a crowd turns every way);
 * density: an area's figures per 100 m².
 */
export const useEntouragePrefs = create<{ kind: EntourageKind; mix: boolean; vary: boolean; density: number }>(() => ({ kind: 'man', mix: false, vary: true, density: 4 }));

/** The kinds a placement picks among: the one chosen, or with Mix every kind of its group (built-in, or the project's pictures of that group). */
export function kindsToPlace(kind: string, mix: boolean, pictures: ProjectKind[]): string[] {
  if (!mix) return [kind];
  const picture = pictures.find((p) => p.id === kind);
  if (picture) return pictures.filter((p) => p.category === picture.category).map((p) => p.id);
  const builtIn = ENTOURAGE_KINDS.find((k) => k.key === kind);
  // A child mixed in among adults; vehicles mixed among the cars, not the bus and the truck, unless one of those was chosen.
  const big = ['bus', 'truck'];
  return ENTOURAGE_KINDS.filter((k) => k.category === builtIn?.category && (big.includes(kind) || !big.includes(k.key))).map((k) => k.key);
}

/** What a placement sends besides where: the kind or kinds, the variation, a seed that differs from the last placement's. */
export function placementArgs(nodes: Map<string, NodeDto>): Record<string, unknown> {
  const { kind, mix, vary } = useEntouragePrefs.getState();
  const kinds = kindsToPlace(kind, mix, projectKinds(nodes));
  let figures = 0;
  for (const n of nodes.values()) if (n.type === 'LapinEntourage') figures++;
  return {
    ...(kinds.length > 1 ? { kinds } : { kind }),
    ...(vary ? { mirror: 'random', heightVary: 0.05, turnVary: 12 } : {}),
    seed: figures + 1,
  };
}

function KindSelect({ value, onChange, testId, pictures }: { value: string; onChange: (k: string) => void; testId?: string; pictures: ProjectKind[] }) {
  return (
    <select value={value} data-testid={testId} onChange={(e) => onChange(e.target.value)}>
      <optgroup label="People">{ENTOURAGE_KINDS.filter((k) => k.category === 'person').map((k) => <option key={k.key} value={k.key}>{k.label}</option>)}</optgroup>
      <optgroup label="Vehicles">{ENTOURAGE_KINDS.filter((k) => k.category === 'car').map((k) => <option key={k.key} value={k.key}>{k.label}</option>)}</optgroup>
      <optgroup label="Bicycles">{ENTOURAGE_KINDS.filter((k) => k.category === 'bike').map((k) => <option key={k.key} value={k.key}>{k.label}</option>)}</optgroup>
      {pictures.length > 0 && <optgroup label="Pictures">{pictures.map((k) => <option key={k.id} value={k.id}>{k.name}</option>)}</optgroup>}
    </select>
  );
}

/** The kind, in the command line's bar while an entourage tool is on; for a row or an area, Mix and Vary; for an area, its density. */
function KindOption({ many = false, area = false }: { many?: boolean; area?: boolean }) {
  const { kind, mix, vary, density } = useEntouragePrefs();
  const pictures = useProjectKinds();
  return (
    <span className="cad-layer on">
      <KindSelect value={kind} testId="entourage-kind" pictures={pictures} onChange={(k) => useEntouragePrefs.setState({ kind: k as EntourageKind })} />
      {many && <label title="Each figure one of the kinds of this one's group, picked at random"><input type="checkbox" data-testid="entourage-mix" checked={mix} onChange={(e) => useEntouragePrefs.setState({ mix: e.target.checked })} /> Mix</label>}
      {many && <label title="Some figures mirrored, their heights and turns a little different"><input type="checkbox" data-testid="entourage-vary" checked={vary} onChange={(e) => useEntouragePrefs.setState({ vary: e.target.checked })} /> Vary</label>}
      {area && <label title="Figures per 100 m²">Density <input type="number" min={0.1} step={0.5} style={{ width: '4em' }} data-testid="entourage-density" value={density}
        onChange={(e) => { const v = Number(e.target.value); if (Number.isFinite(v) && v > 0) useEntouragePrefs.setState({ density: v }); }} /> / 100 m²</label>}
    </span>
  );
}

/** One person or car at a click, of the kind in the bar; turned afterwards (RO, or its rotation in Properties). */
export const entourage: ToolDef = {
  id: 'civil.entourage', label: 'Entourage', icon: PersonStanding, shortcut: 'EN', options: () => <KindOption />,
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('civil.addEntourage', { storeyId: ctx.storeyId, kind: useEntouragePrefs.getState().kind, x: p.x, y: p.y }); },
};

/** A row along a line: cars every 2.5 m parked across it (their fronts to its left), people every 1.2 m walking along it. */
export const entourageRow: ToolDef = {
  id: 'civil.entourageRow', label: 'Entourage row', icon: CarFront, shortcut: 'ER', options: () => <KindOption many />,
  gesture: { kind: 'twoPoints' },
  complete: async ({ points: [a, b] }, ctx) => {
    await ctx.execute('civil.addEntourage', { storeyId: ctx.storeyId, ...placementArgs(useSession.getState().nodes), points: [[a.x, a.y], [b.x, b.y]] });
  },
};

/** A crowd scattered inside an outline (a square, a terrace) at the density in the bar, each turned its own way. */
export const entourageArea: ToolDef = {
  id: 'civil.entourageArea', label: 'Entourage area', icon: Users, shortcut: 'EA', options: () => <KindOption many area />,
  gesture: { kind: 'polygon' },
  complete: async ({ points }, ctx) => {
    if (points.length < 3) return;
    await ctx.execute('civil.addEntourage', { storeyId: ctx.storeyId, ...placementArgs(useSession.getState().nodes), outline: points.map((p) => [p.x, p.y]), density: useEntouragePrefs.getState().density });
  },
};

/** A person's or car's properties: its kind, turn, height, height above the ground and colour (none for a picture kind's figure). */
export function EntourageSection({ node }: { node: NodeDto }) {
  const pictures = useProjectKinds();
  const picture = pictures.find((p) => p.id === node.props.kind);
  const kind = picture ?? kindOf(node.props.kind);
  const update = (attrs: Record<string, unknown>) => void execute('element.update', { ids: sameKind(node), attrs });
  const height = typeof node.props.height === 'number' ? node.props.height : kind.height;
  return (
    <dl className="fields">
      <dt>Kind</dt><dd><KindSelect value={kind === picture ? picture.id : kindOf(node.props.kind).key} pictures={pictures} onChange={(k) => update({ kind: k, height: null })} /></dd>
      <dt>Rotation</dt><dd><NumberField value={typeof node.props.rotation === 'number' ? node.props.rotation : 0} suffix="°" onCommit={(v) => { if (v != null) update({ rotation: v }); }} /></dd>
      <dt>Height</dt><dd><Mm value={height} min={300} onCommit={(v) => update({ height: v })} /></dd>
      <dt title="Reflected in its own upright plane: a person's arms swap sides, a vehicle faces the other way">Mirrored</dt>
      <dd><input type="checkbox" data-testid="entourage-mirror" checked={node.props.mirror === true} onChange={(e) => update({ mirror: e.target.checked })} /></dd>
      <dt title="Raised above the ground under it (a deck, a balcony)">Above the ground</dt><dd><Mm value={node.props.offset} fallback={0} onCommit={(v) => update({ offset: v })} /></dd>
      {!picture && <>
        <dt title={kind.category === 'car' ? 'The body' : kind.category === 'bike' ? 'The frame, a cyclist\'s clothes' : 'The clothes'}>Colour</dt>
        <dd><ColourField value={typeof node.props.color === 'string' ? node.props.color : kind.color} onChange={(v) => update({ color: v })} /></dd>
      </>}
    </dl>
  );
}

/**
 * The Place catalogue's Billboards (in-app idea #312, decision 3727): the project's picture kinds that turn to the camera, then
 * its other picture kinds; a click starts Entourage with that kind. Made and edited in Entourage kinds and billboards….
 */
export function useBillboardEntries(): PlaceEntry[] {
  const kinds = useProjectKinds();
  return kinds.map((k): PlaceEntry => ({
    key: `billboard:${k.id}`, name: k.name, group: k.face === 'none' ? 'This project: cards' : 'This project',
    about: `${formatLength(k.height)} · ${k.category}`,
    place: () => { useEntouragePrefs.setState({ kind: k.id as EntourageKind }); if (useUi.getState().tool !== entourage.id) activate(entourage); },
  }));
}

