/**
 * File → Preferences… (Ctrl+,; decision 445): the user's own settings, kept on this computer for every project and
 * applied at once. General: the theme (light, dark, as the system is) and the language. Grid and snaps: the 2D
 * grid adaptive or fixed (its step and every how many lines a heavier one), snapping to it, each object snap on or
 * off, polar tracking's angle, where temporary dimensions measure from (decision 733). Coordinates: what the status line reads at the cursor, the project's points shown in
 * plans and 3D, the UCS. Display: the switches of View → Graphics and the 3D view's navigation, in one place.
 * Profiles: the profile standards a new project offers and those the pickers show (decision 457). General also chooses the
 * project template File → New starts from (decision 470), and Developer extras (decision 489: the Script panel). Python: the
 * Python the Script panel runs, picked among those found on this computer (conda environments too), and the editor.
 */

import { macDesktop } from './nativeMenuState';
import { setKeymap, useKeymap } from '../app/shortcuts';
import { SpaceNavPrefs } from './SpaceNavPrefs';
import { useEffect, useState } from 'react';
import { FolderPlus, Trash2, X } from 'lucide-react';
import { useUi } from '../app/store';
import { resetQuadUse } from './quadStore';
import { NAV_STYLES, NAV_STYLE_IDS, type NavStyleId } from '../app/navStyle';
import { NUDGE_STEPS } from '../app/nudge';
import { MaterialStandardChoice } from './MaterialStandardChoice';
import type { ReviewMode } from '../viewport/impactReview';
import { ORBIT_SPEEDS, AUTOSAVE_MINUTES, UNDO_STEPS, UNDO_MEMORY_MAX, undoMemoryOf, FLOW_EXTRAS, POLAR_STEPS, SNAP_MODES, resolveTheme, setPrefs, turnOffFlowExtras, turnOnFlowExtras, usePrefs, type CoordSystem, type FlowExtra, type ThemeChoice, type ViewportTheme } from '../app/prefs';
import { GIZMO_MODES, setDisplay, setGizmoMode, useDisplay, type Display } from '../app/display';
import { EDIT_COLOUR, EDIT_WIDTH, EDIT_WIDTHS, themeAccent3D, setHighlight, useHighlight } from '../app/highlight';
import { ELEVATION_SHOWS, setElevationShow, useElevationReadout, type ElevationShow } from '../viewport/elevationReadout';
import { ColourField, PaletteManager } from './ColourField';
import { CATEGORIES, CATEGORY_LABELS, DEFAULT_PALETTE } from '../viewport/diagram';
import { resetDiagramColours, setDiagramColours, useDiagramSettings } from '../viewport/diagramProject';
import { setLocationShown, setUcs, surveyPoint, ucsOf, useLocation } from '../app/location';
import { LANGUAGES, setLang, useLang } from '../i18n';
import { LengthField, NumberField } from './cells';
import { SAVED_IN_PROJECT } from './settingsScope';
import { PAGES, pageOf, searchPrefs, type Page } from './prefsIndex';
import { translate } from '../i18n';
import { COORD_LABELS, SNAP_LABELS } from './CursorCoords';
import { formatLength } from '../engine/unitsStore';
import { startCommand } from '../viewport/cad/session';
import { useProfileLibraries } from '../modules/core/profileLibraries/store';
import { standardsOf } from '../modules/core/profileLibraries/model';
import { StandardChecks } from '../modules/core/profileLibraries/StandardChecks';
import { refreshTemplates, useTemplates } from '../engine/templates';
import { engineInBrowser } from '../engine/session';
import { DEFAULT_RELAY } from '../engine/share';
import { isDesktop } from '../engine/files';
import { pickFolder } from '../modules/core/cde/cde';
import { TempDimSettings } from '../viewport/TempDimSettings';
import { SnapMarkerSettings } from './SnapMarkerSettings';
import { firmFoldersAvailable, prefsStart, setFirmFolders, useFirmFiles } from '../modules/core/firmFolders';
import { chosenRow, loadPythons, shortPath, sourceLabel, usePythons } from '../app/pythons';
import { DialogFooter } from './Dialog';

const MOUSE_TOGGLES: Partial<Record<keyof Display, string>> = { zoomToCursor: 'zoom-cursor', orbitSelection: 'orbit-selection', dragMove3d: 'drag-move', drillSelect: 'drill', sketchupKeys: 'sketchup-keys' };
const DRAWING_TOGGLES: Partial<Record<keyof Display, string>> = { grid: 'grid-show', thinLines: 'thin-lines', drafts3d: 'drafts-3d', dxf3d: 'dxf-3d' };

/** File → Share session…'s settings (decision 1115): a relay of one's own, and the port a session on the local network tries first. */
function SharingPage() {
  const p = usePrefs();
  const [relay, setRelay] = useState(p.shareRelay ?? '');
  const valid = !relay.trim() || /^wss?:\/\/\S+$/i.test(relay.trim());
  return (
    <>
      <h4 data-pref="relay">Your own relay</h4>
      <p className="muted small">File → Share session… through a relay goes through Lapin's by default. A firm can run its own (Lapin.Relay, on any server with an address the others reach) and set it here: guests then join through it, with the same code and the same end-to-end encryption. Empty: Lapin's relay (or the one named by the LAPIN_RELAY environment variable, when set).</p>
      <label className="row small"><input type="text" size={40} value={relay} placeholder={DEFAULT_RELAY} data-field="prefs-share-relay" data-no-i18n
        onChange={(e) => setRelay(e.target.value)} onBlur={() => { if (valid) setPrefs({ shareRelay: relay.trim() || null }); }} /></label>
      {!valid && <p className="error-text">A relay's address starts with wss:// (or ws:// on a local network), for example wss://relay.example.com/relay.</p>}
      <h4 data-pref="lan">On this local network</h4>
      <dl className="fields">
        <dt>Port</dt><dd><NumberField value={p.shareLanPort} min={1024} max={65535} testId="prefs-share-port" onCommit={(v) => { if (v != null && Number.isInteger(v) && v >= 1024 && v <= 65535) setPrefs({ shareLanPort: v }); }} /></dd>
      </dl>
      <p className="muted small">The port File → Share session… → On this local network tries first; when another program has it, the next free one. It is open only while you share.</p>
    </>
  );
}

/** What each Flow extra is (docs/plan-ux-game-like.md); the Flow preset turns them all on. */
const FLOW_EXTRA_LABELS: Record<FlowExtra, string> = {
  viewCube: 'ViewCube in the 3D view',
  selectionToolbar: 'Selection toolbar over the view',
  healthRadar: 'Model health in the status line',
  microTips: 'A shortcut tip after the same ribbon tool is clicked three times',
  quickWalkSplit: 'Walk and Plan + 3D buttons before the view tabs',
  keycapHints: 'Keys shown as keycaps in the tool hint',
  ghostPreview: 'Volume preview while placing in 3D',
  xrayPeek: 'Hold X in 3D to look through in X-ray',
  scrubFields: 'Drag a field’s unit to change its value',
  roleCards: 'Role cards on the start screen',
  precisionTools: 'Precision tools: 3D cursor pill, equal-spacing magnets, animated tool tips, right-click + WASD flight',
};

/** Preferences → General → Flow extras: each on by default, switched here or all at once on the start screen; tactile sounds and the role's quick tools on their own. */
function FlowExtras() {
  const p = usePrefs();
  return <>
    <h4 data-pref="flow">Flow extras</h4>
    <p className="muted small">On by default. The start screen's Flow extras switch turns them all off or on; each can be switched here.</p>
    {FLOW_EXTRAS.map((k) => (
      <label className="row small" key={k}><input type="checkbox" data-field={`prefs-${k}`} checked={p[k]} onChange={(e) => setPrefs({ [k]: e.target.checked })} /> {FLOW_EXTRA_LABELS[k]}</label>
    ))}
    <p className="row small"><button type="button" className="btn" data-field="prefs-flow-all" onClick={turnOnFlowExtras}>Turn all on</button>
      <button type="button" className="btn" onClick={turnOffFlowExtras}>Turn all off</button></p>
    <label className="row small" data-pref="role-hotbars"><input type="checkbox" data-field="prefs-roleHotbars" checked={p.roleHotbars} onChange={(e) => setPrefs({ roleHotbars: e.target.checked })} /> Quick tools chosen for the workspace</label>
    <p className="muted small">The 1–9 quick tools a workspace starts with (Architecture, Structure, MEP, Site, Drafting); on when a role card is picked. Off: the quick tools as before. Tools you put in the slots stay.</p>
    <label className="row small" data-pref="sounds"><input type="checkbox" data-field="prefs-tactile-sounds" checked={p.tactileSounds} onChange={(e) => setPrefs({ tactileSounds: e.target.checked })} /> Tactile feedback sounds (snap, place, undo)</label>
  </>;
}

/** The profile standards (decision 457): those a new project offers, those the pickers show. */
function ProfilesPage() {
  const p = usePrefs();
  const { entries, loading } = useProfileLibraries();
  const all = standardsOf(entries);
  if (loading) return <p className="muted small">Reading the libraries…</p>;
  return <>
    <h4 data-pref="new-standards">Standards a new project offers</h4>
    <StandardChecks all={all} value={p.newProjectProfileStandards} testId="prefs-new-project-standards" onChange={(v) => setPrefs({ newProjectProfileStandards: v })} />
    <p className="muted small">A project keeps only the profiles its types use, never a whole library: these are what its pickers offer. Manage → Profile libraries changes them for the project open.</p>
    <h4>Shown in the pickers</h4>
    <StandardChecks all={all} value={all.filter((g) => !p.profileStandardsHidden.includes(g))} testId="prefs-shown-standards"
      onChange={(v) => setPrefs({ profileStandardsHidden: v ? all.filter((g) => !v.includes(g)) : [] })} />
    <p className="muted small">The chips at the top of a picker's list do the same.</p>
  </>;
}
/** The firm's folders for every library (docs/plan-user-extensibility.md §4.2). */
function LibrariesPage() {
  const { files, problems, folders, loading } = useFirmFiles([]);
  const add = async () => {
    const path = isDesktop() ? await pickFolder(null) : null;
    if (path && !folders.some((f) => f.path === path)) setFirmFolders([...folders, { path, writable: false }]);
  };
  if (!firmFoldersAvailable()) return <p className="muted small" data-testid="prefs-firm-browser">Firm folders are in the desktop app: the browser keeps libraries on this computer only.</p>;
  return <>
    <h4 data-pref="firm-folders">Firm folders</h4>
    <p className="muted small">Folders of library files shared by the firm (local, on the network or synced): symbols, types, line types, standards, rule packs, bar shapes, parameters, hatches, price lists, profiles and families. Every library dialog and the Catalog list what they hold; „Save to firm folder…” writes into the ones marked writable.</p>
    {folders.length === 0 && <p className="muted small">None yet.</p>}
    <ul className="plain-list firm-folders" data-testid="prefs-firm-folders">
      {folders.map((f) => (
        <li key={f.path} className="row small">
          <span className="grow" data-no-i18n title={f.path}>{f.path}</span>
          <span className="muted small" data-no-i18n>{loading ? '…' : files.filter((x) => x.folder === f.path).length}</span>
          <label className="check" title="Lapin may save library files there"><input type="checkbox" checked={f.writable} onChange={(e) => setFirmFolders(folders.map((x) => (x.path === f.path ? { ...x, writable: e.target.checked } : x)))} data-field="prefs-firm-writable" />writable</label>
          <button type="button" className="icon mini" title="Stop reading this folder (its files stay)" aria-label="Stop reading this folder (its files stay)" onClick={() => setFirmFolders(folders.filter((x) => x.path !== f.path))}><Trash2 size={11} /></button>
        </li>
      ))}
    </ul>
    <p className="row small"><button type="button" className="btn" onClick={() => void add()} data-field="prefs-firm-add"><FolderPlus size={14} />Add a folder…</button></p>
    {problems.length > 0 && <p className="muted small" data-no-i18n>{problems.join(' ')}</p>}
  </>;
}
/** A Python chosen: kept, and the Script panel's Python started again with it when one is idle. */
function choosePython(path: string | null) {
  if ((usePrefs.getState().pythonPath ?? null) === path) return;
  setPrefs({ pythonPath: path });
  if (usePrefs.getState().developerExtras) void import('../modules/scripting/store').then((m) => m.pythonChanged());
}

/**
 * Preferences → Python: the Python the Script panel runs, picked among those on this computer (the host's list: the usual
 * places, conda's, mamba's and micromamba's environments, pyenv's, virtual environments, those used before), or another
 * by its path; and the external editor.
 */
function PythonPage() {
  const p = usePrefs();
  const { list, loading, error } = usePythons();
  useEffect(() => { if (!engineInBrowser && usePythons.getState().list === null && !usePythons.getState().loading) void loadPythons(); }, []);
  if (engineInBrowser) return <p className="muted small">Python runs in the desktop app.</p>;
  const rows = list ?? [];
  const chosen = chosenRow(rows, p.pythonPath);
  const other = !!p.pythonPath && !chosen;
  return <>
    <h4 data-pref="python">Python</h4>
    <p className="muted small">Your own Python, 3.11 or newer, with the packages you installed in it (topologicpy, numpy…): Lapin installs none. Each is asked only its version.</p>
    <div className="pref-radios python-list" role="radiogroup" aria-label="Python" data-testid="prefs-pythons">
      <label className="row small"><input type="radio" name="python" checked={!p.pythonPath} onChange={() => choosePython(null)} data-python="" /> Found automatically</label>
      {rows.map((r) => (
        <label key={r.executable} className={`row small python-row${r.usable ? '' : ' muted'}`} title={r.executable}>
          <input type="radio" name="python" disabled={!r.usable} checked={chosen?.executable === r.executable} onChange={() => choosePython(r.path)} data-python={r.path} />
          <b data-no-i18n>{r.version}</b>
          {r.source === 'used before' ? <span className="muted">used before</span> : <span className="muted" data-no-i18n>{sourceLabel(r)}</span>}
          <span className="grow python-path" data-no-i18n>{shortPath(r.path)}</span>
          {!r.usable && <span className="muted">too old</span>}
        </label>
      ))}
      <label className="row small"><input type="radio" name="python" checked={other} onChange={() => document.querySelector<HTMLInputElement>('[data-field=prefs-python-path]')?.focus()} /> Other
        <input type="text" className="grow" data-field="prefs-python-path" key={other ? p.pythonPath ?? '' : ''} defaultValue={other ? p.pythonPath ?? '' : ''} placeholder="A path or a command" spellCheck={false}
          onBlur={(e) => { const v = e.target.value.trim(); if (v || other) choosePython(v || null); }} /></label>
    </div>
    <p className="row small">
      <button type="button" className="btn" data-field="prefs-python-refresh" disabled={loading} onClick={() => void loadPythons(true)}>Look again</button>
      {loading && <span className="muted">Looking for Pythons…</span>}
      {error && <span className="error-text" data-no-i18n>{error}</span>}
      {list !== null && !loading && rows.length === 0 && <span className="muted">No Python was found on this computer: install Python 3.11 or newer from python.org, or name one under Other.</span>}
    </p>
    <p className="muted small">Found: python3 and python, python.org's, Homebrew's, conda's, mamba's and micromamba's environments (miniconda3, anaconda3, miniforge3, micromamba), pyenv's versions, virtual environments in ~/.virtualenvs and Poetry's, and the Pythons used before. A virtual environment elsewhere: its python under Other; once used, it is listed.</p>
    <h4 data-pref="editor">External editor</h4>
    <dl className="fields">
      <dt>Editor</dt><dd><input type="text" data-field="prefs-external-editor" defaultValue={p.externalEditor ?? ''} placeholder="The system's text editor" spellCheck={false}
        onBlur={(e) => setPrefs({ externalEditor: e.target.value.trim() || null })} /></dd>
    </dl>
    <p className="muted small">A command such as code; empty, the system's text editor.</p>
  </>;
}

const VIEWPORT_CHOICES: { id: ViewportTheme; label: string }[] = [{ id: 'same', label: 'Same as the panels' }, { id: 'paper', label: 'Paper (light)' }, { id: 'graphite', label: 'Graphite (dark)' }];
const THEMES: { id: ThemeChoice; label: string }[] = [{ id: 'paper', label: 'Light theme' }, { id: 'graphite', label: 'Dark theme' }, { id: 'classic', label: 'Classic theme' }, { id: 'contrast', label: 'High contrast theme' }, { id: 'system', label: 'As the system' }];
const DISPLAY: { key: keyof Display; label: string }[] = [
  { key: 'grid', label: 'Grid in plans and 3D (F7)' },
  { key: 'thinLines', label: 'Thin lines (TL)' },
  { key: 'drafts3d', label: 'Drafts in 3D' },
  { key: 'dxf3d', label: 'DXF in 3D' },
  { key: 'zoomToCursor', label: 'The wheel zooms to the cursor in 3D' },
  { key: 'orbitSelection', label: 'Orbit round the selection in 3D' },
  { key: 'dragMove3d', label: 'Hold a selected element for a moment, then drag it to move it in 3D' },
  { key: 'drillSelect', label: 'Clicks drill into assemblies' },
  { key: 'sketchupKeys', label: 'SketchUp’s one-letter keys in 3D' },
];

function Radio<T extends string | number>({ name, value, options, onChange }: { name: string; value: T; options: { id: T; label: string; disabled?: boolean }[]; onChange: (v: T) => void }) {
  return (
    <div className="pref-radios" role="radiogroup" aria-label={name}>
      {options.map((o) => (
        <label key={String(o.id)} className={`row small${o.disabled ? ' muted' : ''}`}>
          <input type="radio" name={name} checked={value === o.id} disabled={o.disabled} onChange={() => onChange(o.id)} /> {o.label}
        </label>
      ))}
    </div>
  );
}

export function PreferencesDialog() {
  // The page a link asked for (prefsStart), read as the dialog opens and forgotten after: not in the initializer, which React may run twice.
  const [page, setPage] = useState<Page>(() => pageOf(prefsStart.page) ?? 'general');
  const [query, setQuery] = useState('');
  const [aim, setAim] = useState<string | null>(null);
  const langNow = useLang((s) => s.lang);
  const hits = searchPrefs(query, (t) => translate(t, langNow) ?? t);
  const goTo = (e: { id: string; page: Page }) => { setPage(e.page); setQuery(''); setAim(e.id); };
  // A search result chosen: its place comes into view and is lit for a moment.
  useEffect(() => {
    if (!aim) return;
    const t = window.setTimeout(() => {
      const el = document.querySelector<HTMLElement>(`.prefs-page [data-pref="${aim}"]`);
      el?.scrollIntoView({ block: 'center' });
      el?.classList.add('pref-hit');
      window.setTimeout(() => el?.classList.remove('pref-hit'), 1800);
      setAim(null);
    }, 30);
    return () => window.clearTimeout(t);
  }, [aim, page]);
  useEffect(() => { prefsStart.page = null; }, []);
  const p = usePrefs();
  const display = useDisplay();
  const hl = useHighlight();
  const elevShow = useElevationReadout((s) => s.show);
  const diagram = useDiagramSettings();
  const lang = useLang((s) => s.lang);
  const loc = useLocation((s) => s.loc);
  const ucs = ucsOf(loc);
  const saved = useTemplates((s) => s.list);
  const keys = useKeymap();
  useEffect(() => { void refreshTemplates(); }, []);
  const close = () => useUi.setState({ dialog: null });
  const theme = (choice: ThemeChoice) => { setPrefs({ theme: choice }); useUi.setState({ theme: resolveTheme(choice) }); };
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Preferences" onMouseDown={(e) => { if (e.target === e.currentTarget) close(); }}>
      <div data-enter="own" className="dialog prefs-dialog" data-testid="preferences">
        <header className="dialog-head">
          <span className="panel-title">Preferences</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body prefs-body">
          <nav className="prefs-nav" aria-label="Pages">
            <input type="search" className="prefs-search" data-field="prefs-search" aria-label="Search preferences" placeholder="Search preferences" value={query}
              onChange={(e) => setQuery(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Escape' && query) { e.stopPropagation(); e.nativeEvent.stopImmediatePropagation(); setQuery(''); }
                if (e.key === 'Enter' && hits[0]) goTo(hits[0]);
              }} />
            {PAGES.map((x) => <button key={x.id} type="button" className={`prefs-tab${page === x.id ? ' on' : ''}`} data-field={`prefs-${x.id}`} onClick={() => setPage(x.id)}>{x.label}</button>)}
          </nav>
          <section className="prefs-page">
            {query.trim() && (hits.length === 0
              ? <p className="muted small" role="status" data-testid="prefs-no-match">No preference matches.</p>
              : <ul className="plain-list prefs-results" aria-label="Search preferences" data-testid="prefs-results">
                {hits.map((h) => <li key={h.id}><button type="button" className="prefs-hit" data-pref-hit={h.id} onClick={() => goTo(h)}><span>{h.label}</span><span className="muted small">{PAGES.find((x) => x.id === h.page)!.label}</span></button></li>)}
              </ul>)}
            {!query.trim() && <>
            {page === 'general' && <>
              <h4 data-pref="language">Language</h4>
              <select value={lang} data-no-i18n onChange={(e) => void setLang(e.target.value as typeof lang)}>
                {LANGUAGES.map((l) => <option key={l.id} value={l.id}>{l.name}</option>)}
              </select>
              <h4 data-pref="new-projects">New projects</h4>
              <label className="row small">Start from <select value={p.defaultTemplate && saved.some((t) => t.id === p.defaultTemplate) ? p.defaultTemplate : ''} data-field="prefs-default-template"
                onChange={(e) => setPrefs({ defaultTemplate: e.target.value || null })}>
                <option value="">Lapin default</option>
                {saved.map((t) => <option key={t.id} value={t.id} data-no-i18n>{t.name}</option>)}
              </select></label>
              <p className="muted small">File → New project starts from this template: its types, materials, units, styles, storeys and sheets. File → Save as template… makes one from the project open.</p>
              <MaterialStandardChoice />
              <p className="row small"><button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'projectTemplates' })}>Project templates…</button></p>
              <ProfilesPage />
              <h4 data-pref="saving">Saving</h4>
              <label className="row small">Autosave <select value={p.autosaveMinutes} data-field="prefs-autosave" onChange={(e) => setPrefs({ autosaveMinutes: Number(e.target.value) })}>
                {AUTOSAVE_MINUTES.map((m) => <option key={m} value={m}>{m === 0 ? 'Off' : `every ${m} minutes`}</option>)}
              </select></label>
              <p className="muted small">Off by default. On: a project with unsaved changes is saved to its file that often, in the desktop app, once it has been saved to a file (File → Save as… the first time). Besides, Lapin keeps a recovery journal of every change: after a crash, the start screen shows Recover next to the project.</p>
              <h4 data-pref="undo-steps">Undo</h4>
              <label className="row small">Undo steps kept <select value={p.undoSteps} data-field="prefs-undo-steps" onChange={(e) => setPrefs({ undoSteps: Number(e.target.value) })}>
                {UNDO_STEPS.map((n) => <option key={n} value={n}>{n === 0 ? 'All (no limit)' : `${n}`}</option>)}
              </select></label>
              <p className="muted small">All by default: every change since the project was opened can be undone. A limit drops the oldest steps past it and frees the memory they hold; the changes stay in the model. The arrow beside Undo and Redo lists the steps by name: a click on one takes it and every step above it in the list at once. A shared session keeps every step.</p>
              <label className="row small">Undo memory kept <NumberField value={p.undoMemoryMb > 0 ? p.undoMemoryMb : null} min={0} max={UNDO_MEMORY_MAX} integer suffix="MB" placeholder="No limit" testId="prefs-undo-memory"
                onCommit={(v) => setPrefs({ undoMemoryMb: undoMemoryOf(v ?? 0) })} /></label>
              <p className="muted small">64 MB by default: past it the oldest steps are dropped as by the steps limit, the most recent always kept, so running a notebook again and again does not fill the memory. Empty or 0: no limit.</p>
              <h4 data-pref="level-review">Level changes</h4>
              <label className="row small">Review in 3D before a level moves <select value={p.reviewLevelMoves} data-field="prefs-level-review" onChange={(e) => setPrefs({ reviewLevelMoves: e.target.value as ReviewMode })}>
                <option value="auto">When it removes, breaks or reshapes many elements</option>
                <option value="always">Always</option>
                <option value="off">Never</option>
              </select></label>
              <p className="muted small">A level's elevation or height typed, or its mark moved in a section or an elevation: the 3D view first shows what would change, red removed or with a problem, green extended or new, amber changed in height or offset, the rest in halftone. Enter or Confirm makes the change, Esc or Cancel leaves the model as it is.</p>
            </>}
            {page === 'display' && <>
              <h4 data-pref="theme">Theme</h4>
              <Radio name="Theme" value={p.theme} options={THEMES} onChange={theme} />
              <p className="muted small">Kept for the next start. The moon and sun at the right of the ribbon switch it too.</p>
              <h4 data-pref="viewport">Viewport</h4>
              <label className="row small"><select value={p.viewportTheme} data-field="prefs-viewport-theme" aria-label="Viewport" onChange={(e) => setPrefs({ viewportTheme: e.target.value as ViewportTheme })}>
                {VIEWPORT_CHOICES.map((o) => <option key={o.id} value={o.id}>{o.label}</option>)}
              </select></label>
              <p className="muted small">The drawing areas (3D, plans, sections, sheets) and what sits on them. For example dark panels with a white viewport. Printing and sheets stay on paper.</p>
              <p data-pref="display-quality" className="row small"><button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'displayQuality' })}>Display quality…</button></p>
              <h4 data-pref="diagram">Diagram colours <span className="scope-badge">{SAVED_IN_PROJECT}</span></h4>
              <p className="muted small">The pastel of each category in the Diagram display (View → Display quality) and in the views drawn as diagrams (View settings → Diagram). Kept in the project, so its sheets print the same colours.</p>
              <div className="pref-colours" data-testid="prefs-diagram">
                {CATEGORIES.map((c) => (
                  <label key={c} className="row small"><span>{CATEGORY_LABELS[c]}</span> <ColourField value={diagram.palette[c] ?? DEFAULT_PALETTE[c]} data-field={`prefs-diagram-${c}`} onChange={(v) => setDiagramColours({ [c]: v })} /></label>
                ))}
                <button type="button" className="btn compact" disabled={Object.keys(diagram.palette).length === 0} onClick={resetDiagramColours}>Default colours</button>
              </div>
              <h4 data-pref="selection">Selection and preselection</h4>
              <label className="row small"><input type="checkbox" data-field="prefs-preselect" checked={hl.preselect} onChange={(e) => setHighlight({ preselect: e.target.checked })} /> Preselection highlight: light up what the cursor is over before a click, in plans, sections, sheets and 3D</label>
              <div className="pref-colours" data-testid="prefs-highlight">
                <label className="row small"><span>Preselection colour</span> <ColourField value={hl.preselectColour ?? hl.selectColour ?? themeAccent3D()} disabled={!hl.preselect} data-field="prefs-preselect-colour" onChange={(c) => setHighlight({ preselectColour: c })} /></label>
                <label className="row small"><span>Selection colour</span> <ColourField value={hl.selectColour ?? themeAccent3D()} data-field="prefs-select-colour" onChange={(c) => setHighlight({ selectColour: c })} /></label>
                <button type="button" className="btn compact" disabled={!hl.preselectColour && !hl.selectColour} onClick={() => setHighlight({ preselectColour: null, selectColour: null })}>Default colours</button>
              </div>
              <h4 data-pref="edit-outline">Outline being edited</h4>
              <p className="muted small">The outline whose corner or side the cursor is on, is dragged or has its edge palette open is drawn over in this colour and weight, so you see which one you edit (a terrain's boundary or its parcel, a floor over a room).</p>
              <div className="pref-colours" data-testid="prefs-edit-outline">
                <label className="row small"><span>Colour</span> <ColourField value={hl.editColour ?? EDIT_COLOUR} data-field="prefs-edit-colour" onChange={(c) => setHighlight({ editColour: c })} /></label>
                <label className="row small"><span>Thickness</span> <select value={hl.editWidth ?? EDIT_WIDTH} data-field="prefs-edit-width" onChange={(e) => setHighlight({ editWidth: Number(e.target.value) })}>
                  {EDIT_WIDTHS.map((w) => <option key={w} value={w}>{w} px</option>)}
                </select></label>
                <button type="button" className="btn compact" disabled={!hl.editColour && hl.editWidth == null} onClick={() => setHighlight({ editColour: null, editWidth: null })}>Default</button>
              </div>
              <h4 data-pref="swatches">Colour swatches</h4>
              <p className="muted small">What the colour fields' swatch button offers: the colours chosen lately (automatic), the project's palette and your own palettes.</p>
              <PaletteManager />
            </>}
            {page === 'interface' && <>
              <h4 data-pref="interface">Interface</h4>
              <p className="row small"><button type="button" className="btn" data-field="prefs-interface-style" onClick={() => useUi.setState({ dialog: 'interfaceStyle' })}>Interface style…</button>
                <button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'interface' })}>Interface…</button></p>
              <fieldset className="seg-pref" data-pref="ribbon-density" role="radiogroup" aria-label="Ribbon density">
                <legend className="small">Ribbon density</legend>
                {([['essentials', 'Essentials: each group shows its large tools and one More ▾'], ['all', 'All: every tool of each group']] as const).map(([id, label]) => (
                  <label key={id} className="row small"><input type="radio" name="Ribbon density" data-field={`prefs-ribbon-${id}`} checked={p.ribbonDensity === id} onChange={() => setPrefs({ ribbonDensity: id, ribbonDensityChosen: true })} /> {label}</label>
                ))}
              </fieldset>
              <p className="muted small">The role cards on the start screen begin Architects and engineers in Essentials; the large tools stay in sight and each group's small ones are one click away under More ▾. All shows everything, as before.</p>
              {macDesktop() && <label data-pref="native-menu" className="row small"><input type="checkbox" data-field="prefs-native-menu" checked={p.nativeMenu} onChange={(e) => setPrefs({ nativeMenu: e.target.checked })} /> Use the macOS menu bar for the menus</label>}
              {macDesktop() && <p className="muted small">The menus (File, Edit, View…) are in the menu bar at the top of the screen, not in the window, which gives the work area more room. Turn it off to have them in the window, as on Windows and Linux.</p>}
              <label data-pref="open-props" className="row small"><input type="checkbox" data-field="prefs-open-props" checked={p.openPropsOnSelect} onChange={(e) => setPrefs({ openPropsOnSelect: e.target.checked })} /> Open Properties when something is selected or a tool starts</label>
              <p className="muted small">On by default. A folded Properties panel unfolds when you select an element or start a tool with settings, so you can change them before going on. Fold it again and it stays folded until the next selection.</p>
              <FlowExtras />
            </>}
            {page === 'mouse' && <>
              <h4 data-pref="nav-style">Mouse navigation</h4>
              <div className="pref-radios" role="radiogroup" aria-label="Mouse navigation" data-testid="prefs-nav-style">
                {NAV_STYLE_IDS.map((id: NavStyleId) => (
                  <label key={id} className="row small nav-style-row">
                    <input type="radio" name="Mouse navigation" checked={p.navStyle === id} onChange={() => setPrefs({ navStyle: id })} />
                    <span className="nav-style-text"><span data-no-i18n>{NAV_STYLES[id].label}</span><span className="muted">{NAV_STYLES[id].hint}</span></span>
                  </label>
                ))}
              </div>
              <p className="muted small">How the mouse orbits, pans, zooms and selects in the 3D view and in plans, sections, elevations and sheets; the menu in the status bar chooses it too. Lapin's own is the default; the others assume a three-button mouse.</p>
              <label className="row small" data-pref="click-adds"><input type="checkbox" data-field="prefs-click-adds" checked={p.clickAdds} disabled={p.navStyle !== 'autocad'} onChange={(e) => setPrefs({ clickAdds: e.target.checked })} /> Click adds to the selection</label>
              <p className="muted small">Only in the AutoCAD-like style, as AutoCAD's PICKADD does: a click on an element adds it to the selection, Shift + click takes it out, a click on empty space clears the selection. Off by default: a click replaces the selection.</p>
              <label className="row small" data-pref="drag-moves"><input type="checkbox" data-field="prefs-drag-moves" checked={p.dragMoves || !!NAV_STYLES[p.navStyle].dragMoves} disabled={!!NAV_STYLES[p.navStyle].dragMoves} onChange={(e) => setPrefs({ dragMoves: e.target.checked })} /> Drag moves an element without selecting it first</label>
              <p className="muted small">In plans, sections, elevations and drafting views: press on an element (a filled area, a hatch or a text included) and drag, and it is selected and moved in one gesture, as in Vectorworks. A press on empty space still starts a selection window, Shift and Alt keep their meaning, Ctrl or Cmd while dragging copies, and the grips of a selected element work as before. Off by default; the Revit-like style does it always.</p>
              <label className="row small" data-pref="lock-plan-views"><input type="checkbox" data-field="prefs-lock-plan-views" checked={p.lockPlanViews} onChange={(e) => setPrefs({ lockPlanViews: e.target.checked })} /> Lock view between plans</label>
              <p className="muted small">Switching from one plan to another (another floor, or another plan of the same floor) keeps the same point of the building at the centre of the screen and the same zoom. Sections, elevations, drafting views, sheets and 3D keep their own camera. A plan's bar then shows Locked; click it to make that plan keep its own view (a detail plan). Off by default: each plan comes back as it was left.</p>
              <h4 data-pref="orbit-speed">Orbit speed</h4>
              <label className="row small">A drag across the 3D view's height turns it by <select value={p.orbitSpeed} data-field="prefs-orbit-speed" aria-label="Orbit speed" onChange={(e) => setPrefs({ orbitSpeed: Number(e.target.value) })}>
                {ORBIT_SPEEDS.map((s) => <option key={s} value={s} data-no-i18n>{`${Math.round(s * 360)}°`}</option>)}
              </select></label>
              <label className="row small"><input type="checkbox" data-field="prefs-orbit-close" checked={p.orbitSlowerClose} onChange={(e) => setPrefs({ orbitSlowerClose: e.target.checked })} /> Slower close up</label>
              <p className="muted small">180° by default; Lapin turned 360° before. Slower close up: within 10 m of the point the view turns about, it turns more gently, down to a third of the speed, so a close view does not spin out of sight.</p>
              <SpaceNavPrefs />
              <div className="pref-checks">
                {DISPLAY.filter((d) => MOUSE_TOGGLES[d.key]).map((d) => (
                  <label key={d.key} className="row small" data-pref={MOUSE_TOGGLES[d.key]}><input type="checkbox" checked={display[d.key] === true} onChange={(e) => setDisplay({ [d.key]: e.target.checked })} /> {d.label}</label>
                ))}
              </div>
              <h4 data-pref="gizmo-3d">Gizmo in 3D</h4>
              <label className="row small">The gizmo on a selection (move, turn, scale) shows <select value={display.gizmoMode} data-field="prefs-gizmo-mode" aria-label="Gizmo in 3D" onChange={(e) => setGizmoMode(GIZMO_MODES.find((m) => m === e.target.value) ?? 'studio')}>
                <option value="off">Never</option>
                <option value="studio">In Studio (its tab, or Studio solids selected)</option>
                <option value="always">On every selection</option>
              </select></label>
              <p className="muted small">Move, Copy and Rotate in the 3D view show their own handles whatever you choose here: click an arrow, a square or a ring, or press X, Y or Z, to pick the direction.</p>
              <label data-pref="double-click" className="row small"><input type="checkbox" data-field="prefs-double-click-edits" checked={p.doubleClickEdits} onChange={(e) => setPrefs({ doubleClickEdits: e.target.checked })} /> A double click on an element opens its edit mode</label>
              <p className="muted small">On by default. A floor, a ceiling, an opening, a drawn room, a platform or a hardscape opens its outline as a sketch; a roof or a balcony its configurator; a stair its sketch or its type; a curtain wall its panels; a door or a window its type; a terrain its points; a text its words; a Studio solid or part its edit mode. A double click on empty space, or outside the edit mode, leaves it, as Esc does. Off: only a group, a view’s mark, a dimension and, in 3D, a Studio solid open, as before.</p>
              <label data-pref="dimension-value-click" className="row small"><input type="checkbox" data-field="prefs-dimension-value-click" checked={p.dimensionValueClick} onChange={(e) => setPrefs({ dimensionValueClick: e.target.checked })} /> A click on a dimension's value edits it; with an element selected at one of its ends, that element moves</label>
              <h4 data-pref="cursor">Cursor</h4>
              <label className="row small"><input type="checkbox" data-field="prefs-crosshair" checked={p.crosshair} onChange={(e) => setPrefs({ crosshair: e.target.checked })} /> Crosshair across the whole view (as in AutoCAD)</label>
              <label className="row small">The cursor while a tool is on <select value={p.toolCursor} data-field="prefs-tool-cursor" onChange={(e) => setPrefs({ toolCursor: e.target.value === 'thin' ? 'thin' : 'crosshair' })}>
                <option value="crosshair">The system's crosshair (as before)</option>
                <option value="thin">A thin precise cross</option>
              </select></label>
              <label className="row small">The cursor over elements and dimensions <select value={p.objectCursor} data-field="prefs-object-cursor" onChange={(e) => setPrefs({ objectCursor: e.target.value === 'arrow' ? 'arrow' : 'pointer' })}>
                <option value="pointer">A pointing hand (as before)</option>
                <option value="arrow">The arrow only</option>
              </select></label>
              <h4 data-pref="quad">Quad</h4>
              <label data-pref="quad-right-click" className="row small"><input type="checkbox" data-field="prefs-quad-right-click" checked={p.quadOnRightClick} onChange={(e) => setPrefs({ quadOnRightClick: e.target.checked })} /> A right click on a selection opens the Quad</label>
              <p className="muted small">Off by default: the right click opens the context menu as always. The Quad shows the selection's type, name, level and key properties (editable), the commands that edit it, the ones you used lately and what to do with the selection; its own key (Shift+F12 by default, changeable in Keyboard shortcuts) opens it at the cursor either way.</p>
              <label data-pref="quad-levels" className="row small"><input type="checkbox" data-field="prefs-quad-levels" checked={p.quadHoverLevels} onChange={(e) => setPrefs({ quadHoverLevels: e.target.checked })} /> The Quad opens small and widens as the pointer stays or hovers</label>
              <label data-pref="quad-learn" className="row small"><input type="checkbox" data-field="prefs-quad-learn" checked={p.quadLearn} onChange={(e) => setPrefs({ quadLearn: e.target.checked })} /> The Quad puts the commands I choose most first</label>
              <div className="row small">
                <button type="button" className="btn small" data-field="prefs-quad-editor" onClick={() => useUi.setState({ dialog: 'quadEditor' })}>Quad editor…</button>
                <button type="button" className="btn small" data-field="prefs-quad-forget" onClick={() => resetQuadUse()}>Forget what the Quad learned</button>
              </div>
              <p className="muted small">The counts stay on this computer, per class of element.</p>
              <h4 data-pref="nudge">Nudge</h4>
              <label className="row small">Arrow keys move the selection by <select value={p.nudgeStep} data-field="prefs-nudge" onChange={(e) => setPrefs({ nudgeStep: Number(e.target.value) })}>
                {NUDGE_STEPS.map((m) => <option key={m} value={m} data-no-i18n={m ? true : undefined}>{m ? `${Math.round(m * 1000)} mm` : 'a step that follows the zoom'}</option>)}
              </select></label>
              <p className="muted small">Select elements in a plan, section, elevation, drawing or the 3D view and press an arrow key; Shift moves them ten times as far. The step is the zoom's (about four pixels) or the one chosen here. In a plan with a UCS set, and in 3D, the arrows follow the UCS's axes.</p>
            </>}
            {page === 'keys' && <>
              <label data-pref="letters" className="row small"><input type="checkbox" data-field="prefs-letters" checked={keys.letters} onChange={(e) => setKeymap({ ...keys, letters: e.target.checked })} /> Letter shortcuts (Revit-style)</label>
              <p className="muted small">Typed letters such as WA start a tool. Off: letters always go to the command line, and Enter or Space runs a command, an alias, or the command whose letters they are. The ` key gives the command line all typing, whichever is on. Your own aliases are in Keyboard shortcuts…</p>
              <label data-pref="click-out" className="row small"><input type="checkbox" data-field="prefs-click-out" checked={p.clickOutAccepts} onChange={(e) => setPrefs({ clickOutAccepts: e.target.checked })} /> A click outside an input box accepts it</label>
              <p className="muted small">Off by default. On: with a value typed in the box by the cursor or on the command line, a left click elsewhere accepts it as Enter does, and that click is used up (it places no point of its own). Esc or a right click throws the typed value away instead. Fields in the Properties panel already take their value when you click away.</p>
              <p className="row small" data-pref="shortcuts"><button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'shortcuts' })}>Keyboard shortcuts…</button></p>
            </>}
            {page === 'grid' && <>
              <h4 data-pref="grid" data-i18n-ctx="prefs">Grid</h4>
              <Radio name="Grid" value={p.gridMode} onChange={(v) => setPrefs({ gridMode: v })} options={[
                { id: 'adaptive', label: 'Adaptive: its step follows the zoom' },
                { id: 'fixed', label: 'Fixed: one step at every zoom' },
              ]} />
              {p.gridMode === 'fixed' && (
                <dl className="fields">
                  <dt>Step</dt><dd><LengthField metres={p.gridStep} min={0.001} testId="prefs-grid-step" onCommit={(v) => { if (v != null && v > 0) setPrefs({ gridStep: v }); }} /></dd>
                  <dt title="Every how many lines one is drawn heavier">Heavier line every</dt><dd><NumberField value={p.gridMajor} min={1} max={100} testId="prefs-grid-major" onCommit={(v) => { if (v != null) setPrefs({ gridMajor: Math.round(v) }); }} /></dd>
                </dl>
              )}
              <label className="row small"><input type="checkbox" data-field="prefs-grid-snap" checked={p.gridSnap} onChange={(e) => setPrefs({ gridSnap: e.target.checked })} /> Snap to the grid where no object snap takes the point</label>
              <p className="muted small">The grid is for the screen only: sheets, PDF and DXF never show it. In a UCS it turns with its axes.</p>
              <div className="pref-checks">
                {DISPLAY.filter((d) => DRAWING_TOGGLES[d.key]).map((d) => (
                  <label key={d.key} className="row small" data-pref={DRAWING_TOGGLES[d.key]}><input type="checkbox" checked={display[d.key] === true} onChange={(e) => setDisplay({ [d.key]: e.target.checked })} /> {d.label}</label>
                ))}
              </div>
              <h4 data-pref="snaps">Object snaps</h4>
              <div className="pref-checks">
                {SNAP_MODES.map((m) => (
                  <label key={m} className="row small"><input type="checkbox" data-field={`prefs-snap-${m}`} checked={p.snapModes.includes(m)}
                    onChange={(e) => setPrefs({ snapModes: e.target.checked ? [...p.snapModes, m] : p.snapModes.filter((k) => k !== m) })} /> {SNAP_LABELS[m]}</label>
                ))}
              </div>
              <p className="row small">
                <button type="button" className="btn" onClick={() => setPrefs({ snapModes: [...SNAP_MODES] })}>All</button>
                <button type="button" className="btn" onClick={() => setPrefs({ snapModes: [] })}>None</button>
              </p>
              <dl className="fields">
                <dt title="Each edge is cut into this many equal parts: 3 is thirds, 4 quarters; several, separated by commas. The Divisions snap above must be on.">Divisions</dt>
                <dd><input type="text" size={8} data-field="prefs-snap-divisions" defaultValue={p.snapDivisions.join(', ')} key={p.snapDivisions.join(',')}
                  onBlur={(e) => setPrefs({ snapDivisions: e.target.value.split(/[\s,;]+/).map(Number).filter((n) => Number.isInteger(n)) })} /></dd>
                <dt title="A point this far in from each end of an edge, along it. The Distance from an end snap above must be on.">Distance from an end</dt>
                <dd><LengthField metres={p.snapDistance} min={0.001} testId="prefs-snap-distance" onCommit={(v) => { if (v != null && v > 0) setPrefs({ snapDistance: v }); }} /></dd>
              </dl>
              <p className="muted small">F3 turns snapping on and off; a right click on SNAP under the view opens this list. Divisions and Distance from an end are off until you tick them: they add points along every edge.</p>
              {/* The markers' and their callouts' look (forum topic 403). */}
              <h4 data-pref="snap-markers">Snap markers</h4>
              <SnapMarkerSettings />
              <h4 data-pref="method-palette">Drawing methods palette</h4>
              <label className="row small"><input type="checkbox" data-field="prefs-method-palette" checked={p.methodPalette} onChange={(e) => setPrefs({ methodPalette: e.target.checked })} /> Show a drawing tool's methods (line, arcs, rectangle…) as icons over the view</label>
              <label className="row small">Position <select value={p.methodPaletteFollow ? 'follow' : 'fixed'} data-field="prefs-method-palette-follow" onChange={(e) => setPrefs({ methodPaletteFollow: e.target.value === 'follow' })}>
                <option value="fixed">Fixed, where it was dragged</option>
                <option value="follow">Follows the cursor, beside the last point clicked</option>
              </select></label>
              <h4 data-pref="polar">Polar tracking</h4>
              <label className="row small">Every <select value={p.polarStep} data-field="prefs-polar" onChange={(e) => setPrefs({ polarStep: Number(e.target.value) })}>
                {POLAR_STEPS.map((a) => <option key={a} value={a} data-no-i18n>{a}°</option>)}
              </select></label>
              <h4 data-pref="temp-dims">Temporary dimensions</h4>
              <p className="muted small">Kept on this computer, for every project.</p>
              <label className="row small"><input type="checkbox" data-field="prefs-temp-dims-on" checked={p.tempDimsOn} onChange={(e) => setPrefs({ tempDimsOn: e.target.checked })} /> Show temporary dimensions</label>
              <p className="muted small">Off: no temporary dimension is drawn over the views, so none can be clicked or typed into. The command "Temporary dimensions on or off" (the command palette) switches them.</p>
              <div data-testid="prefs-temp-dim-ref">
                <TempDimSettings value={{ walls: p.tempDimRef, openings: p.tempDimOpeningRef }} name="prefs-temp-dims"
                  onChange={(v) => setPrefs({ tempDimRef: v.walls, tempDimOpeningRef: v.openings })} />
              </div>
              <p className="muted small">Where temporary dimensions measure from, as Revit's Temporary Dimension Properties: walls, columns and beams from their centrelines, their finish faces, the centre of their core, their core's faces, or from the element's reference line to the other's near face (as before); doors and windows from their centre or their edges. The same as Annotate → Temporary dimensions…, the Wall, Column and Beam tools' bars, and a right click on a dimension's dot.</p>
              <h4 data-pref="coords">Coordinates at the cursor</h4>
              <Radio name="Coordinates" value={p.coords} onChange={(v: CoordSystem) => setPrefs({ coords: v })} options={(['internal', 'project', 'survey', 'ucs'] as CoordSystem[]).map((c) => ({
                id: c, label: COORD_LABELS[c], disabled: (c === 'survey' && !surveyPoint(loc)) || (c === 'ucs' && !ucs),
              }))} />
              <p className="muted small">Shown in the status line while the cursor is in a plan; a click there chooses too.</p>
              <h4 data-pref="points">The project's points <span className="scope-badge">{SAVED_IN_PROJECT}</span></h4>
              <label className="row small"><input type="checkbox" data-field="prefs-location-shown" checked={!!loc.show} onChange={(e) => void setLocationShown(e.target.checked)} /> Show the internal origin, the base point and the survey point in plans and 3D</label>
              <p className="row small"><button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'location' })}>Location…</button></p>
              <h4 data-pref="elevations">Elevations at points</h4>
              <Radio name="Elevations at points" value={elevShow} onChange={(v: ElevationShow) => setElevationShow(v)} options={ELEVATION_SHOWS.map(([id, label]) => ({ id, label }))} />
              <p className="muted small">What a terrain point, a terrain outline's corner or a hardscape corner writes when it is picked or clicked, in plans and 3D: relative to ±0.00, its altitude (the tie in Manage → Location), or both. A new one is typed either way.</p>
              <h4 data-pref="ucs">UCS</h4>
              <p className="small" data-no-i18n={ucs ? true : undefined}>{ucs ? `${formatLength(ucs.origin.x)}, ${formatLength(ucs.origin.y)} · ${Math.round(ucs.angle * 100) / 100}°` : 'World: the plan’s own axes.'}</p>
              <p className="row small">
                <button type="button" className="btn" onClick={() => { close(); void startCommand('UCS'); }}>Set in the view…</button>
                <button type="button" className="btn" disabled={!ucs} onClick={() => void setUcs(null)}>World</button>
              </p>
            </>}
            {page === 'libraries' && <>
              <LibrariesPage />
              <SharingPage />
            </>}
            {page === 'python' && <>
              <h4 data-pref="developer">Developer extras</h4>
              <label className="row small"><input type="checkbox" data-field="prefs-developer-extras" checked={p.developerExtras} onChange={(e) => setPrefs({ developerExtras: e.target.checked })} /> Developer extras: the Script panel, to drive Lapin with Python</label>
              <p className="muted small">On by default. On: View → Script opens a Python console and an editor; each Run is one undo step. A script can do anything you can do on this computer.</p>
              <PythonPage />
            </>}
            </>}
          </section>
        </div>
        <DialogFooter mode="live" onClose={close} extra={<><span className="muted small">Kept on this computer, for every project, except what is marked Saved in the project.</span></>} />
      </div>
    </div>
  );
}
