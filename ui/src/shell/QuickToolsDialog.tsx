/**
 * View → Quick tools… (decision 259): the quick slots of the current
 * workspace (the keys 1–9 start the first nine; the rail at the window's left
 * edge lists as many as are filled, decision 2430), and the general tools of the
 * right rail, each a tool chosen from the ribbon's tabs or empty, and the
 * modules' own set again; a tool that places typed elements takes one of the
 * project's types too (decision 260), else the tool's current one. The same as
 * dragging a ribbon tool onto a slot or a slot's right-click menu; applied at
 * once, kept for this user.
 */

import { useState } from 'react';
import { Plus, X } from 'lucide-react';
import { useUi } from '../app/store';
import { MAX_SLOTS, reach, SLOTS, useHotbars, type Slots } from '../app/hotbar';
import { usePrefs } from '../app/prefs';
import { useInterface, WORKSPACE_LABELS } from '../app/interface';
import { defaultHotbar, hotbarIds, putInRail, putInSlot, quickSlot, railIds, resetRail, resetSlots, ribbonTabs, typeSlot, typesOf } from '../platform/modules';
import { parseSlot } from '../app/hotbar';
import { useSession } from '../engine/session';
import type { ToolDef } from '../platform/module';
import { extraTools } from '../platform/extraTools';

/** The tools to choose from: each ribbon tab's, then the quick tools no tab has. */
export function choices(): { label: string; tools: ToolDef[] }[] {
  const seen = new Set<string>();
  const out: { label: string; tools: ToolDef[] }[] = [];
  const take = (label: string, tools: ToolDef[]) => {
    const fresh = tools.filter((t) => !seen.has(t.id) && (t.gesture || t.run));
    for (const t of fresh) seen.add(t.id);
    if (fresh.length) out.push({ label, tools: fresh });
  };
  take('Quick tools', defaultHotbar().filter((t) => !ribbonTabs().some((tab) => tab.groups.some((g) => [...g.tools, ...(g.small ?? [])].some((x) => x.id === t.id)))));
  for (const tab of ribbonTabs()) take(tab.label, tab.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])]));
  // A script's tools (decision 489, stage 4): in no tab, offered here.
  take('Scripts', extraTools());
  return out;
}

/** The rows a list shows: the first nine always (the keys), then up to the last filled slot and one empty, or as many as were asked for. */
export const rowsShown = (slots: Slots, asked: number, least: number): number => Math.min(MAX_SLOTS, Math.max(least, reach(slots) + 1, asked));

interface ListProps { slots: Slots; label: string; typed: boolean; least: number; put: (i: number, id: string | null) => void }

/** One list of slots: a select per slot (a type's select beside a typed tool), and a button to add one more. */
function SlotList({ slots, label, typed, least, put }: ListProps) {
  const [asked, setAsked] = useState(0);
  const groups = choices();
  const rows = rowsShown(slots, asked, least);
  return (
    <>
      <div className="quick-slots">
        {Array.from({ length: rows }, (_, i) => {
          const id = slots[i] ?? null;
          const q = quickSlot(id);
          const t = q?.tool ?? null;
          const types = typed ? typesOf(t) : [];
          return (
            <div className="quick-slot-row" key={i}>
              {typed && i < SLOTS ? <kbd data-no-i18n>{i + 1}</kbd> : <span />}
              <span className="quick-slot-icon">{t ? <t.icon size={18} strokeWidth={1.5} /> : null}</span>
              <select aria-label={`${label} ${i + 1}`} data-slot={i + 1} data-list={typed ? 'quick' : 'general'} value={parseSlot(id)?.tool ?? ''} onChange={(e) => put(i, e.target.value || null)}>
                <option value="">(empty)</option>
                {groups.map((g) => (
                  <optgroup key={g.label} label={g.label}>
                    {g.tools.map((tool) => <option key={tool.id} value={tool.id}>{tool.label}</option>)}
                  </optgroup>
                ))}
              </select>
              {typed && t?.typed
                ? <select aria-label={`Type of quick tool ${i + 1}`} data-slot-type={i + 1} className="quick-slot-type" value={q!.typeName ?? ''} onChange={(e) => typeSlot(i, e.target.value || null)}>
                    <option value="">The tool's current type</option>
                    {q!.typeName && !q!.typeId && <option value={q!.typeName} data-no-i18n>{q!.typeName} (not in this project)</option>}
                    {types.map((x) => <option key={x.id} value={x.name} data-no-i18n>{x.name}</option>)}
                  </select>
                : <span />}
            </div>
          );
        })}
      </div>
      {rows < MAX_SLOTS && <button type="button" className="btn small quick-slot-add" data-testid={`${typed ? 'quick' : 'general'}-slot-add`} onClick={() => setAsked(rows + 1)}><Plus size={13} /> <span>Add a slot</span></button>}
    </>
  );
}

export function QuickToolsDialog() {
  const hotbars = useHotbars();
  const workspace = useInterface((s) => s.workspace);
  useSession((s) => s.nodes);
  const byRole = usePrefs((p) => p.roleHotbars);
  const slots = hotbarIds(hotbars, workspace, byRole);
  const rail = railIds(hotbars);
  const close = () => useUi.setState({ dialog: null });
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Quick tools" onMouseDown={(e) => { if (e.target === e.currentTarget) close(); }}>
      <div className="dialog quick-tools-dialog">
        <header className="dialog-head">
          <span className="panel-title">Quick tools</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <p className="muted small"><span>The quick tools of the workspace</span> <b>{WORKSPACE_LABELS[workspace]}</b>. <span>The keys 1–9 start the first nine; the rail at the window’s left edge lists as many as you fill, as many as fit its height. Drag a tool from the ribbon onto a slot, or one slot onto another to swap them; right-click a slot for its menu.</span></p>
          <SlotList slots={slots} label="Quick tool" typed least={SLOTS} put={putInSlot} />
          <h3 className="quick-section">General tools</h3>
          <p className="muted small"><span>The rail at the window’s right edge, the same for every workspace: the tools every ribbon tab repeats (Move, Copy, Rotate, Array…).</span></p>
          <SlotList slots={rail} label="General tool" typed={false} least={1} put={putInRail} />
        </div>
        <footer className="dialog-foot">
          <button type="button" className="btn" onClick={resetSlots}>Reset to the edition's</button>
          <button type="button" className="btn" onClick={resetRail}>Reset the general tools</button>
          <span className="grow" />
          <button type="button" className="btn primary" onClick={close}>Done</button>
        </footer>
      </div>
    </div>
  );
}
