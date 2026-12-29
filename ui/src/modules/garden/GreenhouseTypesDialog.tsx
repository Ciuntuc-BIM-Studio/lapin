/**
 * The greenhouse configurator (stage G2a, lapin-pro decision 1137): Lapin's types (indicative, sizes common in Romania) and the
 * project's own, by kind; a type chosen shown with every value it has for its kind and changed here (the project's copy of a
 * Lapin type, which its greenhouses then follow; a type of its own made new from a kind); beside it the engine's preview of the
 * draft, unsaved, built by the same code as a greenhouse in the model (SDK 1.3's TypePreview, `types.preview`); Lapin's values
 * brought back; the project's types written to a file and read from one.
 */

import { useState } from 'react';
import { Download, Upload, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { safeFileName, saveFile } from '../../engine/files';
import { t, useLang } from '../../i18n';
import { TypePreview } from '../core/TypePreview';
import {
  ANCHOR_LABELS, ANCHORS, COVERING_LABELS, COVERINGS, DOOR_KINDS, DOOR_LABELS, fieldApplies, FIELD_GROUP_LABELS, groupTypes, KIND_LABELS, KINDS,
  PROFILE_LABELS, profileFields, readTypes, setProfile, SHAPE_LABELS, SHAPES, shown, taken, TYPE_FIELDS, typeName, writeTypes,
  type GreenhouseKind, type GreenhouseType, type Profile, type TypeField,
} from './greenhouse';
import { call, useGreenhouseTool, useGreenhouseTypes } from './state';
import { DialogFooter } from '../../shell/Dialog';

const message = (e: unknown) => (e instanceof Error ? e.message : String(e));
const run = (command: string, args: Record<string, unknown>) => call<Record<string, unknown> | null>('doc.execute', { command, args });

/** A number typed in a form field, sent when left or on Enter, bounded as the engine bounds it. */
function Field({ f, value, onCommit }: { f: TypeField; value: number; onCommit: (v: number) => void }) {
  const [text, setText] = useState<string | null>(null);
  const commit = () => {
    if (text == null) return;
    const v = Number(text.replace(',', '.'));
    setText(null);
    if (text.trim() !== '' && Number.isFinite(v)) onCommit(taken(f, v));
  };
  return (
    <input type="number" className="garden-num" step={f.whole ? 1 : 'any'} min={f.min} max={f.max} value={text ?? String(shown(f, value))}
      data-testid={`garden-gh-${String(f.key)}`} onChange={(e) => setText(e.target.value)} onBlur={commit}
      onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }} />
  );
}

/** A member's profile: its shape and its sizes in millimetres. */
function ProfileField({ p, onChange }: { p: Profile; onChange: (p: Profile) => void }) {
  return (
    <span className="garden-profile">
      <select value={p.shape} onChange={(e) => onChange(setProfile(p, { shape: e.target.value as Profile['shape'] }))}>
        {SHAPES.map((s) => <option key={s} value={s}>{t(SHAPE_LABELS[s])}</option>)}
      </select>
      {profileFields(p).map((k) => (
        <label key={k} className="garden-profile-size"><span className="muted small" data-no-i18n>{k === 'd' ? 'Ø' : k}</span>
          <input type="number" className="garden-num" min={0.5} step="any" value={Math.round((p[k] ?? 0) * 10000) / 10}
            onChange={(e) => onChange(setProfile(p, { mm: { [k]: Number(e.target.value) } }))} /></label>
      ))}
      <span className="muted small">mm</span>
    </span>
  );
}

export function GreenhouseTypesDialog() {
  const close = () => { useGreenhouseTool.setState({ open: null }); useUi.setState({ dialog: null } as never); };
  const lang = useLang((s) => s.lang);
  const { types, source } = useGreenhouseTypes();
  const first = useGreenhouseTool((s) => s.open ?? s.type);
  const [chosen, setChosen] = useState<string | null>(first);
  const [draft, setDraft] = useState<GreenhouseType | null>(null);
  const [error, setError] = useState<string | null>(null);
  const current = chosen ? types.find((c) => c.key === chosen) ?? null : null;
  // The draft is the type chosen until it is changed here.
  const shownType = draft ?? current;
  const pick = (c: GreenhouseType) => { setChosen(c.key); setDraft(null); setError(null); };
  const edit = (patch: Partial<GreenhouseType>) => setDraft((d) => ({ ...(d ?? current!), ...patch }));

  const save = async () => {
    if (!shownType || !shownType.name.trim()) { setError(t('A greenhouse type needs a name.')); return; }
    try {
      const { source: _s, ...type } = shownType;
      const r = await run('garden.setGreenhouseType', { type: { ...type, key: type.key || undefined } });
      setChosen((r?.key as string) ?? type.key); setDraft(null); setError(null);
      notify(`Saved in this project's library: ${shownType.name}`);
    } catch (e) { setError(message(e)); }
  };
  const remove = async () => {
    if (!current) return;
    try { await run('garden.removeGreenhouseType', { key: current.key }); setDraft(null); setError(null); if (current.source === 'project') setChosen(null); }
    catch (e) { setError(message(e)); }
  };
  const newOfKind = (kind: GreenhouseKind) => {
    const basis = types.find((c) => c.kind === kind && c.source !== 'project') ?? types.find((c) => c.kind === kind);
    if (!basis) return;
    setChosen(null);
    setDraft({ ...basis, key: '', name: '', ro: '', source: 'project' });
    setError(null);
  };
  const exportTypes = async () => {
    const saved = await saveFile(new TextEncoder().encode(writeTypes(types)), `${safeFileName('greenhouse-types')}.lapingreenhouses.json`, 'application/json');
    if (saved) notify(`Greenhouse types written: ${saved}`);
  };
  const importTypes = async (file: File | undefined) => {
    if (!file) return;
    const r = readTypes(await file.text());
    if ('error' in r) { setError(t(r.error)); return; }
    try { await run('garden.importGreenhouseTypes', { types: r.types }); setError(null); notify(`${r.types.length} greenhouse types added to this project's library.`); }
    catch (e) { setError(message(e)); }
  };

  const groups = [...new Set(TYPE_FIELDS.map((f) => f.group))];
  return (
    <div className="dialog-backdrop" onMouseDown={(e) => { if (e.target === e.currentTarget) close(); }}>
      <div className="dialog wide garden-greenhouses" role="dialog" aria-label="Greenhouse types" data-testid="garden-greenhouses" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Greenhouse types</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body garden-library-body">
          <div className="garden-library-list">
            <div className="garden-library-scroll">
              {groupTypes(types, lang).map(([kind, list]) => (
                <div key={kind}>
                  <p className="eyebrow">{t(KIND_LABELS[kind])}</p>
                  {list.map((c) => (
                    <button type="button" key={c.key} className={`garden-library-item${c.key === chosen ? ' garden-on' : ''}`} onClick={() => pick(c)} data-type={c.key}>
                      <span data-no-i18n>{typeName(c, lang)}</span>
                      {c.source !== 'shipped' && <span className="muted small">{c.source === 'changed' ? 'changed' : 'own'}</span>}
                    </button>
                  ))}
                </div>
              ))}
            </div>
            <label className="garden-new-type"><span className="muted small">New type</span>
              <select value="" data-testid="garden-gh-new" onChange={(e) => { if (e.target.value) newOfKind(e.target.value as GreenhouseKind); }}>
                <option value="">…</option>
                {KINDS.map((k) => <option key={k} value={k}>{t(KIND_LABELS[k])}</option>)}
              </select></label>
            <div className="row garden-actions">
              <label className="btn compact" title="Greenhouse types from a file (another project's)"><Upload size={13} /> Import…
                <input type="file" accept=".json,application/json" hidden onChange={(e) => { void importTypes(e.target.files?.[0]); e.target.value = ''; }} /></label>
              <button type="button" className="btn compact" title="This project's own types and its changes to Lapin's, as a file" onClick={() => void exportTypes()}><Download size={13} /> Export…</button>
            </div>
          </div>
          <div className="garden-library-form">
            {!shownType ? <p className="muted">Choose a type to see and change its values, or make a new one of a kind.</p> : (
              <>
                <dl className="fields">
                  <dt>Name</dt><dd><input value={shownType.name} onChange={(e) => edit({ name: e.target.value })} data-no-i18n data-testid="garden-gh-name" /></dd>
                  <dt>Romanian name</dt><dd><input value={shownType.ro} onChange={(e) => edit({ ro: e.target.value })} data-no-i18n /></dd>
                  <dt>Kind</dt>
                  <dd><select value={shownType.kind} onChange={(e) => edit({ kind: e.target.value as GreenhouseKind })}>{KINDS.map((k) => <option key={k} value={k}>{t(KIND_LABELS[k])}</option>)}</select></dd>
                </dl>
                {groups.map((g) => (
                  <div key={g} className="garden-gh-group">
                    <p className="eyebrow">{t(FIELD_GROUP_LABELS[g] ?? g)}</p>
                    <dl className="fields">
                      {g === 'Frames' && (['frame', 'purlin', 'brace'] as const).map((k) => (
                        <div key={k} className="garden-gh-row"><dt>{t(PROFILE_LABELS[k])}</dt><dd><ProfileField p={shownType[k]} onChange={(p) => edit({ [k]: p })} /></dd></div>
                      ))}
                      {g === 'Covering' && <div className="garden-gh-row"><dt>Covering</dt>
                        <dd><select value={shownType.covering} data-testid="garden-gh-covering" onChange={(e) => edit({ covering: e.target.value as GreenhouseType['covering'] })}>{COVERINGS.map((c) => <option key={c} value={c}>{t(COVERING_LABELS[c])}</option>)}</select></dd></div>}
                      {g === 'Doors' && <div className="garden-gh-row"><dt>Doors open</dt>
                        <dd><select value={shownType.doorKind} onChange={(e) => edit({ doorKind: e.target.value as GreenhouseType['doorKind'] })}>{DOOR_KINDS.map((c) => <option key={c} value={c}>{t(DOOR_LABELS[c])}</option>)}</select></dd></div>}
                      {g === 'Anchoring' && <div className="garden-gh-row"><dt>Anchored by</dt>
                        <dd><select value={shownType.anchor} onChange={(e) => edit({ anchor: e.target.value as GreenhouseType['anchor'] })}>{ANCHORS.map((c) => <option key={c} value={c}>{t(ANCHOR_LABELS[c])}</option>)}</select></dd></div>}
                      {TYPE_FIELDS.filter((f) => f.group === g && fieldApplies(f, shownType)).map((f) => (
                        <div key={`${String(f.key)}-${f.label}`} className="garden-gh-row">
                          <dt>{t(f.label)}{f.unit ? <span className="muted small" data-no-i18n> ({f.unit})</span> : null}</dt>
                          <dd><Field f={f} value={shownType[f.key] as number} onCommit={(v) => edit({ [f.key]: v } as Partial<GreenhouseType>)} /></dd>
                        </div>
                      ))}
                    </dl>
                  </div>
                ))}
              </>
            )}
            {error && <p className="error small" data-testid="garden-gh-error">{error}</p>}
            {shownType && (
              <div className="row garden-actions">
                <button type="button" className="btn primary compact" data-action="garden-save-greenhouse-type" disabled={!draft} onClick={() => void save()}>Save to this project</button>
                {draft && <button type="button" className="btn compact" onClick={() => { setDraft(null); setError(null); }}>Discard changes</button>}
                {!draft && current && <button type="button" className="btn compact" title="The Greenhouse tool draws this type" onClick={() => { useGreenhouseTool.setState({ type: current.key }); notify(`The Greenhouse tool draws: ${typeName(current, lang)}`); }}>Draw this type</button>}
                {!draft && current?.source === 'changed' && <button type="button" className="btn compact" onClick={() => void remove()} title="Its values as Lapin ships them, in this project's greenhouses too">Back to Lapin's values</button>}
                {!draft && current?.source === 'project' && <button type="button" className="btn compact" onClick={() => void remove()}>Remove from this project</button>}
              </div>
            )}
          </div>
        </div>
        {shownType && (
          <div className="garden-gh-preview">
            <TypePreview typeClass="LapinGreenhouseType" type={{ ...shownType }}
              caption={t('Drawn by the engine, as the model builds it: a greenhouse of this type, its own size, cut across its middle.')} />
          </div>
        )}
        <DialogFooter>
          <p className="muted small garden-note">{source ? 'Lapin\'s values are indicative, not a structural design: check the frame, anchoring and covering for your site\'s wind and snow.' : ''} Experimental, non-commercial module.</p>
        </DialogFooter>
      </div>
    </div>
  );
}
