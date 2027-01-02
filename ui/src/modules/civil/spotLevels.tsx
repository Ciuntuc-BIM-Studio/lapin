/**
 * A terrain's spot levels (SP) edited (in-app report 388, decision 4791): each one a grip in plan while its terrain is selected,
 * dragged to move it (it reads the ground where it lands), clicked for its elevation in the edge palette, its right-click to type
 * one or remove it; and a list in the terrain's properties, each with its elevation to type. A spot level reads the ground: its
 * elevation typed sets the ground there (`civil.setSpotElevation`: the survey point there takes it, or one is added), so the spot
 * and the terrain never disagree. What each reads is the engine's (`civil.spotLevels`), asked once per state of the terrain.
 */

import { useEffect, useState } from 'react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query } from '../../engine/session';
import { notify } from '../../app/store';
import { formatLength, levelUnit, parseLevel } from '../../engine/unitsStore';
import type { Grip, GripStep } from '../../platform/module';
import { redrawGrips } from './prefs';

/** One spot level as the engine reads it: where it stands and the ground's elevation there (±0.00 = 0; null off the ground). */
export interface SpotReading { index: number; x: number; y: number; elevation: number | null; datum?: string | null }

/** What each state of a terrain reads (a node is a new object whenever the terrain changes). */
const readings = new WeakMap<NodeDto, SpotReading[] | 'asking'>();

/** The spot levels a terrain's props hold, as [x, y]. */
export function spotPlaces(n: NodeDto): { x: number; y: number }[] {
  return (Array.isArray(n.props.spots) ? (n.props.spots as unknown[]) : [])
    .filter((s): s is number[] => Array.isArray(s) && typeof s[0] === 'number' && typeof s[1] === 'number')
    .map((s) => ({ x: s[0], y: s[1] }));
}

/** The readings known for this state of the terrain; asked of the engine once when not (the grips drawn again when they come). */
export function spotReadings(n: NodeDto, ask: (id: string) => Promise<SpotReading[] | null> = askReadings): SpotReading[] | null {
  const known = readings.get(n);
  if (Array.isArray(known)) return known;
  if (known === 'asking' || spotPlaces(n).length === 0) return null;
  readings.set(n, 'asking');
  void ask(n.id).then((r) => { readings.set(n, r ?? []); redrawGrips(); }).catch(() => readings.delete(n));
  return null;
}

const askReadings = (id: string) => query<SpotReading[]>('civil.spotLevels', { id });

/** The one command a spot's elevation typed makes. */
export const spotElevationStep = (id: string, index: number, z: number): GripStep => ({ command: 'civil.setSpotElevation', args: { id, index, z } });

/** Says when a breakline or a feature line through the place holds its own height there. */
function sayHeld(r: unknown): void {
  const a = r as { held?: boolean; elevation?: number | null } | null;
  if (a?.held) notify(a.elevation == null ? 'The spot level is off the ground now.' : `A breakline or a feature line holds the ground there: the spot level reads ${formatLength(a.elevation, levelUnit())}.`);
}

/** Its elevation typed, run and said. */
export async function setSpotElevation(id: string, index: number, z: number): Promise<void> {
  sayHeld(await execute('civil.setSpotElevation', { id, index, z }));
}

/**
 * The spot levels' grips in plan: a drag moves one, a click gives its elevation in the edge palette (the ground set to the one
 * typed), its right-click types one or removes it; Delete over it removes it.
 */
export function spotGrips(n: NodeDto, ask: (now: number) => Promise<number | null>, read: (n: NodeDto) => SpotReading[] | null = spotReadings): Grip[] {
  const places = spotPlaces(n);
  if (!places.length || !n.editable) return [];
  const known = read(n);
  return places.map((p, i) => {
    const z = known?.find((r) => r.index === i)?.elevation;
    const remove = (): GripStep => ({ command: 'civil.removeSpot', args: { id: n.id, index: i } });
    return {
      key: `spot${i}`, kind: 'centre' as const, at: p,
      title: 'Spot level: drag to move it, click for its elevation',
      step: (to) => ({ command: 'civil.moveSpot', args: { id: n.id, index: i, x: to.x, y: to.y } }),
      remove, removeLabel: 'Remove spot level',
      menu: [
        { label: 'Set spot elevation…', run: () => { void ask(z ?? 0).then((v) => (v == null ? null : setSpotElevation(n.id, i, v))); return null; } },
        { label: 'Remove spot level', run: remove },
      ],
      ...(typeof z === 'number' ? { elevation: { z, set: (to: number) => spotElevationStep(n.id, i, to) } } : {}),
    };
  });
}

/** The terrain's spot levels in its properties: each one's elevation, typed to set the ground there, and removed one by one. */
export function SpotLevelList({ node }: { node: NodeDto }) {
  const [list, setList] = useState<SpotReading[] | null>(null);
  useEffect(() => {
    let live = true;
    if (!spotPlaces(node).length) { setList([]); return; }
    void askReadings(node.id).then((r) => { if (live) setList(r ?? []); });
    return () => { live = false; };
  }, [node]);
  if (!list?.length) return null;
  return (
    <ul className="small" data-testid="terrain-spot-list" style={{ margin: '2px 0 0', paddingInlineStart: 14 }}>
      {list.map((s) => <SpotRow key={s.index} id={node.id} spot={s} editable={!!node.editable} />)}
    </ul>
  );
}

function SpotRow({ id, spot, editable }: { id: string; spot: SpotReading; editable: boolean }) {
  const shown = spot.elevation == null ? '' : formatLength(spot.elevation, levelUnit());
  const [text, setText] = useState(shown);
  useEffect(() => setText(shown), [shown]);
  const set = () => {
    if (text === shown) return;
    const z = parseLevel(text);
    if (z == null || !Number.isFinite(z)) { notify('That elevation does not read: type a number in the project\'s unit.'); setText(shown); return; }
    void setSpotElevation(id, spot.index, z);
  };
  return (
    <li data-testid="terrain-spot">
      <span data-no-i18n>{spot.index + 1}</span>{' '}
      <input type="text" value={text} disabled={!editable || spot.elevation == null} style={{ width: '6em' }} aria-label="Spot level elevation" data-testid="terrain-spot-z"
        title="The ground's elevation there (±0.00 = 0): type another and the ground there takes it"
        onChange={(e) => setText(e.target.value)} onBlur={set} onKeyDown={(e) => { if (e.key === 'Enter') set(); if (e.key === 'Escape') setText(shown); }} />
      {editable && <> <button type="button" className="link small" data-testid="terrain-spot-remove" onClick={() => void execute('civil.removeSpot', { id, index: spot.index })}>remove</button></>}
    </li>
  );
}

/** The terrain's simplification in its properties (decision 4790): a tolerance, what it would give, and the button. */
export function SimplifyRow({ node }: { node: NodeDto }) {
  const [tol, setTol] = useState(0.05);
  const [preview, setPreview] = useState<{ before: number; after: number } | null>(null);
  useEffect(() => {
    let live = true;
    setPreview(null);
    const timer = window.setTimeout(() => {
      void query<{ before: number; after: number }>('civil.simplifyPreview', { id: node.id, tolerance: tol }).then((r) => { if (live) setPreview(r); }).catch(() => undefined);
    }, 300);
    return () => { live = false; window.clearTimeout(timer); };
  }, [node, tol]);
  const run = () => void execute('civil.simplifyTerrain', { id: node.id, tolerance: tol }).then((r) => {
    const a = r as { before?: number; after?: number } | null;
    if (a?.before != null && a.after != null) notify(a.after < a.before ? `Terrain simplified: ${a.before} points to ${a.after}.` : 'The terrain is as simple as that tolerance allows already.');
  });
  return (
    <div className="row small" data-testid="terrain-simplify" style={{ flexWrap: 'wrap', gap: '2px 6px', width: '100%' }}
      title="Fewer points, the ground within the tolerance of the one it has at every point taken away; the breaklines, the boundary, the controls and the outer points stay">
      <button type="button" className="link small" data-testid="terrain-simplify-run" disabled={!preview || preview.after >= preview.before} onClick={run}>simplify</button>
      <span>within</span>
      <input type="number" min={0.001} step={0.01} value={tol} style={{ width: '5.5em', flex: 'none' }} aria-label="Simplify tolerance" data-testid="terrain-simplify-tolerance"
        onChange={(e) => { const v = Number(e.target.value); if (v > 0) setTol(v); }} /> <span>m</span>
      {preview && <span className="muted" data-testid="terrain-simplify-preview"><span data-no-i18n>{preview.before} → {preview.after}</span> <span>points</span></span>}
    </div>
  );
}
