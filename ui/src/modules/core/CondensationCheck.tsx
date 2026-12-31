/**
 * The Glaser check in a wall's, floor's or roof's Thermal section (issue #262, EN ISO 13788 § 6): the design condition (the type's own,
 * else the project's, else Lapin's indicative one), whether vapour condenses inside and how much, the inner surface's f_Rsi against
 * mould's f_Rsi,min, a p / p_sat diagram over the layers' sd and the interfaces' table. Worked out by the engine (`thermal.condensation`).
 */

import { useEffect, useState } from 'react';
import { RotateCcw } from 'lucide-react';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { sameKind } from '../../shell/params';
import { MonthlyCondensation } from './MonthlyClimate';
import { fmtPa, fmtRate, fmtTheta, glaserPaths, interfaceLabel, parseSigned, type CondensationCheck as Check, type CondensationConditions } from './thermal';

const W = 260, H = 120;

function ConditionBox({ value, field, digits, onCommit, disabled }: { value: number; field: keyof CondensationConditions; digits: number; onCommit: (v: number) => void; disabled?: boolean }) {
  const show = (v: number) => String(Number(v.toFixed(digits)));
  const [text, setText] = useState(show(value));
  useEffect(() => setText(show(value)), [value]); // eslint-disable-line react-hooks/exhaustive-deps
  const commit = () => {
    const v = parseSigned(text);
    if (v == null || Math.abs(v - value) < 1e-9) { setText(show(value)); return; }
    onCommit(v);
  };
  return (
    <input className="cell num" inputMode="decimal" size={5} data-field={`condensation-${field}`} value={text} disabled={disabled}
      onChange={(e) => setText(e.target.value)} onBlur={commit} onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
  );
}

const FROM = { element: 'this element’s', type: 'the type’s', project: 'the project’s', lapin: 'Lapin’s, indicative' } as const;

export function CondensationCheck({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const [c, setC] = useState<Check | null>(null);
  useEffect(() => {
    let live = true;
    void query<Check>('thermal.condensation', { id: node.id }).then((r) => { if (live) setC(r ?? null); });
    return () => { live = false; };
  }, [node.id, version]);
  if (!c) return null;
  const set = (conditions: Partial<CondensationConditions> | null) => void execute('thermal.setCondensation', { ids: sameKind(node), conditions });
  const g = glaserPaths(c, W, H);
  const cond = c.conditions;
  const own = c.conditionsFrom === 'element' || c.conditionsFrom === 'type';
  return (
    <div className="condensation" data-testid="condensation-check">
      <h4 className="eyebrow" style={{ marginTop: 12 }}>Condensation (Glaser, EN ISO 13788)</h4>
      <table className="condensation-conditions">
        <thead><tr><th /><th className="num">θ (°C)</th><th className="num">φ (%)</th></tr></thead>
        <tbody>
          <tr><td>Inside</td>
            <td><ConditionBox value={cond.thetaI} field="thetaI" digits={1} disabled={!node.editable} onCommit={(v) => set({ thetaI: v })} /></td>
            <td><ConditionBox value={cond.rhI} field="rhI" digits={0} disabled={!node.editable} onCommit={(v) => set({ rhI: v })} /></td></tr>
          <tr><td>Outside</td>
            <td><ConditionBox value={cond.thetaE} field="thetaE" digits={1} disabled={!node.editable} onCommit={(v) => set({ thetaE: v })} /></td>
            <td><ConditionBox value={cond.rhE} field="rhE" digits={0} disabled={!node.editable} onCommit={(v) => set({ rhE: v })} /></td></tr>
        </tbody>
      </table>
      <p className="muted small" data-testid="condensation-from">
        <span>Design condition:</span> <span>{FROM[c.conditionsFrom]}</span>
        {own && node.editable && (
          <> <button type="button" className="icon" data-field="condensation-reset" title="Back to the project’s design condition" aria-label="Back to the project’s design condition" onClick={() => set(null)}><RotateCcw size={13} /></button></>
        )}
      </p>
      {!c.complete && c.missing.length > 0 && (
        <p className="small" data-testid="condensation-missing"><span>Not worked out, missing:</span> <strong>{c.missing.join(', ')}</strong> <span className="muted">Set it in Manage → Materials → Data.</span></p>
      )}
      {c.complete && (
        <dl className="fields">
          <span className="qrow"><dt>Interstitial condensation</dt>
            {c.condenses
              ? <dd className="num" data-testid="condensation-rate"><strong>{fmtRate(c.perHour)}</strong> <span className="muted small">g/(m²·h)</span> · {c.perDay} <span className="muted small">g/(m²·day)</span></dd>
              : <dd data-testid="condensation-none">None</dd>}
          </span>
        </dl>
      )}
      {c.fRsi != null && c.fRsiMin != null && (
        <dl className="fields" title="EN ISO 13788 § 5: the inner surface's temperature factor against mould's minimum (φsi = 80 %)">
          <span className="qrow"><dt>f_Rsi</dt><dd className="num" data-testid="condensation-frsi">{c.fRsi.toFixed(3)} <span className="muted small">≥ {c.fRsiMin.toFixed(3)}?</span> {c.mouldRisk ? <strong>Mould risk</strong> : <span>No mould risk</span>}</dd></span>
          {c.surfaceCondensation && <span className="qrow"><dt /><dd><strong>Condensation on the inner surface</strong></dd></span>}
        </dl>
      )}
      <svg className="glaser-chart" viewBox={`-34 -6 ${W + 44} ${H + 26}`} width="100%" role="img" aria-label="Vapour pressure and saturation pressure through the layers" data-testid="condensation-chart">
        {g.bounds.map((x, i) => <line key={i} x1={x} x2={x} y1={0} y2={H} stroke="var(--line)" strokeWidth={1} />)}
        <line x1={0} x2={W} y1={H} y2={H} stroke="var(--ink-muted)" strokeWidth={1} />
        <text x={-4} y={4} textAnchor="end" fontSize={8} fill="var(--ink-muted)">{fmtPa(g.top)}</text>
        <text x={-4} y={H} textAnchor="end" fontSize={8} fill="var(--ink-muted)">0 Pa</text>
        <text x={W} y={H + 10} textAnchor="end" fontSize={8} fill="var(--ink-muted)">s′ = Σ sd (m) →</text>
        <text x={0} y={H + 10} fontSize={8} fill="var(--ink-muted)">Inside</text>
        <polyline points={g.pSat} fill="none" stroke="var(--ink-muted)" strokeWidth={2} strokeDasharray="4 3" data-series="psat" />
        {g.p && <polyline points={g.p} fill="none" stroke="var(--accent)" strokeWidth={2} data-series="p" />}
        {c.interfaces.map((i) => (
          <circle key={i.position} cx={g.bounds[i.position]} cy={H - ((i.p ?? i.pSat) / g.top) * H} r={6} fill="transparent">
            <title>{`${interfaceLabel(c, i)}: θ ${fmtTheta(i.theta)} °C, p_sat ${fmtPa(i.pSat)} Pa${i.p != null ? `, p ${fmtPa(i.p)} Pa` : ''}`}</title>
          </circle>
        ))}
        {g.planes.map((pl, k) => <circle key={k} cx={pl.x} cy={pl.y} r={4} fill="var(--err)" stroke="var(--paper, #fff)" strokeWidth={2} data-plane="true" />)}
      </svg>
      <p className="muted small glaser-legend">
        <span style={{ color: 'var(--accent)' }}>━</span> <span>Vapour pressure p</span>{'  '}
        <span>┅</span> <span>Saturation pressure p_sat</span>{'  '}
        <span style={{ color: 'var(--err)' }}>●</span> <span>Condensation plane</span>
      </p>
      <table className="thermal-layers" data-testid="condensation-table">
        <thead><tr><th>Layer interface</th><th className="num" title="Equivalent air layer thickness from the inner surface (m)">s′</th><th className="num">θ (°C)</th><th className="num">p_sat (Pa)</th><th className="num">p (Pa)</th></tr></thead>
        <tbody>
          {c.interfaces.map((i) => (
            <tr key={i.position} data-condenses={i.condenses ? 'true' : 'false'}>
              <td>{interfaceLabel(c, i)}{i.condenses && <strong> <span>condenses</span></strong>}</td>
              <td className="num">{String(Number(i.s.toFixed(3)))}</td>
              <td className="num">{fmtTheta(i.theta)}</td>
              <td className="num">{fmtPa(i.pSat)}</td>
              <td className="num">{i.p != null ? fmtPa(i.p) : '–'}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {c.layers.some((l) => l.muSource === 'indicative') && (
        <p className="muted small" data-testid="condensation-indicative-mu"><span>μ taken as Lapin’s indicative value for:</span> {c.layers.filter((l) => l.muSource === 'indicative').map((l) => `${l.name} (${l.mu})`).join(', ')}</p>
      )}
      {c.indicative && <p className="muted small"><span>*</span> <span>The check uses Lapin’s indicative values: check them against the norm and your project.</span></p>}
      {c.notes.map((n, i) => <p key={i} className="muted small">{n}</p>)}
      {c.complete && <MonthlyCondensation node={node} check={c} />}
    </div>
  );
}
