/**
 * The merged selection toolbar (docs/plan-ui-consistency.md, U3; forum topic 661): a short helper by the object. The fixed
 * commands first, always in the same order (Move, Copy, Rotate, Mirror, Delete, Properties by default), a divider, then the tools
 * suggested from what the user did before (Suggest tools, learned on this computer, never sent); a command in the fixed part is never
 * suggested again. A command that does not apply is not there. Right-click it to add, remove, reorder, put a divider or reset.
 */

import { Copy, CopyCheck, Eye, EyeOff, FlipHorizontal2, Maximize, Move, PanelRight, RotateCw, Trash2, Wrench } from 'lucide-react';
import type { ReactNode } from 'react';
import { useUi } from '../app/store';
import { usePanels, showOverlay } from '../app/panels';
import { bindingText, runCommand } from '../app/commands';
import { useSession } from '../engine/session';
import { usePrefs, setPrefs } from '../app/prefs';
import { activate, allTools, findTool } from '../platform/modules';
import { hideHere, isolateHere } from '../viewport/viewTemporary';
import { openContextMenu, type MenuItem } from './ContextMenu';
import { BAR_DEFAULT, BAR_DIVIDER, barCommands, barOf, drawnBar, isDefaultBar, moved, withAdded, withDividerAfter, withoutAt } from '../app/selectionBar';
import { currentModifyToolIds } from './modifyMenu';
import { useSuggested } from './RibbonRail';
import { pressTool } from './pulldown';
import { t } from '../i18n';

type Icon = typeof Move;
interface BarItem { id: string; label: string; icon: Icon; run: () => void; danger?: boolean }

/** The commands that are not tools: their button, and the keys they show. */
const BUILTIN: Record<string, Omit<BarItem, 'id'>> = {
  'app.delete': { label: 'Delete', icon: Trash2, run: () => runCommand('app.delete'), danger: true },
  'app.propsOverlay': { label: 'Properties', icon: PanelRight, run: () => showOverlay('props') },
  'app.eyedropper': { label: 'Pick & create similar', icon: CopyCheck, run: () => runCommand('app.eyedropper') },
  'view.isolate': { label: 'Isolate', icon: Eye, run: isolateHere },
  'view.hide': { label: 'Hide', icon: EyeOff, run: hideHere },
  'app.zoomSelection': { label: 'Zoom selection', icon: Maximize, run: () => runCommand('app.zoomSelection') },
};
const TOOL_ICON: Record<string, Icon> = { 'modify.move': Move, 'modify.copy': Copy, 'modify.rotate': RotateCw, 'modify.mirror': FlipHorizontal2 };

function itemOf(id: string): BarItem | null {
  const b = BUILTIN[id];
  if (b) return { id, ...b };
  const tool = findTool(id);
  if (!tool) return null;
  return { id, label: tool.label, icon: (TOOL_ICON[id] ?? tool.icon ?? Wrench) as Icon, run: () => activate(tool) };
}

/** What can be added to the bar: the built-in commands and the Modify tools. */
export function addable(): BarItem[] {
  const ids = [...Object.keys(BUILTIN), ...allTools().filter((x) => x.id.startsWith('modify.')).map((x) => x.id)];
  return [...new Set(ids)].map(itemOf).filter((x): x is BarItem => !!x);
}

/** Whether an item applies to the selection now: the Modify tools by the selection and the view, Delete by being editable, Properties while its panel is closed. */
function applies(id: string, modify: ReadonlySet<string>, editable: boolean, propsOpen: boolean): boolean {
  if (id.startsWith('modify.')) return modify.has(id);
  if (id === 'app.delete') return editable;
  if (id === 'app.propsOverlay') return !propsOpen;
  return !!itemOf(id);
}

const keysOf = (id: string): string => bindingText(id).split(', ')[0] || findTool(id)?.shortcut || '';

export function SelectionBar({ tag }: { tag: ReactNode }) {
  const saved = usePrefs((p) => p.selectionBar);
  const suggestOn = usePrefs((p) => p.suggestTools);
  const selected = useUi((s) => s.selected);
  useUi((s) => s.view);
  const propsOpen = usePanels((p) => p.propsOpen);
  const nodes = useSession((s) => s.nodes);
  const items = barOf(saved);
  const modify = new Set(currentModifyToolIds());
  const editable = selected.length > 0 && selected.every((id) => nodes.get(id)?.editable);
  const drawn = drawnBar(items, (id) => applies(id, modify, editable, propsOpen));
  const suggested = useSuggested(barCommands(items), 4).filter((x) => x.id !== 'app.delete');
  if (!drawn.length && !(suggestOn && suggested.length)) return null;

  const save = (next: string[]) => setPrefs({ selectionBar: isDefaultBar(next) ? null : next });
  const menu = (e: React.MouseEvent, at: number | null) => {
    e.preventDefault();
    e.stopPropagation();
    const entries: MenuItem[] = [];
    if (at !== null) {
      const id = items[at];
      entries.push({ label: 'Move earlier', disabled: at === 0, onSelect: () => save(moved(items, at, -1)) });
      entries.push({ label: 'Move later', disabled: at === items.length - 1, onSelect: () => save(moved(items, at, 1)) });
      entries.push({ label: 'Add a divider after', onSelect: () => save(withDividerAfter(items, at)) });
      entries.push({ label: id === BAR_DIVIDER ? 'Remove the divider' : 'Remove from the toolbar', onSelect: () => save(withoutAt(items, at)) });
    }
    const more = addable().filter((x) => !items.includes(x.id));
    if (more.length) entries.push({ label: 'Add a command', submenu: more.map((x) => ({ label: x.label, onSelect: () => save(withAdded(items, x.id)) })), onSelect: () => undefined });
    entries.push({ label: 'Reset the toolbar', disabled: isDefaultBar(items), onSelect: () => save([...BAR_DEFAULT]) });
    openContextMenu(e.clientX, e.clientY, entries);
  };
  // The index of a drawn item in the saved list (a command may be absent from the drawing but present in the list).
  const indexOf = (id: string, nth: number) => { let seen = -1; for (let i = 0; i < items.length; i++) if (items[i] === id && ++seen === nth) return i; return -1; };
  const counts: Record<string, number> = {};
  return (
    <div data-overlay="sel-mini-bar" className="sel-mini-bar" role="toolbar" aria-label="Selection actions" data-testid="selection-mini-bar" onContextMenu={(e) => menu(e, null)}>
      {tag}
      {drawn.map((id, k) => {
        const nth = counts[id] = (counts[id] ?? -1) + 1;
        const at = indexOf(id, nth);
        if (id === BAR_DIVIDER) return <span key={`d${k}`} className="sel-mini-div" role="separator" data-testid="selection-divider" onContextMenu={(e) => menu(e, at)} />;
        const it = itemOf(id)!;
        const keys = keysOf(id);
        const label = t(it.label);
        return (
          <button type="button" key={`${id}${k}`} className={`icon mini${it.danger ? ' danger' : ''}`} title={keys ? `${label} — ${keys}` : label} aria-label={it.label} data-bar-item={id}
            onContextMenu={(e) => menu(e, at)} onClick={it.run}><it.icon size={13} /></button>
        );
      })}
      {suggestOn && suggested.length > 0 && (
        <>
          {drawn.length > 0 && drawn[drawn.length - 1] !== BAR_DIVIDER && <span className="sel-mini-div" role="separator" />}
          <span className="sel-mini-suggested" data-testid="selection-suggested" title={t('Suggested from what you did before')}>
            {suggested.map((tl) => (
              <button type="button" key={tl.id} className="icon mini" title={t(tl.label)} aria-label={tl.label} data-bar-suggested={tl.id} onClick={(e) => pressTool(tl, e.currentTarget)}><tl.icon size={13} /></button>
            ))}
          </span>
        </>
      )}
    </div>
  );
}
