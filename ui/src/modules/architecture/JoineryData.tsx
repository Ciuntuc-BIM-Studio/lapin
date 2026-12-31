/**
 * A type's data as free text, on a type or on some elements, whose own value then wins over the type's. They are the user's
 * parameters (the schedules, the tags and the properties panel read them as any), a fire rating in IFC's common set, the rest
 * in a set of Lapin's. A door's or window's (report #76): U-value, g-value, safety glass, fire rating, fittings. A wall's
 * (forum topic 411, decision 1670): U-value (empty: the one worked out from its layers, forum topic 412), Rw, fire rating,
 * vapour control. Both with parameters of the user's own.
 */

import { useEffect, useState } from 'react';
import { Database, Plus, Trash2, X } from 'lucide-react';
import { execute, query } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';

interface DataField { key: string; name: string; label: string; hint: string }

/** One kind of data: its set in IFC, its fixed fields, which common sets hold the fire rating, its command and its words. */
export interface DataKind {
  set: string;
  fields: readonly DataField[];
  common: RegExp;
  command: string;
  title: string;
  aria: string;
  note: string;
  /** Whether an empty U-value shows the one worked out from the layers (`thermal.of`). */
  workedOutU?: boolean;
}

export const DATA_FIELDS = [
  { key: 'uValue', name: 'U-value', label: 'U-value', hint: 'W/m²K: a number is written to IFC as ThermalTransmittance, any text is kept as it is' },
  { key: 'gValue', name: 'g-value', label: 'g-value', hint: 'The glazing’s solar factor, e.g. 0.52' },
  { key: 'safetyGlass', name: 'Safety glass', label: 'Safety glass', hint: 'Free text, e.g. laminated inside, tempered both sides' },
  { key: 'fireRating', name: 'FireRating', label: 'Fire rating', hint: 'Free text, e.g. EI 30, EI2 60-C5' },
  { key: 'fittings', name: 'Fittings', label: 'Fittings', hint: 'Hinges, locks, handles, closers' },
] as const;

export const JOINERY_DATA: DataKind = {
  set: 'Lapin_Joinery',
  fields: DATA_FIELDS,
  common: /^Pset_(Door|Window)Common$/,
  command: 'architecture.setJoineryData',
  title: 'U-value, g-value, safety glass, fire rating, fittings and parameters of your own',
  aria: 'Door and window data',
  note: 'Free text. In the schedules and in tags as {U-value}, {Fire rating}…; in IFC the fire rating and a U-value that is a number are Pset_WindowCommon / Pset_DoorCommon’s, the rest is in Lapin_Joinery.',
};

export const WALL_DATA: DataKind = {
  set: 'Lapin_Wall',
  fields: [
    { key: 'uValue', name: 'U-value', label: 'U-value', hint: 'W/m²K. Empty: the value worked out from the layers, shown greyed; a number typed here wins in tags and in IFC’s ThermalTransmittance' },
    { key: 'rw', name: 'Rw', label: 'Sound reduction Rw', hint: 'Weighted sound reduction index, e.g. 52 dB' },
    { key: 'fireRating', name: 'FireRating', label: 'Fire rating', hint: 'Free text, e.g. REI 60, EI 90, A2-s1,d0' },
    { key: 'vapourControl', name: 'Vapour control', label: 'Vapour control', hint: 'Free text, e.g. vapour barrier inside, sd ≥ 100 m' },
  ],
  common: /^Pset_WallCommon$/,
  command: 'architecture.setWallData',
  title: 'U-value, Rw, fire rating, vapour control and parameters of your own',
  aria: 'Wall data',
  note: 'Free text. In the schedules and in tags as {U-value}, {Rw}, {Fire rating}…; in IFC the fire rating and a U-value that is a number are Pset_WallCommon’s, Rw is also its AcousticRating, the rest is in Lapin_Wall.',
  workedOutU: true,
};

interface Stored { name: string; value?: unknown; pset?: string }
const paramsOf = (n: NodeDto | undefined): Stored[] => (Array.isArray(n?.props.params) ? n!.props.params as unknown as Stored[] : []);
const text = (p: Stored | undefined): string => (p?.value == null ? '' : String(p.value));

/** The data an entity holds itself: the fixed fields by key, and the extras in order (a door's or window's unless told). */
export function dataOf(n: NodeDto | undefined, kind: DataKind = JOINERY_DATA): { fixed: Record<string, string>; extras: { name: string; value: string }[] } {
  const list = paramsOf(n);
  const squash = (s: string) => s.replace(/[^\p{L}\p{N}]/gu, '').toLowerCase();
  const fixed: Record<string, string> = {};
  for (const f of kind.fields) fixed[f.key] = text(list.find((p) => squash(p.name) === squash(f.name) && (f.key === 'fireRating' ? kind.common.test(p.pset ?? '') : p.pset === kind.set)));
  const extras = list.filter((p) => p.pset === kind.set && !kind.fields.some((f) => squash(f.name) === squash(p.name))).map((p) => ({ name: p.name, value: text(p) }));
  return { fixed, extras };
}

interface DataProps { type?: NodeDto | null; ids?: string[]; typeNode?: NodeDto | null; own?: NodeDto }

/** The "Data…" button and, when pressed, its box. `type`: editing a type; else `ids`, elements whose own value wins over `typeNode`'s. */
export function TypeDataButton({ kind, ...props }: DataProps & { kind: DataKind }) {
  const [open, setOpen] = useState(false);
  return (
    <>
      <button type="button" className="btn" data-testid={kind === JOINERY_DATA ? 'joinery-data' : 'wall-data'} title={kind.title} onClick={() => setOpen(true)}><Database size={14} />Data…</button>
      {open && <DataDialog kind={kind} {...props} onClose={() => setOpen(false)} />}
    </>
  );
}

/** A door's or window's data (report #76). */
export const JoineryDataButton = (props: DataProps) => <TypeDataButton kind={JOINERY_DATA} {...props} />;

/** A wall's or a wall type's data (forum topic 411). */
export const WallDataButton = (props: DataProps) => <TypeDataButton kind={WALL_DATA} {...props} />;

/** A U-value as the dialog shows it greyed: three decimals. */
export const uText = (u: number | null | undefined): string => (typeof u === 'number' && Number.isFinite(u) ? u.toFixed(3) : '');

function DataDialog({ kind, type, ids, typeNode, own, onClose }: DataProps & { kind: DataKind; onClose: () => void }) {
  const onType = Boolean(type);
  const held = dataOf(onType ? type! : own, kind);
  const inherited = onType ? null : dataOf(typeNode ?? undefined, kind);
  const [fixed, setFixed] = useState<Record<string, string>>(held.fixed);
  const [extras, setExtras] = useState(held.extras);
  // The U-value its layers give (EN ISO 6946), greyed in an empty field: what tags and IFC take while nothing is typed.
  const [workedOut, setWorkedOut] = useState('');
  const subject = onType ? type?.id : own?.id;
  useEffect(() => {
    if (!kind.workedOutU || !subject) return;
    let live = true;
    void query<{ u?: number | null }>('thermal.of', { id: subject }).then((r) => { if (live) setWorkedOut(uText(r?.u)); }).catch(() => undefined);
    return () => { live = false; };
  }, [kind.workedOutU, subject]);
  const save = async () => {
    // An element keeps only what differs from its type's; the rest falls back to it.
    const data: Record<string, string> = {};
    for (const f of kind.fields) data[f.key] = inherited && fixed[f.key] === inherited.fixed[f.key] ? '' : fixed[f.key]!.trim();
    const args = { data, extras: extras.filter((x) => x.name.trim()).map((x) => ({ name: x.name.trim(), value: x.value })) };
    await execute(kind.command, onType ? { typeId: type!.id, ...args } : { ids, ...args });
    onClose();
  };
  const placeholder = (key: string) => inherited?.fixed[key] || (key === 'uValue' ? workedOut : '');
  return (
    <div className="dialog-backdrop" role="dialog" aria-label={kind.aria} style={{ zIndex: 60 }}>
      <div className="dialog">
        <header className="dialog-head">
          <span className="panel-title">{onType ? 'Data of the type' : 'Data of the selected'}</span>
          <button type="button" className="icon" onClick={onClose} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <div className="joinery-form" data-testid={kind === JOINERY_DATA ? 'joinery-data-form' : 'wall-data-form'}>
            {kind.fields.map((f) => (
              <label key={f.key} className="field-line" title={f.hint}><span className="eyebrow">{f.label}</span>
                <input data-field={f.key} value={fixed[f.key]} placeholder={placeholder(f.key)} onChange={(e) => setFixed({ ...fixed, [f.key]: e.target.value })} />
              </label>
            ))}
            <p className="eyebrow">More data</p>
            {extras.map((x, i) => (
              <div key={i} className="row" data-testid="joinery-extra">
                <input data-field="extra-name" value={x.name} placeholder="Name" onChange={(e) => setExtras(extras.map((y, j) => (j === i ? { ...y, name: e.target.value } : y)))} />
                <input data-field="extra-value" value={x.value} placeholder="Value" onChange={(e) => setExtras(extras.map((y, j) => (j === i ? { ...y, value: e.target.value } : y)))} />
                <button type="button" className="icon" title="Remove" aria-label="Remove" onClick={() => setExtras(extras.filter((_, j) => j !== i))}><Trash2 size={13} /></button>
              </div>
            ))}
            <button type="button" className="btn" data-testid="joinery-extra-add" onClick={() => setExtras([...extras, { name: '', value: '' }])}><Plus size={13} />Add data</button>
            <p className="muted small">{kind.note}</p>
          </div>
          <div className="row joinery-actions">
            <span className="grow" />
            <button type="button" className="btn" onClick={onClose}>Cancel</button>
            <button type="button" className="btn primary" data-testid="joinery-data-save" onClick={() => void save()}>Save data</button>
          </div>
        </div>
      </div>
    </div>
  );
}
