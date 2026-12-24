/**
 * Manage → Profile libraries… (docs/plan-profile-libraries.md): the libraries on the left — Lapin's own EN set, this
 * computer's, the project's copies — their profiles in the middle by family and kind with a search, the profile chosen on
 * the right drawn with its dimensions and its properties (Lapin's worked out, the file's beside them, the differences
 * marked). Import a CSV or XLSX table (its columns matched as the price lists' are); copy a profile into the project; a
 * copy its library has newer is marked and updated on request, the types made of it following. The standards (decision
 * 457): each library's shown beside it (this computer's can be told which it is shown under), a search over every library
 * listed under their headings, and the standards the project's pickers offer. The profile manager (docs/plan-profile-manager.md,
 * P1): this dialog is its Section profiles tab, the project's 2D profiles its other; a profile's usage flags shown and set
 * (a project's copy, a library on this computer), favourites kept per user, the list filtered by material family and category.
 */

import { promptText } from '../../../shell/prompts';
import { backdropClose } from '../../../shell/Dialog';
import { useEffect, useMemo, useState } from 'react';
import { BookMarked, Download, FileUp, FolderPlus, Library, PenLine, RefreshCw, Save, Search, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../../app/store';
import { setPrefs, usePrefs } from '../../../app/prefs';
import { activeStorey, engine, execute, query, useSession } from '../../../engine/session';
import { LONG_TIMEOUT_MS } from '../../../engine/client';
import { pickFile, saveFile, safeFileName, toBase64 } from '../../../engine/files';
import {
  categories, families, favouriteKey, formatValue, groupFound, MATERIALS, withProfile, KIND_LABELS, KINDS, massOf, MATERIAL_LABELS, naturalCompare, newerInLibrary, PROPS, search, standardsOf,
  type LibraryEntry, type LibraryJson, type ProfileJson, type ProjectProfilesDto, type Ring,
} from './model';
import { computerLibraries, forgetOnComputer, keepOnComputer, setSharedFolders, sharedFolders, useProfileLibraries, writeToFolder } from './store';
import { isDesktop } from '../../../engine/files';
import { engineInBrowser } from '../../../engine/session';
import { pickFolder } from '../cde/cde';
import { SectionView } from './SectionView';
import { ProfileEditor, type EditorStart } from './ProfileEditor';
import { openProfileBoard, profilesOnBoard, useBoardProfile } from './profileBoard';
import { starter, toMm } from './sectionEditor';
import { TableImport, type CheckDto, type ImportReport, type TableRead } from './TableImport';
import { StandardChecks } from './StandardChecks';
import { FavouriteStar, ProfileManagerTabs, UsesChips } from './ManagerParts';

interface PropsDto {
  values: Record<string, { computed?: number; given?: number; method?: string }>;
  checks: CheckDto[]; rings: Ring[]; density: number; problem?: string | null; profile: ProfileJson;
}

const ORIGIN_LABELS: Record<string, string> = { builtin: 'Built in', computer: 'On this computer', folder: 'Company folders', project: 'In the project' };

/** The properties' table: Lapin's value, the file's, and the difference where it is more than the check allows. */
function PropsTable({ dto }: { dto: PropsDto }) {
  const checked = new Map(dto.checks.map((c) => [c.key, c]));
  // A centroid on the box's centre says nothing.
  const rows = PROPS.filter((p) => dto.values[p.key] && !(['cx', 'cy'].includes(p.key) && Math.abs(dto.values[p.key].computed ?? 0) < 1e-7));
  const anyGiven = rows.some((p) => dto.values[p.key].given != null);
  return (
    <table className="profile-props" data-testid="profile-props">
      <thead><tr><th /><th className="num">Lapin</th>{anyGiven && <th className="num">File</th>}<th /></tr></thead>
      <tbody>
        {rows.map((p) => {
          const v = dto.values[p.key];
          const c = checked.get(p.key);
          return (
            <tr key={p.key} className={c ? 'flagged' : undefined} title={v.method}>
              <td>{p.label}</td>
              <td className="num" data-no-i18n>{formatValue(v.computed, p.factor)}</td>
              {anyGiven && <td className="num" data-no-i18n>{formatValue(v.given, p.factor)}</td>}
              <td className="muted small"><span data-no-i18n>{p.unit}</span>{c && <span className="tag warn" data-no-i18n>{` ${c.difference > 0 ? '+' : ''}${(c.difference * 100).toFixed(1)} %${c.unit ? ` (${c.unit}?)` : ''}`}</span>}</td>
            </tr>
          );
        })}
      </tbody>
    </table>
  );
}

export function ProfileLibrariesDialog() {
  const version = useSession((s) => s.version);
  const close = () => useUi.setState({ dialog: null });
  const { entries, problems, loading } = useProfileLibraries();
  const [project, setProject] = useState<ProjectProfilesDto>({ copies: [], legacy: [] });
  useEffect(() => { void query<ProjectProfilesDto>('profiles.project').then((r) => setProject(r ?? { copies: [], legacy: [] })); }, [version]);
  const projectLib: LibraryEntry = useMemo(() => ({
    key: 'project', origin: 'project', name: 'In the project',
    library: { name: 'In the project', profiles: project.copies.map((c) => c.profile).sort((a, b) => naturalCompare(a.name, b.name)) },
  }), [project]);
  const all = useMemo(() => [...entries, projectLib], [entries, projectLib]);
  const [libKey, setLibKey] = useState<string>('builtin');
  const lib = all.find((e) => e.key === libKey) ?? all[0];
  const [text, setText] = useState('');
  const [kind, setKind] = useState('');
  const [family, setFamily] = useState('');
  const [material, setMaterial] = useState('');
  const [category, setCategory] = useState<string | null>(null);
  const favourites = usePrefs((s) => s.profileFavourites);
  const isFavourite = (entry: LibraryEntry, p: ProfileJson) => favourites.includes(favouriteKey(entry.name, p.name));
  const toggleFavourite = (entry: LibraryEntry, p: ProfileJson) => {
    const k = favouriteKey(entry.name, p.name);
    setPrefs({ profileFavourites: favourites.includes(k) ? favourites.filter((x) => x !== k) : [...favourites, k] });
  };
  const [chosen, setChosen] = useState<{ key: string; name: string } | null>(null);
  const [dto, setDto] = useState<PropsDto | null>(null);
  const [table, setTable] = useState<{ name: string; bytes: Uint8Array; read: TableRead } | null>(null);
  const [report, setReport] = useState<ImportReport | null>(null);
  const [busy, setBusy] = useState(false);
  // An outline read from the drawing or a DXF, being named before it goes into a library.
  const [outline, setOutline] = useState<{ profile: ProfileJson; library: string; dto: PropsDto | null } | null>(null);
  // The section editor: a profile drawn or its outline edited (report #128).
  const [editor, setEditor] = useState<EditorStart | null>(null);
  const folders = sharedFolders();

  // The search runs over every library when text is typed, else over the one chosen.
  // Favourites: the profiles starred in any library.
  const favouritesView = libKey === 'favourites';
  const scope = useMemo(() => (text.trim() || favouritesView ? all : lib ? [lib] : []), [text, favouritesView, all, lib]);
  const found = useMemo(() => search(scope, text, { kind: kind || undefined, family: family || undefined, material: material || undefined, category: category ?? undefined }, 800)
    .filter((f) => !favouritesView || favourites.includes(favouriteKey(f.entry.name, f.profile.name))), [scope, text, kind, family, material, category, favouritesView, favourites]);
  // Searching every library: the profiles under their standards' headings (decision 457); one library's: as they are.
  const listed = useMemo((): { entry: LibraryEntry; profile: ProfileJson; head?: string }[] => text.trim()
    ? groupFound(found, null, []).flatMap((g) => [{ entry: g.items[0].entry, profile: g.items[0].profile, head: g.project ? '' : g.group }, ...g.items])
    : found, [found, text]);
  const allStandards = useMemo(() => standardsOf(entries), [entries]);
  const fams = useMemo(() => (lib ? families(lib.library.profiles) : []), [lib]);
  const cats = useMemo(() => categories(scope.flatMap((e) => e.library.profiles)), [scope]);
  const current = chosen ? all.find((e) => e.key === chosen.key)?.library.profiles.find((p) => p.name === chosen.name) ?? null : null;
  const currentEntry = chosen ? all.find((e) => e.key === chosen.key) ?? null : null;
  const copy = currentEntry?.origin === 'project' ? project.copies.find((c) => c.name === current?.name) ?? null : null;
  const newer = copy ? newerInLibrary(copy, entries) : null;

  useEffect(() => {
    if (!current) { setDto(null); return; }
    let live = true;
    void query<PropsDto>('profiles.properties', { profile: current }).then((r) => { if (live) setDto(r); });
    return () => { live = false; };
  }, [current]);

  const importTable = async () => {
    const f = await pickFile('Profile table (CSV, XLSX)', ['csv', 'xlsx', 'txt']);
    if (!f) return;
    try {
      const read = await engine.call<TableRead>('doc.query', { name: 'profiles.readTable', args: { data: toBase64(f.bytes) } });
      setTable({ name: f.name, bytes: f.bytes, read });
    } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
  };
  const importIfc = async () => {
    const f = await pickFile('IFC file (a profile library, or any model)', ['ifc']);
    if (!f) return;
    setBusy(true);
    try {
      const r = await engine.call<LibraryJson & { skipped: number; notes: string[]; checks: CheckDto[]; checkCount: number }>('profiles.readIfc', { data: toBase64(f.bytes), name: f.name }, { timeoutMs: LONG_TIMEOUT_MS });
      const { skipped, notes, checks, checkCount, ...library } = r;
      await imported({ library, skipped, notes, checks, checkCount });
    } catch (e) { notify(e instanceof Error ? e.message : String(e)); } finally { setBusy(false); }
  };
  const exportIfc = async () => {
    if (!lib) return;
    try {
      const library = { name: lib.origin === 'project' ? 'Project profiles' : lib.name, material: lib.library.material ?? 'steel', profiles: lib.library.profiles };
      const r = await engine.call<{ name: string; data: string }>('profiles.exportIfc', { library }, { timeoutMs: LONG_TIMEOUT_MS });
      await saveFile(Uint8Array.from(atob(r.data), (c) => c.charCodeAt(0)), `${safeFileName(library.name, 'profiles')}.ifc`);
    } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
  };
  const startOutline = async (profile: ProfileJson) => {
    const dto = await query<PropsDto>('profiles.properties', { profile });
    setOutline({ profile, library: 'My profiles', dto });
  };
  // A profile finished on its board (Draw a profile…, Edit its outline… on the sketch canvas): named and kept here.
  const boardDone = useBoardProfile((s) => s.done);
  useEffect(() => {
    if (!boardDone) return;
    useBoardProfile.setState({ done: null });
    void edited(boardDone.profile, boardDone.library);
  }, [boardDone]); // eslint-disable-line react-hooks/exhaustive-deps
  /** A section drawn: on the shared sketch canvas (with Studio), else in the editor here. */
  const drawNew = () => {
    const start = { name: 'Aluminium 50x100', material: 'aluminium', rings: starter('box', { width: 50, depth: 100, wall: 3 }), library: 'My profiles' };
    if (profilesOnBoard()) void openProfileBoard({ ...start, rings: start.rings.map((r) => r.map(([x, y]): [number, number] => [x / 1000, y / 1000])) });
    else setEditor(start);
  };
  /** The profile chosen, its outline in the editor: kept under its name in this computer's library it came from (else My profiles), the project's copy then marked newer. */
  const editOutline = () => {
    if (!current || !dto) return;
    const library = currentEntry?.origin === 'computer' ? currentEntry.name : 'My profiles';
    // On the canvas its outline as the engine lays it; finished unchanged, the profile as it was.
    if (profilesOnBoard()) void openProfileBoard({ name: current.name, material: current.material ?? 'steel', library, profile: current });
    else setEditor({ name: current.name, material: current.material ?? 'steel', rings: toMm(dto.rings), library });
  };
  const edited = async (profile: ProfileJson, library: string) => {
    const dtoNew = await query<PropsDto>('profiles.properties', { profile });
    setEditor(null);
    setOutline({ profile, library, dto: dtoNew });
  };
  const fromSelection = async () => {
    const ids = useUi.getState().selected;
    if (!ids.length) { notify('Select closed outlines drawn with Drafting first (those inside another are its holes), then come back here.'); return; }
    try { await startOutline(await engine.call<ProfileJson>('doc.query', { name: 'profiles.fromOutline', args: { ids } })); } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
  };
  const fromDxf = async () => {
    const f = await pickFile('A DXF with the closed outline', ['dxf']);
    if (!f) return;
    try { await startOutline(await engine.call<ProfileJson>('doc.query', { name: 'profiles.fromDxf', args: { data: toBase64(f.bytes), name: f.name } })); } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
  };
  const keepOutline = async () => {
    if (!outline) return;
    const old = (await computerLibraries()).find((l) => l.name === outline.library)?.library ?? { name: outline.library, material: outline.profile.material ?? 'steel', profiles: [] };
    await keepOnComputer(withProfile(old, outline.profile));
    setLibKey(`computer:${outline.library}`);
    setChosen({ key: `computer:${outline.library}`, name: outline.profile.name });
    setOutline(null);
  };
  const addFolder = async () => {
    const path = isDesktop() ? await pickFolder(null) : (await promptText('The folder (full path):'))?.trim() || null;
    if (path && !folders.some((f) => f.path === path)) setSharedFolders([...folders, { path, writable: false }]);
  };
  const saveToFolder = async (path: string) => {
    if (!lib) return;
    try {
      const file = await writeToFolder(path, { ...lib.library, profiles: lib.library.profiles.map((p) => { const c = { ...p }; delete c.summary; return c; }) });
      notify(`Saved: ${file}`);
    } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
  };
  const drawOutline = async () => {
    if (!dto) return;
    const u = useUi.getState();
    const viewId = u.view === 'plan' ? u.planViewId ?? (activeStorey() ? `plan:${activeStorey()!.id}` : null) : u.drawingViewId;
    if (!viewId) { notify('Open a plan, a section or a sketch plane first: the outline is drawn there.'); return; }
    const r = await execute('drafting.draw', { viewId, shapes: dto.rings.map((pts) => ({ type: 'polyline', pts, closed: true })) }) as { ids?: string[] } | null;
    if (r?.ids?.length) { useUi.setState({ selection: r.ids[0], selected: r.ids, dialog: null }); notify('Its outline is drawn at the view\'s origin: Studio can extrude or sweep it.'); }
  };
  const imported = async (r: ImportReport) => {
    await keepOnComputer(r.library);
    setTable(null);
    setReport(r);
    setLibKey(`computer:${r.library.name}`);
    notify(`Profile library imported: ${r.library.profiles.length} profile(s), ${r.skipped} row(s) left out.`);
  };
  const copyIntoProject = async () => {
    if (!current || !currentEntry) return;
    const r = await execute('profiles.use', { profile: current, library: currentEntry.origin === 'project' ? copy?.library ?? null : currentEntry.name }) as { differs?: boolean } | null;
    if (r?.differs) notify('The project already has this profile from that library, as it was then: Update brings the library\'s.');
    else if (r) notify(`${current.name} is in the project: its types can be made of it.`);
  };
  /** Its usage flags set: a project's copy by the engine (one undo step), a library on this computer kept again; the others are read only. */
  const usesEditable = !!current && (copy != null || currentEntry?.origin === 'computer');
  const setUses = async (uses: string[]) => {
    if (!current || !currentEntry) return;
    if (copy) { await execute('profiles.setUses', { id: copy.id, uses }); return; }
    if (currentEntry.origin === 'computer') {
      const profile = { ...current, uses } as ProfileJson;
      if (!uses.length) delete profile.uses;
      delete profile.summary;
      await keepOnComputer(withProfile(currentEntry.library, profile));
    }
  };
  const exportCsv = async () => {
    if (!lib) return;
    const csv = await query<string>('profiles.csv', { profiles: lib.library.profiles });
    if (csv != null) await saveFile(new TextEncoder().encode('﻿' + csv), `${safeFileName(lib.name, 'profiles')}.csv`, 'text/csv');
  };
  const update = async () => {
    if (!copy || !newer) return;
    setBusy(true);
    const r = await execute('profiles.update', { id: copy.id, profile: newer.profile }) as { types?: number } | null;
    setBusy(false);
    if (r) notify(`${copy.name} updated from ${newer.entry.name}: ${r.types ?? 0} type(s) follow it.`);
  };

  const groups = ['builtin', 'computer', 'folder', 'project'].map((o) => ({ origin: o, items: all.filter((e) => e.origin === o) }));
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide profile-libraries" role="dialog" aria-label="Profile manager" data-dialog="profile-libraries" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title"><Library size={14} /> Profile manager</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <ProfileManagerTabs current="profileLibraries" />
          {editor ? (
            <ProfileEditor start={editor} onCancel={() => setEditor(null)} onDone={(p, l) => void edited(p, l)} />
          ) : table ? (
            <>
              <h4 className="eyebrow" data-no-i18n>{table.name}</h4>
              <TableImport file={table} read={table.read} onDone={(r) => void imported(r)} onCancel={() => setTable(null)} />
            </>
          ) : (
            <div className="profile-libraries-grid">
              <nav className="profile-libraries-list" data-testid="profile-libraries">
                <ul className="plain-list">
                  <li className={`tree-item${favouritesView ? ' selected' : ''}`} onClick={() => { setLibKey('favourites'); setFamily(''); }} data-library="favourites">
                    <span>Favourites</span><span className="muted small" data-no-i18n>{` ${favourites.length}`}</span>
                  </li>
                </ul>
                {groups.map((g) => (
                  <div key={g.origin}>
                    <p className="eyebrow">{ORIGIN_LABELS[g.origin]}</p>
                    {g.items.length === 0 && <p className="muted small">{g.origin === 'computer' ? 'Libraries you import are kept here, for any project.' : g.origin === 'folder' ? 'None.' : 'No profile yet.'}</p>}
                    <ul className="plain-list">
                      {g.items.map((e) => (
                        <li key={e.key} className={`tree-item${!favouritesView && e.key === lib?.key ? ' selected' : ''}`} onClick={() => { setLibKey(e.key); setFamily(''); }} data-library={e.name}>
                          {e.origin === 'project' ? <span>{e.name}</span> : <span data-no-i18n>{e.name}</span>}<span className="muted small" data-no-i18n>{` ${e.library.profiles.length}`}</span>
                          {e.origin !== 'project' && standardsOf([e]).some((g) => g !== e.name) && <span className="muted small" data-no-i18n>{` · ${standardsOf([e]).join(', ')}`}</span>}
                          {e.origin === 'computer' && <button type="button" className="icon mini" title="Forget it on this computer (the projects keep their copies)" aria-label="Forget it on this computer (the projects keep their copies)" onClick={(ev) => { ev.stopPropagation(); void forgetOnComputer(e.name); }}><Trash2 size={11} /></button>}
                        </li>
                      ))}
                    </ul>
                  </div>
                ))}
                <div className="row wrap">
                  <button type="button" className="btn" onClick={() => void importTable()} data-testid="profile-import-table"><FileUp size={14} />Table…</button>
                  <button type="button" className="btn" disabled={busy} onClick={() => void importIfc()} data-testid="profile-import-ifc" title="An IFC file: a profile library, or any model (the profiles its elements use)"><FileUp size={14} />IFC…</button>
                  <button type="button" className="btn" onClick={() => void fromDxf()} data-testid="profile-import-dxf" title="A DXF's closed outlines as one profile: the biggest its outside, those inside it its holes"><FileUp size={14} />DXF…</button>
                  <button type="button" className="btn" onClick={drawNew} data-testid="profile-draw-new" title="Draw a section: its outside and its chambers, with their sizes in millimetres (aluminium profiles for curtain wall members)"><PenLine size={14} />Draw a profile…</button>
                  <button type="button" className="btn" onClick={() => void fromSelection()} data-testid="profile-from-selection" title="The closed outlines selected in a view (Drafting) as one profile: those inside another are its holes"><PenLine size={14} />From the selection</button>
                </div>
                {!engineInBrowser && <div className="profile-folders" data-testid="profile-folders">
                  <p className="eyebrow">Folders</p>
                  <ul className="plain-list small">
                    {folders.map((f) => (
                      <li key={f.path} className="row">
                        <span className="grow" title={f.path} data-no-i18n>{f.path.split(/[\\/]/).pop()}</span>
                        <label className="check" title="Lapin may save libraries there"><input type="checkbox" checked={f.writable} onChange={(e) => setSharedFolders(folders.map((x) => (x.path === f.path ? { ...x, writable: e.target.checked } : x)))} />writable</label>
                        {f.writable && lib && lib.origin !== 'project' && lib.origin !== 'builtin' && lib.folder !== f.path && <button type="button" className="icon mini" title="Save the library chosen into this folder" aria-label="Save the library chosen into this folder" onClick={() => void saveToFolder(f.path)} data-testid="profile-save-folder"><Save size={11} /></button>}
                        <button type="button" className="icon mini" title="Stop reading this folder (its files stay)" aria-label="Stop reading this folder (its files stay)" onClick={() => setSharedFolders(folders.filter((x) => x.path !== f.path))}><Trash2 size={11} /></button>
                      </li>
                    ))}
                  </ul>
                  <button type="button" className="btn" onClick={() => void addFolder()} data-testid="profile-add-folder" title="A local, network or synced folder of .lapinprofiles files, shared by the firm"><FolderPlus size={14} />Add a folder…</button>
                </div>}
                <div className="profile-project-standards">
                  <p className="eyebrow">Standards in this project</p>
                  <StandardChecks all={allStandards} value={project.standards ?? null} testId="profile-project-standards"
                    onChange={(v) => void execute('profiles.setStandards', { standards: v })} />
                  <p className="muted small">What its pickers offer; it keeps only the profiles its types use. Preferences → Profiles chooses them for new projects.</p>
                </div>
                {loading && <p className="muted small">Reading the libraries…</p>}
                {problems.map((p, i) => <p key={i} className="error-text small" data-no-i18n>{p}</p>)}
              </nav>
              <section className="profile-libraries-profiles">
                <div className="row">
                  <Search size={13} />
                  <input type="search" value={text} onChange={(e) => setText(e.target.value)} placeholder="Search every library" data-testid="profile-search" className="grow" />
                </div>
                <div className="row">
                  <select value={kind} onChange={(e) => setKind(e.target.value)} title="Kind">
                    <option value="">Every kind</option>
                    {KINDS.map((k) => <option key={k} value={k}>{KIND_LABELS[k]}</option>)}
                  </select>
                  <select value={material} onChange={(e) => setMaterial(e.target.value)} title="Material family" data-testid="profile-material">
                    <option value="">Every material</option>
                    {MATERIALS.map((m) => <option key={m} value={m}>{MATERIAL_LABELS[m]}</option>)}
                  </select>
                  {cats.length > 1 && <select value={category ?? '*'} onChange={(e) => setCategory(e.target.value === '*' ? null : e.target.value)} title="Category" data-testid="profile-category">
                    <option value="*">Every category</option>
                    {cats.map((c) => c.category ? <option key={c.category} value={c.category} data-no-i18n>{`${c.category} (${c.count})`}</option> : <option key="" value="">(no category)</option>)}
                  </select>}
                  {!text.trim() && !favouritesView && <select value={family} onChange={(e) => setFamily(e.target.value)} title="Family" data-testid="profile-family">
                    <option value="">Every family</option>
                    {fams.map((f) => <option key={f.family} value={f.family} data-no-i18n>{`${f.family || '—'} (${f.count})`}</option>)}
                  </select>}
                </div>
                {lib?.origin === 'computer' && (
                  <label className="row small" title="The standard the pickers show its profiles under; empty: each profile's own, else the library's name">
                    <span>Shown under</span>
                    <input key={lib.key} list="profile-standard-names" defaultValue={lib.library.standard ?? ''} placeholder={standardsOf([lib]).join(', ')} data-testid="profile-library-standard" data-no-i18n
                      onBlur={(e) => { const v = e.target.value.trim() || null; if (v !== (lib.library.standard ?? null)) void keepOnComputer({ ...lib.library, standard: v }); }} />
                    <datalist id="profile-standard-names">{standardsOf(entries).map((g) => <option key={g} value={g} />)}</datalist>
                  </label>
                )}
                <ul className="plain-list profile-list" data-testid="profile-list">
                  {listed.map(({ entry, profile, head }) => {
                    if (head != null) return <li key={`#${head}`} className="profile-group-head" data-group={head || 'project'}>{head ? <span data-no-i18n>{head}</span> : <span>In the project</span>}</li>;
                    const pc = entry.origin === 'project' ? project.copies.find((c) => c.name === profile.name) : null;
                    const isNewer = pc ? newerInLibrary(pc, entries) != null : false;
                    return (
                      <li key={`${entry.key}/${profile.name}`} className={`tree-item${chosen?.key === entry.key && chosen.name === profile.name ? ' selected' : ''}`} onClick={() => setChosen({ key: entry.key, name: profile.name })} data-profile={profile.name}>
                        <span data-no-i18n>{profile.name}</span>
                        <span className="muted small" data-no-i18n>{[profile.family, massOf(profile) != null ? `${massOf(profile)!.toFixed(1)} kg/m` : null, text.trim() ? entry.name : null].filter(Boolean).join(' · ')}</span>
                        {(profile.summary?.checks ?? 0) > 0 && <span className="tag warn" title="Some of the file's values differ from Lapin's">check</span>}
                        {isNewer && <span className="tag" title="Its library has another version of it">newer in library</span>}
                        {isFavourite(entry, profile) && <span className="muted small" aria-label="Favourite" data-no-i18n>★</span>}
                      </li>
                    );
                  })}
                  {found.length === 0 && <li className="muted small">No profile.</li>}
                </ul>
                <div className="row wrap">
                  {lib && !favouritesView && lib.library.profiles.length > 0 && <>
                    <button type="button" className="btn" onClick={() => void exportCsv()} title="The library as a CSV Lapin reads back"><Download size={14} />CSV</button>
                    <button type="button" className="btn" onClick={() => void exportIfc()} data-testid="profile-export-ifc" title="The library as an IFC4 profile library file, for other programs"><Download size={14} />IFC</button>
                  </>}
                </div>
              </section>
              <section className="profile-libraries-detail" data-testid="profile-detail">
                {!current ? <p className="muted">Choose a profile to see it drawn with its properties.</p> : (
                  <>
                    <div className="row"><h4 className="eyebrow grow" data-no-i18n>{current.name}</h4>{currentEntry && <FavouriteStar on={isFavourite(currentEntry, current)} onToggle={() => toggleFavourite(currentEntry, current)} />}</div>
                    <p className="muted small">
                      <span>{KIND_LABELS[current.kind] ?? current.kind}</span>
                      {current.family && <span data-no-i18n>{` · ${current.family}`}</span>}
                      {current.standard && <span data-no-i18n>{` · ${current.standard}`}</span>}
                      {' · '}<span>{MATERIAL_LABELS[current.material ?? 'steel'] ?? current.material}</span>
                      {copy?.library && <><span className="muted"> · from </span><span data-no-i18n>{copy.library}</span></>}
                    </p>
                    <div className="row wrap">
                      {currentEntry?.origin !== 'project' && <button type="button" className="btn primary" onClick={() => void copyIntoProject()} data-testid="profile-use"><BookMarked size={14} />Copy into the project</button>}
                      {dto && <button type="button" className="btn" onClick={editOutline} data-testid="profile-edit-outline" title="Its outline in the section editor, to change its points and sizes; kept, the project's copy is marked newer and Update brings it to every member made of it"><PenLine size={14} />Edit its outline…</button>}
                      {dto && <button type="button" className="btn" onClick={() => void drawOutline()} data-testid="profile-draw" title="Its outline as closed polylines in the view in front, for Studio to extrude or sweep"><PenLine size={14} />Draw its outline</button>}
                      {copy && newer && <button type="button" className="btn primary" disabled={busy} onClick={() => void update()} data-testid="profile-update" title={`From ${newer.entry.name}`}><RefreshCw size={14} />Update from the library</button>}
                      {copy && <button type="button" className="btn" disabled={copy.types.length > 0} title={copy.types.length ? 'Its types use it: change their profile first' : 'Take it out of the project'} onClick={() => void execute('profiles.remove', { id: copy.id }).then(() => setChosen(null))}><Trash2 size={14} />Remove</button>}
                    </div>
                    <p className="eyebrow" title="What it is for: the pickers for these uses list it first. A filter, not a rule: Show all in a picker offers any profile.">Uses</p>
                    <UsesChips value={current.uses} onChange={usesEditable ? (u) => void setUses(u) : undefined} testId="profile-uses" />
                    {!usesEditable && <p className="muted small">Copy it into the project, or keep its library on this computer, to flag its uses.</p>}
                    {copy && <p className="muted small"><span>Types made of it:</span> <span data-no-i18n>{copy.types.length}</span></p>}
                    {dto && <SectionView profile={current} rings={dto.rings} centroid={dto.values.cx && dto.values.cy ? [dto.values.cx.computed ?? 0, dto.values.cy.computed ?? 0] : null} />}
                    {dto?.problem && <p className="error-text small" data-no-i18n>{dto.problem}</p>}
                    {dto && <PropsTable dto={dto} />}
                    {dto && dto.checks.length > 0 && <p className="muted small">The file's values marked differ from Lapin's by more than 2 % (area, mass), 3 % (inertias, moduli) or 10 % (It, Iw): check them, or the column's unit.</p>}
                  </>
                )}
              </section>
            </div>
          )}
          {outline && (
            <div className="profile-report" data-testid="profile-outline">
              <div className="row wrap" style={{ alignItems: 'flex-start' }}>
                {outline.dto && <SectionView profile={outline.profile} rings={outline.dto.rings} size={160} />}
                <div className="grow">
                  <label className="field-line"><span className="eyebrow">Name</span><input value={outline.profile.name} data-testid="profile-outline-name" onChange={(e) => setOutline({ ...outline, profile: { ...outline.profile, name: e.target.value } })} /></label>
                  <label className="field-line"><span className="eyebrow">Material</span><select value={outline.profile.material ?? 'steel'} onChange={(e) => setOutline({ ...outline, profile: { ...outline.profile, material: e.target.value } })}>{MATERIALS.map((m) => <option key={m} value={m}>{MATERIAL_LABELS[m]}</option>)}</select></label>
                  <label className="field-line"><span className="eyebrow">Library</span><input value={outline.library} onChange={(e) => setOutline({ ...outline, library: e.target.value })} /></label>
                  {outline.dto && <PropsTable dto={outline.dto} />}
                  <div className="row"><span className="grow" /><button type="button" className="btn" onClick={() => setOutline(null)}>Back</button><button type="button" className="btn primary" disabled={!outline.profile.name.trim() || !outline.library.trim()} onClick={() => void keepOutline()} data-testid="profile-outline-keep">Keep on this computer</button></div>
                </div>
              </div>
            </div>
          )}
          {report && !table && (
            <div className="profile-report" data-testid="profile-report">
              <p className="small"><span data-no-i18n>{report.library.name}</span>: <span data-no-i18n>{report.library.profiles.length}</span> <span>profile(s)</span>, <span data-no-i18n>{report.skipped}</span> <span>row(s) left out</span>, <span data-no-i18n>{report.checkCount}</span> <span>value(s) to check</span>.</p>
              {report.notes.map((n, i) => <p key={i} className="muted small" data-no-i18n>{n}</p>)}
              {report.checks.length > 0 && (
                <ul className="plain-list small check-list">
                  {report.checks.slice(0, 30).map((c, i) => (
                    <li key={i} data-no-i18n>{`${c.profile} · ${c.key}: ${(c.difference * 100).toFixed(1)} %${c.unit ? ` (${c.unit})` : ''}`}</li>
                  ))}
                </ul>
              )}
              <button type="button" className="btn" onClick={() => setReport(null)}>Close</button>
            </div>
          )}
        </div>
        <footer className="dialog-foot"><span className="muted small">Lapin ships a small EN set; import your own libraries (tables, IFC) for the rest.</span><span className="grow" /><button type="button" className="btn" onClick={close}>Close</button></footer>
      </div>
    </div>
  );
}
