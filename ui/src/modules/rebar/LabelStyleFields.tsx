/**
 * A rebar label's style (decisions 221, 222): what the text says (its parts, as tokens), the mark's balloon, the text's direction,
 * the side of the bars it stands on and how far, the leader (none, one, one to each bar seen as a dot) and, for stirrups and
 * distributions, the dimension string they are marked with. One block serves the project's settings (a whole style), a type
 * (its own fields over the project's) and a bar (over the project's): a field left to inherit shows the base's value.
 */

import { useEffect, useState } from 'react';
import { query, useSession } from '../../engine/session';
import { NumberField } from '../../shell/cells';
import { listSymbols } from '../core/symbols/symbols';

/** The string's built-in ends (decision 3483), and the project's own symbols offered beside them (decision 3484). */
const ENDS: { id: string; label: string }[] = [{ id: 'tick', label: 'Tick' }, { id: 'slash', label: 'Slash' }, { id: 'arrow', label: 'Open arrow' }, { id: 'closedArrow', label: 'Closed arrow' }, { id: 'dot', label: 'Dot' }, { id: 'none', label: 'Nothing' }];

function useProjectSymbols(): { id: string; name: string }[] {
  const nodes = useSession((s) => s.nodes);
  const [list, setList] = useState<{ id: string; name: string }[]>([]);
  useEffect(() => { let live = true; void listSymbols(false).then((r) => { if (live) setList(r.items.filter((x) => !x.builtin).map((x) => ({ id: x.id, name: x.name }))); }); return () => { live = false; }; }, [nodes]);
  return list;
}

/** One end's choice: a built-in mark or one of the project's symbols. */
function EndSelect({ value, symbols, onChange, testId }: { value: string; symbols: { id: string; name: string }[]; onChange: (v: string) => void; testId: string }) {
  const known = ENDS.some((e) => e.id === value) || symbols.some((s) => `symbol:${s.id}` === value);
  return (
    <select value={value} data-field={testId} onChange={(e) => onChange(e.target.value)}>
      {ENDS.map((e) => <option key={e.id} value={e.id}>{e.label}</option>)}
      {symbols.length > 0 && <optgroup label="This project's symbols">{symbols.map((s) => <option key={s.id} value={`symbol:${s.id}`} data-no-i18n>{s.name}</option>)}</optgroup>}
      {!known && <option value={value}>A symbol no longer here</option>}
    </select>
  );
}

export interface LabelStyle {
  parts: string[]; balloon: boolean; direction: string; side: string; offset: number; leader: 'none' | 'one' | 'each'; line: 'none' | 'string';
  /** What marks a string's ends (decision 3483): tick (default), slash, arrow, closedArrow, dot, none, or symbol:<id>; their size (paper mm), pen (mm) and colour (null: each one's own, the leader's, the label's). */
  startSymbol?: string; endSymbol?: string; symbolSize?: number | null; symbolWeight?: number | null; symbolColor?: string | null;
}
export type LabelStylePatch = Partial<Record<keyof LabelStyle, LabelStyle[keyof LabelStyle] | null>>;
export type LabelKind = 'bars' | 'stirrups' | 'columnBars' | 'runs' | 'sets' | 'freeSets';
/** The shape groups bar marks are prefixed by (decision 729). */
export const MARK_GROUPS = ['straight', 'L', 'U', 'stirrup', 'tie', 'polyline', 'other'] as const;
export type MarkGroup = (typeof MARK_GROUPS)[number];
export interface MarkSettings { pattern: string; prefixes: Record<MarkGroup, string> }
export interface RebarSettings {
  colorByDiameter: boolean; textHeight: number; balloon: number; steel: string; segmentLengths: boolean; cover: number; labels: Record<LabelKind, LabelStyle>;
  /** The length a bar is delivered in (m): 12 or 6 as a rule; a longer bar is split with a lap (decision 227). */
  stockLength: number;
  /** The lap a split bar overlaps by (m); null: 50Ø. */
  lapLength: number | null;
  /** The lap in diameters where no length is named (decision 3407); null: 50. */
  lapDiameters?: number | null;
  /** How marks are written: a pattern over the prefix of the bar's shape group (decision 729). */
  marks?: MarkSettings;
  /** Which bars each kind of distribution shows by default (decision 3480), resolved: runs, sets, freeSets. */
  display?: Partial<Record<'runs' | 'sets' | 'freeSets', unknown>>;
}

/** The project's rebar settings as the engine resolves them (each kind's label style whole), read again after every change. */
export function useRebarSettings(): RebarSettings | null {
  const nodes = useSession((s) => s.nodes);
  const [s, setS] = useState<RebarSettings | null>(null);
  useEffect(() => { let live = true; void query<RebarSettings>('rebar.settings', {}).then((r) => { if (live && r) setS(r); }); return () => { live = false; }; }, [nodes]);
  return s;
}

export const TOKENS = ['count', 'diameter', 'step', 'length', 'mark', 'steel', 'layer', 'text:…'];

/** The parts typed as tokens; applied when the field is left or Enter pressed, so a half-typed token is not refused. */
function PartsInput({ value, inherited, onChange }: { value: string; inherited: boolean; onChange: (parts: string) => void }) {
  const [text, setText] = useState(value);
  useEffect(() => setText(value), [value]);
  const apply = () => { if (text.trim() !== value) onChange(text.trim()); };
  return <input className={inherited ? 'muted' : undefined} type="text" value={text} spellCheck={false} data-no-i18n onChange={(e) => setText(e.target.value)} onBlur={apply} onKeyDown={(e) => { if (e.key === 'Enter') apply(); }} />;
}

export function LabelStyleFields({ style, base, onChange, onReset, testId, withLine }: {
  /** The level's own fields (partial), or the whole style at the project's level. */
  style: LabelStylePatch | LabelStyle | undefined;
  /** What a field shows when this level leaves it: the level under it; none at the project's. */
  base?: LabelStyle;
  onChange: (patch: LabelStylePatch) => void;
  onReset?: () => void;
  testId?: string;
  /** A distribution's kind (stirrups on the type, distributions): the dimension string is offered. */
  withLine?: boolean;
}) {
  const own = (style ?? {}) as LabelStylePatch;
  const of = <K extends keyof LabelStyle>(k: K): LabelStyle[K] | undefined => (own[k] ?? base?.[k]) as LabelStyle[K] | undefined;
  const has = (k: keyof LabelStyle) => own[k] != null;
  const direction = of('direction') ?? 'horizontal';
  const angle = direction.startsWith('angle:') ? Number(direction.slice(6)) : 0;
  const dirKind = direction.startsWith('angle:') ? 'angle' : direction;
  const owned = Object.keys(own).filter((k) => own[k as keyof LabelStyle] != null).length;
  const symbols = useProjectSymbols();
  return (
    <div className="layers" data-field={testId ?? 'rebar-label-style'} data-i18n-ctx="rebar-label">
      <label className="field-line"><span className="eyebrow">Says</span>
        <PartsInput value={(of('parts') ?? []).join(' ')} inherited={!!base && !has('parts')} onChange={(parts) => onChange({ parts: parts ? parts.split(/\s+/) : null })} />
      </label>
      <p className="muted small">Parts in order: count, diameter, step, length, mark, steel, text:… — count diameter length gives 3Ø16 L=6000.</p>
      <div className="row small">
        <label className="check small"><input type="checkbox" checked={of('balloon') ?? true} onChange={(e) => onChange({ balloon: e.target.checked })} /> Balloon</label>
        <label className="field-line"><span className="eyebrow">Leader</span>
          <select value={of('leader') ?? 'one'} onChange={(e) => onChange({ leader: e.target.value })}>
            <option value="none">None</option><option value="one">One line</option><option value="each">A line to each bar</option>
          </select>
        </label>
      </div>
      {withLine && <label className="field-line"><span className="eyebrow">Marked by</span>
        <select value={of('line') ?? 'string'} onChange={(e) => onChange({ line: e.target.value })}>
          <option value="string">A dimension string</option><option value="none">The text alone</option>
        </select>
      </label>}
      {withLine && (of('line') ?? 'string') === 'string' && (
        <div className="layers" data-field="rebar-label-ends">
          <label className="field-line"><span className="eyebrow">Ends</span>
            <EndSelect value={of('startSymbol') ?? 'tick'} symbols={symbols} testId="rebar-label-start" onChange={(v) => onChange({ startSymbol: v })} />
            <EndSelect value={of('endSymbol') ?? 'tick'} symbols={symbols} testId="rebar-label-end" onChange={(v) => onChange({ endSymbol: v })} />
          </label>
          <div className="row small">
            <NumberField style={{ width: 52 }} value={of('symbolSize') ?? null} min={0.5} max={20} placeholder="auto" title="The ends' size in mm on paper; empty: each one's own (a tick 2 mm)" onCommit={(n) => onChange({ symbolSize: n })} /><span className="muted small">mm</span>
            <NumberField style={{ width: 52 }} value={of('symbolWeight') ?? null} min={0.05} max={2} placeholder="0.25" title="The ends' pen in mm; empty: the string's" onCommit={(n) => onChange({ symbolWeight: n })} /><span className="muted small">pen</span>
            <input type="color" value={of('symbolColor') ?? '#000000'} title="The ends' colour" data-field="rebar-label-end-color" onChange={(e) => onChange({ symbolColor: e.target.value })} />
            {has('symbolColor') && <button type="button" className="link small" onClick={() => onChange({ symbolColor: null })}>Label's colour</button>}
          </div>
        </div>
      )}
      <label className="field-line"><span className="eyebrow">Text runs</span>
        <select value={dirKind} onChange={(e) => onChange({ direction: e.target.value === 'angle' ? `angle:${angle || 30}` : e.target.value })}>
          <option value="horizontal">Horizontal</option><option value="along">Along the bars</option><option value="angle">At an angle</option>
        </select>
        {dirKind === 'angle' && <><NumberField style={{ width: 56 }} value={angle} min={-180} max={180} suffix="°" onCommit={(n) => onChange({ direction: `angle:${n ?? 0}` })} /></>}
      </label>
      <label className="field-line"><span className="eyebrow">Stands</span>
        <select value={of('side') ?? 'auto'} onChange={(e) => onChange({ side: e.target.value })}>
          <option value="auto">Where it fits</option><option value="above">Above the bars</option><option value="below">Below the bars</option><option value="left">Left of the bars</option><option value="right">Right of the bars</option>
        </select>
        <NumberField style={{ width: 56 }} value={of('offset') ?? 4} min={0} max={100} onCommit={(n) => { if (n != null) onChange({ offset: n }); }} /><span className="muted small">mm off them</span>
      </label>
      {onReset && owned > 0 && <button type="button" className="link small" onClick={onReset}>Back to the project's style</button>}
    </div>
  );
}
