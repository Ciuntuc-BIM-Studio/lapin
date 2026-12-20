/**
 * A stair's own calculation rules in the inspector (in-app report #281): the type's rules editor's fields, each one empty
 * (as the type says, its value shown as the placeholder) or this stair's own. When the own rules no longer read over the type's
 * (the type's rules changed under them), the engine sets them aside; a note says so, and Clear takes them out.
 */

import { execute } from '../../engine/session';
import { LengthField, NumberField } from '../../shell/cells';
import { formatLength } from '../../engine/unitsStore';
import { ownCount, ownRulesOf, withRule, type OwnRules, type RuleKey, type TypeRules } from './stairRulesOwn';
import type { NodeDto } from '../../engine/protocol';

const LABELS: Record<RuleKey, string> = {
  riserMin: 'min', riserTarget: 'target', riserMax: 'max', treadMin: 'min', treadTarget: 'target', treadMax: 'max', stepMin: 'min', stepMax: 'max',
  minWidth: 'Minimum width', minRisers: 'at least', maxRisers: 'at most', headroom: 'Headroom', maxSlope: 'Most slope',
};

export function StairOwnRules({ node, typeRules, setAside, ramp }: { node: NodeDto; typeRules: TypeRules | null | undefined; setAside: boolean; ramp: boolean }) {
  const own = ownRulesOf(node.props);
  const set = (rules: OwnRules | null) => void execute('architecture.updateStair', { id: node.id, rules });
  const change = (key: RuleKey, v: number | null) => set(withRule(own, key, v));
  const hold = (key: RuleKey) => (typeof typeRules?.[key] === 'number' ? (typeRules[key] as number) : undefined);
  const len = (key: RuleKey) => <LengthField key={key} testId={`stair-rule-${key}`} metres={own[key]} placeholder={hold(key) != null ? formatLength(hold(key) as number) : ''} noUnit blank readOnly={!node.editable} onCommit={(v) => change(key, v)} />;
  const count = (key: RuleKey, min: number, max: number) => <NumberField key={key} testId={`stair-rule-${key}`} value={own[key]} placeholder={hold(key) != null ? String(hold(key)) : ''} blank integer min={min} max={max} readOnly={!node.editable} onCommit={(v) => change(key, v)} />;
  const slope = <NumberField testId="stair-rule-maxSlope" value={own.maxSlope != null ? Math.round(own.maxSlope * 1000) / 10 : undefined} placeholder={hold('maxSlope') != null ? String(Math.round((hold('maxSlope') as number) * 1000) / 10) : ''} blank min={0.5} max={50} suffix="%" readOnly={!node.editable} onCommit={(v) => change('maxSlope', v == null ? null : v / 100)} />;
  const row = (title: string, ks: RuleKey[]) => (
    <>
      <dt>{title}</dt>
      <dd><span className="row" style={{ gap: 4 }}>{ks.map((k) => <span key={k} title={LABELS[k]}>{len(k)}</span>)}</span></dd>
    </>
  );
  return (
    <details className="own-rules" data-stair-own-rules open={ownCount(own) > 0 || setAside}>
      <summary className="eyebrow">Own rules{ownCount(own) > 0 && <span data-no-i18n> · {ownCount(own)}</span>}</summary>
      <p className="muted small">Empty fields follow the type's rules; the type's value shows in grey.</p>
      {setAside && <p className="small" style={{ color: 'var(--danger, #c0392b)' }} data-stair-rules-set-aside>The rules set for this stair no longer fit its type's rules (a least value is above a most), so the type's rules apply. Change them, or clear them.</p>}
      <dl className="fields">
        {ramp ? <>
          <dt>Most slope</dt><dd>{slope}</dd>
          <dt>Minimum width</dt><dd>{len('minWidth')}</dd>
          <dt>Headroom</dt><dd>{len('headroom')}</dd>
        </> : <>
          {row('Riser · min, target, max', ['riserMin', 'riserTarget', 'riserMax'])}
          {row('Tread · min, target, max', ['treadMin', 'treadTarget', 'treadMax'])}
          {row('Step · min, max', ['stepMin', 'stepMax'])}
          <dt>Minimum width</dt><dd>{len('minWidth')}</dd>
          <dt>Risers in a flight</dt><dd><span className="row" style={{ gap: 4 }}><span title="at least">{count('minRisers', 1, 30)}</span><span title="at most">{count('maxRisers', 1, 60)}</span></span></dd>
          <dt>Headroom</dt><dd>{len('headroom')}</dd>
        </>}
      </dl>
      {ownCount(own) > 0 && <button type="button" className="btn small" data-action="stair-rules-clear" disabled={!node.editable} onClick={() => set(null)}>Use the type's rules</button>}
    </details>
  );
}
