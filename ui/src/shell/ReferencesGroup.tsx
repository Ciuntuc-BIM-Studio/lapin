/**
 * The project browser's References (forum topic 270, Rychlas; docs/plan-trace-reference.md, Design B): the drawings kept apart
 * from every view, a reference made here (a PDF, an image or a DXF imported into it, or lines drawn in it) and the linked DXFs.
 * Each row acts on the plan in front, which remembers it: the eye (shown there or not), the opacity, U/O (under or over the
 * plan's drawing) and the printer (printed on its sheets or not). A click selects it; a double-click, or Edit reference in its
 * right-click menu, opens a reference to edit it, its level's plan faded behind as the backdrop. + makes a new one, shown at once
 * in the plan in front, and opens it to import into.
 */

import { ChevronDown, ChevronRight, Eye, EyeOff, FileImage, Pencil, Plus, Printer, Trash2 } from 'lucide-react';
import { notify, useUi } from '../app/store';
import { activeStorey, execute, useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { ownPlanOf } from '../viewport/storeyPlan';
import { isReferenceView, isXref, projectReferences, referenceUseIn, type ReferenceUse } from '../viewport/references';
import { confirmAction } from './prompts';
import { openContextMenu } from './ContextMenu';

/** The plan the rows act on: the plan in front (its level's default plan stands in until it is saved). */
function usePlanInFront(): { id: string | null; node: NodeDto | undefined } {
  const nodes = useSession((s) => s.nodes);
  const view = useUi((s) => s.view);
  const planViewId = useUi((s) => s.planViewId);
  const storey = activeStorey();
  if (view !== 'plan' || !storey) return { id: null, node: undefined };
  const own = ownPlanOf(nodes, storey.id, planViewId);
  return { id: own ?? `plan:${storey.id}`, node: own ? nodes.get(own) : undefined };
}

export function ReferencesGroup({ folded, toggle }: { folded: boolean; toggle: () => void }) {
  const nodes = useSession((s) => s.nodes);
  const refs = projectReferences(nodes);
  const plan = usePlanInFront();
  const set = (ref: string, patch: Partial<ReferenceUse>) => {
    if (!plan.id) { notify('Open a plan: each plan keeps which references it shows.'); return; }
    void execute('view.setReference', { id: plan.id, ref, ...patch });
  };
  const open = (n: NodeDto) => { if (isReferenceView(n)) useUi.setState({ view: 'drawing', drawingViewId: n.id, selection: n.id, selected: [n.id] }); };
  const create = async () => {
    const r = (await execute('reference.create', plan.id ? { viewId: plan.id } : {})) as { id?: string } | null;
    if (!r?.id) return;
    useUi.setState({ view: 'drawing', drawingViewId: r.id, selection: r.id, selected: [r.id] });
    notify('A new reference: import a PDF, an image or a DXF into it (File → Import), or draw in it; the plan shows it.');
  };
  const remove = async (n: NodeDto) => {
    if (!(await confirmAction('Delete the reference {name}? What was drawn or imported into it goes with it (undo brings it back).', { name: n.name }))) return;
    void execute('element.delete', { id: n.id });
  };
  const menu = (n: NodeDto) => (e: React.MouseEvent) => {
    e.preventDefault();
    openContextMenu(e.clientX, e.clientY, [
      ...(isReferenceView(n) ? [{ label: 'Edit reference', icon: <Pencil size={13} />, onSelect: () => open(n) }] : []),
      ...(plan.id ? [{ label: 'Not in this plan', onSelect: () => void execute('view.setReference', { id: plan.id, ref: n.id, clear: true }) }] : []),
      ...(isReferenceView(n) ? [{ label: 'Delete reference', icon: <Trash2 size={13} />, onSelect: () => void remove(n) }] : [{ label: 'Manage → Links', onSelect: () => useUi.setState({ dialog: 'links' }) }]),
    ]);
  };
  return (
    <div className="tree-group" data-testid="browser-references">
      <div className="tree-label">
        <button type="button" className="icon mini fold" title={folded ? 'Expand' : 'Collapse'} aria-label={folded ? 'Expand' : 'Collapse'} aria-expanded={!folded} onClick={toggle}>{folded ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button>
        <FileImage size={13} />References<span className="count">{refs.length}</span>
        <button type="button" className="icon mini" data-reference-new title="New reference: a drawing of its own (import a PDF, an image or a DXF into it), shown in the plan in front" aria-label="New reference: a drawing of its own (import a PDF, an image or a DXF into it), shown in the plan in front" onClick={() => void create()}><Plus size={14} /></button>
      </div>
      {!folded && refs.length === 0 && <p className="muted small pad">No references yet: + makes one to import a PDF, an image or a DXF into, kept apart from the views; File → Import → Link DXF… links one.</p>}
      {!folded && refs.map((n) => {
        const use = referenceUseIn(plan.node, n);
        const shown = !!use?.visible;
        return (
          <span key={n.id} className="tree-row reference-row" data-reference-row={n.id} onContextMenu={menu(n)}>
            <button type="button" className="icon mini" data-reference="eye" disabled={!plan.id} aria-pressed={shown} title={shown ? 'Shown in this plan: click to hide it' : 'Not shown in this plan: click to show it'} aria-label={shown ? 'Shown in this plan: click to hide it' : 'Not shown in this plan: click to show it'}
              onClick={() => set(n.id, { visible: !shown })}>{shown ? <Eye size={12} /> : <EyeOff size={12} />}</button>
            <button type="button" className="tree-item" data-no-i18n="" title={isXref(n) ? 'A linked DXF: its placement and layers in Properties' : 'Double-click to edit it'}
              onClick={() => useUi.setState({ selection: n.id, selected: [n.id] })} onDoubleClick={() => open(n)}>{n.name}</button>
            {use && shown && <>
              <input key={`${n.id}:${use.opacity}`} type="range" className="reference-opacity" min={5} max={100} step={5} defaultValue={Math.round(use.opacity * 100)} title="Opacity in this plan" aria-label="Opacity in this plan"
                onPointerUp={(e) => set(n.id, { opacity: Number((e.target as HTMLInputElement).value) / 100 })} onKeyUp={(e) => set(n.id, { opacity: Number((e.target as HTMLInputElement).value) / 100 })} />
              <button type="button" className={`icon mini reference-uo${use.over ? ' on' : ''}`} data-reference="uo" title={use.over ? 'Over the plan: click to put it under' : 'Under the plan: click to put it over'} aria-label={use.over ? 'Over the plan: click to put it under' : 'Under the plan: click to put it over'} onClick={() => set(n.id, { over: !use.over })}>{use.over ? 'O' : 'U'}</button>
              <button type="button" className={`icon mini${use.print ? ' on' : ''}`} data-reference="print" aria-pressed={use.print} title={use.print ? 'Printed on this plan\'s sheets: click to keep it on screen only' : 'On screen only: click to print it on this plan\'s sheets'} aria-label={use.print ? 'Printed on this plan\'s sheets: click to keep it on screen only' : 'On screen only: click to print it on this plan\'s sheets'}
                onClick={() => (isXref(n) ? void execute('drafting.updateXref', { id: n.id, print: !use.print }) : set(n.id, { print: !use.print }))}><Printer size={12} /></button>
            </>}
          </span>
        );
      })}
    </div>
  );
}
