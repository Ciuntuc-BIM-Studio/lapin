/** A flat slab's virtual frames (EN 1992-1-1 Annex I) as analysis.check answers them: the hand method, beside the finite-element checks. */

import { Fragment } from 'react';
import { formatArea, type FlatSlabFramesDto, type FrameSectionDto, type FrameStripDto } from './checks';
import { formatValue } from './results';

export function VirtualFrames({ f }: { f: FlatSlabFramesDto }) {
  return (
    // In a narrow panel a sentence otherwise drops a unit alone onto its own line; a non-breaking space would stop the translations' patterns matching.
    <details className="small" data-testid="virtual-frames" style={{ textWrap: 'pretty' }}>
      <summary>Virtual frames (EN 1992-1-1 Annex I)</summary>
      {f.reason === 'grid' ? (
        <p className="muted small">The columns make no rectangular grid, so there are no virtual frames.</p>
      ) : (
        <>
          <p className="muted small" data-no-i18n>{`p = ${formatValue(f.p)} kN/m² · ${f.combinationName || f.combination}`}</p>
          {f.frames.map((x) => (
            <div key={`${x.axis}${x.line}`} data-testid={`frame-${x.axis}-${x.line}`}>
              <p className="small"><b>{`Frame along ${x.axis}, column line ${x.line} of ${x.lines}: ${formatValue(x.width)} m wide`}</b></p>
              <table className="standards-table">
                <thead><tr><th>Section</th><th>Column strip</th><th>Middle strip</th></tr></thead>
                <tbody>{x.sections.map((s) => <Section key={`${s.kind}${s.support}`} s={s} />)}</tbody>
              </table>
            </div>
          ))}
          <p className="muted small">Top steel at supports, bottom steel in spans.</p>
          <p className="muted small">
            {f.spanish
              ? 'Strip shares: Guía CE Table 5.5.2.a; total moments: Guía CE Figure 5.5.2.a.'
              : 'Strip shares: the middle of EN 1992-1-1 Table I.1’s ranges; total moments: Guía CE Figure 5.5.2.a.'}
          </p>
          {f.unevenSpans && <p className="warn-text small">Adjacent spans differ by more than 15 %: the guide’s shares of the moment suit them less.</p>}
          {f.walls && <p className="warn-text small">Walls carry this slab too: the frames read the columns only.</p>}
          <p className="muted small">A hand method beside the analysis: the checks above come from the finite-element model.</p>
        </>
      )}
    </details>
  );
}

function Section({ s }: { s: FrameSectionDto }) {
  const notes: { text: string; tone: 'muted' | 'warn-text' }[] = [];
  if (s.concentrated != null && s.halfWidth != null) notes.push({ tone: 'muted', text: `Over the column, within ${formatValue(s.halfWidth)} m of its line: ${formatArea(s.concentrated)} cm²/m` });
  if (s.limit != null) notes.push({ tone: 'muted', text: `Limited to what the edge column takes, ${formatValue(s.limit)} kN·m; the excess goes to the end span.` });
  if (s.over != null) notes.push({ tone: 'warn-text', text: `The cantilever’s moment is more than the edge column takes, ${formatValue(s.over)} kN·m.` });
  return (
    <Fragment>
      <tr>
        <td>
          <div>{s.kind === 'span' ? `Span ${s.support}–${s.support + 1}` : `Support ${s.support}`}</div>
          <div className="muted" data-no-i18n>{`M = ${formatValue(s.total)} kN·m`}</div>
        </td>
        <Strip s={s.column} />
        <Strip s={s.middle} />
      </tr>
      {notes.map((n) => <tr key={n.text}><td colSpan={3} className={n.tone}>{n.text}</td></tr>)}
    </Fragment>
  );
}

function Strip({ s }: { s: FrameStripDto }) {
  return (
    <td data-no-i18n>
      <div>{`${formatValue(s.m)} kN·m/m`}</div>
      <div>{`${formatArea(s.as)} cm²/m`}</div>
      <div className="muted">{`b = ${formatValue(s.width)} m`}</div>
    </td>
  );
}
