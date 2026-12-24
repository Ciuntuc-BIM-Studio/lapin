/**
 * The crop library: Lapin's crops (indicative, common in Romania) and the project's own, searched and grouped; a crop chosen
 * is shown with every value and changed here (the project's copy of a Lapin crop, which its beds then use; a crop of its own
 * made new); Lapin's values brought back; the project's crops written to a file and read from one (another project's).
 */

import { useMemo, useState } from 'react';
import { Download, Plus, Upload, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { safeFileName, saveFile } from '../../engine/files';
import { t, useLang } from '../../i18n';
import {
  cropName, FROM_LABELS, FROMS, FROST_LABELS, FROSTS, GROUP_LABELS, GROUPS, groupCrops, HABIT_LABELS, HABITS, readLibrary, searchCrops,
  SUN_LABELS, SUNS, writeLibrary, type Crop,
} from './garden';
import { call, useCrops } from './state';
import { DialogFooter } from '../../shell/Dialog';

const BLANK: Crop = {
  key: '', name: '', ro: '', latin: null, family: '', group: 'vegetable', habit: 'vegetable', height: 0.4, spread: 0.3, inRow: 0.3, between: 0.5,
  days: 60, from: 'sow', sun: 'full', frost: 'half-hardy', phMin: 6, phMax: 7, color: '#5a9440', bloom: null, source: 'project',
};

const message = (e: unknown) => (e instanceof Error ? e.message : String(e));
const run = (command: string, args: Record<string, unknown>) => call<Record<string, unknown> | null>('doc.execute', { command, args });

export function CropLibraryDialog() {
  const close = () => useUi.setState({ dialog: null } as never);
  const lang = useLang((s) => s.lang);
  const { crops, source } = useCrops();
  const [search, setSearch] = useState('');
  const [chosen, setChosen] = useState<string | null>(null);
  const [draft, setDraft] = useState<Crop | null>(null);
  const [error, setError] = useState<string | null>(null);
  const found = useMemo(() => searchCrops(crops, search), [crops, search]);
  const pick = (c: Crop) => { setChosen(c.key); setDraft({ ...c }); setError(null); };
  const edit = <K extends keyof Crop>(k: K, v: Crop[K]) => setDraft((d) => (d ? { ...d, [k]: v } : d));
  const num = (k: keyof Crop) => (e: React.ChangeEvent<HTMLInputElement>) => edit(k, (e.target.value === '' ? null : Number(e.target.value)) as never);

  const save = async () => {
    if (!draft || !draft.name.trim()) { setError('A crop needs a name.'); return; }
    try {
      const { source: _s, ...crop } = draft;
      const r = await run('garden.setCrop', { crop: { ...crop, key: draft.key || undefined } });
      setChosen((r?.key as string) ?? draft.key); setError(null);
      notify(`Saved in this project's library: ${draft.name}`);
    } catch (e) { setError(message(e)); }
  };
  const remove = async () => {
    if (!draft) return;
    try { await run('garden.removeCrop', { key: draft.key }); setError(null); if (draft.source === 'project') { setChosen(null); setDraft(null); } }
    catch (e) { setError(message(e)); }
  };
  const exportLib = async () => {
    const text = writeLibrary(crops);
    const saved = await saveFile(new TextEncoder().encode(text), `${safeFileName('crops')}.lapincrops.json`, 'application/json');
    if (saved) notify(`Crop library written: ${saved}`);
  };
  const importLib = async (file: File | undefined) => {
    if (!file) return;
    const r = readLibrary(await file.text());
    if ('error' in r) { setError(r.error); return; }
    try { await run('garden.importCrops', { crops: r.crops }); setError(null); notify(`${r.crops.length} crops added to this project's library.`); }
    catch (e) { setError(message(e)); }
  };

  const current = chosen ? crops.find((c) => c.key === chosen) : null;
  return (
    <div className="dialog-backdrop" onMouseDown={(e) => { if (e.target === e.currentTarget) close(); }}>
      <div className="dialog wide garden-library" role="dialog" aria-label="Crop library" data-testid="garden-library" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Crop library</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body garden-library-body">
          <div className="garden-library-list">
            <input type="search" placeholder="Search crops" value={search} onChange={(e) => setSearch(e.target.value)} data-testid="garden-library-search" />
            <div className="garden-library-scroll">
              {groupCrops(found, lang).map(([group, list]) => (
                <div key={group}>
                  <p className="eyebrow">{t(GROUP_LABELS[group])}</p>
                  {list.map((c) => (
                    <button type="button" key={c.key} className={`garden-library-item${c.key === chosen ? ' garden-on' : ''}`} onClick={() => pick(c)} data-crop={c.key}>
                      <span className="swatch" style={{ background: c.habit === 'flower' && c.bloom ? c.bloom : c.color }} />
                      <span data-no-i18n>{cropName(c, lang)}</span>
                      {c.source !== 'shipped' && <span className="muted small">{c.source === 'changed' ? 'changed' : 'own'}</span>}
                    </button>
                  ))}
                </div>
              ))}
            </div>
            <div className="row garden-actions">
              <button type="button" className="btn compact" data-action="garden-new-crop" onClick={() => { setChosen(null); setDraft({ ...BLANK }); setError(null); }}><Plus size={13} /> New crop</button>
              <label className="btn compact" title="Crops from a crop library file (another project's)"><Upload size={13} /> Import…
                <input type="file" accept=".json,application/json" hidden onChange={(e) => { void importLib(e.target.files?.[0]); e.target.value = ''; }} /></label>
              <button type="button" className="btn compact" title="This project's own crops and its changes to Lapin's, as a file" onClick={() => void exportLib()}><Download size={13} /> Export…</button>
            </div>
          </div>
          <div className="garden-library-form">
            {!draft ? <p className="muted">Choose a crop to see and change its values, or make a new one.</p> : (
              <dl className="fields">
                <dt>Name</dt><dd><input value={draft.name} onChange={(e) => edit('name', e.target.value)} data-no-i18n data-testid="garden-crop-name" /></dd>
                <dt>Romanian name</dt><dd><input value={draft.ro} onChange={(e) => edit('ro', e.target.value)} data-no-i18n /></dd>
                <dt>Latin name</dt><dd><input value={draft.latin ?? ''} onChange={(e) => edit('latin', e.target.value || null)} data-no-i18n /></dd>
                <dt>Family</dt><dd><input value={draft.family} onChange={(e) => edit('family', e.target.value)} data-no-i18n title="Its botanical family: crops of one family follow each other badly in a rotation" /></dd>
                <dt>Group</dt><dd><select value={draft.group} onChange={(e) => edit('group', e.target.value as Crop['group'])}>{GROUPS.map((g) => <option key={g} value={g}>{t(GROUP_LABELS[g])}</option>)}</select></dd>
                <dt>Drawn as</dt><dd><select value={draft.habit} onChange={(e) => edit('habit', e.target.value)}>{HABITS.map((h) => <option key={h} value={h}>{t(HABIT_LABELS[h])}</option>)}</select></dd>
                <dt>Height (m)</dt><dd><input type="number" step="any" min={0.01} value={draft.height} onChange={num('height')} /></dd>
                <dt>Spread (m)</dt><dd><input type="number" step="any" min={0.01} value={draft.spread} onChange={num('spread')} /></dd>
                <dt>In the row (m)</dt><dd><input type="number" step="any" min={0.01} value={draft.inRow} onChange={num('inRow')} data-testid="garden-crop-inrow" /></dd>
                <dt>Between rows (m)</dt><dd><input type="number" step="any" min={0.01} value={draft.between} onChange={num('between')} /></dd>
                <dt>Days to harvest</dt>
                <dd><input type="number" step={1} min={1} value={draft.days ?? ''} onChange={num('days')} />{' '}
                  <select value={draft.from} onChange={(e) => edit('from', e.target.value)}>{FROMS.map((f) => <option key={f} value={f}>{t(FROM_LABELS[f])}</option>)}</select></dd>
                <dt>Sun</dt><dd><select value={draft.sun} onChange={(e) => edit('sun', e.target.value)}>{SUNS.map((s) => <option key={s} value={s}>{t(SUN_LABELS[s])}</option>)}</select></dd>
                <dt>Frost</dt><dd><select value={draft.frost} onChange={(e) => edit('frost', e.target.value)}>{FROSTS.map((f) => <option key={f} value={f}>{t(FROST_LABELS[f])}</option>)}</select></dd>
                <dt>Soil pH</dt><dd><input type="number" step={0.1} min={3} max={10} value={draft.phMin} onChange={num('phMin')} /> – <input type="number" step={0.1} min={3} max={10} value={draft.phMax} onChange={num('phMax')} /></dd>
                <dt>Colour</dt><dd><input type="color" value={draft.color} onChange={(e) => edit('color', e.target.value)} /></dd>
                <dt>Bloom</dt><dd><input type="color" value={draft.bloom ?? '#ffffff'} onChange={(e) => edit('bloom', e.target.value)} /></dd>
              </dl>
            )}
            {error && <p className="error small" data-testid="garden-library-error">{error}</p>}
            {draft && (
              <div className="row garden-actions">
                <button type="button" className="btn primary compact" data-action="garden-save-crop" onClick={() => void save()}>Save to this project</button>
                {current?.source === 'changed' && <button type="button" className="btn compact" onClick={() => void remove()} title="Its values as Lapin ships them, in this project's beds too">Back to Lapin's values</button>}
                {current?.source === 'project' && <button type="button" className="btn compact" onClick={() => void remove()}>Remove from this project</button>}
              </div>
            )}
          </div>
        </div>
        <DialogFooter>
          <p className="muted small garden-note">{source ? 'Lapin\'s values are indicative, from general horticultural practice; check them for your place and variety.' : ''} Experimental, non-commercial module.</p>
        </DialogFooter>
      </div>
    </div>
  );
}
