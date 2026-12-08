/**
 * Export selected objects (in-app report #238, WBLOCK's dialog; decisions 1212–1213): the format (IFC, the default, or DXF),
 * the file's name and its folder (Browse on the desktop), and how many objects go. The same engine export as the command
 * line's WBLOCK (viewport/wblock.ts). From File → Export and the right-click menu of a selection.
 * An IFC takes the options of File → Export IFC (GitHub issue #197, decision 1611): the same fields and the same options object
 * (IfcExportOptions.tsx), starting from the last used, less what only the whole project's file has (Bonsai's styles, the structural view).
 */

import { useEffect, useRef, useState } from 'react';
import { useUi } from '../../app/store';
import { isDesktop } from '../../engine/files';
import { Dialog } from '../../shell/Dialog';
import { IfcOptionFields, commitIfcOptions, ifcOptionArgs, ifcOptionsValid, startingIfcOptions } from './IfcExportOptions';
import { confirmOverwrite, exportSelection, joinPath, pickFolder, suggest, withExtension, type WblockFormat } from '../../viewport/wblock';

export function ExportSelectionDialog() {
  const selected = useUi((s) => s.selected);
  const desktop = isDesktop();
  const [format, setFormat] = useState<WblockFormat>('ifc');
  const [name, setName] = useState('');
  const [folder, setFolder] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [ifc, setIfc] = useState(startingIfcOptions);
  // The name typed by the user is kept when the format or the folder changes (only its extension follows the format).
  const edited = useRef(false);
  const close = () => useUi.setState({ dialog: null });

  const refresh = (f: WblockFormat, into: string | null) => {
    void suggest(f, into).then((s) => {
      if (!edited.current) setName(s.name);
      setFolder((now) => now ?? s.folder);
    });
  };
  useEffect(() => { refresh('ifc', null); }, []); // eslint-disable-line react-hooks/exhaustive-deps

  const choose = (f: WblockFormat) => {
    setFormat(f);
    if (edited.current) setName((n) => withExtension(n, f)); else refresh(f, folder);
  };
  const browse = async () => {
    const f = await pickFolder();
    if (!f) return;
    setFolder(f);
    if (!edited.current) void suggest(format, f).then((s) => setName(s.name));
  };
  const ready = selected.length > 0 && name.trim().length > 0 && (!desktop || !!folder) && !busy && (format !== 'ifc' || ifcOptionsValid(ifc));
  const go = async () => {
    const file = withExtension(name, format);
    setBusy(true);
    if (format === 'ifc') await commitIfcOptions(ifc);
    const options = format === 'ifc' ? ifcOptionArgs(ifc, true) : undefined;
    const target = desktop && folder ? { path: joinPath(folder, file), name: file } : { name: file };
    let done = await exportSelection(selected, format, target, false, options);
    // A file already there (decision 1560): replaced only when confirmed, else the dialog stays for another name.
    if (done === 'exists' && target.path && await confirmOverwrite(target.path)) done = await exportSelection(selected, format, target, true, options);
    setBusy(false);
    if (done === true) close();
  };

  return (
    <Dialog title="Export selected objects" onClose={close} testId="export-selection-dialog" footer={<>
      <span className="grow" />
      <button type="button" className="btn" onClick={close}>Cancel</button>
      <button type="button" className="btn primary" data-testid="export-selection-go" disabled={!ready} onClick={() => void go()}>Export</button>
    </>}>
      {selected.length === 0 ? <p className="muted">Nothing is selected: select the objects to export first.</p> : <>
        <p className="muted small"><span>Objects selected</span>: <b data-no-i18n data-testid="export-selection-count">{selected.length}</b></p>
        <span className="eyebrow">Format</span>
        <label className="field-line"><input type="radio" name="wblock-format" checked={format === 'ifc'} onChange={() => choose('ifc')} /> IFC: classes, GlobalIds, types, properties and materials</label>
        <label className="field-line"><input type="radio" name="wblock-format" checked={format === 'dxf'} onChange={() => choose('dxf')} /> DXF: the bodies as 3D faces, a layer per IFC class</label>
        <label className="field-line"><span className="eyebrow">File name</span>
          <input type="text" value={name} data-testid="export-selection-name" onChange={(e) => { edited.current = true; setName(e.target.value); }} />
        </label>
        {desktop && <div className="field-line">
          <span className="eyebrow">Folder</span>
          <span className="grow small" data-no-i18n data-testid="export-selection-folder">{folder ?? ''}</span>
          <button type="button" className="btn compact" onClick={() => void browse()}>Browse…</button>
        </div>}
        {desktop && !folder && <p className="muted small">The project is not saved yet: choose a folder.</p>}
        {format === 'ifc' && <>
          <span className="eyebrow">Options</span>
          <dl className="fields" data-testid="export-selection-ifc-options"><IfcOptionFields value={ifc} onChange={setIfc} selection /></dl>
        </>}
        <p className="muted small">A wall goes with its doors and windows; a door or window selected without its wall goes without the opening.</p>
      </>}
    </Dialog>
  );
}
