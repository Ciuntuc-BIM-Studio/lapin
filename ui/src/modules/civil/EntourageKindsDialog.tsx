import { useEffect, useRef, useState } from 'react';
import { ImagePlus, Pipette, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { LengthField } from '../../shell/cells';
import { projectKinds } from './entourage';
import { groupHeight, hexOf, keyOut, nameOf, widthFor } from './billboardPicture';

const COLUMN = 110;
/** The largest side a picture is kept at (as a material's own image). */
const MAX = 2048;
/** The preview's largest side on the screen (px). */
const PREVIEW = 220;

/** The groups a picture kind is in: a car kind's rows are spaced and turned as cars. */
const GROUPS = [{ key: 'person', label: 'People' }, { key: 'car', label: 'Cars' }, { key: 'plant', label: 'Plants' }, { key: 'animal', label: 'Animals' }, { key: 'other', label: 'Other' }] as const;
/** How a kind's figures face the camera in 3D (a billboard, in-app idea #312). */
const FACES = [{ key: 'none', label: 'As placed' }, { key: 'upright', label: 'Turns to the camera' }, { key: 'camera', label: 'Faces the camera every way' }] as const;

interface Draft { name: string; bitmap: ImageBitmap; group: string; face: string; height: number; key: [number, number, number] | null; tolerance: number; picking: boolean }

/** The picture as it will be kept: at most MAX on its longer side, the key colour made see-through; a PNG. */
function pictureData(d: Draft): string {
  const scale = Math.min(1, MAX / Math.max(d.bitmap.width, d.bitmap.height));
  const c = document.createElement('canvas');
  c.width = Math.max(1, Math.round(d.bitmap.width * scale));
  c.height = Math.max(1, Math.round(d.bitmap.height * scale));
  const g = c.getContext('2d')!;
  g.drawImage(d.bitmap, 0, 0, c.width, c.height);
  if (d.key) {
    const img = g.getImageData(0, 0, c.width, c.height);
    keyOut(img.data, d.key, d.tolerance);
    g.putImageData(img, 0, 0);
  }
  const url = c.toDataURL('image/png');
  return url.slice(url.indexOf(',') + 1);
}

/**
 * Entourage kinds of the project's own (PR #21, decision 468) and billboards (in-app idea #312, decision 3727): each made from a
 * PNG or JPEG chosen or pasted (Ctrl+V), previewed, its name from the file's, its group's usual height, a colour of it made
 * see-through (picked on the preview, with a tolerance), and how its figures face the camera; its name, height, width, group and
 * facing edited afterwards. A kind its figures use, or its picture, is not deleted (the engine says how many figures use it).
 */
export function EntourageKindsDialog() {
  const nodes = useSession((s) => s.nodes);
  const kinds = projectKinds(nodes);
  const [busy, setBusy] = useState(false);
  const [draft, setDraft] = useState<Draft | null>(null);
  const canvas = useRef<HTMLCanvasElement>(null);
  const close = () => useUi.setState({ dialog: null });
  const update = (id: string, attrs: Record<string, unknown>) => void execute('element.update', { ids: [id], attrs });

  const take = async (blob: Blob, file?: string) => {
    try {
      const bitmap = await createImageBitmap(blob);
      setDraft({ name: nameOf(file), bitmap, group: 'person', face: 'upright', height: groupHeight('person'), key: null, tolerance: 24, picking: false });
    } catch {
      notify('The picture could not be read.');
    }
  };
  const choose = () => {
    const input = document.createElement('input');
    input.type = 'file';
    input.accept = 'image/png,image/jpeg';
    input.onchange = () => { const f = input.files?.[0]; if (f) void take(f, f.name); };
    input.click();
  };
  // A picture pasted while the dialog is open (a screenshot, an image copied from another program).
  useEffect(() => {
    const onPaste = (e: ClipboardEvent) => {
      const item = [...(e.clipboardData?.items ?? [])].find((i) => i.kind === 'file' && i.type.startsWith('image/'));
      const blob = item?.getAsFile();
      if (!blob) return;
      e.preventDefault();
      void take(blob);
    };
    window.addEventListener('paste', onPaste);
    return () => window.removeEventListener('paste', onPaste);
  }, []);
  // The preview: the picture on a checkerboard, the key colour taken out as it will be.
  useEffect(() => {
    const c = canvas.current;
    if (!c || !draft) return;
    const s = Math.min(1, PREVIEW / Math.max(draft.bitmap.width, draft.bitmap.height));
    c.width = Math.max(1, Math.round(draft.bitmap.width * s));
    c.height = Math.max(1, Math.round(draft.bitmap.height * s));
    const g = c.getContext('2d')!;
    g.drawImage(draft.bitmap, 0, 0, c.width, c.height);
    if (draft.key) {
      const img = g.getImageData(0, 0, c.width, c.height);
      keyOut(img.data, draft.key, draft.tolerance);
      g.putImageData(img, 0, 0);
    }
  }, [draft]);

  const pick = (e: React.MouseEvent<HTMLCanvasElement>) => {
    if (!draft?.picking || !canvas.current) return;
    const r = canvas.current.getBoundingClientRect();
    const sx = draft.bitmap.width / r.width, sy = draft.bitmap.height / r.height;
    const one = document.createElement('canvas');
    one.width = one.height = 1;
    const g = one.getContext('2d')!;
    g.drawImage(draft.bitmap, Math.floor((e.clientX - r.left) * sx), Math.floor((e.clientY - r.top) * sy), 1, 1, 0, 0, 1, 1);
    const [red, green, blue] = g.getImageData(0, 0, 1, 1).data;
    setDraft({ ...draft, key: [red, green, blue], picking: false });
  };

  const add = async () => {
    if (!draft) return;
    setBusy(true);
    try {
      const aspect = draft.bitmap.height / Math.max(1, draft.bitmap.width);
      await execute('civil.addEntourageKind', {
        data: pictureData(draft), mime: 'image/png', name: draft.name.trim() || 'Picture', height: draft.height, width: widthFor(draft.height, aspect),
        category: draft.group, ...(draft.face !== 'none' ? { face: draft.face } : {}),
      });
      setDraft(null);
    } catch {
      notify('The picture could not be read.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Entourage kinds">
      <div className="dialog" data-testid="entourage-kinds">
        <header className="dialog-head">
          <span className="panel-title">Entourage kinds</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <p className="muted small">A PNG with a see-through background stands as a cut-out; each figure of a kind takes its height and width. A billboard turns to the camera in 3D. Paste a picture (Ctrl+V) or add one from a file.</p>
          {draft && (
            <div className="billboard-draft" data-testid="billboard-draft" style={{ display: 'flex', gap: 12, alignItems: 'flex-start', marginBottom: 10 }}>
              <canvas ref={canvas} onClick={pick} data-testid="billboard-preview" title={draft.picking ? 'Click the colour to make see-through' : undefined}
                style={{ cursor: draft.picking ? 'crosshair' : 'default', background: 'repeating-conic-gradient(#ccc 0% 25%, #fff 0% 50%) 50% / 16px 16px', border: '1px solid var(--rule)' }} />
              <div style={{ display: 'grid', gap: 6, gridTemplateColumns: 'auto 1fr', alignItems: 'center', flex: 1 }}>
                <span className="small">Name</span>
                <input aria-label="Name" data-testid="billboard-name" value={draft.name} onChange={(e) => setDraft({ ...draft, name: e.target.value })} />
                <span className="small">Group</span>
                <select value={draft.group} data-testid="billboard-group" onChange={(e) => setDraft({ ...draft, group: e.target.value, height: groupHeight(e.target.value) })}>
                  {GROUPS.map((g) => <option key={g.key} value={g.key}>{g.label}</option>)}
                </select>
                <span className="small">Height</span>
                <LengthField metres={draft.height} min={0.2} max={40} title="Height" onCommit={(m) => { if (m != null) setDraft({ ...draft, height: m }); }} />
                <span className="small">In 3D</span>
                <select value={draft.face} data-testid="billboard-face" onChange={(e) => setDraft({ ...draft, face: e.target.value })}>
                  {FACES.map((f) => <option key={f.key} value={f.key}>{f.label}</option>)}
                </select>
                <span className="small">See-through</span>
                <span className="row" style={{ gap: 6, alignItems: 'center' }}>
                  <button type="button" className={`btn${draft.picking ? ' active' : ''}`} data-testid="billboard-pick" onClick={() => setDraft({ ...draft, picking: !draft.picking })} title="Pick a colour on the preview: it becomes see-through">
                    <Pipette size={13} /> {draft.key ? <span data-no-i18n style={{ display: 'inline-block', width: 12, height: 12, background: hexOf(...draft.key), border: '1px solid var(--rule)' }} /> : 'Pick a colour'}
                  </button>
                  {draft.key && <button type="button" className="btn" onClick={() => setDraft({ ...draft, key: null })}>None</button>}
                </span>
                {draft.key && <>
                  <span className="small">Tolerance</span>
                  <input type="range" min={0} max={120} value={draft.tolerance} aria-label="Tolerance" data-testid="billboard-tolerance" onChange={(e) => setDraft({ ...draft, tolerance: Number(e.target.value) })} />
                </>}
                <span />
                <span className="row" style={{ gap: 6 }}>
                  <button type="button" className="btn primary" disabled={busy} data-testid="billboard-add" onClick={() => void add()}>Add to the project</button>
                  <button type="button" className="btn" onClick={() => setDraft(null)}>Cancel</button>
                </span>
              </div>
            </div>
          )}
          {kinds.length === 0 ? <p className="muted small">No picture kinds yet.</p> : (
            <ul className="type-list">
              <li className="row muted small" style={{ alignItems: 'center', gap: 8 }}>
                <span className="grow">Name</span>
                <span style={{ width: COLUMN }}>Height</span>
                <span style={{ width: COLUMN }}>Width</span>
                <span style={{ width: COLUMN }}>Group</span>
                <span style={{ width: COLUMN }}>In 3D</span>
                <span style={{ width: 20 }} />
              </li>
              {kinds.map((k) => (
                <li key={k.id} className="row" style={{ alignItems: 'center', gap: 8 }}>
                  <input
                    className="grow"
                    aria-label="Name"
                    defaultValue={k.name}
                    onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== k.name) void execute('element.rename', { id: k.id, name: v }); }}
                  />
                  <LengthField metres={k.height} min={0.2} max={40} style={{ width: COLUMN }} title="Height"
                    onCommit={(m) => { if (m != null && m !== k.height) update(k.id, { height: m }); }} />
                  <LengthField metres={k.width} min={0.1} max={40} style={{ width: COLUMN }} title="Width"
                    onCommit={(m) => { if (m != null && m !== k.width) update(k.id, { width: m }); }} />
                  <select value={k.category} title="Group" style={{ width: COLUMN }} onChange={(e) => update(k.id, { category: e.target.value })}>
                    {GROUPS.map((g) => <option key={g.key} value={g.key}>{g.label}</option>)}
                  </select>
                  <select value={k.face} title="How its figures face the camera in 3D" style={{ width: COLUMN }} onChange={(e) => update(k.id, { face: e.target.value })}>
                    {FACES.map((f) => <option key={f.key} value={f.key}>{f.label}</option>)}
                  </select>
                  <button type="button" className="icon" title="Delete" aria-label="Delete" onClick={() => void execute('element.delete', { ids: [k.id] })}><Trash2 size={13} /></button>
                </li>
              ))}
            </ul>
          )}
        </div>
        <footer className="dialog-foot">
          <button type="button" className="btn" disabled={busy} onClick={choose}><ImagePlus size={14} /> Add picture…</button>
          <span className="grow" />
          <button type="button" className="btn primary" onClick={close}>Done</button>
        </footer>
      </div>
    </div>
  );
}
