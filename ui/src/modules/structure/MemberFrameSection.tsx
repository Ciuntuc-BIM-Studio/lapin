/**
 * A member frame in the properties panel (docs/plan-members-from-lines.md, decision 3266): its type (the template every frame of
 * it follows), its members as the engine built them — each one's role, profile and grade changed in one step, its cutting length
 * shown — the frame repeated at a spacing along its normal, and its lines drawn back into the view in front to edit (then Replace
 * frame lines).
 */

import { useEffect, useState } from 'react';
import { useUi, notify } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { ofClass, typeOf } from '../../engine/model';
import type { NodeDto } from '../../engine/protocol';
import { LengthField, NumberField } from '../../shell/cells';
import { t } from '../../i18n';
import { FRAME_TYPE, frameTotals, memberRows, profileChoices, useFrameEdit, type FrameCatalog, type FrameInfo } from './memberFrames';

export function MemberFrameSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const catalog = useSession((s) => (s.info?.catalogs['structure.memberFrameProfiles'] as unknown as FrameCatalog | undefined) ?? null);
  const [info, setInfo] = useState<FrameInfo | null>(null);
  const [spacing, setSpacing] = useState<number>(0.6);
  const [count, setCount] = useState<number>(10);
  const [reverse, setReverse] = useState(false);
  useEffect(() => { let live = true; void query<FrameInfo>('structure.frameMembers', { id: node.id }).then((r) => { if (live) setInfo(r); }); return () => { live = false; }; }, [node.id, nodes]);
  if (!info) return null;
  const model = { nodes, relations };
  const type = typeOf(model, node.id);
  const types = ofClass(model, FRAME_TYPE);
  const ro = !node.editable;
  const rows = memberRows(info.members);
  const totals = frameTotals(info.members);
  const profiles = profileChoices(catalog, [...new Set(info.members.map((m) => m.sectionLabel))]);
  const change = (key: string, args: Record<string, unknown>) => void execute('structure.updateFrameMember', { id: node.id, keys: [key], ...args });

  const editLines = async () => {
    const { frontView } = await import('../../viewport/frontView');
    const viewId = await frontView();
    if (!viewId || viewId === '3d' || useUi.getState().view === '3d') { notify('Open a section, an elevation or a reference plane through the frame, then Edit lines.'); return; }
    const r = (await execute('structure.frameLinesToDrafting', { id: node.id, viewId })) as { ids?: string[] } | null;
    if (r?.ids?.length) {
      useFrameEdit.setState({ frameId: node.id, viewId });
      useUi.setState({ selected: r.ids, selection: r.ids[0] });
      notify('The frame\'s lines are drawn on this view, on layers named after their profiles: edit them, select them, then Replace frame lines.');
    }
  };

  return (
    <div className="layers" data-field="member-frame">
      <label className="type-pick">
        <span className="eyebrow">Type</span>
        <span className="row">
          <select value={type?.id ?? ''} disabled={ro} data-field="frame-type" onChange={(e) => void execute('structure.setFrameType', { ids: [node.id], typeId: e.target.value })}>
            {types.map((x) => <option key={x.id} value={x.id} data-no-i18n>{x.name}</option>)}
          </select>
          {type && <button type="button" className="btn" data-field="frame-edit-type" onClick={() => useUi.setState({ selection: type.id, selected: [type.id] })}>Edit the type</button>}
        </span>
      </label>
      <dl className="fields" data-field="frame-summary">
        <dt>Members</dt><dd data-no-i18n>{totals.count}</dd>
        <dt>Total length (m)</dt><dd data-no-i18n>{totals.length.toFixed(2)}</dd>
        <dt>Volume (m³)</dt><dd data-no-i18n>{totals.volume.toFixed(3)}</dd>
        <dt>Frames of this type</dt><dd data-no-i18n>{info.frames}</dd>
      </dl>
      <div className="scroll-x">
        <table className="layer-table" data-field="frame-members">
          <thead><tr><th>Member</th><th>Profile</th><th>Grade</th><th>Length (mm)</th></tr></thead>
          <tbody>
            {rows.map((m) => (
              <tr key={m.key} data-member={m.key} className={m.problem ? 'row-bad' : ''} title={m.problem ?? undefined}>
                <td>
                  <select className="cell" value={m.role} disabled={ro} data-field={`frame-role-${m.key}`} onChange={(e) => change(m.key, { role: e.target.value })}>
                    {(catalog?.roles ?? [{ role: m.role, label: m.roleLabel }]).map((r) => <option key={r.role} value={r.role}>{t(r.label)}</option>)}
                  </select>
                </td>
                <td>
                  <select className="cell" value={m.sectionLabel} disabled={ro} data-field={`frame-profile-${m.key}`} onChange={(e) => change(m.key, { section: e.target.value })}>
                    {profiles.map((p) => <option key={p} value={p} data-no-i18n>{p}</option>)}
                  </select>
                </td>
                <td>
                  <select className="cell" value={m.grade ?? ''} disabled={ro} data-field={`frame-grade-${m.key}`} onChange={(e) => change(m.key, { grade: e.target.value })}>
                    <option value="" data-no-i18n>{`(${info.grade ?? '—'})`}</option>
                    {[...new Set([...(catalog?.grades ?? []), ...(m.grade ? [m.grade] : [])])].map((g) => <option key={g} value={g} data-no-i18n>{g}</option>)}
                  </select>
                </td>
                <td className="num" data-no-i18n>{Math.round(m.length * 1000)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p className="muted small">The type's members: every frame of the type follows. Lengths are the members' cutting lengths.</p>
      <div className="field-line" data-field="frame-repeat">
        <span className="eyebrow">Repeat</span>
        <dl className="fields">
          <dt>Spacing</dt><dd><LengthField metres={spacing} min={0.01} readOnly={ro} testId="frame-spacing" onCommit={(v) => { if (v) setSpacing(v); }} /></dd>
          <dt>Count</dt><dd><NumberField value={count} min={2} max={1000} integer readOnly={ro} testId="frame-count" onCommit={(v) => { if (v) setCount(Math.round(v)); }} /></dd>
          <dt>Reversed</dt><dd><input type="checkbox" checked={reverse} disabled={ro} data-field="frame-reverse" onChange={(e) => setReverse(e.target.checked)} /></dd>
        </dl>
        <button type="button" className="btn" disabled={ro} data-field="frame-repeat-run" onClick={() => void execute('structure.repeatFrame', { id: node.id, spacing, count, reverse })}>Repeat</button>
      </div>
      <div className="row">
        <button type="button" className="btn" disabled={ro} data-field="frame-edit-lines" onClick={() => void editLines()}>Edit lines</button>
      </div>
    </div>
  );
}
