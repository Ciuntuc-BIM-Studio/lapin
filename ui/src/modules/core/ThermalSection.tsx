/**
 * Thermal resistance and U-value of a wall, floor or roof (and of its type), worked out by the engine from the layers
 * (EN ISO 6946; `thermal.of`): U and R, the case the heat flows in, each layer's λ and R, the surface resistances, and each
 * layer's material's own ρ, c and μ with sd = μ·d (empty when the material has none: never indicative).
 */

import { useEffect, useState } from 'react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { sameKind } from '../../shell/params';
import { CondensationCheck } from './CondensationCheck';
import { DynamicThermal } from './DynamicThermal';
import { caseChoice, caseLabel, fmtLambda, fmtMm, fmtMu, fmtPercent, fmtR, fmtSd, fmtU, fmtWhole, isIndicative, type Thermal, type ThermalSettings } from './thermal';

const INDICATIVE_TITLE = 'An indicative value of Lapin’s: check it.';

export function ThermalSection({ node }: { node: NodeDto }) {
  const version = useSession((s) => s.version);
  const [t, setT] = useState<Thermal | null>(null);
  const [settings, setSettings] = useState<ThermalSettings | null>(null);
  useEffect(() => {
    let live = true;
    void query<Thermal>('thermal.of', { id: node.id }).then((r) => { if (live) setT(r ?? null); });
    void query<ThermalSettings>('thermal.settings').then((r) => { if (live) setSettings(r ?? null); });
    return () => { live = false; };
  }, [node.id, version]);
  if (!t) return null;
  const cases = settings?.cases ?? [];
  const byKind = cases.find((c) => c.id === t.case && caseChoice(t) === '');
  return (
    <section className="sect" data-testid="thermal-section">
      <dl className="fields">
        <span className="qrow"><dt>U-value</dt>
          {t.u != null
            ? <dd className="num" data-testid="thermal-u">{fmtU(t.u)} <span className="muted small">W/m²K</span></dd>
            : <dd data-testid="thermal-incomplete">Incomplete</dd>}
        </span>
        <span className="qrow"><dt>R total</dt><dd className="num" data-testid="thermal-r">{fmtR(t.rTotal)} <span className="muted small">m²K/W</span></dd></span>
        {t.typed != null && (
          <span className="qrow" data-testid="thermal-typed"><dt>Typed</dt><dd className="num">{fmtU(t.typed)} <span className="muted small">W/m²K</span></dd></span>
        )}
      </dl>
      {t.typed != null && <p className="muted small">The typed value is used in IFC and tags.</p>}
      {!t.complete && t.missing.length > 0 && (
        <p className="small" data-testid="thermal-missing"><span>No λ for:</span> <strong>{t.missing.join(', ')}</strong> <span className="muted">Set it in Manage → Materials → Data.</span></p>
      )}
      <label className="type-pick">
        <span className="eyebrow">Heat-flow case</span>
        <select value={caseChoice(t)} disabled={!node.editable} data-field="thermal-case"
          onChange={(e) => void execute('thermal.setCase', { ids: sameKind(node), case: e.target.value || null })}>
          <option value="">By its kind</option>
          {cases.map((c) => <option key={c.id} value={c.id}>{c.label}</option>)}
        </select>
        {caseChoice(t) === '' && <span className="muted small">{byKind?.label ?? caseLabel(cases, t.case)}</span>}
      </label>
      <table className="thermal-layers" data-testid="thermal-layers">
        <thead><tr><th>Layer</th><th className="num">d (mm)</th><th className="num">λ</th><th className="num">R</th><th className="num" title="Density (kg/m³)">ρ</th><th className="num" title="Specific heat capacity (J/(kg·K))">c</th><th className="num" title="Water vapour resistance factor">μ</th><th className="num" title="Equivalent air layer thickness sd = μ·d (m)">sd</th></tr></thead>
        <tbody>
          <tr data-row="rsi"><td>Inner surface</td><td /><td /><td className="num">{fmtR(t.rsi)}</td><td colSpan={4} /></tr>
          {t.layers.map((l) => (
            <tr key={l.index} data-source={l.source}>
              <td>
                {l.name}
                {l.source === 'indicative' && l.as && <span className="muted small"> <span>taken as</span> <em>{l.as}</em></span>}
                {l.source === 'air' && <span className="muted small"> <span>air layer</span></span>}
                {l.source === 'declared' && <span className="muted small" data-testid="thermal-declared"> <span>declared R</span></span>}
                {/* Forum topic 412: the studs through it, their share and λ; a timber frame's from its frame. */}
                {l.bridge && (
                  <span className="muted small" data-testid="thermal-bridge"> <span>{l.bridge.from === 'framing' ? 'studs of the timber frame' : 'studs'}</span>{' '}
                    {l.bridge.material ?? '—'}
                    {l.bridge.width != null && l.bridge.spacing != null && <> {fmtMm(l.bridge.width)}/{fmtMm(l.bridge.spacing)} mm</>}
                    {l.bridge.fraction != null && <> · {fmtPercent(l.bridge.fraction)}</>}
                    {l.bridge.fractionTyped && <> <span>(fraction typed)</span></>}
                    {l.bridge.lambda != null && <> · λ {fmtLambda(l.bridge.lambda)}{l.bridge.source === 'indicative' && <span title={INDICATIVE_TITLE}>*</span>}</>}
                    {l.bridge.metal && <> · <strong>metal: not computed</strong></>}
                  </span>
                )}
              </td>
              <td className="num">{fmtMm(l.thickness)}</td>
              <td className="num">
                {l.lambda != null ? fmtLambda(l.lambda) : '–'}
                {isIndicative(l) && <span className="muted" title={INDICATIVE_TITLE} data-testid="thermal-indicative">*</span>}
              </td>
              <td className="num">{l.r != null ? fmtR(l.r) : '–'}</td>
              <td className="num" data-col="density">{fmtWhole(l.density ?? null)}</td>
              <td className="num" data-col="specificHeat">{fmtWhole(l.specificHeat ?? null)}</td>
              <td className="num" data-col="mu">{fmtMu(l.mu ?? [])}</td>
              <td className="num" data-col="sd">{fmtSd(l.sd ?? [])}{l.sdDeclared && <span className="muted small" data-testid="thermal-sd-declared" title="declared sd">*</span>}</td>
            </tr>
          ))}
          <tr data-row="rse"><td>Outer surface</td><td /><td /><td className="num">{fmtR(t.rse)}</td><td colSpan={4} /></tr>
          <tr className="total"><td>R total</td><td /><td /><td className="num">{fmtR(t.rTotal)}</td><td colSpan={4} /></tr>
        </tbody>
      </table>
      {t.rUpper != null && t.rLower != null && (
        <dl className="fields" data-testid="thermal-limits" title="EN ISO 6946 § 6.7.2: R total is the mean of the upper and lower limits">
          <span className="qrow"><dt>Upper limit R′T</dt><dd className="num">{fmtR(t.rUpper)}</dd></span>
          <span className="qrow"><dt>Lower limit R″T</dt><dd className="num">{fmtR(t.rLower)}</dd></span>
          {t.error != null && <span className="qrow"><dt>Relative error e</dt><dd className="num" data-testid="thermal-error">{fmtPercent(t.error)}</dd></span>}
        </dl>
      )}
      {t.indicative && <p className="muted small"><span>*</span> <span>Includes values that are Lapin’s indicative ones: check them.</span></p>}
      {t.notes.map((n, i) => <p key={i} className="muted small">{n}</p>)}
      {t.dynamic && <DynamicThermal d={t.dynamic} />}
      <CondensationCheck node={node} />
      <button type="button" className="btn" data-field="thermal-settings" onClick={() => useUi.setState({ dialog: 'thermalSettings' })}>Surface resistances…</button>
    </section>
  );
}
