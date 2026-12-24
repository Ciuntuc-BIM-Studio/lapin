/**
 * A curtain system's panels and members (docs/plan-curtain-systems.md, S5; as the curtain wall's cells and members dialogs): its
 * pieces in plan as the engine lays them (`architecture.curtainSystemCells`), each clickable. The panels chosen take a kind of
 * their own (glass, opaque, empty) or a curtain panel type of the project's, or go back to the type's; the members chosen take a
 * profile of their own (width and depth), are left plain, or go back to the type's. Kept by the pieces' stable keys, so they
 * stay where they are when the outline changes. Each change one engine command (one undo step).
 */

import { useEffect, useMemo, useState } from 'react';
import { X } from 'lucide-react';
import { backdropClose } from '../../shell/Dialog';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { ofClass } from '../../engine/model';
import { LengthField } from '../../shell/cells';
import { PendingDialog } from '../core/PendingDialog';

export interface SystemPiece { role: string; key: string; cell?: string; infill?: string | null; own: boolean; points: [number, number][] }
interface Cells { problem?: string | null; pieces: SystemPiece[] }

const MEMBER_ROLES = ['mullion', 'transom', 'edge', 'post'];

/** The keys a choice sends: a panel's cell (its stretches are one cell), a member's own key; each once. */
export function chosenKeys(pieces: SystemPiece[], selected: Set<string>, side: 'panel' | 'member'): string[] {
  const out = new Set<string>();
  for (const p of pieces) {
    if (!selected.has(p.key)) continue;
    if (side === 'panel' && p.role === 'panel') out.add(p.cell ?? p.key);
    if (side === 'member' && MEMBER_ROLES.includes(p.role)) out.add(p.key);
  }
  return [...out];
}

const PANEL_KINDS: [string, string][] = [['glass', 'Glass'], ['opaque', 'Opaque'], ['empty', 'Empty']];

export function CurtainSystemCellsDialog() {
  const id = useUi((s) => s.selection);
  const node = useSession((s) => (id ? s.nodes.get(id) : undefined));
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const version = useSession((s) => s.version);
  const close = () => useUi.setState({ dialog: null });
  const [data, setData] = useState<Cells | null>(null);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [panel, setPanel] = useState('glass');
  const [size, setSize] = useState({ width: 0.06, depth: 0.15 });

  useEffect(() => {
    if (!id) return;
    let live = true;
    void query<Cells>('architecture.curtainSystemCells', { id }).then((r) => { if (live && r) setData(r); });
    return () => { live = false; };
  }, [id, version]);

  const pieces = data?.pieces ?? [];
  const box = useMemo(() => {
    const xs = pieces.flatMap((p) => p.points.map((q) => q[0])), ys = pieces.flatMap((p) => p.points.map((q) => q[1]));
    return xs.length ? { x0: Math.min(...xs), x1: Math.max(...xs), y0: Math.min(...ys), y1: Math.max(...ys) } : { x0: 0, x1: 1, y0: 0, y1: 1 };
  }, [pieces]);

  if (!node || node.type !== 'LapinCurtainSystem' || !data) return <PendingDialog title="Curtain system panels and members" />;

  const panelTypes = ofClass({ nodes, relations }, 'IfcPlateType').filter((t) => t.props.panel);
  const W = 560, H = 360, pad = 16;
  const k = Math.min((W - 2 * pad) / Math.max(box.x1 - box.x0, 0.1), (H - 2 * pad) / Math.max(box.y1 - box.y0, 0.1));
  const sx = (x: number) => pad + (x - box.x0) * k, sy = (y: number) => H - pad - (y - box.y0) * k;
  const click = (key: string, e: React.MouseEvent) => {
    const more = e.shiftKey || e.ctrlKey || e.metaKey;
    setSelected((cur) => {
      const next = new Set(more ? cur : []);
      if (cur.has(key) && more) next.delete(key); else next.add(key);
      return next;
    });
  };
  const panels = chosenKeys(pieces, selected, 'panel');
  const members = chosenKeys(pieces, selected, 'member');
  const all = (roles: string[]) => setSelected(new Set(pieces.filter((p) => roles.includes(p.role)).map((p) => p.key)));
  const givePanel = () => {
    if (!panels.length) return;
    void execute('architecture.setCurtainSystemPanels', { id: node.id, keys: panels, ...(panel.startsWith('type:') ? { typeId: panel.slice(5) } : { kind: panel }) });
  };
  const fill = (p: SystemPiece) => (p.role === 'panel' ? (p.infill === 'empty' ? '#f4f4f5' : p.infill === 'opaque' ? '#a1a1aa' : '#bcd7ee') : p.role === 'post' ? '#3f3f46' : '#5b6b7c');
  // Panels first, members over them, posts on top: a member stays clickable over the panels it frames.
  const order = (r: string) => (r === 'panel' ? 0 : r === 'post' ? 2 : 1);
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Curtain system panels and members" data-testid="curtain-system-cells" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title"><span>Curtain system panels and members</span> · <span data-no-i18n>{node.name}</span></span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">Click a panel or a member in plan (Shift or Ctrl/⌘ adds more). What you give below goes to the ones chosen; they keep it when the outline or the grid changes.</p>
          <svg viewBox={`0 0 ${W} ${H}`} width={W} height={H} className="wall-profile-svg" aria-label="Plan">
            {[...pieces].sort((a, b) => order(a.role) - order(b.role)).map((p) => (
              <polygon key={p.key} data-piece={p.key} data-role={p.role} points={p.points.map(([x, y]) => `${sx(x)},${sy(y)}`).join(' ')}
                fill={selected.has(p.key) ? 'var(--accent)' : fill(p)} fillOpacity={selected.has(p.key) ? 0.7 : 1}
                stroke={p.own ? '#2f7f7a' : '#1e2a3a'} strokeWidth={p.own ? 1.6 : 0.4} style={{ cursor: 'pointer' }} onClick={(e) => click(p.key, e)}>
                <title>{p.key}</title>
              </polygon>
            ))}
          </svg>
          <div className="row wrap" style={{ gap: 6, margin: '6px 0' }}>
            <button type="button" className="btn small" data-action="system-all-panels" onClick={() => all(['panel'])}>Every panel</button>
            <button type="button" className="btn small" data-action="system-all-members" onClick={() => all(['mullion', 'transom'])}>Every member</button>
            <button type="button" className="btn small" onClick={() => setSelected(new Set())}>None</button>
            <span className="muted small"><span data-no-i18n>{panels.length}</span> <span>panels</span> · <span data-no-i18n>{members.length}</span> <span>members</span></span>
            {data.problem && <span className="warn small">{data.problem}</span>}
          </div>
          <div className="row" style={{ alignItems: 'flex-start', gap: 16 }}>
            <fieldset className="grow" style={{ opacity: panels.length ? 1 : 0.6 }}>
              <legend>Panels</legend>
              <label className="field-line"><span className="eyebrow">Panel</span>
                <select data-field="system-panel-kind" value={panel} onChange={(e) => setPanel(e.target.value)}>
                  {PANEL_KINDS.map(([v, label]) => <option key={v} value={v}>{label}</option>)}
                  {panelTypes.length > 0 && <optgroup label="Curtain panel types">
                    {panelTypes.map((t) => <option key={t.id} value={`type:${t.id}`} data-no-i18n>{t.name}</option>)}
                  </optgroup>}
                </select>
              </label>
              <div className="row wrap" style={{ gap: 6 }}>
                <button type="button" className="btn small primary" data-action="system-panel-apply" disabled={!panels.length || !node.editable} onClick={givePanel}>Give to the chosen</button>
                <button type="button" className="btn small" data-action="system-panel-reset" disabled={!panels.length || !node.editable} title="The chosen panels go back to the curtain system type's panel"
                  onClick={() => void execute('architecture.setCurtainSystemPanels', { id: node.id, keys: panels, kind: null })}>The type&apos;s panel</button>
              </div>
            </fieldset>
            <fieldset className="grow" style={{ opacity: members.length ? 1 : 0.6 }}>
              <legend>Members</legend>
              <label className="field-line"><span className="eyebrow">Width</span><LengthField metres={size.width} min={0.005} testId="system-member-width" onCommit={(v) => { if (v != null) setSize({ ...size, width: v }); }} /></label>
              <label className="field-line"><span className="eyebrow">Depth</span><LengthField metres={size.depth} min={0.005} testId="system-member-depth" onCommit={(v) => { if (v != null) setSize({ ...size, depth: v }); }} /></label>
              <div className="row wrap" style={{ gap: 6 }}>
                <button type="button" className="btn small primary" data-action="system-member-apply" disabled={!members.length || !node.editable}
                  onClick={() => void execute('architecture.setCurtainSystemMembers', { id: node.id, keys: members, profile: { width: size.width, depth: size.depth } })}>Give to the chosen</button>
                <button type="button" className="btn small" data-action="system-member-plain" disabled={!members.length || !node.editable} title="A plain rectangle of the type's size, no library profile"
                  onClick={() => void execute('architecture.setCurtainSystemMembers', { id: node.id, keys: members, plain: true })}>Plain</button>
                <button type="button" className="btn small" data-action="system-member-reset" disabled={!members.length || !node.editable} title="The chosen members go back to the curtain system type's"
                  onClick={() => void execute('architecture.setCurtainSystemMembers', { id: node.id, keys: members, clear: true })}>The type&apos;s member</button>
              </div>
            </fieldset>
          </div>
        </div>
      </div>
    </div>
  );
}
