/**
 * The ✓/✗ list beside a layout cell's plan (docs/plan-space-layout.md §1.7, decision 3587, stage 4): each requirement as the
 * text writes it, met or not and why; hovering (or focusing) one lights its spaces in the drawing. The indicative minimums
 * are listed only when missed, marked as Lapin's indicative values, never a norm. The brief's checks (`brief …` lines: the
 * rooms each storey is asked to hold) come first, tagged brief.
 */

import { t } from '../../../i18n';
import { checkCounts, checkMark, layoutChecks, litSpaces, onStorey, type LayoutReadChecked } from './checks';

export function LayoutChecks({ read, storey, onHover }: {
  read: LayoutReadChecked;
  /** The storey shown: checks about another storey are dimmed. */
  storey?: string;
  /** The spaces to light (null: none). */
  onHover: (spaces: string[] | null) => void;
}) {
  const checks = layoutChecks(read);
  if (!checks.length) {
    return (
      <div className="nb-layout-checks small" data-field="layout-checks">
        <p className="muted">No requirements yet: add need lines, for example need kitchen ~ living.</p>
      </div>
    );
  }
  const n = checkCounts(checks);
  return (
    <div className="nb-layout-checks small" data-field="layout-checks">
      <div className="nb-layout-checks-head">
        <strong>Requirements</strong>
        <span className={n.failed ? 'nb-check-bad' : 'nb-check-ok'} data-no-i18n>{n.met} / {n.total}</span>
      </div>
      <ul onMouseLeave={() => onHover(null)}>
        {checks.map((c, i) => (
          <li
            key={i}
            className={`nb-layout-check${c.ok ? ' ok' : c.level === 'indicative' ? ' warn' : ' bad'}${onStorey(c, storey) ? '' : ' other'}`}
            tabIndex={0}
            onMouseEnter={() => onHover(litSpaces(c, storey))}
            onFocus={() => onHover(litSpaces(c, storey))}
            onBlur={() => onHover(null)}
            title={c.why}
          >
            <span className="nb-check-mark" aria-label={c.ok ? t('Met') : t('Not met')}>{checkMark(c)}</span>
            <span className="nb-check-body">
              <code data-no-i18n>{c.need}</code>
              {c.level === 'indicative' && <span className="nb-check-tag">indicative</span>}
              {c.level === 'brief' && <span className="nb-check-tag" title={t('What the brief asks this storey to hold (a brief line of the layout)')}>brief</span>}
              {!c.ok && <span className="nb-check-why muted" data-no-i18n>{c.why}</span>}
            </span>
          </li>
        ))}
      </ul>
    </div>
  );
}
