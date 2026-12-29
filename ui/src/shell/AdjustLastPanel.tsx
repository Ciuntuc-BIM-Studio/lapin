/**
 * Adjust last operation's panel (docs/plan-adjust-last.md, decision 4801): at the view's bottom left after an adjustable command,
 * its values in the project's units; a value committed (Enter, leaving the field, or a scrub let go) does the step again in its
 * place, one undo step still. Folds to its title; Shift+F9 opens it and puts the cursor in its first field. It goes when another
 * edit, an undo or a redo comes (the engine stops offering), or when another element is selected.
 */

import { useEffect, useMemo, useRef } from 'react';
import { ChevronDown, ChevronRight, SlidersHorizontal, X } from 'lucide-react';
import { Docked } from './OverlayDock';
import { LengthField, NumberField } from './cells';
import { useUi } from '../app/store';
import { amendLast, useSession } from '../engine/session';
import { adjustRunner, optionLabel, panelShown, paramLabel, staleBy, takeFocus, useAdjustPanel } from '../app/adjustLast';
import type { AdjustValue } from '../engine/protocol';

const AXES = ['X', 'Y', 'Z'];

export function AdjustLastPanel() {
  const adjust = useSession((s) => s.doc?.adjust ?? null);
  const selected = useUi((s) => s.selected);
  const { folded, dismissed, focus } = useAdjustPanel();
  const root = useRef<HTMLDivElement>(null);
  // The values asked for and not yet back are the runner's: a vector's other components are read from them while a call runs.
  const runner = useMemo(() => adjustRunner(amendLast), []);
  useEffect(() => runner.fresh(), [adjust, runner]);
  // Another element selected: this step's panel closes (it would adjust what is no longer the work in hand).
  useEffect(() => {
    if (adjust && staleBy(adjust, selected)) useAdjustPanel.setState({ dismissed: adjust.seq });
  }, [adjust, selected]);
  // Shift+F9: the first field focused, once for each press (not again when the panel mounts in the other pane).
  useEffect(() => {
    if (!takeFocus()) return;
    requestAnimationFrame(() => root.current?.querySelector<HTMLInputElement>('input')?.focus());
  }, [focus]);
  if (!panelShown(adjust, dismissed)) return null;
  const set = (p: AdjustValue, next: number | null, axis = 0) => runner.set(p, next, axis);
  return (
    <Docked at="bl" order={2}>
      <div ref={root} data-overlay="adjust-last" className={`sel-card adjust-last${folded ? ' folded' : ''}`} role="region" aria-label="Adjust last operation" data-testid="adjust-last">
        <div className="adjust-last-head">
          <button type="button" className="link adjust-last-fold" onClick={() => useAdjustPanel.setState({ folded: !folded })} aria-expanded={!folded} title="Adjust last operation (Shift+F9)" data-testid="adjust-last-fold">
            {folded ? <ChevronRight size={13} /> : <ChevronDown size={13} />}
            <SlidersHorizontal size={13} />
            <span className="adjust-last-title">{adjust.label}</span>
          </button>
          <button type="button" className="link adjust-last-close" onClick={() => useAdjustPanel.setState({ dismissed: adjust.seq })} title="Close" aria-label="Close"><X size={12} /></button>
        </div>
        {!folded && (
          <div className="adjust-last-fields">
            {adjust.params.map((p) => (
              <label key={p.name} className="adjust-last-row" data-param={p.name}>
                <span className="eyebrow">{paramLabel(p.name)}</span>
                {p.kind === 'vector'
                  ? <span className="adjust-last-vector">{p.value.map((v, i) => (
                    <span key={i} className="adjust-last-axis"><span className="muted small" data-no-i18n>{AXES[i]}</span>
                      <LengthField metres={v} noUnit={i < p.value.length - 1} testId={`adjust-${p.name}-${i}`} onCommit={(m) => set(p, m, i)} /></span>))}</span>
                  : p.kind === 'choice'
                    ? <select value={p.value[0]} data-testid={`adjust-${p.name}`} onChange={(e) => set(p, Number(e.target.value))}>
                      {(p.options ?? []).map((o, i) => <option key={o} value={i}>{optionLabel(o)}</option>)}
                    </select>
                  : p.kind === 'length'
                    ? <LengthField metres={p.value[0]} min={p.min ?? undefined} max={p.max ?? undefined} testId={`adjust-${p.name}`} onCommit={(m) => set(p, m)} />
                    : <NumberField value={p.value[0]} min={p.min ?? undefined} max={p.max ?? undefined} integer={p.kind === 'count'} suffix={p.kind === 'angle' ? '°' : undefined} testId={`adjust-${p.name}`} onCommit={(n) => set(p, n)} />}
              </label>
            ))}
          </div>
        )}
      </div>
    </Docked>
  );
}
