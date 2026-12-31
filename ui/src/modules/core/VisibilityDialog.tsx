/**
 * Visibility / Graphics (VV, VG) for the view in front, 2D or 3D, as Revit's
 * (docs/plan-visibility-graphics.md): Model categories with their
 * subcategories (a wall's core, finishes, insulation…: shown, line colour and
 * weight, the lines between its layers, fill, cut hatch), Links (each link by the host view or with its own
 * categories and classes in this view, shown and halftone here) and IFC
 * classes; the view's own settings, a named set of the project's shared by
 * every view that takes it, or its view style's set; a 2D view's hidden lines.
 */

import { NumberField } from '../../shell/cells';
import { confirmAction, promptText } from '../../shell/prompts';
import { InPanel, PinButton } from '../../shell/PinButton';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { DialogFrame, FrameRow } from '../../shell/DialogFrame';
import { useDialogFrames } from '../../shell/dialogFrameState';
import { ColourField } from '../../shell/ColourField';
import { Fragment, useContext, useEffect, useMemo, useState } from 'react';
import { useLineTypes } from './lineTypes/lineTypes';
import { patternChoices } from './lineTypes/lineTypeModel';
import { ArrowDown, ArrowUp, ChevronDown, ChevronRight, Plus, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { frontView } from '../../viewport/frontView';
import { PendingDialog } from './PendingDialog';
import { DraftGroupEditor } from '../../shell/ConditionGroupEditor';
import { fromViewFilter, toViewFilter, type ViewRule } from '../../shell/conditionGroup';
import { LOD_HELP, LODS, lodLabel } from './viewStyles';
import { CLASS_COLORS, CLASS_NAMES } from '../../viewport/pointClouds3d';
import { PatternOptions, type PatternInfo } from './hatchUnits';
import { t as tr, useLang } from '../../i18n';
import { inOrder, readAlphabetical, writeAlphabetical } from './vvOrder';
import { cellMode, cellValue, fieldAllowed, filtersPayload, withCutLine, type FilterRow } from './viewFilterRows';

export interface LineSpec { pattern?: string; pen?: number; color?: string }
export interface Row { hidden?: boolean; lineColor?: string; lineWeight?: string; fillColor?: string; cutHatch?: string; halftone?: boolean; transparency?: number; lines?: Record<string, LineSpec>; sub?: Record<string, Row> }
interface Rules { categories?: Record<string, Row>; classes?: Record<string, Row> }
export interface LinkRow extends Rules { display?: 'host' | 'custom'; hidden?: boolean; halftone?: boolean }
export type { FilterRow };
interface Graphics extends Rules {
  links?: Record<string, LinkRow>; annotations?: Record<string, { hidden?: boolean; color?: string; halftone?: boolean }>; detailLevel?: string;
  imports?: Record<string, { hidden?: boolean; halftone?: boolean; layers?: Record<string, { hidden?: boolean }> }>; filters?: FilterRow[];
  pointClouds?: Record<string, CloudRow>;
  /** Only the view's own annotations (issue #111): the grids, levels, rooms' stamps and other views' marks left out. */
  ownAnnotationsOnly?: boolean;
  /** The components' detail sets this view hides (forum #224): shown unless hidden. */
  detailSets?: Record<string, { hidden?: boolean }>;
}
interface ImportInfo { id: string; kind: 'dxf' | 'image'; name: string; layers: string[] }
export interface ViewFilter { id: string; name: string; match: 'all' | 'any'; rules: FilterRule[] }
export type FilterRule = ViewRule;
interface LinkInfo { id: string; name: string; kind: string; visible: boolean; halftone: boolean; classes: string[] }
/** A point cloud as the tab lists it (decision 396): its link's own settings, what its points carry, the ASPRS classes they have. */
interface CloudInfo { id: string; name: string; visible: boolean; halftone: boolean; colorMode: string; color: boolean; intensity: boolean; classification: boolean; classes: number[]; splats?: boolean; display?: string | null }
export interface CloudRow { hidden?: boolean; halftone?: boolean; colorMode?: string; hiddenClasses?: number[]; slice?: number; display?: string; splatColor?: string }
export interface Visibility {
  graphics?: Graphics | null; graphicsSet?: string | null; fromStyle?: boolean; /** How many views draw from the set now. */ usedBy?: number; style?: string; styleSet?: string | null;
  /** Its level of development (decision 404): drawn at, its own (null: its style's), its style's. */ detail?: number; ownDetail?: number | null; styleDetail?: number;
  sets: { id: string; name: string }[]; categories: string[]; subcategories?: Record<string, string[]>;
  /** A category part of another, hidden with it (forum topic 546: Platforms of Topography). */ parents?: Record<string, string>;
  /** What a subcategory's row may give (decision 682). */ subcategoryFields?: string[];
  /** What a view filter's row may give (decision 683). */ filterFields?: string[];
  /** Hidden until the graphics show them (rooms, in 3D). */ hiddenByDefault?: string[];
  links?: LinkInfo[]; annotations?: string[]; imports?: ImportInfo[]; filters?: { id: string; name: string }[];
  pointClouds?: CloudInfo[];
  /** The components' detail sets of the project, by name (forum #224). */
  detailSets?: string[];
}

/** The ISO 128 pen series (mm), as the engine reads a category's weight; the older names still show when a project has them. */
const WEIGHTS = ['', '0.13', '0.18', '0.25', '0.35', '0.5', '0.7', '1.0'];
const LEGACY: Record<string, string> = { heavy: '0.7', medium: '0.5', light: '0.25', hairline: '0.13' };

/** The line patterns a category or a filter can draw its cut and projection lines in. */
export const PATTERNS: [string, string][] = [['', 'as styled'], ['solid', 'solid'], ['dashed', 'dashed'], ['hidden', 'hidden'], ['center', 'center'], ['dotted', 'dotted']];

/** A category's lines drawn in a pattern (cut and projection), or as styled again. */
export function withPattern(lines: Row['lines'], pattern: string): Row['lines'] {
  const next = { ...(lines ?? {}) };
  for (const role of ['cut', 'projection']) {
    const spec = { ...(next[role] ?? {}) };
    if (pattern) spec.pattern = pattern; else delete spec.pattern;
    if (Object.keys(spec).length) next[role] = spec; else delete next[role];
  }
  return next;
}

/**
 * A category's layer lines (the role separation: the lines between a cut element's layers, a wall's or a floor's) with
 * <i>patch</i> laid over them; a field set empty goes, and the role with it when nothing is left (drawn as the cut lines).
 */
export function withLayerLines(lines: Row['lines'], patch: LineSpec): Row['lines'] {
  const next = { ...(lines ?? {}) };
  const spec: LineSpec = { ...(next.separation ?? {}), ...patch };
  for (const k of Object.keys(spec) as (keyof LineSpec)[]) if (spec[k] === '' || spec[k] == null || Number.isNaN(spec[k])) delete spec[k];
  if (Object.keys(spec).length) next.separation = spec; else delete next.separation;
  return next;
}

/** A category's or a subcategory's name as the dialog shows it. */
export const CATEGORY_NAMES: Record<string, string> = {
  walls: 'Walls', slabs: 'Slabs', roofs: 'Roofs', columns: 'Columns', beams: 'Beams', doors: 'Doors', windows: 'Windows', stairs: 'Stairs',
  railings: 'Railings', spaces: 'Spaces', furniture: 'Furniture', topography: 'Topography', other: 'Other', linework: 'Linework', voids: 'Voids',
  entourage: 'Entourage', coverings: 'Coverings', rebar: 'Rebar', formwork: 'Formwork', scaffolds: 'Scaffolds', mep: 'MEP',
  steelConnections: 'Steel connections', transport: 'Transport', shading: 'Shading', propertyLines: 'Property lines', setbackLines: 'Setback lines',
  platforms: 'Platforms and ditches', hardscapes: 'Hardscapes', siteLevels: 'Site levels', lights: 'Lights for rendering', excavations: 'Excavations',
  core: 'Core', finishes: 'Finishes', insulation: 'Insulation', membranes: 'Membranes', otherLayers: 'Other layers', reveals: 'Reveals',
  dimensions: 'Dimensions', texts: 'Texts', tags: 'Tags', roomTags: 'Room tags', grids: 'Grids', levels: 'Levels', sections: 'Section marks',
  elevations: 'Elevation marks', callouts: 'Callouts', refPlanes: 'Reference planes', viewBoundaries: 'View boundaries', planRegions: 'Plan regions', cameras: 'Cameras', legends: 'Legends', symbols: 'Symbols', keys: 'North arrows and scale bars',
  supports: 'Supports (analysis)',
  longitudinal: 'Longitudinal bars', stirrups: 'Stirrups and ties', sets: 'Rebar sets',
  lighting: 'Lighting', power: 'Power', switching: 'Switching', switchLegs: 'Switch legs',
  covering: 'Roof covering', framing: 'Roof framing',
};

/** The tab the dialog opens on next (Manage → View filters opens it on Filters). */
let nextTab: Tab | null = null;
export function openVisibility(tab?: Tab) { nextTab = tab ?? null; useUi.setState({ dialog: 'visibility' }); }

/** A view's filters reordered: the row at <i>i</i> moved by <i>by</i> (−1 up, +1 down), the list as it was when it cannot move. */
export function moveRow<T>(list: T[], i: number, by: number): T[] {
  const j = i + by;
  if (j < 0 || j >= list.length) return list;
  const next = [...list];
  [next[i], next[j]] = [next[j], next[i]];
  return next;
}
/** The category a category is part of when the view hides that one (forum topic 546: Topography hides its platforms); null: none hidden. */
export function hiddenParent(parents: Record<string, string> | undefined, rows: Record<string, { hidden?: boolean }> | undefined, c: string): string | null {
  const parent = parents?.[c];
  return parent != null && rows?.[parent]?.hidden ? parent : null;
}
export const categoryName = (c: string) => CATEGORY_NAMES[c] ?? (c ? c[0].toUpperCase() + c.slice(1) : c);

type Tab = 'categories' | 'annotations' | 'imports' | 'filters' | 'links' | 'pointClouds' | 'classes';

/** A row cleared of what says nothing (an empty field, shown when shown is the default). */
export function clean(next: Row, keepsShown: boolean): Row {
  for (const k of Object.keys(next) as (keyof Row)[])
    if (next[k] === '' || next[k] === 0 || (next[k] === false && !(k === 'hidden' && keepsShown)) || next[k] == null || ((k === 'sub' || k === 'lines') && !Object.keys((next[k] as object | undefined) ?? {}).length)) delete next[k];
  return next;
}

/** Whether the view's graphics are a set other views share (what an edit here reaches): the set's name and how many views use it; null when they are the view's own. */
export function sharedSetNotice(v: Pick<Visibility, 'graphicsSet' | 'fromStyle' | 'usedBy' | 'sets'>): { name: string; views: number; fromStyle: boolean } | null {
  if (!v.graphicsSet) return null;
  const views = v.usedBy ?? 0;
  if (!v.fromStyle && views < 2) return null;
  return { name: v.sets.find((x) => x.id === v.graphicsSet)?.name ?? '', views, fromStyle: Boolean(v.fromStyle) };
}

export function VisibilityDialog() {
  const ownLines = useLineTypes();
  const nodes = useSession((s) => s.nodes);
  const error = useSession((s) => s.error);
  const [target, setTarget] = useState<string | null>(null);
  const [v, setV] = useState<Visibility | null>(null);
  const [hatches, setHatches] = useState<PatternInfo[]>([]);
  // Read once (an initializer may run twice in development), forgotten once the dialog is up.
  const [tab, setTab] = useState<Tab>(() => nextTab ?? 'categories');
  useEffect(() => { nextTab = null; }, []);
  const [importOpen, setImportOpen] = useState<Record<string, boolean>>({});
  const [defs, setDefs] = useState<ViewFilter[]>([]);
  const [editing, setEditing] = useState<string | null>(null);
  const [counts, setCounts] = useState<Record<string, number>>({});
  const [open, setOpen] = useState<Record<string, boolean>>({});
  const [linkOpen, setLinkOpen] = useState<string | null>(null);
  // Categories A to Z, when asked (idea #294); remembered on this computer.
  const lang = useLang((st) => st.lang);
  const [alpha, setAlpha] = useState<boolean>(() => { try { return readAlphabetical(localStorage); } catch { return false; } });
  const sortCats = (list: readonly string[]) => inOrder(list, (c) => tr(categoryName(c)), lang, alpha);
  // The shared-set notice, answered for this view and set: keep editing the set.
  const [keepShared, setKeepShared] = useState<string | null>(null);
  const close = () => useUi.setState({ dialog: null });
  const frameOn = useDialogFrames((st) => st.newFrame);
  // Pinned as a panel it is a region of the dock, not a dialog: the keys stay the model's (shell/Dialog.tsx, dialogRole).
  const inPanel = useContext(InPanel);

  useEffect(() => { void frontView().then((id) => { if (!id) { notify('Open a plan, a section, an elevation or the 3D first.'); close(); } else setTarget(id); }); }, []);
  useEffect(() => {
    if (!target) return;
    let live = true;
    void query<Visibility>('view.visibility', { id: target }).then((x) => { if (live) setV(x); });
    return () => { live = false; };
  }, [target, nodes]);
  useEffect(() => { void query<PatternInfo[]>('hatch.list').then((r) => r && setHatches(r)); }, []);
  // The project's filters with their rules, and how many elements each takes now.
  useEffect(() => {
    let live = true;
    void query<ViewFilter[]>('viewFilter.list').then(async (list) => {
      if (!live || !list) return;
      setDefs(list);
      const n: Record<string, number> = {};
      for (const f of list) n[f.id] = (await query<number>('viewFilter.count', { id: f.id })) ?? 0;
      if (live) setCounts(n);
    });
    return () => { live = false; };
  }, [nodes]);

  // The IFC classes of the host's elements on storeys (a link's are on its own row).
  const classes = useMemo(() => [...new Set([...nodes.values()].filter((n) => n.storeyId && typeof n.props.linkId !== 'string').map((n) => n.type))].sort(), [nodes]);
  if (!target || !v) return <PendingDialog title="Visibility / Graphics" />;
  const view = target === '3d' ? null : nodes.get(target);
  const links = v.links ?? [];
  const setName = v.sets.find((s) => s.id === v.graphicsSet)?.name;
  const shared = sharedSetNotice(v);

  /** The rules a row is read from: the view's, or a link's own. */
  const rulesOf = (link?: string): Rules => (link ? v.graphics?.links?.[link] : v.graphics) ?? {};
  const setCategory = (c: string, patch: Row, link?: string, sub?: string) => {
    const cur = rulesOf(link).categories?.[c] ?? {};
    const keepsShown = !sub && (v.hiddenByDefault ?? []).includes(c);
    const base = sub ? { ...(cur.sub?.[sub] ?? {}) } : { ...cur };
    delete base.sub;
    const next = clean({ ...base, ...patch }, keepsShown);
    void execute('view.graphics', { id: target, category: c, ...(sub ? { sub } : {}), ...(link ? { link } : {}), value: Object.keys(next).length ? next : null });
  };
  const setClass = (c: string, hidden: boolean, link?: string) =>
    void execute('view.graphics', { id: target, class: c, ...(link ? { link } : {}), value: hidden ? { hidden: true } : null });
  const setLink = (id: string, patch: Partial<LinkRow>) => {
    const cur = v.graphics?.links?.[id] ?? {};
    const next: Record<string, unknown> = { display: cur.display, hidden: cur.hidden, halftone: cur.halftone, ...patch };
    for (const k of Object.keys(next)) if (next[k] == null || next[k] === false || next[k] === 'host') delete next[k];
    void execute('view.graphics', { id: target, link: id, value: Object.keys(next).length ? next : null });
  };

  /** A subcategory's graphics cells (decision 682): line colour, line weight, fill, cut hatch, halftone; what the engine says its rows may give. */
  const subCells = (c: string, sub: string, sr: Row, enabled: boolean, link?: string) => {
    const has = (f: string) => !v.subcategoryFields || v.subcategoryFields.includes(f);
    const put = (patch: Row) => setCategory(c, patch, link, sub);
    const fillMode = sr.fillColor === 'none' ? 'none' : sr.fillColor ? 'colour' : '';
    const cells = [
      <td key="lc">{has('lineColor') && <><ColourField aria-label="Line colour" value={sr.lineColor ?? '#000000'} onChange={(x) => put({ lineColor: x })} />{sr.lineColor && <button type="button" className="icon mini" title="As the category" aria-label="As the category" onClick={() => put({ lineColor: '' })}><X size={10} /></button>}</>}</td>,
      <td key="lw">{has('lineWeight') && <select aria-label="Line weight" disabled={!enabled} value={sr.lineWeight ?? ''} onChange={(e) => put({ lineWeight: e.target.value })}>{(sr.lineWeight && !WEIGHTS.includes(sr.lineWeight) ? [...WEIGHTS, sr.lineWeight] : WEIGHTS).map((w) => <option key={w} value={w}>{w === '' ? 'as the category' : `${w} mm`}</option>)}</select>}</td>,
      <td key="x" colSpan={2} />,
      <td key="fc">{has('fillColor') && <>
        <select aria-label="Fill" disabled={!enabled} value={fillMode} onChange={(e) => put({ fillColor: e.target.value === 'none' ? 'none' : e.target.value === 'colour' ? (sr.fillColor && sr.fillColor !== 'none' ? sr.fillColor : '#ffffff') : '' })}>
          <option value="">as the category</option><option value="none">none</option><option value="colour">colour…</option>
        </select>
        {fillMode === 'colour' && <ColourField aria-label="Fill colour" value={sr.fillColor ?? '#ffffff'} onChange={(x) => put({ fillColor: x })} />}</>}</td>,
      <td key="ch">{has('cutHatch') && <select aria-label="Cut hatch" disabled={!enabled} value={sr.cutHatch ?? ''} onChange={(e) => put({ cutHatch: e.target.value })}>
        <option value="">as the category</option><option value="none">none</option><PatternOptions patterns={hatches} /></select>}</td>,
      <td key="ht">{has('halftone') && <input type="checkbox" aria-label="Halftone" disabled={!enabled} checked={!!sr.halftone} onChange={(e) => put({ halftone: e.target.checked })} />}</td>,
    ];
    return <>{cells}{!link && <td />}</>;
  };

  /** The categories, each unfolding into its subcategories; full columns for the view's own, Shown alone inside a link. */
  const categoryTable = (link?: string) => (
    <table className="layer-table vv-categories">
      <thead><tr><th>Shown</th><th>Category</th>{link && v.categories.some((c) => v.subcategories?.[c]?.length) && <><th>Line colour</th><th>Line weight</th><th colSpan={2} /><th>Fill</th><th>Cut hatch</th><th>Halftone</th></>}{!link && <><th>Line colour</th><th>Line weight</th><th>Pattern</th><th title="The lines between a cut element's layers (a wall's, a floor's): pen, line type, colour">Layer lines</th><th>Fill</th><th>Cut hatch</th><th>Halftone</th><th title="In 3D: 0 opaque, 100 clear">Transparency</th></>}</tr></thead>
      <tbody>
        {sortCats(v.categories).map((c) => {
          const r = rulesOf(link).categories?.[c] ?? {};
          const subs = sortCats(v.subcategories?.[c] ?? []);
          const key = `${link ?? ''}:${c}`;
          const shown = !(r.hidden ?? (v.hiddenByDefault ?? []).includes(c));
          // Hidden with the category it is part of (Platforms with Topography).
          const parent = hiddenParent(v.parents, rulesOf(link).categories, c);
          const parentHidden = parent != null;
          return (
            <Fragment key={c}>
              <tr data-category={c}>
                <td><input type="checkbox" aria-label={categoryName(c)} checked={shown && !parentHidden} disabled={parentHidden} title={parent != null ? `${tr('Hidden with')} ${tr(categoryName(parent))}` : undefined} onChange={(e) => setCategory(c, { hidden: !e.target.checked }, link)} /></td>
                <td>
                  <span className="vv-name">
                    {subs.length > 0
                      ? <button type="button" className="icon mini" aria-label="Subcategories" title="Subcategories" onClick={() => setOpen((o) => ({ ...o, [key]: !o[key] }))}>{open[key] ? <ChevronDown size={11} /> : <ChevronRight size={11} />}</button>
                      : <span className="vv-indent" />}
                    {categoryName(c)}
                  </span>
                </td>
                {link && v.categories.some((x) => v.subcategories?.[x]?.length) && <td colSpan={7} />}
                {!link && (
                  <>
                    <td><ColourField value={r.lineColor ?? '#000000'} onChange={(v) => setCategory(c, { lineColor: v })} />{r.lineColor && <button type="button" className="icon mini" title="As the object styles" aria-label="As the object styles" onClick={() => setCategory(c, { lineColor: '' })}><X size={10} /></button>}</td>
                    <td><select value={r.lineWeight ?? ''} onChange={(e) => setCategory(c, { lineWeight: e.target.value })}>{(r.lineWeight && !WEIGHTS.includes(r.lineWeight) ? [...WEIGHTS, r.lineWeight] : WEIGHTS).map((w) => <option key={w} value={w}>{w === '' ? 'as styled' : LEGACY[w] ? `${w} (${LEGACY[w]} mm)` : `${w} mm`}</option>)}</select></td>
                    <td><select aria-label="Pattern" value={r.lines?.projection?.pattern ?? r.lines?.cut?.pattern ?? ''} onChange={(e) => setCategory(c, { lines: withPattern(r.lines, e.target.value) })}>{patternChoices(PATTERNS, ownLines).map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select></td>
                    <td className="os-cell" data-layer-lines={c}>
                      <select aria-label="Layer lines: pen" title="Layer lines: pen" value={r.lines?.separation?.pen ?? ''} onChange={(e) => setCategory(c, { lines: withLayerLines(r.lines, { pen: e.target.value ? Number(e.target.value) : undefined }) })}>
                        <option value="">pen —</option>{Array.from({ length: 16 }, (_, i) => <option key={i + 1} value={i + 1}>pen {i + 1}</option>)}
                      </select>
                      <select aria-label="Layer lines: line type" title="Layer lines: line type" value={r.lines?.separation?.pattern ?? ''} onChange={(e) => setCategory(c, { lines: withLayerLines(r.lines, { pattern: e.target.value || undefined }) })}>{patternChoices(PATTERNS, ownLines).map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select>
                      <ColourField title="Layer lines: colour" value={r.lines?.separation?.color ?? '#000000'} onChange={(v) => setCategory(c, { lines: withLayerLines(r.lines, { color: v }) })} />
                      {r.lines?.separation && <button type="button" className="icon mini" title="As the cut lines" aria-label="As the cut lines" onClick={() => setCategory(c, { lines: withLayerLines(r.lines, { pen: undefined, pattern: undefined, color: undefined }) })}><X size={10} /></button>}
                    </td>
                    <td><ColourField value={r.fillColor ?? '#ffffff'} onChange={(v) => setCategory(c, { fillColor: v })} />{r.fillColor && <button type="button" className="icon mini" title="No fill of its own" aria-label="No fill of its own" onClick={() => setCategory(c, { fillColor: '' })}><X size={10} /></button>}</td>
                    <td><select value={r.cutHatch ?? ''} onChange={(e) => setCategory(c, { cutHatch: e.target.value })}><option value="">the materials'</option><PatternOptions patterns={hatches} /></select></td>
                    <td><input type="checkbox" aria-label="Halftone" checked={!!r.halftone} onChange={(e) => setCategory(c, { halftone: e.target.checked })} /></td>
                    <td><NumberField className="vv-number" title="Transparency" min={0} max={95} value={r.transparency ?? 0} onCommit={(v) => { if (v != null) setCategory(c, { transparency: v }); }} /></td>
                  </>
                )}
              </tr>
              {open[key] && subs.map((s) => {
                const sr = r.sub?.[s] ?? {};
                return (
                  <tr key={s} className="vv-sub" data-sub={`${c}.${s}`}>
                    <td><input type="checkbox" aria-label={`${categoryName(c)} ▸ ${categoryName(s)}`} checked={shown && !sr.hidden} disabled={!shown} onChange={(e) => setCategory(c, { hidden: !e.target.checked }, link, s)} /></td>
                    <td className="vv-sub-name">{categoryName(s)}</td>
                    {subCells(c, s, sr, shown && !sr.hidden, link)}
                  </tr>
                );
              })}
            </Fragment>
          );
        })}
      </tbody>
    </table>
  );

  const classTable = (list: string[], link?: string) => (
    <table className="layer-table">
      <thead><tr><th>Shown</th><th>IFC class</th></tr></thead>
      <tbody>
        {list.map((c) => (
          <tr key={c}>
            <td><input type="checkbox" aria-label={c} checked={!rulesOf(link).classes?.[c]?.hidden} onChange={(e) => setClass(c, !e.target.checked, link)} /></td>
            <td>{c}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );

  const custom = links.find((l) => l.id === linkOpen && v.graphics?.links?.[l.id]?.display === 'custom');

  const inner = (<>
          {shared && keepShared !== `${target}:${v.graphicsSet}` && (
            <div className="vv-shared" role="alert" data-testid="vv-shared">
              <strong>Shared graphics set</strong>
              <span>{shared.name && <em>„{shared.name}” </em>}<span className="muted small">Views using it:</span> <b data-testid="vv-shared-count">{shared.views}</b></span>
              <p className="small">Changing a row here changes the set in every view that uses it.</p>
              <div className="row">
                <button type="button" className="btn primary" data-testid="vv-shared-own" onClick={() => void execute('view.useGraphicsSet', { id: target, setId: null })}>Make them this view's own</button>
                <button type="button" className="btn" data-testid="vv-shared-keep" onClick={() => setKeepShared(`${target}:${v.graphicsSet}`)}>Keep editing the shared set</button>
              </div>
            </div>
          )}
          {shared && keepShared === `${target}:${v.graphicsSet}` && (
            <p className="vv-shared slim small" data-testid="vv-shared-slim">{`Editing the shared set:`} <b>{shared.name}</b> · <b>{shared.views}</b></p>
          )}
          <div className="row vv-set">
            <span className="eyebrow">Graphics</span>
            <select value={v.fromStyle ? '' : v.graphicsSet ?? ''} onChange={(e) => void execute('view.useGraphicsSet', { id: target, setId: e.target.value || null })}>
              <option value="">{v.fromStyle ? "the style's set" : "this view's own"}</option>
              {v.sets.map((s) => <option key={s.id} value={s.id}>set: {s.name}</option>)}
            </select>
            <button type="button" className="btn" onClick={async () => { const name = await promptText('The new set\'s name'); if (name?.trim()) void execute('view.saveGraphicsSet', { id: target, name: name.trim() }); }}>Save as a set…</button>
            {v.graphicsSet && !v.fromStyle && <button type="button" className="btn" title="Its views keep its settings as their own" onClick={() => void execute('view.removeGraphicsSet', { setId: v.graphicsSet })}><Trash2 size={13} />Remove the set</button>}
            {v.fromStyle && <button type="button" className="btn" title="Graphics of this view's own, starting from the style's set" onClick={() => void execute('view.useGraphicsSet', { id: target, setId: null })}>Make them this view's own</button>}
            {v.styleSet && !v.fromStyle && v.graphicsSet !== v.styleSet && <button type="button" className="btn" data-testid="vv-reset-style" title="The view follows its style's graphics set again; its own settings are dropped" onClick={() => void execute('view.resetGraphicsToStyle', { id: target })}>Reset to style</button>}
            {setName && <span className="muted small">Changes here change „{setName}” in every view that takes it.</span>}
          </div>
          <div className="dframe-group-body vv-view-options">
            {(view || target === '3d') && (
              <FrameRow label="Level of development" title={LOD_HELP}>
                <select data-testid="vv-detail" value={v.ownDetail != null ? String(v.ownDetail) : ''} onChange={(e) => {
                  // The view's own level (a set's old coarse, medium or fine taken out, so the choice rules).
                  if (v.graphics?.detailLevel != null) void execute('view.graphics', { id: target, detailLevel: null });
                  void execute('view.setStyle', { id: target, detail: e.target.value ? Number(e.target.value) : null });
                }}>
                  <option value="">as its style: {lodLabel(v.styleDetail)}</option>
                  {LODS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
                </select>
              </FrameRow>
            )}
            {view && (
              <FrameRow label="Hidden lines">
                <select value={String(view.props.hiddenLines ?? 'auto')} onChange={(e) => void execute('element.update', { id: target, attrs: { hiddenLines: e.target.value } })}>
                  <option value="auto">by the view's kind</option><option value="show">shown</option><option value="hide">hidden</option>
                </select>
              </FrameRow>
            )}
          </div>
          <div className="tabs-inline" role="tablist">
            <button type="button" role="tab" data-tab="categories" className={tab === 'categories' ? 'on' : ''} onClick={() => setTab('categories')}>Model categories</button>
            <button type="button" role="tab" data-tab="annotations" className={tab === 'annotations' ? 'on' : ''} onClick={() => setTab('annotations')}>Annotation categories</button>
            <button type="button" role="tab" data-tab="imports" className={tab === 'imports' ? 'on' : ''} onClick={() => setTab('imports')}>Imported categories</button>
            <button type="button" role="tab" data-tab="filters" className={tab === 'filters' ? 'on' : ''} onClick={() => setTab('filters')}>Filters</button>
            <button type="button" role="tab" data-tab="links" className={tab === 'links' ? 'on' : ''} onClick={() => setTab('links')}>Links</button>
            <button type="button" role="tab" data-tab="pointClouds" className={tab === 'pointClouds' ? 'on' : ''} onClick={() => setTab('pointClouds')}>Point clouds</button>
            <button type="button" role="tab" data-tab="classes" className={tab === 'classes' ? 'on' : ''} onClick={() => setTab('classes')}>IFC classes</button>
            <label className="check vv-alpha" title="List the categories in alphabetical order, in the interface's language (the subcategories stay under their category)">
              <input type="checkbox" data-testid="vv-alphabetical" checked={alpha} onChange={(e) => { setAlpha(e.target.checked); try { writeAlphabetical(localStorage, e.target.checked); } catch { /* a convenience only */ } }} />
              <span>Sort A–Z</span>
            </label>
          </div>
          <div className="vv-content" data-testid="vv-content">
          {tab === 'categories' && categoryTable()}
          {tab === 'classes' && classTable(classes)}
          {tab === 'annotations' && (
            <>
            <div className="dframe-group-body vv-own-annotations"><FrameRow label="Only this view's own annotations" title="Leave out the annotations that come from elsewhere: the grids, the levels' marks, the rooms' stamps, other views' section, elevation and callout marks. This view's own texts, dimensions, tags, symbols, north arrow and scale bar stay. One annotation alone: select it, right-click → Hide in view.">
              <input type="checkbox" data-own-annotations checked={!!v.graphics?.ownAnnotationsOnly}
                onChange={(e) => void execute('view.graphics', { id: target, ownAnnotationsOnly: e.target.checked })} />
            </FrameRow></div>
            <table className="layer-table vv-annotations">
              <thead><tr><th>Shown</th><th>Category</th><th>Colour</th><th>Halftone</th></tr></thead>
              <tbody>
                {sortCats(v.annotations ?? []).map((c) => {
                  const r = v.graphics?.annotations?.[c] ?? {};
                  const put = (patch: { hidden?: boolean; color?: string; halftone?: boolean }) => {
                    const next: Record<string, unknown> = { ...r, ...patch };
                    for (const k of Object.keys(next)) if (!next[k]) delete next[k];
                    void execute('view.graphics', { id: target, annotation: c, value: Object.keys(next).length ? next : null });
                  };
                  return (
                    <tr key={c} data-annotation={c}>
                      <td><input type="checkbox" aria-label={categoryName(c)} checked={!r.hidden} onChange={(e) => put({ hidden: !e.target.checked })} /></td>
                      <td>{categoryName(c)}</td>
                      <td><ColourField aria-label="Colour" value={r.color ?? '#000000'} onChange={(v) => put({ color: v })} />{r.color && <button type="button" className="icon mini" title="Its own colour" aria-label="Its own colour" onClick={() => put({ color: '' })}><X size={10} /></button>}</td>
                      <td><input type="checkbox" aria-label="Halftone" checked={!!r.halftone} onChange={(e) => put({ halftone: e.target.checked })} /></td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
            {(v.detailSets ?? []).length > 0 && (
              <table className="layer-table vv-detail-sets" data-testid="vv-detail-sets">
                <thead><tr><th>Shown</th><th>Detail set of components</th></tr></thead>
                <tbody>
                  {(v.detailSets ?? []).map((name) => (
                    <tr key={name} data-detail-set={name}>
                      <td><input type="checkbox" aria-label={name} checked={!v.graphics?.detailSets?.[name]?.hidden}
                        onChange={(e) => void execute('view.graphics', { id: target, detailSet: name, value: e.target.checked ? null : { hidden: true } })} /></td>
                      <td data-no-i18n>{name}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
            </>
          )}
          {tab === 'imports' && (
            !(v.imports ?? []).length ? <p className="muted small">Nothing is imported into this view: Import DXF…, or a PDF or an image to trace over (Insert).</p> : (
              <table className="layer-table vv-imports">
                <thead><tr><th>Shown</th><th>Import</th><th>Halftone</th></tr></thead>
                <tbody>
                  {(v.imports ?? []).map((im) => {
                    const r = v.graphics?.imports?.[im.id] ?? {};
                    const set = (patch: { hidden?: boolean; halftone?: boolean }) => {
                      const next: Record<string, boolean> = {};
                      for (const [k, x] of Object.entries({ hidden: r.hidden, halftone: r.halftone, ...patch })) if (x) next[k] = true;
                      void execute('view.graphics', { id: target, import: im.id, value: Object.keys(next).length ? next : null });
                    };
                    return (
                      <Fragment key={im.id}>
                        <tr data-import={im.name}>
                          <td><input type="checkbox" aria-label={im.name} checked={!r.hidden} onChange={(e) => set({ hidden: !e.target.checked })} /></td>
                          <td><span className="vv-name">
                            {im.layers.length > 0
                              ? <button type="button" className="icon mini" aria-label="Layers" title="Layers" onClick={() => setImportOpen((o) => ({ ...o, [im.id]: !o[im.id] }))}>{importOpen[im.id] ? <ChevronDown size={11} /> : <ChevronRight size={11} />}</button>
                              : <span className="vv-indent" />}
                            {im.name} <span className="muted small">{im.kind === 'dxf' ? 'DXF' : 'PDF / image'}</span>
                          </span></td>
                          <td>{im.kind === 'dxf' && <input type="checkbox" aria-label="Halftone" checked={!!r.halftone} onChange={(e) => set({ halftone: e.target.checked })} />}</td>
                        </tr>
                        {importOpen[im.id] && im.layers.map((l) => (
                          <tr key={l} className="vv-sub" data-layer={l}>
                            <td><input type="checkbox" aria-label={l} checked={!r.hidden && !r.layers?.[l]?.hidden} disabled={!!r.hidden} onChange={(e) => void execute('view.graphics', { id: target, import: im.id, layer: l, value: e.target.checked ? null : { hidden: true } })} /></td>
                            <td className="vv-sub-name">{l}</td><td />
                          </tr>
                        ))}
                      </Fragment>
                    );
                  })}
                </tbody>
              </table>
            )
          )}
          {tab === 'pointClouds' && <PointCloudsTab target={target} clouds={v.pointClouds ?? []} rows={v.graphics?.pointClouds ?? {}} in3d={!view} />}
          {tab === 'filters' && <FiltersTab target={target} rows={v.graphics?.filters ?? []} fields={v.filterFields} hatches={hatches} defs={defs} counts={counts} editing={editing} setEditing={setEditing} />}
          {tab === 'links' && (
            links.length === 0 ? <p className="muted small">The project has no links: File → Link IFC…, or Import DXF… as a link.</p> : (
              <>
                <table className="layer-table vv-links">
                  <thead><tr><th>Shown</th><th>Link</th><th>Display</th><th>Halftone</th><th /></tr></thead>
                  <tbody>
                    {links.map((l) => {
                      const r = v.graphics?.links?.[l.id] ?? {};
                      return (
                        <tr key={l.id} data-link={l.name}>
                          <td><input type="checkbox" aria-label={l.name} checked={!r.hidden} onChange={(e) => setLink(l.id, { hidden: !e.target.checked })} /></td>
                          <td>{l.name} <span className="muted small">{l.kind.toUpperCase()}</span>{!l.visible && <span className="muted small"> · hidden everywhere (Manage → Links)</span>}</td>
                          <td>
                            <select value={r.display ?? 'host'} onChange={(e) => { setLink(l.id, { display: e.target.value as LinkRow['display'] }); if (e.target.value === 'custom') setLinkOpen(l.id); }}>
                              <option value="host">By host view</option><option value="custom">Custom</option>
                            </select>
                          </td>
                          <td><input type="checkbox" aria-label="Halftone" checked={!!r.halftone || l.halftone} disabled={l.halftone} title={l.halftone ? 'Halftone everywhere (Manage → Links)' : undefined} onChange={(e) => setLink(l.id, { halftone: e.target.checked })} /></td>
                          <td>{r.display === 'custom' && <button type="button" className="btn small" onClick={() => setLinkOpen(linkOpen === l.id ? null : l.id)}>{linkOpen === l.id ? 'Close' : 'Categories…'}</button>}</td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
                <p className="muted small">By host view, a link takes this view's categories and classes. Custom gives it its own here: hide the rebar of a structural link, or the finishes of an architectural one, in this view alone.</p>
                {custom && (
                  <div className="vv-link-custom" data-testid="vv-link-custom">
                    <h4>{custom.name}<span className="muted small"> · its categories in this view</span></h4>
                    {categoryTable(custom.id)}
                    {custom.classes.length > 0 && <><h4>{custom.name}<span className="muted small"> · its IFC classes</span></h4>{classTable(custom.classes, custom.id)}</>}
                  </div>
                )}
              </>
            )
          )}
          </div>
  </>);
  const footer = <DialogFooter mode="live" onClose={close} error={error} />;
  const heading = `Visibility / Graphics · ${target === '3d' ? '3D' : view?.name ?? 'View'}`;

  if (frameOn) {
    return (
      <DialogFrame id="visibility" pin="visibility" testId="vv-dialog" className="wide vv-dialog vv-framed" title={heading} titleNode={<>Visibility / Graphics · {target === '3d' ? '3D' : view?.name ?? 'View'}</>} onClose={close}
        centre={<div className="vv-body">{inner}</div>} footer={footer} />
    );
  }

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide vv-dialog" role={inPanel ? 'region' : 'dialog'} aria-label="Visibility / Graphics" data-testid="vv-dialog" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head">
          <span className="panel-title">Visibility / Graphics · {target === '3d' ? '3D' : view?.name ?? 'View'}</span>
          <PinButton id="visibility" />
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">{inner}</div>
        {footer}
      </div>
    </div>
  );
}

/** The Filters tab: the view's filters in order (shown or hidden), and the project's filters with their rules. */
function FiltersTab({ target, rows, fields, hatches, defs, counts, editing, setEditing }: { target: string; rows: FilterRow[]; fields?: string[]; hatches: PatternInfo[]; defs: ViewFilter[]; counts: Record<string, number>; editing: string | null; setEditing: (id: string | null) => void }) {
  const ownLines = useLineTypes();
  const save = (next: FilterRow[]) => void execute('view.graphics', { id: target, filters: filtersPayload(next, fields) });
  const used = rows.filter((r) => defs.some((d) => d.id === r.id));
  const put = (id: string, patch: Partial<FilterRow>) => save(used.map((x) => (x.id === id ? { ...x, ...patch } : x)));
  const unused = defs.filter((d) => !used.some((r) => r.id === d.id));
  const edited = defs.find((d) => d.id === editing);
  const has = (f: string) => fieldAllowed(fields, f);
  return (
    <div className="vv-filters">
      {used.length === 0 ? <p className="muted small">This view uses no filter. Add one of the project's below, or make a new one.</p> : (
        <div className="vv-filter-wide">
        <table className="layer-table">
          <thead><tr><th>Shown</th><th>Filter</th><th>Elements</th><th>Colour</th><th>Pattern</th><th>Halftone</th><th title="In 3D: 0 opaque, 100 clear">Transparency</th>
            {has('cutHatch') && <th title="The hatch the filter's elements take where they are cut">Cut hatch</th>}
            {has('cutFill') && <th title="The fill the filter's elements take where they are cut">Cut fill</th>}
            {has('hatchColor') && <th title="The colour of the hatch lines">Hatch colour</th>}
            {has('hatchHalftone') && <th title="The hatch lines drawn halftone">Hatch halftone</th>}
            {has('cutLine') && <th title="The outline of the cut: colour and weight in paper millimetres">Cut line</th>}
            {has('surfaceHatch') && <th title="The hatch on the faces seen in an elevation">Surface hatch</th>}
            {has('surfaceFill') && <th title="The fill of the faces seen in an elevation">Surface fill</th>}
            <th /></tr></thead>
          <tbody>
            {used.map((r, i) => {
              const d = defs.find((x) => x.id === r.id)!;
              return (
                <tr key={r.id} data-filter={d.name}>
                  <td><input type="checkbox" aria-label={d.name} checked={!r.hidden} onChange={(e) => save(used.map((x) => (x.id === r.id ? { ...x, hidden: !e.target.checked } : x)))} /></td>
                  <td><button type="button" className="link-button" onClick={() => setEditing(editing === d.id ? null : d.id)}>{d.name}</button></td>
                  <td className="muted small">{counts[d.id] ?? '…'}</td>
                  <td><ColourField aria-label="Colour" value={r.color ?? '#000000'} onChange={(v) => put(r.id, { color: v })} />{r.color && <button type="button" className="icon mini" title="Its own colour" aria-label="Its own colour" onClick={() => put(r.id, { color: undefined })}><X size={10} /></button>}</td>
                  <td><select aria-label="Pattern" value={r.pattern ?? ''} onChange={(e) => put(r.id, { pattern: e.target.value || undefined })}>{patternChoices(PATTERNS, ownLines).map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select></td>
                  <td><input type="checkbox" aria-label="Halftone" checked={!!r.halftone} onChange={(e) => put(r.id, { halftone: e.target.checked || undefined })} /></td>
                  <td><NumberField className="vv-number" title="Transparency" min={0} max={95} value={r.transparency ?? 0} onCommit={(v) => { if (v != null) put(r.id, { transparency: v || undefined }); }} /></td>
                  {has('cutHatch') && <td><HatchCell label="Cut hatch" value={r.cutHatch} hatches={hatches} onChange={(v) => put(r.id, { cutHatch: v })} /></td>}
                  {has('cutFill') && <td><FillCell label="Cut fill" value={r.cutFill} onChange={(v) => put(r.id, { cutFill: v })} /></td>}
                  {has('hatchColor') && <td><ColourField aria-label="Hatch colour" value={r.hatchColor ?? '#000000'} onChange={(v) => put(r.id, { hatchColor: v })} />{r.hatchColor && <button type="button" className="icon mini" title="Its own colour" aria-label="Its own colour" onClick={() => put(r.id, { hatchColor: undefined })}><X size={10} /></button>}</td>}
                  {has('hatchHalftone') && <td><input type="checkbox" aria-label="Hatch halftone" checked={!!r.hatchHalftone} onChange={(e) => put(r.id, { hatchHalftone: e.target.checked || undefined })} /></td>}
                  {has('cutLine') && <td className="vv-fill-cell">
                    <ColourField aria-label="Cut line colour" value={r.cutLine?.color ?? '#000000'} onChange={(v) => save(used.map((x) => (x.id === r.id ? withCutLine(x, { color: v }) : x)))} />
                    {r.cutLine?.color && <button type="button" className="icon mini" title="Its own colour" aria-label="Its own colour" onClick={() => save(used.map((x) => (x.id === r.id ? withCutLine(x, { color: undefined }) : x)))}><X size={10} /></button>}
                    <NumberField className="vv-number" title="Cut line weight, mm" min={0} max={5} value={r.cutLine?.weight ?? 0} onCommit={(v) => { if (v != null) save(used.map((x) => (x.id === r.id ? withCutLine(x, { weight: v || undefined }) : x))); }} />
                  </td>}
                  {has('surfaceHatch') && <td><HatchCell label="Surface hatch" value={r.surfaceHatch} hatches={hatches} onChange={(v) => put(r.id, { surfaceHatch: v })} /></td>}
                  {has('surfaceFill') && <td><FillCell label="Surface fill" value={r.surfaceFill} onChange={(v) => put(r.id, { surfaceFill: v })} /></td>}
                  <td className="row-tools">
                    <button type="button" className="icon mini" title="Up: before the others" aria-label="Up: before the others" disabled={i === 0} onClick={() => save(moveRow(used, i, -1))}><ArrowUp size={12} /></button>
                    <button type="button" className="icon mini" title="Down" aria-label="Down" disabled={i === used.length - 1} onClick={() => save(moveRow(used, i, 1))}><ArrowDown size={12} /></button>
                    <button type="button" className="icon mini" title="Remove from this view" aria-label="Remove from this view" onClick={() => save(used.filter((x) => x.id !== r.id))}><X size={12} /></button>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
        </div>
      )}
      <div className="row vv-set">
        {unused.length > 0 && (
          <select aria-label="Add a filter" value="" onChange={(e) => { if (e.target.value) save([...used, { id: e.target.value, hidden: true }]); }}>
            <option value="">Add a filter…</option>
            {unused.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
          </select>
        )}
        <button type="button" className="btn" data-testid="vv-new-filter" onClick={() => void execute('viewFilter.create', { name: 'New filter', rules: [{ field: 'category', op: 'equals', value: 'walls' }] }).then((x) => { const r = x as { id?: string } | null; if (r?.id) { setEditing(r.id); save([...used, { id: r.id, hidden: true }]); } })}><Plus size={13} />New filter</button>
        <button type="button" className="btn" data-testid="vv-structural-preset" title="A filter of what is not structural, drawn halftone in this view: the load-bearing elements stand out"
          onClick={() => void structuralPreset(defs, used, save)}>Structural usage</button>
        <span className="muted small">The first filter in the list that takes an element decides whether it is shown.</span>
      </div>
      {edited && (
        <div className="vv-link-custom" data-testid="vv-filter-editor">
          <div className="row vv-set">
            <input aria-label="Filter name" key={edited.name} defaultValue={edited.name} onBlur={(e) => { const n = e.target.value.trim(); if (n && n !== edited.name) void execute('viewFilter.update', { id: edited.id, name: n }); }} />
            <span className="muted small">{counts[edited.id] ?? '…'} elements</span>
            <span className="grow" />
            <button type="button" className="btn" title="Delete: the views that use it forget it" onClick={async () => { if (await confirmAction('Delete the filter {name}?', { name: edited.name })) { void execute('viewFilter.delete', { id: edited.id }); setEditing(null); } }}><Trash2 size={13} />Delete</button>
          </div>
          <DraftGroupEditor key={edited.id} testPrefix="vv-rule" value={fromViewFilter(edited.match, edited.rules)} encode={toViewFilter}
            newCondition={() => ({ field: '@type', op: 'contains', value: '' })} onCommit={(g) => void execute('viewFilter.update', { id: edited.id, ...toViewFilter(g) })} />
        </div>
      )}
    </div>
  );
}

/**
 * The built-in preset "Structural usage" (docs/plan-structural-usage.md): the project's filter of what is not structural (made
 * once, by its rule), shown halftone in the view; what bears load stays drawn in full.
 */
async function structuralPreset(defs: ViewFilter[], used: FilterRow[], save: (next: FilterRow[]) => void) {
  const isIt = (d: ViewFilter) => d.rules.length === 1 && d.rules[0].field === 'structural' && d.rules[0].op === 'equals' && d.rules[0].value === 'no';
  let id = defs.find(isIt)?.id;
  if (!id) {
    const made = await execute('viewFilter.create', { name: 'Not structural', rules: [{ field: 'structural', op: 'equals', value: 'no' }] }) as { id?: string } | null;
    id = made?.id;
  }
  if (!id) return;
  const rest = used.filter((r) => r.id !== id);
  save([...rest, { ...(used.find((r) => r.id === id) ?? { id }), hidden: false, halftone: true }]);
}

/** A filter's hatch: not set (the view's own), none, or a pattern. */
function HatchCell({ label, value, hatches, onChange }: { label: string; value: string | undefined; hatches: PatternInfo[]; onChange: (v: string | undefined) => void }) {
  return (
    <select aria-label={label} value={value ?? ''} onChange={(e) => onChange(e.target.value || undefined)}>
      <option value="">as the view</option>
      <option value="none">none</option>
      <PatternOptions patterns={hatches} current={value && value !== 'none' ? value : undefined} />
    </select>
  );
}

/** A filter's fill: not set, none, or a colour. */
function FillCell({ label, value, onChange }: { label: string; value: string | undefined; onChange: (v: string | undefined) => void }) {
  const mode = cellMode(value);
  return (
    <span className="vv-fill-cell">
      <select aria-label={label} value={mode} onChange={(e) => onChange(cellValue(e.target.value as 'unset' | 'none' | 'value', value, '#000000'))}>
        <option value="unset">as the view</option>
        <option value="none">none</option>
        <option value="value">colour</option>
      </select>
      {mode === 'value' && <ColourField aria-label={label} value={value ?? '#000000'} onChange={(v) => onChange(v)} />}
    </span>
  );
}

/** The 3D shows its Visibility / Graphics: what it hides, a link halftone in it, the parts its subcategories hide. */
export function Visibility3D() {
  const nodes = useSession((s) => s.nodes);
  const view3dId = useUi((s) => s.view3dId);
  useEffect(() => {
    let live = true;
    // Asked again while there is no answer (an engine still opening a large project lets the first ask time out: a tower's rooms,
    // hidden by the view, were drawn; forum topic 391), a few times.
    const ask = (left: number) => void import('../../platform/looks').then(({ setLooks }) =>
      query<Record<string, { hidden?: boolean; opacity?: number; parts?: Record<string, { hidden?: boolean }> }>>('view.looks3d', { id: view3dId ?? '3d' }).then((looks) => {
        if (!live) return;
        if (looks) setLooks('visibility', looks);
        else if (left > 0) setTimeout(() => { if (live) ask(left - 1); }, 2000);
      }));
    ask(5);
    return () => { live = false; };
  }, [nodes, view3dId]);
  return null;
}

/** The colour modes a cloud offers, as the tab names them. */
const CLOUD_COLORS: [string, string][] = [['', 'as its link'], ['rgb', 'RGB'], ['intensity', 'Intensity'], ['elevation', 'Elevation'], ['classification', 'Classification']];

/** How a splat cloud is drawn in a 3D view (docs/plan-gaussian-splats.md): its link's way, or splats, or points. */
const CLOUD_DISPLAYS: [string, string][] = [['', 'as its link'], ['splats', 'Splats'], ['points', 'Points']];
/** A splat cloud's colour in this view (G3): its link's, full (with the view, its harmonics) or base (degree 0 alone). */
const SPLAT_COLORS: [string, string][] = [['', 'as its link'], ['full', 'Full colour'], ['base', 'Base colour']];

/** A row for a cloud cleared of what says nothing. */
export function cloudRow(cur: CloudRow, patch: Partial<CloudRow>): CloudRow | null {
  const next: CloudRow = { ...cur, ...patch };
  if (!next.hidden) delete next.hidden;
  if (!next.halftone) delete next.halftone;
  if (!next.colorMode) delete next.colorMode;
  if (!next.hiddenClasses?.length) delete next.hiddenClasses;
  if (!next.slice) delete next.slice;
  if (!next.display) delete next.display;
  if (!next.splatColor) delete next.splatColor;
  return Object.keys(next).length ? next : null;
}

/**
 * The Point clouds tab (decision 396): each cloud in this view, shown, halftone, its colours, the slice a plan or a section
 * draws (cm), and its ASPRS classes, each shown or hidden (ground, vegetation, building, noise…).
 */
function PointCloudsTab({ target, clouds, rows, in3d }: { target: string; clouds: CloudInfo[]; rows: Record<string, CloudRow>; in3d: boolean }) {
  const [open, setOpen] = useState<string | null>(null);
  const put = (id: string, patch: Partial<CloudRow>) => void execute('view.graphics', { id: target, pointCloud: id, value: cloudRow(rows[id] ?? {}, patch) });
  if (clouds.length === 0) return <p className="muted small">The project has no point cloud: File → Link point cloud….</p>;
  const shown = clouds.find((c) => c.id === open);
  return (
    <div className="vv-clouds" data-testid="vv-clouds">
      <table className="layer-table">
        <thead><tr><th>Shown</th><th>Point cloud</th><th>Halftone</th><th>Colours</th>{clouds.some((c) => c.splats) && <th title="How a cloud of Gaussian splats is drawn in a 3D view">Drawn as</th>}{clouds.some((c) => c.splats) && <th title="A splat cloud's colour in a 3D view: full, changing with the side it is seen from, or its base colour alone">Splat colour</th>}{!in3d && <th title="How thick a slice a plan or a section draws round its cut">Slice (cm)</th>}<th /></tr></thead>
        <tbody>
          {clouds.map((c) => {
            const r = rows[c.id] ?? {};
            return (
              <tr key={c.id} data-cloud={c.name}>
                <td><input type="checkbox" aria-label={c.name} checked={!r.hidden} onChange={(e) => put(c.id, { hidden: !e.target.checked })} /></td>
                <td>{c.name}{!c.visible && <span className="muted small"> · hidden everywhere (Manage → Links)</span>}</td>
                <td><input type="checkbox" aria-label="Halftone" checked={!!r.halftone || c.halftone} disabled={c.halftone} title={c.halftone ? 'Halftone everywhere (Manage → Links)' : undefined} onChange={(e) => put(c.id, { halftone: e.target.checked })} /></td>
                <td>
                  <select aria-label="Colours" value={r.colorMode ?? ''} onChange={(e) => put(c.id, { colorMode: e.target.value || undefined })}>
                    {CLOUD_COLORS.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                  </select>
                </td>
                {clouds.some((x) => x.splats) && <td>{c.splats && (
                  <select aria-label="Drawn as" data-cloud-display={c.name} value={r.display ?? ''} onChange={(e) => put(c.id, { display: e.target.value || undefined })}>
                    {CLOUD_DISPLAYS.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                  </select>
                )}</td>}
                {clouds.some((x) => x.splats) && <td>{c.splats && (
                  <select aria-label="Splat colour" data-cloud-splat-color={c.name} value={r.splatColor ?? ''} onChange={(e) => put(c.id, { splatColor: e.target.value || undefined })}>
                    {SPLAT_COLORS.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                  </select>
                )}</td>}
                {!in3d && <td><NumberField min={1} max={10000} style={{ width: 64 }} value={Math.round((r.slice ?? 0.1) * 100)} onCommit={(cm) => { if (cm != null && cm > 0) put(c.id, { slice: cm === 10 ? undefined : cm / 100 }); }} /></td>}
                <td>{c.classes.length > 1 && <button type="button" className="btn small" data-cloud-classes={c.name} onClick={() => setOpen(open === c.id ? null : c.id)}>{open === c.id ? 'Close' : 'Classes…'}</button>}</td>
              </tr>
            );
          })}
        </tbody>
      </table>
      {shown && (
        <table className="layer-table vv-cloud-classes" data-testid="vv-cloud-classes">
          <thead><tr><th>Shown</th><th>Class</th><th /></tr></thead>
          <tbody>
            {shown.classes.map((k) => {
              const hidden = rows[shown.id]?.hiddenClasses ?? [];
              return (
                <tr key={k} data-class={k}>
                  <td><input type="checkbox" aria-label={CLASS_NAMES[k] ?? `Class ${k}`} checked={!hidden.includes(k)}
                    onChange={(e) => put(shown.id, { hiddenClasses: e.target.checked ? hidden.filter((x) => x !== k) : [...hidden, k].sort((a, b) => a - b) })} /></td>
                  <td>{CLASS_NAMES[k] ?? `Class ${k}`} <span className="muted small">({k})</span></td>
                  <td><span className="swatch" style={{ background: CLASS_COLORS[k] ?? '#9e9e9e', display: 'inline-block', width: 14, height: 14, borderRadius: 3 }} /></td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
      <p className="muted small">A plan draws the slice round its cut, a section the slice just behind its plane, an elevation every point it faces, as dots you can trace over and snap to. Manage → Links hides a cloud everywhere.</p>
    </div>
  );
}
