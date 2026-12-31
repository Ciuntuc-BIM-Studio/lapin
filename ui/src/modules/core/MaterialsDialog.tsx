/**
 * Materials: every IfcMaterial of the project, an editor of how it renders and
 * how it draws (report #76). The list searches and filters by category, adds
 * a material by name or from the library (materialLibrary.ts), duplicates,
 * selects the elements made of one, replaces one by another everywhere (one
 * undo step) and deletes. Appearance: a live preview, the colour, the texture
 * (drawn, or the user's image: OwnImage) with its size in metres and its turn,
 * roughness, metalness, transparency, glass (transmission and the index of
 * refraction) and a glow; what is not set comes from the name. 2D graphics:
 * how it draws where a section or plan cuts it and in elevation (the graphics configurator: hatch, background and lines, with the
 * engine's preview; or a membrane line). Several materials ticked in the list take a change together (one undo step), or the
 * graphics of another material (Copy graphics from…). Hatch patterns are imported
 * from .pat files and travel with the project. Every 3D export names its
 * materials after these, one each, with these values. Data (MaterialDataTab): its
 * description, parameters, measure and catalogue of thicknesses.
 */

import { ColourField } from '../../shell/ColourField';
import { ActionBar, DialogFrame, FrameGroup, FrameRow, FrameTabs } from '../../shell/DialogFrame';
import { FrameBrowser } from '../../shell/FrameBrowser';
import { useDialogFrames } from '../../shell/dialogFrameState';
import { PinButton } from '../../shell/PinButton';
import { ProfilePreview, profileShape } from './ProfilesDialog';
import { useEffect, useMemo, useState } from 'react';
import { ArrowLeft, Boxes, Shapes, Copy, ClipboardCopy, FileDown, FileSpreadsheet, FileUp, Library, MousePointerClick, Plus, Replace, RotateCcw, Search, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { MaterialGraphicsTable, type HatchPattern as Hatch, type MaterialRow as Material } from './MaterialGraphicsTable';
import { copyArgs } from './materialGraphicsModel';
import { OwnImage, ReliefMaps, TextureSets } from './OwnImage';
import { MaterialPreview } from './MaterialPreview';
import { openHatchPatterns } from './hatchEditorOpen';
import { forgetPatterns, keepPatterns, myPatterns } from './myPatterns';
import { FirmFolderFiles } from './FirmFolderFiles';
import { forgetHatchPreviews } from './hatchCache';
import { freeName, matches, PRESET_GROUPS, PRESETS, presetArgs, type Preset } from './materialLibrary';
import { lookOf, LOOK_RANGES, type Look } from '../../viewport/look';
import { LengthField } from '../../shell/cells';
import { MaterialDataTab } from './MaterialDataTab';
import { exportedFile, MATERIAL_IMPORT } from './materialData';
import { openImportTable } from './tables/tables';
import { PROJECTION_LABELS, PROJECTION_TIP, PROJECTIONS, projectionOf } from './textureProjection';
import { saveFile } from '../../engine/files';
import { backLabelFor, dropStash, openProfilesFrom, returnToDialog, takeMaterialBack } from './dialogReturn';
import { openMaterialStandards } from './materialStandardsOpen';
import { commitDecimalField } from '../../shell/parseDecimal';

/** IfcMaterial.Category as the interface offers it (Materials.Categories in the engine). */
const MATERIAL_CATEGORIES = ['Structure', 'Finish', 'Insulation', 'Membrane', 'Other'];

/**
 * What a material draws as by the project's standard whatever its name's language (the engine's DrawsAs): its kind, and how the
 * list names it. None given, its name is read, as before.
 */
export const DRAWS_AS: [string, string][] = [
  ['concrete', 'Concrete'], ['reinforcedConcrete', 'Reinforced concrete'], ['masonry', 'Masonry'], ['block', 'Blocks'], ['aeratedBlock', 'Aerated concrete blocks'],
  ['stone', 'Stone'], ['steel', 'Steel'], ['timber', 'Timber'], ['engineeredWood', 'Engineered wood'], ['rigidInsulation', 'Rigid insulation'],
  ['insulation', 'Insulation'], ['membrane', 'Membrane'], ['glass', 'Glass'], ['plaster', 'Plaster'], ['tile', 'Tiles'], ['sand', 'Sand'], ['gravel', 'Gravel'],
  ['earth', 'Earth'], ['asphalt', 'Asphalt'], ['elastomer', 'Elastomer'], ['none', 'Nothing (no pattern)'],
];

const TEXTURES = ['none', 'brick', 'brick-end', 'concrete', 'wood', 'wood-end', 'plaster', 'stone', 'metal', 'insulation', 'earth', 'tiles'];
type LookKey = Exclude<keyof Look, 'emissive'>;

/** The look's fields the editor offers as sliders, with their labels, steps and what they mean. */
const SLIDERS: { key: LookKey; label: string; step: number; title: string }[] = [
  { key: 'roughness', label: 'Roughness', step: 0.01, title: '0: a mirror; 1: chalk. Glass and polished stone are low, plaster and concrete high.' },
  { key: 'metalness', label: 'Metalness', step: 0.01, title: '1 for bare metal (anodised, steel, chrome); 0 for everything painted, powder-coated, wood, stone.' },
  { key: 'transparency', label: 'Transparency', step: 0.01, title: 'How much shows through: 0 opaque, 1 invisible. Renderers take it as the opacity.' },
  { key: 'transmission', label: 'Glass (transmission)', step: 0.01, title: 'Light through the body, as glass and water let it: renderers refract it.' },
];
/** Every look field, to take them all back to the name's. */
const LOOK_KEYS = ['roughness', 'metalness', 'transparency', 'transmission', 'ior', 'emissive', 'emissiveStrength', 'textureRotation', 'normalStrength', 'bumpStrength', 'aoStrength'];

/** A material's own visible light transmittance (decision 1431), null when it takes it from its look. */
const ownVlt = (id: string): number | null => { const v = useSession.getState().nodes.get(id)?.props.vlt; return typeof v === 'number' ? v : null; };

export function MaterialsDialog() {
  const nodes = useSession((s) => s.nodes);
  const error = useSession((s) => s.error);
  // A material's light data (docs/plan-render.md, S2), read from the session so the tick follows an undo.
  const matLight = (id: string) => nodes.get(id)?.props.light as { lumens?: number; emit?: string; aim?: string } | undefined;
  const [list, setList] = useState<Material[]>([]);
  const [hatches, setHatches] = useState<Hatch[]>([]);
  const [selected, setSelected] = useState<string | null>(takeMaterialBack);
  const [mine, setMine] = useState(myPatterns);
  const [newName, setNewName] = useState('');
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState('');
  const [tab, setTab] = useState<'appearance' | 'graphics' | 'data'>('appearance');
  const [library, setLibrary] = useState(false);
  const [replaceWith, setReplaceWith] = useState('');
  /** The materials ticked in the list: a change to their graphics goes to all of them, in one step. */
  const [picked, setPicked] = useState<string[]>([]);
  const [copyFrom, setCopyFrom] = useState('');
  /** A slider being dragged: its value shows in the preview, and goes to the engine when let go. */
  const [draft, setDraft] = useState<Partial<Record<LookKey, number>>>({});
  const frameOn = useDialogFrames((s) => s.newFrame);
  // Every edit comes back as a diff: read the materials again.
  useEffect(() => {
    void query<Material[]>('material.list').then((r) => { if (r) { setList(r); setSelected((cur) => cur ?? r[0]?.id ?? null); } });
    void query<Hatch[]>('hatch.list').then((r) => r && setHatches(r));
  }, [nodes]);
  useEffect(() => { setDraft({}); setReplaceWith(''); setCopyFrom(''); }, [selected]);
  // A material deleted leaves the ticked ones.
  useEffect(() => setPicked((p) => (p.every((id) => list.some((x) => x.id === id)) ? p : p.filter((id) => list.some((x) => x.id === id)))), [list]);
  // Opened from a type dialog's swatch (forum #45): on that material and its 2D graphics, once the list is in; its "Back" returns with the edits kept.
  const focus = useUi((s) => s.materialFocus);
  const returnTo = useUi((s) => s.returnTo);
  useEffect(() => {
    const target = focus && list.find((x) => x.name === focus.name);
    if (!focus || !target) return;
    setSelected(target.id); setTab(focus.tab); setSearch(''); setCategory('');
    useUi.setState({ materialFocus: null });
  }, [focus, list]);
  useEffect(() => dropStash, []);
  const multi = picked.length > 1 ? picked.map((id) => list.find((x) => x.id === id)).filter((x): x is Material => !!x) : [];
  const m = multi.length > 1 ? multi[0] : list.find((x) => x.id === selected) ?? null;
  const togglePick = (id: string) => setPicked((p) => (p.includes(id) ? p.filter((x) => x !== id) : [...(p.length ? p : selected ? [selected] : []), id].filter((x, i, a) => a.indexOf(x) === i)));
  const copyGraphics = (targets: Material[]) => {
    const from = list.find((x) => x.id === copyFrom);
    if (!from || !targets.length) return;
    void execute('material.update', copyArgs(targets.map((x) => x.id), from)).then((r) => { if (r) notify(`Graphics copied from ${from.name}.`); });
  };
  const node = m ? nodes.get(m.id) : undefined;
  const shown = list.filter((x) => matches(x.name, search) && (!category || (category === '-' ? !x.category : x.category === category)));
  const update = (args: Record<string, unknown>) => m && void execute('material.update', { id: m.id, ...args });
  // The material as the preview shows it: with the slider being dragged.
  const previewNode: NodeDto | undefined = useMemo(() => node && { ...node, props: { ...node.props, ...draft } }, [node, draft]);
  const look = lookOf(previewNode);
  const commit = (key: LookKey) => {
    const v = draft[key];
    if (v === undefined || !m) return;
    void execute('material.update', { id: m.id, [key]: v }).then(() => setDraft((d) => { const n = { ...d }; delete n[key]; return n; }));
  };

  const create = (args: Record<string, unknown>) => void execute('material.create', args).then((r) => {
    const id = (r as { id?: string } | null)?.id;
    if (id) { setSelected(id); setNewName(''); setLibrary(false); setTab('appearance'); }
  });
  const addPreset = (p: Preset) => {
    const have = list.find((x) => x.name.toLowerCase() === p.name.toLowerCase());
    if (have) { setSelected(have.id); setLibrary(false); notify('That material is already in the project: it is selected.'); return; }
    create(presetArgs(p, freeName(p.name, list.map((x) => x.name))));
  };

  const importPatFile = async (name: string, text: string) => {
    const r = await execute('hatch.import', { text }) as { count: number; errors: string[] } | null;
    if (r) {
      forgetHatchPreviews();
      keepPatterns(name, text);
      setMine(myPatterns());
      notify(`${r.count} hatch pattern${r.count === 1 ? '' : 's'} loaded${r.errors.length ? `, ${r.errors.length} line(s) skipped` : ''}, and kept in My patterns on this computer.`);
    }
  };

  // The materials' data as a table (forum #251): exported to fill in, imported back matched by name or id, in one undo step.
  const importData = () => openImportTable(MATERIAL_IMPORT.target, MATERIAL_IMPORT.title, MATERIAL_IMPORT.defaults, 'materials');
  const exportData = async (format: 'xlsx' | 'csv') => {
    const f = exportedFile(await query<{ data?: string; text?: string; file: string }>('material.exportData', { format }));
    if (f && await saveFile(f.bytes, f.name, f.type)) notify('The materials\' data was saved: fill it in, then use Import data… to bring it back.');
  };

  const importPat = () => {
    const input = document.createElement('input');
    input.type = 'file';
    input.accept = '.pat,text/plain';
    input.onchange = async () => {
      const file = input.files?.[0];
      if (!file) return;
      await importPatFile(file.name, await file.text());
    };
    input.click();
  };

  const selectUses = async () => {
    if (!m) return;
    const ids = await query<string[]>('material.uses', { id: m.id }) ?? [];
    useUi.setState({ selected: ids, selection: ids[ids.length - 1] ?? null });
    notify(ids.length ? 'The elements made of this material are selected.' : 'No element is made of this material.');
  };
  const replace = (andDelete: boolean) => {
    if (!m || !replaceWith) return;
    void execute('material.replace', { id: m.id, with: replaceWith, delete: andDelete }).then((r) => {
      if (!r) return;
      notify(andDelete ? 'The material is replaced everywhere, and deleted.' : 'The material is replaced everywhere.');
      if (andDelete) setSelected(replaceWith);
    });
  };

  const textureValue = String(node?.props.texture ?? '');
  const ownImage = typeof node?.props.textureImage === 'string';
  const size = Array.isArray(node?.props.textureSize) ? (node!.props.textureSize as number[]) : null;
  const ownLook = (key: string) => (node ? key in node.props : false);

  // The pieces both layouts show (the dialog as it was, and the one in the dialog frame).
  const sideTools = (<>
    <button type="button" className="btn" onClick={importPat}><FileUp size={14} />Import .pat</button>
    <button type="button" className="btn" data-testid="material-import-data" title="The materials' parameters and property sets from a CSV or Excel file, matched by name, previewed, in one undo step" onClick={importData}><FileSpreadsheet size={14} />Import data…</button>
    <div className="row">
      <button type="button" className="btn grow" data-testid="material-export-data" title="Every material's data as an Excel workbook to fill in and import back" onClick={() => void exportData('xlsx')}><FileDown size={14} />Export data…</button>
      <button type="button" className="btn compact" data-testid="material-export-csv" title="The same table as CSV" onClick={() => void exportData('csv')}>CSV</button>
    </div>
    <FirmFolderFiles ext="pat" onPick={(f) => importPatFile(f.name, new TextDecoder().decode(f.bytes))}
      save={{ disabled: mine.length === 0, choices: ['All my patterns', ...mine.map((f) => f.name)], get: async (c) => {
        const files = c && c !== 'All my patterns' ? mine.filter((f) => f.name === c) : mine;
        return files.length ? { text: files.map((f) => f.text).join('\n'), name: files.length === 1 ? files[0].name.replace(/\.pat$/i, '') : 'My patterns' } : null;
      } }} />
    <button type="button" className="btn" data-testid="open-hatch-patterns" onClick={() => openHatchPatterns({})}>Hatch patterns…</button>
    {mine.length > 0 && (
      <div className="my-patterns">
        <span className="eyebrow" title="The .pat files you imported, kept on this computer for any project">My patterns</span>
        <ul className="plain">
          {mine.map((f) => (
            <li key={f.name} className="row">
              <span className="grow small" title={f.names.join(', ')}>{f.name} <span className="muted">· {f.names.length}</span>{(f.model?.length ?? 0) > 0 && <span className="units-badge" data-units="model" title={`Real size: ${f.model?.join(', ')}`}>{f.model?.length === f.names.length ? 'Real size' : 'Some real size'}</span>}</span>
              <button type="button" className="icon mini" title="Forget this file (projects keep what they use)" aria-label="Forget this file (projects keep what they use)" onClick={() => { forgetPatterns(f.name); setMine(myPatterns()); }}><Trash2 size={12} /></button>
            </li>
          ))}
        </ul>
        <button type="button" className="btn compact" onClick={() => void execute('hatch.import', { text: mine.map((f) => f.text).join('\n') }).then((r) => {
          forgetHatchPreviews();
          const n = (r as { count?: number } | null)?.count ?? 0;
          notify(`${n} pattern${n === 1 ? '' : 's'} from My patterns in this project.`);
        })}>Add to this project</button>
      </div>
    )}
  </>);
  const multiBody = (<>
      <div className="row">
        <span className="panel-title">{`${multi.length} materials selected`}</span>
        <span className="grow" />
        <button type="button" className="btn compact" onClick={() => setPicked([])}>Clear selection</button>
      </div>
      <p className="muted small">A change below goes to all of them, in one undo step.</p>
      <p className="muted small">{`The values shown are those of ${multi[0]?.name ?? ''}.`}</p>
      <CopyGraphics list={list.filter((x) => !multi.some((t) => t.id === x.id))} from={copyFrom} onFrom={setCopyFrom} onCopy={() => copyGraphics(multi)} />
      {multi[0] && <MaterialGraphicsTable m={multi[0]} targets={multi} hatches={hatches} />}
      {error && <p className="error-text" role="alert">{error}</p>}
  </>);
  const headBody = (m: Material) => (<>
      <div className="row material-head-row">
        <label className="field-line grow"><span className="eyebrow">Name</span>
          <input key={m.id + m.name} data-field="material-name" defaultValue={m.name} onBlur={(e) => e.target.value.trim() && e.target.value.trim() !== m.name && update({ name: e.target.value.trim() })} /></label>
        <label className="field-line" title="What the material is in a layered element (IfcMaterial.Category). A view style without finishes leaves out the layers of finish materials; without a category, plaster, render, paint, tiles, boards and floor coverings count as finishes."><span className="eyebrow">Category</span>
          <select value={String(node?.props.category ?? '')} onChange={(e) => update({ category: e.target.value || null })}>
            <option value="">by its name</option>
            {MATERIAL_CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
          </select></label>
        <label className="field-line" title="What the project's material standard draws it as, whatever language its name is in: a name it does not know, or one it misreads (an asphalt taken for a membrane), draws as the kind chosen here. Its own graphics still come first"><span className="eyebrow">Draws as</span>
          <select data-field="material-draws-as" value={String(node?.props.drawsAs ?? '')} onChange={(e) => update({ drawsAs: e.target.value || null })}>
            <option value="">by its name</option>
            {DRAWS_AS.map(([k, label]) => <option key={k} value={k}>{label}</option>)}
          </select></label>
      </div>
      <div className="row material-actions">
        <button type="button" className="btn compact" data-action="material-duplicate" onClick={() => void execute('material.duplicate', { id: m.id }).then((r) => { const id = (r as { id?: string } | null)?.id; if (id) setSelected(id); })}><Copy size={13} />Duplicate</button>
        <button type="button" className="btn compact" data-action="material-select" title="Select the elements with a part in this material" onClick={() => void selectUses()}><MousePointerClick size={13} />Select elements</button>
        <span className="grow" />
        <button type="button" className="btn compact" disabled={m.inUse} title={m.inUse ? 'In use: replace it with another first' : 'Delete'} onClick={() => void execute('material.delete', { id: m.id }).then(() => setSelected(null))}><Trash2 size={13} />Delete</button>
      </div>
      <div className="row material-replace">
        <span className="small">Replace with</span>
        <select data-field="material-replace" value={replaceWith} onChange={(e) => setReplaceWith(e.target.value)}>
          <option value="">—</option>
          {list.filter((x) => x.id !== m.id).map((x) => <option key={x.id} value={x.id} data-no-i18n>{x.name}</option>)}
        </select>
        <button type="button" className="btn compact" disabled={!replaceWith} title="Every layer, type, door, window and element that uses this material uses the other: one undo step" onClick={() => replace(false)}><Replace size={13} />Replace</button>
        <button type="button" className="btn compact" disabled={!replaceWith} onClick={() => replace(true)}>Replace and delete</button>
      </div>
  </>);
  const surfaceBody = (m: Material) => (<>
            <div className="row">
              <label className="field-line"><span className="eyebrow">Colour</span>
                <ColourField data-field="material-color" value={m.color} onChange={(v) => update({ color: v })} /></label>
              <label className="field-line"><span className="eyebrow">Texture</span>
                <select data-field="material-texture" value={textureValue} onChange={(e) => update({ texture: e.target.value || null })}>
                  <option value="">guessed</option>
                  {TEXTURES.map((t) => <option key={t} value={t}>{t}</option>)}
                </select></label>
              {!ownImage && (
                <>
                  <label className="small" title="How wide one tile of the texture lies on the model">W <LengthField metres={size?.[0] ?? null} min={0.01} noUnit placeholder="auto" style={{ width: 64 }} onCommit={(v) => update({ textureSize: v != null ? [v, size?.[1] ?? v] : null })} /></label>
                  <label className="small" title="How high one tile of the texture lies on the model">H <LengthField metres={size?.[1] ?? null} min={0.01} placeholder="auto" style={{ width: 64 }} onCommit={(v) => update({ textureSize: v != null ? [size?.[0] ?? v, v] : null })} /></label>
                </>
              )}
              <label className="small" title="The texture's turn on the faces, degrees">Rotation <input className="num" data-field="material-rotation" key={`${m.id}r${look.textureRotation}`} defaultValue={look.textureRotation}
                onBlur={(e) => commitDecimalField(e.target, look.textureRotation, { min: -360, max: 360 }, (v) => update({ textureRotation: v }))} />°</label>
              {/* How the texture is laid on (GitHub #265, decision 3935): the box as before, or flat, round a cylinder or a sphere. */}
              <label className="small" title={PROJECTION_TIP}>Texture projection <select data-field="material-projection" value={projectionOf(node?.props)} onChange={(e) => update({ textureProjection: e.target.value })}>
                {PROJECTIONS.map((p) => <option key={p} value={p}>{PROJECTION_LABELS[p]}</option>)}
              </select></label>
              {/* Which way the grain runs in its own image (decision 2881): a board with a grain lays the image's grain along it. */}
              {ownImage && (
                <label className="small" title="Which way the wood's grain runs in this material's own image. A board with a grain set lays the image so that its grain follows the board's">Grain in the image <select data-field="material-image-grain"
                  value={node?.props.imageGrain === 'vertical' ? 'vertical' : 'horizontal'} onChange={(e) => update({ imageGrain: e.target.value })}>
                  <option value="horizontal">Horizontal (left to right)</option>
                  <option value="vertical">Vertical (top to bottom)</option>
                </select></label>
              )}
            </div>
            <TextureSets materialId={m.id} />
            <OwnImage materialId={m.id} />
            <ReliefMaps materialId={m.id} strengths={look} />
  </>);
  /** The look's sliders: plain lines in the dialog as it was; rows with a dot and a reset to the name's value in the frame. */
  const sliders = (framed: boolean) => SLIDERS.map(({ key, label, step, title }) => {
    const input = (
      <input type="range" data-field={`material-${key}`} min={LOOK_RANGES[key][0]} max={LOOK_RANGES[key][1]} step={step} value={look[key]}
        onChange={(e) => setDraft((d) => ({ ...d, [key]: Number(e.target.value) }))}
        onPointerUp={() => commit(key)} onKeyUp={() => commit(key)} onBlur={() => commit(key)} />
    );
    const out = <span className="small num-out">{look[key].toFixed(2)}</span>;
    return framed
      ? <FrameRow key={key} label={label} title={title} differs={ownLook(key)} differsLabel="Set here, not taken from its name" resetLabel="Back to the name’s value" onReset={() => update({ [key]: null })}>{input}{out}</FrameRow>
      : <label key={key} className={`slider-line${ownLook(key) ? ' own' : ''}`} title={title}><span className="small">{label}</span>{input}{out}</label>;
  });
  const glassBody = (m: Material) => (<>
            <div className="row">
              <label className="small" title="Index of refraction: glass 1.52, water 1.33, diamond 2.42">IOR <input className="num" data-field="material-ior" key={`${m.id}i${look.ior}`} defaultValue={look.ior}
                onBlur={(e) => commitDecimalField(e.target, look.ior, { min: 1, max: 3 }, (v) => update({ ior: v }))} /></label>
              {/* The glass's visible light transmittance (GitHub #12, decision 1431), what the daylight studies let through: the maker's figure, else from the look. */}
              {(look.transmission > 0 || look.transparency > 0 || ownVlt(m.id) != null) && (
                <label className="small" title="Visible light transmittance, from the maker's data (clear double glazing about 0.75–0.80): what the daylight studies let through. Empty: from the look (0.78 × transmission).">Light transmittance (VLT) <input className="num" data-field="material-vlt"
                  key={`${m.id}v${String(ownVlt(m.id))}`} defaultValue={ownVlt(m.id) ?? ''} placeholder={(look.transmission > 0 ? Math.round(78 * look.transmission) / 100 : look.transparency).toFixed(2)}
                  onBlur={(e) => { if (e.target.value.trim() === '') { if (ownVlt(m.id) != null) update({ vlt: null }); return; } commitDecimalField(e.target, ownVlt(m.id) ?? -1, { min: 0, max: 1 }, (v) => update({ vlt: v })); }} /></label>
              )}
              <label className="check" title="The light it gives off, as a lamp's diffuser"><input type="checkbox" checked={look.emissive != null} onChange={(e) => update({ emissive: e.target.checked ? '#fff4e0' : '' })} /> Glows</label>
              {look.emissive && <>
                <ColourField value={look.emissive} onChange={(v) => update({ emissive: v })} />
                <label className="small">Strength <input className="num" key={`${m.id}e${look.emissiveStrength}`} defaultValue={look.emissiveStrength}
                  onBlur={(e) => commitDecimalField(e.target, look.emissiveStrength, { min: 0, max: 100 }, (v) => update({ emissiveStrength: v }))} /></label>
                {/* A glowing material as a light (docs/plan-render.md, S2): what is made of it lights the medium and realistic views. */}
                <label className="check" title="What is made of it lights the medium and realistic views as a lamp does"><input type="checkbox" data-field="material-light" checked={!!matLight(m.id)}
                  onChange={(e) => void execute('light.set', e.target.checked ? { ids: [m.id], kind: 'area', lumens: 1000, kelvin: 3500, at: 'centre' } : { ids: [m.id], clear: true })} /> Lights</label>
                {!!matLight(m.id) && <label className="small">lm <input className="num" key={`${m.id}l${String(matLight(m.id)?.lumens)}`} defaultValue={matLight(m.id)?.lumens ?? 1000}
                  onBlur={(e) => commitDecimalField(e.target, matLight(m.id)?.lumens ?? 1000, { min: 0, max: 1e6 }, (v) => void execute('light.set', { ids: [m.id], lumens: v }))} /></label>}
                {/* How it shines (forum topic 660): from one point aimed as before, or from the whole surface of the parts made of it. */}
                {!!matLight(m.id) && <label className="small" title="From its whole surface: the parts made of it give their light from every face (a bulb, a light cove); the others shine from one point, aimed">Shines <select data-field="material-light-emit"
                  value={matLight(m.id)?.emit === 'surface' ? 'surface' : matLight(m.id)?.aim ?? 'down'}
                  onChange={(e) => void execute('light.set', e.target.value === 'surface' ? { ids: [m.id], emit: 'surface' } : { ids: [m.id], emit: 'aim', aim: e.target.value })}>
                  <option value="down">Down</option>
                  <option value="up">Up</option>
                  <option value="side">Sideways</option>
                  <option value="normal">Along its face</option>
                  <option value="surface">From its whole surface</option>
                </select></label>}
              </>}
            </div>
            <p className="muted small">What is not set comes from the name: glass is clear, a metal metallic, a tile glossy. The 3D exports name each material as here, with these values.</p>
            <div className="row">
              <button type="button" className="btn compact" onClick={() => update(Object.fromEntries(LOOK_KEYS.map((k) => [k, null])))}><RotateCcw size={13} />Appearance from the name</button>
            </div>
  </>);
  const appearanceBody = (m: Material) => (<>{surfaceBody(m)}{sliders(false)}{glassBody(m)}</>);
  const graphicsBody = (m: Material) => (<>
          <div className="row">
            {([['textureEnd', 'Ends, cut across (3D)', 'as the faces (brick: its holes)'], ['textureTop', 'Top and bottom (3D)', 'as the ends']] as const).map(([key, label, dflt]) => (
              <label key={key} className="field-line"><span className="eyebrow">{label}</span>
                <select value={String(node?.props[key] ?? '')} onChange={(e) => update({ [key]: e.target.value || null })}>
                  <option value="">{dflt}</option>
                  {TEXTURES.map((t) => <option key={t} value={t}>{t}</option>)}
                </select></label>
            ))}
          </div>
          <div className="row">
            <label className="check"><input type="checkbox" checked={m.section.membrane} onChange={(e) => update({ membrane: e.target.checked })} /> Membrane (a dashed line, not a band)</label>
            <label className="check" title="Off (the default): where this material goes on from one element into another (two walls' cores, footings round a corner) no line is drawn between them. On: the joint is drawn."><input type="checkbox" checked={m.section.drawJoints} onChange={(e) => update({ drawJoints: e.target.checked })} /> Draw joints</label>
            <label className="check" title="On (the default): its elements join where they meet others (walls at a corner, a beam into a column, one hatch where one material goes on). Off: they keep their shape (steel, timber): not joined, not cut by the cut order nor cutting others, their own outline drawn."><input type="checkbox" checked={m.section.joins !== false} onChange={(e) => update({ joins: e.target.checked })} /> Joins with other elements</label>
          </div>
          <CopyGraphics list={list.filter((x) => x.id !== m.id)} from={copyFrom} onFrom={setCopyFrom} onCopy={() => copyGraphics([m])} />
          <MaterialGraphicsTable m={m} hatches={hatches} />
          <p className="muted small">Hatches are paper millimetres at 1:1; a scale enlarges them. What is not set comes from the name, the category or the Object styles; a field’s arrow takes it back there.</p>
          <div className="row">
            <button type="button" className="btn" onClick={() => void execute('material.reset', { id: m.id })}><RotateCcw size={14} />From the name</button>
          </div>
  </>);

  if (frameOn) {
    const presetNode = (p: Preset) => ({ id: `preset:${p.name}`, type: 'IfcMaterial', name: p.name, props: presetArgs(p) }) as unknown as NodeDto;
    const profiles = [...nodes.values()].filter((n) => n.type === 'LapinProfile').sort((a, b) => a.name.localeCompare(b.name));
    const browser = (rail: string) => {
      if (rail === 'library') {
        const presets = PRESETS.map((p) => ({ id: p.name, label: p.name, group: p.group, swatch: ball(p.color, p.metalness ?? 0, p.roughness, p.transparency ?? 0) }));
        return <FrameBrowser id="materialLibrary" label="Library" itemData="preset" items={presets} selected={null} onSelect={(id) => { const p = PRESETS.find((x) => x.name === id); if (p) addPreset(p); }}
          search={search} onSearch={setSearch} searchLabel="Search materials" empty="No material matches."
          preview={(id) => { const p = PRESETS.find((x) => x.name === id); return p ? <MaterialPreview material={presetNode(p)} size={120} /> : null; }}
          footer={<p className="muted small">Ready-made materials with their colour, roughness, metalness and glass. A click adds one to the project; change it as any other.</p>} />;
      }
      if (rail === 'profiles') {
        return <FrameBrowser id="materialProfiles" label="Profiles" items={profiles.map((p) => ({ id: p.id, label: p.name }))} selected={null} onSelect={(id) => openProfilesFrom('materials', id, selected)}
          search={search} onSearch={setSearch} searchLabel="Search profiles" empty="No profiles yet."
          preview={(id) => <ProfilePreview shape={profileShape(nodes.get(id))} size={120} />}
          footer={<button type="button" className="btn" data-action="open-profiles" onClick={() => openProfilesFrom('materials', null, selected)}>Profiles…</button>} />;
      }
      return (
        <FrameBrowser id="materials" label="Materials" itemData="material" items={shown.map((x) => ({ id: x.id, label: x.name, swatch: x.color, note: x.inUse ? undefined : 'unused' }))} selected={library ? null : selected}
          onSelect={(id, e) => { if (e?.additive) { togglePick(id); return; } setPicked([]); setSelected(id); setLibrary(false); }}
          ticked={picked} onTick={togglePick} tickTestId="material-pick" tickLabel="Tick several materials to change their graphics together"
          search={search} onSearch={setSearch} searchLabel="Search materials" empty="No material matches."
          filters={(
            <select data-field="material-category" value={category} title="Show the materials of one category" onChange={(e) => setCategory(e.target.value)}>
              <option value="">All categories</option>
              {MATERIAL_CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
              <option value="-">Without a category</option>
            </select>
          )}
          preview={(id) => { const n = nodes.get(id); return n ? <MaterialPreview material={n} size={120} /> : null; }}
          footer={(
            <>
              <div className="row">
                <input value={newName} placeholder="New material" onChange={(e) => setNewName(e.target.value)}
                  onKeyDown={(e) => { if (e.key === 'Enter' && newName.trim()) create({ name: newName.trim() }); }} />
                <button type="button" className="icon" title="Add" aria-label="Add" disabled={!newName.trim()} onClick={() => create({ name: newName.trim() })}><Plus size={14} /></button>
              </div>
              {sideTools}
            </>
          )} />
      );
    };
    const tabs = m && multi.length < 2 ? [
      { id: 'appearance', label: '3D appearance', content: previewNode ? (
        <>
          <FrameGroup id="materials.colour" title="Colour and texture">{surfaceBody(m)}</FrameGroup>
          <FrameGroup id="materials.surface" title="Surface and glass">{sliders(true)}{glassBody(m)}</FrameGroup>
        </>
      ) : null },
      { id: 'graphics', label: '2D graphics', content: graphicsBody(m) },
      { id: 'data', label: 'Data', content: node ? <MaterialDataTab node={node} /> : null },
    ] : [];
    return (
      <DialogFrame id="materials" pin="materials" title="Materials" onClose={() => useUi.setState({ dialog: null })}
        rail={[{ id: 'materials', label: 'Materials', icon: <Boxes size={15} /> }, { id: 'library', label: 'Library', icon: <Library size={15} /> }, { id: 'profiles', label: 'Profiles', icon: <Shapes size={15} /> }]}
        browser={browser}
        centre={multi.length > 1 ? <div className="dframe-panel" data-testid="material-multi">{multiBody}</div> : m ? (
          <>
            <div className="dframe-head-fields">{headBody(m)}</div>
            <FrameTabs id="materials" label="Settings" tabs={tabs} active={tab} onSelect={(x) => setTab(x as typeof tab)} />
          </>
        ) : <p className="muted small">No material yet: make one, or add one from the library.</p>}
        preview={m && multi.length < 2 && previewNode ? <div className="dframe-material-preview" data-testid="material-look"><MaterialPreview material={previewNode} size={220} /></div> : undefined}
        footer={(
          <ActionBar status={error}>
            {returnTo && <button type="button" className="btn" data-testid="materials-back" onClick={returnToDialog}><ArrowLeft size={13} />{backLabelFor(returnTo)}</button>}
            <button type="button" className="btn compact" data-action="material-standards" title="How materials draw by standard: Lapin's, ISO, DIN, BS, your own or the store's" onClick={() => openMaterialStandards(undefined, { dialog: 'materials', material: m?.name ?? null, tab })}>Material standards…</button>
          </ActionBar>
        )} />
    );
  }

  return (
    <div className="dialog-backdrop materials-backdrop" role="dialog" aria-label="Materials">
      <div className="dialog materials-dialog">
        <header className="dialog-head">
          <span className="panel-title">Materials</span>
          {returnTo && <button type="button" className="btn" data-testid="materials-back" onClick={returnToDialog}><ArrowLeft size={13} />{backLabelFor(returnTo)}</button>}
          <span className="grow" />
          <button type="button" className="btn compact" data-action="material-standards" title="How materials draw by standard: Lapin's, ISO, DIN, BS, your own or the store's" onClick={() => openMaterialStandards(undefined, { dialog: 'materials', material: m?.name ?? null, tab })}>Material standards…</button>
          <PinButton id="materials" />
          <button type="button" className="icon" onClick={() => useUi.setState({ dialog: null })} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <div className="material-side">
            <label className="row material-search"><Search size={13} /><input data-field="material-search" value={search} placeholder="Search materials" onChange={(e) => setSearch(e.target.value)} /></label>
            <select data-field="material-category" value={category} title="Show the materials of one category" onChange={(e) => setCategory(e.target.value)}>
              <option value="">All categories</option>
              {MATERIAL_CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
              <option value="-">Without a category</option>
            </select>
            <ul className="type-list material-list">
              {shown.map((x) => (
                <li key={x.id}>
                  <input type="checkbox" className="material-pick" data-testid="material-pick" aria-label="Select this material with others" title="Tick several materials to change their graphics together" checked={picked.includes(x.id)} onChange={() => togglePick(x.id)} />
                  <button type="button" className={`tree-item material-item${(selected === x.id || picked.includes(x.id)) && !library ? ' on' : ''}`} data-material={x.name}
                    onClick={(e) => { if (e.metaKey || e.ctrlKey || e.shiftKey) { togglePick(x.id); return; } setPicked([]); setSelected(x.id); setLibrary(false); }}>
                    <span className="swatch" style={{ background: x.color }} /><span data-no-i18n>{x.name}</span>{!x.inUse && <span className="muted small"> · unused</span>}
                  </button>
                </li>
              ))}
              {shown.length === 0 && <li className="muted small">No material matches.</li>}
            </ul>
            <div className="row">
              <input value={newName} placeholder="New material" onChange={(e) => setNewName(e.target.value)}
                onKeyDown={(e) => { if (e.key === 'Enter' && newName.trim()) create({ name: newName.trim() }); }} />
              <button type="button" className="icon" title="Add" aria-label="Add" disabled={!newName.trim()} onClick={() => create({ name: newName.trim() })}><Plus size={14} /></button>
            </div>
            <button type="button" className={`btn${library ? ' on' : ''}`} data-action="material-library" onClick={() => setLibrary((v) => !v)}><Library size={14} />From the library…</button>
            {sideTools}
          </div>
          {library && (
            <div className="material-library" data-testid="material-library">
              <p className="muted small">Ready-made materials with their colour, roughness, metalness and glass. A click adds one to the project; change it as any other.</p>
              {PRESET_GROUPS.map((g) => {
                const items = PRESETS.filter((p) => p.group === g && matches(p.name, search));
                if (!items.length) return null;
                return (
                  <section key={g}>
                    <span className="eyebrow">{g}</span>
                    <div className="preset-grid">
                      {items.map((p) => (
                        <button key={p.name} type="button" className="preset" data-preset={p.name} title={p.name} onClick={() => addPreset(p)}>
                          <span className="preset-ball" style={{ background: ball(p.color, p.metalness ?? 0, p.roughness, p.transparency ?? 0) }} />
                          <span className="small" data-no-i18n>{p.name}</span>
                        </button>
                      ))}
                    </div>
                  </section>
                );
              })}
            </div>
          )}
          {multi.length > 1 && !library && (
            <div className="type-edit" data-testid="material-multi">
              {multiBody}
            </div>
          )}
          {m && multi.length < 2 && !library && (
            <div className="type-edit">
              {headBody(m)}
              <div className="tabs-inline" role="tablist">
                <button type="button" role="tab" aria-selected={tab === 'appearance'} className={tab === 'appearance' ? 'on' : ''} data-tab="appearance" onClick={() => setTab('appearance')}>3D appearance</button>
                <button type="button" role="tab" aria-selected={tab === 'graphics'} className={tab === 'graphics' ? 'on' : ''} data-tab="graphics" onClick={() => setTab('graphics')}>2D graphics</button>
                <button type="button" role="tab" aria-selected={tab === 'data'} className={tab === 'data' ? 'on' : ''} data-tab="data" data-field="mat-data-tab" onClick={() => setTab('data')}>Data</button>
              </div>
              {tab === 'data' && node && <MaterialDataTab node={node} />}
              {tab === 'appearance' && previewNode && (
                <div className="material-look" data-testid="material-look">
                  <MaterialPreview material={previewNode} />
                  <div className="material-look-fields">
                    {appearanceBody(m)}
                  </div>
                </div>
              )}
              {tab === 'graphics' && (
                <>
                  {graphicsBody(m)}
                </>
              )}
              {error && <p className="error-text" role="alert">{error}</p>}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}

/** "Copy graphics from…": another material's own graphics (section, plan and elevation) onto the material or the ticked ones, in one step. */
function CopyGraphics({ list, from, onFrom, onCopy }: { list: Material[]; from: string; onFrom: (id: string) => void; onCopy: () => void }) {
  return (
    <div className="row material-copy-graphics" data-testid="material-copy-graphics">
      <span className="small">Copy graphics from…</span>
      <select data-field="material-copy-from" value={from} onChange={(e) => onFrom(e.target.value)}>
        <option value="">—</option>
        {list.map((x) => <option key={x.id} value={x.id} data-no-i18n>{x.name}</option>)}
      </select>
      <button type="button" className="btn compact" data-action="material-copy-graphics" disabled={!from} title="Its hatches, fills and lines for the cut in a section, in a plan and for the elevation: one undo step" onClick={onCopy}><ClipboardCopy size={13} />Copy</button>
    </div>
  );
}

/** A library swatch: a ball lit from the top left, glossier and darker-edged as it is metal and smooth, chequered through when see-through. */
function ball(color: string, metalness: number, roughness: number, transparency: number): string {
  const shine = ((1 - roughness) * (0.35 + 0.5 * metalness)).toFixed(2);
  const body = transparency > 0 ? `color-mix(in srgb, ${color} ${Math.round((1 - transparency) * 80 + 20)}%, transparent)` : color;
  const layers = `radial-gradient(circle at 32% 30%, rgba(255,255,255,${shine}) 0, rgba(255,255,255,0) 38%), radial-gradient(circle at 50% 50%, ${body} 55%, color-mix(in srgb, ${color} ${Math.round(100 - 35 * metalness)}%, black) 100%)`;
  return transparency > 0 ? `${layers}, repeating-conic-gradient(#d9d6cf 0 25%, #f4f2ec 0 50%) 50% / 10px 10px` : layers;
}
