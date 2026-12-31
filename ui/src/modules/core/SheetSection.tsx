/**
 * A sheet in the inspector: its discipline (the browser's set it sits in), its title block (the project's default or one of
 * its own, decision 340) and its title block fields: the usual ones, then every other {sheet.*} field its title block uses
 * (forum 90), each empty one showing greyed what prints instead (the project information's, the project's name, today's date).
 * None (blank sheet) draws the paper with no frame and no title block (decision 993, forum topic 346): the user draws their own.
 * Its print colours (forum topic 611): the project's default, or Colour, Greyscale or Black lines of its own.
 */

import { useEffect, useState } from 'react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { t as tr } from '../../i18n';
import { DisciplinePicker } from './DisciplinePicker';
import { BLANK, listTitleBlocks, setSheetTitleBlock, type TbList } from './titleBlocks/titleBlocks';
import { titleBlocksDialog } from './titleBlocks/TitleBlocksDialog';
import { VIEW_LEVEL_MODES, viewDatumPatch } from '../../shell/levelDatum';
import { PRINT_COLOURS, printColourLabel, projectPrintColour, setPrintColour, setProjectPrintColour, sheetPrintColour, type PrintColour } from './printColours';
import { UseForNew } from '../../shell/UseForNew';

/** A field the sheet types for its title block: its own value, and what prints when it is left empty. */
export interface SheetTbField { key: string; label: string; value?: string | null; otherwise?: string | null }

// The revision and the status are set by an issue (Manage → Issue…) and may be typed; the phase is the design stage the sheet belongs to.
// Shown until the engine says which fields the sheet's title block uses.
const FIELDS: SheetTbField[] = [['project', 'Project'], ['client', 'Client'], ['drawnBy', 'Drawn by'], ['checkedBy', 'Checked by'], ['date', 'Date'], ['phase', 'Phase'], ['revision', 'Revision'], ['status', 'Status']]
  .map(([key, label]) => ({ key, label }));

export function SheetSection({ node }: { node: NodeDto }) {
  const tb = (node.props.titleBlock as Record<string, string> | undefined) ?? {};
  const version = useSession((s) => s.version);
  const [blocks, setBlocks] = useState<TbList | null>(null);
  useEffect(() => { void listTitleBlocks().then(setBlocks); }, [version]);
  const [fields, setFields] = useState<SheetTbField[] | null>(null);
  useEffect(() => {
    let live = true;
    void query<{ fields: SheetTbField[] }>('sheet.titleBlockFields', { id: node.id }).then((r) => { if (live && r) setFields(r.fields); });
    return () => { live = false; };
  }, [node.id, version]);
  const own = typeof node.props.titleBlockId === 'string' ? node.props.titleBlockId : '';
  const def = blocks?.items.find((b) => b.id === blocks.default);
  const projectMode = projectPrintColour(useSession((s) => s.nodes));
  return (
    <dl className="fields">
      <dt title="The browser files the sheet under this discipline's set">Discipline</dt>
      <dd><DisciplinePicker node={node} /></dd>
      <dt title="The sheet's own title block, or the project's default (Manage → Title blocks…)">Title block</dt>
      <dd className="row">
        <select value={own} disabled={!node.editable} data-field="sheet-title-block" onChange={(e) => void setSheetTitleBlock(node.id, e.target.value || null)}>
          <option value="">{`${tr('Project default')} (${def?.name ?? tr('Lapin standard')})`}</option>
          <option value={BLANK}>None (blank sheet)</option>
          {(blocks?.items ?? []).filter((b) => b.id !== BLANK).map((b) => <option key={b.id} value={b.id} data-no-i18n>{b.name}</option>)}
        </select>
        <button type="button" className="btn mini" title="Edit the title blocks: Manage → Title blocks…" aria-label="Edit the title blocks: Manage → Title blocks…" data-field="sheet-title-blocks"
          onClick={() => { titleBlocksDialog.open = (own !== BLANK && own) || blocks?.default || null; useUi.setState({ dialog: 'titleBlocks' }); }}>…</button>
      </dd>
      <dt title="The paper new sheets take: this sheet's size and orientation, kept with the project">New sheets</dt>
      <dd className="row" data-field="sheet-paper-for-new">
        <span className="muted small"><span data-no-i18n>{`${String(node.props.paper ?? 'A1')} · `}</span><span>{node.props.orientation === 'portrait' ? 'portrait' : 'landscape'}</span></span>
        <UseForNew field="sheetPaper" value={node.props.paper === 'custom' ? null : String(node.props.paper ?? 'A1')}
          with={{ sheetOrientation: node.props.orientation === 'portrait' ? 'portrait' : 'landscape' }} testId="sheet-use-for-new" />
      </dd>
      <dt title="How the sheet prints its colours, on screen, in Print, the PDF and the DXF alike: as drawn, every colour its grey, or coloured lines and texts black with fills grey">Print colours</dt>
      <dd className="row">
        <select value={sheetPrintColour(node)} disabled={!node.editable} data-field="sheet-color-mode" onChange={(e) => void setPrintColour(node.id, e.target.value as PrintColour | '')}>
          <option value="">{`${tr('Project default')} (${tr(printColourLabel(projectMode))})`}</option>
          {PRINT_COLOURS.map(([k, label]) => <option key={k} value={k}>{label}</option>)}
        </select>
        <button type="button" className="btn mini" data-field="sheet-color-mode-default" disabled={!node.editable || (sheetPrintColour(node) || projectMode) === projectMode}
          title="Make this sheet's print colours the project's default, for every sheet that keeps the default and for new sheets"
          onClick={() => void setProjectPrintColour((sheetPrintColour(node) || projectMode) as PrintColour)}>Make default</button>
      </dd>
      <dt title="How every view placed on the sheet writes its levels: each view keeps it, and may change it again">Levels in its views</dt>
      <dd>
        <select value="" disabled={!node.editable} data-field="sheet-level-datum" onChange={(e) => { if (e.target.value) void execute('view.levelDatum', viewDatumPatch({ sheet: node.id }, e.target.value === 'project' ? '' : e.target.value)); }}>
          <option value="">Set every view…</option>
          <option value="project">as the project's</option>
          {VIEW_LEVEL_MODES.map(([k, label]) => <option key={k} value={k}>{label}</option>)}
        </select>
      </dd>
      {(fields ?? FIELDS).map(({ key, label, otherwise }) => (
        <span key={key} style={{ display: 'contents' }}>
          {/* A field of the title block's own is named by its key, as typed in the designer. */}
          <dt title={`{sheet.${key}}`} {...(label === key ? { 'data-no-i18n': true } : {})}>{label}</dt>
          <dd><input key={`${node.id}${key}${tb[key] ?? ''}`} defaultValue={tb[key] ?? ''} disabled={!node.editable} data-field={`sheet-tb-${key}`}
            placeholder={otherwise ?? ''} data-no-i18n
            onBlur={(e) => e.target.value !== (tb[key] ?? '') && void execute('sheet.titleBlock', { id: node.id, fields: { [key]: e.target.value } })} /></dd>
        </span>
      ))}
    </dl>
  );
}
