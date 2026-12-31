/**
 * The dome and panelled-shell configurator (docs/plan-studio-domes.md, decision 1138): the shell, the net, the planarity
 * correction, the members, the panels, the fill rule and an entrance, beside the engine's preview of the dome these settings
 * build (plan, section, 3D: the same code as the element) and its numbers (cells by fill, areas, members, nodes, distinct panels,
 * planarity before and after). A new dome is placed by a click (its base's middle); one made before is changed in place: its own
 * settings on it, the system's on its type, the same parts and GlobalIds while the cells stay.
 */

import { useEffect, useMemo, useState } from 'react';
import { CircleDot, MousePointerClick, X } from 'lucide-react';
import { backdropClose } from '../../../shell/Dialog';
import { LengthField, NumberField } from '../../../shell/cells';
import { useUi } from '../../../app/store';
import { execute, query, useSession } from '../../../engine/session';
import { activate } from '../../../platform/modules';
import { TypePreview } from '../../core/TypePreview';
import { choiceText, fullSpec, PANEL_KINDS, shownGroups, specOut, useDomeDialog, valenceText, type DomeField, type DomeReport, type DomeSpec } from './domeModel';
import { pickDomeCells, placeDome } from './domeTools';

export function useDomeDefaults(): DomeSpec {
  const info = useSession((s) => s.info?.catalogs);
  return (info?.['studio.dome'] as DomeSpec | undefined) ?? {};
}

const fmt = (n: number | undefined, d = 2) => (typeof n === 'number' ? n.toFixed(d) : '–');

function Field({ f, full, choices, set }: { f: DomeField; full: DomeSpec; choices: string[]; set: (patch: DomeSpec) => void }) {
  const v = full[f.key];
  switch (f.kind) {
    case 'choice':
      return (
        <select value={String(v ?? '')} data-field={`dome-${f.key}`} onChange={(e) => set({ [f.key]: e.target.value })}>
          {choices.map((c) => <option key={c} value={c}>{choiceText(f.key, c)}</option>)}
        </select>
      );
    case 'bool':
      return <input type="checkbox" data-field={`dome-${f.key}`} checked={v !== false} onChange={(e) => set({ [f.key]: e.target.checked })} />;
    case 'text':
      return <input data-field={`dome-${f.key}`} defaultValue={String(v ?? '')} key={String(v ?? '')} onBlur={(e) => set({ [f.key]: e.target.value.trim() || null })} />;
    case 'length':
      return <LengthField testId={`dome-${f.key}`} metres={typeof v === 'number' ? v : null} min={f.min} max={f.max} onCommit={(m) => set({ [f.key]: m })} />;
    default:
      return <NumberField testId={`dome-${f.key}`} value={typeof v === 'number' ? v : null} min={f.min} max={f.max} integer={f.integer} suffix={f.suffix} onCommit={(n) => set({ [f.key]: n })} />;
  }
}

export function DomeReportList({ r }: { r: DomeReport | null }) {
  if (!r) return null;
  const k = r.byKind;
  return (
    <dl className="fields small" data-testid="dome-report">
      <dt>Cells</dt><dd data-no-i18n>{r.cells ?? '–'}{k ? ` (${k.glass} · ${k.opaque} · ${k.open} · ${k.vent})` : ''}</dd>
      <dt>Glass · opaque</dt><dd data-no-i18n>{fmt(r.glassArea)} m² · {fmt(r.opaqueArea)} m²</dd>
      <dt>Members</dt><dd data-no-i18n>{r.members ?? '–'} · {fmt(r.memberLength)} m · {r.section ?? ''}</dd>
      <dt>Nodes by valence</dt><dd data-no-i18n>{r.nodes ?? '–'} ({valenceText(r.valences)})</dd>
      <dt>Distinct panels</dt><dd data-no-i18n>{r.distinctPanels ?? '–'}</dd>
      <dt>Footprint · surface</dt><dd data-no-i18n>{fmt(r.footprint)} m² · {fmt(r.surfaceArea)} m²</dd>
      <dt>Enclosed volume</dt><dd data-no-i18n>{fmt(r.volume)} m³</dd>
      <dt>Planarity before → after</dt><dd data-no-i18n data-testid="dome-planarity">{fmt(r.planarityBefore, 3)} → {fmt(r.planarityAfter, 4)} mm</dd>
      <dt>Farthest off the shell</dt><dd data-no-i18n>{fmt(r.shellGap, 1)} mm</dd>
    </dl>
  );
}

export function DomeDialog() {
  const defaults = useDomeDefaults();
  const nodes = useSession((s) => s.nodes);
  const { id, spec } = useDomeDialog();
  const editing = id ? nodes.get(id) : undefined;
  const full = useMemo(() => fullSpec(defaults, spec), [defaults, spec]);
  const groups = useMemo(() => shownGroups(full), [full]);
  const choices = (defaults.choices ?? {}) as Record<string, string[]>;
  const [report, setReport] = useState<DomeReport | null>(null);
  const out = JSON.stringify(specOut(spec));
  useEffect(() => {
    let live = true;
    const t = setTimeout(() => { void query<DomeReport>('studio.domeReport', { spec: JSON.parse(out) }).then((r) => { if (live) setReport(r); }); }, 200);
    return () => { live = false; clearTimeout(t); };
  }, [out]);
  const set = (patch: DomeSpec) => useDomeDialog.setState({ spec: { ...spec, ...patch } });
  const close = () => useUi.setState({ dialog: null });
  const apply = async () => { if (id) await execute('studio.updateDome', { id, spec: specOut(spec) }); };
  const previewSpec = useMemo(() => specOut(spec), [spec]);

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Dome or panelled shell" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" data-dialog="dome">
        <header className="dialog-head">
          <span className="panel-title">Dome or panelled shell{editing && <span data-no-i18n> · {editing.name}</span>}</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <div>
            <p className="eyebrow">Measured</p>
            <DomeReportList r={report} />
            {report && report.problems.length > 0 && <ul className="muted small" data-testid="dome-problems">{report.problems.map((p) => <li key={p} data-no-i18n>{p}</li>)}</ul>}
            {report && report.notes.length > 0 && <ul className="muted small">{report.notes.map((p) => <li key={p} data-no-i18n>{p}</li>)}</ul>}
            <p className="muted small">Quantities are indicative.</p>
          </div>
          <div className="type-edit configurator-edit" data-testid="dome-edit">
            <div className="configurator-grid">
              <dl className="fields">
                {groups.map((g) => (
                  <div key={g.label} style={{ display: 'contents' }}>
                    <dt className="section-dt">{g.label}</dt><dd />
                    {g.fields.map((f) => (
                      <div key={f.key} data-param={f.key} style={{ display: 'contents' }}>
                        <dt>{f.label}</dt>
                        <dd><Field f={f} full={full} choices={f.key === 'fillKind' || f.key === 'fillOther' ? [...PANEL_KINDS] : choices[f.key] ?? []} set={set} /></dd>
                      </div>
                    ))}
                  </div>
                ))}
              </dl>
              <TypePreview typeClass="LapinDome" type={previewSpec} caption="Drawn by the engine: the dome as these settings build it." />
            </div>
            <div className="row" style={{ gap: 6, justifyContent: 'flex-end', marginTop: 8 }}>
              {editing ? (
                <>
                  <button type="button" className="btn" data-action="dome-pick-cells" onClick={() => { close(); activate(pickDomeCells); }}><MousePointerClick size={13} /> Pick cells…</button>
                  <button type="button" className="btn primary" data-action="dome-apply" onClick={() => void apply()}>Apply</button>
                </>
              ) : (
                <button type="button" className="btn primary" data-action="dome-place" onClick={() => { close(); activate(placeDome); }} title="Click the middle of its base"><CircleDot size={13} /> Place…</button>
              )}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
