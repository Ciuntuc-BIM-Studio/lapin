/**
 * The ⚙ at the end of a ribbon tab's band (T1b, decision 2440): every tool of the tab, grouped as the ribbon groups them, a
 * pulldown with its variants under it, each with a checkbox (checked: shown). The list is one for the whole app (app/hiddenTools.ts)
 * and only the ribbon follows it: Commands…, the command line, the keys, My tools and the rails still reach a hidden tool.
 */

import { useState } from 'react';
import { ChevronDown, ChevronRight } from 'lucide-react';
import { Dialog } from './Dialog';
import { useUi } from '../app/store';
import { ribbonTabs } from '../platform/modules';
import { hiddenCount, resetHiddenTools, setToolsHidden, tabToolIds, useHiddenTools, useToolsDialogTab, visibleTool } from '../app/hiddenTools';
import type { ToolDef } from '../platform/module';

function Row({ tl, hidden, open, fold, query }: { tl: ToolDef; hidden: ReadonlySet<string>; open: boolean; fold: () => void; query: string }) {
  const variants = tl.items ?? [];
  const shown = visibleTool(tl, hidden) !== null;
  const partly = shown && variants.some((v) => hidden.has(v.id));
  const match = (x: ToolDef) => !query || x.label.toLowerCase().includes(query);
  const rows = variants.filter((v) => match(v) || match(tl));
  const expanded = variants.length > 0 && (open || (query !== '' && rows.length > 0));
  // Shown again, a pulldown comes back with all its variants.
  const toggle = () => setToolsHidden(shown ? [tl.id] : [tl.id, ...variants.map((v) => v.id)], shown);
  return (
    <>
      <div className="ribbon-tools-row">
        <button type="button" className={`fold${variants.length ? '' : ' none'}`} onClick={fold} aria-expanded={variants.length ? expanded : undefined} aria-label={`${tl.label}: variants`} tabIndex={variants.length ? 0 : -1}>
          {expanded ? <ChevronDown size={13} aria-hidden /> : <ChevronRight size={13} aria-hidden />}
        </button>
        <label>
          <input type="checkbox" checked={shown} ref={(el) => { if (el) el.indeterminate = partly; }} onChange={toggle} />
          <tl.icon size={14} strokeWidth={1.6} aria-hidden />{tl.label}
        </label>
      </div>
      {expanded && rows.map((v) => (
        <div className="ribbon-tools-row variant" key={v.id}>
          <label>
            <input type="checkbox" checked={!hidden.has(v.id)} onChange={() => setToolsHidden([v.id], !hidden.has(v.id))} />
            <v.icon size={14} strokeWidth={1.6} aria-hidden />{v.label}
          </label>
        </div>
      ))}
    </>
  );
}

export function RibbonToolsDialog() {
  const tabs = ribbonTabs();
  const asked = useToolsDialogTab((s) => s.tab);
  const [tabId, setTabId] = useState(() => (tabs.some((t) => t.id === asked) ? asked! : tabs[0]?.id ?? ''));
  const [query, setQuery] = useState('');
  const [folded, setFolded] = useState<Record<string, boolean>>({});
  const ids = useHiddenTools((s) => s.ids);
  const hidden = new Set(ids);
  const tab = tabs.find((t) => t.id === tabId) ?? tabs[0];
  const close = () => useUi.setState({ dialog: null });
  const q = query.trim().toLowerCase();
  const count = tab ? hiddenCount(tab, hidden) : 0;
  const groups = (tab?.groups ?? []).map((g) => ({
    label: g.label,
    tools: [...g.tools, ...(g.small ?? [])].filter((t) => !q || t.label.toLowerCase().includes(q) || (t.items ?? []).some((v) => v.label.toLowerCase().includes(q))),
  })).filter((g) => g.tools.length > 0);
  return (
    <Dialog title="Ribbon tools" onClose={close} className="ribbon-tools-dialog" dataDialog="ribbon-tools" testId="ribbon-tools"
      footer={<>
        <button type="button" className="btn" disabled={count === 0} onClick={() => tab && resetHiddenTools(tabToolIds(tab))}>Reset this tab</button>
        <button type="button" className="btn" disabled={ids.length === 0} onClick={() => resetHiddenTools()}>Reset all tabs</button>
        <span className="grow" />
        <button type="button" className="btn primary" onClick={close}>Done</button>
      </>}>
      <p className="muted small">Untick a tool to hide its button in the ribbon. A tool is hidden by its name in every tab that has it. It stays in Commands…, the command line, its keys, My tools and the side rails.</p>
      <div className="row" style={{ gap: 8, margin: '6px 0' }}>
        <label>Tab <select value={tab?.id} onChange={(e) => setTabId(e.target.value)}>{tabs.map((t) => <option key={t.id} value={t.id}>{t.label}</option>)}</select></label>
        <input type="search" value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Search the tools" aria-label="Search the tools" style={{ flex: 1 }} />
      </div>
      <div className="ribbon-tools-list" role="group" aria-label="Tools of the tab">
        {groups.map((g) => (
          <div key={g.label}>
            <div className="ribbon-tools-group">{g.label}</div>
            {g.tools.map((tl) => <Row key={tl.id} tl={tl} hidden={hidden} query={q} open={!!folded[`${g.label}|${tl.id}`]} fold={() => setFolded({ ...folded, [`${g.label}|${tl.id}`]: !folded[`${g.label}|${tl.id}`] })} />)}
          </div>
        ))}
        {groups.length === 0 && <p className="muted small">No tool matches.</p>}
      </div>
      <p className="muted small">Hidden in this tab: <span data-no-i18n>{count}</span></p>
    </Dialog>
  );
}
