/**
 * Selection overlay over the view:
 * - In Focus mode (panels hidden): editable card with the selection's first
 *   properties and All properties….
 * - In all other modes, when chosen (a Flow extra): a compact 1-row Contextual Mini-Toolbar (Move, Copy,
 *   Rotate, Create similar, Isolate, Hide, Delete) so common actions stay one
 *   click away without travelling to the ribbon (docs/plan-ux-game-like.md, P5).
 */

import { Copy, CopyCheck, Eye, EyeOff, Move, RotateCw, Trash2 } from 'lucide-react';
import { useUi } from '../app/store';
import { showOverlay, usePanels } from '../app/panels';
import { useInterface } from '../app/interface';
import { bindingText, runCommand, useBindings } from '../app/commands';
import { useSession } from '../engine/session';
import { mainFields } from './mainFields';
import { FieldRow } from './PropertiesPanel';
import { startCommand } from '../viewport/cad/session';
import { hideHere, isolateHere } from '../viewport/viewTemporary';
import { selectionTag } from './selectionTag';
import { usePrefs } from '../app/prefs';
import { findTool } from '../platform/modules';
import { Docked } from './OverlayDock';
import { SelectionBar } from './SelectionBar';
import { t } from '../i18n';

export function SelectionCard() {
  const hidden = useInterface((s) => s.parts.panels === 'hidden');
  const propsOpen = usePanels((p) => p.propsOpen);
  const overlay = usePanels((p) => p.overlay);
  const selection = useUi((s) => s.selection);
  const selected = useUi((s) => s.selected);
  const tool = useUi((s) => s.tool);
  const count = selected.length;
  const node = useSession((s) => (selection ? s.nodes.get(selection) : undefined));
  const info = useSession((s) => s.info);
  const miniBar = usePrefs((p) => p.selectionToolbar);
  const classic = usePrefs((p) => p.classicBars);
  useBindings();

  if (!node) return null;
  const cls = info?.nodeTypes.find((c) => c.type === node.type);
  const labelOf = (id: string) => { const n = useSession.getState().nodes.get(id); return n ? info?.nodeTypes.find((c) => c.type === n.type)?.label ?? n.type : ''; };
  const tag = selectionTag(selected.map(labelOf).filter(Boolean));

  // Focus mode: full mini-inspector card when properties panel is hidden.
  if (hidden && !propsOpen && overlay?.side !== 'props') {
    const fields = mainFields(cls?.fields, node.props);
    const keys = bindingText('app.propsOverlay').split(', ')[0];
    return (
      <Docked at="br" order={2}>
      <div data-overlay="sel-card" className="sel-card props" role="region" aria-label="Selection">
        <span className="eyebrow">{tag.kind === 'mixed' ? <span data-no-i18n>{count} {t('elements')}</span> : <span data-i18n-ctx="class">{cls?.label ?? node.type}</span>}{count > 1 ? ` · ${count} selected` : ''}</span>
        <span className="panel-title">{node.name}</span>
        {node.editable && fields.length > 0 && <dl className="fields">{fields.map((f) => <FieldRow key={f.key} node={node} field={f} />)}</dl>}
        <button type="button" className="link" onClick={() => showOverlay('props')}>All properties…{keys && <kbd data-no-i18n>{keys}</kbd>}</button>
      </div>
      </Docked>
    );
  }

  // Non-Focus modes: the compact floating mini-toolbar, a Flow extra (Preferences → General); not while a placing tool is on.
  if (!miniBar || tool) return null;
  const tagNode = (
    <span className="sel-mini-tag" title={tag.kind === 'mixed' ? tag.labels.map((l) => t(l)).join(', ') : undefined}>
      {tag.kind === 'mixed'
        ? <span data-no-i18n>{count} {t('elements')}</span>
        : <><span data-i18n-ctx="class">{cls?.label ?? node.type}</span>{count > 1 && <span className="muted" data-no-i18n> · {count}</span>}</>}
    </span>
  );
  // One toolbar: the fixed commands, a divider, the suggested ones (U3). The old arrangement (Interface → Classic bars) keeps the seven fixed buttons.
  if (!classic) return <Docked at="br" order={2}><SelectionBar tag={tagNode} /></Docked>;
  if (!node.editable) return null;
  // Each button's keys as the user has them bound (Keyboard shortcuts…), not as written here.
  const tip = (label: string, id: string) => { const keys = bindingText(id).split(', ')[0] || findTool(id)?.shortcut; return keys ? `${label} — ${keys}` : label; };
  return (
    <Docked at="br" order={2}>
    <div data-overlay="sel-mini-bar" className="sel-mini-bar" role="toolbar" aria-label="Selection actions" data-testid="selection-mini-bar">
      <span className="sel-mini-tag" title={tag.kind === 'mixed' ? tag.labels.map((l) => t(l)).join(', ') : undefined}>
        {tag.kind === 'mixed'
          ? <span data-no-i18n>{count} {t('elements')}</span>
          : <><span data-i18n-ctx="class">{cls?.label ?? node.type}</span>{count > 1 && <span className="muted" data-no-i18n> · {count}</span>}</>}
      </span>
      <button type="button" className="icon mini" title={tip('Move', 'modify.move')} aria-label="Move" onClick={() => void startCommand('MOVE')}><Move size={13} /></button>
      <button type="button" className="icon mini" title={tip('Copy', 'modify.copy')} aria-label="Copy" onClick={() => void startCommand('COPY')}><Copy size={13} /></button>
      <button type="button" className="icon mini" title={tip('Rotate', 'modify.rotate')} aria-label="Rotate" onClick={() => void startCommand('ROTATE')}><RotateCw size={13} /></button>
      <button type="button" className="icon mini" title={tip('Pick & create similar', 'app.eyedropper')} aria-label="Pick & create similar" onClick={() => runCommand('app.eyedropper')}><CopyCheck size={13} /></button>
      <button type="button" className="icon mini" title={tip('Isolate', 'view.isolate')} aria-label="Isolate" onClick={isolateHere}><Eye size={13} /></button>
      <button type="button" className="icon mini" title={tip('Hide', 'view.hide')} aria-label="Hide" onClick={hideHere}><EyeOff size={13} /></button>
      <button type="button" className="icon mini danger" title={tip('Delete', 'app.delete')} aria-label="Delete" onClick={() => runCommand('app.delete')}><Trash2 size={13} /></button>
    </div>
    </Docked>
  );
}
