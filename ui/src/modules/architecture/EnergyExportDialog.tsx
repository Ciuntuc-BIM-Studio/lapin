/**
 * File → Export → Energy model… (GitHub issue #25, docs/energy-export.md): the project's rooms as a thermal model for OpenStudio
 * and EnergyPlus — gbXML (0.37) or an EnergyPlus IDF of geometry and constructions. The engine works out each room's
 * second-level space boundaries (walls, floors and roofs split per adjacent room, against outside air or the ground), the
 * windows and doors on them, the constructions from the layers with each material's λ, ρ and c; the pre-flight check lists
 * the rooms not closed, the surfaces without materials and the missing thermal data before the file is written.
 */

import { backdropClose } from '../../shell/Dialog';
import { useEffect, useMemo, useState } from 'react';
import { X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { engine, query, useSession } from '../../engine/session';
import { projectTitle, saveFile } from '../../engine/files';
import { LONG_TIMEOUT_MS } from '../../engine/client';

interface EnergySurvey { storeys: { id: string; name: string; elevation: number; rooms: number }[] }
interface EnergyIssue { kind: string; id: string | null; name: string; text: string; blocking: boolean }
interface EnergyReport { counts: Record<string, number>; issues: EnergyIssue[]; ready: boolean; blocking: boolean }

const COUNTS: [string, string, string?][] = [['spaces', 'Spaces'], ['surfaces', 'Surfaces'], ['openings', 'Windows and doors'], ['constructions', 'Constructions'], ['materials', 'Materials'], ['floorArea', 'Floor area', 'm²'], ['glazedArea', 'Glazed area', 'm²']];

/** The check's groups, in the order shown: what the user should put right first. */
const KINDS: [string, string][] = [
  ['roomOpen', 'Rooms not closed'],
  ['noMaterial', 'Surfaces without materials'],
  ['noThermal', 'Missing thermal data (λ)'],
  ['noMass', 'No density or specific heat (written without thermal mass)'],
  ['opening', 'Windows and doors'],
  ['indicative', 'Lapin\'s indicative values used (check them)'],
  ['note', 'Notes'],
];

/** The check's notes about the whole project, by their text's start: said in the interface's words. */
function projectNote(i: EnergyIssue): string {
  if (i.kind === 'noRooms') return 'The project has no rooms: place rooms inside the walls, the energy model is made from them.';
  if (i.kind === 'opening') return 'Windows in walls no room touches are left out.';
  if (i.text.startsWith('Rooms meeting')) return 'Rooms on a room separation line share an open side.';
  return i.text;
}

export function EnergyExportDialog() {
  const path = useSession((s) => s.doc?.path ?? null);
  const [survey, setSurvey] = useState<EnergySurvey | null>(null);
  const [offStoreys, setOffStoreys] = useState<Set<string>>(new Set());
  const [format, setFormat] = useState<'gbxml' | 'idf'>('gbxml');
  const [report, setReport] = useState<EnergyReport | null>(null);
  const [busy, setBusy] = useState(false);
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => { void query<EnergySurvey>('architecture.energySurvey').then(setSurvey); }, []);
  const storeys = useMemo(() => survey?.storeys.filter((s) => s.rooms > 0) ?? [], [survey]);
  const args = useMemo(() => ({
    format,
    ...(offStoreys.size ? { storeys: storeys.filter((s) => !offStoreys.has(s.id)).map((s) => s.id) } : {}),
  }), [format, storeys, offStoreys]);
  useEffect(() => {
    if (!survey) return;
    let live = true;
    void query<EnergyReport>('architecture.energyPreview', args).then((r) => { if (live) setReport(r); });
    return () => { live = false; };
  }, [args, survey]);
  const toggle = (id: string) => {
    const next = new Set(offStoreys);
    if (next.has(id)) next.delete(id); else next.add(id);
    setOffStoreys(next);
  };
  const run = async () => {
    setBusy(true);
    try {
      const r = await engine.call<{ name: string; data: string }>('doc.query', { name: 'architecture.energyExport', args }, { timeoutMs: LONG_TIMEOUT_MS });
      const bytes = Uint8Array.from(atob(r.data), (c) => c.charCodeAt(0));
      const saved = await saveFile(bytes, `${projectTitle(path)}.${format === 'idf' ? 'idf' : 'xml'}`, format === 'idf' ? 'text/plain' : 'application/xml');
      if (saved) { notify(`Exported ${saved}.`); close(); }
    } catch (e) {
      notify(e instanceof Error ? e.message : String(e));
    }
    setBusy(false);
  };
  const general = report?.issues.filter((i) => !i.id) ?? [];
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog import-ifc jg-export energy-export" role="dialog" aria-label="Export energy model" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head">
          <span className="panel-title">Export energy model</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body exchange-options">
          <p className="muted small">The rooms as a thermal model for OpenStudio and EnergyPlus: their walls, floors and roofs split per adjacent room, the windows and doors on them, the constructions from the layers with each material&apos;s thermal data.</p>
        </div>
        <div className="dialog-body split">
          <div>
            <strong>Storeys</strong>
            {!survey ? <p className="muted">Reading the project…</p> : storeys.length === 0 ? <p className="muted">No rooms yet.</p> : storeys.map((s) => (
              <label key={s.id} className="check-line"><input type="checkbox" checked={!offStoreys.has(s.id)} onChange={() => toggle(s.id)} /> <span data-no-i18n>{s.name}</span> <span className="muted small">{s.rooms}</span></label>
            ))}
          </div>
          <div>
            <strong>Format</strong>
            <label className="check-line"><input type="radio" name="energy-format" data-testid="energy-format-gbxml" checked={format === 'gbxml'} onChange={() => setFormat('gbxml')} /> gbXML (OpenStudio and most energy tools)</label>
            <label className="check-line"><input type="radio" name="energy-format" data-testid="energy-format-idf" checked={format === 'idf'} onChange={() => setFormat('idf')} /> EnergyPlus IDF (geometry and constructions)</label>
          </div>
        </div>
        <div className="dialog-body jg-report" data-testid="energy-report">
          {!report ? <p className="muted">Checking…</p> : (
            <>
              <div className="jg-counts">
                {COUNTS.map(([k, label, unit]) => <span key={k} className="jg-count"><strong>{report.counts[k] ?? 0}{unit ? ` ${unit}` : ''}</strong> <span className="muted small">{label}</span></span>)}
              </div>
              <p className={report.blocking ? 'jg-bad' : report.ready ? 'jg-good' : 'jg-warn'}>
                {report.blocking ? 'There is nothing to export yet.' : report.ready ? 'Every room is closed and every layer has its thermal data.' : 'It can be exported as it is; check these first:'}
              </p>
              {general.length > 0 && <ul className="jg-list">{general.map((i) => <li key={i.kind + i.text}>{projectNote(i)}</li>)}</ul>}
              {KINDS.map(([kind, label]) => {
                const items = report.issues.filter((i) => i.kind === kind && i.id);
                if (items.length === 0) return null;
                const names = [...new Set(items.map((i) => i.name))];
                return (
                  <div key={kind} data-kind={kind}>
                    <p className="muted small">{label}</p>
                    <ul className="jg-list">{names.slice(0, 12).map((n) => (
                      <li key={n} title={items.filter((i) => i.name === n).map((i) => i.text).join('\n')}><strong data-no-i18n>{n}</strong></li>
                    ))}</ul>
                    {names.length > 12 && <p className="muted small">+{names.length - 12}</p>}
                  </div>
                );
              })}
            </>
          )}
        </div>
        <footer className="dialog-foot">
          <span className="grow" />
          <button type="button" className="btn" onClick={close}>Cancel</button>
          <button type="button" className="btn primary" disabled={busy || !report || report.blocking} onClick={() => void run()}>{busy ? 'Exporting…' : 'Export'}</button>
        </footer>
      </div>
    </div>
  );
}
