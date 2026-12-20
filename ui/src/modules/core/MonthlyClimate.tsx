/**
 * The monthly method of EN ISO 13788 § 6 (issue #262, stage 2) in the interface: the project's monthly climate in Manage → Thermal
 * settings (twelve months from January, the user's own values, pasted from a spreadsheet or typed; one undo step to save), and the
 * monthly block of a wall's, floor's or roof's Thermal section: the condensate month by month at each interface (g/m²), the most and
 * its month, whether it dries out within the year, the inner surface's mould check, and a chart of the amount. Worked out by the
 * engine (`thermal.condensationMonthly`), never stored.
 */

import { useEffect, useState } from 'react';
import { ClipboardPaste, Trash2 } from 'lucide-react';
import { execute, query, useSession } from '../../engine/session';
import { t } from '../../i18n';
import type { NodeDto } from '../../engine/protocol';
import {
  MONTHS, climateDraft, climateMonths, fmtGrams, interfaceLabel, monthlyBars, parseClimatePaste, wetInterfaces,
  type ClimateDraftRow, type CondensationCheck, type MonthlyCheck, type MonthlyClimate,
} from './thermal';

const COLUMNS = [
  { label: 'θe (°C)', title: 'The month’s mean outside temperature' },
  { label: 'φe (%)', title: 'The month’s mean outside relative humidity' },
  { label: 'θi (°C)', title: 'The inside temperature this month; empty: the design condition’s' },
  { label: 'φi (%)', title: 'The inside relative humidity this month; empty: the design condition’s' },
  { label: 'Days', title: 'The month’s days; empty: a common year’s' },
] as const;

/** Thermal settings → Monthly climate: a 12-row table from January, Paste, Save and Remove. */
export function MonthlyClimateEditor({ climate }: { climate: MonthlyClimate | null }) {
  const [rows, setRows] = useState<ClimateDraftRow[]>(() => climateDraft(climate));
  const [name, setName] = useState(climate?.name ?? '');
  const [problem, setProblem] = useState<{ month?: number; text: string } | null>(null);
  const kept = JSON.stringify([climate?.name ?? '', climateDraft(climate)]);
  useEffect(() => { setRows(climateDraft(climate)); setName(climate?.name ?? ''); setProblem(null); }, [kept]); // eslint-disable-line react-hooks/exhaustive-deps
  const dirty = JSON.stringify([name, rows]) !== kept;
  /** Pasted rows put from the given month down (a spreadsheet's column of twelve from January into the first). */
  const paste = (text: string, from: number, col = 0) => {
    const got = parseClimatePaste(text);
    if (!got.length) return false;
    // As wide as the widest row pasted: a single column pasted into a column fills that column only.
    const width = Math.max(...got.map((g) => g.reduce((w, c, k) => (c !== '' ? k + 1 : w), 0)));
    setRows((rs) => rs.map((r, i) => {
      const p = got[i - from];
      if (!p) return r;
      const next = [...r] as ClimateDraftRow;
      for (let k = 0; k < width && col + k < 5; k++) next[col + k] = p[k];
      return next;
    }));
    setProblem(null);
    return true;
  };
  const save = () => {
    const made = climateMonths(rows);
    if ('error' in made) { setProblem({ month: made.month, text: made.error }); return; }
    setProblem(null);
    void execute('thermal.setSettings', { climate: { name: name.trim() || null, months: made.months } });
  };
  return (
    <div className="monthly-climate" data-testid="monthly-climate" style={{ maxWidth: 520 }}>
      <div className="row" style={{ gap: 6, alignItems: 'center' }}>
        <input data-field="climate-name" placeholder="Name (station, source)" value={name} onChange={(e) => setName(e.target.value)} style={{ flex: 1 }} />
        <button type="button" className="btn" data-field="climate-paste" title="Paste twelve rows copied from a spreadsheet: θe, φe, then θi, φi and days if you have them"
          onClick={() => void navigator.clipboard?.readText().then((text) => { if (!paste(text, 0)) setProblem({ text: 'The clipboard holds no rows of numbers.' }); }).catch(() => setProblem({ text: 'The clipboard could not be read: paste into the first cell instead.' }))}>
          <ClipboardPaste size={13} /> <span>Paste</span>
        </button>
      </div>
      <table className="climate-table" data-testid="climate-table">
        <thead><tr><th>Month</th>{COLUMNS.map((c) => <th key={c.label} className="num" title={c.title}>{c.label}</th>)}</tr></thead>
        <tbody>
          {rows.map((r, i) => (
            <tr key={i} data-month={i + 1}>
              <td>{MONTHS[i]}</td>
              {r.map((v, k) => (
                <td key={k}><input className="cell num" inputMode="decimal" size={4} data-field={`climate-${i + 1}-${k}`} value={v}
                  placeholder={k >= 2 ? '–' : ''}
                  onPaste={(e) => { const text = e.clipboardData.getData('text'); if (/[\t\n;]/.test(text.trim()) && paste(text, i, k)) e.preventDefault(); }}
                  onChange={(e) => setRows((rs) => rs.map((row, j) => (j === i ? (row.map((c, kk) => (kk === k ? e.target.value : c)) as ClimateDraftRow) : row)))} /></td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
      {problem && <p className="error-text small" role="alert" data-testid="climate-problem">{problem.month && <><span>{MONTHS[problem.month - 1]}</span>: </>}<span>{problem.text}</span></p>}
      <div className="row" style={{ gap: 6, marginTop: 6 }}>
        <button type="button" className="btn primary" data-field="climate-save" disabled={!dirty} onClick={save}>Save climate</button>
        {climate && <button type="button" className="btn" data-field="climate-remove" title="The project keeps no monthly climate" onClick={() => void execute('thermal.setSettings', { climate: null })}><Trash2 size={13} /> <span>Remove</span></button>}
      </div>
      <p className="muted small">The monthly method of EN ISO 13788 (accumulation and drying over a year) in each wall, floor or roof’s Thermal section. Type your own monthly means, from your climate data or your national annex: Lapin ships none.</p>
    </div>
  );
}

const W = 260, H = 70;

/** The Thermal section's monthly block: shown once the project has a monthly climate. */
export function MonthlyCondensation({ node, check }: { node: NodeDto; check: CondensationCheck }) {
  const version = useSession((s) => s.version);
  const [has, setHas] = useState<boolean | null>(null);
  const [m, setM] = useState<MonthlyCheck | null>(null);
  useEffect(() => {
    let live = true;
    void query<{ climate?: MonthlyClimate | null }>('thermal.settings').then((s) => {
      if (!live) return;
      const yes = !!s?.climate;
      setHas(yes);
      if (!yes) { setM(null); return; }
      void query<MonthlyCheck>('thermal.condensationMonthly', { id: node.id }).then((r) => { if (live) setM(r ?? null); });
    });
    return () => { live = false; };
  }, [node.id, version]);
  if (has === false) {
    return <p className="muted small" data-testid="monthly-none"><span>Monthly method: type the project’s monthly climate in Manage → Thermal settings.</span></p>;
  }
  if (!m || !m.complete || m.months.length !== 12) return null;
  const wet = wetInterfaces(m);
  const g = monthlyBars(m, W, H);
  const mould = m.months.filter((r) => r.mouldRisk).map((r) => MONTHS[r.month - 1]);
  const at = (pos: number) => check.interfaces.find((i) => i.position === pos);
  return (
    <div className="condensation-monthly" data-testid="condensation-monthly">
      <h4 className="eyebrow" style={{ marginTop: 12 }}>Monthly method (EN ISO 13788 § 6)</h4>
      {m.climateName && <p className="muted small"><span>Climate:</span> {m.climateName}</p>}
      <div className="monthly-summary small">
        <p data-testid="monthly-max"><span>Most condensate</span>:{' '}
          {m.condenses
            ? <><strong className="num">{fmtGrams(m.maxAmount)}</strong> <span className="muted">g/m²</span> · <span>{MONTHS[(m.maxMonth ?? 1) - 1]}</span></>
            : <span>None in any month</span>}
        </p>
        {m.condenses && <p data-testid="monthly-dries" data-dries={m.driesOut ? "yes" : "no"}><span>Dries out within the year</span>:{' '}
          {m.driesOut ? <strong>Yes</strong> : <strong className="error-text">No: condensate builds up from year to year</strong>}</p>}
        <p data-testid="monthly-mould" title="EN ISO 13788 § 5: the inner surface's f_Rsi against mould's minimum, each month"><span>Mould risk</span>:{' '}
          {mould.length ? <strong className="error-text">{mould.join(', ')}</strong> : <span>No month</span>}</p>
      </div>
      {m.condenses && (
        <svg className="glaser-chart" viewBox={`-30 -10 ${W + 36} ${H + 24}`} width="100%" role="img" aria-label={t('Condensate at the end of each month (g/m²)')} data-testid="monthly-chart">
          <line x1={0} x2={W} y1={H} y2={H} stroke="var(--ink-muted)" strokeWidth={1} />
          <text x={-4} y={4} textAnchor="end" fontSize={8} fill="var(--ink-muted)">{fmtGrams(g.top)}</text>
          <text x={-4} y={H} textAnchor="end" fontSize={8} fill="var(--ink-muted)">0</text>
          <text x={W} y={-3} textAnchor="end" fontSize={8} fill="var(--ink-muted)">g/m²</text>
          {g.bars.map((b) => (
            <g key={b.month}>
              {b.h > 0 && <path d={`M${b.x},${H}V${b.y + Math.min(3, b.h)}q0,-${Math.min(3, b.h)} ${Math.min(3, b.w / 2)},-${Math.min(3, b.h)}H${b.x + b.w - Math.min(3, b.w / 2)}q${Math.min(3, b.w / 2)},0 ${Math.min(3, b.w / 2)},${Math.min(3, b.h)}V${H}Z`} fill="var(--accent)" data-month={b.month} />}
              <rect x={b.x - 1} y={0} width={b.w + 2} height={H} fill="transparent"><title>{`${t(MONTHS[b.month - 1])}: ${fmtGrams(b.amount)} g/m²`}</title></rect>
              <text x={b.x + b.w / 2} y={H + 10} textAnchor="middle" fontSize={7} fill="var(--ink-muted)">{t(MONTHS[b.month - 1])}</text>
            </g>
          ))}
        </svg>
      )}
      <table className="thermal-layers" data-testid="monthly-table">
        <thead><tr>
          <th>Month</th><th className="num">θe</th><th className="num">φe</th>
          {wet.map((k) => <th key={k} className="num" title={at(k) ? interfaceLabel(check, at(k)!) : ''}>{at(k) ? interfaceLabel(check, at(k)!) : k} (g/m²)</th>)}
          {wet.length !== 1 && <th className="num">Total (g/m²)</th>}
          <th className="num" title="The inner surface's f_Rsi against mould's minimum">f_Rsi</th>
        </tr></thead>
        <tbody>
          {m.months.map((r) => (
            <tr key={r.month} data-month={r.month} data-wet={r.amount > 0 ? 'true' : 'false'}>
              <td style={{ whiteSpace: 'nowrap' }}>{MONTHS[r.month - 1]}{m.startMonth === r.month && <span className="muted small" title="The cycle starts in the first month that condenses"> ▸</span>}</td>
              <td className="num">{r.conditions.thetaE.toFixed(1)}</td>
              <td className="num">{Math.round(r.conditions.rhE)}</td>
              {wet.map((k) => <td key={k} className="num">{fmtGrams(r.perInterface[k] ?? 0)}</td>)}
              {wet.length !== 1 && <td className="num">{fmtGrams(r.amount)}</td>}
              <td className="num">{r.fRsi != null ? r.fRsi.toFixed(3) : '–'}{r.mouldRisk && <strong> !</strong>}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <p className="muted small"><span>The cycle starts in the first month that condenses (▸); condensate at an interface evaporates in the months that dry it.</span></p>
    </div>
  );
}
