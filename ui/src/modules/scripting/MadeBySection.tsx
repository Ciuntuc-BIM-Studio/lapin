/**
 * Made by a notebook (docs/plan-python-notebook-2.md, stage 2): an element a notebook cell's last run made says so in its
 * Properties, the notebook and the cell, as the engine answers it (`scripting.madeBy`: what a module owns and builds again
 * itself is made by no cell); Open shows that notebook with the cell in front. Run again, that cell replaces it.
 */

import { useEffect, useState } from 'react';
import { Code2 } from 'lucide-react';
import { notify } from '../../app/store';
import { query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { dirty, NEW_SCRIPT, openPanel, openProjectScript, openScript, projectScript, projectScripts, setActiveCell, useScripting } from './store';

export interface MadeBy { source: string; cell: string | null; script: string }

const OUTPUTS = 'LapinScriptOutputs';
const index = new WeakMap<Map<string, NodeDto>, Set<string>>();

/** The ids the notebooks' records say a run made, read once per change of the model (the section's cheap test before it asks). */
export function madeIds(nodes: Map<string, NodeDto>): Set<string> {
  const had = index.get(nodes);
  if (had) return had;
  const ids = new Set<string>();
  for (const n of nodes.values()) {
    if (n.type !== OUTPUTS || !Array.isArray(n.props.created)) continue;
    for (const x of n.props.created) if (Array.isArray(x) && typeof x[0] === 'string') ids.add(x[0]);
  }
  index.set(nodes, ids);
  return ids;
}

/** Where the notebook is: one of the project's scripts, or one of the user's own files; null for a notebook never saved. */
export function sourceKind(source: string): { kind: 'project' | 'mine'; name: string } | null {
  if (source.startsWith('project:')) return { kind: 'project', name: source.slice('project:'.length) };
  if (source.startsWith('mine:')) return { kind: 'mine', name: source.slice('mine:'.length) };
  return null;
}

/** The notebook that made it opened, the cell in front; another notebook with unsaved edits is never replaced. */
export async function openMadeBy(m: MadeBy): Promise<void> {
  const where = sourceKind(m.source);
  if (!where) { notify('It was made by a notebook that was never saved: it cannot be opened again.'); return; }
  const s = useScripting.getState();
  const open = where.kind === 'project' ? projectScripts().find((p) => p.name === where.name) : null;
  if (where.kind === 'project' && !open) { notify('The project has no such script any more.'); return; }
  const showing = where.kind === 'project' ? s.projectId === open!.id : !s.projectId && s.file === where.name;
  if (!showing) {
    const mine = s.projectId ? projectScript(s.projectId) : null;
    if (mine ? mine.code !== s.code : dirty(s) && s.code !== NEW_SCRIPT) { notify('The notebook has unsaved changes: save it first, then open this one.'); await openPanel(); return; }
    if (open) openProjectScript(open.id); else await openScript(where.name);
  }
  await openPanel();
  if (m.cell && useScripting.getState().cells.some((c) => c.id === m.cell)) setActiveCell(m.cell);
  else if (m.cell) notify('The cell that made it is no longer in the notebook.');
}

export function MadeBySection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const [made, setMade] = useState<MadeBy | null>(null);
  useEffect(() => {
    let live = true;
    void query<MadeBy | null>('scripting.madeBy', { id: node.id }).then((r) => { if (live) setMade(r ?? null); });
    return () => { live = false; };
  }, [node.id, nodes]);
  if (!made) return null;
  return (
    <p className="row small pad" data-testid="made-by">
      <Code2 size={12} />
      <span className="grow"><span>Made by the notebook</span> <b data-no-i18n>{made.script || made.source}</b>{made.cell && <>, <span>cell</span> <b data-no-i18n>{made.cell}</b></>}</span>
      <button type="button" className="btn mini" data-action="made-by-open" title="Open the notebook at that cell: run again, it replaces what it made" onClick={() => void openMadeBy(made)}>Open</button>
    </p>
  );
}
