/**
 * Object Styles (as in Revit): each category's cut, layer (the lines between
 * a cut element's layers), projection, hidden, overhead and beyond lines (a pen 1–16, a colour, a pattern), for the whole
 * project, with a row for all categories at once under their own rows; the pen table (each pen's paper width at each scale); whether
 * plans, sections and elevations show hidden lines by default. A view's
 * Visibility / Graphics and an element's own override them.
 */

import { backdropClose } from '../../shell/Dialog';
import { ColourField } from '../../shell/ColourField';
import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { label } from './format';

/** A category's name as a row shows it: steelConnections → Steel connections, propertyLines → Property lines. */
const categoryName = (c: string) => label(c.replace(/([a-z])([A-Z])/g, (_, a: string, b: string) => `${a} ${b.toLowerCase()}`));
import { NumberField } from '../../shell/cells';
import { PendingDialog } from './PendingDialog';
import { useLineTypes } from './lineTypes/lineTypes';

interface Spec { pen?: number; color?: string; pattern?: string }
interface Dto {
  objectStyles: Record<string, Record<string, Spec>>;
  penTable: { scales: number[]; widths: number[][] };
  customTable: boolean;
  hiddenLines: Record<string, string>;
  levelMark?: { style: string; size: number };
  /** How light halftone draws (0–100, 50 Lapin's grey), its grey and 3D opacity, and a sketch board's colour (forum topic 392). */
  halftone?: number; halftoneColor?: string; halftoneOpacity?: number; sketchColor?: string;
  categories: string[]; roles: string[]; patterns: string[];
}

/**
 * The row for every category at once (report #76, decision 1300): what a role's lines take where a category's own row says
 * nothing, e.g. every overhead line dash-dot as Finland draws them.
 */
const ALL = 'all';
const ALL_TITLE = "What every category's lines take where its own row leaves a field empty (e.g. all overhead lines dash-dot)";

/** A role's column as the dialog names it: separation is the lines between a cut element's layers. */
const ROLE_NAMES: Record<string, string> = { separation: 'Layer lines' };
const ROLE_TITLES: Record<string, string> = { separation: "The lines between a cut element's layers (a wall's, a floor's); unset: as the cut lines" };

export function ObjectStylesDialog() {
  const ownLines = useLineTypes();
  const nodes = useSession((s) => s.nodes);
  const error = useSession((s) => s.error);
  const [d, setD] = useState<Dto | null>(null);
  const [tab, setTab] = useState<'styles' | 'pens' | 'views'>('styles');
  // The halftone slider's value while it is dragged: written once, when it is let go (one undo step).
  const [halftone, setHalftone] = useState<number | null>(null);
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => {
    let live = true;
    void query<Dto>('view.objectStyles').then((x) => { if (live) setD(x); });
    return () => { live = false; };
  }, [nodes]);
  if (!d) return <PendingDialog title="Object styles" />;
  const set = (category: string, role: string, patch: Spec) => {
    const next: Spec = { ...(d.objectStyles[category]?.[role] ?? {}), ...patch };
    for (const k of Object.keys(next) as (keyof Spec)[]) if (next[k] === '' || next[k] == null || Number.isNaN(next[k])) delete next[k];
    void execute('view.objectStyle', { category, role, spec: Object.keys(next).length ? next : null });
  };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Object styles" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Object styles</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <div className="tabs-inline">
            <button type="button" className={tab === 'styles' ? 'on' : ''} onClick={() => setTab('styles')}>Categories</button>
            <button type="button" className={tab === 'pens' ? 'on' : ''} onClick={() => setTab('pens')}>Pen table</button>
            <button type="button" className={tab === 'views' ? 'on' : ''} onClick={() => setTab('views')}>Hidden lines</button>
          </div>
          {tab === 'styles' && (
            <table className="layer-table os-table">
              <thead><tr><th>Category</th>{d.roles.map((r) => <th key={r} title={ROLE_TITLES[r]}>{ROLE_NAMES[r] ?? label(r)}</th>)}</tr></thead>
              <tbody>
                {[ALL, ...d.categories].map((c) => (
                  <tr key={c} data-category={c} className={c === ALL ? 'os-all' : undefined}>
                    <td title={c === ALL ? ALL_TITLE : undefined}>{c === ALL ? 'All categories' : categoryName(c)}</td>
                    {d.roles.map((r) => {
                      const s = d.objectStyles[c]?.[r] ?? {};
                      return (
                        <td key={r} className="os-cell">
                          <select title="Pen" value={s.pen ?? ''} onChange={(e) => set(c, r, { pen: e.target.value ? Number(e.target.value) : undefined })}>
                            <option value="">pen —</option>{Array.from({ length: 16 }, (_, i) => <option key={i + 1} value={i + 1}>pen {i + 1}</option>)}
                          </select>
                          <select title="Pattern" value={s.pattern ?? ''} onChange={(e) => set(c, r, { pattern: e.target.value || undefined })}>
                            <option value="">—</option>{[...d.patterns, ...(ownLines?.own ?? []).map((o) => o.name).filter((n) => !d.patterns.includes(n))].map((p) => <option key={p} value={p}>{p}</option>)}
                          </select>
                          <ColourField title="Colour" value={s.color ?? '#000000'} onChange={(v) => set(c, r, { color: v })} />
                        </td>
                      );
                    })}
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          {tab === 'pens' && (
            <>
              <table className="layer-table">
                <thead><tr><th>Pen</th>{d.penTable.scales.map((s) => <th key={s}>1:{s} (mm)</th>)}</tr></thead>
                <tbody>
                  {d.penTable.widths.map((row, i) => (
                    <tr key={i}>
                      <td>{i + 1}</td>
                      {row.map((w, j) => (
                        <td key={j}><input type="number" step={0.01} min={0.01} max={10} defaultValue={w} key={`${i}:${j}:${w}`}
                          onBlur={(e) => { const v = Number(e.target.value); if (v > 0 && v !== w) void execute('view.penTable', { pen: i + 1, scale: d.penTable.scales[j], width: v }); }} /></td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
              {d.customTable && <button type="button" className="btn" onClick={() => void execute('view.penTable', { reset: true })}>Back to the ISO widths</button>}
            </>
          )}
          {tab === 'views' && (<>
            <table className="layer-table">
              <thead><tr><th>View</th><th>Hidden lines by default</th></tr></thead>
              <tbody>
                {['plan', 'section', 'elevation'].map((k) => (
                  <tr key={k}>
                    <td>{label(k)}s</td>
                    <td><select value={d.hiddenLines[k] ?? ''} onChange={(e) => void execute('view.objectStyle', { kind: k, hiddenLines: e.target.value || null })}>
                      <option value="">Lapin's default</option><option value="show">shown</option><option value="hide">hidden</option>
                    </select></td>
                  </tr>
                ))}
              </tbody>
            </table>
            <p className="eyebrow">Level marker</p>
            <div className="row small">
              <select value={d.levelMark?.style ?? 'open'} onChange={(e) => void execute('view.objectStyle', { levelMark: { style: e.target.value } })}>
                <option value="open">Open triangle</option><option value="half">Triangle, half black</option><option value="filled">Black triangle</option><option value="tick">Tick</option>
              </select>
              <NumberField style={{ width: 56 }} min={1} max={20} value={d.levelMark?.size ?? 5} onCommit={(v) => { if (v != null) void execute('view.objectStyle', { levelMark: { size: v } }); }} />
              <span className="muted small">mm on paper, in sections and elevations</span>
            </div>
            <p className="eyebrow">Halftone and sketch</p>
            <div className="row small" title="How light what views draw halftone is (halftone links, categories and filters, other storeys, the model round a sketch): on screen, on sheets and in the PDF, and how see-through in 3D. 50 is Lapin's grey.">
              <span>Halftone</span>
              <input type="range" min={0} max={100} step={5} data-field="halftone" value={halftone ?? d.halftone ?? 50}
                onChange={(e) => setHalftone(Number(e.target.value))}
                onPointerUp={() => { if (halftone != null && halftone !== d.halftone) void execute('view.objectStyle', { halftone }); setHalftone(null); }}
                onKeyUp={() => { if (halftone != null && halftone !== d.halftone) void execute('view.objectStyle', { halftone }); setHalftone(null); }} />
              <span data-no-i18n style={{ minWidth: 24 }}>{halftone ?? d.halftone ?? 50}</span>
              <span aria-hidden style={{ display: 'inline-block', width: 28, height: 4, background: d.halftoneColor ?? '#9ca3af' }} />
              {(d.halftone ?? 50) !== 50 && <button type="button" className="btn small" data-action="halftone-default" onClick={() => void execute('view.objectStyle', { halftone: null })}>Default</button>}
            </div>
            <div className="row small" title="The colour a sketch draws its lines in (a wall's profile, an outline, a stair's or a part's sketch), over the halftone model">
              <span>Sketch lines</span>
              <ColourField title="Sketch lines" value={d.sketchColor ?? '#e6007e'} onChange={(v) => void execute('view.objectStyle', { sketchColor: v })} />
              {d.sketchColor && d.sketchColor !== '#e6007e' && <button type="button" className="btn small" data-action="sketch-color-default" onClick={() => void execute('view.objectStyle', { sketchColor: null })}>Default</button>}
            </div>
          </>)}
        </div>
        <footer className="dialog-foot">{error && <p className="error-text" role="alert">{error}</p>}<span className="grow" /><button type="button" className="btn primary" onClick={close}>Done</button></footer>
      </div>
    </div>
  );
}
