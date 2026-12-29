/**
 * The Group Manager (in-app report #269): the project browser's Groups tab, so it docks and floats with the browser. Named groups
 * first, then the numbered ones, then the linked files (underlays and references); each row is renamed in place and shown
 * Visible, Grey or Invisible for the whole project and, over that, in the view in front (— follows the project). Edit group,
 * Zoom to group and Select act on the group itself. Ordinary groups need none of it: made and used as before.
 */

import { useMemo, useState, type ReactNode } from 'react';
import { ChevronDown, ChevronRight, Link2, MousePointer2, PencilRuler, ZoomIn } from 'lucide-react';
import { useShallow } from 'zustand/react/shallow';
import { useUi } from '../../app/store';
import { runCommand } from '../../app/commands';
import { activeStorey, execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { membersOf, openGroup } from '../../platform/groups';
import { Cell } from '../../shell/cells';
import { peekFrontView } from '../../app/statusQuick';
import { storeyPlanView } from '../../viewport/storeyPlan';
import { GROUP_MODES, MODE_LABEL, groupRows, linkKindLabel, linkMode, linkPatch, type GroupMode, type GroupRow } from './groupRows';

const SHORT: Record<GroupMode, string> = { visible: 'V', grey: 'G', hidden: 'I' };

/** Three buttons, one lit (and, for a view, a fourth: follow the project). */
function Modes({ value, onPick, follow, testId, label }: { value: GroupMode | null; onPick: (m: GroupMode | null) => void; follow?: boolean; testId: string; label: string }) {
  return (
    <span className="gm-modes" role="radiogroup" aria-label={label} data-gm={testId}>
      {follow && <button type="button" role="radio" aria-checked={value == null} className={`gm-mode${value == null ? ' on' : ''}`} title="As in the project" aria-label="As in the project" onClick={() => onPick(null)}>—</button>}
      {GROUP_MODES.map((m) => (
        <button key={m} type="button" role="radio" aria-checked={value === m} data-mode={m} className={`gm-mode gm-${m}${value === m ? ' on' : ''}`} title={MODE_LABEL[m]} onClick={() => onPick(m)}>{SHORT[m]}</button>
      ))}
    </span>
  );
}

/** A fold of the list: its label and count, its rows. */
function Section({ id, label, count, folded, toggle, children }: { id: string; label: string; count: number; folded: boolean; toggle: () => void; children: ReactNode }) {
  return (
    <div className="tree-group" data-gm-section={id}>
      <div className="tree-label">
        <button type="button" className="icon mini fold" title={folded ? 'Expand' : 'Collapse'} aria-label={folded ? 'Expand' : 'Collapse'} aria-expanded={!folded} onClick={toggle}>{folded ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button>
        {label}<span className="count">{count}</span>
      </div>
      {!folded && children}
    </div>
  );
}

/** The view in front, whose own column the manager shows: a plan's view (its level's default plan stands in), a drawing, a 3D view. */
function useFrontView(): { id: string | null; name: string | null } {
  const nodes = useSession((s) => s.nodes);
  const ui = useUi(useShallow((s) => ({ view: s.view, view3dId: s.view3dId, drawingViewId: s.drawingViewId, planViewId: s.planViewId })));
  const storey = activeStorey();
  return useMemo(() => {
    let plan: string | null = null;
    if (ui.view === 'plan' && storey) plan = ui.planViewId && nodes.get(ui.planViewId)?.props.storeyId === storey.id ? ui.planViewId : storeyPlanView(nodes, storey.id)?.id ?? `plan:${storey.id}`;
    const id = peekFrontView(ui, plan);
    if (!id) return { id: null, name: null };
    if (id === '3d') return { id, name: '3D' };
    if (id.startsWith('plan:')) return { id, name: storey?.name ?? null };
    return { id, name: nodes.get(id)?.name ?? null };
  }, [nodes, ui, storey]);
}

export function GroupManager() {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const front = useFrontView();
  const rows = useMemo(() => groupRows(nodes, relations, front.id), [nodes, relations, front.id]);
  const links = useMemo(() => [...nodes.values()].filter((n) => n.type === 'LapinLink').sort((a, b) => a.name.localeCompare(b.name)), [nodes]);
  const [folded, setFolded] = useState<Record<string, boolean>>({});
  const named = rows.filter((r) => r.named);
  const numbered = rows.filter((r) => !r.named);
  const setProject = (ids: string[], display: GroupMode) => void execute('group.setDisplay', { ids, display });
  const setView = (ids: string[], display: GroupMode | null) => { if (front.id) void execute('group.setDisplay', { ids, display, viewId: front.id }); };
  const select = (ids: string[]) => useUi.setState({ selected: ids, selection: ids[ids.length - 1] ?? null });
  const zoomTo = (r: GroupRow) => {
    // The plan and the 3D frame what is selected: the members a moment, then the group again.
    select(membersOf(r.id, relations));
    setTimeout(() => { runCommand('app.zoomSelection'); select([r.id]); }, 0);
  };
  const groupRow = (r: GroupRow) => (
    <div key={r.id} className="gm-row" data-gm-row={r.id}>
      <Cell className="gm-name" value={r.name} title={r.named ? r.name : 'Give it a name of its own to list it with the named groups'} onCommit={(t) => { const v = t.trim(); if (!v) return false; if (v !== r.name) void execute('element.rename', { id: r.id, name: v }); }} />
      <span className="gm-count muted small" title="Elements">{r.members}</span>
      <Modes value={r.display} label="In the project" testId="project" onPick={(m) => { if (m) setProject([r.id], m); }} />
      {front.id && <Modes value={r.viewDisplay} label="In this view" testId="view" follow onPick={(m) => setView([r.id], m)} />}
      <span className="gm-actions">
        <button type="button" className="icon mini" title="Select the group" aria-label="Select the group" onClick={() => select([r.id])}><MousePointer2 size={12} /></button>
        <button type="button" className="icon mini" data-gm-action="edit" title="Edit group: its members picked one by one, Done closes it" aria-label="Edit group: its members picked one by one, Done closes it" onClick={() => { select([r.id]); openGroup(r.id); }}><PencilRuler size={12} /></button>
        <button type="button" className="icon mini" data-gm-action="zoom" title="Zoom to group" aria-label="Zoom to group" onClick={() => zoomTo(r)}><ZoomIn size={12} /></button>
      </span>
    </div>
  );
  const linkRow = (l: NodeDto) => (
    <div key={l.id} className="gm-row" data-gm-row={l.id}>
      <Cell className="gm-name" value={l.name} onCommit={(t) => { const v = t.trim(); if (!v) return false; if (v !== l.name) void execute('link.update', { id: l.id, name: v }); }} />
      <span className="gm-count muted small">{linkKindLabel(l)}</span>
      <Modes value={linkMode(l)} label="In the project" testId="link" onPick={(m) => { if (m) void execute('link.update', { id: l.id, ...linkPatch(m) }); }} />
      <span className="gm-actions">
        {l.props.kind === 'xref' && <button type="button" className="icon mini" title="Select it: its placement, layers and file in Properties" aria-label="Select it: its placement, layers and file in Properties" onClick={() => select([l.id])}><MousePointer2 size={12} /></button>}
        <button type="button" className="icon mini" title="Manage → Links" aria-label="Manage → Links" onClick={() => useUi.setState({ dialog: 'links' })}><Link2 size={12} /></button>
      </span>
    </div>
  );
  return (
    <div className="group-manager" data-testid="group-manager">
      <p className="muted small pad">V: visible · G: grey · I: invisible.</p>
      <p className="muted small pad" data-gm="front">
        {front.id ? <>{'The second column is the open view\'s own; — follows the project.'} <b data-no-i18n>{front.name ?? ''}</b></> : 'Open a view to set its own column.'}
      </p>
      {rows.length === 0 && links.length === 0 && <p className="muted small pad">No groups yet. Select elements and Create group (GP); name a group to list it first.</p>}
      {named.length > 0 && <Section id="named" folded={!!folded.named} toggle={() => setFolded({ ...folded, named: !folded.named })} label="Named groups" count={named.length}>{named.map(groupRow)}</Section>}
      {numbered.length > 0 && <Section id="numbered" folded={!!folded.numbered} toggle={() => setFolded({ ...folded, numbered: !folded.numbered })} label="Unnamed groups" count={numbered.length}>{numbered.map(groupRow)}</Section>}
      {links.length > 0 && <Section id="links" folded={!!folded.links} toggle={() => setFolded({ ...folded, links: !folded.links })} label="Linked references – underlays" count={links.length}>{links.map(linkRow)}</Section>}
    </div>
  );
}
