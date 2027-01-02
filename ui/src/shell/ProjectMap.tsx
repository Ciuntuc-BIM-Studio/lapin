/**
 * The project map (docs/plan-archicad-interface.md, A4): the project's levels with their plans, sections, elevations, 3D views,
 * schedules, sheets (each with the views placed on it) and the Site as one tree, in a panel of its own that floats over the view.
 * It reads the same entities as the project browser (`browserSets`' items, `browserFind`'s placements) and sends the same
 * commands, so it is another arrangement of the one model: a double-click opens, F2 renames, a view drags onto an open sheet
 * as it does from the browser, and the "+" buttons are the browser's.
 */

import { useMemo, useRef, useState, type DragEvent } from 'react';
import { Box, ChevronDown, ChevronRight, FileText, Frame, Layers, Map as MapIcon, Plus, Scissors, Search, Square, SquareStack, Table2, X } from 'lucide-react';
import { notify, useUi } from '../app/store';
import { activeStorey, execute, useSession } from '../engine/session';
import { storeys } from '../engine/model';
import { clampFloat } from '../app/panels';
import { hasModule } from '../platform/brand';
import { browserScheduleKinds, newSchedule, useScheduleKinds } from '../modules/cost/schedules';
import { createSiteView, SITE_PURPOSES, type SitePurpose } from '../modules/core/SitePlans';
import { surfacesForStyle } from '../viewport/view3dSurfaces';
import { useSectionBox } from '../viewport/sectionBox';
import { formatLevel, useStandards } from '../engine/unitsStore';
import { SHEETABLE, VIEW_DRAG, type BrowserItem } from './browserSets';
import { newSheetPaper, onSheetTitle, placedOn } from './browserFind';
import { NameEdit, commitRename, useRenameReadOnly } from './NameEdit';
import { canRenameItem, renameTargetId } from './viewRename';
import { createScheduleOf } from './fieldSchedule';
import { cameraNow } from './ProjectBrowser';
import { currentItemId, filterMap, mapTree, type MapNode } from './mapTree';
import { setProjectMapOpen, setProjectMapRect, toggleMapFold, useProjectMap, useProjectMapShown } from './projectMapState';

const made = (r: unknown): string | null => (r as { id?: string } | null)?.id ?? null;
const win = () => ({ w: window.innerWidth, h: window.innerHeight });

const ICON: Record<string, React.ReactNode> = {
  levels: <Layers size={13} />, plan: <Square size={13} />, section: <Scissors size={13} />, elevation: <SquareStack size={13} />, plane: <Frame size={13} />,
  '3d': <Box size={13} />, schedule: <Table2 size={13} />, sheet: <FileText size={13} />, site: <MapIcon size={13} />, profile: <Square size={13} />,
};

/** Opens a view, sheet or schedule the way the project browser's row does. */
function openItem(item: BrowserItem, activeId: string | null): void {
  if (item.kind === 'plan' || item.kind === 'site') useUi.setState({ view: 'plan', storeyId: item.storeyId ?? activeId ?? '', planViewId: item.node ? item.id : null, selection: item.node ? item.id : null, selected: item.node ? [item.id] : [] });
  else if (item.kind === 'schedule') useUi.setState({ view: 'schedule', scheduleId: item.id, selection: item.id, selected: [item.id] });
  else if (item.kind === '3d') useUi.setState({ view: '3d', view3dId: item.node ? item.id : null, ...(item.node ? { selection: item.id, selected: [item.id] } : {}) });
  else if (item.kind === 'sheet') useUi.setState({ view: 'sheet', sheetId: item.id, selection: item.id, selected: [item.id] });
  else if (item.kind === 'profile') notify('Profile drawings open from the project browser.');
  else useUi.setState({ view: 'drawing', drawingViewId: item.id, selection: item.id, selected: [item.id] });
}

export function ProjectMap() {
  useStandards((s) => s.units);
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const view = useUi((s) => s.view);
  const planViewId = useUi((s) => s.planViewId);
  const drawingViewId = useUi((s) => s.drawingViewId);
  const view3dId = useUi((s) => s.view3dId);
  const sheetId = useUi((s) => s.sheetId);
  const scheduleId = useUi((s) => s.scheduleId);
  useUi((s) => s.storeyId);
  const folded = useProjectMap((s) => s.folded);
  const rect = useProjectMap((s) => s.rect);
  const open = useProjectMapShown();
  const readOnly = useRenameReadOnly();
  const [typed, setTyped] = useState('');
  const [renaming, setRenaming] = useState<string | null>(null);
  const scheduleKinds = browserScheduleKinds(useScheduleKinds(hasModule('architecture')));
  const levels = useMemo(() => storeys({ nodes, relations }).slice().reverse(), [nodes, relations]);
  const tree = useMemo(() => mapTree(nodes, levels), [nodes, levels]);
  const shown = useMemo(() => filterMap(tree, typed), [tree, typed]);
  const onSheets = useMemo(() => placedOn(nodes), [nodes]);
  const active = activeStorey();
  const current = currentItemId({ view, planViewId, drawingViewId, view3dId, sheetId, scheduleId }, active?.id ?? null, nodes);
  const searching = typed.trim() !== '';
  const win0 = useRef(rect);
  win0.current = rect;
  if (!open) return null;

  const isFolded = (key: string) => !searching && folded.includes(key);
  const drag = (kind: 'move' | 'size') => (e: React.PointerEvent) => {
    if (e.button !== 0 || (kind === 'move' && (e.target as Element).closest('button, input, select'))) return;
    e.preventDefault();
    const x0 = e.clientX, y0 = e.clientY, r0 = win0.current;
    const move = (ev: PointerEvent) => useProjectMap.setState({ rect: clampFloat(kind === 'move' ? { ...r0, x: r0.x + ev.clientX - x0, y: r0.y + ev.clientY - y0 } : { ...r0, w: r0.w + ev.clientX - x0, h: r0.h + ev.clientY - y0 }, win()) });
    const up = () => { window.removeEventListener('pointermove', move); window.removeEventListener('pointerup', up); setProjectMapRect(useProjectMap.getState().rect); };
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
  };

  const save3d = () => void execute('view.duplicate', { id: '3d' }).then(async (r) => {
    const id = made(r);
    if (!id) return;
    await execute('view.setCamera', { id, camera: cameraNow(), surfaces: surfacesForStyle(useUi.getState().visualStyle) });
    const box = useSectionBox.getState().box;
    if (box) await execute('view.setSectionBox', { id, box });
    useUi.setState({ view: '3d', view3dId: id, selection: id, selected: [id] });
    if (!readOnly) setRenaming(id);
  });

  const plus = (g: MapNode): React.ReactNode => {
    switch (g.key) {
      case 'levels': return <button type="button" className="icon mini" title="New level above" aria-label="New level above" onClick={() => void execute('storey.create', {})}><Plus size={14} /></button>;
      case 'section': return <button type="button" className="icon mini" title="Draw a section line in the plan" aria-label="Draw a section line in the plan" onClick={() => useUi.setState({ view: 'plan', tool: 'view.section' })}><Plus size={14} /></button>;
      case 'elevation': return <button type="button" className="icon mini" title="The four elevations" aria-label="The four elevations" onClick={() => void (async () => { for (const direction of ['south', 'east', 'north', 'west']) await execute('view.create', { kind: 'elevation', direction }); })()}><Plus size={14} /></button>;
      case '3d': return <button type="button" className="icon mini" title="Save the camera as a 3D view" aria-label="Save the camera as a 3D view" onClick={save3d}><Plus size={14} /></button>;
      case 'sheet': return <button type="button" className="icon mini" title="New sheet" aria-label="New sheet" onClick={() => void execute('sheet.create', { name: 'Sheet', ...newSheetPaper(useSession.getState().nodes) }).then((r) => { const n = made(r); if (n) useUi.setState({ view: 'sheet', sheetId: n, selection: n, selected: [n] }); })}><Plus size={14} /></button>;
      case 'site': return (
        <select className="mini-select" value="" title="New site plan or location plan" aria-label="New site drawing"
          onChange={(e) => { const p = e.target.value as SitePurpose; if (p) void createSiteView(p).then((id) => { const n = id ? useSession.getState().nodes.get(id) : undefined; if (id) useUi.setState({ view: 'plan', storeyId: String(n?.props.storeyId ?? active?.id ?? ''), planViewId: id, selection: id, selected: [id] }); }); }}>
          <option value="">+</option>{SITE_PURPOSES.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>);
      case 'schedule': return hasModule('architecture') ? (
        <select className="mini-select" value="" title="New schedule" onChange={(e) => { const kind = e.target.value; if (kind === 'fields') { void newSchedule('fields', {}); return; } if (kind === 'template') { useUi.setState({ dialog: 'fieldTemplates' }); return; } if (kind) void createScheduleOf(kind).then((r) => { const n = made(r); if (n) useUi.setState({ view: 'schedule', scheduleId: n, selection: n, selected: [n] }); }); }}>
          <option value="">+</option>{scheduleKinds.map((k) => <option key={k.kind} value={k.kind}>{k.label}</option>)}<option value="fields">Field schedule</option><option value="template">From template…</option>
        </select>) : null;
      default: return null;
    }
  };

  const row = (n: MapNode, depth: number): React.ReactNode => {
    const item = n.item;
    const level = n.level;
    const kids = n.children.length > 0;
    const closed = isFolded(n.key);
    const on = item ? current === item.id : !!level && active?.id === level.id;
    const pad = 12 + depth * 14;
    const canRename = level ? !readOnly : item ? canRenameItem(item, readOnly) : false;
    const title = item && onSheets.has(item.id) ? onSheetTitle(onSheets.get(item.id)!) : undefined;
    const sheetable = !!item && SHEETABLE.has(item.kind);
    const rename = (typedName: string | null) => {
      setRenaming(null);
      if (level) commitRename(level.id, level.name, typedName);
      else if (item) commitRename(renameTargetId(item) ?? item.id, item.node?.name ?? item.name, typedName);
    };
    return (
      <div key={n.key} role="treeitem" aria-expanded={kids ? !closed : undefined} aria-selected={on}>
        <span className="tree-row map-row" data-map-row={n.key} data-current={on ? 'true' : undefined}
          {...(sheetable ? { draggable: true, onDragStart: (e: DragEvent) => { e.dataTransfer.setData(VIEW_DRAG, item!.id); e.dataTransfer.effectAllowed = 'copy'; }, title: 'Drag onto an open sheet to place it there' } : {})}>
          {kids ? <button type="button" className="icon mini fold" style={{ marginInlineStart: pad - 14 }} aria-label={closed ? 'Expand' : 'Collapse'} title={closed ? 'Expand' : 'Collapse'} onClick={() => toggleMapFold(n.key)}>{closed ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button> : <span style={{ width: 14, marginInlineStart: pad - 14 }} />}
          {renaming === n.key || (item && renaming === item.id)
            ? <NameEdit value={level?.name ?? item?.node?.name ?? n.label} label="Name" onDone={rename} />
            : <button type="button" className={`tree-item map-item${on ? ' on' : ''}`} style={{ paddingInlineStart: 4 }} title={title}
                onClick={() => { if (level) useUi.setState({ storeyId: level.id, selection: level.id }); else if (item?.node) useUi.setState({ selection: item.id, selected: [item.id] }); }}
                onDoubleClick={() => { if (level) { useUi.setState({ view: 'plan', storeyId: level.id, planViewId: null, selection: level.id }); } else if (item) openItem(item, active?.id ?? null); }}
                onKeyDown={(e) => { if (e.key === 'F2' && canRename) { e.preventDefault(); setRenaming(item ? (n.placed ? item.id : n.key) : n.key); } if (e.key === 'Enter') { e.preventDefault(); e.currentTarget.dispatchEvent(new MouseEvent('dblclick', { bubbles: true })); } }}>
                <span className="map-icon">{ICON[level ? 'levels' : item?.kind ?? 'plan']}</span>{n.label}{level ? ` · ${formatLevel(Number(level.props.elevation ?? 0))}` : ''}
              </button>}
        </span>
        {kids && !closed && n.children.map((c) => row(c, depth + 1))}
      </div>
    );
  };

  return (
    <div className="side float-panel browser-side map-panel" data-testid="project-map" role="dialog" aria-label="Project map" style={{ left: rect.x, top: rect.y, width: rect.w, height: rect.h }}>
      <nav className="panel browser">
        <div className="panel-head map-head" onPointerDown={drag('move')}>
          <span className="panel-title">Project map</span>
          <button type="button" className="icon mini" title="Close" aria-label="Close" onClick={() => setProjectMapOpen(false)}><X size={14} /></button>
        </div>
        <label className="map-search"><Search size={13} /><input type="search" value={typed} placeholder="Search the project map" aria-label="Search the project map" onChange={(e) => setTyped(e.target.value)} onKeyDown={(e) => { if (e.key === 'Escape') setTyped(''); }} /></label>
        <div className="map-tree" role="tree" aria-label="Project map">
          {shown.length === 0 && <p className="muted small pad">Nothing in the project matches.</p>}
          {shown.map((g) => (
            <div key={g.key} className="tree-group" role="group" data-map-group={g.key}>
              <div className="tree-label">
                <button type="button" className="icon mini fold" aria-label={isFolded(g.key) ? 'Expand' : 'Collapse'} title={isFolded(g.key) ? 'Expand' : 'Collapse'} onClick={() => toggleMapFold(g.key)}>{isFolded(g.key) ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button>
                {ICON[g.key === 'levels' ? 'levels' : g.key]}{g.label}<span className="count">{g.count}</span>{!searching && plus(g)}
              </div>
              {!isFolded(g.key) && g.children.map((c) => row(c, 0))}
            </div>
          ))}
        </div>
      </nav>
      <div className="float-resize" role="separator" onPointerDown={drag('size')} />
    </div>
  );
}

