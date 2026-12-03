/**
 * JOIN's tolerance typed (forum topic 344, decision 998, stage 3): how far apart two ends may be and still be welded. Empty is
 * the engine's own default (half a millimetre, or a hundredth of the shortest piece when that is less, so a tiny profile read in
 * other units still joins), said in the field while it is empty. Typed in the command bar's field, or as a length while JOIN
 * asks for its pieces; kept for the next JOIN (one with shapes already selected runs at once with it).
 */

import { create } from 'zustand';
import { lengthText, parseLength } from '../../engine/unitsStore';

/** What the field says while it is empty: the engine's default. */
export const JOIN_DEFAULT = 'auto: 0.5 mm, or 1/100 of the shortest piece';

export const useJoinTolerance = create<{ text: string }>(() => ({ text: '' }));

/**
 * The tolerance the text asks for, in metres: null when it is empty, 0 or `auto` (the engine's default); 'bad' when it does not
 * read as a length. `parse` reads a length in the project's unit unless the text carries its own.
 */
export function joinToleranceOf(text: string, parse: (s: string) => number | null): number | null | 'bad' {
  const t = text.trim();
  if (!t || /^auto$/i.test(t)) return null;
  const v = parse(t);
  if (v == null || !Number.isFinite(v) || v < 0) return 'bad';
  return v > 0 ? v : null;
}

/** The tolerance to send with drafting.join: the field's, or none (the engine's default) when it is empty or does not read. */
export const currentJoinTolerance = (): number | null => {
  const v = joinToleranceOf(useJoinTolerance.getState().text, (s) => parseLength(s));
  return v === 'bad' ? null : v;
};

/** A length typed while JOIN selects: the field takes it (0: back to the default). */
export const setJoinTolerance = (v: number) => useJoinTolerance.setState({ text: v > 0 ? lengthText(v) : '' });

/** The command bar's field while JOIN runs. */
export function JoinOptions() {
  const text = useJoinTolerance((s) => s.text);
  const bad = joinToleranceOf(text, (s) => parseLength(s)) === 'bad';
  return (
    <span className="cad-layer on" data-testid="join-bar">
      <span className="muted small">Tolerance</span>
      <input aria-label="Join tolerance" data-testid="join-tolerance" style={{ width: 200 }} className={bad ? 'invalid' : undefined}
        title="How far apart two ends may be and still be joined (empty: half a millimetre, or a hundredth of the shortest piece)"
        placeholder={JOIN_DEFAULT} value={text} onChange={(e) => useJoinTolerance.setState({ text: e.target.value })} />
    </span>
  );
}
