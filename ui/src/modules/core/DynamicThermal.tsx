/**
 * The dynamic behaviour of a wall, floor or roof over a day (EN ISO 13786, issue #290), under its U-value: the periodic thermal
 * transmittance, the decrement factor, the time shift, the areal heat capacities and the surface mass, worked out by the engine
 * (`thermal.of`, `dynamic`). A layer without ρ or c is named: Lapin has no indicative value for them.
 */

import { fmtShift, fmtYie, isMaterialData, type ThermalDynamics } from './thermal';

export function DynamicThermal({ d }: { d: ThermalDynamics }) {
  return (
    <div data-testid="thermal-dynamic">
      <span className="eyebrow">Dynamic behaviour (EN ISO 13786, 24 h)</span>
      <dl className="fields">
        <span className="qrow"><dt>Periodic transmittance |Yie|</dt>
          {d.yie != null
            ? <dd className="num" data-testid="thermal-yie">{fmtYie(d.yie)} <span className="muted small">W/m²K</span></dd>
            : <dd data-testid="thermal-dynamic-incomplete">Incomplete</dd>}
        </span>
        {d.decrement != null && <span className="qrow"><dt>Decrement factor f</dt><dd className="num" data-testid="thermal-decrement">{d.decrement.toFixed(3)}</dd></span>}
        {d.timeShift != null && <span className="qrow"><dt>Time shift</dt><dd className="num" data-testid="thermal-shift">{fmtShift(d.timeShift)}</dd></span>}
        {d.kappa1 != null && <span className="qrow"><dt>Areal heat capacity κ1 (inside)</dt><dd className="num" data-testid="thermal-kappa1">{d.kappa1.toFixed(1)} <span className="muted small">kJ/m²K</span></dd></span>}
        {d.kappa2 != null && <span className="qrow"><dt>Areal heat capacity κ2 (outside)</dt><dd className="num" data-testid="thermal-kappa2">{d.kappa2.toFixed(1)} <span className="muted small">kJ/m²K</span></dd></span>}
        <span className="qrow"><dt>Surface mass</dt>
          {d.surfaceMass != null
            ? <dd className="num" data-testid="thermal-mass">{d.surfaceMass.toFixed(1)} <span className="muted small">kg/m²</span></dd>
            : <dd>Incomplete</dd>}
        </span>
      </dl>
      {(d.missing.length > 0 || d.massMissing.length > 0) && (
        <p className="small" data-testid="thermal-dynamic-missing"><span>Not worked out, missing:</span> <strong>{missingOf(d).join(', ')}</strong>
          {missingOf(d).some(isMaterialData) && <> <span className="muted">Set it in Manage → Materials → Data.</span></>}</p>
      )}
      {d.asResistance.length > 0 && <p className="muted small"><span>Taken as a resistance alone, with no heat capacity:</span> {d.asResistance.join(', ')}</p>}
    </div>
  );
}

/** What is missing for either, each once: a layer without ρ is named for the mass too. */
export const missingOf = (d: ThermalDynamics): string[] => [...new Set([...d.missing, ...d.massMissing.map((n) => `${n} (ρ)`)])];
