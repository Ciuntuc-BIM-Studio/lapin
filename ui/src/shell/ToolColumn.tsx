/**
 * The tool column (docs/plan-archicad-interface.md, A3; a provisional name): the ribbon's tools in a column at the window's left edge,
 * grouped by function (Select, Design, Document, Organise: `toolColumn.ts`). It has no list of its own: it reads the ribbon's tabs, so a
 * module's new tool, a tool the user hid with the ⚙ and a pulldown all appear as the ribbon has them, and a tool is pressed with the
 * ribbon's `pressTool`, so what it asks next stays where it always was (the command line, the options bar). A group opens to show its
 * tools, a section of it likewise; the tool on is marked, and the ribbon is untouched. Right-click a tool: the ribbon's menu (My tools,
 * the floating toolbar).
 */

import { ChevronDown, ChevronRight } from 'lucide-react';
import { useMemo } from 'react';
import { useUi } from '../app/store';
import { bindingText, useBindings } from '../app/commands';
import { useHiddenTools } from '../app/hiddenTools';
import { usePrefs } from '../app/prefs';
import { useSession } from '../engine/session';
import type { ToolDef } from '../platform/module';
import { useToolTick } from '../platform/modules';
import { columnIcon, columnToolIcon, type ColumnIconName } from '../icons/column';
import { useRibbonTabs } from './Ribbon';
import { toolDragProps, toolMenu } from './MyToolsBand';
import { pressTool, shownPulldownTool, usePulldownActive } from './pulldown';
import { openContextMenu } from './ContextMenu';
import { columnGroups, columnToolKey, sectionOpen, type ColumnGroup } from './columnGroups';
import { setColumnSection, setToolColumnOpen, toggleColumnGroup, useToolColumn, useToolColumnShown } from './toolColumnState';

const GROUP_ICON: Record<string, ColumnIconName> = { select: 'groupSelect', design: 'groupDesign', document: 'groupDocument', organise: 'groupOrganise' };

export function ToolColumn() {
  const shown = useToolColumnShown();
  const { own } = useRibbonTabs();
  const hidden = useHiddenTools((h) => h.ids);
  const tool = useUi((s) => s.tool);
  const openGroups = useToolColumn((s) => s.groups);
  const chosen = useToolColumn((s) => s.sections);
  const pulldownLast = usePulldownActive();
  // A tool with kinds (Opening) shows the icon of the kind it puts now; a change of kind ticks this.
  useToolTick((s) => s.n);
  // A tool that works for some selections only (`enabled`) is asked again as the selection or the model changes, as in the ribbon.
  useUi((s) => s.selected);
  useSession((s) => s.version);
  useBindings();
  usePrefs();
  const groups = useMemo(() => columnGroups(own, new Set(hidden)), [own, hidden]);
  if (!shown || !groups.length) return null;

  const menu = (e: React.MouseEvent) => {
    if ((e.target as HTMLElement).closest('.col-tool')) return;
    e.preventDefault();
    openContextMenu(e.clientX, e.clientY, [{ label: 'Hide the tool column', onSelect: () => setToolColumnOpen(false) }]);
  };
  const on = (tl: ToolDef) => tool === tl.id || !!tl.items?.some((x) => x.id === tool);
  const tip = (g: ColumnGroup, tl: ToolDef) => {
    const shownTool = tl.items?.length ? shownPulldownTool(tl, tool, pulldownLast) : tl;
    const key = columnToolKey(shownTool, bindingText(shownTool.id));
    const from = g.origin[tl.id];
    return `${shownTool.label}${key ? ` — ${key}` : ''}${from ? ` · ${from}` : ''}`;
  };

  return (
    <nav className="tool-column" aria-label="Tool column" data-testid="tool-column" onContextMenu={menu}>
      {groups.map((g) => {
        const isOpen = openGroups.includes(g.id);
        const GIcon = columnIcon(GROUP_ICON[g.id]);
        const holdsActive = !!tool && g.sections.some((s) => s.tools.some((t) => on(t)));
        return (
          <section key={g.id} className={`col-group${isOpen ? ' open' : ''}`} data-col-group={g.id}>
            <button type="button" className={`col-head${holdsActive ? ' within' : ''}`} aria-expanded={isOpen} title={`${g.label}`} onClick={() => toggleColumnGroup(g.id)}>
              <GIcon size={20} /><span className="col-head-label">{g.label}</span>
              {isOpen ? <ChevronDown size={11} aria-hidden /> : <ChevronRight size={11} aria-hidden />}
            </button>
            {isOpen && g.sections.map((s, i) => {
              const secOpen = sectionOpen(g, i, chosen, tool);
              return (
                <div key={s.key} className="col-section" role="group" aria-label={s.label} data-col-section={s.key}>
                  <button type="button" className="col-sec-head" aria-expanded={secOpen} title={s.label} onClick={() => setColumnSection(s.key, !secOpen)}>
                    {secOpen ? <ChevronDown size={9} aria-hidden /> : <ChevronRight size={9} aria-hidden />}<span>{s.label}</span>
                  </button>
                  {secOpen && (
                    <div className="col-tools">
                      {s.tools.map((tl) => {
                        const shownTool = tl.items?.length ? shownPulldownTool(tl, tool, pulldownLast) : tl;
                        const Icon = columnToolIcon(shownTool.id, shownTool.icon, shownTool.mode?.());
                        const off = tl.enabled ? !tl.enabled() : false;
                        return (
                          <button type="button" key={tl.id} className={`col-tool${on(tl) ? ' on' : ''}`} disabled={off} aria-pressed={on(tl)} aria-label={shownTool.label} title={tip(g, tl)}
                            data-tip-tool={shownTool.id} data-pulldown={tl.items?.length ? tl.id : undefined}
                            onClick={(e) => pressTool(tl, e.currentTarget)} {...toolDragProps(tl.id)} onContextMenu={(e) => toolMenu(e, tl)}>
                            <Icon size={18} strokeWidth={1.5} />
                            {tl.items?.length && !tl.split ? <ChevronDown className="pulldown-mark" size={8} strokeWidth={2} aria-hidden /> : null}
                          </button>
                        );
                      })}
                    </div>
                  )}
                </div>
              );
            })}
          </section>
        );
      })}
    </nav>
  );
}
