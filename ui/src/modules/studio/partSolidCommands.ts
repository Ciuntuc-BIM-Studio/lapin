/**
 * The 3D commands' steps in the Parts editor and SWEEP along edges (docs/plan-unified-modelling.md §4.4, stage U5, decision 3803).
 * EXTRUDE, REVOLVE, SWEEP and LOFT ask the same as in the model (a closed profile, then a depth, an axis, a path, profiles in
 * order) and make a body of the part: a profile picked on the part's open sketch, or, with none open, a sketch of the part named by
 * its keyword. New, Join, Cut and Intersect are keywords (default New). The boolean words take the part's bodies selected in 3D.
 * The rules are in solidPlace.ts; the engine decides the store from what it is sent.
 */

import { notify, useUi } from '../../app/store';
import { t as tr } from '../../i18n';
import { execute, query, useSession } from '../../engine/session';
import { formatLength, lengthText, unitName } from '../../engine/unitsStore';
import { cadLog, type Step } from '../../viewport/cad/session';
import { ownSketches } from './partsEditorModel';
import type { PartTree } from './partTreeModel';
import {
  MODE_KEYWORDS, edgeSweepArgs, modePrompt, partBooleanArgs, placeArgs, selectedBodies, sketchKeywords, sketchList,
  type BodyModeWord, type EdgeClick, type EdgeSweepPlacing, type SolidPlace,
} from './solidPlace';
import { beginEdgePick, edgeSeg, endEdgePick, useEdgePick } from './edgePick3d';
import { regionsStep } from './extrudeRegions';
import { clearRegionPicks, regionPickArgs, type RegionMode, type RegionPick } from './regionPicks';

type PartPlace = Extract<SolidPlace, { kind: 'part' }>;

const tree = (partId: string) => query<PartTree>('studio.partTree', { id: partId });

/** What the command line says when a body was added; the board's sketch is written back by the engine (one undo step). */
function made(r: unknown): null {
  const body = (r as { body?: string } | null)?.body;
  if (body) cadLog('Added to the part as a body.');
  return null;
}

/** The mode keywords, each going back to the step `next` with the mode set. */
function modeKeywords(set: (m: BodyModeWord) => void, next: () => Step): Record<string, () => Step> {
  const out: Record<string, () => Step> = {};
  for (const [w, m] of Object.entries({ ...MODE_KEYWORDS, JOIN: 'join', INTERSECT: 'intersect' } as Record<string, BodyModeWord>)) out[w] = () => { set(m); return next(); };
  return out;
}

/**
 * The first step of a command in the part: a profile picked on the open sketch, or (none open) one of the part's sketches by its
 * keyword; `then` takes the picked draft's id or the sketch's id.
 */
async function firstProfile(place: PartPlace, what: string, mode: { get: () => BodyModeWord; set: (m: BodyModeWord) => void }, then: (o: { profileId?: string; sketchId?: string }) => Step | null | Promise<Step | null>, regions?: (back: () => Step) => Step): Promise<Step | null> {
  if (place.boardViewId) {
    const pick = (): Step => ({
      prompt: `Pick the closed ${what} on the part's sketch [${modePrompt(mode.get())}${regions ? '; REgions' : ''}]`, want: 'pick',
      keywords: { ...modeKeywords(mode.set, pick), ...(regions ? { RE: () => regions(pick) } : {}) },
      pick: (hit) => then({ profileId: hit.id }),
    });
    return pick();
  }
  const sketches = ownSketches(await tree(place.partId));
  if (!sketches.length) { cadLog('Draw a sketch of the part first (Sketch), then run the command on it.'); return null; }
  const words = sketchKeywords(sketches);
  const choose = (): Step => ({
    prompt: `The part's sketch the ${what} is drawn on [${sketchList(sketches, words)}; ${modePrompt(mode.get())}] <${Object.keys(words)[0]}>`, want: 'none',
    keywords: { ...Object.fromEntries(Object.entries(words).map(([w, id]) => [w, () => then({ sketchId: id })])), ...modeKeywords(mode.set, choose) },
    enter: () => then({ sketchId: Object.values(words)[0]! }),
  });
  return choose();
}

/** EXTRUDE in the Parts editor: the profile, then the depth (Symmetric, Taper as in the model). */
export function extrudeInPart(place: PartPlace): Promise<Step | null> {
  let mode: BodyModeWord = 'new';
  let symmetric = false;
  let taper = 0;
  const m = { get: () => mode, set: (x: BodyModeWord) => { mode = x; } };
  return firstProfile(place, 'profile', m, (src) => {
    const run = (depth: number) => execute('studio.extrude', placeArgs(place, { profileId: src.profileId, depth, ...(symmetric ? { symmetric: true } : {}), ...(taper ? { taper } : {}) }, { mode, sketchId: src.sketchId })).then(made);
    const depth = (): Step => ({
      prompt: `Depth (${unitName()}) [${modePrompt(mode)}; Symmetric${symmetric ? ' ✓' : ''}/Taper${taper ? ` ${taper}°` : ''}] <${formatLength(1)}>`, want: 'none',
      keywords: {
        ...modeKeywords(m.set, depth),
        S: () => { symmetric = !symmetric; return depth(); },
        T: () => ({ prompt: 'Taper angle (°; positive leans in)', want: 'none', scalar: (v) => { taper = v; return depth(); } }),
      },
      value: (d) => run(d), enter: () => run(1),
    });
    return depth();
  }, (back) => regionsStep({ target: null, back, part: { viewId: place.boardViewId! } }));
}

/** What the command line says when bodies were made from regions. */
function madeBodies(r: unknown): null {
  const n = ((r as { bodies?: string[] } | null)?.bodies ?? []).length;
  if (n) cadLog(n > 1 ? tr('Added to the part as {n} bodies.').replace('{n}', String(n)) : 'Added to the part as a body.');
  return null;
}

/** REVOLVE's Regions in the part (stage R2): the regions picked, then the axis (a line of the sketch, or U/V) and the angle. */
function revolveRegions(place: PartPlace, back: () => Step): Step {
  return regionsStep({
    target: null, back,
    part: { viewId: place.boardViewId! },
    then: (picks: RegionPick[], first: RegionMode, keys: Record<string, RegionMode>, labels: string) => {
        let mode = first;
        const words = (next: () => Step) => Object.fromEntries(Object.entries(keys).map(([k, v]) => [k, () => { mode = v; return next(); }]));
        const angle = (axis: { axisId?: string; axis?: string }): Step => {
          const run = (a: number) => { clearRegionPicks(); return execute('studio.revolve', { regions: regionPickArgs(picks), ...axis, angle: a, mode }).then(madeBodies); };
          return { prompt: 'Angle (degrees) <360>', want: 'none', scalar: (a) => run(a), enter: () => run(360), escape: () => clearRegionPicks() };
        };
        const axis = (): Step => ({
          prompt: `Pick the axis (a line of the sketch) [U/V: the sketch's own axes; ${labels}: ${Object.keys(keys).join('/')}]`,
          want: 'pick', keywords: { U: () => angle({ axis: 'u' }), V: () => angle({ axis: 'v' }), ...words(axis) },
          pick: (hit) => angle({ axisId: hit.id }), escape: () => clearRegionPicks(),
        });
        return axis();
    },
  });
}

/** REVOLVE in the Parts editor: the profile, the axis (a line of the sketch, or its own U or V axis), the angle. */
export function revolveInPart(place: PartPlace): Promise<Step | null> {
  let mode: BodyModeWord = 'new';
  const m = { get: () => mode, set: (x: BodyModeWord) => { mode = x; } };
  return firstProfile(place, 'profile', m, (src) => {
    const angle = (axis: { axisId?: string; axis?: string }): Step => {
      const run = (a: number) => execute('studio.revolve', placeArgs(place, { profileId: src.profileId, ...axis, angle: a }, { mode, sketchId: src.sketchId })).then(made);
      return { prompt: 'Angle (degrees) <360>', want: 'none', scalar: (a) => run(a), enter: () => run(360) };
    };
    const own = { U: () => angle({ axis: 'u' }), V: () => angle({ axis: 'v' }) };
    return src.profileId
      ? { prompt: 'Pick the axis (a line of the sketch) [U/V: the sketch\'s own axes]', want: 'pick', keywords: own, pick: (hit) => angle({ axisId: hit.id }) }
      : { prompt: 'The axis: the sketch\'s own [U/V] <V>', want: 'none', keywords: own, enter: () => angle({ axis: 'v' }) };
  }, (back) => revolveRegions(place, back));
}

/** SWEEP in the Parts editor: the profile, then the path (a line of the same sketch, or another sketch of the part). */
export function sweepInPart(place: PartPlace): Promise<Step | null> {
  let mode: BodyModeWord = 'new';
  const m = { get: () => mode, set: (x: BodyModeWord) => { mode = x; } };
  const sweep = async (src: { profileId?: string; sketchId?: string; regions?: RegionPick[] }): Promise<Step | null> => {
    const run = (path: { pathId?: string; pathSketchId?: string }) => {
      clearRegionPicks();
      return execute('studio.sweep', placeArgs(place, { profileId: src.profileId, ...(src.regions ? { regions: regionPickArgs(src.regions) } : {}), ...path }, { mode, sketchId: src.sketchId })).then(src.regions ? madeBodies : made);
    };
    const sketches = ownSketches(await tree(place.partId));
    const others = sketchKeywords(sketches, src.sketchId ? [src.sketchId] : []);
    const keywords = Object.fromEntries(Object.entries(others).map(([w, id]) => [w, () => run({ pathSketchId: id })]));
    return src.profileId || src.regions
      ? { prompt: `Pick the path (a line of the sketch), or another sketch of the part [${sketchList(sketches, others)}]`, want: 'pick', keywords, pick: (hit) => run({ pathId: hit.id }), escape: () => clearRegionPicks() }
      : { prompt: `The sketch the path is drawn on [${sketchList(sketches, others)}]`, want: 'none', keywords };
  };
  // REgions (stage R4): the regions picked on the open sketch, swept together along the path.
  return firstProfile(place, 'profile', m, sweep, (back) => regionsStep({ target: null, back, part: { viewId: place.boardViewId! }, then: (picks) => sweep({ regions: picks }) }));
}

/** LOFT in the Parts editor: the first profile, then the part's other sketches it goes through, in order; Enter lofts, Smooth on a curve. */
export function loftInPart(place: PartPlace): Promise<Step | null> {
  let mode: BodyModeWord = 'new';
  const m = { get: () => mode, set: (x: BodyModeWord) => { mode = x; } };
  const loft = async (src: { profileId?: string; sketchId?: string; regions?: RegionPick[] }): Promise<Step | null> => {
    const sketches = ownSketches(await tree(place.partId));
    const through: string[] = [];
    // How the profiles are lined up: none chosen, corner to corner when every profile has as many corners (decision 4354).
    let match: 'index' | 'length' | null = null;
    const run = (smooth: boolean) => {
      if (!through.length) { cadLog('Name another sketch of the part at least: the loft goes through them in order.'); return next(); }
      clearRegionPicks();
      return execute('studio.loft', placeArgs(place, { profileId: src.profileId, ...(src.regions ? { regions: regionPickArgs(src.regions) } : {}), profileSketchIds: through, ...(smooth ? { smooth: true } : {}), ...(match ? { match } : {}) }, { mode, sketchId: src.sketchId })).then(src.regions ? madeBodies : made);
    };
    const next = (): Step => {
      const words = sketchKeywords(sketches, [...(src.sketchId ? [src.sketchId] : []), ...through]);
      return {
        prompt: `Through the sketch [${sketchList(sketches, words)}${through.length ? `; ${through.length} so far` : ''}; Smooth; CORNERS${match === 'index' ? ' ✓' : ''}; BYLENGTH${match === 'length' ? ' ✓' : ''}] <loft>`, want: 'none',
        keywords: { ...Object.fromEntries(Object.entries(words).map(([w, id]) => [w, () => { through.push(id); return next(); }])), SMOOTH: () => run(true), SM: () => run(true), CORNERS: () => { match = match === 'index' ? null : 'index'; return next(); }, BYLENGTH: () => { match = match === 'length' ? null : 'length'; return next(); } },
        enter: () => run(false),
        escape: () => clearRegionPicks(),
      };
    };
    return next();
  };
  // REgions (stage R4): neighbouring regions of the open sketch merged into the loft's first profile.
  return firstProfile(place, 'first profile', m, loft, (back) => regionsStep({ target: null, back, part: { viewId: place.boardViewId! }, then: (picks) => loft({ regions: picks }) }));
}

/**
 * The boolean words in the Parts editor: the bodies selected (click a body in 3D; the first selected the target), or one body and the
 * one before it. Each tool becomes a Cut, Join or Intersect of the target. True when it was the part's.
 */
export function booleanInPart(partId: string, op: 'union' | 'subtract' | 'intersect'): boolean {
  void tree(partId).then((t) => {
    const names = (t?.steps ?? []).map((s) => (s as { body?: { name?: string } }).body?.name).filter((n): n is string => !!n);
    const args = partBooleanArgs(partId, selectedBodies(useUi.getState().selected, partId), names, op);
    if (!args) { notify('Click a body of the part in 3D: it is combined with the body before it.'); return; }
    void execute('studio.boolean', args).then((r) => { if (r) notify(op === 'subtract' ? 'The body cuts the one before it now.' : op === 'union' ? 'The body is joined to the one before it now.' : 'Only what the bodies share is left.'); });
  });
  return true;
}

/**
 * SWEEP along edges of other elements: each edge clicked in 3D (on a face, near its edge), lit under the cursor first and drawn
 * strong once picked (edgePick3d.tsx, forum topic 613), Enter ends; then the closed profile, picked in 3D on whatever plane it was
 * drawn, or a library profile by name (PRofile). A drafted profile standing at the path's start is swept from there; one drawn
 * elsewhere is slid along the path to its start when the path's line runs through it, else placed square at the start (Drawn,
 * SLid, SQuare choose); Turn, MIrror, ACross and UP turn and move it there. Live by default (the sweep follows the element), Copy
 * a 3D path of its own.
 */
export function sweepAlongEdges(selectMade: (r: unknown) => unknown): Step {
  const edges: EdgeClick[] = [];
  let copy = false;
  const o: EdgeSweepPlacing = {};
  let libraryName = '';
  const run = async (profileId: string | null): Promise<null> => {
    try { selectMade(await execute('studio.sweep', edgeSweepArgs(profileId, edges, copy, o))); } finally { endEdgePick(); }
    return null;
  };
  const opts = () => [
    `Copy: ${copy ? 'a 3D path of its own' : 'off, it follows the element'}`,
    `PRofile${libraryName ? `: ${libraryName}` : ' from the library'}`,
    ...(libraryName ? [] : [`Drawn/SLid/SQuare: ${o.at ?? 'auto'}`]),
    `Turn ${o.turn ?? 0}°`, `MIrror${o.mirror ? ' ✓' : ''}`, `ACross ${lengthText(o.across ?? 0)}`, `UP ${lengthText(o.up ?? 0)}`,
  ].join('; ');
  const toggle = (f: () => void) => () => { f(); return profile(); };
  const library = (): Step => ({
    prompt: 'Profile from the library: a project profile\'s name or a steel section (IPE 200); Enter: none', want: 'text',
    text: (name) => {
      const n = name.trim();
      if (!n) { o.library = null; libraryName = ''; return profile(); }
      const own = [...useSession.getState().nodes.values()].find((x) => x.type === 'LapinProfile' && x.name.toLowerCase() === n.toLowerCase());
      o.library = own ? { profileId: own.id } : { section: n };
      libraryName = own?.name ?? n;
      return profile();
    },
    enter: () => { o.library = null; libraryName = ''; return profile(); },
  });
  const profile = (): Step => ({
    prompt: libraryName ? `Enter to sweep ${libraryName} along the ${edges.length} edge(s) [${opts()}]` : `Pick the closed profile [${opts()}]`,
    want: 'pick', draftsIn3d: true,
    keywords: {
      C: toggle(() => { copy = !copy; }), COPY: toggle(() => { copy = !copy; }),
      PR: library, PROFILE: library,
      D: toggle(() => { o.at = 'drawn'; }), SL: toggle(() => { o.at = 'slid'; }), SQ: toggle(() => { o.at = 'square'; }),
      T: () => ({ prompt: 'Turn the profile by (°)', want: 'none', scalar: (v) => { o.turn = v; return profile(); } }),
      MI: toggle(() => { o.mirror = !o.mirror; }),
      AC: () => ({ prompt: `Move the profile across the path by (${unitName()}; to its left)`, want: 'none', value: (v) => { o.across = v; return profile(); } }),
      UP: () => ({ prompt: `Move the profile up by (${unitName()})`, want: 'none', value: (v) => { o.up = v; return profile(); } }),
    },
    ...(libraryName ? { enter: () => run(null) } : {}),
    pick: (hit) => run(hit.id),
    escape: endEdgePick,
  });
  const more = (): Step => ({
    prompt: `Click an edge of the path in the 3D view (on a face, near the edge) [Undo]${edges.length ? ` <${edges.length} edge(s): profile>` : ''}`, want: 'none',
    keywords: {
      U: () => { edges.pop(); useEdgePick.setState((s) => ({ picked: s.picked.slice(0, -1) })); return more(); },
      UNDO: () => { edges.pop(); useEdgePick.setState((s) => ({ picked: s.picked.slice(0, -1) })); return more(); },
    },
    model: async (hit) => {
      if (!hit.id || !hit.normal) { cadLog('Click on a face of an element, near the edge.'); return more(); }
      const click: EdgeClick = { id: hit.id, point: hit.point, normal: hit.normal };
      const found = await query<{ length?: number; element?: string } | null>('studio.edgeAt', { id: hit.id, point: [hit.point.x, hit.point.y, hit.point.z], normal: [hit.normal.x, hit.normal.y, hit.normal.z] });
      if (!found?.length) { cadLog('There is no edge there.'); return more(); }
      edges.push(click);
      const seg = edgeSeg(found);
      if (seg) useEdgePick.setState((s) => ({ picked: [...s.picked, seg] }));
      cadLog(`Edge ${edges.length}: ${lengthText(found.length)}${found.element ? `, ${found.element}` : ''}.`);
      return more();
    },
    enter: () => {
      if (!edges.length) return more();
      useEdgePick.setState({ hovering: false, hover: null });
      return profile();
    },
    escape: endEdgePick,
  });
  beginEdgePick();
  return more();
}
