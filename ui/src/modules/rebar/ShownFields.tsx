/**
 * Which bars a distribution, a rebar set or a free bar set draws in views (docs/plan-rebar-symbolic.md, decision 3480): the mode,
 * which one, how many in the middle, the list typed from 1, and the bar picked with a click in a view (Pick in the view: that bar
 * alone; Add in the view: into the list). Every change is one `rebar.display` (or `rebar.showBar` for a click); the project's
 * defaults are set in Rebar settings with the same fields.
 */

import { useEffect, useState } from 'react';
import { Crosshair } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef } from '../../platform/module';
import { execute } from '../../engine/session';
import { activate } from '../../platform/modules';
import { NumberField } from '../../shell/cells';
import { useRebarSettings } from './LabelStyleFields';
import { displayOf, indicesText, parseIndices, withMode, type BarDisplay, type DisplayKind, type DisplayMode } from './display';

/** The distribution the next click in a view chooses a bar of, and whether it adds it to the list. */
let picking: { id: string; add: boolean } | null = null;

/** A click in a view on (or near) a bar of the distribution chosen in its properties: that bar shown (`rebar.showBar`). */
export const pickShownTool: ToolDef = {
  id: 'rebar.pickShown', label: 'Pick the shown bar', icon: Crosshair,
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => {
    if (!picking || !p) return;
    await ctx.execute('rebar.showBar', { id: picking.id, viewId: ctx.viewId, at: [p.x, p.y], add: picking.add });
  },
};

function pickIn(id: string, add: boolean) {
  picking = { id, add };
  activate(pickShownTool);
}

const MODE_LABELS: Record<DisplayMode, string> = { all: 'All bars', ends: 'The ends', one: 'One bar', middle: 'Bars in the middle', list: 'Chosen bars' };

/** The list typed from 1, applied when left or on Enter (a half-typed list is not sent). */
function ListInput({ value, onCommit }: { value: string; onCommit: (indices: number[]) => void }) {
  const [text, setText] = useState(value);
  const [bad, setBad] = useState(false);
  useEffect(() => { setText(value); setBad(false); }, [value]);
  const apply = () => { const v = parseIndices(text); if (v == null) setBad(true); else if (text.trim() !== value) onCommit(v); };
  return <input className={`cell${bad ? ' bad' : ''}`} type="text" value={text} spellCheck={false} data-no-i18n data-field="rebar-shown-list" style={{ width: 110 }}
    placeholder="1 5 9" title="The bars shown, counted from 1 at the start" onChange={(e) => { setText(e.target.value); setBad(false); }} onBlur={apply}
    onKeyDown={(e) => { if (e.key === 'Enter') e.currentTarget.blur(); e.stopPropagation(); }} />;
}

/** The display's own fields: the mode and what it needs. */
export function ShownFields({ value, onChange, testId }: { value: BarDisplay; onChange: (d: BarDisplay) => void; testId?: string }) {
  return (
    <div className="row small" data-field={testId ?? 'rebar-shown'}>
      <select value={value.mode} title="Which bars the views draw" data-field="rebar-shown-mode" onChange={(e) => onChange(withMode(value, e.target.value as DisplayMode))}>
        {(Object.keys(MODE_LABELS) as DisplayMode[]).map((m) => <option key={m} value={m}>{MODE_LABELS[m]}</option>)}
      </select>
      {value.mode === 'one' && <NumberField style={{ width: 52 }} value={value.index != null ? value.index + 1 : null} min={1} integer testId="rebar-shown-index"
        title="Which bar, counted from 1 at the start; empty: the middle one" onCommit={(n) => onChange(n == null ? { mode: 'one' } : { mode: 'one', index: n - 1 })} />}
      {value.mode === 'middle' && <NumberField style={{ width: 52 }} value={value.count ?? 3} min={1} max={1000} integer testId="rebar-shown-count"
        title="How many bars about the middle" onCommit={(n) => { if (n != null) onChange({ mode: 'middle', count: n }); }} />}
      {value.mode === 'list' && <ListInput value={indicesText(value.indices)} onCommit={(indices) => onChange({ mode: 'list', indices })} />}
    </div>
  );
}

/** The Shown block of a distribution's, a rebar set's or a free bar set's properties. */
export function ShownBlock({ node, kind }: { node: NodeDto; kind: DisplayKind }) {
  const settings = useRebarSettings();
  const { display, own } = displayOf(node.props, kind, settings?.display);
  const set = (d: BarDisplay | null) => void execute('rebar.display', { id: node.id, display: d });
  return (
    <div className="layers" data-field="rebar-shown-block">
      <label className="field-line"><span className="eyebrow">Shown</span></label>
      <ShownFields value={display} onChange={set} />
      <div className="row small">
        <button type="button" className="btn small" data-action="rebar-pick-shown" title="Click a bar of this distribution in a view: it becomes the one shown" onClick={() => pickIn(node.id, false)}>Pick in the view</button>
        <button type="button" className="btn small" data-action="rebar-add-shown" title="Click a bar of this distribution in a view: it is shown too (or no longer, clicked again)" onClick={() => pickIn(node.id, true)}>Add in the view</button>
      </div>
      {own && <button type="button" className="link small" onClick={() => set(null)}>Back to the project's</button>}
      <p className="muted small">Seen face on, a view draws only these bars, with the string from the first bar to the last; seen across, every bar. The schedule, the quantities and 3D always count them all.</p>
    </div>
  );
}
