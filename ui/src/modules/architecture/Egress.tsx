/**
 * Escape routes, stage E1 (docs/plan-escape-routes.md; decisions 1870–1876; forum topic 410). In the properties: a door marked a
 * storey exit, a final exit or not an escape door, with its clear width; a room's occupants (worked out from its function's
 * density in the rules, or typed) and whether it is a safe area; a stair marked protected. Escape capacities… (Architecture →
 * Room): the project's fire class and route category, each storey's occupants against the clear width of its exits, the rooms'
 * loads, and the check. Everything shown is worked out on every ask; the values are the rule pack's, indicative.
 */

import { useEffect, useState } from 'react';
import { DoorOpen, ListChecks, Table2, X } from 'lucide-react';
import { backdropClose } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef } from '../../platform/module';
import { sameKind } from '../../shell/params';
import { NumberField } from '../../shell/cells';

const mm = (m: number | null | undefined) => (typeof m === 'number' ? `${Math.round(m * 1000)} mm` : '—');

interface Of {
  kind: 'door' | 'room' | 'stair';
  exit?: string | null; clearWidth?: number; clearHeight?: number; least?: number | null;
  occupants?: number | null; source?: string; area?: number | null; areaPerPerson?: number | null; typed?: number | null; safe?: boolean;
  protected?: boolean; width?: number | null;
}

/** Where a room's occupants come from, in words. */
export const SOURCE_LABELS: Record<string, string> = {
  typed: 'typed on the room', fixed: "its function's count", density: "its function's area per person", default: "the rules' area per person",
  safe: 'a safe area', unknown: 'its function is not in the rules',
};

export function EgressPropertySection({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const [of, setOf] = useState<Of | null>(null);
  useEffect(() => {
    let live = true;
    void query<Of>('egress.of', { id: node.id }).then((r) => { if (live) setOf(r); });
    return () => { live = false; };
  }, [node.id, version]);
  if (!of) return null;
  const ids = sameKind(node);
  if (of.kind === 'door') return (
    <div className="prop-rows" data-testid="egress-door">
      <label className="field-line" title="A storey exit ends the travel on its storey; a final exit leads outside. A door that is not an escape door is left out.">
        <span className="eyebrow">Escape</span>
        <select data-field="egress-exit" value={of.exit ?? ''} onChange={(e) => void execute('egress.setExit', { ids, exit: e.target.value || null })}>
          <option value="">On the way (not an exit)</option>
          <option value="storey">Storey exit</option>
          <option value="final">Final exit</option>
          <option value="none">Not an escape door</option>
        </select>
      </label>
      <p className="muted small">Clear opening <span data-no-i18n>{mm(of.clearWidth)} × {mm(of.clearHeight)}</span>{of.least != null && <> · least <span data-no-i18n>{mm(of.least)}</span></>}</p>
    </div>
  );
  if (of.kind === 'room') return (
    <div className="prop-rows" data-testid="egress-room">
      <p className="small">Occupants: <strong data-no-i18n>{of.occupants ?? '—'}</strong> <span className="muted">({SOURCE_LABELS[of.source ?? 'unknown'] ?? of.source}{of.areaPerPerson != null && of.area != null ? <span data-no-i18n>: {of.area.toFixed(2)} m² / {of.areaPerPerson} m²</span> : null})</span></p>
      <label className="field-line" title="Empty: from its function in the rules">
        <span className="eyebrow">Persons, typed</span>
        <NumberField value={of.typed ?? null} min={0} max={100000} integer placeholder="from its function" onCommit={(n) => void execute('egress.setRoom', { ids, occupants: n })} />
      </label>
      <label className="row small" title="A protected lobby or the outside: it counts no one">
        <input type="checkbox" data-field="egress-safe" checked={!!of.safe} onChange={(e) => void execute('egress.setRoom', { ids, safe: e.target.checked })} />Safe area
      </label>
    </div>
  );
  return (
    <div className="prop-rows" data-testid="egress-stair">
      <label className="row small">
        <input type="checkbox" data-field="egress-protected" checked={!!of.protected} onChange={(e) => void execute('egress.setStair', { ids, protected: e.target.checked })} />Protected stair
      </label>
      <p className="muted small">Width <span data-no-i18n>{mm(of.width)}</span>{of.least != null && <> · least <span data-no-i18n>{mm(of.least)}</span></>}</p>
    </div>
  );
}

interface StoreyRow { id: string; name: string; rooms: number; occupants: number; unknownRooms: number; exits: { id: string; name: string; kind: string; clearWidth: number }[]; required: number | null; available: number; discounted: number; status: string; note: string | null }
interface Capacities {
  pack: string;
  classification: { fireClass: string | null; routeCategory: string | null; sprinklers: boolean; travel: { oneWay?: number; moreWays?: number; deadEnd?: number; note?: string } | null; fireClasses: string[]; routeCategories: string[] };
  discount: string;
  storeys: StoreyRow[];
}

export const STATUS_LABELS: Record<string, string> = { ok: 'Enough', short: 'Too narrow', noExits: 'No exit', empty: 'No occupants', notChecked: 'Not checked' };

function Pick({ value, options, field, onCommit }: { value: string | null; options: string[]; field: string; onCommit: (v: string) => void }) {
  const [text, setText] = useState(value ?? '');
  useEffect(() => setText(value ?? ''), [value]);
  return (
    <span className="cell-wrap">
      <input className="cell" list={`egress-${field}`} data-field={`egress-${field}`} value={text} style={{ width: 90 }} data-no-i18n
        onChange={(e) => setText(e.target.value)} onBlur={() => { if (text.trim() !== (value ?? '')) onCommit(text.trim()); }}
        onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
      <datalist id={`egress-${field}`}>{options.map((o) => <option key={o} value={o} />)}</datalist>
    </span>
  );
}

export function EgressDialog() {
  const version = useSession((s) => s.version);
  const nodes = useSession((s) => s.nodes);
  const close = () => useUi.setState({ dialog: null });
  const [cap, setCap] = useState<Capacities | null>(null);
  useEffect(() => {
    let live = true;
    void query<Capacities>('egress.capacities').then((r) => { if (live) setCap(r); });
    return () => { live = false; };
  }, [version]);
  const c = cap?.classification;
  const schedule = (kind: string, label: string) => void execute('architecture.createSchedule', { kind }).then((r) => { if (r) notify(`${label} made: it is in the project browser, under Schedules.`); });
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Escape capacities" data-testid="egress-dialog" onClick={(e) => e.stopPropagation()} style={{ width: 720 }}>
        <header className="dialog-head"><span className="panel-title">Escape capacities</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {!cap ? <p className="muted">Reading…</p> : <>
            <p className="muted small">The rules in use: <span data-no-i18n>{cap.pack}</span> (Manage → Rules → Escape routes). The values are indicative.</p>
            <h4 className="eyebrow">The building</h4>
            <div className="row wrap" data-testid="egress-classification">
              <label>Fire class <Pick field="fire-class" value={c!.fireClass} options={c!.fireClasses} onCommit={(v) => void execute('egress.setClassification', { fireClass: v })} /></label>
              <label>Route category <Pick field="route-category" value={c!.routeCategory} options={c!.routeCategories} onCommit={(v) => void execute('egress.setClassification', { routeCategory: v })} /></label>
              <label className="row small"><input type="checkbox" data-field="egress-sprinklers" checked={c!.sprinklers} onChange={(e) => void execute('egress.setClassification', { sprinklers: e.target.checked })} />Sprinklers</label>
            </div>
            {c!.travel
              ? <table className="layer-table" data-testid="egress-travel">
                <thead><tr><th>One way out</th><th>More ways out</th><th>Dead end</th></tr></thead>
                <tbody><tr>{[c!.travel.oneWay, c!.travel.moreWays, c!.travel.deadEnd].map((v, i) => <td key={i} data-no-i18n>{v != null ? `${v} m` : '—'}</td>)}</tr></tbody>
              </table>
              : <p className="muted small" data-testid="egress-travel">The rules give no travel limits for this class.</p>}
            <h4 className="eyebrow">Storeys</h4>
            <table className="layer-table" data-testid="egress-storeys">
              <thead><tr><th>Storey</th><th>Occupants</th><th>Exits</th><th>Required</th><th>Available</th><th>Status</th></tr></thead>
              <tbody>
                {cap.storeys.map((s) => (
                  <tr key={s.id} data-storey={s.id} className={s.status === 'short' || s.status === 'noExits' ? 'warn' : undefined}>
                    <td data-no-i18n>{s.name}</td>
                    <td><span data-no-i18n>{s.occupants}</span>{s.unknownRooms > 0 && <span className="muted small" data-no-i18n> (+{s.unknownRooms} ?)</span>}</td>
                    <td>{s.exits.length === 0 ? '—' : s.exits.map((e, i) => (
                      <button key={e.id} type="button" className="link-button" title="Select it" onClick={() => useUi.setState({ selected: [e.id] })} data-no-i18n>{i > 0 ? ', ' : ''}{nodes.get(e.id)?.name ?? e.name} {mm(e.clearWidth)}</button>))}</td>
                    <td data-no-i18n>{mm(s.required)}</td>
                    <td><span data-no-i18n>{mm(s.available)}</span>{s.discounted > 0 && <span className="muted small"> (−<span data-no-i18n>{mm(s.discounted)}</span>)</span>}</td>
                    <td>{STATUS_LABELS[s.status] ?? s.status}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <p className="muted small">Reachability and exit independence are not verified yet (stage 1): {cap.discount === 'largest' ? 'the widest exit of a storey with two or more is taken as blocked.' : 'every exit is counted, as the rules say.'} Mark the exits on the doors, the protected stairs and the safe areas in their properties.</p>
            <div className="row wrap">
              <button type="button" className="btn" data-field="egress-check" onClick={() => useUi.setState({ dialog: 'rules' })}><ListChecks size={13} />Check against rules…</button>
              <button type="button" className="btn" data-field="egress-schedule" onClick={() => schedule('escapeCapacities', 'Escape capacities')}><Table2 size={13} />Escape capacities schedule</button>
              <button type="button" className="btn" data-field="egress-loads" onClick={() => schedule('occupantLoads', 'Occupant loads')}><Table2 size={13} />Occupant loads schedule</button>
            </div>
          </>}
        </div>
      </div>
    </div>
  );
}

/** Architecture → Room → Escape capacities…: the building's classes, each storey's occupants against its exits. */
export const escapeCapacities: ToolDef = { id: 'architecture.escapeCapacities', label: 'Escape capacities', icon: DoorOpen, run: () => useUi.setState({ dialog: 'egress' }) };
