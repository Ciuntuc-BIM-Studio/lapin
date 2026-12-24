/**
 * Archicad library parts (stage AC4, decision 1061): the parts read, per part what it becomes in Lapin (a door, window, column or beam
 * type) with its size, or why not; the part chosen's formulas, each in Lapin's language or its GDL with why not; Load into the project's
 * types makes them, one undo step. Read without Archicad: Lapin does not run GDL's scripts.
 */

import { useState } from 'react';
import { Boxes, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { ActionBar, DialogFrame } from '../../shell/DialogFrame';
import { FrameBrowser } from '../../shell/FrameBrowser';
import { useDialogFrames } from '../../shell/dialogFrameState';
import { t } from '../../i18n';
import { formulaCount, loadLibraryParts, partOutcome, pickLibraryParts, pickNameMap, setNameMap, useLibraryParts, type PartReport } from './libraryParts';

function Formulas({ part }: { part: PartReport }) {
  const left = part.leftOut;
  return (
    <div className="archicad-part-detail" data-testid="archicad-part-detail">
      <div className="small">
        <b data-no-i18n>{part.name}</b>
        {part.subtype ? <span className="muted" data-no-i18n>{` · ${part.subtype}`}</span> : null}
        {part.author ? <span className="muted" data-no-i18n>{` · ${part.author}${part.license ? `, ${part.license}` : ''}`}</span> : null}
      </div>
      {part.parameters != null && (
        <p className="small">{t('Parameters that come with the type')}: <span data-no-i18n>{`${part.carried ?? 0} / ${part.parameters}`}</span>{left ? <span className="muted" data-no-i18n>{` (${t('left out')}: ${left.hidden} ${t('hidden')}, ${left.attributes} ${t('Archicad attributes')}, ${left.arrays} ${t('arrays')})`}</span> : null}</p>
      )}
      {part.notes?.map((n) => <p key={n} className="small muted">{n}</p>)}
      {part.formulas?.length ? (
        <div className="archicad-parts-table">
          <table>
            <thead><tr><th>Parameter</th><th data-no-i18n>GDL</th><th>Lapin formula</th></tr></thead>
            <tbody>
              {part.formulas.map((f) => (
                <tr key={f.parameter} data-testid="archicad-part-formula">
                  <td data-no-i18n>{f.parameter}</td>
                  <td data-no-i18n><code>{f.gdl}</code></td>
                  <td>{f.lapin ? <code data-no-i18n>{f.lapin}</code> : <span className="muted">{f.why}</span>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : part.kind !== 'unread' ? <p className="small muted">Its scripts work out none of its parameters.</p> : null}
    </div>
  );
}

export function LibraryPartsDialog() {
  const close = () => useUi.setState({ dialog: null });
  const { report, selected, made, skipped, nameMap } = useLibraryParts();
  const frameOn = useDialogFrames((st) => st.newFrame);
  const [search, setSearch] = useState('');
  if (!report) return null;
  const makes = report.parts.filter((p) => p.makes);
  const chosen = report.parts.find((p) => p.name === selected) ?? null;
  const mapName = nameMap ? (nameMap.trimStart().startsWith('{') ? t('your name map') : nameMap.split(/[\\/]/).pop()) : null;
  if (frameOn) {
    const outcome = (p: PartReport) => (p.makes ? t(partOutcome(p)) : partOutcome(p));
    return (
      <DialogFrame id="archicadParts" title="Archicad library parts" onClose={close}
        rail={[{ id: 'parts', label: 'Library part', icon: <Boxes size={15} /> }]}
        browser={() => (
          <FrameBrowser id="archicadParts" label="Library part" items={report.parts.map((p) => ({ id: p.name, label: p.name, group: p.makes ? t('In Lapin') : undefined, note: outcome(p), swatch: p.preview ? 'center / cover url(' + p.preview + ')' : undefined }))}
            selected={selected} onSelect={(name) => useLibraryParts.setState({ selected: name })} search={search} onSearch={setSearch} searchLabel="Find a part" itemTestId="archicad-part" empty="No part matches."
            footer={<p className="small">{t('Library parts that can become Lapin types')}: <span data-no-i18n>{`${makes.length} / ${report.files}`}</span></p>} />
        )}
        centre={(
          <div className="dframe-panel" data-testid="archicad-library-parts">
            {chosen ? <Formulas part={chosen} /> : <p className="muted small">Choose a library part: what it becomes in Lapin, its formulas and why not.</p>}
            {made && <p className="small" data-testid="archicad-parts-made">{t('Made')}: <span data-no-i18n>{made.map((m) => m.name).join(', ')}</span></p>}
            {skipped.map((s) => <p key={s.name} className="small muted" data-no-i18n>{`${s.name}: ${s.why}`}</p>)}
            <p className="muted small">Read without Archicad. Lapin does not run GDL's scripts: an object's body comes with its elements, received from Archicad or by IFC.</p>
            <p className="small">
              {mapName ? <>{t('Name map')}: <span data-no-i18n>{mapName}</span> <button type="button" className="link" onClick={() => void setNameMap(null)}>Forget</button></> : null}
            </p>
          </div>
        )}
        footer={(
          <ActionBar>
            <button type="button" className="btn" onClick={() => void pickLibraryParts(true)} data-action="archicad-parts-add">Add library parts…</button>
            <button type="button" className="btn" onClick={() => void pickNameMap()} title="A name map of yours (lapin-archicad-name-map), read before Lapin's">Name map…</button>
            {makes.length > 0 && !made && <button type="button" className="btn primary" data-action="archicad-parts-load" onClick={() => void loadLibraryParts()}>Load into the project's types</button>}
            <button type="button" className={made ? 'btn primary' : 'btn'} onClick={close}>Close</button>
          </ActionBar>
        )} />
    );
  }

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog archicad-parts-dialog" role="dialog" aria-label="Archicad library parts" data-testid="archicad-library-parts" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Archicad library parts</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="small">{t('Library parts that can become Lapin types')}: <span data-no-i18n>{`${makes.length} / ${report.files}`}</span></p>
          <div className="archicad-parts-table">
            <table>
              <thead><tr><th /><th>Library part</th><th>In Lapin</th><th>Size</th><th className="num">Parameters</th><th className="num">Formulas</th></tr></thead>
              <tbody>
                {report.parts.map((p) => (
                  <tr key={p.file + p.name} className={p.name === selected ? 'selected' : undefined} data-testid="archicad-part" onClick={() => useLibraryParts.setState({ selected: p.name })}>
                    <td className="archicad-part-preview">{p.preview ? <img src={p.preview} alt="" width={28} height={28} /> : null}</td>
                    <td data-no-i18n>{p.name}</td>
                    <td>{p.makes ? t(partOutcome(p)) : <span className="muted">{partOutcome(p)}</span>}</td>
                    <td data-no-i18n>{p.size ?? ''}</td>
                    <td className="num">{p.carried ?? ''}</td>
                    <td className="num" data-no-i18n>{formulaCount(p)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {chosen ? <Formulas part={chosen} /> : null}
          {made && <p className="small" data-testid="archicad-parts-made">{t('Made')}: <span data-no-i18n>{made.map((m) => m.name).join(', ')}</span></p>}
          {skipped.map((s) => <p key={s.name} className="small muted" data-no-i18n>{`${s.name}: ${s.why}`}</p>)}
          <p className="muted small">Read without Archicad. Lapin does not run GDL's scripts: an object's body comes with its elements, received from Archicad or by IFC.</p>
          <p className="small">
            {mapName ? <>{t('Name map')}: <span data-no-i18n>{mapName}</span> <button type="button" className="link" onClick={() => void setNameMap(null)}>Forget</button></> : null}
          </p>
        </div>
        <DialogFooter>
          <button type="button" onClick={() => void pickLibraryParts(true)} data-action="archicad-parts-add">Add library parts…</button>
          <button type="button" onClick={() => void pickNameMap()} title="A name map of yours (lapin-archicad-name-map), read before Lapin's">Name map…</button>
          <span className="grow" />
          <button type="button" className={made ? 'btn primary' : 'btn'} onClick={close}>Close</button>
          {makes.length > 0 && !made && <button type="button" className="btn primary" data-action="archicad-parts-load" onClick={() => void loadLibraryParts()}>Load into the project's types</button>}
        </DialogFooter>
      </div>
    </div>
  );
}
