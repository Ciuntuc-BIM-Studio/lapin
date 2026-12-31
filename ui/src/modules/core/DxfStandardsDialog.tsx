/**
 * Manage → DXF export profiles (forum topic 361, decision 1517): Lapin's profiles and layer maps, read-only, copied into the
 * project to edit; the project's own edited in place (a profile's map, colours, hatches, blocks, groups, XDATA, content; a map's
 * rows, each its conditions and its layer by a template or ISO-style fields, and its code tables), saved with `view.dxfStandards`
 * (one undo step, the engine checks the map), removed, and saved to or read from a `.lapinmapping` file.
 */

import { useEffect, useMemo, useState } from 'react';
import { ArrowDown, ArrowUp, Copy, FileDown, FileUp, Plus, Trash2, X } from 'lucide-react';
import { backdropClose } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { execute, query } from '../../engine/session';
import { pickFile, saveFile } from '../../engine/files';
import { PendingDialog } from './PendingDialog';
import {
  BLOCK_CATEGORIES, CONDITIONS, conditionText, copyId, layerText, mapFileText, mapFromJson, mapToJson, parseCondition, parseDxfFile, parseLayer,
  parseTables, profileFileText, profileToJson, tablesText, type DxfMap, type DxfProfile, type DxfRow,
} from './dxfStandards';

interface Dto { profiles: (DxfProfile & { builtIn: boolean })[]; maps: Record<string, unknown>[] }
/** A list entry: its name at the left, its tags after it. */
const ITEM = { display: 'flex', gap: 6, justifyContent: 'flex-start', textAlign: 'left', width: '100%' } as const;
type Sel = { kind: 'profile' | 'map'; id: string } | null;

const CONDITION_NAMES: Record<string, string> = {
  layer: 'Classic layer', kind: 'Kind', category: 'Category', ifcClass: 'IFC class', pen: 'Text of', material: 'Material', materialCategory: 'Material category', component: 'Band',
};
const CONDITION_TITLES: Record<string, string> = {
  layer: "Lapin's classic layer: CUT, SEEN, HATCH, DIMENSION, ROOM-TAG* (a prefix)…",
  kind: 'model or annotation',
  pen: 'For a text: the layer it came with (a dimension’s value: DIMENSION)',
  component: "A layered element's band: layer:1, layer:2…",
};
const LAYER_TITLE = 'A name or a template ({Category}, {ifcClass}, {role}, {layer}, {material}, {materialCategory}, a table’s {code}); fixed-width fields as name=value:length | …';

export function DxfStandardsDialog() {
  const close = () => useUi.setState({ dialog: null });
  const [d, setD] = useState<Dto | null>(null);
  const [sel, setSel] = useState<Sel>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const load = async () => {
    const r = await query<Dto>('export.dxfProfiles');
    if (r) setD(r);
    return r;
  };
  useEffect(() => { void load().then((r) => { if (r?.profiles[0]) setSel({ kind: 'profile', id: r.profiles[0].id }); }); }, []);
  const maps = useMemo(() => (d?.maps ?? []).map(mapFromJson), [d]);
  if (!d) return <PendingDialog title="DXF export profiles" onClose={close} />;
  const taken = [...d.profiles.map((p) => p.id), ...maps.map((m) => m.id)];

  const send = async (args: Record<string, unknown>, then?: Sel) => {
    setProblem(null);
    try {
      await execute('view.dxfStandards', args);
      await load();
      if (then !== undefined) setSel(then);
      return true;
    } catch (e) {
      setProblem(e instanceof Error ? e.message : String(e));
      return false;
    }
  };
  const copyProfile = (p: DxfProfile) => {
    const id = copyId(p.id, taken);
    void send({ profile: { ...profileToJson(p), id, name: `${p.name} (copy)` } }, { kind: 'profile', id });
  };
  const copyMap = (m: DxfMap) => {
    const id = copyId(m.id, taken);
    void send({ map: { ...mapToJson(m), id, name: `${m.name} (copy)` } }, { kind: 'map', id });
  };
  const openFile = async () => {
    const f = await pickFile('Mapping (.lapinmapping)', ['lapinmapping', 'json']);
    if (!f) return;
    try {
      const r = parseDxfFile(new TextDecoder().decode(f.bytes));
      if (r.map && !(await send({ map: mapToJson(r.map) }))) return;
      if (r.profile && !(await send({ profile: profileToJson(r.profile) }))) return;
      setSel(r.profile ? { kind: 'profile', id: r.profile.id } : { kind: 'map', id: r.map!.id });
      notify(r.profile ? `Profile ${r.profile.name} added.` : `Layer map ${r.map!.name} added.`);
    } catch (e) { setProblem(e instanceof Error ? e.message : String(e)); }
  };

  const profile = sel?.kind === 'profile' ? d.profiles.find((p) => p.id === sel.id) ?? null : null;
  const map = sel?.kind === 'map' ? maps.find((m) => m.id === sel.id) ?? null : null;
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide dxf-standards" role="dialog" aria-label="DXF export profiles" data-dialog="dxfStandards" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">DXF export profiles</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">What the plan's and the sheet's DXF buttons write: a profile names a layer map and says how colours, hatches, blocks, groups and element data go into the file. Lapin's own are read-only: copy one into the project to change it.</p>
          <div style={{ display: 'grid', gridTemplateColumns: '220px minmax(0, 1fr)', gap: 16, alignItems: 'start' }}>
            <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'stretch', gap: 2 }}>
              <div className="panel-title small">Profiles</div>
              {d.profiles.map((p) => (
                <button key={p.id} type="button" className={sel?.kind === 'profile' && sel.id === p.id ? '' : 'secondary'} style={ITEM} data-field={`dxf-profile-${p.id}`}
                  onClick={() => setSel({ kind: 'profile', id: p.id })}>
                  <span data-no-i18n={p.builtIn ? undefined : ''}>{p.name}</span>{p.builtIn && <span className="tag">Lapin</span>}
                </button>
              ))}
              <div className="panel-title small" style={{ marginTop: 8 }}>Layer maps</div>
              {maps.map((m) => (
                <button key={m.id} type="button" className={sel?.kind === 'map' && sel.id === m.id ? '' : 'secondary'} style={ITEM} data-field={`dxf-map-${m.id}`}
                  onClick={() => setSel({ kind: 'map', id: m.id })}>
                  <span data-no-i18n="">{m.name}</span>{m.builtIn && <span className="tag">Lapin</span>}{m.indicative && <span className="tag">indicative</span>}
                </button>
              ))}
              <button type="button" className="secondary" style={{ marginTop: 8 }} data-field="dxf-open-file" onClick={() => void openFile()}><FileUp size={14} /> Open file…</button>
            </div>
            <div style={{ minWidth: 0, display: 'flex', flexDirection: 'column', gap: 6 }}>
              {problem && <p className="error small" data-field="dxf-problem" data-no-i18n>{problem}</p>}
              {profile && <ProfileEditor key={profile.id} p={profile} maps={maps} onCopy={() => copyProfile(profile)} send={send}
                onFile={() => void saveFile(new TextEncoder().encode(profileFileText(profile, maps.find((m) => m.id === profile.layers && !m.builtIn))), `${profile.id}.lapinmapping`, 'application/json')} />}
              {map && <MapEditor key={map.id} m={map} onCopy={() => copyMap(map)} send={send} setProblem={setProblem}
                onFile={() => void saveFile(new TextEncoder().encode(mapFileText(map)), `${map.id}.lapinmapping`, 'application/json')} />}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}

function ProfileEditor({ p, maps, onCopy, onFile, send }: { p: DxfProfile & { builtIn: boolean }; maps: DxfMap[]; onCopy: () => void; onFile: () => void; send: (a: Record<string, unknown>, then?: Sel) => Promise<boolean> }) {
  const [e, setE] = useState<DxfProfile>(p);
  const ro = p.builtIn;
  const set = (x: Partial<DxfProfile>) => setE((o) => ({ ...o, ...x }));
  const blocks = e.blocks ?? [];
  return (
    <div className="form" data-field="dxf-profile-editor">
      <label className="row">Name <input className="cell" value={e.name} disabled={ro} data-field="dxf-profile-name" data-no-i18n onChange={(x) => set({ name: x.target.value })} /></label>
      {ro && p.note && <p className="muted small">{p.note}</p>}
      <label className="row">Layer map
        <select className="cell" value={e.layers} disabled={ro} data-field="dxf-profile-layers" onChange={(x) => set({ layers: x.target.value })}>
          {maps.map((m) => <option key={m.id} value={m.id} data-no-i18n={m.builtIn ? undefined : ''}>{m.name}</option>)}
        </select>
      </label>
      <label className="row">Colours and weights
        <select className="cell" value={e.colors} disabled={ro} data-field="dxf-profile-colors" onChange={(x) => set({ colors: x.target.value as DxfProfile['colors'] })}>
          <option value="hybrid">On the entity where it differs from its layer</option>
          <option value="bylayer">ByLayer (for a CTB)</option>
          <option value="byentity">On every entity</option>
        </select>
      </label>
      <label className="row">Hatches
        <select className="cell" value={e.hatches} disabled={ro} data-field="dxf-profile-hatches" onChange={(x) => set({ hatches: x.target.value as DxfProfile['hatches'] })}>
          <option value="native">As HATCH entities</option>
          <option value="lines">As lines</option>
        </select>
      </label>
      <label className="row">Content
        <select className="cell" value={e.content} disabled={ro} data-field="dxf-profile-content" onChange={(x) => set({ content: x.target.value as DxfProfile['content'] })}>
          <option value="all">Everything the view shows</option>
          <option value="model">The model's lines alone</option>
        </select>
      </label>
      <div className="row">Blocks
        {BLOCK_CATEGORIES.map((c) => (
          <label key={c} className="row tight small"><input type="checkbox" checked={blocks.includes(c)} disabled={ro} data-field={`dxf-profile-block-${c}`}
            onChange={(x) => set({ blocks: x.target.checked ? [...blocks, c] : blocks.filter((b) => b !== c) })} />{c[0].toUpperCase() + c.slice(1)}</label>
        ))}
      </div>
      <label className="row tight"><input type="checkbox" checked={e.dimensions === 'native'} disabled={ro} data-field="dxf-profile-dimensions" onChange={(x) => set({ dimensions: x.target.checked ? 'native' : 'lines' })} />Dimensions as DIMENSION entities</label>
      <label className="row tight"><input type="checkbox" checked={!!e.groups} disabled={ro} data-field="dxf-profile-groups" onChange={(x) => set({ groups: x.target.checked })} />Each element a group</label>
      <label className="row tight"><input type="checkbox" checked={e.xdata} disabled={ro} data-field="dxf-profile-xdata" onChange={(x) => set({ xdata: x.target.checked })} />Element data (IFC class, type, GlobalId) as XDATA</label>
      <div className="row">
        {ro ? <button type="button" data-field="dxf-profile-copy" onClick={onCopy}><Copy size={14} /> Copy to project</button> : <>
          <button type="button" data-field="dxf-profile-save" onClick={() => void send({ profile: profileToJson(e) })}>Save</button>
          <button type="button" className="secondary" data-field="dxf-profile-delete" onClick={() => void send({ removeProfile: p.id }, null)}><Trash2 size={14} /> Delete</button>
        </>}
        <button type="button" className="secondary" data-field="dxf-profile-file" onClick={onFile}><FileDown size={14} /> Save as file…</button>
      </div>
    </div>
  );
}

function MapEditor({ m, onCopy, onFile, send, setProblem }: { m: DxfMap; onCopy: () => void; onFile: () => void; send: (a: Record<string, unknown>, then?: Sel) => Promise<boolean>; setProblem: (s: string | null) => void }) {
  const ro = !!m.builtIn;
  const [name, setName] = useState(m.name);
  const [rows, setRows] = useState<DxfRow[]>(m.rows);
  const [tables, setTables] = useState(tablesText(m.tables));
  const setRow = (i: number, r: Partial<DxfRow>) => setRows((rs) => rs.map((x, k) => (k === i ? { ...x, ...r } : x)));
  const move = (i: number, by: number) => setRows((rs) => { const o = [...rs]; const j = i + by; if (j < 0 || j >= o.length) return rs; [o[i], o[j]] = [o[j], o[i]]; return o; });
  const save = () => {
    try { void send({ map: mapToJson({ ...m, name, rows, tables: parseTables(tables) }) }); } catch (e) { setProblem(e instanceof Error ? e.message : String(e)); }
  };
  return (
    <div className="form" data-field="dxf-map-editor">
      <label className="row">Name <input className="cell" value={name} disabled={ro} data-field="dxf-map-name" data-no-i18n onChange={(x) => setName(x.target.value)} /></label>
      {m.note && <p className="muted small" data-no-i18n={ro ? undefined : ''}>{m.note}</p>}
      <p className="muted small">The first row whose conditions all match names the layer; an empty condition matches anything, and a row whose template names a code its tables lack is passed over. Nothing matched: the classic layer.</p>
      <div style={{ overflowX: 'auto', maxWidth: '100%' }}>
        <table className="standards-table" data-field="dxf-map-rows">
          <thead><tr>{CONDITIONS.map((c) => <th key={c} title={CONDITION_TITLES[c]}>{CONDITION_NAMES[c]}</th>)}<th title={LAYER_TITLE}>DXF layer</th><th>Colour</th><th>Weight (mm)</th><th /></tr></thead>
          <tbody>
            {rows.map((r, i) => (
              <tr key={i} data-dxf-row={i}>
                {CONDITIONS.map((c) => (
                  <td key={c}><input className="cell" size={8} value={conditionText(r.when[c])} disabled={ro} aria-label={CONDITION_NAMES[c]} data-no-i18n data-field={`dxf-row-${i}-${c}`}
                    onChange={(x) => setRow(i, { when: { ...r.when, [c]: parseCondition(x.target.value) } })} /></td>
                ))}
                <td><input className="cell" size={24} value={layerText(r)} disabled={ro} aria-label="DXF layer" title={LAYER_TITLE} data-no-i18n data-field={`dxf-row-${i}-name`}
                  onChange={(x) => { const l = parseLayer(x.target.value); setRow(i, { name: l.name, fields: l.fields }); }} /></td>
                <td><input className="cell" size={6} value={r.color ?? ''} disabled={ro} aria-label="Colour" data-no-i18n onChange={(x) => setRow(i, { color: x.target.value || undefined })} /></td>
                <td><input className="cell" size={4} value={r.weight ?? ''} disabled={ro} aria-label="Weight (mm)" data-no-i18n
                  onChange={(x) => setRow(i, { weight: x.target.value === '' ? undefined : Number(x.target.value) })} /></td>
                <td className="row-tools"><div style={{ display: 'flex', gap: 2 }}>{!ro && <>
                  <button type="button" className="icon mini" title="Up" aria-label="Up" onClick={() => move(i, -1)}><ArrowUp size={12} /></button>
                  <button type="button" className="icon mini" title="Down" aria-label="Down" onClick={() => move(i, 1)}><ArrowDown size={12} /></button>
                  <button type="button" className="icon mini" title="Remove the row" aria-label="Remove the row" onClick={() => setRows((rs) => rs.filter((_, k) => k !== i))}><Trash2 size={12} /></button>
                </>}</div></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {!ro && <button type="button" className="secondary" style={{ alignSelf: 'flex-start' }} data-field="dxf-map-add" onClick={() => setRows((rs) => [...rs, { when: { kind: ['model'] }, name: '{Category}' }])}><Plus size={14} /> Add a row</button>}
      <label style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>Code tables <span className="muted small">[table] then key = code: a category (walls, doors…), an IFC class or a classic layer, * for the rest</span>
        <textarea className="cell" rows={6} style={{ width: '100%', fontFamily: 'monospace' }} value={tables} disabled={ro} data-no-i18n data-field="dxf-map-tables" onChange={(x) => setTables(x.target.value)} />
      </label>
      <div className="row">
        {ro ? <button type="button" data-field="dxf-map-copy" onClick={onCopy}><Copy size={14} /> Copy to project</button> : <>
          <button type="button" data-field="dxf-map-save" onClick={save}>Save</button>
          <button type="button" className="secondary" data-field="dxf-map-delete" onClick={() => void send({ removeMap: m.id }, null)}><Trash2 size={14} /> Delete</button>
        </>}
        <button type="button" className="secondary" data-field="dxf-map-file" onClick={onFile}><FileDown size={14} /> Save as file…</button>
      </div>
    </div>
  );
}
