/**
 * The project browser: the levels; the Site (its site and location plans,
 * docs/site-plans.md); then the sets (docs/plan-views-and-joinery.md §1),
 * each with its floor plans, sections, elevations, 3D views, sheets and
 * schedules; "Other" for what no set takes. Views, sheets and levels
 * duplicate from here; "Organize…" edits the sets. No IFC tree: the model is
 * browsed by what you draw on.
 */

import { useShallow } from 'zustand/react/shallow';
import { hasModule } from '../platform/brand';
import { browserSections } from '../platform/modules';
import { openProfile } from '../modules/civil/profileStore';
import { useEffect, useMemo, useRef, useState, type DragEvent, type ReactNode } from 'react';
import { Box, Camera, FolderTree, Group, Library, Pencil, PencilRuler, ChartSpline, ChevronDown, ChevronRight, Copy, CopyPlus, FileText, ListOrdered, ListPlus, Frame, Layers, Map as MapIcon, Plus, Printer, ScanSearch, Send, Scissors, Settings2, Square, SquareStack, Table2, Trash2 } from 'lucide-react';
import { notify, useUi } from '../app/store';
import { execute, activeStorey, query, useSession } from '../engine/session';
import { browserScheduleKinds, newSchedule, useScheduleKinds } from '../modules/cost/schedules';
import { ownPlanOf, storeyPlanView } from '../viewport/storeyPlan';
import { num, storeys } from '../engine/model';
import { cameraNow, useCamera } from '../viewport/camera';
import { forgetPose, key3d, savedPose } from '../viewport/viewState3d';
import { disciplineOf, groupItems, implicitPlan, itemOf, setsOf, SHEETABLE, THREE_D, VIEW_DRAG, VIEWS_DRAG, pickRows, type BrowserItem, type BrowserSet } from './browserSets';
import { IfcTree } from './IfcTree';
import { ReferencesGroup } from './ReferencesGroup';
import { NEW_DRAFTING_VIEW_HINT, newDraftingView } from './draftingViews';
import { GroupManager } from '../modules/core/GroupManager';
import { useGroupManagerOpen } from '../modules/core/groupRows';
import { openContextMenu } from './ContextMenu';
import { toggleSection3d, useSection3d } from '../viewport/section3d';
import { showLevelIn3d } from '../viewport/storeys3dActions';
import { Catalog } from './Catalog';
import { useSectionBox } from '../viewport/sectionBox';
import { createSiteView, SITE_PURPOSES, type SitePurpose } from '../modules/core/SitePlans';
import { countOpen } from '../modules/core/cde/pdfRemarks/remarks';
import { formatLevel, useStandards } from '../engine/unitsStore';
import { openDocuments, useDocumentsDialog } from '../modules/core/documents/documents';
import { otherScales, placeAgainLabel, sheetOfView } from '../viewport/placeAtScale';
import { createScheduleOf } from './fieldSchedule';
import { useCompactTabs } from './compactTabs';
import { useLang } from '../i18n';
import { surfacesForStyle } from '../viewport/view3dSurfaces';
import { canPlace, foldsFor, newSheetPaper, onSheetTitle, placedOn, placeOnSheet, sheetLabel, unfold, useBrowserFind, viewsOnSheet } from './browserFind';
import { deleteElements } from '../engine/dependents';
import { confirmAction } from './prompts';
import { NameEdit, commitRename, useRenameReadOnly } from './NameEdit';
import { canRenameItem, renameTargetId } from './viewRename';
import { LEVELS_FOLD, levelsShown } from './levelList';
import { newSheetEntries, numberingOn, type SheetNumberingInfo } from '../modules/core/sheetNumbering';
import { openStandards } from '../modules/core/standardsTab';
import { readSegment, SEGMENT_HINT, SEGMENT_LABEL, SEGMENTS, segmentAfterKey, segmentShowsKind, segmentShowsSection, writeSegment, type Segment } from './browserSegments';
import { runSteps } from '../viewport/grips';

const TAB_KEY = 'lapin.browser.tab';

/** A level's elevation in the project's units (report #68). */
const level = (e: number) => formatLevel(e);
const COLLAPSED_KEY = 'lapin.browser.collapsed';

function loadCollapsed(): Set<string> {
  try { return new Set(JSON.parse(localStorage.getItem(COLLAPSED_KEY) ?? '[]') as string[]); } catch { return new Set(); }
}

// The camera as it is now, as a saved 3D view keeps it (viewport/camera.ts since decision 5040: the Render tab's Save 3D view takes it too).
export { cameraNow } from '../viewport/camera';

const made = (r: unknown): string | null => (r as { id?: string } | null)?.id ?? null;

/**
 * A component written in the browser's render (it reads the render's state) that keeps one identity across renders, its latest body
 * called: made anew each render, React took every row down and built it again on every change of the model (docs/plan-performance.md, S1.9).
 */
function useStable<P>(render: (p: P) => ReactNode): (p: P) => ReactNode {
  const latest = useRef(render);
  latest.current = render;
  return useMemo(() => function Stable(p: P) { return latest.current(p); }, []);
}

/** `show`: a folded browser opened over the view on one of its parts (the rail's icons): the project, its levels alone, or the IFC tree. */
export function ProjectBrowser({ show }: { show?: 'project' | 'levels' | 'ifc' } = {}) {
  useStandards((s) => s.units);
  const view = useUi((s) => s.view);
  useUi((s) => s.storeyId);
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  // The fields it shows, not the whole store: any change of it (the pointer's tool, a dialog's field) drew it again (docs/plan-performance.md, S1.9).
  const ui = useUi(useShallow((s) => ({ planViewId: s.planViewId, drawingViewId: s.drawingViewId, view3dId: s.view3dId, sheetId: s.sheetId, scheduleId: s.scheduleId, dialog: s.dialog })));
  const levels = storeys({ nodes, relations }).slice().reverse();
  const active = activeStorey();
  const [collapsed, setCollapsed] = useState<Set<string>>(loadCollapsed);
  // The row whose name is being typed in place (Rename, F2; a view just saved from the default 3D).
  const [renaming, setRenaming] = useState<string | null>(null);
  // The views picked with Ctrl/⌘ or Shift, dragged onto a sheet together (GitHub issue 235).
  const [picked, setPicked] = useState<string[]>([]);
  const readOnly = useRenameReadOnly();
  const [kept, setTab] = useState<'project' | 'ifc' | 'catalog' | 'groups'>(() => { try { const t = localStorage.getItem(TAB_KEY); return t === 'ifc' || t === 'catalog' || t === 'groups' ? t : 'project'; } catch { return 'project'; } });
  const [shown, setShown] = useState(show);
  const tab = shown === 'ifc' ? 'ifc' : shown ? 'project' : kept;
  // Manage → Group Manager, a group's properties: the Groups tab brought up (in-app report #269).
  const gmOpen = useGroupManagerOpen((s) => s.n);
  useEffect(() => { if (gmOpen > 0) pickTab('groups'); }, [gmOpen]);
  const levelsOnly = shown === 'levels';
  // The Project tab's segments (T6 part 3): a filter over the tree, All by default, remembered apart from the tab.
  const [kept_segment, setSegmentState] = useState<Segment>(() => { try { return readSegment(localStorage); } catch { return 'all'; } });
  const segment: Segment = levelsOnly ? 'all' : kept_segment;
  const pickSegment = (g: Segment) => { setSegmentState(g); try { writeSegment(localStorage, g); } catch { /* a convenience only */ } };
  const inSeg = (section: Parameters<typeof segmentShowsSection>[1]) => segmentShowsSection(segment, section);
  const pickTab = (t: 'project' | 'ifc' | 'catalog' | 'groups') => { setShown(undefined); setTab(t); try { localStorage.setItem(TAB_KEY, t); } catch { /* a convenience only */ } };
  const toggle = (id: string) => {
    const next = new Set(collapsed);
    if (next.has(id)) next.delete(id); else next.add(id);
    setCollapsed(next);
    try { localStorage.setItem(COLLAPSED_KEY, JSON.stringify([...next])); } catch { /* a convenience only */ }
  };

  // The Levels section folds like the others and, with many levels, scrolls in a list of its own (forum topic 391, decision 2274).
  const levelsFolded = collapsed.has(LEVELS_FOLD);
  const levelRows = levelsShown(levels.length, levelsFolded, levelsOnly);
  const levelsRef = useRef<HTMLDivElement>(null);
  // The active level kept in sight in a scrolling list (when it changes, or the list opens).
  const activeId = active?.id ?? null;
  useEffect(() => {
    if (!levelRows.scroll || !activeId) return;
    const list = levelsRef.current;
    const row = list?.querySelector<HTMLElement>('.tree-item.on');
    if (!list || !row) return;
    // The list is positioned (theme.css), so a row's offset is within it.
    const top = row.offsetTop, bottom = top + row.offsetHeight;
    if (top < list.scrollTop) list.scrollTop = top;
    else if (bottom > list.scrollTop + list.clientHeight) list.scrollTop = bottom - list.clientHeight;
  }, [activeId, levelRows.scroll]);

  const sets = setsOf(nodes);
  const documents = [...nodes.values()].filter((n) => n.type === 'LapinDocument').sort((a, b) => a.name.localeCompare(b.name));
  const docOpen = useDocumentsDialog((s) => s.id);
  // A level's default plan stands in until the level has a plan view of its own (made by the first drafting on it, or by hand): then that one is the level's plan, and the default is not listed beside it under the same name.
  const ownPlan = new Set(levels.filter((s) => storeyPlanView(nodes, s.id)).map((s) => s.id));
  const items: BrowserItem[] = [...levels.filter((s) => !ownPlan.has(s.id)).map(implicitPlan), THREE_D, ...[...nodes.values()].map(itemOf).filter((i): i is BrowserItem => i !== null)];
  // The site's drawings are the Site's, not the sets'.
  const siteItems = items.filter((i) => i.kind === 'site');
  const groups = groupItems(sets, items.filter((i) => i.kind !== 'site'));
  // Where each view is placed (the marker before it, forum topic 207).
  const onSheets = placedOn(nodes);

  // Find in project browser (forum topic 207): the project tab, every level of the tree that holds the row unfolded, the row
  // scrolled into the middle and lit a moment. The request is taken once, by the browser that is on the screen.
  const navRef = useRef<HTMLElement>(null);
  const tabsRef = useRef<HTMLDivElement>(null);
  const lang = useLang((s) => s.lang);
  const compactTabs = useCompactTabs(tabsRef, lang);
  const find = useBrowserFind((s) => s.n);
  const [found, setFound] = useState<string | null>(null);
  useEffect(() => {
    const id = useBrowserFind.getState().id;
    if (!id || !navRef.current?.isConnected) return;
    useBrowserFind.setState({ id: null });
    const folds = foldsFor(groups, siteItems, id);
    if (!folds) { notify('This view is not listed in the project browser.'); return; }
    setShown(undefined);
    // A view the segment hides: the whole tree again, so the row is there to light.
    const hit = items.find((i) => i.id === id);
    if (hit && !segmentShowsKind(segment, hit.kind) && !(hit.kind === 'site' && segment === 'model')) pickSegment('all');
    if (kept !== 'project') pickTab('project');
    const next = unfold(collapsed, folds);
    if (next) { setCollapsed(next); try { localStorage.setItem(COLLAPSED_KEY, JSON.stringify([...next])); } catch { /* a convenience only */ } }
    setFound(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [find]);
  useEffect(() => {
    if (!found) return;
    const row = navRef.current?.querySelector<HTMLElement>(`[data-browser-row="${CSS.escape(found)}"]`);
    row?.scrollIntoView({ block: 'center' });
    const t = window.setTimeout(() => setFound(null), 2400);
    return () => window.clearTimeout(t);
  }, [found]);

  // A plan's own view is selected too, so its properties (discipline, style, range, storeys shown, reference level) come to the panel; a level's default plan has no entity to select.
  const showPlan = (id: string, planViewId: string | null = null) => useUi.setState({ view: 'plan', storeyId: id, planViewId, selection: planViewId, selected: planViewId ? [planViewId] : [] });
  const showDrawing = (id: string) => useUi.setState({ view: 'drawing', drawingViewId: id, selection: id, selected: [id] });
  const show3d = (id: string | null) => {
    // A saved view opened goes to the camera it keeps (in-app report #342), not to where it was last orbited this session; opened
    // again while in front, it goes back there at once.
    const saved = id ? savedPose(useSession.getState().nodes.get(id)?.props.camera) : null;
    if (id && saved) {
      forgetPose(key3d(id));
      const ui = useUi.getState();
      const api = useCamera.getState().api;
      if (ui.view === '3d' && ui.view3dId === id && api) { api.setOrtho(saved.ortho); api.setTwoPoint?.(saved.twoPoint); api.orbitTo(saved.pose, false); }
    }
    useUi.setState({ view: '3d', view3dId: id, ...(id ? { selection: id, selected: [id] } : {}) });
  };
  const showSheet = (id: string) => useUi.setState({ view: 'sheet', sheetId: id, selection: id, selected: [id] });
  const showSchedule = (id: string) => useUi.setState({ view: 'schedule', scheduleId: id, selection: id, selected: [id] });
  // A view listed under its sheet (GitHub issue 234) opens as its own row does.
  const openItem = (item: BrowserItem) => {
    if (item.kind === 'plan' || item.kind === 'site') showPlan(item.storeyId ?? '', item.node ? item.id : null);
    else if (item.kind === 'schedule') showSchedule(item.id);
    else if (item.kind === 'profile') { if (typeof item.node?.props.line === 'string') openProfile(item.node.props.line); }
    else if (item.kind === '3d') show3d(item.node ? item.id : null);
    else showDrawing(item.id);
  };
  // The "+" list of schedules: Lapin's own kinds, then every module's schedule sources (an extension's too) the engine makes.
  const scheduleKinds = browserScheduleKinds(useScheduleKinds(hasModule('architecture')));
  // The tabs and panes of a deleted view are cleaned when the engine's diff arrives (applyDiff → forgetViews), so a refused delete leaves the view as it is.
  const remove = (id: string) => void execute('element.delete', { id });
  const duplicateView = (item: BrowserItem, withDetailing: boolean) => void execute('view.duplicate', { id: item.id, withDetailing }).then((r) => {
    const id = made(r);
    if (!id) return;
    if (item.kind === 'plan' || item.kind === 'site') showPlan(item.storeyId ?? active?.id ?? '', id);
    else if (item.kind === '3d') show3d(id);
    else showDrawing(id);
  });
  const duplicateSheet = (id: string) => void execute('sheet.duplicate', { id }).then((r) => { const n = made(r); if (n) showSheet(n); });
  // A schedule's copy (forum topic 121): its whole setup under „… copy”, opened.
  const duplicateSchedule = (id: string) => void execute('architecture.duplicateSchedule', { id }).then((r) => { const n = made(r); if (n) showSchedule(n); });
  // A level deleted from its row or its right-click menu (forum topic 678), asked first; the engine keeps its rule: a level with
  // elements on it stays, and says so. The level's plan views go with it; one undo step.
  const deleteLevel = async (id: string) => {
    const name = levels.find((l) => l.id === id)?.name ?? '';
    if (!(await confirmAction('Delete the level „{name}”? Its plan views go with it; a level with elements on it stays.', { name }))) return;
    await deleteElements([id]);
    if (!useSession.getState().nodes.has(id) && useUi.getState().selection === id) useUi.setState({ selection: null, selected: [] });
  };
  const duplicateLevel = (id: string, withContents: boolean) => void execute('storey.duplicate', { id, withContents }).then((r) => { const n = made(r); if (n) useUi.setState({ storeyId: n, selection: n }); });
  const save3d = (fromId: string, thenRename = false) => void execute('view.duplicate', { id: fromId }).then(async (r) => {
    const id = made(r);
    if (!id) return;
    // Its drawing on sheets as the 3D shows it (decision 1197): shaded in colour, X-ray and wireframe as lines.
    await execute('view.setCamera', { id, camera: cameraNow(), surfaces: surfacesForStyle(useUi.getState().visualStyle) });
    // The section box as it is now goes with the camera.
    const box = useSectionBox.getState().box;
    if (box) await execute('view.setSectionBox', { id, box });
    show3d(id);
    if (thenRename && !readOnly) setRenaming(id);
  });
  const updateCamera = (id: string) => void execute('view.setCamera', { id, camera: cameraNow() }).then(() => notify('The view keeps the camera as it is now.'));
  const addElevations = async (discipline: string) => {
    // One undo step for the four.
    await runSteps(['south', 'east', 'north', 'west'].map((direction) => ({ command: 'view.create', args: { kind: 'elevation', direction, discipline } })));
  };

  // The level's own plan view is on while its plan is shown with none chosen (decision 386).
  const isPlanOn = (item: BrowserItem) => view === 'plan' && active?.id === item.storeyId && (active ? (ownPlanOf(nodes, active.id, ui.planViewId) ?? `plan:${active.id}`) === item.id : false);
  // A view on a sheet: placed again at another scale beside itself there, as it is cropped (decision 547); its sheet opens.
  const placeAgainItems = (item: BrowserItem) => {
    if (!SHEETABLE.has(item.kind) || item.kind === 'schedule' || !sheetOfView(nodes, item.id)) return [];
    const current = typeof item.node?.props.scale === 'number' ? item.node.props.scale : 100;
    return otherScales(useStandards.getState().scales, current).map((scale) => ({
      label: placeAgainLabel(scale),
      onSelect: () => void execute('sheet.placeAtScale', { viewId: item.id, scale }).then((r) => {
        const sheetId = (r as { sheetId?: string } | null)?.sheetId;
        if (sheetId) showSheet(sheetId);
      }),
    }));
  };
  // A view's right-click: a section or an elevation opens, or shows in 3D (the model cut by it, its drawing on the cut; again:
  // stop); a view on a sheet is placed again there at another scale.
  // A view that can go on a sheet: Place on sheet…, or the sheet it is on opened (forum topic 207).
  const sheetItems = (item: BrowserItem) => {
    if (!canPlace(item.id, nodes)) return [];
    const on = onSheets.get(item.id);
    return on
      ? on.map((s) => ({ label: `Open sheet ${sheetLabel(s)}`, icon: <FileText size={13} />, onSelect: () => showSheet(s.id) }))
      : [{ label: 'Place on sheet…', icon: <FileText size={13} />, onSelect: () => placeOnSheet(item.id) }];
  };
  const viewMenu = (item: BrowserItem) => {
    const drawing = item.kind === 'section' || item.kind === 'elevation';
    // A saved 3D view (decision 1197): opened as the drawing sheets print, to tag its materials and see its colours.
    const asDrawing = item.kind === '3d' && !!item.node;
    const again = [...sheetItems(item), ...placeAgainItems(item)];
    const rename = canRenameItem(item, readOnly);
    // The built-in 3D has no view of its own: saved as one, it is named at once.
    const saveAs = item.kind === '3d' && !item.node && !readOnly;
    return (e: React.MouseEvent) => {
      e.preventDefault();
      const on = useSection3d.getState().viewId === item.id;
      openContextMenu(e.clientX, e.clientY, [
        ...(drawing ? [
          { label: 'Open', icon: item.kind === 'section' ? <Scissors size={13} /> : <SquareStack size={13} />, onSelect: () => showDrawing(item.id) },
          { label: 'Show in 3D', icon: <Box size={13} />, checked: on, onSelect: () => { toggleSection3d(item.id); if (!on && useUi.getState().view !== '3d') useUi.setState({ view: '3d' }); } },
        ] : []),
        ...(asDrawing ? [{ label: 'Open as drawing (tag, sheets)', icon: <SquareStack size={13} />, onSelect: () => showDrawing(item.id) }] : []),
        ...(saveAs ? [{ label: 'Save as 3D view…', icon: <Copy size={13} />, onSelect: () => save3d(item.id, true) }] : []),
        ...(rename ? [{ label: 'Rename', icon: <Pencil size={13} />, onSelect: () => setRenaming(item.id) }] : []),
        // Two ways to copy a view, named here and not as two look-alike icons on its row; a schedule has one (forum topic 121).
        ...(item.kind === 'schedule'
          ? (readOnly ? [] : [{ label: 'Duplicate the schedule (its fields, filter, order and typed cells)', icon: <Copy size={13} />, onSelect: () => duplicateSchedule(item.id) }])
          : [
            { label: 'Duplicate the view (its settings)', icon: <Copy size={13} />, onSelect: () => duplicateView(item, false) },
            ...(item.kind !== '3d' ? [{ label: 'Duplicate with detailing (dimensions, texts, line edits)', icon: <CopyPlus size={13} />, onSelect: () => duplicateView(item, true) }] : []),
          ]),
        ...again,
      ]);
    };
  };
  // A level's right-click: the 3D in front shows it alone, or with the levels below (report #29); it becomes the active level, which the 3D then follows.
  const levelMenu = (id: string) => (e: React.MouseEvent) => {
    e.preventDefault();
    openContextMenu(e.clientX, e.clientY, [
      ...(readOnly ? [] : [{ label: 'Rename', icon: <Pencil size={13} />, onSelect: () => setRenaming(id) }]),
      ...(readOnly ? [] : [{ label: 'Delete the level', icon: <Trash2 size={13} />, onSelect: () => void deleteLevel(id) }]),
      { label: 'Show only this level in 3D', icon: <Layers size={13} />, onSelect: () => void showLevelIn3d(id, 'active') },
      { label: 'Show this level and below in 3D', icon: <Layers size={13} />, onSelect: () => void showLevelIn3d(id, 'below') },
    ]);
  };
  const Row = useStable(({ item, on, open, children }: { item: BrowserItem; on: boolean; open: () => void; children?: React.ReactNode }) => (
    // The drag handle is the row, not the button: Firefox does not start a drag from a <button> (forum topic 206).
    <span className={`tree-row${found === item.id ? ' found' : ''}${picked.includes(item.id) ? ' picked' : ''}`} data-browser-row={item.id}
      {...(SHEETABLE.has(item.kind) ? { draggable: true, onDragStart: (e: DragEvent) => {
        e.dataTransfer.setData(VIEW_DRAG, item.id);
        // A row among the picked ones takes them all along; any other row goes alone and the picking is dropped.
        if (picked.length > 1 && picked.includes(item.id)) e.dataTransfer.setData(VIEWS_DRAG, JSON.stringify(picked));
        else if (picked.length) setPicked([]);
        e.dataTransfer.effectAllowed = 'copy';
      }, title: 'Drag onto an open sheet to place it there; Ctrl-click or Shift-click picks several to drag together' } : {})}>
      {renaming === item.id && renameTargetId(item)
        // A sheet's number stays: only its name is typed; a level's own plan is renamed through its level.
        ? <NameEdit value={item.node?.name ?? item.name} label="Name" onDone={(typed) => { setRenaming(null); commitRename(renameTargetId(item) ?? item.id, item.node?.name ?? item.name, typed); }} />
        : <button type="button" className={`tree-item${on ? ' on' : ''}`} onContextMenu={viewMenu(item)}
            onClick={(e) => {
              if (SHEETABLE.has(item.kind) && (e.ctrlKey || e.metaKey || e.shiftKey)) {
                const order = [...(navRef.current?.querySelectorAll<HTMLElement>('[data-browser-row][draggable="true"]') ?? [])].map((el) => el.dataset.browserRow ?? '');
                setPicked((p) => pickRows(p, order, item.id, { toggle: e.ctrlKey || e.metaKey, range: e.shiftKey }));
                return;
              }
              if (picked.length) setPicked([]);
              open();
            }}
            onKeyDown={(e) => { if (e.key === 'F2' && canRenameItem(item, readOnly)) { e.preventDefault(); setRenaming(item.id); } }}>
            {/* On a sheet: Revit's small square before the name, the sheets in its tooltip (forum topic 207). */}
            {onSheets.has(item.id) && <span className="on-sheet-mark" data-testid="on-sheet-mark" title={onSheetTitle(onSheets.get(item.id)!)} aria-label={onSheetTitle(onSheets.get(item.id)!)} />}
            {item.kind === 'sheet' ? `${String(item.node?.props.number ?? '')} · ${item.name}` : item.name}
          </button>}
      {item.kind === 'sheet' && countOpen(nodes, item.id) > 0 && <span className="count remarks" title="Remarks read from PDFs, still open" data-testid="sheet-remark-count">{countOpen(nodes, item.id)}</span>}
      {children}
      {item.node && <button type="button" className="icon mini" title={item.kind === 'sheet' ? 'Delete the sheet' : item.kind === 'schedule' ? 'Delete the schedule' : 'Delete the view'} aria-label={item.kind === 'sheet' ? 'Delete the sheet' : item.kind === 'schedule' ? 'Delete the schedule' : 'Delete the view'} onClick={() => remove(item.id)}><Trash2 size={13} /></button>}
    </span>
  ));
  const Dup = useStable(({ item }: { item: BrowserItem }) => (
    <>
      <button type="button" className="icon mini" title="Duplicate the view (its settings)" aria-label="Duplicate the view (its settings)" onClick={() => duplicateView(item, false)}><Copy size={13} /></button>
    </>
  ));

  const Kind = useStable(({ id, icon, label, list, plus, children }: { id: string; icon: React.ReactNode; label: string; list: BrowserItem[]; plus?: React.ReactNode; children: (item: BrowserItem) => React.ReactNode }) => {
    const closed = collapsed.has(id);
    return (
      <div className="tree-group">
        <div className="tree-label">
          <button type="button" className="icon mini fold" title={closed ? 'Expand' : 'Collapse'} aria-label={closed ? 'Expand' : 'Collapse'} onClick={() => toggle(id)}>{closed ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button>
          {icon}{label}<span className="count">{list.length}</span>{plus}
        </div>
        {!closed && list.map((item) => <span key={item.id}>{children(item)}</span>)}
      </div>
    );
  });

  const SetGroup = useStable(({ set, list }: { set: BrowserSet | null; list: BrowserItem[] }) => {
    const id = set?.id ?? 'other';
    const closed = collapsed.has('set:' + id);
    const discipline = disciplineOf(set);
    // A callout's detail views (forum topic 107) are listed under Details, not with the plans or sections they are cut from.
    const isDetail = (i: BrowserItem) => !!i.node?.props.calloutOf;
    const of = (kind: BrowserItem['kind']) => list.filter((i) => i.kind === kind && !isDetail(i));
    const details = list.filter(isDetail);
    return (
      <div className={`tree-set${closed ? ' closed' : ''}`}>
        <div className="tree-label set">
          <button type="button" className="icon mini fold" title={closed ? 'Expand' : 'Collapse'} aria-label={closed ? 'Expand' : 'Collapse'} onClick={() => toggle('set:' + id)}>{closed ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button>
          <span className="set-name">{set?.name ?? 'Other'}</span><span className="count">{list.filter((i) => segmentShowsKind(segment, i.kind)).length}</span>
        </div>
        {!closed && <>
          {segmentShowsKind(segment, 'plan') && <Kind id={`${id}:plans`} icon={<Square size={13} />} label="Floor plans" list={of('plan')}
            plus={set && levels.length > 0 && <button type="button" className="icon mini" title="A foundation plan: choose its level" aria-label="A foundation plan: choose its level" data-new-plan-level
              onClick={(e) => {
                // The plan's level is fixed when it is made (forum topic 208), so the "+" asks for it instead of taking the active one.
                const r = e.currentTarget.getBoundingClientRect();
                openContextMenu(r.left, r.bottom, levels.map((s) => ({
                  label: `${s.name} · ${level(num(s, 'elevation'))}${active?.id === s.id ? ' (active)' : ''}`,
                  icon: <Square size={13} />,
                  onSelect: () => void execute('view.create', { kind: 'plan', storeyId: s.id, foundation: true, name: `${s.name} – foundations`, discipline }).then((res) => { const n = made(res); if (n) showPlan(s.id, n); }),
                })));
              }}><Plus size={14} /></button>}>
            {(item) => <Row item={item} on={isPlanOn(item)} open={() => showPlan(item.storeyId ?? '', item.node ? item.id : null)}><Dup item={item} /></Row>}
          </Kind>}
          {segmentShowsKind(segment, 'section') && <Kind id={`${id}:sections`} icon={<Scissors size={13} />} label="Sections" list={of('section')}
            plus={set && <button type="button" className="icon mini" title="Draw a section line in the plan" aria-label="Draw a section line in the plan" onClick={() => useUi.setState({ view: 'plan', tool: 'view.section' })}><Plus size={14} /></button>}>
            {(item) => <Row item={item} on={view === 'drawing' && ui.drawingViewId === item.id} open={() => showDrawing(item.id)}><Dup item={item} /></Row>}
          </Kind>}
          {segmentShowsKind(segment, 'elevation') && <Kind id={`${id}:elevations`} icon={<SquareStack size={13} />} label="Elevations" list={of('elevation')}
            plus={set && of('elevation').length === 0 && <button type="button" className="icon mini" title="The four elevations" aria-label="The four elevations" onClick={() => void addElevations(discipline)}><Plus size={14} /></button>}>
            {(item) => <Row item={item} on={view === 'drawing' && ui.drawingViewId === item.id} open={() => showDrawing(item.id)}><Dup item={item} /></Row>}
          </Kind>}
          {details.length > 0 && segmentShowsKind(segment, 'plan') && (
            <Kind id={`${id}:details`} icon={<ScanSearch size={13} />} label="Details" list={details}>
              {(item) => item.kind === 'plan'
                ? <Row item={item} on={isPlanOn(item)} open={() => showPlan(item.storeyId ?? '', item.id)}><Dup item={item} /></Row>
                : <Row item={item} on={view === 'drawing' && ui.drawingViewId === item.id} open={() => showDrawing(item.id)}><Dup item={item} /></Row>}
            </Kind>
          )}
          {/* Drafting views (forum topic 548, decision 3874): drawings of their own, apart from every level; references are under References. */}
          {segmentShowsKind(segment, 'drafting') && (set || of('drafting').length > 0) && <Kind id={`${id}:drafting`} icon={<PencilRuler size={13} />} label="Drafting views" list={of('drafting')}
            plus={set && <button type="button" className="icon mini" data-new-drafting-view title={NEW_DRAFTING_VIEW_HINT} aria-label={NEW_DRAFTING_VIEW_HINT} onClick={() => void newDraftingView(discipline)}><Plus size={14} /></button>}>
            {(item) => <Row item={item} on={view === 'drawing' && ui.drawingViewId === item.id} open={() => showDrawing(item.id)}><Dup item={item} /></Row>}
          </Kind>}
          {of('plane').length > 0 && segmentShowsKind(segment, 'plane') && (
            <Kind id={`${id}:planes`} icon={<Frame size={13} />} label="Reference planes" list={of('plane')}>
              {(item) => <Row item={item} on={view === 'drawing' && ui.drawingViewId === item.id} open={() => showDrawing(item.id)} />}
            </Kind>
          )}
          {segmentShowsKind(segment, '3d') && <Kind id={`${id}:3d`} icon={<Box size={13} />} label="3D views" list={of('3d')}>
            {(item) => (
              <Row item={item} on={view === '3d' && (ui.view3dId ?? '3d') === item.id} open={() => show3d(item.node ? item.id : null)}>
                <button type="button" className="icon mini" title="Save the camera as a 3D view" aria-label="Save the camera as a 3D view" onClick={() => save3d(item.id)}><Copy size={13} /></button>
                {item.node && <button type="button" className="icon mini" title="Keep the camera as it is now" aria-label="Keep the camera as it is now" onClick={() => updateCamera(item.id)}><Camera size={13} /></button>}
              </Row>
            )}
          </Kind>}
          {segmentShowsKind(segment, 'sheet') && <Kind id={`${id}:sheets`} icon={<FileText size={13} />} label="Sheets" list={of('sheet')}
            plus={set && <>
              <button type="button" className="icon mini" title="New sheet" aria-label="New sheet" onClick={() => void execute('sheet.create', { name: 'Sheet', ...newSheetPaper(useSession.getState().nodes), discipline }).then((r) => { const n = made(r); if (n) showSheet(n); })}><Plus size={14} /></button>
              {/* With sheet numbering on (in-app report #289): a sheet of a kind, each kind with the number it would take. */}
              {numberingOn(nodes) && <button type="button" className="icon mini" title="New sheet of a kind" aria-label="New sheet of a kind" data-new-sheet-kind
                onClick={(e) => {
                  const r = e.currentTarget.getBoundingClientRect();
                  void query<SheetNumberingInfo>('sheetNumbering.get', { discipline }).then((info) => {
                    if (!info) return;
                    openContextMenu(r.left, r.bottom, [
                      ...newSheetEntries(info).map((k) => ({
                        label: k.label, hint: k.number ?? undefined, icon: <FileText size={13} />,
                        onSelect: () => void execute('sheet.create', { name: 'Sheet', ...newSheetPaper(useSession.getState().nodes), discipline, drawingType: k.id }).then((res) => { const n = made(res); if (n) showSheet(n); }),
                      })),
                      { label: 'Sheet numbering…', icon: <ListOrdered size={13} />, onSelect: () => openStandards('sheets') },
                    ]);
                  });
                }}><ChevronDown size={12} /></button>}
            </>}>
            {(item) => {
              // The views placed on the sheet, folded under it (GitHub issue 234): the sheet's row has a chevron for them.
              const placed = item.node ? viewsOnSheet(item.node, (vid) => items.find((i) => i.id === vid)?.name ?? null) : [];
              const key = `sheetviews:${item.id}`;
              const opened = collapsed.has(key);
              return (
                <>
                  <Row item={item} on={view === 'sheet' && ui.sheetId === item.id} open={() => showSheet(item.id)}>
                    {placed.length > 0 && <button type="button" className="icon mini" data-sheet-views-toggle={item.id} title={opened ? 'Hide the views on this sheet' : 'Show the views on this sheet'} aria-label={opened ? 'Hide the views on this sheet' : 'Show the views on this sheet'} onClick={() => toggle(key)}>{opened ? <ChevronDown size={12} /> : <ChevronRight size={12} />}</button>}
                    <button type="button" className="icon mini" title="Duplicate the sheet (paper, title block and what is drawn on it, without its views)" aria-label="Duplicate the sheet (paper, title block and what is drawn on it, without its views)" onClick={() => duplicateSheet(item.id)}><Copy size={13} /></button>
                  </Row>
                  {opened && placed.map((p) => {
                    const target = items.find((i) => i.id === p.id);
                    return <span key={p.id} className="tree-row"><button type="button" className="tree-item sub" data-sheet-view={p.id} onClick={() => target && openItem(target)}>{p.name}</button></span>;
                  })}
                </>
              );
            }}
          </Kind>}
          {/* Schedules are the Architecture module's views (a product without it has none). */}
          {hasModule('architecture') && segmentShowsKind(segment, 'schedule') && <Kind id={`${id}:schedules`} icon={<Table2 size={13} />} label="Schedules" list={of('schedule')}
            plus={set && (
              <select className="mini-select" value="" title="New schedule" onChange={(e) => { const kind = e.target.value; if (kind === 'fields') { void newSchedule('fields', set ? { discipline } : {}); return; } if (kind === 'template') { useUi.setState({ dialog: 'fieldTemplates' }); return; } if (kind) void createScheduleOf(kind, undefined, set ? discipline : undefined).then((r) => { const n = made(r); if (n) showSchedule(n); }); }}>
                <option value="">+</option>{scheduleKinds.map((k) => <option key={k.kind} value={k.kind}>{k.label}</option>)}<option value="fields">Field schedule</option><option value="template">From template…</option>
              </select>
            )}>
            {(item) => (
              <Row item={item} on={view === 'schedule' && ui.scheduleId === item.id} open={() => showSchedule(item.id)}>
                {!readOnly && <button type="button" className="icon mini" data-testid="duplicate-schedule" title="Duplicate the schedule (its fields, filter, order and typed cells)" aria-label="Duplicate the schedule (its fields, filter, order and typed cells)" onClick={() => duplicateSchedule(item.id)}><Copy size={13} /></button>}
              </Row>
            )}
          </Kind>}
          {/* Profile drawings are the Civil module's: the long profile or cross sections of a line, placed on a sheet. */}
          {hasModule('civil') && of('profile').length > 0 && segmentShowsKind(segment, 'profile') && <Kind id={`${id}:profiles`} icon={<ChartSpline size={13} />} label="Profile drawings" list={of('profile')}>
            {(item) => <Row item={item} on={false} open={() => { if (typeof item.node?.props.line === 'string') openProfile(item.node.props.line); }} />}
          </Kind>}
        </>}
      </div>
    );
  });

  return (
    <nav ref={navRef} className="panel browser" aria-label="Project browser">
      {/* The project's name is in the window's title (forum topic 257); the head is the tab row, with the sets' settings at its end. */}
      {/* The tab row and the segments stay on top while the tree scrolls (in-app idea #292). */}
      <div className="browser-pinned" data-testid="browser-pinned">
      <div className="panel-head browser-head">
        <div className={`browser-tabs${compactTabs ? ' compact' : ''}`} role="tablist" ref={tabsRef}>
          {([
            ['project', 'Project', <FolderTree key="i" size={14} />, 'Project'],
            ['ifc', 'IFC', <Box key="i" size={14} />, 'IFC'],
            ['catalog', 'Library', <Library key="i" size={14} />, 'Library'],
            ['groups', 'Groups', <Group key="i" size={14} />, 'Group Manager: the groups and linked files, shown, grey or invisible'],
          ] as const).map(([id, label, icon, tip]) => (
            <button key={id} type="button" role="tab" className={`browser-tab${tab === id ? ' on' : ''}`} aria-selected={tab === id} data-tab={id === 'catalog' || id === 'groups' ? id : undefined}
              title={compactTabs || id === 'groups' ? tip : undefined} aria-label={compactTabs ? label : undefined} onClick={() => pickTab(id)}>
              {compactTabs ? icon : label}
            </button>
          ))}
        </div>
        <button type="button" className="icon mini" title="Organize the browser (sets)" aria-label="Organize the browser (sets)" onClick={() => useUi.setState({ dialog: 'browserSets' })}><Settings2 size={14} /></button>
      </div>
        {tab === 'project' && !levelsOnly && <SegmentBar value={segment} onPick={pickSegment} />}
      </div>
      {tab === 'ifc' && <IfcTree />}
      {tab === 'catalog' && <Catalog />}
      {tab === 'groups' && <GroupManager />}
      {tab === 'project' && inSeg('levels') && <div className="tree-group" data-testid="browser-levels">
        <div className="tree-label">
          {!levelsOnly && <button type="button" className="icon mini fold" title={levelsFolded ? 'Expand' : 'Collapse'} aria-label={levelsFolded ? 'Expand' : 'Collapse'} aria-expanded={!levelsFolded} onClick={() => toggle(LEVELS_FOLD)}>{levelsFolded ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button>}
          <Layers size={13} />Levels<span className="count">{levels.length}</span>
          <button type="button" className="icon mini" title="New level above" aria-label="New level above" onClick={() => void execute('storey.create', {})}><Plus size={14} /></button>
          <button type="button" className="icon mini" title="New levels… (several at once, from their heights)" aria-label="New levels… (several at once, from their heights)" data-new-levels-open onClick={() => useUi.setState({ dialog: 'newLevels' })}><ListPlus size={14} /></button>
          <button type="button" className="icon mini" title="Levels… (names, heights and plan ranges of every level in one table)" aria-label="Levels… (names, heights and plan ranges of every level in one table)" data-levels-open onClick={() => useUi.setState({ dialog: 'levels' })}><ListOrdered size={14} /></button>
        </div>
        {levelRows.rows && <div className={levelRows.scroll ? 'tree-scroll levels-list' : undefined} ref={levelsRef}>{levels.map((s) => (
          <span key={s.id} className="tree-row">
            {renaming === s.id
              ? <NameEdit value={s.name} label="Name" onDone={(typed) => { setRenaming(null); commitRename(s.id, s.name, typed); }} />
              : <button type="button" className={`tree-item${active?.id === s.id ? ' on' : ''}`} onClick={() => useUi.setState({ storeyId: s.id, selection: s.id })} onContextMenu={levelMenu(s.id)}
                  onKeyDown={(e) => {
                    if (e.key === 'F2' && !readOnly) { e.preventDefault(); setRenaming(s.id); }
                    else if (e.key === 'Delete' && !readOnly) { e.preventDefault(); void deleteLevel(s.id); }
                  }}>
                {s.name} · {level(num(s, 'elevation'))}
              </button>}
            <button type="button" className="icon mini" title="Duplicate the level with everything on it (Alt: an empty level)" aria-label="Duplicate the level with everything on it (Alt: an empty level)" onClick={(e) => duplicateLevel(s.id, !e.altKey)}><Copy size={13} /></button>
            {!readOnly && <button type="button" className="icon mini" title="Delete the level" aria-label="Delete the level" data-level-delete={s.id} onClick={() => void deleteLevel(s.id)}><Trash2 size={13} /></button>}
          </span>
        ))}</div>}
      </div>}
      {tab === 'project' && !levelsOnly && inSeg('site') && (
        <div className="tree-group" data-testid="browser-site">
          <div className="tree-label">
            <button type="button" className="icon mini fold" title={collapsed.has('site') ? 'Expand' : 'Collapse'} aria-label={collapsed.has('site') ? 'Expand' : 'Collapse'} onClick={() => toggle('site')}>{collapsed.has('site') ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button>
            <MapIcon size={13} />Site<span className="count">{siteItems.length}</span>
            <select className="mini-select" value="" title="New site plan or location plan" aria-label="New site drawing"
              onChange={(e) => { const p = e.target.value as SitePurpose; if (p) void createSiteView(p).then((id) => { const n = id ? nodes.get(id) ?? useSession.getState().nodes.get(id) : undefined; if (id) showPlan(String(n?.props.storeyId ?? active?.id ?? ''), id); }); }}>
              <option value="">+</option>
              {SITE_PURPOSES.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
            </select>
          </div>
          {!collapsed.has('site') && siteItems.map((item) => (
            <span key={item.id}><Row item={item} on={isPlanOn(item)} open={() => showPlan(item.storeyId ?? '', item.id)}><Dup item={item} /></Row></span>
          ))}
          {!collapsed.has('site') && siteItems.length === 0 && <p className="muted small pad">No site drawings yet: + makes a site plan or a location plan.</p>}
        </div>
      )}
      {tab === 'project' && !levelsOnly && inSeg('sets') && groups.map((g) => <SetGroup key={g.set?.id ?? 'other'} set={g.set} list={g.items} />)}
      {/* The references (forum topic 270): drawings kept apart from the views, each plan showing them as it says. */}
      {tab === 'project' && !levelsOnly && inSeg('references') && <ReferencesGroup folded={collapsed.has('references')} toggle={() => toggle('references')} />}
      {/* The written documents (docs/plan-documents.md), after the sets' sheets: a click opens Manage → Documents… on one. */}
      {tab === 'project' && !levelsOnly && inSeg('documents') && (
        <div className="tree-group" data-testid="browser-documents">
          <div className="tree-label">
            <button type="button" className="icon mini fold" title={collapsed.has('documents') ? 'Expand' : 'Collapse'} aria-label={collapsed.has('documents') ? 'Expand' : 'Collapse'} onClick={() => toggle('documents')}>{collapsed.has('documents') ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button>
            <FileText size={13} />Documents<span className="count">{documents.length}</span>
            <button type="button" className="icon mini" title="New document from a template" aria-label="New document from a template" onClick={() => openDocuments(null)}><Plus size={14} /></button>
          </div>
          {!collapsed.has('documents') && documents.map((d) => (
            <span key={d.id} className="tree-row">
              <button type="button" className={`tree-item${ui.dialog === 'documents' && docOpen === d.id ? ' on' : ''}`} data-no-i18n="" title="Open in Documents" onClick={() => openDocuments(d.id)}>{d.name}</button>
            </span>
          ))}
        </div>
      )}
      {/* The modules' own groups (the ideation boards), with the documents in Other. */}
      {tab === 'project' && !levelsOnly && inSeg('documents') && browserSections().map((Section, i) => <Section key={i} />)}
      {tab === 'project' && !levelsOnly && inSeg('publish') && (
        <div className="tree-group browser-publish" data-testid="browser-publish">
          <div className="tree-label"><Printer size={13} />Publish</div>
          <p className="muted small pad">Print the sheets and views, or send the project out as an issue.</p>
          <div className="browser-publish-actions">
            <button type="button" className="browser-publish-btn" onClick={() => useUi.setState({ dialog: 'publish' })}><Printer size={13} />Publish…</button>
            <button type="button" className="browser-publish-btn" onClick={() => useUi.setState({ dialog: 'cdeIssue' })}><Send size={13} />Issue…</button>
          </div>
        </div>
      )}
    </nav>
  );
}

/** Model | Views | Layouts | Publish | Other, and All: a radio group with the arrow keys (one stop in the tab order). */
function SegmentBar({ value, onPick }: { value: Segment; onPick: (s: Segment) => void }) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  return (
    <div className="browser-segments" role="radiogroup" aria-label="Show in the project browser" data-testid="browser-segments">
      {SEGMENTS.map((g) => (
        <button key={g} type="button" role="radio" aria-checked={value === g} tabIndex={value === g ? 0 : -1} data-segment={g}
          ref={(el) => { refs.current[g] = el; }} className={`browser-segment${value === g ? ' on' : ''}`} title={SEGMENT_HINT[g]}
          onClick={() => onPick(g)}
          onKeyDown={(e) => { const to = segmentAfterKey(value, e.key); if (!to) return; e.preventDefault(); onPick(to); refs.current[to]?.focus(); }}>
          {SEGMENT_LABEL[g]}
        </button>
      ))}
    </div>
  );
}
