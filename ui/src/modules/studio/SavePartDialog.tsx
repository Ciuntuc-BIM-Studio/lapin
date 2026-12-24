/** Save as part (docs/plan-unified-modelling.md §4.6, stage U7): the name, the IFC class, what each thing selected becomes, and whether to keep the originals. */

import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { backdropClose } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { t as tr } from '../../i18n';
import { tp } from '../../viewport/cad/prompts';
import { cadLog } from '../../viewport/cad/session';
import { useFamilies } from './families/familyApi';
import { IFC_CLASSES, className } from './families/familyModel';
import { freeName2 } from './families/FamilyTools';
import { extras, partFromSelectionArgs, savePartInfoArgs, type SavePartInfo, type SavedPart } from './savePartModel';
import { useSavePart } from './savePart';

const KIND: Record<'body' | 'cut' | 'member', string> = { body: 'Body of the part', cut: 'Cut out of the part', member: 'Part member' };

export function SavePartDialog() {
  const request = useSavePart((s) => s.request);
  const { families } = useFamilies();
  const [name, setName] = useState('');
  const [cls, setCls] = useState('');
  const [keep, setKeep] = useState(false);
  const [info, setInfo] = useState<SavePartInfo | null>(null);
  const [busy, setBusy] = useState(false);
  const close = () => { useSavePart.setState({ request: null }); useUi.setState({ dialog: null }); };

  useEffect(() => { if (!name && families) setName(freeName2(families.map((f) => f.name))); }, [families]); // eslint-disable-line react-hooks/exhaustive-deps
  // What the engine says of the selection: its items and what each becomes, the class of the first solid, or why it cannot be a part.
  useEffect(() => {
    if (!request) return;
    let live = true;
    void query<SavePartInfo>('studio.savePartInfo', savePartInfoArgs({ ids: request.ids, name: '', ifcClass: '', origin: request.origin })).then((r) => {
      if (!live) return;
      setInfo(r ?? { refused: useSession.getState().error ?? tr('The selection cannot be saved as a part.') });
      if (r?.ifcClass) setCls((c) => c || r.ifcClass!);
    });
    return () => { live = false; };
  }, [request]);
  if (!request) return null;

  const refused = info?.refused;
  const ready = !!info && !refused && !busy;
  const classes = cls && !IFC_CLASSES.includes(cls) ? [cls, ...IFC_CLASSES] : IFC_CLASSES;
  const go = async () => {
    if (!ready) return;
    setBusy(true);
    const r = await execute('studio.partFromSelection', partFromSelectionArgs({ ids: request.ids, name: name || tr('Part'), ifcClass: cls, keep, origin: request.origin })) as SavedPart | null;
    setBusy(false);
    if (!r?.id) { notify(useSession.getState().error ?? 'The part could not be saved.'); return; }
    useUi.setState({ selected: [r.id], selection: r.id });
    const { fixed, notes } = extras(r);
    const says = [tp('Saved as the part {0}.', name.trim() || tr('Part'))];
    if (fixed.length) says.push(tp('Kept as fixed bodies (their shape could not be read back as a sketch): {0}', fixed.join(', ')));
    says.push(...notes);
    notify(says.join(' '));
    says.forEach(cadLog);
    close();
  };
  const origin = request.origin ? `${request.origin[0].toFixed(3)}, ${request.origin[1].toFixed(3)}` : null;
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div data-enter="own" className="dialog tpl-save" role="dialog" aria-label="Save as part" data-dialog="save-part" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Save as part</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <label className="doc-info-row"><span className="muted small">Name</span>
            <input autoFocus value={name} onChange={(e) => setName(e.target.value)} data-field="sp-name" data-no-i18n onKeyDown={(e) => { if (e.key === 'Enter') void go(); }} /></label>
          <label className="doc-info-row"><span className="muted small">IFC class</span>
            <select value={cls} onChange={(e) => setCls(e.target.value)} data-field="sp-class">{classes.map((c) => <option key={c} value={c} data-no-i18n>{className(c)} ({c})</option>)}</select></label>
          <p className="muted small" data-field="sp-origin">{origin ? `${tr('Origin')}: ${origin}` : tr('Origin: the lowest corner of the selection')}</p>
          <label className="row"><input type="checkbox" checked={keep} onChange={(e) => setKeep(e.target.checked)} data-field="sp-keep" />Keep the originals</label>
          {refused ? <p className="small warn" role="alert" data-field="sp-refused" data-no-i18n>{refused}</p> : (
            <div className="small" data-field="sp-items">
              {(info?.items ?? []).map((i) => (
                <div key={i.id} data-item={i.id} data-as={i.as} className="row"><span data-no-i18n>{i.name}</span><span className="grow" /><span className="muted">{KIND[i.as]}</span></div>
              ))}
            </div>
          )}
          <p className="muted small">{keep ? 'The originals stay where they are, and the part is placed over them.' : 'One placed part replaces them, in one undo step. The first solid keeps its GlobalId.'}</p>
        </div>
        <footer className="dialog-foot">
          <span className="grow" />
          <button type="button" className="btn" onClick={close}>Cancel</button>
          <button type="button" className="btn primary" disabled={!ready} onClick={() => void go()} data-field="sp-go">Save as part</button>
        </footer>
      </div>
    </div>
  );
}
