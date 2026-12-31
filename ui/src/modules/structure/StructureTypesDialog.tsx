/**
 * Structure types: columns (their section, capital and drop panel) and beams (their section), piles (section, length, kind,
 * construction, bell; decision 1018), strip foundations
 * (the stem's layers, the footing's size, its level) and pad footings (the
 * steps, bottom up). A strip foundation is the standard stem on a footing, or any
 * profile of the project swept along its axis (decision 297). A new type is made here, and a type clicked in the list
 * is changed here (report #42), its elements following it; the inspector
 * gives an element another one. Each type has its material (forum topic 190):
 * concrete, or a library profile's own, until another is chosen.
 */

import { useEffect, useState } from 'react';
import { ActionBar, DialogFrame, FrameGroup, FrameTabs } from '../../shell/DialogFrame';
import { useDialogFrames, useFrameState, withTab } from '../../shell/dialogFrameState';
import { structureSummaries, structureTabs } from './structureFrameTabs';
import { List, Plus, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { ofClass, typeLayers } from '../../engine/model';
import type { NodeDto } from '../../engine/protocol';
import { describeType } from './describe';
import { structureHooks } from './hooks';
import { deleteType } from '../core/deleteType';
import { SaveTypeToLibrary } from '../core/SaveTypeToLibrary';
import { useStandards } from '../../engine/unitsStore';
import { formatSteps, parseSteps, type Step } from './steps';
import { Cell, LengthField, NumberField } from '../../shell/cells';
import { ProfilePicker, ProfilePreview } from '../core/ProfilesDialog';
import { ProfilePickerField } from '../core/profileLibraries/ProfilePickerField';
import { useLibraryPick } from '../core/profileLibraries/useLibraryPick';
import { SectionGlyph } from '../steel/SteelTypesDialog';
import type { ProfileJson } from '../core/profiles';
import { TypeListActions, endsOf } from '../../shell/TypeListActions';
import { TypeTableFiles } from './TypeTableImport';
import { typeToEdit } from '../../shell/typeToEdit';
import { formatLengths, parseLengths } from './lintelFields';
import { FACES, toggleFace, wrapsArg, wrapsOf, type Wrap } from './columnLayers';
import { TypeMarkField } from '../core/MarkField';
import { TypeParamsBlock, useNewTypeDraft } from '../../shell/TypeParamsBlock';
import { TypeStructuralField } from '../core/StructuralSection';
import { MaterialPicker } from '../core/MaterialPicker';
import { CONCRETE, defaultTypeMaterial, libraryMaterialName, typeMaterialName } from './typeMaterial';
import { TypePreview } from '../core/TypePreview';
import { SoilFields } from './PileSoilFields';
import { NEW_PILE, NO_SOIL, PILE_CONNECTIONS, PILE_CONSTRUCTIONS, PILE_KINDS, bellFor, defaultEmbedHint, pileDraftOf, pileProblem, pileTypeArgs, type PileBell, type PileConnection, type SoilDraft } from './piles';
import { NO_HEAD, headArgs, headDraftOf, type CapitalShape, type HeadDraft } from './columnHeads';

type Kind = 'column' | 'beam' | 'pile' | 'strip' | 'pad';
/** A kind whose type has a section (a column, a beam, a pile). */
const sectioned = (k: Kind) => k === 'column' || k === 'beam' || k === 'pile';
type Shape = 'rectangle' | 'circle' | 'polygon' | 'library';
const num = (m: unknown, fallback: number) => (typeof m === 'number' ? m : fallback);

/** A labelled length of the type (the shared field). */
const Len = ({ label, value, onChange, min }: { label: string; value: number; onChange: (m: number) => void; min?: number }) => (
  <label className="field-line"><span className="eyebrow">{label}</span><LengthField metres={value} min={min} onCommit={(m) => { if (m != null) onChange(m); }} /></label>
);

export function StructureTypesDialog() {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const error = useSession((s) => s.error);
  const model = { nodes, relations };
  const [kind, setKind] = useState<Kind>('column');
  // The new dialog frame (View → Interface…, off by default).
  const frameOn = useDialogFrames((s) => s.newFrame);
  const [fs, updateFs] = useFrameState('structureTypes');
  // The type being changed; null: a new one is made.
  const [editing, setEditing] = useState<string | null>(null);
  const [name, setName] = useState('');
  // A section's shape; a regular polygon (an octagonal post, as recognised from an IFC) has its sides, its diameter across the corners.
  const [shape, setShape] = useState<Shape>('rectangle');
  const [sides, setSides] = useState(8);
  // A profile of the libraries (docs/plan-profile-libraries.md): steel, timber, aluminium, precast, copied into the project with the type.
  const lib = useLibraryPick();
  // Lengths in metres; the steps as typed.
  const units = useStandards((s) => s.units);
  const [w, setW] = useState(0.3);
  const [d, setD] = useState(0.3);
  const [stem, setStem] = useState(1.4);
  const [fw, setFw] = useState(0.6);
  const [fh, setFh] = useState(0.4);
  const [bottom, setBottom] = useState(-1.8);
  const [core, setCore] = useState(0.3);
  // A strip foundation's shape: the standard stem on a footing, or a profile of the project.
  const [stripShape, setStripShape] = useState<'standard' | 'profile'>('standard');
  const [profileId, setProfileId] = useState<string | null>(null);
  // A beam type as a lintel (report #135): the bearing its lintels take, its stock lengths.
  const [bearing, setBearing] = useState<number | null>(null);
  const [lengths, setLengths] = useState<number[]>([]);
  // A column's finish layers round its core (decision 719), outward.
  const [wraps, setWraps] = useState<Wrap[]>([]);
  // The type's material by name; until one is chosen it follows the section (a library profile's own, concrete otherwise).
  const [material, setMaterial] = useState(CONCRETE);
  const [materialChosen, setMaterialChosen] = useState(false);
  // A new type's mark and parameters (issues #146, #147), sent with it by Create type.
  const draft = useNewTypeDraft();
  // A pile type's length, kind (IFC's PredefinedType), construction and bell (decision 1018).
  const [pileLength, setPileLength] = useState(NEW_PILE.length);
  const [pileKind, setPileKind] = useState(NEW_PILE.kind);
  const [construction, setConstruction] = useState(NEW_PILE.construction);
  const [bell, setBell] = useState<PileBell | null>(null);
  // How its head is held in the footing and how far it goes in (decision 1026); null: NP 123 9.4.4's by the connection.
  const [connection, setConnection] = useState<PileConnection>(NEW_PILE.connection);
  const [embed, setEmbed] = useState<number | null>(NEW_PILE.embed);
  // What the geotechnical study says of its give (decision 1034): none, the soil's stiffness k, or a load test.
  const [soil, setSoil] = useState<SoilDraft>(NO_SOIL);
  // A column type's capital and drop panel (decision 1019).
  const [head, setHead] = useState<HeadDraft>(NO_HEAD);
  const putHead = (h: Partial<HeadDraft>) => setHead((x) => ({ ...x, ...h }));
  const [steps, setSteps] = useState<Step[]>([{ length: 1.8, width: 1.8, height: 0.5 }, { length: 1, width: 1, height: 0.4 }]);
  const list = kind === 'column' ? ofClass(model, 'IfcColumnType') : kind === 'beam' ? ofClass(model, 'IfcBeamType') : kind === 'pile' ? ofClass(model, 'IfcPileType')
    : ofClass(model, 'IfcFootingType').filter((t) => t.props.kind === kind);

  const edited = editing ? nodes.get(editing) ?? null : null;

  /** A type clicked: its values in the fields, to be changed. */
  const pick = (t: NodeDto) => {
    setEditing(t.id);
    setName(t.name);
    const sec = t.props.section as { kind?: string; width?: number; depth?: number; sides?: number } | undefined;
    if (sec) {
      setShape(sec.kind === 'circle' || sec.kind === 'polygon' ? sec.kind : sec.kind && sec.kind !== 'rectangle' ? 'library' : 'rectangle'); setW(num(sec.width, 0.3)); setD(num(sec.depth, 0.3));
      if (sec.kind === 'polygon') setSides(num(sec.sides, 8));
    }
    setWraps(t.type === 'IfcColumnType' ? wrapsOf(t, nodes) : []);
    if (t.type === 'IfcColumnType') setHead(headDraftOf(t.props));
    if (t.type === 'IfcPileType') {
      const p = pileDraftOf(t);
      setPileLength(p.length); setPileKind(p.kind); setConstruction(p.construction); setBell(p.bell); setConnection(p.connection); setEmbed(p.embed); setSoil(p.soil ?? NO_SOIL);
    }
    // None (a type read from an IFC without one): left empty, so saving its size does not give it one.
    const own = typeMaterialName(t, nodes);
    setMaterial(own);
    // A type still in its section's default material follows a new section's, as a new one does.
    setMaterialChosen((own || CONCRETE) !== defaultTypeMaterial(!!sec?.kind && !['rectangle', 'circle', 'polygon'].includes(sec.kind)));
    setBearing(typeof t.props.bearing === 'number' ? t.props.bearing : null);
    setLengths(Array.isArray(t.props.lengths) ? (t.props.lengths as number[]) : []);
    if (t.props.kind === 'strip') {
      setStripShape(t.props.profile ? 'profile' : 'standard');
      setProfileId(typeof t.props.profileId === 'string' ? t.props.profileId : null);
      setStem(num(t.props.stemHeight, 1.4)); setFw(num(t.props.footingWidth, 0.6)); setFh(num(t.props.footingHeight, 0.4)); setBottom(num(t.props.bottom, -1.8));
      const layers = typeLayers(model, t.id);
      const core = layers.find((l) => l.core) ?? layers.reduce<(typeof layers)[number] | undefined>((a, l) => (!a || l.thickness > a.thickness ? l : a), undefined);
      if (core) setCore(core.thickness);
    }
    if (t.props.kind === 'pad') {
      setBottom(num(t.props.bottom, -1.8));
      setSteps((t.props.steps as Step[] | undefined) ?? []);
    }
  };
  const fresh = (k: Kind = kind) => {
    setEditing(null); setName(''); setWraps([]); setMaterialChosen(false);
    setMaterial(defaultTypeMaterial(sectioned(k) && shape === 'library', lib.picked?.profile.material));
  };
  /** A section's shape or a library profile changed: the material follows it until one is chosen. */
  const changeShape = (next: Shape) => { setShape(next); if (!materialChosen) setMaterial(defaultTypeMaterial(next === 'library', lib.picked?.profile.material)); };
  const pickProfile: typeof lib.pick = (profile, library) => { lib.pick(profile, library); if (!materialChosen) setMaterial(libraryMaterialName(profile.material)); };
  // Edit type… on a column, beam or footing (decision 735): the dialog opens on its type, under its kind.
  useEffect(() => {
    const id = typeToEdit('structureTypes');
    const t = id ? nodes.get(id) : undefined;
    if (!t) return;
    setKind(t.type === 'IfcColumnType' ? 'column' : t.type === 'IfcBeamType' ? 'beam' : t.type === 'IfcPileType' ? 'pile' : t.props.kind === 'strip' ? 'strip' : 'pad');
    pick(t);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);
  // A pile is round or rectangular (or a library profile): a polygon becomes a 600 mm round pile.
  const switchKind = (k: Kind) => { setKind(k); if (k === 'pile' && shape === 'polygon') { setShape('circle'); setW(0.6); } fresh(k); };

  const sectionOf = () => shape === 'polygon' ? { kind: shape, width: w, depth: w, sides } : { kind: shape, width: w, depth: shape === 'circle' ? w : d };
  /** The pile type as the fields have it. */
  const pileDraft = () => ({ shape: shape === 'rectangle' ? 'rectangle' as const : 'circle' as const, width: w, depth: d, length: pileLength, kind: pileKind, construction, bell: shape === 'circle' ? bell : null, connection, embed, soil });
  /** The column's head as sent (none for a library profile, which takes none). */
  const headOf = () => (shape === 'library' ? {} : headArgs(head, shape));
  const libraryArgs = () => (lib.picked ? { profile: lib.picked.profile, library: lib.picked.library } : {});

  const save = async () => {
    if (!edited) return;
    const section = sectionOf();
    const args: Record<string, unknown> = { id: edited.id, name };
    if (sectioned(kind) && shape === 'library') Object.assign(args, libraryArgs());
    else if (kind === 'column' || kind === 'beam') args.section = section;
    if (kind === 'column' || kind === 'beam') Object.assign(args, { ...(kind === 'beam' ? { bearing, lengths } : {}) });
    if (kind === 'pile') Object.assign(args, pileTypeArgs(pileDraft(), { library: shape === 'library', save: true }));
    else if (kind === 'column') Object.assign(args, { finishLayers: wrapsArg(wraps), ...headOf() });
    else if (kind === 'strip' && stripShape === 'profile') Object.assign(args, { bottom, ...(profileId ? { profileId } : {}) });
    else if (kind === 'strip') Object.assign(args, { stemHeight: stem, footingWidth: fw, footingHeight: fh, bottom, ...(edited.props.profile ? { profile: null } : { core }) });
    else Object.assign(args, { bottom, steps });
    // Its material, when another is chosen: its elements follow.
    if (material.trim() && material.trim() !== typeMaterialName(edited, nodes)) args.material = material.trim();
    // The name as it was: left to the engine, which renames a type still named after its size.
    if (name.trim() === edited.name) delete args.name;
    await execute('structure.updateType', args);
  };

  const create = async () => {
    const section = sectionOf();
    // The mark and parameters typed for the new type (issues #146, #147), with it in the same step.
    const extra = draft.args();
    let r: unknown;
    if (kind === 'pile') {
      if (shape === 'library' && !lib.picked) return;
      r = await execute('structure.createPileType', { name, ...pileTypeArgs(pileDraft(), { library: shape === 'library', material }), ...(shape === 'library' ? libraryArgs() : {}), ...extra });
    } else if ((kind === 'column' || kind === 'beam') && shape === 'library') {
      if (!lib.picked) return;
      r = await execute(kind === 'column' ? 'structure.createColumnType' : 'structure.createBeamType', { name, profile: lib.picked.profile, library: lib.picked.library, material, ...extra });
    } else if (kind === 'column') {
      const h = headArgs(head, shape);
      r = await execute('structure.createColumnType', { name, section, material, ...(wrapsArg(wraps).length ? { finishLayers: wrapsArg(wraps) } : {}), ...(h.capital ? { capital: h.capital } : {}), ...(h.dropPanel ? { dropPanel: h.dropPanel } : {}), ...extra });
    }
    else if (kind === 'beam') r = await execute('structure.createBeamType', { name, section, material, ...extra });
    else if (kind === 'strip' && stripShape === 'profile') {
      if (!profileId) return;
      r = await execute('structure.createStripType', { name, bottom, profileId, material, ...extra });
    } else if (kind === 'strip') {
      r = await execute('structure.createStripType', {
        name, stemHeight: stem, footingWidth: fw, footingHeight: fh, bottom, material, ...extra,
        layers: [
          { material: 'Protection board', thickness: 0.02 }, { material: 'XPS insulation', thickness: 0.1 },
          { material: 'Waterproofing', thickness: 0.005 }, { material: 'Reinforced concrete', thickness: core, core: true },
        ],
      });
    } else {
      r = await execute('structure.createPadType', { name, bottom, steps, material, ...extra });
    }
    // Made: the draft cleared, the new type open in the editor with its mark and parameters (its own sections now).
    const id = (r as { id?: string } | null)?.id;
    if (id) { draft.reset(); const t = useSession.getState().nodes.get(id); if (t) pick(t); }
  };

  // What the body is made of (forum topic 190): its colour, hatch, joins, quantities and the IFC follow it. A standard strip's stem keeps its layers.
  const materialField = (
    <label className="field-line" data-testid="structure-type-material" title="What its elements are made of: their colour, hatch, quantities and the IFC export follow it">
      <span className="eyebrow">{kind === 'strip' && stripShape === 'standard' ? 'Footing material' : 'Material'}</span>
      <MaterialPicker value={material} onChange={(m) => { setMaterial(m); setMaterialChosen(true); }} />
    </label>
  );

  const sectionPreview = kind === 'pile' && !pileProblem({ ...pileDraft(), soil: undefined }) && (shape !== 'library' || lib.picked) ? (
    <TypePreview typeClass="IfcPileType" caption="Drawn by the engine, as the drawings draw it: a pile of the type under a pile cap."
      type={{ name: name.trim() || 'Preview', ...pileTypeArgs({ ...pileDraft(), soil: undefined }, { library: shape === 'library', material }), ...(shape === 'library' ? libraryArgs() : {}) }} />
  ) : kind === 'column' && (shape !== 'library' || lib.picked) ? (
    <TypePreview typeClass="IfcColumnType" caption="Drawn by the engine, as the drawings draw it: a column of the type, its capital and drop panel under the level above."
      type={{ name: name.trim() || 'Preview', ...(shape === 'library' ? libraryArgs() : { section: sectionOf() }), ...(material.trim() ? { material: material.trim() } : {}), ...(wrapsArg(wraps).length ? { finishLayers: wrapsArg(wraps) } : {}), ...headOf() }} />
  ) : null;
  const typeClass = kind === 'column' ? 'IfcColumnType' : kind === 'beam' ? 'IfcBeamType' : kind === 'pile' ? 'IfcPileType' : 'IfcFootingType';
  const onDuplicated = (id: string) => { const t = useSession.getState().nodes.get(id); if (t) pick(t); };
  const sectionFields = sectioned(kind) ? (<>
    <label className="field-line"><span className="eyebrow">Section</span>
      <select value={shape} onChange={(e) => changeShape(e.target.value as Shape)}><option value="rectangle">Rectangle</option><option value="circle">Circle</option>
        {(kind === 'column' || shape === 'polygon') && <option value="polygon">Polygon</option>}<option value="library">From a profile library…</option></select>
    </label>
    {shape === 'library' && <>
      <label className="field-line"><span className="eyebrow">Library profile</span>
        <ProfilePickerField use={kind === 'beam' ? 'beam' : 'column'} testId="structure-library-profile" value={lib.picked?.profile.name ?? (edited?.props.section as { name?: string } | undefined)?.name} onPick={pickProfile} /></label>
      {lib.section && <div className="row" style={{ gap: 10, alignItems: 'center' }}><SectionGlyph section={lib.section} size={56} />
        <span className="small" data-no-i18n>{`${lib.picked?.profile.name ?? ''}${lib.mass != null ? ` · ${lib.mass.toFixed(1)} kg/m` : ''}`}</span></div>}
    </>}
    {shape !== 'library' && <Len label={shape === 'rectangle' ? 'Width' : 'Diameter'} value={w} min={0.01} onChange={setW} />}
    {shape === 'polygon' && <label className="field-line"><span className="eyebrow">Sides</span>
      <NumberField min={3} max={64} integer value={sides} onCommit={(v) => { if (v != null) setSides(v); }} /></label>}
    {shape === 'rectangle' && <Len label={kind === 'column' ? 'Length' : 'Depth'} value={d} min={0.01} onChange={setD} />}
  </>) : null;
  const pileBlock = kind === 'pile' ? (<>
    <PileFields length={pileLength} setLength={setPileLength} kind={pileKind} setKind={setPileKind} construction={construction} setConstruction={setConstruction}
      round={shape === 'circle'} shaft={w} bell={bell} setBell={setBell} connection={connection} setConnection={setConnection} embed={embed} setEmbed={setEmbed} />
    <SoilFields value={soil} onChange={setSoil} none="none" quiet />
    {pileProblem(pileDraft()) && <p className="error-text small" data-testid="pile-problem">{pileProblem(pileDraft())}</p>}
  </>) : null;
  const headBlock = kind === 'column' && shape !== 'library' ? <ColumnHeadEditor head={head} put={putHead} round={shape === 'circle'} /> : null;
  const lintelBlock = edited && kind === 'beam' ? (<>
    <p className="muted small">As a lintel (a door's or window's precast product): the bearing its lintels take unless the rule says its own, and the lengths it is made in (none: cut to length).</p>
    <label className="field-line"><span className="eyebrow">Bearing</span><LengthField metres={bearing} blank min={0} onCommit={(m) => setBearing(m ?? null)} /></label>
    <label className="field-line"><span className="eyebrow">Stock lengths</span>
      <Cell value={formatLengths(lengths)} title="Millimetres, separated by spaces or |" onCommit={(t) => { const l = parseLengths(t); if (!l) return false; setLengths(l); }} /></label>
  </>) : null;
  const layersBlock = kind === 'column' ? <ColumnLayersEditor wraps={wraps} onChange={setWraps} materials={ofClass(model, 'IfcMaterial').map((m) => m.name)} /> : null;
  const extras = edited && (kind === 'column' || kind === 'beam' || kind === 'pile') ? structureHooks.typeExtras : [];
  const extrasBlock = edited && extras.length > 0 ? extras.map((Extra, i) => <Extra key={i} type={edited} kind={kind as 'column' | 'beam' | 'pile'} />) : null;
  const stripBlock = kind === 'strip' ? (<>
    <label className="field-line"><span className="eyebrow">Shape</span>
      <select data-field="strip-shape" value={stripShape} onChange={(e) => setStripShape(e.target.value as 'standard' | 'profile')}>
        <option value="standard">Standard (stem on a footing)</option>
        <option value="profile">Profile</option>
      </select></label>
    {stripShape === 'profile' && <div className="row" style={{ gap: 10, alignItems: 'flex-start' }}>
      <ProfilePreview shape={(profileId ? nodes.get(profileId)?.props.profile : edited?.props.profile) as unknown as ProfileJson | undefined} size={96} />
      <div className="grow">
        <label className="field-line"><span className="eyebrow">Profile</span><ProfilePicker use="footing" value={profileId} testId="strip-profile" onPick={setProfileId} /></label>
        <p className="muted small">Swept along the axis, its insertion point on the axis at the bottom level; corners mitred, a footing ending against another cut by it.</p>
      </div>
    </div>}
    {stripShape === 'standard' && <>
      <Len label="Core" value={core} min={0.01} onChange={setCore} />
      <Len label="Stem height" value={stem} min={0} onChange={setStem} />
      <Len label="Footing width" value={fw} min={0.01} onChange={setFw} />
      <Len label="Footing height" value={fh} min={0.01} onChange={setFh} />
    </>}
  </>) : null;
  const padBlock = kind === 'pad' ? (
    <label className="field-line"><span className="eyebrow">Steps L × W × H</span>
      <Cell value={formatSteps(steps, units)} title="Each step length × width × height, bottom up; a semicolon between steps"
        onCommit={(t) => { const s = parseSteps(t, units); if (!s?.length) return false; setSteps(s); }} /></label>
  ) : null;
  const bottomField = kind === 'strip' || kind === 'pad' ? <Len label="Bottom" value={bottom} onChange={setBottom} /> : null;
  const kindNames = { column: 'Columns', beam: 'Beams', pile: 'Piles', strip: 'Strip', pad: 'Pad' } as const;
  const kindTabs = (
    <div className="row tabs-mini">
      {(['column', 'beam', 'pile', 'strip', 'pad'] as const).map((k) => (
        <button type="button" key={k} data-kind={k} className={`tree-item${kind === k ? ' on' : ''}`} onClick={() => switchKind(k)}>{kindNames[k]}</button>
      ))}
    </div>
  );
  const typeList = (<>
    <ul className="type-list">
      {list.map((t) => (
        <li key={t.id} className={`tree-item${editing === t.id ? ' on' : ''}`} title="Click to change the type; its elements follow." onClick={() => pick(t)}>{t.name}<span className="muted small"> · {describeType(t)}</span>
          <button type="button" className="icon mini" title="Delete the type (refused while elements use it)" aria-label="Delete the type (refused while elements use it)" onClick={(e) => { e.stopPropagation(); void deleteType(t.id).then((ok) => { if (ok && editing === t.id) fresh(); }); }}><Trash2 size={11} /></button>
        </li>
      ))}
    </ul>
    {(kind === 'column' || kind === 'beam') && <TypeTableFiles kind={kind} />}
  </>);
  const nameField = <label className="field-line"><span className="eyebrow">Type name</span><input value={name} placeholder="(from its size)" onChange={(e) => setName(e.target.value)} /></label>;
  const listActions = <TypeListActions id={edited?.id ?? null} onDuplicated={onDuplicated} {...endsOf(list, edited?.id ?? null)} />;
  const paramsBlock = <TypeParamsBlock typeClass={typeClass} typeId={editing} draft={draft} />;
  const saveButton = edited
    ? <button type="button" className="btn primary" title="Its elements follow the type" onClick={() => void save()}>Save type</button>
    : <button type="button" className="btn primary" onClick={() => void create()}>Create type</button>;

  if (frameOn) {
    const tabsDef = structureTabs(kind, !!edited, extras.length > 0);
    const summaries = structureSummaries({ kind, shape, w, d, sides, material, sectionName: lib.picked?.profile.name, pileLength, pileKind, headCapital: head.capital, drop: head.drop, wraps: wraps.length,
      stripShape, stem, fw, fh, bottom, steps: steps.length });
    const content: Record<string, React.ReactNode> = {
      section: sectionFields, material: materialField, foundation: <>{stripBlock}{padBlock}{bottomField}</>, head: headBlock, finish: layersBlock, pile: pileBlock,
      lintel: lintelBlock, extras: extrasBlock, identity: <><TypeMarkField typeId={editing} draft={draft} /><TypeStructuralField typeId={editing} /></>, params: paramsBlock,
    };
    const frameTabs = tabsDef.map((tab) => ({ id: tab.id, label: tab.label, content: (<>
      {tab.groups.filter((g) => content[g.id]).map((g) => (
        <FrameGroup key={g.id} id={`structureTypes.${g.id}`} title={g.title} summary={summaries[g.id]} defaultCollapsed={g.collapsed}>{content[g.id]}</FrameGroup>
      ))}
    </>) }));
    return (
      <DialogFrame id="structureTypes" title="Structure types" onClose={() => useUi.setState({ dialog: null })}
        rail={[{ id: 'types', label: 'Types', icon: <List size={15} /> }]} browser={() => <>{kindTabs}{typeList}</>}
        centre={(<>
          <div className="dframe-head-fields">
            <p className="eyebrow">{edited ? <span data-no-i18n>{edited.name}</span> : `New ${kind} type`}</p>
            {nameField}
            {listActions}
          </div>
          <FrameTabs id="structureTypes" label="Settings" tabs={frameTabs} active={fs.tab} onSelect={(tab) => updateFs((x) => withTab(x, tab))} />
        </>)}
        preview={sectionPreview ?? undefined}
        footer={(
          <ActionBar status={error}>
            {edited && <SaveTypeToLibrary ids={[edited.id]} />}
            {edited && <button type="button" className="btn" onClick={() => fresh()}>New type</button>}
            {saveButton}
          </ActionBar>
        )} />
    );
  }

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Structure types">
      <div className="dialog wide">
        <header className="dialog-head">
          <span className="panel-title">Structure types</span>
          <button type="button" className="icon" onClick={() => useUi.setState({ dialog: null })} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <div>
            {kindTabs}
            {typeList}
          </div>
          <div className="type-edit">
            <div className="row">
              <p className="eyebrow grow">{edited ? <span data-no-i18n>{edited.name}</span> : `New ${kind} type`}</p>
              {edited && <SaveTypeToLibrary ids={[edited.id]} />}
              {edited && <button type="button" className="btn small" onClick={() => fresh()}>New type</button>}
            </div>
            {nameField}
            {/* The type's mark (forum topic 177), as a door's or window's type has it. */}
            <TypeMarkField typeId={editing} draft={draft} />
            {/* The Structural tick on the type (docs/plan-structural-usage.md): its elements that say nothing take it. */}
            <TypeStructuralField typeId={editing} />
            {/* Duplicate, and the type's place in every list of its types (forum #71). */}
            {listActions}
            {sectionFields}
            {sectioned(kind) && materialField}
            {pileBlock}
            {headBlock}
            {lintelBlock}
            {layersBlock}
            {extrasBlock}
            {stripBlock}
            {padBlock}
            {(kind === 'strip' || kind === 'pad') && materialField}
            {bottomField}
            {/* The engine's preview (decisions 1018, 1019): a pile cap on one pile of the type; a column of the type with its head. */}
            {sectionPreview}
            {paramsBlock}
            <div className="row"><span className="grow" />{saveButton}</div>
            {error && <p className="error-text" role="alert">{error}</p>}
          </div>
        </div>
      </div>
    </div>
  );
}

/**
 * A column type's finish layers (decision 719): each a material and a thickness, laid outward round the core, all round or on
 * the faces ticked (the section's own axes: X along its width, Y along its length); a steel section is boxed round its outline.
 */
function ColumnLayersEditor({ wraps, onChange, materials }: { wraps: Wrap[]; onChange: (w: Wrap[]) => void; materials: string[] }) {
  const put = (i: number, w: Wrap) => onChange(wraps.map((x, j) => (j === i ? w : x)));
  return (
    <div className="column-layers" data-testid="column-layers">
      <p className="eyebrow">Finish layers, outward</p>
      <p className="muted small">Plaster, fire boards, insulation round the core, drawn in plans and sections with each material's hatch and measured by layer. Untick a face it does not cover (a face against a wall).</p>
      <datalist id="column-layer-materials">{materials.map((m) => <option key={m} value={m} />)}</datalist>
      {wraps.length > 0 && <table className="grid small">
        <thead><tr><th>Material</th><th>Thickness</th><th title="The section's own axes: X along its width, Y along its length">Faces</th><th /></tr></thead>
        <tbody>{wraps.map((w, i) => (
          <tr key={i}>
            <td><input list="column-layer-materials" data-field={`column-layer-material-${i}`} value={w.material} onChange={(e) => put(i, { ...w, material: e.target.value })} /></td>
            <td><LengthField metres={w.thickness} min={0.001} onCommit={(m) => { if (m != null) put(i, { ...w, thickness: m }); }} /></td>
            <td className="row">{FACES.map((f) => (
              <label key={f} className="small"><input type="checkbox" data-field={`column-layer-face-${i}-${f}`} checked={w.faces.includes(f)} onChange={() => put(i, toggleFace(w, f))} /><span data-no-i18n>{f.toUpperCase()}</span></label>
            ))}</td>
            <td><button type="button" className="icon mini" title="Remove the layer" aria-label="Remove the layer" onClick={() => onChange(wraps.filter((_, j) => j !== i))}><Trash2 size={11} /></button></td>
          </tr>
        ))}</tbody>
      </table>}
      <button type="button" className="btn small" data-action="column-layer-add" onClick={() => onChange([...wraps, { material: wraps.length ? 'Fire board' : 'Plaster', thickness: wraps.length ? 0.025 : 0.015, faces: [...FACES] }])}><Plus size={12} />Add layer</button>
    </div>
  );
}

/**
 * A pile type's length, kind, construction and bell (decision 1018), the bell only for a round pile; how its head is held in the
 * footing and how far it goes in (decision 1026), left blank for NP 123 9.4.4's.
 */
function PileFields(p: {
  length: number; setLength: (m: number) => void; kind: string; setKind: (k: string) => void; construction: string; setConstruction: (c: string) => void;
  round: boolean; shaft: number; bell: PileBell | null; setBell: (b: PileBell | null) => void;
  connection: PileConnection; setConnection: (c: PileConnection) => void; embed: number | null; setEmbed: (m: number | null) => void;
}) {
  const { bell, setBell } = p;
  return (
    <div className="pile-fields" data-testid="pile-fields">
      <Len label="Pile length" value={p.length} min={0.1} onChange={p.setLength} />
      <label className="field-line" title="IFC's PredefinedType: how the pile is put in the ground or how it carries"><span className="eyebrow">Kind</span>
        <select data-field="pile-kind" value={p.kind} onChange={(e) => p.setKind(e.target.value)}>
          {PILE_KINDS.map(([v, label]) => <option key={v} value={v}>{label}</option>)}
        </select></label>
      <label className="field-line" title="IFC's ConstructionType: how the pile is made"><span className="eyebrow">Construction</span>
        <select data-field="pile-construction" value={p.construction} onChange={(e) => p.setConstruction(e.target.value)}>
          <option value="">Not said</option>
          {PILE_CONSTRUCTIONS.map(([v, label]) => <option key={v} value={v}>{label}</option>)}
        </select></label>
      {p.round && <label className="field-line" title="An enlarged base at the toe: a cone from the shaft out to the bell, on a cylinder (its foot)">
        <span className="eyebrow">Bell</span>
        <input type="checkbox" data-field="pile-bell" checked={!!bell} onChange={(e) => setBell(e.target.checked ? bellFor(p.shaft) : null)} />
      </label>}
      {p.round && bell && <>
        <Len label="Bell diameter" value={bell.diameter} min={0.01} onChange={(m) => setBell({ ...bell, diameter: m })} />
        <Len label="Bell height" value={bell.height} min={0} onChange={(m) => setBell({ ...bell, height: m })} />
        <Len label="Bell foot" value={bell.foot} min={0} onChange={(m) => setBell({ ...bell, foot: m })} />
      </>}
      <label className="field-line" title="How the pile's head is held in the footing: pinned (compression, small horizontal forces) or fixed (uplift, large horizontal forces)">
        <span className="eyebrow">Head in the footing</span>
        <select data-field="pile-connection" data-i18n-ctx="pile" value={p.connection} onChange={(e) => p.setConnection(e.target.value as PileConnection)}>
          {PILE_CONNECTIONS.map(([v, label]) => <option key={v} value={v}>{label}</option>)}
        </select></label>
      <label className="field-line" title="How far the intact concrete head goes into the footing; blank: the code's default for the connection">
        <span className="eyebrow">Into the footing</span>
        <LengthField metres={p.embed} blank min={0} testId="pile-embed" placeholder={defaultEmbedHint(p.connection)} onCommit={(m) => p.setEmbed(m ?? null)} /></label>
      <p className="muted small" data-testid="pile-embed-note">Indicative, after NP 123 9.4.4: a pinned head 5 cm into the footing, a fixed one 15 cm; yours to change.</p>
    </div>
  );
}

/**
 * A column type's capital and drop panel (decision 1019): the capital flared (its sides running out from the shaft) or stepped (a
 * block), its top's length and width (a round column's: its diameter) and its height; the drop panel's length, width and thickness.
 * The shaft stops under them; the column's top stays.
 */
function ColumnHeadEditor({ head, put, round }: { head: HeadDraft; put: (h: Partial<HeadDraft>) => void; round: boolean }) {
  return (
    <div className="column-head" data-testid="column-head">
      <p className="eyebrow">Capital and drop panel</p>
      <label className="field-line"><span className="eyebrow">Capital</span>
        <select data-field="column-capital" value={head.capital} onChange={(e) => put({ capital: e.target.value as CapitalShape })}>
          <option value="none">None</option><option value="flared">Flared</option><option value="stepped">Stepped</option>
        </select></label>
      {head.capital !== 'none' && <>
        <Len label={round ? 'Capital diameter' : 'Capital length'} value={head.capLength} min={0.01} onChange={(m) => put({ capLength: m })} />
        {!round && <Len label="Capital width" value={head.capWidth} min={0.01} onChange={(m) => put({ capWidth: m })} />}
        <Len label="Capital height" value={head.capHeight} min={0.01} onChange={(m) => put({ capHeight: m })} />
      </>}
      <label className="field-line" title="A plate at the column's top, under the slab"><span className="eyebrow">Drop panel</span>
        <input type="checkbox" data-field="column-drop-panel" checked={head.drop} onChange={(e) => put({ drop: e.target.checked })} /></label>
      {head.drop && <>
        <Len label="Drop panel length" value={head.dropLength} min={0.01} onChange={(m) => put({ dropLength: m })} />
        <Len label="Drop panel width" value={head.dropWidth} min={0.01} onChange={(m) => put({ dropWidth: m })} />
        <Len label="Drop panel thickness" value={head.dropThickness} min={0.01} onChange={(m) => put({ dropThickness: m })} />
      </>}
    </div>
  );
}
