/**
 * The field schedule's editor (docs/plan-user-extensibility.md §11): what it lists (the elements, or their parts: audit S1; the
 * dimensions and conditions on any field, the model's own or a file's property), how it groups, its columns (a field or a
 * formula, aggregated, its decimals or format), the order of its rows, its subtotals and the totals.
 * Apply is one `architecture.updateSchedule`: one undo step. It edits the schedule in front.
 */

import { NumberField } from '../../shell/cells';
import { DialogFrame, FrameRow } from '../../shell/DialogFrame';
import { useDialogFrames } from '../../shell/dialogFrameState';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { useEffect, useMemo, useState } from 'react';
import { ArrowDown, ArrowDownWideNarrow, ArrowUp, EyeOff, Plus, TableCellsMerge, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { ConditionGroupEditor } from '../../shell/ConditionGroupEditor';
import { fromNativeGroup, toNativeGroup, type UGroup } from '../../shell/conditionGroup';
import { FieldPicker } from '../../shell/FieldPicker';
import {
  AGGREGATES, AGGREGATE_LABELS, DIMENSIONS, THIS_SHEET, UNITS, cleanOptions, fieldValuesAt, moved, partSources, shortToken, sortOf,
  type Condition, type FieldColumn, type FieldGroupDef, type FieldOptions, type PartSource,
} from '../../shell/fieldSchedule';
import { VIEW_LEVEL_MODES } from '../../shell/levelDatum';

const LEVEL_TIP = 'Its values are levels, written as the drawings write them: as the project\'s, relative to ±0.00, as altitudes or both';
const SHEET_HIDDEN_TIP = 'Hidden on sheets: the column stays in the schedule, the CSV and the workbook, but sheets and their PDF and DXF leave it out';
const MERGE_TIP = 'Merge repeated values: rows next to each other with the same value show it once, in one cell over those rows (within the merged columns to its left)';

/** Chips and a box that adds what is typed (or picked from the project's values). */
function Chips({ list, onChange, suggest, label, testId, onAsk }: { list: string[]; onChange: (l: string[]) => void; suggest: string[]; label: string; testId: string; onAsk?: () => void }) {
  const [typed, setTyped] = useState('');
  const add = (v: string) => { const t = v.trim(); if (t && !list.includes(t)) onChange([...list, t]); setTyped(''); };
  const listId = `fs-${testId}`;
  return (
    <div className="fs-chips" data-testid={testId}>
      <span className="fs-chips-label">{label}</span>
      {list.map((v) => <span key={v} className="chip on" data-no-i18n>{v}<button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => onChange(list.filter((x) => x !== v))}><X size={10} /></button></span>)}
      <input list={listId} value={typed} placeholder="All" onFocus={onAsk} onChange={(e) => { setTyped(e.target.value); if (suggest.includes(e.target.value)) add(e.target.value); }}
        onKeyDown={(e) => { if (e.key === 'Enter') add(typed); }} onBlur={() => add(typed)} />
      <datalist id={listId}>{suggest.filter((s) => !list.includes(s)).map((s) => <option key={s} value={s} />)}</datalist>
    </div>
  );
}

function Order({ i, n, on }: { i: number; n: number; on: (by: -1 | 1) => void }) {
  return <>
    <button type="button" className="icon mini" disabled={i === 0} title="Move up" aria-label="Move up" onClick={() => on(-1)}><ArrowUp size={11} /></button>
    <button type="button" className="icon mini" disabled={i === n - 1} title="Move down" aria-label="Move down" onClick={() => on(1)}><ArrowDown size={11} /></button>
  </>;
}

export function FieldScheduleDialog() {
  const id = useUi((s) => s.scheduleId);
  const node = useSession((s) => (id ? s.nodes.get(id) : undefined));
  const [o, setO] = useState<FieldOptions>(() => ({ ...((node?.props.fields as FieldOptions | undefined) ?? {}) }));
  const [values, setValues] = useState<Record<string, string[]>>({});
  const [sources, setSources] = useState<PartSource[]>([]);
  // The filter's conditions in the one editor: all or any, and groups of them inside.
  const [group, setGroup] = useState<UGroup>(() => { const f = (node?.props.fields as FieldOptions | undefined)?.filter; return fromNativeGroup({ match: f?.match, conditions: f?.conditions, nested: f?.nested }); });
  const close = () => useUi.setState({ dialog: null });
  const frameOn = useDialogFrames((st) => st.newFrame);
  // The values a filter's boxes suggest are read when a box is first used, not at every opening: each is a pass over every element.
  const version = useSession((s) => s.version);
  // The project's sheets, for the filter by sheet (decision 4885).
  const nodes = useSession((s) => s.nodes);
  const sheetList = useMemo(() => [...nodes.values()].filter((n) => n.type === 'LapinSheet')
    .map((n) => ({ id: n.id, name: `${String(n.props.number ?? '')} · ${n.name}`.replace(/^ · /, '') })), [nodes]);
  const [asked, setAsked] = useState<ReadonlySet<string>>(new Set());
  useEffect(() => {
    let live = true;
    void partSources().then((p) => { if (live) setSources(p); });
    return () => { live = false; };
  }, []);
  useEffect(() => {
    let live = true;
    for (const d of DIMENSIONS) if (asked.has(d.key)) void fieldValuesAt(d.field, version).then((v) => { if (live) setValues((x) => ({ ...x, [d.key]: v })); }).catch(() => undefined);
    return () => { live = false; };
  }, [asked, version]);
  // Listing parts: their own fields first in every picker.
  const partFields = useMemo((): FieldGroupDef[] => {
    const src = sources.find((x) => x.source === o.source);
    return src ? [{ id: 'parts', label: src.label, fields: src.fields.map((f) => ({ token: f.key, label: f.label, kind: 'text' as const, count: 0, examples: [] })) }] : [];
  }, [sources, o.source]);
  if (!node) return null;
  const filter = o.filter ?? {};
  const columns = o.columns ?? [];
  const groupBy = o.groupBy ?? [];
  const sort = (o.sort ?? []).map(sortOf);
  const subtotals = o.subtotals ?? [];
  const setFilter = (patch: Partial<typeof filter>) => setO({ ...o, filter: { ...filter, ...patch } });
  const setColumn = (i: number, patch: Partial<FieldColumn>) => setO({ ...o, columns: columns.map((c, j) => (j === i ? { ...c, ...patch } : c)) });
  const apply = async () => {
    const r = await execute('architecture.updateSchedule', { id: node.id, fields: cleanOptions(o) });
    if (r !== null) close(); else notify('The schedule was not changed: see the message at the bottom.');
  };
  const inner = (<>
          <p className="muted small">A field schedule lists any field of the elements, the model's own and those a file brings (a property of an imported IFC): filter them, group them and add up their values. It follows the model.</p>

          {(sources.length > 0 || o.source) && <>
            <h4 className="eyebrow">Rows</h4>
            <p className="muted small">One row for each element, or for each part of the elements (a plant of a planting, a timber member): the fields of the part first, then its element's.</p>
            <div className="dframe-group-body"><FrameRow label="Rows"><select value={o.source ?? ''} data-testid="fs-source" aria-label="Rows" onChange={(e) => setO({ ...o, source: e.target.value || undefined })}>
              <option value="">Elements</option>
              {sources.map((x) => <option key={x.source} value={x.source}>{x.label}</option>)}
              {o.source && !sources.some((x) => x.source === o.source) && <option value={o.source} data-no-i18n>{o.source}</option>}
            </select></FrameRow></div>
          </>}

          <h4 className="eyebrow">Which elements</h4>
          {DIMENSIONS.map((d) => (
            <Chips key={d.key} list={filter[d.key] ?? []} onChange={(l) => setFilter({ [d.key]: l })} suggest={values[d.key] ?? []} label={d.label} testId={`fs-${d.key}`} onAsk={() => setAsked((a) => (a.has(d.key) ? a : new Set(a).add(d.key)))} />
          ))}
          {/* Filter by sheet (decision 4885): what the views on these sheets show, as they show it. */}
          <div className="fs-chips" data-testid="fs-sheets" title="Only the elements the views on these sheets show, as their drawings show them (their Visibility / Graphics and the elements hidden in them)">
            <span className="fs-chips-label">On sheets</span>
            {(o.sheets ?? []).map((sid) => <span key={sid} className="chip on">{sid === THIS_SHEET ? <span>This sheet</span> : <span data-no-i18n>{sheetList.find((x) => x.id === sid)?.name ?? sid}</span>}<button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => setO({ ...o, sheets: (o.sheets ?? []).filter((x) => x !== sid) })}><X size={10} /></button></span>)}
            <select value="" aria-label="On sheets" data-testid="fs-sheets-add" onChange={(e) => { const v = e.target.value; if (v && !(o.sheets ?? []).includes(v)) setO({ ...o, sheets: [...(o.sheets ?? []), v] }); }}>
              <option value="">{(o.sheets ?? []).length ? 'Add a sheet' : 'Any sheet or none'}</option>
              {!(o.sheets ?? []).includes(THIS_SHEET) && <option value={THIS_SHEET}>This sheet (each the schedule is placed on)</option>}
              {sheetList.filter((x) => !(o.sheets ?? []).includes(x.id)).map((x) => <option key={x.id} value={x.id} data-no-i18n>{x.name}</option>)}
            </select>
          </div>
          <ConditionGroupEditor testPrefix="fs" allowGroups group={group} newCondition={() => ({ field: '', op: '=', value: '' })}
            onChange={(g) => { setGroup(g); const n = toNativeGroup(g); setFilter({ match: n.match, conditions: n.conditions as Condition[], nested: n.nested }); }} />

          <h4 className="eyebrow">Group by</h4>
          <p className="muted small">One row for each different value of these fields, in this order. Nothing here: one row for each element.</p>
          <div className="fs-rows" data-testid="fs-groupby">
            {groupBy.map((g, i) => (
              <div className="fs-row" key={i}>
                <FieldPicker value={g} extra={partFields} onPick={(t) => setO({ ...o, groupBy: groupBy.map((x, j) => (j === i ? t : x)) })} testId={`fs-group-${i}`} />
                <Order i={i} n={groupBy.length} on={(by) => setO({ ...o, groupBy: moved(groupBy, i, by) })} />
                <button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => setO({ ...o, groupBy: groupBy.filter((_, j) => j !== i) })}><Trash2 size={12} /></button>
              </div>
            ))}
            <button type="button" className="btn small" data-testid="fs-add-group" onClick={() => setO({ ...o, groupBy: [...groupBy, ''] })}><Plus size={12} />Field</button>
          </div>
          {groupBy.length > 0 && <FrameRow label="Show the grouping fields as the first columns"><input type="checkbox" checked={o.groupColumns !== false} onChange={(e) => setO({ ...o, groupColumns: e.target.checked ? undefined : false })} data-testid="fs-group-columns" /></FrameRow>}
          {/* Rychlas's right-hand table (forum topic 121): a storey written once over its rows. */}
          {groupBy.length > 0 && o.groupColumns !== false && <FrameRow label="Merge their repeated values" title={MERGE_TIP}><input type="checkbox" checked={o.mergeGroups === true} onChange={(e) => setO({ ...o, mergeGroups: e.target.checked || undefined })} data-testid="fs-merge-groups" /></FrameRow>}

          {/* Its own meaning: a table's columns, not structural ones (in Romanian Coloane, not Stâlpi). */}
          <h4 className="eyebrow" data-i18n-ctx="schedule">Columns</h4>
          <p className="muted small">A field or a formula (= NetSideArea * 1.1). When rows are grouped, the aggregate says how a column's values are added up.</p>
          <p className="muted small">In a formula, @total(field) is the field's sum over the whole schedule and @group(field) its sum over the row's group (its subtotal values, else its grouping): = Area / @total(Area).</p>
          <div className="fs-rows" data-testid="fs-columns">
            {columns.map((c, i) => {
              const formula = c.formula !== undefined;
              return (
                <div className="fs-row fs-column" key={i}>
                  {formula
                    ? <input className="fs-formula" value={c.formula ?? ''} placeholder="= NetSideArea * 1.1" aria-label="Formula" onChange={(e) => setColumn(i, { formula: e.target.value.replace(/^\s*=\s*/, '') })} />
                    : <FieldPicker value={c.field ?? ''} extra={partFields} onPick={(t) => setColumn(i, { field: t })} testId={`fs-col-field-${i}`} />}
                  <button type="button" className={`chip${formula ? ' on' : ''}`} title="A formula instead of a field" aria-label="A formula instead of a field" onClick={() => setColumn(i, formula ? { formula: undefined, field: '' } : { formula: '', field: undefined })}>=</button>
                  <input className="fs-heading" value={c.heading ?? ''} placeholder={c.field ? shortToken(c.field) : 'Heading'} aria-label="Heading" onChange={(e) => setColumn(i, { heading: e.target.value })} />
                  <select value={c.aggregate ?? ''} aria-label="Aggregate" onChange={(e) => setColumn(i, { aggregate: (e.target.value || undefined) as FieldColumn['aggregate'] })}>
                    <option value="">Automatic</option>{AGGREGATES.map((a) => <option key={a} value={a}>{AGGREGATE_LABELS[a]}</option>)}
                  </select>
                  <input list="fs-units" className="fs-unit" value={c.unit ?? ''} placeholder="Unit" aria-label="Unit" onChange={(e) => setColumn(i, { unit: e.target.value })} />
                  <NumberField min={0} max={9} integer blank className="fs-decimals" value={c.decimals} placeholder="Dec." title="Decimals" onCommit={(v) => setColumn(i, { decimals: v ?? undefined })} />
                  <input className="fs-format" value={c.format ?? ''} placeholder="Format" aria-label="Format" title="A number format instead of the decimals: 0.## at most two, 0.00 always two" onChange={(e) => setColumn(i, { format: e.target.value || undefined })} />
                  {/* Levels as the drawings write them (decision 867): the project's datum, relative, altitudes or both. */}
                  <select className="fs-level" data-testid={`fs-col-level-${i}`} value={c.level ?? ''} aria-label="Level" title={LEVEL_TIP} onChange={(e) => setColumn(i, { level: (e.target.value || undefined) as FieldColumn['level'] })}>
                    <option value="">not a level</option><option value="project">as the project's</option>
                    {VIEW_LEVEL_MODES.map(([k, label]) => <option key={k} value={k}>{label}</option>)}
                  </select>
                  <button type="button" className={`chip${c.merge ? ' on' : ''}`} data-testid={`fs-col-merge-${i}`} title={MERGE_TIP} aria-label="Merge repeated values" aria-pressed={c.merge === true} onClick={() => setColumn(i, { merge: c.merge ? undefined : true })}><TableCellsMerge size={12} /></button>
                  <button type="button" className={`chip${c.sheetHidden ? ' on' : ''}`} data-testid={`fs-col-sheet-hidden-${i}`} title={SHEET_HIDDEN_TIP} aria-label="Hidden on sheets" aria-pressed={c.sheetHidden === true} onClick={() => setColumn(i, { sheetHidden: c.sheetHidden ? undefined : true })}><EyeOff size={12} /></button>
                  <Order i={i} n={columns.length} on={(by) => setO({ ...o, columns: moved(columns, i, by) })} />
                  <button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => setO({ ...o, columns: columns.filter((_, j) => j !== i) })}><Trash2 size={12} /></button>
                </div>
              );
            })}
            <datalist id="fs-units">{UNITS.map((u) => <option key={u} value={u} />)}</datalist>
            <button type="button" className="btn small" data-testid="fs-add-column" data-i18n-ctx="schedule" onClick={() => setO({ ...o, columns: [...columns, { field: '' }] })}><Plus size={12} />Column</button>
          </div>

          <h4 className="eyebrow">Sort by</h4>
          <p className="muted small">The rows in the order of these fields; equal ones as the model has them. Nothing here: by their cells, left to right.</p>
          <div className="fs-rows" data-testid="fs-sort">
            {sort.map((x, i) => (
              <div className="fs-row" key={i}>
                <FieldPicker value={x.field} extra={partFields} onPick={(t) => setO({ ...o, sort: sort.map((y, j) => (j === i ? { ...y, field: t } : y)) })} testId={`fs-sort-${i}`} />
                <button type="button" className={`chip${x.desc ? ' on' : ''}`} title="Descending" aria-label="Descending" onClick={() => setO({ ...o, sort: sort.map((y, j) => (j === i ? { ...y, desc: !y.desc } : y)) })}><ArrowDownWideNarrow size={12} /></button>
                <Order i={i} n={sort.length} on={(by) => setO({ ...o, sort: moved(sort, i, by) })} />
                <button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => setO({ ...o, sort: sort.filter((_, j) => j !== i) })}><Trash2 size={12} /></button>
              </div>
            ))}
            <button type="button" className="btn small" data-testid="fs-add-sort" onClick={() => setO({ ...o, sort: [...sort, { field: '', desc: false }] })}><Plus size={12} />Field</button>
          </div>

          <h4 className="eyebrow">Subtotals by</h4>
          <p className="muted small">A totals line for each value of these fields, after the rows.</p>
          <div className="fs-rows" data-testid="fs-subtotals">
            {subtotals.map((g, i) => (
              <div className="fs-row" key={i}>
                <FieldPicker value={g} extra={partFields} onPick={(t) => setO({ ...o, subtotals: subtotals.map((x, j) => (j === i ? t : x)) })} testId={`fs-subtotal-${i}`} />
                <Order i={i} n={subtotals.length} on={(by) => setO({ ...o, subtotals: moved(subtotals, i, by) })} />
                <button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => setO({ ...o, subtotals: subtotals.filter((_, j) => j !== i) })}><Trash2 size={12} /></button>
              </div>
            ))}
            <button type="button" className="btn small" data-testid="fs-add-subtotal" onClick={() => setO({ ...o, subtotals: [...subtotals, ''] })}><Plus size={12} />Field</button>
          </div>
          {subtotals.some((g) => g.trim()) && (
            <div className="dframe-group-body">
              <FrameRow label="Totals under each group" title="Each subtotal line right under the rows of its value, the grand total last; the rows of a value are kept together"><input type="checkbox" checked={o.subtotalsUnder === true} onChange={(e) => setO({ ...o, subtotalsUnder: e.target.checked || undefined })} data-testid="fs-subtotals-under" /></FrameRow>
              <FrameRow label="Group headings" title="A heading row over the rows of each value of the subtotal fields, at each level; with several fields, a totals line at each level too"><input type="checkbox" checked={o.groupHeadings === true} onChange={(e) => setO({ ...o, groupHeadings: e.target.checked || undefined })} data-testid="fs-group-headings" /></FrameRow>
            </div>
          )}

          <div className="dframe-group-body">
            <FrameRow label="Total row"><input type="checkbox" checked={o.totals !== false} onChange={(e) => setO({ ...o, totals: e.target.checked })} data-testid="fs-totals" /></FrameRow>
            {o.totals !== false && <FrameRow label="Total row under a single row too"><input type="checkbox" checked={o.totals === 'always'} onChange={(e) => setO({ ...o, totals: e.target.checked ? 'always' : true })} data-testid="fs-totals-always" /></FrameRow>}
            <FrameRow label="Count column when grouped"><input type="checkbox" checked={o.count !== false} onChange={(e) => setO({ ...o, count: e.target.checked })} data-testid="fs-count" /></FrameRow>
            {!o.source && <FrameRow label="Linked elements" title="The elements of the linked projects held apart, read-only rows, their link named in the Link field"><input type="checkbox" checked={o.links === true} onChange={(e) => setO({ ...o, links: e.target.checked || undefined })} data-testid="fs-links" /></FrameRow>}
          </div>
  </>);
  const footer = <DialogFooter mode="commit"
          onClose={close}
          primary={{ label: 'Apply', 'data-testid': 'fs-apply', onClick: () => void apply() }} />;
  if (frameOn) {
    return <DialogFrame id="fieldSchedule" dataDialog="fieldSchedule" testId="field-schedule-dialog" className="wide field-schedule-dialog" title={node.name} rawTitle onClose={close} backdropCloses
      centre={<div className="dframe-pad" data-enter="own">{inner}</div>} footer={footer} />;
  }
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div data-enter="own" className="dialog wide field-schedule-dialog" role="dialog" aria-label="Field schedule" data-testid="field-schedule-dialog" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title" data-no-i18n>{node.name}</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">{inner}</div>
        {footer}
      </div>
    </div>
  );
}
