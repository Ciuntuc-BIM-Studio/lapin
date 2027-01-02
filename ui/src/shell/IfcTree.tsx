/**
 * The IFC tab of the browser: the model as the classic IFC explorer shows it
 * (storey → class → type → element), with one level more under an element:
 * its construction (the representation the file gave an imported element,
 * Lapin's own parameters for a native one), its openings and their fills.
 * A click selects; a storey's row makes it the current level; a right-click on an element selects it and offers Hide, Isolate,
 * Show all and Zoom to it, as the 3D view's menu does. Lapin's own elements (an excavation, a hardscape) are listed by their
 * class's name.
 */

import { useMemo, useState } from 'react';
import { ChevronDown, ChevronRight } from 'lucide-react';
import { select, useUi } from '../app/store';
import { useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { describeItem, ifcTree, lapinElementClasses, ownParameters, type TreeElement } from './ifcTreeModel';
import { openContextMenu } from './ContextMenu';
import { temporaryItems, zoomSelectionItems } from './selectionMenu';

const KEY = 'lapin.ifcTree.open';
function loadOpen(): Set<string> {
  try { return new Set(JSON.parse(localStorage.getItem(KEY) ?? '[]') as string[]); } catch { return new Set(); }
}

/** What the rows read of the tree's state: its unfolded rows, the selection, the filter. */
interface TreeCtx { open: Set<string>; toggle: (id: string) => void; selected: Set<string>; q: string }

// The rows are components of their own, not made inside the tree's render: a component made there is a new one each render,
// so every row was taken down and built again on each selection or change (docs/plan-performance.md, S1.9).
function Fold({ ctx, id, label, count, on, onPick, onMenu, depth, children, force, element }: { ctx: TreeCtx; id: string; label: React.ReactNode; count?: number; on?: boolean; onPick?: () => void; onMenu?: (e: React.MouseEvent) => void; depth: number; children: React.ReactNode; force?: boolean; element?: string }) {
  const isOpen = force || ctx.open.has(id);
  return (
    <div className="ifc-node">
      <div className={`ifc-row${on ? ' on' : ''}`} style={{ paddingInlineStart: 8 + depth * 14 }} onContextMenu={onMenu} data-ifc-element={element}>
        <button type="button" className="icon mini fold" title={isOpen ? 'Collapse' : 'Expand'} aria-label={isOpen ? 'Collapse' : 'Expand'} onClick={() => ctx.toggle(id)}>{isOpen ? <ChevronDown size={12} /> : <ChevronRight size={12} />}</button>
        <button type="button" className="ifc-label" onClick={onPick ?? (() => ctx.toggle(id))}>{label}</button>
        {count != null && <span className="count">{count}</span>}
      </div>
      {isOpen && children}
    </div>
  );
}

function Leaf({ label, depth, on, onPick, muted }: { label: React.ReactNode; depth: number; on?: boolean; onPick?: () => void; muted?: boolean }) {
  return (
    <div className={`ifc-row leaf${on ? ' on' : ''}${muted ? ' muted' : ''}`} style={{ paddingInlineStart: 8 + depth * 14 + 18 }}>
      <button type="button" className="ifc-label" onClick={onPick} disabled={!onPick}>{label}</button>
    </div>
  );
}

/** The element selected (unless it already is, with others), then Hide, Isolate, Show all and Zoom for the selection. */
function elementMenu(e: React.MouseEvent, id: string) {
  e.preventDefault();
  if (!useUi.getState().selected.includes(id)) select(id);
  const items = [...temporaryItems(), ...zoomSelectionItems()];
  if (items.length) openContextMenu(e.clientX, e.clientY, items);
}

function Element({ ctx, e, depth }: { ctx: TreeCtx; e: TreeElement; depth: number }) {
  const n = e.node;
  const imported = e.shape.length > 0;
  const params = imported ? [] : ownParameters(n);
  return (
    <Fold ctx={ctx} id={'e:' + n.id} depth={depth} on={ctx.selected.has(n.id)} onPick={() => select(n.id)} onMenu={(ev) => elementMenu(ev, n.id)} element={n.id} label={<><span className="ifc-name">{n.name}</span><span className="ifc-id">{n.id.slice(0, 6)}</span></>} force={!!ctx.q && !ctx.open.has('e:' + n.id) ? false : undefined}>
      {imported && (
        <Fold ctx={ctx} id={'s:' + n.id} depth={depth + 1} label={<span className="ifc-kind">Construction (IFC)</span>} count={e.shape.length}>
          {e.shape.map((item, i) => <Leaf key={i} depth={depth + 2} label={describeItem(item)} muted />)}
        </Fold>
      )}
      {!imported && params.length > 0 && (
        <Fold ctx={ctx} id={'p:' + n.id} depth={depth + 1} label={<span className="ifc-kind">Construction (Lapin)</span>} count={params.length}>
          {params.map(([k, v]) => <Leaf key={k} depth={depth + 2} label={<><span className="ifc-key">{k}</span> {v}</>} muted />)}
        </Fold>
      )}
      {e.openings.length > 0 && (
        <Fold ctx={ctx} id={'o:' + n.id} depth={depth + 1} label={<span className="ifc-kind">Openings</span>} count={e.openings.length}>
          {e.openings.map(({ opening, fill }) => (
            <Leaf key={opening.id} depth={depth + 2} on={ctx.selected.has(fill?.id ?? opening.id)} onPick={() => select(fill?.id ?? opening.id)}
              label={fill ? <>{fill.type.replace(/^Ifc/, '')} · {fill.name}</> : <>Opening · {opening.name}</>} />
          ))}
        </Fold>
      )}
    </Fold>
  );
}

export function IfcTree() {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const selected = useUi((s) => s.selected);
  const selectedSet = useMemo(() => new Set(selected), [selected]);
  const storeyId = useUi((s) => s.storeyId);
  const [open, setOpen] = useState<Set<string>>(loadOpen);
  const [filter, setFilter] = useState('');
  const classes = useSession((s) => s.info?.nodeTypes);
  const lapin = useMemo(() => lapinElementClasses(classes), [classes]);
  const tree = useMemo(() => ifcTree({ nodes, relations }, lapin), [nodes, relations, lapin]);
  const toggle = (id: string) => {
    const next = new Set(open);
    if (next.has(id)) next.delete(id); else next.add(id);
    setOpen(next);
    try { localStorage.setItem(KEY, JSON.stringify([...next])); } catch { /* a convenience only */ }
  };
  const q = filter.trim().toLowerCase();
  const matches = (n: NodeDto) => !q || n.name.toLowerCase().includes(q) || n.type.toLowerCase().includes(q) || n.id.toLowerCase().includes(q) || !!lapin.get(n.type)?.toLowerCase().includes(q);

  const ctx: TreeCtx = { open, toggle, selected: selectedSet, q };

  return (
    <div className="ifc-tree">
      <input className="filter" placeholder="Filter by name, class or id" value={filter} onChange={(e) => setFilter(e.target.value)} />
      {tree.map((st) => {
        const sid = 'st:' + (st.node?.id ?? 'none');
        return (
          <Fold ctx={ctx} key={sid} id={sid} depth={0} count={st.count} on={!!st.node && st.node.id === storeyId}
            onPick={st.node ? () => useUi.setState({ storeyId: st.node!.id, selection: st.node!.id, selected: [st.node!.id] }) : undefined}
            label={<strong>{st.name}</strong>} force={!!q || undefined}>
            {st.classes.map((c) => {
              const visibleTypes = c.types.map((t) => ({ ...t, elements: t.elements.filter((e) => matches(e.node) || (t.node && matches(t.node))) })).filter((t) => t.elements.length > 0);
              if (visibleTypes.length === 0) return null;
              const cid = `${sid}:${c.cls}`;
              return (
                <Fold ctx={ctx} key={cid} id={cid} depth={1} count={c.count} label={c.label ? <span title={c.cls}>{c.label}</span> : c.cls} force={!!q || undefined}>
                  {visibleTypes.map((t) => (
                    <Fold ctx={ctx} key={t.id} id={`${cid}:${t.id}`} depth={2} count={t.elements.length} on={!!t.node && selectedSet.has(t.node.id)}
                      onPick={t.node ? () => select(t.node!.id) : undefined} label={<span className="ifc-type">{t.name}</span>} force={!!q || undefined}>
                      {t.elements.map((e) => <Element ctx={ctx} key={e.node.id} e={e} depth={3} />)}
                    </Fold>
                  ))}
                </Fold>
              );
            })}
          </Fold>
        );
      })}
    </div>
  );
}
