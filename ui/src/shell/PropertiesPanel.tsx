/**
 * The selected entity in design terms: its name, its type, its dimensions;
 * the modules add their sections (layers, phase, quantities). IFC data is
 * there, folded away, for whoever needs it. Every change is one engine
 * command (element.rename, element.update, or the module's own).
 */

import { useShallow } from 'zustand/react/shallow';
import { WhyLine } from './WhyLine';
import { useScope } from '../platform/scope';
import { Fragment, useEffect, useRef, useState } from 'react';
import { AlignHorizontalJustifyCenter, ChevronRight, Code2, CopyCheck, EyeOff, Focus, ListOrdered, Pipette, Search, Trash2 } from 'lucide-react';
import { LengthCell } from './cells';
import { panelFocus, panelKeys } from './cellKeys';
import { useUi } from '../app/store';
import { parsePartId } from '../app/selectFilter';
import { PartPanel } from './PartPanel';
import { usePrefs } from '../app/prefs';
import { governor, setPanelWidth, usePanels } from '../app/panels';
import { activeStorey, execute, useSession } from '../engine/session';
import { ownPlanOf } from '../viewport/storeyPlan';
import { frontView } from '../viewport/frontView';
import { view3dNode } from '../viewport/storeys3d';
import { ofClass, relatedOf, relatingOf, storeys, typeOf } from '../engine/model';
import { elevationOf, raisedBy } from '../engine/elevation';
import { useLiveRise } from '../viewport/viewFrame';
import { fieldShown, type FieldDescriptor, type NodeDto } from '../engine/protocol';
import type { PropertySectionDef } from '../platform/module';
import { findTool, propertySections, subSelectionPanel, typeFieldsOf, usePropertySectionsVersion } from '../platform/modules';
import { ClassificationSection } from '../modules/core/classifications/ClassificationSection';
import { QuantitiesSection } from './QuantitiesSection';
import { DependenciesSection } from './DependenciesSection';
import { deleteElements } from '../engine/dependents';
import { isPinned, setPinned } from '../modules/core/pinTools';
import { HatchOriginSection } from '../modules/core/HatchOriginSection';
import { ElementGraphicsSection } from '../modules/core/ElementGraphicsSection';
import { hasHatchOrigin } from '../modules/core/hatchOrigin';
import { ParamsSection } from './ParamsSection';
import { IfcClassGroup, IfcClassSection } from './IfcClassSection';
import { AxisFields } from './AxisFields';
import { paramKey, sameKind, type Param } from './params';
import { filterSets, importedSets } from './ifcProperties';
import { hiddenHere, useShownHere } from '../viewport/cad/shown';
import { ElementMarkField, hasMark, TypeMarkField } from '../modules/core/MarkField';
import { PartBoundary } from './PartBoundary';
import { FieldRow } from './FieldRow';
import { Group } from './PropsGroup';
import { toElevation } from './props/genericRows';
import { ColumnsBar, usePropsColumns } from './props/ColumnsBar';
import { DescriptorGroups, DescriptorModelTab, descriptorLayout } from './props/DescriptorPanel';
import { DimensionDiagram, initialPropsTab, isAdvancedModelSection, PROPS_TABS, propsTabOf, rememberPropsTab, type PropsTab } from './propsTabs';
import { startCommand } from '../viewport/cad/session';
import { isolateSelection } from '../viewport/temporary';
import { selectSimilarHere } from './selectionMenu';
import { elementMaterials, scriptValues } from './scriptBody';

/** The class field's row, where it was (the Info bar, the selection card and the Quad read it from here). */
export { FieldRow };

/** An input that commits on Enter or when it loses focus, not on every key. */
function Commit({ value, onCommit, suffix, className }: { value: string; onCommit: (v: string) => void; suffix?: string; className?: string }) {
  const [text, setText] = useState(value);
  useEffect(() => setText(value), [value]);
  const done = () => { if (text !== value) onCommit(text); };
  return (
    <span className="commit">
      <input className={className} value={text} onChange={(e) => setText(e.target.value)} onBlur={done}
        onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); if (e.key === 'Escape') setText(value); }} />
      {suffix && <span className="muted"> {suffix}</span>}
    </span>
  );
}


/**
 * The class's fields this node shows: all, unless a section names the keys its kind of entity has; of those, the ones that
 * apply to it or to another of the selection (a roof's deck only without framing, decision 333).
 */
function fieldsShown(fields: FieldDescriptor[], sections: PropertySectionDef[], node: NodeDto, others: NodeDto[]): FieldDescriptor[] {
  const keys = sections.map((s) => s.fieldKeys?.(node)).find((k) => k != null);
  return (keys ? fields.filter((f) => keys.includes(f.key)) : fields).filter((f) => [node, ...others].some((n) => fieldShown(f, n.props)));
}

// ─── Groups that fold, and remember it ──────────────────────────────────────

// ─── What an imported element brought from its IFC file ─────────────────────

/**
 * The property sets and quantities an element brought from an IFC file, as
 * the file had them, read-only: a set per fold (open while there are few), a
 * filter when there are many (ArchiCAD writes hundreds for a zone).
 */
function IfcPropertiesSection({ node }: { node: NodeDto }) {
  const [filter, setFilter] = useState('');
  const sets = importedSets(node);
  if (sets.length === 0) return null;
  const total = sets.reduce((n, s) => n + s.props.length, 0);
  const shown = filterSets(sets, filter);
  return (
    <Group id="ifcProperties" label={`IFC properties · ${total}`}>
      {total > 20 && <input className="filter ifc-props-filter" placeholder="Filter by set, name or value" value={filter} onChange={(e) => setFilter(e.target.value)} />}
      {shown.map((s) => (
        <details key={s.name} className="advanced ifc-set" open={sets.length <= 3 || filter.trim() !== ''}>
          <summary><ChevronRight size={12} /> <span>{s.name}</span> <span className="muted small">{s.props.length}</span></summary>
          <dl className="fields ifc-fields">
            {s.props.map(([k, v]) => <Fragment key={k}><dt title={k}>{k}</dt><dd title={v}>{v || '—'}</dd></Fragment>)}
          </dl>
        </details>
      ))}
      {shown.length === 0 && <p className="muted small pad">Nothing matches.</p>}
    </Group>
  );
}

// ─── The panel's width, dragged by its left edge (the panels' own width, app/panels.ts, as App's separator) ───

function startResize(e: React.PointerEvent): void {
  e.preventDefault();
  const st = usePanels.getState();
  const x0 = e.clientX, w0 = governor(st, 'props') === 'browser' ? st.browserWidth : st.propsWidth;
  const dir = st.propsSide === 'left' ? 1 : -1;
  const move = (ev: PointerEvent) => setPanelWidth('props', w0 + dir * (ev.clientX - x0) / (usePrefs.getState().uiTextSize / 100));
  const up = () => { window.removeEventListener('pointermove', move); window.removeEventListener('pointerup', up); };
  window.addEventListener('pointermove', move); window.addEventListener('pointerup', up);
}

/** Rows whose label does not match the filter are hidden (in every section, the modules' too). */
function useFilter(root: React.RefObject<HTMLElement | null>, text: string, deps: unknown[]) {
  useEffect(() => {
    const el = root.current;
    if (!el) return;
    const q = text.trim().toLowerCase();
    for (const dt of el.querySelectorAll('dl dt')) {
      // A field's key too (its title), in words: "eave offset" finds Wall plate over the storey's top (in-app report #370).
      const key = (dt.getAttribute('title') ?? '').replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase();
      const hide = !!q && !(dt.textContent ?? '').toLowerCase().includes(q) && !key.includes(q);
      dt.classList.toggle('filtered', hide);
      const dd = dt.nextElementSibling;
      if (dd?.tagName === 'DD') dd.classList.toggle('filtered', hide);
    }
    for (const row of el.querySelectorAll('.dframe-row')) {
      row.classList.toggle('filtered', !!q && !(row.querySelector('.dframe-label-text')?.textContent ?? '').toLowerCase().includes(q));
    }
    // A section none of whose rows match goes too, while the filter is on.
    for (const sect of el.querySelectorAll('.sect')) {
      const rows = sect.querySelectorAll('dl dt, .dframe-row');
      sect.classList.toggle('filtered', !!q && rows.length > 0 && [...rows].every((r) => r.classList.contains('filtered')));
    }
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [text, ...deps]);
}

export function PropertiesPanel() {
  const scope = useScope((s) => s.scope);
  const selection = useUi((s) => s.selection);
  const toolId = useUi((s) => s.tool);
  // A placing tool on: what it will put down (its type), before the first click.
  const placing = findTool(toolId);
  if (placing?.properties) {
    const Section = placing.properties;
    return (
      <aside className="panel props" aria-label="Properties">
        <div className="panel-head"><span className="eyebrow">New element</span><span className="panel-title">{placing.label}</span></div>
        <Section />
      </aside>
    );
  }
  if (scope?.properties && !(selection && scope.keeps?.(selection))) return <scope.properties />;
  return <SelectionPanel selection={selection} />;
}

function SelectionPanel({ selection }: { selection: string | null }) {
  const nodes = useSession((s) => s.nodes);
  const node = selection ? nodes.get(selection) : undefined;
  // One grid axis (grid#tag): its label and which ends carry a bubble.
  const axis = !node && selection?.includes('#') ? (() => {
    const [gridId, tag] = [selection.slice(0, selection.indexOf('#')), selection.slice(selection.indexOf('#') + 1)];
    const grid = nodes.get(gridId);
    const a = (grid?.props.axes as { tag: string; ends?: string }[] | undefined)?.find((x) => x.tag === tag);
    return grid && a ? { gridId, tag, ends: a.ends ?? '' } : null;
  })() : null;
  if (axis) {
    return (
      <aside className="panel props" aria-label="Properties">
        <div className="panel-head"><span className="eyebrow">Grid axis</span>
          <Commit className="panel-title-input" value={axis.tag} onCommit={(t) => void execute('drafting.updateAxis', { gridId: axis.gridId, tag: axis.tag, newTag: t }).then((r) => { if (r !== null) useUi.setState({ selection: `${axis.gridId}#${t}`, selected: [`${axis.gridId}#${t}`] }); })} />
        </div>
        <dl className="fields pad">
          <dt>Bubbles</dt>
          <dd><select value={axis.ends} onChange={(e) => void execute('drafting.updateAxis', { gridId: axis.gridId, tag: axis.tag, ends: e.target.value || null })}>
            <option value="">as its axis type</option><option value="both">both ends</option><option value="start">start</option><option value="end">end</option><option value="none">none</option>
          </select></dd>
        </dl>
        <AxisFields gridId={axis.gridId} tag={axis.tag} />
        <div className="pad"><button type="button" className="btn" title="Parallel axes start and end on the same lines; with several axes selected, only those"
          onClick={() => {
            const tags = useUi.getState().selected.filter((s) => s.startsWith(`${axis.gridId}#`)).map((s) => s.slice(axis.gridId.length + 1));
            // `to`: the axis selected is the reference the others line up with (an engine that does not read it lines them up as before).
            void execute('drafting.alignAxes', { gridId: axis.gridId, to: axis.tag, ...(tags.length > 1 ? { tags } : {}) });
          }}><AlignHorizontalJustifyCenter size={14} />Line up the axes</button></div>
        <div className="pad"><button type="button" className="btn" title="The axes renumbered in order across them; with several axes selected, only those" onClick={() => useUi.setState({ dialog: 'renumberAxes' })}><ListOrdered size={14} />Renumber axes…</button></div>
        <div className="pad"><button type="button" className="btn" onClick={() => void execute('element.delete', { ids: [selection] }).then(() => useUi.setState({ selection: null, selected: [] }))}><Trash2 size={14} />Delete axis</button></div>
      </aside>
    );
  }
  // A part of an element selected on its own (owner#tag: a stair's railing), shown by its owner's module.
  const owner = !node && !axis && selection?.includes('#') ? nodes.get(selection.slice(0, selection.indexOf('#'))) : undefined;
  // A part picked at the Select menu's part level (owner#part:key, forum topic 643): read-only, whatever the owner's class.
  const part = owner ? parsePartId(selection) : null;
  if (owner && part) return <PartPanel owner={owner} partKey={part.key} />;
  const Sub = owner ? subSelectionPanel(owner.type) : null;
  if (owner && Sub && selection) return <Sub owner={owner} tag={selection.slice(selection.indexOf('#') + 1)} id={selection} />;
  if (!node) return <FrontViewPanel />;
  return <ElementPanel node={node} />;
}

/**
 * Nothing selected: the view in front, with its own settings (discipline,
 * style, range, the storeys it shows, its sheet's title block). A level's
 * plan without a view of its own draws with the defaults, and offers to make one.
 */
function FrontViewPanel() {
  // The fields it shows, not the whole store: any change of it (the pointer's tool, a dialog's field) drew it again (docs/plan-performance.md, S1.9).
  // The active storey (activeStorey reads it) among them.
  const ui = useUi(useShallow((s) => ({ view: s.view, planViewId: s.planViewId, drawingViewId: s.drawingViewId, sheetId: s.sheetId, view3dId: s.view3dId, storeyId: s.storeyId })));
  const nodes = useSession((s) => s.nodes);
  const storey = activeStorey();
  const id = ui.view === 'plan' ? (storey ? ownPlanOf(nodes, storey.id, ui.planViewId) : null)
    : ui.view === 'drawing' ? ui.drawingViewId : ui.view === 'sheet' ? ui.sheetId : ui.view === '3d' ? ui.view3dId : null;
  const front = id ? nodes.get(id) : undefined;
  if (front) return <ElementPanel node={front} inFront />;
  // {3D}: no entity of its own (its settings are the project's), so its view settings only (discipline, style, layers, the storeys it shows), as a saved 3D view's; the other sections address entities.
  if (ui.view === '3d') {
    const view3d = view3dNode(nodes);
    return (
      <aside className="panel props" aria-label="Properties">
        <div className="panel-head"><span className="eyebrow">3D view</span><span className="panel-title" data-no-i18n>3D</span></div>
        {propertySections('LapinView').filter((s) => s.id === 'camera' || s.id === 'viewSettings').map((s) => <Group key={s.id} id={s.id} label={s.label}><s.component node={view3d} /></Group>)}
      </aside>
    );
  }
  if (ui.view === 'plan' && storey) {
    const own = [...nodes.values()].find((n) => n.type === 'LapinView' && n.props.kind === 'plan' && n.props.storeyId === storey.id);
    return (
      <aside className="panel props" aria-label="Properties">
        <div className="panel-head"><span className="eyebrow">Floor plan</span><span className="panel-title">{storey.name}</span></div>
        <p className="muted small pad">{own ? 'This plan is the level\'s default one; its own views are in the project browser.' : 'This level\'s plan draws with the defaults (Architecture, cut at 1.20 m). Give it a view of its own to set its discipline, style, range and the storeys it shows.'}</p>
        {!own && <div className="pad"><button type="button" className="btn" onClick={() => void frontView()}>Make its own view</button></div>}
      </aside>
    );
  }
  return (
    <aside className="panel props">
      <div className="panel-head"><span className="eyebrow">Properties</span></div>
      <p className="muted small pad">Select an element to see it here.</p>
    </aside>
  );
}

function ElementPanel({ node, inFront }: { node: NodeDto; inFront?: boolean }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const info = useSession((s) => s.info);
  const selectedCount = useUi((s) => s.selected.length);
  const compact = usePrefs((p) => p.compactProps);
  const [filter, setFilter] = useState('');
  const [tab, setTabState] = useState<PropsTab>(() => initialPropsTab(node.type));
  const setTab = (t: PropsTab) => { rememberPropsTab(node.type, t); setTabState(t); };
  const [matchedTabs, setMatchedTabs] = useState<Set<PropsTab>>(() => new Set());
  const body = useRef<HTMLElement>(null);
  const columns = usePropsColumns(body);
  useEffect(() => { setTabState(initialPropsTab(node.type)); }, [node.id, node.type]);
  useFilter(body, filter, [node, nodes, tab]);
  // Track which tabs contain filter matches so non-active tabs highlight when searching (forum topic 296).
  useEffect(() => {
    const q = filter.trim().toLowerCase();
    if (!q || !body.current) { setMatchedTabs(new Set()); return; }
    // The same test as useFilter's: a row's label holds the text.
    const hits = new Set<PropsTab>();
    for (const pane of body.current.querySelectorAll<HTMLElement>('[data-props-tab]')) {
      const id = pane.dataset.propsTab as PropsTab;
      if ([...pane.querySelectorAll('dl dt, .dframe-row .dframe-label-text')].some((dt) => (dt.textContent ?? '').toLowerCase().includes(q))) hits.add(id);
    }
    setMatchedTabs(hits);
  }, [filter, node, nodes]);
  const cls = info?.nodeTypes.find((t) => t.type === node.type);
  const model = { nodes, relations };
  const type = typeOf(model, node.id);
  const storey = relatingOf(model, node.id, 'IfcRelContainedInSpatialStructure');
  // A module's sections asked again when what they read changed (usePropertySectionsVersion).
  usePropertySectionsVersion((s) => s.v);
  const sections = propertySections(node.type).filter((s) => !s.shows || s.shows(node));
  const modelBasic = sections.filter((s) => propsTabOf(s.id) === 'model' && !isAdvancedModelSection(s.id));
  const modelAdvanced = sections.filter((s) => propsTabOf(s.id) === 'model' && isAdvancedModelSection(s.id));
  const viewSections = sections.filter((s) => propsTabOf(s.id) === 'view');
  const dataSections = sections.filter((s) => propsTabOf(s.id) === 'data');
  const planSections = sections.filter((s) => propsTabOf(s.id) === 'plan');
  // While it is dragged up or down in a section or an elevation, its offset follows the drag (decision 454).
  const rise = useLiveRise((s) => (s.ids.includes(node.id) ? s.dz : 0));
  const level = node.editable ? elevationOf(node, storey, type, cls?.fields.map((f) => f.key) ?? []) : null;
  const elevation = level ? raisedBy(level, rise) : null;
  const TypeFields = type ? typeFieldsOf(type.type) : null;
  // Selected from a list (the project browser, a schedule, a link) though the view in front hides it (decision 498): said, not silent.
  useShownHere((s) => s.version);
  const notShown = !inFront && hiddenHere(node.id);
  const canQuickAct = !inFront && node.type !== 'LapinView' && node.type !== 'IfcProject' && node.type !== 'IfcSite' && node.type !== 'IfcBuilding';
  const dimFields = cls && cls.fields.length > 0 && node.editable && !sections.some((s) => s.replacesFields?.(node))
    ? fieldsShown(cls.fields, sections, node, sameKind(node).map((id) => nodes.get(id)).filter((n): n is NodeDto => !!n)).filter((f) => f.key !== elevation?.key)
    : [];
  // A class with a layout of its own (forum topic 571: the wall's) has its panel built from descriptor files; the others keep this one.
  const userArrangement = usePrefs((p) => p.propsUser[node.type]);
  const layout = descriptorLayout(node, sections, dimFields, userArrangement);
  const unplaced = (s: PropertySectionDef) => !layout || !layout.placed.has(s.id);
  const renderSection = (s: PropertySectionDef) => (
    <Group key={s.id} id={s.id} label={s.label}><PartBoundary part={`Properties: ${s.label}`} compact resetKey={node.id}><s.component node={node} /></PartBoundary></Group>
  );
  return (
    <aside className={`panel props props-tabbed${compact ? ' props-compact' : ''}`} aria-label="Properties" ref={body} style={columns.style} data-stacked={columns.stack ? '' : undefined} onKeyDown={panelKeys} onFocus={panelFocus}>
      <div className="props-resize" onPointerDown={startResize} title="Drag to widen the panel" />
      <div className="props-shell">
        <div className="props-main">
          <div className="props-pinned-head">
            <div className="props-head-top">
              <div className="props-head-title">
                <span className="eyebrow"><span data-i18n-ctx="class">{cls?.label ?? node.type}</span>{selectedCount > 1 ? ` · ${selectedCount} selected` : ''}</span>
                {node.editable
                  ? <Commit className="panel-title-input" value={node.name} onCommit={(name) => void execute('element.rename', { id: node.id, name })} />
                  : <span className="panel-title">{node.name}</span>}
              </div>
              {canQuickAct && (
                <div className="props-quick-actions" role="toolbar" aria-label="Quick actions">
                  <button type="button" className="icon" title="Match properties (MA)" aria-label="Match properties (MA)" onClick={() => void startCommand('MATCHPROP')}><Pipette size={14} /></button>
                  <button type="button" className="icon" title="Isolate selection" aria-label="Isolate selection" onClick={() => isolateSelection()}><Focus size={14} /></button>
                  <button type="button" className="icon" title="Select similar" aria-label="Select similar" onClick={() => selectSimilarHere()}><CopyCheck size={14} /></button>
                </div>
              )}
            </div>
            <div className="props-head-sub">
              {hasMark(node) && <ElementMarkField node={node} />}
              <label className="props-filter"><Search size={12} /><input placeholder="Filter properties" value={filter} onChange={(e) => setFilter(e.target.value)} onKeyDown={(e) => { if (e.key === 'Escape') setFilter(''); }} /></label>
            </div>
          </div>
          <div className="props-content">
            <ColumnsBar />
            {notShown && <p className="muted small pad props-not-shown" data-testid="not-shown-here"><EyeOff size={12} /> Not shown in this view: hidden by its graphics, a filter, a phase, Hide / Isolate, its range or a level put away. A click or a box here does not take it.</p>}
            {!inFront && <WhyLine node={node} />}
            {!node.editable && <p className="muted small pad">This element belongs to a module this edition does not have: it is shown and kept, not edited.</p>}
            {node.props.scriptOwned === true && <p className="muted small pad props-script-owned" data-testid="script-owned"><Code2 size={12} /> <span>Made by a script:</span> <b>{String(node.props.owner ?? '')}</b><br /><span>Its shape is changed in the script; here it moves, turns, copies and is cut like any element.</span></p>}

            {/* ── Tab 1: Model (3D) ─────────────────────────────────────────── */}
            <div data-props-tab="model" id={`props-pane-model-${node.id}`} role="tabpanel" aria-labelledby={`props-tab-model-${node.id}`} className={tab === 'model' ? 'props-pane' : 'props-pane props-pane-hidden'}>
              {node.props.scriptOwned === true && scriptValues(node).length > 0 && (
                <Group id="scriptValues" label="The script's values">
                  <dl className="fields" data-testid="script-values">{scriptValues(node).map(([k, v]) => <Fragment key={k}><dt data-no-i18n>{k}</dt><dd data-no-i18n>{v}</dd></Fragment>)}</dl>
                </Group>
              )}
              {(() => {
                // Its material, read only (an untyped element: a typed one shows its type's), and its parts' own (a script's body).
                const mats = elementMaterials(model, node);
                if (!mats || cls?.fields.some((f) => f.kind === 'material' || f.kind === 'materialRef')) return null;
                return (
                  <Group id="elementMaterial" label="Material">
                    <dl className="fields" data-testid="element-material">
                      {mats.own && <><dt>Material</dt><dd data-no-i18n>{mats.own}</dd></>}
                      {mats.parts.length > 0 && <><dt>Its parts</dt><dd data-no-i18n>{mats.parts.join(', ')}</dd></>}
                    </dl>
                    <p className="muted small pad">Change it in Manage → Materials (how it draws) or in the script (what it is made of).</p>
                  </Group>
                );
              })()}
              {layout ? <DescriptorModelTab node={node} layout={layout} sections={sections} fields={dimFields} renderSection={renderSection} /> : <>
              {modelBasic.map(renderSection)}
              {dimFields.length > 0 && (
                <Group id="dimensions" label="Dimensions" badge={`${dimFields.length}`} summary={dimFields.slice(0, 3).map((f) => `${f.label} ${typeof node.props[f.key] === 'number' ? Number((node.props[f.key] as number).toFixed(3)) : String(node.props[f.key] ?? '—')}`)}>
                  {compact
                    ? <div className="props-compact-rows">{dimFields.map((f) => <FieldRow key={f.key} node={node} field={f} compact />)}</div>
                    : <dl className="fields">{dimFields.map((f) => <FieldRow key={f.key} node={node} field={f} />)}</dl>}
                  <DimensionDiagram node={node} />
                </Group>
              )}
              {node.editable && storey && node.type !== 'IfcBuildingStorey' && (
                <Group id="placement" label="Placement" badge={storey.name} summary={[storey.name, ...(elevation ? [`${Number(elevation.absolute.toFixed(3))} m`] : [])]}>
                  <dl className="fields">
                    <dt title="Moves the selection there, with the level (Modify › Move to storey keeps it in place)">Storey</dt>
                    <dd>
                      <select className="cell" value={storey.id} onChange={(e) => void execute('element.moveToStorey', { ids: useUi.getState().selected.includes(node.id) ? useUi.getState().selected : [node.id], storeyId: e.target.value })}>
                        {storeys(model).map((st) => <option key={st.id} value={st.id}>{st.name}</option>)}
                      </select>
                    </dd>
                    <dt title="A pinned element stays where it is: it is not moved, turned, mirrored, sent to another storey nor deleted until it is unpinned. Its other fields still change">Pinned</dt>
                    <dd><input type="checkbox" data-field="pinned" checked={isPinned(node)} onChange={(e) => void setPinned(useUi.getState().selected.includes(node.id) ? useUi.getState().selected : [node.id], e.target.checked)} /></dd>
                    {(() => {
                      const targets = [
                        ...ofClass(model, 'IfcGrid').flatMap((g) => ((g.props.axes as { tag: string }[] | undefined) ?? []).map((ax) => ({
                          key: `axis:${g.id}:${ax.tag}`, label: `Axis ${ax.tag}`, target: { kind: 'axis', gridId: g.id, tag: ax.tag },
                        }))),
                        ...ofClass(model, 'LapinView').filter((v) => v.props.kind === 'plane' && v.props.free !== true).map((v) => ({
                          key: `plane:${v.id}`, label: `Ref plane · ${v.name}`, target: { kind: 'plane', id: v.id },
                        })),
                      ];
                      const lt = node.props.lockedTo as { kind?: string; gridId?: string; tag?: string; id?: string; face?: string; label?: string } | undefined;
                      // Locked to a named face (Align in 3D with Lock, decision 4150): shown as it is, None lets go of it.
                      const faceTarget = lt?.kind === 'face' && lt.id && lt.face ? { key: `face:${lt.id}:${lt.face}`, label: `${nodes.get(lt.id)?.name ?? lt.id} · ${lt.label ?? lt.face}`, target: { kind: 'face', id: lt.id, face: lt.face } } : null;
                      const all: { key: string; label: string; target: Record<string, unknown> }[] = faceTarget ? [...targets, faceTarget] : targets;
                      if (all.length === 0) return null;
                      const lockKey = lt?.kind === 'axis' && lt.gridId && lt.tag ? `axis:${lt.gridId}:${lt.tag}` : lt?.kind === 'plane' && lt.id ? `plane:${lt.id}` : faceTarget?.key ?? '';
                      const targetIds = useUi.getState().selected.includes(node.id) ? useUi.getState().selected : [node.id];
                      return (
                        <>
                          <dt title="Link this locked element to a grid axis or reference plane so it moves or stretches when that axis or plane moves">Linked to</dt>
                          <dd>
                            <select className="cell" data-field="locked-to" value={lockKey} onChange={(e) => {
                              const hit = all.find((x) => x.key === e.target.value);
                              void execute('element.lockTo', { ids: targetIds, target: hit?.target ?? null });
                            }}>
                              <option value="">None</option>
                              {all.map((x) => <option key={x.key} value={x.key}>{x.label}</option>)}
                            </select>
                          </dd>
                        </>
                      );
                    })()}
                    {elevation && <>
                      {/* A beam's offset is from its level's top, not its base (forum topic 190): said in the label. */}
                      {elevation.key === 'topOffset' && node.type === 'IfcBeam'
                        ? <dt title="The beam's top stands at the top of its level (the level's Top level, where the level above starts) plus this offset: 0 puts its top there, a negative offset lowers it. The Top elevation below follows it">Top offset (from the level above)</dt>
                        : <dt title="The level's elevation and this offset from it: the figure below follows it">Offset from level</dt>}
                      <dd><LengthCell metres={elevation.offset} onCommit={(v) => void execute('element.update', { ids: sameKind(node), attrs: { [elevation.key]: v } })} /></dd>
                      <dt title={elevation.of === 'top' ? 'The top of the element, above ±0.00: type it to move the element there' : elevation.of === 'bottom' ? 'The bottom of the element, above ±0.00: type it to move the element there' : 'The base of the element, above ±0.00: type it to move the element there'}>{elevation.of === 'top' ? 'Top elevation' : elevation.of === 'bottom' ? 'Bottom elevation' : 'Base elevation'}</dt>
                      <dd><LengthCell metres={elevation.absolute} onCommit={(v) => { if (v != null) void toElevation(node, v, cls?.fields.map((f) => f.key) ?? []); }} /></dd>
                    </>}
                  </dl>
                </Group>
              )}
              {modelAdvanced.length > 0 && (
                <Group id="modelAdvanced" label="Advanced" badge={`${modelAdvanced.length}`} defaultClosed>
                  {modelAdvanced.map(renderSection)}
                </Group>
              )}
              </>}
              {node.editable && type && (
                <Group id="typeParams" label="Type parameters" badge={type.name}>
                  <p className="muted small pad">Every element of the type has these; a change here changes them all ({relatedOf(model, type.id, 'IfcRelDefinesByType').length}).</p>
                  {/* The type's mark (forum topic 177), as its type editor has it at the top. */}
                  <div className="pad"><TypeMarkField typeId={type.id} /></div>
                  {TypeFields && <TypeFields type={type} node={node} />}
                  <ClassificationSection node={type} ids={() => [type.id]} />
                  {/* The type's IFC class (forum topic 451, Mike's point 1): its elements are written as it. */}
                  <IfcClassSection node={type} />
                  <ParamsSection node={type} ids={() => [type.id]} shadowed={new Set(((Array.isArray(node.props.params) ? node.props.params : []) as unknown as Param[]).map(paramKey))} />
                </Group>
              )}
              {node.editable && node.type !== 'IfcProject' && node.type !== 'IfcSite' && node.type !== 'IfcBuilding' && (
                <section className="sect actions">
                  <button type="button" className="btn" disabled={isPinned(node)} title={isPinned(node) ? 'Pinned: unpin it to delete it' : undefined} onClick={() => void deleteElements([node.id])}><Trash2 size={14} />Delete</button>
                </section>
              )}
            </div>

            {/* ── Tab 2: 2D / View ──────────────────────────────────────────── */}
            <div data-props-tab="view" id={`props-pane-view-${node.id}`} role="tabpanel" aria-labelledby={`props-tab-view-${node.id}`} className={tab === 'view' ? 'props-pane' : 'props-pane props-pane-hidden'}>
              {layout && <DescriptorGroups tab="view" node={node} layout={layout} sections={sections} fields={dimFields} />}
              {viewSections.filter(unplaced).map(renderSection)}
              {node.editable && hasHatchOrigin(node) && <Group id="hatchOrigin" label="Hatch origin"><HatchOriginSection node={node} /></Group>}
              {/* Graphics in the view in front (decision 718): hatch, fill and lines over the material's, for any element a view draws. */}
              {node.editable && (node.storeyId || typeof node.props.viewId === 'string') && !node.type.endsWith('Type') && node.type !== 'LapinView' && <Group id="elementGraphics" label="Graphics in view"><ElementGraphicsSection node={node} /></Group>}
              {viewSections.length === 0 && !layout?.resolved.tabs.view?.groups.length && !(node.editable && hasHatchOrigin(node)) && !(node.editable && (node.storeyId || typeof node.props.viewId === 'string') && !node.type.endsWith('Type') && node.type !== 'LapinView') && (
                <p className="muted small pad">No 2D or view overrides for this element.</p>
              )}
            </div>

            {/* ── Tab 3: Data / Info ────────────────────────────────────────── */}
            <div data-props-tab="data" id={`props-pane-data-${node.id}`} role="tabpanel" aria-labelledby={`props-tab-data-${node.id}`} className={tab === 'data' ? 'props-pane' : 'props-pane props-pane-hidden'}>
              {layout && <DescriptorGroups tab="data" node={node} layout={layout} sections={sections} fields={dimFields} />}
              {dataSections.filter(unplaced).map(renderSection)}
              {node.editable && <Group id="params" label="Parameters"><ParamsSection node={node} /></Group>}
              {/* The codes of the classification systems the project holds (docs/plan-user-extensibility.md §7.3). */}
              {node.editable && node.type !== 'IfcProject' && <Group id="classification" label="Classification"><ClassificationSection node={node} /></Group>}
              <DependenciesSection node={node} />
            </div>

            {/* ── Tab 5: IFC (forum topic 571, step 4): the same for every class ─────── */}
            <div data-props-tab="ifc" id={`props-pane-ifc-${node.id}`} role="tabpanel" aria-labelledby={`props-tab-ifc-${node.id}`} className={tab === 'ifc' ? 'props-pane' : 'props-pane props-pane-hidden'}>
              {/* Its IFC class, predefined type and object type, where its module lets them be chosen (forum topic 451, Mike's point 1). */}
              {node.editable && <IfcClassGroup node={node} />}
              <IfcPropertiesSection node={node} />
              <details className="sect advanced" open>
                <summary><ChevronRight size={12} /> <span className="eyebrow">Advanced · IFC data</span></summary>
                <dl className="fields">
                  <dt>Class</dt><dd>{node.type}{typeof node.props.predefinedType === 'string' ? ` · ${node.props.predefinedType}` : ''}</dd>
                  <dt>GlobalId</dt><dd className="mono">{node.id}</dd>
                  {type && <><dt>Type</dt><dd>{type.type} · {type.name}</dd></>}
                  {typeof node.props.objectType === 'string' && node.props.objectType && <><dt>Object type</dt><dd data-no-i18n>{node.props.objectType}</dd></>}
                  {typeof node.props.ifcBridgePart === 'string' && node.props.ifcBridgePart && <><dt>Bridge part</dt><dd data-no-i18n>{node.props.ifcBridgePart}{typeof node.props.ifcBridgePartName === 'string' && node.props.ifcBridgePartName ? ` · ${node.props.ifcBridgePartName}` : ''}</dd></>}
                  {typeof node.props.ifcBridge === 'string' && node.props.ifcBridge && <><dt>Bridge</dt><dd data-no-i18n>{node.props.ifcBridge}{typeof node.props.ifcBridgeType === 'string' && node.props.ifcBridgeType ? ` · ${node.props.ifcBridgeType}` : ''}</dd></>}
                  {storey && <><dt>Storey</dt><dd>{storey.name}</dd></>}
                  <dt>Module</dt><dd>{node.module ?? '—'}</dd>
                </dl>
              </details>
            </div>

            {/* ── Tab 4: 4D / 5D ────────────────────────────────────────────── */}
            <div data-props-tab="plan" id={`props-pane-plan-${node.id}`} role="tabpanel" aria-labelledby={`props-tab-plan-${node.id}`} className={tab === 'plan' ? 'props-pane' : 'props-pane props-pane-hidden'}>
              {layout && <DescriptorGroups tab="plan" node={node} layout={layout} sections={sections} fields={dimFields} />}
              {planSections.filter(unplaced).map(renderSection)}
              <QuantitiesSection node={node} />
              {planSections.length === 0 && (
                <p className="muted small pad">Phasing, scheduling and cost sections appear here when active for this element.</p>
              )}
            </div>
          </div>
        </div>
        <nav className="props-vtabs" role="tablist" aria-label="Property categories" aria-orientation="vertical">
          {PROPS_TABS.map((pt) => (
            <button key={pt.id} type="button" role="tab" id={`props-tab-${pt.id}-${node.id}`} aria-controls={`props-pane-${pt.id}-${node.id}`} aria-selected={tab === pt.id} data-testid={`props-tab-${pt.id}`}
              className={`props-vtab${tab === pt.id ? ' on' : ''}${matchedTabs.has(pt.id) ? ' has-match' : ''}`}
              onClick={() => setTab(pt.id)}>
              <span className="props-vtab-label">{pt.label}</span>
              {matchedTabs.has(pt.id) && <span className="props-vtab-dot" aria-hidden="true" />}
            </button>
          ))}
        </nav>
      </div>
    </aside>
  );
}
