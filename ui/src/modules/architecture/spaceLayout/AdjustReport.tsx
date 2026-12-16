/**
 * Adjust's report on a layout's requirements (docs/plan-space-layout.md §1.8, stages 3–4): the requirements failing as drawn
 * and with the proposal, those it fixes, any it would break (Adjust's score holds them: should stay empty), and what it cannot
 * meet with why: a different cut, another role on a side, or held by the other requirements. Shown under the proposal in the
 * plan tool and in the notebook's `[layout]` cell alike.
 */

import { t, useLang } from '../../../i18n';
import { adjustReport, type AdjustChecks, type AdjustUnmet } from './checks';

export function AdjustReport({ adjust }: { adjust: { checks?: AdjustChecks | null; unmet: AdjustUnmet[] } }) {
  useLang();
  const r = adjustReport(adjust);
  return (
    <div className="sl-adjust-report small" data-field="adjust-report">
      {r.failing && (
        <p>
          <span>Requirements failing:</span>{' '}
          <span className={r.failing.after ? 'nb-check-bad' : 'nb-check-ok'} data-no-i18n>{r.failing.before} → {r.failing.after}</span>
        </p>
      )}
      {r.fixed.length > 0 && (
        <div data-field="adjust-fixed">
          <strong>Fixed by the proposal</strong>
          <ul>{r.fixed.map((c, i) => <li key={i} className="nb-layout-check ok" data-no-i18n>✓ {c.need}</li>)}</ul>
        </div>
      )}
      {r.broken.length > 0 && (
        <div data-field="adjust-broken">
          <strong className="nb-check-bad">Broken by the proposal</strong>
          <ul>{r.broken.map((c, i) => <li key={i} className="nb-layout-check bad" data-no-i18n>✗ {c.need}: {c.why}</li>)}</ul>
        </div>
      )}
      {r.cannot.length > 0 && (
        <details open={r.cannot.length <= 4} data-field="adjust-unmet">
          <summary>Could not be met</summary>
          {r.cannot.map((u, i) => (
            <p key={i}>
              {u.reason && <em data-no-i18n>{t(u.reason)}: </em>}
              <span data-no-i18n>{u.message}</span>
            </p>
          ))}
        </details>
      )}
    </div>
  );
}
