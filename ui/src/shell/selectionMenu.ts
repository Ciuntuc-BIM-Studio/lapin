/**
 * What a right-click on a plan, a drawing or the 3D view offers for the selection: group it, or let a group go, open
 * it, take members out (a tester's report, #98: an imported DXF's lines put together to move them as one); and copy
 * it to other storeys, or move it to another (their dialogs); offset an outline's every edge (Offset outline…, decision 609).
 */

import { notify, useUi } from '../app/store';
import { execute, useSession } from '../engine/session';
import { copyable } from '../modules/core/CopyToStoreysDialog';
import { drawableElement } from '../modules/core/shopDrawing';
import { openElementViews } from '../modules/core/elementViews';
import { editSelectedGroup, groupSelection, removeFromGroup, ungroupSelection } from '../modules/core/groupTools';
import { GROUP, groupKindOf, groupOf, membersOf } from '../platform/groups';
import { allTools, similarFor, typeEditorOf } from '../platform/modules';
import { openTypeDialog } from './typeToEdit';
import { phrase } from './prompts';
import { askLength } from './AskBox';
import { hasModule } from '../platform/brand';
import { typeOf } from '../engine/model';
import { hiddenHere, useShownHere } from '../viewport/cad/shown';
import { describeSelection, previousSelections, reselect } from './selectionHistory';
import { criteriaOf, defaultKeys, similarIds, type SimilarKey } from './similar';
import { hideSelection, isolateSelection, resetTemporary, temporaryOn, useTemporary } from '../viewport/temporary';
import { useScope } from '../platform/scope';
import type { MenuItem } from './ContextMenu';
import type { NodeDto, RelationDto } from '../engine/protocol';
import { bindingText, runCommand } from '../app/commands';
import { modifyCommandItems } from './modifyMenu';
import { registerSelectionProvider, menuItems, type CommandGroupId, type SelectionProvider } from './selectionCommands';
import { createElement } from 'react';
import { Pin, PinOff, Trash2 } from 'lucide-react';
import { offsetMenuItems } from '../viewport/outlineOffset';
import { SCALE_IMAGE_TOOL, scalableTrace, startScaleImage } from '../modules/drafting/scaleImage';
import { ALIGN_IMAGE_TOOL, startAlignImage } from '../modules/drafting/alignImage';
import { shapeOpItems } from '../modules/drafting/shapeBooleans';
import { explodeOffered, savePartOffered } from '../modules/studio/savePartModel';
import { optionable, ownOptions, useOptionSets } from '../modules/options/model';
import { letLabelsMove, placedByHand } from '../modules/drafting/labelsByHand';
import { ownerOfPick } from '../app/selectFilter';
import { setPinned } from '../modules/core/pinTools';
import { alongHost } from '../platform/hostTargets';

/** Group, Ungroup, Edit group, Remove from group: those that apply to the selection. */
export function groupItems(): MenuItem[] {
  const { selected } = useUi.getState();
  if (!selected.length) return [];
  const nodes = useSession.getState().nodes;
  const groups = selected.filter((id) => nodes.get(id)?.type === GROUP);
  const items: MenuItem[] = [];
  // A lone group is grouped already; anything else (elements, several groups merged) can be.
  if (!(groups.length === 1 && selected.length === 1)) items.push({ label: 'Create group', onSelect: () => void groupSelection() });
  if (groups.length) {
    // A module's kind of group (a shell's, decision 3811): its own edit mode first, Ungroup under its own name.
    const kind = groups.length === 1 ? groupKindOf(nodes.get(groups[0])) : undefined;
    const node = groups.length === 1 ? nodes.get(groups[0]) : undefined;
    if (kind && node) items.push({ label: kind.openLabel, onSelect: () => kind.open(node) });
    items.push({ label: kind?.ungroupLabel ?? 'Ungroup', onSelect: () => void ungroupSelection() });
    if (kind?.remove && node) { const remove = kind.remove; items.push({ label: remove.label, onSelect: () => void remove.run(node) }); }
    if (groups.length === 1) items.push({ label: 'Edit group', onSelect: editSelectedGroup });
  }
  if (useScope.getState().scope && selected.some((id) => groupOf(id))) items.push({ label: 'Remove from group', onSelect: () => void removeFromGroup() });
  return items;
}

/** Whether an element is in the view in front: not hidden by it, and in a plan on its storey (when the view cannot tell). */
function inFrontView(n: { id: string; storeyId: string | null }): boolean {
  const ui = useUi.getState();
  if (hiddenHere(n.id)) return false;
  if (!useShownHere.getState().hides && ui.view === 'plan' && ui.storeyId) return n.storeyId === ui.storeyId;
  return true;
}

function chooseAll(ids: string[]): void {
  if (!ids.length) return;
  useUi.setState({ selected: ids, selection: ids[ids.length - 1] ?? null });
}

/** What Select similar matches the selection by, when it can: all of one class, each editable (else null). */
function similarBasis(): { model: { nodes: Map<string, NodeDto>; relations: Map<string, RelationDto> }; ids: string[] } | null {
  const { selected } = useUi.getState();
  const { nodes, relations } = useSession.getState();
  const ids = selected.filter((id) => nodes.has(id));
  if (!ids.length || ids.some((id) => !nodes.get(id)?.editable)) return null;
  if (ids.some((id) => nodes.get(id)!.type !== nodes.get(ids[0])!.type)) return null;
  return { model: { nodes, relations }, ids };
}

/**
 * Select similar in this view (forum topics 73 and 250; its keys, Ctrl+Shift+A by default): the elements of the selection's
 * class and type the view in front shows. Said when the selection has nothing to match.
 */
export function selectSimilarHere(): void {
  const b = similarBasis();
  if (!b) { notify('Select an element first: Select similar takes the others of its class and type.'); return; }
  chooseAll(similarIds(b.model, b.ids, defaultKeys(b.model, b.ids), inFrontView));
}

/**
 * Create similar (CS) on what was right-clicked (in-app report #235, decision 1196): the tool that makes it, set up like it, for a
 * wall, a door, a drafted polyline, spline, line, circle, hatch, a text… whatever a module has a Create similar for.
 */
export function createSimilarItems(): MenuItem[] {
  const { selected } = useUi.getState();
  if (selected.length !== 1) return [];
  const node = useSession.getState().nodes.get(selected[0]);
  const run = node ? similarFor(node) : null;
  return run ? [{ label: 'Create similar', shortcut: 'CS', onSelect: run }] : [];
}

/** Select similar (the same class and type) in this view or in the whole project, and "Select all with the same…" a thing the selection is told by (forum topic 73); its class alone among them (forum topic 250). */
export function similarItems(): MenuItem[] {
  const b = similarBasis();
  if (!b) return [];
  const { model, ids } = b;
  const keys = defaultKeys(model, ids);
  const keysText = bindingText('app.selectSimilar');
  const items: MenuItem[] = [
    { label: 'Select similar in this view', shortcut: keysText || undefined, onSelect: () => chooseAll(similarIds(model, ids, keys, inFrontView)) },
    { label: 'Select similar in the whole project', onSelect: () => chooseAll(similarIds(model, ids, keys)) },
  ];
  // What the clicked element is told apart by: one entry for each, matched in the project (one element selected); first its
  // class whatever the type (all the walls), in this view.
  const cls = model.nodes.get(ids[0])!.type;
  const sub: MenuItem[] = [{ label: 'Same class, in this view', hint: cls, raw: false, onSelect: () => chooseAll(similarIds(model, ids, [], inFrontView)) }];
  if (ids.length === 1) {
    sub.push(...criteriaOf(model, ids[0]).map((c) => ({
      label: c.label, hint: c.value, raw: false,
      onSelect: () => chooseAll(similarIds(model, ids, [c.key as SimilarKey])),
    })));
  }
  items.push({ label: 'Select all with the same…', submenu: sub, onSelect: () => undefined });
  return items;
}

/**
 * "Edit sketch" on a floor, a floor opening or a ceiling (forum topic 97, stage 3): its outline opened as a sketch, when the
 * product has Studio's Edit sketch.
 */
const isTrench = (n: { props: Record<string, unknown> }) => n.props.predefinedType === 'TRENCH';

export function editSketchItems(): MenuItem[] {
  const { selected } = useUi.getState();
  if (selected.length !== 1) return [];
  const n = useSession.getState().nodes.get(selected[0]);
  const outline = !!n && !n.props.reference && Array.isArray(n.props.contour) && (n.type === 'IfcSlab' || n.type === 'LapinCeiling' || (n.type === 'IfcOpeningElement' && !n.props.stairId)
    || (n.type === 'IfcSpace' && n.props.auto === false) || (n.type === 'IfcEarthworksCut' && !isTrench(n)) || n.type === 'LapinHardscape');
  // A stair (users asked for Revit's stair by sketch, 19.11.2026): its sketch on a board of its own, when the product has Studio.
  const stair = !!n && n.type === 'IfcStair' && !n.props.reference && hasModule('studio');
  const tool = outline ? allTools().find((t) => t.id === 'studio.editSketch') : stair ? allTools().find((t) => t.id === 'architecture.editStairSketch') : undefined;
  return tool?.run ? [{ label: 'Edit sketch', onSelect: () => tool.run!() }] : [];
}

/** Make a layered wall from solids (forum topic 101): offered for two or more solids or references, none a Lapin wall, when architecture is there. */
export function wallFromSolidsItems(): MenuItem[] {
  const nodes = useSession.getState().nodes;
  const ids = [...new Set(useUi.getState().selected.flatMap((id) => (nodes.get(id)?.type === GROUP ? membersOf(id) : [id])))];
  if (ids.length < 2 || !ids.every((id) => { const n = nodes.get(id); return !!n?.storeyId && (n.type !== 'IfcWall' || !!n.props.reference); })) return [];
  const tool = allTools().find((t) => t.id === 'architecture.wallFromSolids');
  return tool?.run ? [{ label: 'Make a layered wall…', onSelect: () => tool.run!() }] : [];
}

/**
 * Flip and Reverse direction on selected walls (forum topic 366, decision 1075): Flip mirrors each across its axis, Reverse direction
 * swaps its exterior and interior while it stays where it is. Offered when every element selected is a wall drawn along an axis.
 */
export function wallDirectionItems(): MenuItem[] {
  const { selected } = useUi.getState();
  const nodes = useSession.getState().nodes;
  const walls = selected.filter((id) => { const n = nodes.get(id); return n?.type === 'IfcWall' && n.editable && !n.props.reference && !n.props.operation && Array.isArray(n.props.start); });
  if (!walls.length || walls.length !== selected.length) return [];
  return [
    { label: 'Flip', onSelect: () => void execute('architecture.flipWall', { ids: walls }) },
    { label: 'Reverse direction', onSelect: () => void execute('architecture.reverseWall', { ids: walls }) },
  ];
}

/**
 * Beams already drawn set under what is over them, once (decision 3783; docs/plan-slanted-members.md §5): both tops on the
 * underside at their ends, less an offset asked. With one roof or slab selected besides, under that one; else under the lowest
 * roof over each. One undo step; the beams do not follow it afterwards.
 */
export function beamUnderItems(): MenuItem[] {
  const { selected } = useUi.getState();
  const nodes = useSession.getState().nodes;
  const beams = selected.filter((id) => { const n = nodes.get(id); return n?.type === 'IfcBeam' && n.editable; });
  if (!beams.length || !hasModule('structure')) return [];
  const rest = selected.filter((id) => !beams.includes(id));
  const target = rest.length === 1 && ['IfcRoof', 'IfcSlab'].includes(nodes.get(rest[0])?.type ?? '') ? rest[0] : null;
  if (rest.length && !target) return [];
  const put = async (offset: number) => {
    const r = await execute('structure.beamToPlanes', { ids: beams, offset, ...(target ? { targetId: target } : {}) }) as { under?: string[] } | null;
    if (r?.under?.length) notify(phrase('Set under {under}.', { under: r.under.join(', ') }));
  };
  return [
    { label: target ? 'Put under the selected roof or slab' : 'Put under the roof', onSelect: () => void put(0) },
    { label: target ? 'Put under the selected roof or slab, with an offset…' : 'Put under the roof, with an offset…', onSelect: async () => {
      const v = await askLength('Put under the roof', 'Offset under its underside', 0);
      if (v != null) await put(v);
    } },
  ];
}

/** Finish edges… on a floor selected alone (forum topic 390, decision 1204): its edges and soffit finished as the facade is. */
export function finishEdgesItems(): MenuItem[] {
  const { selected } = useUi.getState();
  if (selected.length !== 1) return [];
  const n = useSession.getState().nodes.get(selected[0]);
  if (!n || !n.editable || n.type !== 'IfcSlab') return [];
  const tool = allTools().find((t) => t.id === 'architecture.finishEdges');
  return tool?.run ? [{ label: 'Finish edges…', onSelect: () => tool.run!() }] : [];
}

/** Scale to a known distance… and Align to points… on a selected image or an imported PDF's group (forum 143), when the product has the tool. */
export function scaleImageItems(): MenuItem[] {
  const { selected } = useUi.getState();
  const { nodes, relations } = useSession.getState();
  if (selected.length !== 1 || !nodes.get(selected[0])?.editable || !scalableTrace(selected[0], nodes, relations)) return [];
  const tools = allTools();
  return [
    ...(tools.some((t) => t.id === SCALE_IMAGE_TOOL) ? [{ label: 'Scale to a known distance…', onSelect: () => startScaleImage(selected[0]) }] : []),
    // Align image (forum topic 676): two points on it and where each goes.
    ...(tools.some((t) => t.id === ALIGN_IMAGE_TOOL) ? [{ label: 'Align to points…', onSelect: () => startAlignImage(selected[0]) }] : []),
  ];
}

/**
 * Edit type: the types dialog of the selected element's type, opened on that type (forum topic 176, decision 735): a module's own
 * editor for the class (`editType`), else the dialog of the tool placing it (the same one Edit types… opens), the type made the
 * current one.
 */
export function editTypeItems(): MenuItem[] {
  const { selected } = useUi.getState();
  if (selected.length !== 1) return [];
  const state = useSession.getState();
  const type = typeOf({ nodes: state.nodes, relations: state.relations }, selected[0]);
  if (!type) return [];
  const own = typeEditorOf(type.type);
  if (own) return [{ label: 'Edit type…', onSelect: () => own(type.id) }];
  const tool = allTools().find((t) => t.typed?.cls === type.type && t.typed.dialog);
  if (!tool?.typed?.dialog) return [];
  const dialog = tool.typed.dialog;
  return [{ label: 'Edit type…', onSelect: () => { tool.typed!.set(type.id); openTypeDialog(dialog, type.id); } }];
}

/** Previous selections: the last ten, the newest first, each one a click to select it again. */
export function historyItems(): MenuItem[] {
  const nodes = useSession.getState().nodes;
  const past = previousSelections();
  if (!past.length) return [];
  const sub: MenuItem[] = past.map((ids) => ({ label: describeSelection(ids, (id) => nodes.get(id)?.name), raw: true, onSelect: () => reselect(ids) }));
  return [{ label: 'Previous selections', submenu: sub, onSelect: () => undefined }];
}

/** Explode a selected parametric roof into editable 3D solids (forum topic 160), when Studio is available. */
export function explodeRoofItems(): MenuItem[] {
  const { selected } = useUi.getState();
  if (selected.length !== 1) return [];
  const n = useSession.getState().nodes.get(selected[0]);
  if (!n || !n.editable || n.type !== 'IfcRoof') return [];
  if (!allTools().some((t) => t.id === 'studio.fromElement')) return [];
  return [{
    label: 'Explode',
    onSelect: () => void execute('architecture.explodeRoof', { id: n.id }).then((r) => {
      const ids = (r as { ids?: string[] } | null)?.ids ?? [];
      if (ids.length) {
        useUi.setState({ selected: ids, selection: ids[0] ?? null });
        notify('Roof exploded into editable 3D solids.');
      }
    }),
  }];
}

/**
 * Save as part… (Rhino's Block; decision 3805, stage U7) for a selection holding Studio solids, closed drafts or elements, and
 * Explode part for one holding placed parts: each when the product has Studio's tool.
 */
export function savePartItems(): MenuItem[] {
  const { selected } = useUi.getState();
  const nodes = useSession.getState().nodes;
  const items: MenuItem[] = [];
  const tool = (id: string) => allTools().find((t) => t.id === id);
  const save = tool('studio.savePart');
  if (save?.run && savePartOffered(selected, nodes)) items.push({ label: 'Save as part…', onSelect: () => save.run!() });
  const explode = tool('studio.explodePart');
  if (explode?.run && explodeOffered(selected, nodes)) items.push({ label: 'Explode part', onSelect: () => explode.run!() });
  return items;
}

/**
 * Move to option… and Move to main model (docs/plan-design-options.md, O3): offered while the project has design option sets and
 * the selection holds what can be in an option (what stands on a storey).
 */
export function designOptionItems(): MenuItem[] {
  if (!hasModule('options') || !useOptionSets.getState().sets.length) return [];
  const nodes = useSession.getState().nodes;
  const ids = optionable(nodes, useUi.getState().selected);
  if (!ids.length) return [];
  const items: MenuItem[] = [{ label: 'Move to option…', onSelect: () => useUi.setState({ dialog: 'moveToOption' }) }];
  if (ownOptions(nodes, ids).length) items.push({ label: 'Move to main model', onSelect: () => void execute('options.assign', { ids, optionId: null }) });
  return items;
}

/** Copy to storeys… and Move to storey…, when something selected can be copied to another storey. */
export function storeyItems(): MenuItem[] {
  const { selected } = useUi.getState();
  return copyable(selected, useSession.getState().nodes).length ? [
    { label: 'Copy to storeys…', onSelect: () => useUi.setState({ dialog: 'copyToStoreys' }) },
    { label: 'Move to storey…', onSelect: () => useUi.setState({ dialog: 'moveToStorey' }) },
  ] : [];
}

/** Make drawing… and Element views… for one element that can have them (decision 579): its views, those it has opened, those it can have made. */
export function shopItems(): MenuItem[] {
  const drawable = drawableElement(useUi.getState().selected, useSession.getState().nodes);
  return drawable ? [{ label: 'Make drawing…', onSelect: () => useUi.setState({ dialog: 'shopDrawing' }) }, { label: 'Element views…', onSelect: () => void openElementViews(drawable) }] : [];
}

/** Zoom selection, for anything selected. */
export function zoomSelectionItems(): MenuItem[] {
  return useUi.getState().selected.length ? [{ label: 'Zoom selection', shortcut: bindingText('app.zoomSelection').split(', ')[0] || undefined, onSelect: () => runCommand('app.zoomSelection') }] : [];
}

/**
 * Pin or Unpin, for what can be pinned (decision 449): an element, a group, or a part selected on its own (a grid's axis grid#tag,
 * which pins its grid). Read from the elements' state: Unpin when they are all pinned, Pin when none is, both for a mix.
 */
export function pinItems(): MenuItem[] {
  const { selected } = useUi.getState();
  if (!selected.length) return [];
  const nodes = useSession.getState().nodes;
  const owners = [...new Map(selected.map((id) => ownerOfPick(id, nodes)).filter((n): n is NodeDto => !!n).map((n) => [n.id, n])).values()]
    .filter((n) => n.editable && !['IfcProject', 'IfcSite', 'IfcBuilding', 'IfcBuildingStorey'].includes(n.type));
  if (!owners.length) return [];
  const pinned = owners.filter((n) => n.props.pinned === true).length;
  const icon = (i: typeof Pin) => createElement(i, { size: 14, strokeWidth: 1.5 });
  const items: MenuItem[] = [];
  if (pinned < owners.length) items.push({ label: 'Pin', icon: icon(Pin), onSelect: () => void setPinned(selected, true) });
  if (pinned > 0) items.push({ label: 'Unpin', shortcut: 'UP', icon: icon(PinOff), onSelect: () => void setPinned(selected, false) });
  return items;
}

/** Center on host: each in the middle of the clear span it is in along its host (between the walls meeting it), one undo step. */
export function hostItems(): MenuItem[] {
  const ids = alongHost(useUi.getState().selected, useSession.getState().nodes);
  return ids.length ? [{ label: 'Center on host', onSelect: () => void execute('host.center', { ids }) }] : [];
}

/** Delete, for what can be edited (the Delete key's own command, which asks what depends on it). */
export function deleteItems(): MenuItem[] {
  const { selected } = useUi.getState();
  const nodes = useSession.getState().nodes;
  if (!selected.length || !selected.every((id) => nodes.get(id)?.editable)) return [];
  return [{ label: 'Delete', shortcut: bindingText('app.delete').split(', ')[0] || undefined, icon: createElement(Trash2, { size: 14, strokeWidth: 1.5 }), onSelect: () => runCommand('app.delete') }];
}

/**
 * The providers of the one command list (selectionCommands.ts), in the order the right-click menu has always had; each belongs to a
 * group of the Modify tab. The right-click menu is the list's menu part.
 */
const provide = (id: string, group: CommandGroupId, items: () => MenuItem[], more: Partial<SelectionProvider> = {}) => registerSelectionProvider({ id, group, items, ...more });
provide('modify', 'move', () => modifyCommandItems(bindingText), { submenu: 'Modify' });
provide('offsetOutline', 'shape', offsetMenuItems);
provide('letLabelsMove', 'arrange', letLabelsMoveItems);
provide('scaleImage', 'shape', scaleImageItems);
provide('group', 'arrange', groupItems);
provide('storeys', 'move', storeyItems);
provide('shop', 'view', shopItems);
provide('export', 'arrange', exportSelectionItems);
provide('options', 'type', designOptionItems);
provide('wallFromSolids', 'shape', wallFromSolidsItems);
provide('wallDirection', 'shape', wallDirectionItems);
provide('beamUnder', 'shape', beamUnderItems);
provide('finishEdges', 'shape', finishEdgesItems);
provide('explodeRoof', 'shape', explodeRoofItems);
provide('savePart', 'arrange', savePartItems);
provide('createSimilar', 'move', createSimilarItems);
provide('shapeOps', 'shape', shapeOpItems);
provide('similar', 'type', similarItems);
provide('editType', 'type', editTypeItems);
provide('editSketch', 'shape', editSketchItems);
provide('history', 'type', historyItems);
provide('pin', 'arrange', pinItems);
provide('host', 'move', hostItems);
// Not in the right-click menu (the 3D menu has Hide and Isolate of its own, and Delete is a key): the Modify tab and the Quad have them.
provide('temporary', 'view', temporaryItems, { menu: false });
provide('zoomSelection', 'view', zoomSelectionItems, { menu: false });
provide('delete', 'delete', deleteItems, { menu: false });

/** What the right-click menu offers for the selection: the one command list's menu part. */
export function selectionItems(): MenuItem[] {
  return menuItems();
}

/** Let it move with the others, on the right-click menu when the selection holds a text or a tag placed by hand. */
export function letLabelsMoveItems(): MenuItem[] {
  const ids = placedByHand(useUi.getState().selected, useSession.getState().nodes);
  return ids.length ? [{ label: 'Let it move with the others', onSelect: () => void letLabelsMove(ids) }] : [];
}

/**
 * Export selected objects… (WBLOCK's dialog, in-app report #238, decision 1212): when the selection holds something of the
 * model (not only drafted shapes, which a plan's DXF takes).
 */
export function exportSelectionItems(): MenuItem[] {
  const { selected } = useUi.getState();
  const nodes = useSession.getState().nodes;
  if (!selected.some((id) => { const n = nodes.get(id); return !!n && n.type !== 'IfcAnnotation'; })) return [];
  return [{ label: 'Export selected objects…', onSelect: () => useUi.setState({ dialog: 'exportSelection' }) }];
}

/** The 3D view's temporary Hide and Isolate (HH, HI) for the selection, and Show all (HR) while something is hidden. */
export function temporaryItems(): MenuItem[] {
  const items: MenuItem[] = [];
  if (useUi.getState().selected.length) {
    items.push({ label: 'Hide', shortcut: 'HH', onSelect: hideSelection }, { label: 'Isolate', shortcut: 'HI', onSelect: isolateSelection });
  }
  if (temporaryOn(useTemporary.getState())) items.push({ label: 'Show all', shortcut: 'HR', onSelect: resetTemporary });
  return items;
}
