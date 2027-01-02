/**
 * Parts in the Library (docs/plan-parts-editor.md §4): under „In the project”, the project's parts as cards with a small picture
 * drawn from `studio.partPreview`'s edges, each with Place, Open in Parts editor, Duplicate and Save to library; a New part button
 * that makes one and opens the editor on it. The kept .lapinpart files are in „From the libraries”, with the same picture.
 */

import { useEffect, useState } from 'react';
import { Copy, Eraser, HardDriveDownload, MapPin, PencilRuler, Plus, Trash2 } from 'lucide-react';
import { notify } from '../../../app/store';
import { execute, useSession } from '../../../engine/session';
import { t as tr } from '../../../i18n';
import { registerCatalogKind } from '../../../shell/catalogKinds';
import { PartPicture } from '../../../shell/PartPicture';
import { previewFamily, useFamilies } from '../families/familyApi';
import { wireframe, type FamilyDto } from '../families/familyModel';
import { startPlacingPart } from '../families/FamilyTools';
import { saveToLibrary } from '../PartsEditorBar';
import { editPartOfType } from './partEditing';
import { editPartInWindow, newPart, partWindowsHere } from './partWindow';
import { pictureKey } from './partPictureModel';
import { purgeParts, removePart, unusedParts } from './removePart';

type Wire = ReturnType<typeof wireframe>;
const cache = new Map<string, Wire | null>();

/** A part's picture, asked of the engine when its definition changes (kept by what the definition says, not by every change of the model). */
function usePartPicture(f: FamilyDto): Wire | null | undefined {
  const key = pictureKey(f.id, f.raw);
  const [wire, setWire] = useState<Wire | null | undefined>(() => cache.get(key));
  useEffect(() => {
    if (cache.has(key)) { setWire(cache.get(key)); return; }
    let live = true;
    void previewFamily({ id: f.id }).then((r) => {
      const w = 'bodies' in r && r.bodies.length ? wireframe(r.bodies, 120, 84, 6) : null;
      cache.set(key, w);
      if (live) setWire(w);
    });
    return () => { live = false; };
  }, [key, f.id]);
  return wire;
}

const problem = () => { const e = useSession.getState().error; if (e) notify(e); return !!e; };

function PartCard({ f, all }: { f: FamilyDto; all: FamilyDto[] }) {
  const wire = usePartPicture(f);
  const [busy, setBusy] = useState(false);
  const run = async (what: () => Promise<unknown>) => { setBusy(true); try { await what(); } finally { setBusy(false); } };
  return (
    <div className="catalog-card part-card" data-part-card={f.name} title={f.name}>
      <button type="button" className="part-card-main" data-action="part-card-place" onClick={() => startPlacingPart(f.id)}>
        <span className="catalog-thumb"><PartPicture picture={wire} size={64} /></span>
        <span className="catalog-text">
          <span className="catalog-name" data-no-i18n>{f.name}</span>
          <span className="muted small">{f.uses > 0 ? `${f.uses} ${tr(f.uses === 1 ? 'object' : 'objects')}` : tr('Not placed yet')}</span>
        </span>
      </button>
      <span className="part-card-actions">
        <button type="button" className="icon mini" data-action="part-place" title="Place it" aria-label="Place" onClick={() => startPlacingPart(f.id)}><MapPin size={13} /></button>
        <button type="button" className="icon mini" data-action="part-open" disabled={busy} title="Edit part: open it in the Parts editor window" aria-label="Edit part" onClick={() => void run(() => editPartInWindow(f.id))}><PencilRuler size={13} /></button>
        <button type="button" className="icon mini" data-action="part-duplicate" disabled={busy} title="Duplicate" aria-label="Duplicate"
          onClick={() => void run(async () => { await execute('studio.duplicatePart', { id: f.id }); problem(); })}><Copy size={13} /></button>
        <button type="button" className="icon mini" data-action="part-save-library" disabled={busy} title="Save to library: keep it on this computer" aria-label="Save to library" onClick={() => void run(() => saveToLibrary(f.id, f.name))}><HardDriveDownload size={13} /></button>
        <button type="button" className="icon mini" data-action="part-delete" disabled={busy} title="Delete it from the project (in use: another part takes its place)" aria-label="Delete" onClick={() => void run(async () => { await removePart(f, all); problem(); })}><Trash2 size={13} /></button>
      </span>
    </div>
  );
}

/** The project's parts as cards, and New part. */
export function PartsCatalog() {
  const { families, loaded } = useFamilies();
  const [busy, setBusy] = useState(false);
  // In the Parts editor window on a new part (stage P5, docs/plan-parts-editor-window.md §3); in place where no window opens, or when asked.
  const startNew = async (here = false) => {
    setBusy(true);
    try { await newPart((id) => editPartOfType(id), here); } finally { setBusy(false); }
  };
  return (
    <div className="catalog-parts" data-testid="catalog-parts">
      <div className="row">
        <button type="button" className="btn small" disabled={busy} data-action="part-new" title="A new part, opened in the Parts editor window" onClick={() => void startNew()}><Plus size={12} />New part…</button>
        {partWindowsHere() && <button type="button" className="btn small" disabled={busy} data-action="part-new-in-place" title="A new part edited here, in the project's view (Edit in place)" onClick={() => void startNew(true)}><PencilRuler size={12} />New in place</button>}
        {families.length > 0 && <button type="button" className="btn small" disabled={busy} data-action="parts-purge" title="Delete every part nothing uses: no object of it, no device type drawn with it" onClick={() => void purgeParts(unusedParts(families, useSession.getState().nodes)).then(problem)}><Eraser size={12} />Purge unused</button>}
      </div>
      {loaded && families.length === 0 && <p className="muted small pad">No parts yet: start a new one, or make one from a sketch (Draft → right-click).</p>}
      <div className="catalog-cards">{families.map((f) => <PartCard key={f.id} f={f} all={families} />)}</div>
      <p className="muted small pad">A click places it; open it in the Parts editor to change its sketches, bodies and parameters.</p>
    </div>
  );
}

/** Registered when Studio loads: the Library lists the parts under the same chips as the typed elements. */
export function registerPartsCatalog(): void {
  registerCatalogKind({ id: 'parts', label: 'Parts', Component: PartsCatalog });
}
