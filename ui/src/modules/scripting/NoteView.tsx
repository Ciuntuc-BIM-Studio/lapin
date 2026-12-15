/**
 * The Note view (docs/plan-python-notebook-2.md §2 and stage 6, decision 3513): the notebook as a reviewer reads it. Markdown
 * rendered, each code cell folded to its first line with Show code, reference cells as a short list, result cells in full,
 * calc cells' lines with their values (decision 3506), prompt cells hidden. Make a document turns the same notebook into a document that prints (store.ts `makeDocument`).
 */

import { useState } from 'react';
import { ChevronDown, ChevronRight, Crosshair } from 'lucide-react';
import { Markdown } from '../../assistant/Markdown';
import { useLang } from '../../i18n';
import { ResultCell } from './ResultCell';
import { CalcLines } from './CalcCell';
import { noteItems } from './note';
import { useScripting } from './store';

export function NoteView() {
  useLang((x) => x.lang);
  const cells = useScripting((s) => s.cells);
  const active = useScripting((s) => s.activeCellId);
  const [shown, setShown] = useState<ReadonlySet<string>>(new Set());
  const items = noteItems(cells);
  const toggle = (id: string) => setShown((s) => { const n = new Set(s); if (n.has(id)) n.delete(id); else n.add(id); return n; });
  return (
    <div className="nb-cells nb-note" data-field="notebook-note">
      {items.length === 0 && <p className="muted small">Nothing to read yet: write notes in text cells and results with lapin.out.</p>}
      {items.map((it) => {
        switch (it.kind) {
          case 'markdown':
            return <div key={it.id} className="nb-note-md nb-md-preview" data-cell-id={it.id}><Markdown text={it.text} /></div>;
          case 'code': {
            const open = shown.has(it.id);
            return (
              <div key={it.id} className={`nb-note-code${open ? ' open' : ''}`} data-cell-id={it.id}>
                <button type="button" className="link small" data-action="nb-note-show-code" onClick={() => toggle(it.id)}>
                  {open ? <ChevronDown size={12} /> : <ChevronRight size={12} />} <span>{open ? 'Hide code' : 'Show code'}</span>
                </button>
                {!open && <code className="muted small" data-no-i18n>{it.first}{it.lines > 1 ? ' …' : ''}</code>}
                {open && <pre className="nb-note-pre" data-no-i18n>{it.code}</pre>}
              </div>
            );
          }
          case 'refs':
            return (
              <div key={it.id} className="nb-note-refs" data-cell-id={it.id}>
                <span className="muted small"><Crosshair size={11} /> References</span>
                <ul data-no-i18n>
                  {it.refs.map((r) => <li key={r.name}><code>{r.name}</code> · {r.kind}{r.kind === 'elements' ? ` (${r.count})` : ''}{r.part ? ` · ${r.part}` : ''}</li>)}
                </ul>
              </div>
            );
          case 'calc': {
            const cell = cells.find((c) => c.id === it.id);
            return cell ? <div key={it.id} className="nb-note-calc nb-calc" data-cell-id={it.id}><CalcLines cell={cell} /></div> : null;
          }
          case 'result': {
            const index = cells.findIndex((c) => c.id === it.id);
            const cell = cells[index];
            return cell ? <ResultCell key={it.id} cell={cell} index={index} total={cells.length} active={active === it.id} /> : null;
          }
          default:
            return null;
        }
      })}
    </div>
  );
}
