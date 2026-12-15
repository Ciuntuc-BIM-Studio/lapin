/**
 * A dimension in the inspector: what it measures, a value typed to drive it,
 * and, when it lost its element, freeing it. A string shows each segment's
 * value (typed: what follows moves too) and the text written over it, takes
 * points in and out, puts values moved by hand back on the line, and splits
 * into single dimensions; several selected that go on from one another join
 * into one string. A string of a group (forum topic 415) shows its place, its
 * offset from the reference or its gap from the chain before (typed: the chain
 * and those beyond it move), and is taken out of it; several are grouped.
 */

import { useEffect, useState, type ReactNode } from 'react';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { select, useUi } from '../../app/store';
import { startCommand } from '../../viewport/cad/session';
import type { DimensionInfo } from '../../viewport/dimensionEdit';
import { LengthField, NumberField } from '../../shell/cells';
import { VIEW_LEVEL_MODES, viewDatumChoice } from '../../shell/levelDatum';
import { SpotMarkPicker } from '../core/symbols/SpotMarkPicker';
import { runSteps } from '../../viewport/grips';
import { offsetStep } from './dimGroups';
import { SEG_ARROWS, SEG_ARROW_LABELS, SEG_DRAWN, SEG_DRAWN_LABELS, drawnArgs, drawnOf, segLooks, type SegDrawn } from './dimSegments';

export function DimensionSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const selected = useUi((s) => s.selected);
  const [d, setD] = useState<DimensionInfo | null>(null);
  // Another dimension selected: its rows start empty, and an earlier one's late answer is dropped (a value would drive the wrong segment).
  useEffect(() => setD(null), [node.id]);
  useEffect(() => {
    let live = true;
    void query<DimensionInfo>('drafting.dimension', { id: node.id }).then((r) => { if (live) setD(r); });
    return () => { live = false; };
  }, [node.id, nodes]);
  if (node.props.predefinedType !== 'DIMENSION' || !d) return null;
  const drive = (n: number | null, segment: number) => {
    if (n != null && n > 0) void execute('drafting.setDimensionValue', { id: node.id, value: n, segment });
  };
  const kind = d.kind ?? (node.props.dir ? 'linear' : 'aligned');
  // An angle in degrees, a slope as a ratio; any other measure is a length, in the project's unit.
  const unit = kind === 'angular' ? '°' : kind === 'slope' ? 'ratio' : null;
  const set = (attrs: Record<string, unknown>) => void execute('element.update', { id: node.id, attrs });
  const values = d.values ?? [d.value];
  const texts = Array.isArray(node.props.texts) ? (node.props.texts as unknown[]) : [];
  const textOf = (i: number) => String((values.length > 1 ? texts[i] : texts[i] ?? node.props.text) ?? '');
  const string = !d.kind && values.length > 1;
  // How each segment is drawn (forum topic 415): hidden, half its line off, its arrows; a string keeps one segment drawn.
  const looks = segLooks(node.props.segs, values.length);
  const segment = (i: number, args: Record<string, unknown>) => void execute('drafting.setDimensionSegment', { id: node.id, segment: i, ...args });
  // The segments whose value was moved by hand (dragged by its grip).
  const moved = (Array.isArray(node.props.textAt) ? (node.props.textAt as unknown[]) : []).flatMap((o, i) => (Array.isArray(o) ? [i] : []));
  // Other linear dimensions selected with this one: offered to join into one string.
  const others = selected.filter((id) => id !== node.id && nodes.get(id)?.props.predefinedType === 'DIMENSION' && !nodes.get(id)?.props.dimKind);
  const title = d.driving ? 'Type a value: the element it measures moves (and, in a string, what follows)' : 'Neither end holds on an element';
  return (
    <dl className="fields">
      <dt>Kind</dt><dd>{string ? `${kind} · ${values.length} segments` : kind}</dd>
      {kind === 'slope' && <><dt>Written as</dt><dd><select value={String(node.props.format ?? 'auto')} onChange={(e) => set({ format: e.target.value })}>
        <option value="auto">auto (% under 15 %, else degrees)</option><option value="%">%</option><option value="deg">degrees</option><option value="ratio">1:n</option>
      </select></dd></>}
      {kind === 'level' && <><dt title="Relative to ±0.00, as an altitude or both, over the view's">Written as</dt><dd><select data-field="dimension-level-datum" value={viewDatumChoice(node.props.datum)} onChange={(e) => set({ datum: e.target.value || null })}>
        <option value="">as the view's</option>
        {VIEW_LEVEL_MODES.map(([k, label]) => <option key={k} value={k}>{label}</option>)}
      </select></dd></>}
      {kind === 'level' && d.host && <><dt title="The level written is this element's top at the point: it follows the element when it moves or its offset changes">On element</dt><dd data-field="dimension-level-host">
        {d.host.name || d.host.id}{' '}
        <button type="button" title="Write the storey's level instead, as before" onClick={() => set({ host: null })}>Free it</button>
      </dd></>}
      {kind === 'level' && <><dt title="What the spot writes and the mark it takes from the standards: a floor's finish (its top) or its structure (its core's top, the layers over it taken off). In a section or an elevation the spot measures its point; this only chooses its mark.">Reads</dt><dd><select data-field="dimension-level-reads" value={typeof node.props.reads === 'string' ? node.props.reads : ''} onChange={(e) => set({ reads: e.target.value || null })}>
        <option value="">{d.reads === 'structure' ? 'automatic: structure' : 'automatic: finish'}</option>
        <option value="finish">finish (top)</option>
        <option value="structure">{d.finishOver ? "structure (core's top)" : 'structure'}</option>
      </select></dd></>}
      {kind === 'level' && <><dt title="The mark the spot is drawn with: its own, else the one Drafting standards give for what it stands on">Mark</dt><dd data-field="dimension-level-mark">
        <SpotMarkPicker field="dimension-level-mark-choice" value={typeof node.props.levelMark === 'string' ? node.props.levelMark : null} inheritLabel="As the standards" onChange={(m) => set({ levelMark: m })} />
      </dd></>}
      {values.map((v, i) => (
        <SegmentRow key={`${i}:${v}`} label={unit ? (string ? `Segment ${i + 1} (${unit})` : `Value (${unit})`) : string ? <>Segment {i + 1}</> : 'Value'}
          value={v} length={!unit} disabled={d.orphan || !(d.drives?.[i] ?? d.driving)} title={title}
          onValue={(n) => drive(n, i)} text={d.kind ? null : textOf(i)}
          onText={(t) => void execute('drafting.setDimensionText', { id: node.id, segment: i, text: t })}
          look={d.kind ? null : <>
            <select data-field={`dimension-segment-drawn-${i}`} value={drawnOf(looks[i])} title="How the segment is drawn: hidden (its value, line and ticks left out, the string still one), or half or all of its dimension line left out with its value kept"
              onChange={(e) => segment(i, drawnArgs(e.target.value as SegDrawn))}>
              {SEG_DRAWN.map((k) => <option key={k} value={k} disabled={k === 'hide' && looks.filter((x) => !x.hide).length <= 1 && !looks[i].hide}>{SEG_DRAWN_LABELS[k]}</option>)}
            </select>
            <select data-field={`dimension-segment-arrows-${i}`} value={looks[i].arrows ?? ''} title="Where the segment's arrows stand (a style with arrows): as the style's arrow fit says, inside or outside its extension lines"
              onChange={(e) => segment(i, { arrows: e.target.value })}>
              {SEG_ARROWS.map((k) => <option key={k} value={k}>{SEG_ARROW_LABELS[k]}</option>)}
            </select>
          </>} />
      ))}
      {!d.kind && <>
        <dt />
        <dd>
          <button type="button" title="Click points to put into the string, each where it falls along its line (DIMADD)" onClick={() => { select(node.id); void startCommand('DIMADD'); }}>Add points</button>
          {string && <button type="button" title="Click near points to take them out of the string; Ctrl/⌘-click on a point's grip does the same (DIMDEL)" onClick={() => { select(node.id); void startCommand('DIMDEL'); }}>Remove points</button>}
          {moved.length > 0 && <button type="button" title="Every value moved by hand back on its line (one: Ctrl/⌘-click its grip)"
            onClick={() => void Promise.all(moved.map((i) => execute('drafting.moveDimensionText', { id: node.id, segment: i, reset: true })))}>Texts back on the line</button>}
          {string && <button type="button" title="One single dimension per segment" onClick={() => void execute('drafting.splitDimension', { id: node.id }).then((r) => {
            const ids = (r as { ids?: string[] } | null)?.ids;
            if (ids?.length) select(ids[0]);
          })}>Split into single dimensions</button>}
          {others.length > 0 && <button type="button" title="The selected dimensions, going on from one another on one dimension line, as one string"
            onClick={() => void execute('drafting.joinDimensions', { ids: [node.id, ...others] }).then((r) => { const id = (r as { id?: string } | null)?.id; if (id) select(id); })}>Join into a string</button>}
        </dd>
      </>}
      {!d.kind && d.group && <>
        <dt title="The strings of a group stand one beyond the other, the first at its offset from what it measures, each other at its gap from the chain before">Group</dt>
        <dd data-field="dimension-group">{`${d.group.index + 1} / ${d.group.count}`}{d.group.generator ? <span className="muted small"> · {d.group.generator === 'room' ? 'Room dimensions' : 'Exterior dimensions'}</span> : null}</dd>
        <dt title={d.group.index === 0 ? 'From what the chain measures (the wall face, the room side) to its line: typed, the group moves, the measured points staying' : 'From the chain before to this one: typed, this chain and those beyond it move'}>
          {d.group.index === 0 ? 'Offset from the reference' : 'Gap from the chain before'}
        </dt>
        <dd><LengthField metres={d.group.index === 0 ? d.group.offset ?? null : d.group.gap ?? null} testId="dimension-group-distance" min={1e-6} readOnly={node.editable === false}
          onCommit={(v) => { const now = d.group!.index === 0 ? d.group!.offset : d.group!.gap; if (v != null && now != null) void runSteps([offsetStep(node.id, now, v)]); }} /></dd>
        <dt />
        <dd>
          <button type="button" data-field="dimension-ungroup" title="This string on its own: a generated one becomes yours, and is never replaced when its group is made again" onClick={() => void execute('drafting.ungroupDimensions', { ids: [node.id] })}>Take out of group</button>
          {d.group.count > 1 && <button type="button" title="Every string of the group" onClick={() => useUi.setState({ selected: d.group!.ids, selection: d.group!.ids[d.group!.ids.length - 1] })}>Select the group</button>}
        </dd>
      </>}
      {!d.kind && others.length > 0 && others.some((id) => nodes.get(id)?.props.dimGroup !== node.props.dimGroup || !node.props.dimGroup) && <>
        <dt />
        <dd><button type="button" data-field="dimension-group-make" title="The selected parallel strings stacked as one group: a distance typed moves a chain and those beyond it"
          onClick={() => void execute('drafting.groupDimensions', { ids: [node.id, ...others] })}>Group dimensions</button></dd>
      </>}
      {d.orphan && <>
        <dt />
        <dd className="error-text">It lost its element. <button type="button" onClick={() => void execute('drafting.freeDimensions', { ids: [node.id] })}>Free it</button></dd>
      </>}
    </dl>
  );
}

function SegmentRow({ label, value, length, disabled, title, onValue, text, onText, look }: {
  label: ReactNode; value: number | null; length: boolean; disabled: boolean; title: string; onValue: (n: number | null) => void; text: string | null; onText: (t: string) => void; look?: ReactNode;
}) {
  return <>
    <dt>{label}</dt>
    <dd>
      {length
        ? <LengthField metres={value} placeholder="∞" readOnly={disabled} title={title} min={1e-6} onCommit={onValue} />
        : <NumberField value={value == null ? null : Math.round(value * 1000) / 1000} placeholder="∞" readOnly={disabled} title={title} onCommit={onValue} />}
      {text != null && <input defaultValue={text} placeholder="text" title="Written over the segment instead of its measure (empty: the measure); <> or {value} in it stands for the measure, so a prefix or a suffix keeps the value live (<> typ.)"
        onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} onBlur={(e) => { if (e.target.value !== text) onText(e.target.value); }} />}
      {look}
    </dd>
  </>;
}
