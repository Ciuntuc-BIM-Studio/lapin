/**
 * Convert to MEP runs (in-app idea #301, decisions 3330–3335): the ducts, pipes and cables an IFC file brought as references,
 * read by the engine as runs (`mep.convertPreview`): each one's section, its ends' heights over its storey, its system, and what
 * keeps it a reference (a transition, a hollow or turned section) or is only flagged (a port whose other side is not in the
 * project). The centrelines show in the 3D view while the dialog is open (ConvertRuns3D). Convert makes the convertible ones
 * runs in one step (`mep.convertToRuns`); those the engine puts back (their body differs from the file's) are listed.
 */

import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { backdropClose } from '../../shell/Dialog';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { formatLength } from '../../engine/unitsStore';
import { useConvertLines, type Xyz } from './convertLines';

/** One element as the engine read it (RunConversion.Reading.ToJson). */
export interface ConvertItem {
  id: string; name: string | null; class: string; kind: 'segment' | 'fitting'; tag: string | null; chain: number;
  status: 'convert' | 'review' | 'keep';
  start?: Xyz; end?: Xyz; startElevation?: number; endElevation?: number; vertical?: boolean; slope?: number | null;
  shape?: 'round' | 'rectangular'; diameter?: number; width?: number; height?: number;
  system?: { name: string; service: string; assumed: boolean } | null;
  review: string[]; notes: string[];
}
export interface ConvertPreview { items: ConvertItem[]; convert: number; review: number; fittings: number; flagged: number; chains: number }
interface Kept { id: string; name: string | null; reason: string | null; detail?: string }

/** A section as a size: Ø200, 400×200 (millimetres). */
export function sectionText(i: ConvertItem): string {
  const mm = (m: number) => String(Math.round(m * 1000));
  if (i.shape === 'round' && i.diameter) return `Ø${mm(i.diameter)}`;
  if (i.shape === 'rectangular' && i.width && i.height) return `${mm(i.width)}×${mm(i.height)}`;
  return '';
}

const STATUS: Record<ConvertItem['status'], string> = { convert: 'Converts', review: 'To review', keep: 'Stays a reference' };

export function ConvertRunsDialog() {
  const version = useSession((s) => s.version);
  const [ids] = useState(() => useUi.getState().selected.slice());
  const [preview, setPreview] = useState<ConvertPreview | null>(null);
  const [kept, setKept] = useState<Kept[]>([]);
  const [busy, setBusy] = useState(false);
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => {
    let live = true;
    void query<ConvertPreview>('mep.convertPreview', ids.length ? { ids } : {}).then((r) => {
      if (!live) return;
      setPreview(r);
      useConvertLines.setState({ lines: (r?.items ?? []).filter((i) => i.start && i.end).map((i) => ({ a: i.start!, b: i.end!, status: i.status })) });
    });
    return () => { live = false; };
  }, [version, ids]);
  useEffect(() => () => useConvertLines.setState({ lines: [] }), []);
  const convert = async () => {
    setBusy(true);
    const r = await execute('mep.convertToRuns', ids.length ? { ids } : {}) as { converted: { id: string }[]; kept: Kept[] } | null;
    setBusy(false);
    if (!r) return;
    setKept(r.kept ?? []);
    const made = (r.converted ?? []).map((c) => c.id);
    if (made.length) useUi.setState({ selected: made, selection: made[0] });
  };
  const items = preview?.items ?? [];
  const height = (v?: number) => (v === undefined ? '' : formatLength(v));
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Convert to MEP runs" data-testid="mep-convert-runs" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Convert to MEP runs</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">Ducts, pipes and cables brought from an IFC file as references, read as runs: the selected ones, or all when none is selected. Each keeps its id, tag, properties and system.</p>
          {preview && items.length === 0 && <p>Nothing to convert: select ducts, pipes or cables brought from an IFC file.</p>}
          {items.length > 0 && (
            <>
              <p className="small">
                <b data-testid="convert-count">{preview!.convert}</b> <span>Converts</span> · <b>{preview!.review}</b> <span>To review</span> · <b>{preview!.fittings}</b> <span>Stays a reference</span> · <span className="muted">Shown in the 3D view.</span>
              </p>
              <table className="grid">
                <thead><tr><th>Chain</th><th>Name</th><th>Section</th><th>Start</th><th>End</th><th>System</th><th>Status</th></tr></thead>
                <tbody>
                  {items.map((i) => (
                    <tr key={i.id} data-status={i.status} onClick={() => useUi.setState({ selected: [i.id], selection: i.id })}>
                      <td className="num">{i.chain}</td>
                      <td>{i.name ?? i.class}{i.tag ? <span className="muted"> {i.tag}</span> : null}</td>
                      <td>{sectionText(i)}</td>
                      <td className="num">{height(i.startElevation)}</td>
                      <td className="num">{height(i.endElevation)}{i.vertical ? <span className="muted"> <span>Vertical</span></span> : null}</td>
                      <td>{i.system ? <>{i.system.name}{i.system.assumed ? <span className="muted"> (<span>assumed</span>)</span> : null}</> : null}</td>
                      <td>
                        <span className={i.status === 'convert' ? '' : 'muted'}>{STATUS[i.status]}</span>
                        {[...i.review, ...i.notes].map((t) => <div key={t} className={`small ${i.review.includes(t) ? 'warn' : 'muted'}`}>{t}</div>)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </>
          )}
          {kept.some((k) => k.reason === "differs from the file's body") && (
            <>
              <p className="panel-title">Left as references</p>
              <ul className="small">{kept.filter((k) => k.reason === "differs from the file's body").map((k) => <li key={k.id}>{k.name ?? k.id}: <span>{k.reason}</span> ({k.detail})</li>)}</ul>
            </>
          )}
        </div>
        <footer className="dialog-foot">
          <button type="button" className="btn" onClick={close}>Close</button>
          <button type="button" className="btn primary" data-testid="convert-runs-apply" disabled={busy || !preview || preview.convert === 0} onClick={() => void convert()}>Convert</button>
        </footer>
      </div>
    </div>
  );
}
