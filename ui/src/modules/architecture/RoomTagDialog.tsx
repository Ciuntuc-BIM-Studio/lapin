/**
 * Room tag…: what every room's stamp in plan shows, one line under another,
 * each a field of the room (its name, number, function, area, perimeter…) or
 * a text of one's own. It writes the room tag type of the project's drafting
 * standards (its template, "{name}|{number}|{area}" by default), which
 * Drafting standards → Tags shows as text. A line may read the room's own
 * parameters, its storey's and the project's (decision 551); the stamp may
 * instead be a symbol of one's own whose texts read the same fields (decision 552).
 * Report #215: the lines' spacing, the area's decimals and decimal mark, the scales each line shows at and its DXF layer.
 */

import { backdropClose } from '../../shell/Dialog';
import { useEffect, useState } from 'react';
import { ArrowDown, ArrowUp, Plus, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { PendingDialog } from '../core/PendingDialog';
import { SymbolPicker, useSymbolList } from '../core/symbols/SlotPicker';
import { parseDecimal } from '../../app/decimal';
import { autoLayer, readLines, writeLines, type StampLine, type TagLineDto } from './roomTagLines';

type TagType = {
  id: string; name?: string; shape?: string; template?: string; classes?: string | string[]; symbol?: string | null;
  lineSpacing?: number | null; areaDecimals?: number | null; decimalSeparator?: string | null; lines?: (TagLineDto | null)[] | null; lineLayers?: boolean | null;
};

/** The room's fields a stamp line can show (the engine's Rooms.Values and the room's attributes). */
const ROOM_FIELDS: { key: string; label: string }[] = [
  { key: 'name', label: 'Name' }, { key: 'number', label: 'Number' }, { key: 'function', label: 'Function' },
  { key: 'department', label: 'Department' }, { key: 'area', label: 'Area' }, { key: 'grossArea', label: 'Gross area' },
  { key: 'perimeter', label: 'Perimeter' }, { key: 'height', label: 'Height' }, { key: 'volume', label: 'Volume' },
  { key: 'finishFloor', label: 'Floor finish' },
  // From the room's finish, worked out on every ask (forum topic 84).
  { key: 'finish.name', label: 'Finish' }, { key: 'finish.floor', label: 'Finish: floor' },
  { key: 'finish.walls', label: 'Finish: walls' }, { key: 'finish.ceiling', label: 'Finish: ceiling' },
];

const TEXT = '';
/** A line's field when it is exactly one, else '' (a text of one's own). */
const fieldOf = (line: string) => /^\{([^{}=|]+)\}$/.exec(line.trim())?.[1] ?? TEXT;

/** A field the engine offers for a room (params.fields): its parameters and its scopes' (decision 551: its storey's, the project's). */
interface FieldDto { field: string; set: string | null; name: string; group: string; value: string }
const SCOPE_GROUPS: [string, string][] = [['element', 'Parameters'], ['storey', 'Its storey'], ['building', 'Its building'], ['site', 'Its site'], ['project', 'The project']];

/** What a room can show beyond its own fields, read on a room of the model (none yet: nothing more). */
function useRoomFields(): FieldDto[] {
  const nodes = useSession((s) => s.nodes);
  const sample = [...nodes.values()].find((n) => n.type === 'IfcSpace')?.id;
  const [fields, setFields] = useState<FieldDto[]>([]);
  useEffect(() => {
    let live = true;
    if (sample) void query<FieldDto[]>('params.fields', { id: sample }).then((r) => { if (live) setFields(Array.isArray(r) ? r : []); });
    else setFields([]);
    return () => { live = false; };
  }, [sample, nodes]);
  return fields.filter((f) => !ROOM_FIELDS.some((r) => r.key === f.field) && !['mark', 'class', 'type'].includes(f.field));
}


/** The room tag type: the first that tags IfcSpace with a room's shape, as the engine picks it. */
const roomTag = (types: TagType[]) => types.find((t) => t.shape === 'room' && (Array.isArray(t.classes) ? t.classes : String(t.classes ?? '').split(/[,\s]+/)).includes('IfcSpace'));

export function RoomTagDialog() {
  const nodes = useSession((s) => s.nodes);
  const [tag, setTag] = useState<TagType | null>(null);
  const [rows, setRows] = useState<StampLine[]>([]);
  const [missing, setMissing] = useState(false);
  const more = useRoomFields();
  const symbols = useSymbolList();
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => {
    let live = true;
    void query<{ tagTypes: TagType[] }>('standards.get').then((b) => {
      if (!live || !b) return;
      const t = roomTag(b.tagTypes ?? []);
      setMissing(!t);
      setTag(t ?? { id: 'room', name: 'Room stamp', shape: 'room', template: '{name}|{number}|{area}', classes: ['IfcSpace'] });
    });
    return () => { live = false; };
  }, [nodes]);
  useEffect(() => { if (tag) setRows(readLines(tag.template ?? '', tag.lines)); }, [tag]);
  if (!tag) return <PendingDialog title="Room tag" />;
  const lines = rows.map((r) => r.text);
  /** One change of the type: its fields given (a missing room tag type is made whole first). */
  const set = (fields: Partial<TagType>) => void execute('standards.set', { kind: 'tag', entry: missing ? { ...tag, ...fields } : { id: tag.id, ...fields } });
  const saveRows = (next: StampLine[]) => {
    setRows(next);
    const w = writeLines(next);
    if (w.template) set({ template: w.template, lines: w.lines });
  };
  const save = (next: string[]) => saveRows(next.map((text, i) => ({ ...(rows[i] ?? { from: null, to: null, layer: '' }), text })));
  const setRow = (i: number, patch: Partial<StampLine>) => saveRows(rows.map((r, j) => (j === i ? { ...r, ...patch } : r)));
  // A symbol of one's own drawn instead of the lines (decision 552); none: the lines.
  const setSymbol = (symbol: string | null) => set({ ...(missing ? { template: writeLines(rows).template || tag.template } : {}), symbol });
  const move = (i: number, d: number) => { const n = [...rows]; [n[i], n[i + d]] = [n[i + d]!, n[i]!]; saveRows(n); };
  const unused = ROOM_FIELDS.find((f) => !lines.some((l) => fieldOf(l) === f.key));
  const scaleOf = (text: string) => { const n = Math.round(Number(text.trim().replace(/^1\s*:\s*/, ''))); return text.trim() && n >= 1 ? n : null; };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Room tag" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Room tag</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <div className="row" data-testid="room-tag-symbol">
            <span title="A symbol of your own drawn as every room's stamp: its texts' {fields} read the room ({number}, {name}, {area}, its parameters, {storey.code}…), as the lines below do">Drawn as</span>
            <SymbolPicker field="room-tag-symbol" value={tag.symbol ?? null} list={symbols} category="annotation" noneLabel="The lines below" onChange={setSymbol} />
            <button type="button" className="btn small" title="Draw a symbol, or change one: its texts may hold fields such as {storey.code}.{number}" onClick={() => useUi.setState({ dialog: 'symbols' })}>Symbols…</button>
          </div>
          {tag.symbol && <p className="muted small">The symbol is drawn instead of the lines; the lines stay for a project without it.</p>}
          <p className="muted small">What each room's stamp shows in plan, line by line. The first line is written in bold.</p>
          <div className="row" data-testid="room-tag-format">
            <label title="From one line to the next, in text heights: 1.5 as Lapin draws it, closer for a compact stamp">Line spacing
              <input key={`ls-${tag.lineSpacing ?? ''}`} className="cell num" data-testid="room-tag-spacing" defaultValue={tag.lineSpacing ?? ''} placeholder="1.5" style={{ width: 56 }}
                onBlur={(e) => { const v = e.target.value.trim() ? parseDecimal(e.target.value) : null; if (v !== (tag.lineSpacing ?? null) && (v == null || v > 0)) set({ lineSpacing: v }); }} />
            </label>
            <label title="The decimals the area is written with; as the project rounds areas: Manage → Drafting standards → Project → Area rounding">Area decimals
              <select data-testid="room-tag-decimals" value={tag.areaDecimals ?? ''} onChange={(e) => set({ areaDecimals: e.target.value === '' ? null : Number(e.target.value) })}>
                <option value="">As the project rounds areas</option>
                <option value="0">0 (4 m²)</option>
                <option value="1">1 (4.3 m²)</option>
                <option value="2">2 (4.36 m²)</option>
              </select>
            </label>
            <label title="The decimal mark of the area, perimeter, height and volume">Decimal mark
              <select data-testid="room-tag-separator" value={tag.decimalSeparator === 'comma' ? 'comma' : 'point'} onChange={(e) => set({ decimalSeparator: e.target.value === 'comma' ? 'comma' : null })}>
                <option value="point">Point (4.36)</option>
                <option value="comma">Comma (4,36)</option>
              </select>
            </label>
          </div>
          <label className="row" title="In DXF, each line's text on a layer of its own: ROOM-TAG-NUMBER, ROOM-TAG-NAME, ROOM-TAG-AREA… (a layer typed for a line wins)">
            <input type="checkbox" data-testid="room-tag-line-layers" checked={!!tag.lineLayers} onChange={(e) => set({ lineLayers: e.target.checked || null })} />
            Each line on its own DXF layer
          </label>
          <table className="standards-table">
            <thead><tr><th>Line</th><th /><th title="The scales the line shows at, from 1:… to 1:…; empty: any">Shown from 1:</th><th>to 1:</th><th title="The layer its text goes to in DXF">DXF layer</th><th /></tr></thead>
            <tbody>
              {lines.map((line, i) => {
                const field = fieldOf(line);
                return (
                  <tr key={i}>
                    <td>
                      <select value={field} aria-label="Line" onChange={(e) => { const n = [...lines]; n[i] = e.target.value ? `{${e.target.value}}` : line.replace(/[{}]/g, ''); save(n); }}>
                        {ROOM_FIELDS.map((f) => <option key={f.key} value={f.key}>{f.label}</option>)}
                        {SCOPE_GROUPS.map(([g, label]) => {
                          const list = more.filter((f) => f.group === g);
                          return list.length ? <optgroup key={g} label={label}>{list.map((f) => <option key={f.field} value={f.field} data-no-i18n>{f.field + (f.value ? ` = ${f.value}` : '')}</option>)}</optgroup> : null;
                        })}
                        {field && !ROOM_FIELDS.some((f) => f.key === field) && !more.some((f) => f.field === field) && <option value={field} data-no-i18n>{field}</option>}
                        <option value={TEXT}>Text…</option>
                      </select>
                    </td>
                    <td>{field === TEXT && <input className="cell" defaultValue={line} title="Text; {field} reads a field: {number}, {area}…" onBlur={(e) => { if (e.target.value !== line) { const n = [...lines]; n[i] = e.target.value; save(n); } }} />}</td>
                    <td><input key={`f-${i}-${rows[i]!.from ?? ''}`} className="cell num" aria-label="Shown from 1:" data-testid={`room-tag-from-${i}`} style={{ width: 56 }} defaultValue={rows[i]!.from ?? ''} placeholder="any"
                      onBlur={(e) => { const v = scaleOf(e.target.value); if (v !== rows[i]!.from) setRow(i, { from: v }); }} /></td>
                    <td><input key={`t-${i}-${rows[i]!.to ?? ''}`} className="cell num" aria-label="to 1:" data-testid={`room-tag-to-${i}`} style={{ width: 56 }} defaultValue={rows[i]!.to ?? ''} placeholder="any"
                      onBlur={(e) => { const v = scaleOf(e.target.value); if (v !== rows[i]!.to) setRow(i, { to: v }); }} /></td>
                    <td><input key={`l-${i}-${rows[i]!.layer}`} className="cell" aria-label="DXF layer" data-testid={`room-tag-layer-${i}`} style={{ width: 130 }} defaultValue={rows[i]!.layer} placeholder={tag.lineLayers ? autoLayer(line, i) : 'TEXT'} data-no-i18n
                      onBlur={(e) => { if (e.target.value.trim() !== rows[i]!.layer) setRow(i, { layer: e.target.value.trim() }); }} /></td>
                    <td className="row-tools"><div className="row">
                      <button type="button" className="icon mini" title="Up" aria-label="Up" disabled={i === 0} onClick={() => move(i, -1)}><ArrowUp size={12} /></button>
                      <button type="button" className="icon mini" title="Down" aria-label="Down" disabled={i === lines.length - 1} onClick={() => move(i, 1)}><ArrowDown size={12} /></button>
                      <button type="button" className="icon mini" title="Remove" aria-label="Remove" disabled={lines.length === 1} onClick={() => saveRows(rows.filter((_, j) => j !== i))}><Trash2 size={12} /></button>
                    </div></td>
                  </tr>
                );
              })}
            </tbody>
          </table>
          <button type="button" className="btn small" onClick={() => save([...lines, `{${(unused ?? ROOM_FIELDS[0]!).key}}`])}><Plus size={12} />Add a line</button>
        </div>
        <footer className="dialog-foot">
          <button type="button" className="btn" onClick={() => { setRows(readLines('{name}|{number}|{area}')); set({ template: '{name}|{number}|{area}', lines: null, lineSpacing: null, areaDecimals: null, decimalSeparator: null, lineLayers: null }); }}>As at first</button>
          <button type="button" className="btn primary" onClick={close}>Close</button>
        </footer>
      </div>
    </div>
  );
}
