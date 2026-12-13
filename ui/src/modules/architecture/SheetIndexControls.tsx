/**
 * The sheet index's own settings in its toolbar (in-app idea #300, decision 3320): grouped by discipline or one list, the
 * disciplines' order (names or codes, „A, P, M, E, G”), the columns, and the kinds of drawing left out (shop drawings).
 */

import { useEffect, useRef, useState, type ReactNode } from 'react';
import { execute, useSession } from '../../engine/session';
import { useEngineQuery } from '../../engine/useEngineQuery';
import { groupedByDiscipline, orderText, parseOrder, shownColumns, toggleColumn, toggleKind, type SheetIndexOptions } from './sheetIndex';

/** A chip that opens a list of checkboxes under it, closed by a click elsewhere. */
function Menu({ label, title, on, testId, children }: { label: string; title: string; on: boolean; testId: string; children: ReactNode }) {
  const [open, setOpen] = useState(false);
  const box = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (!open) return;
    const away = (e: PointerEvent) => { if (!box.current?.contains(e.target as Node)) setOpen(false); };
    window.addEventListener('pointerdown', away);
    return () => window.removeEventListener('pointerdown', away);
  }, [open]);
  return (
    <div className="takeoff-kinds" ref={box}>
      <button type="button" className={`chip${on ? ' on' : ''}`} title={title} data-testid={testId} onClick={() => setOpen(!open)}>{label}</button>
      {open && <div className="menu takeoff-kinds-menu" role="menu">{children}</div>}
    </div>
  );
}

export function SheetIndexControls({ id, props }: { id: string; props: Record<string, unknown> }) {
  const version = useSession((s) => s.version);
  const o = useEngineQuery<SheetIndexOptions>('schedule.sheetOptions', {}, [id], [version]);
  const update = (args: Record<string, unknown>) => void execute('architecture.updateSchedule', { id, ...args });
  const grouped = groupedByDiscipline(props.groupBy);
  const defaults = o?.defaultColumns ?? [];
  const columns = shownColumns(props.sheetColumns, defaults);
  const excluded = Array.isArray(props.excludeKinds) ? props.excludeKinds.map(String) : [];
  return <>
    <label className="chip" title="A heading for each discipline, its sheets under it" data-testid="sheet-index-grouped">
      <input type="checkbox" checked={grouped} onChange={(e) => update({ groupBy: e.target.checked ? null : [] })} />
      By discipline
    </label>
    {grouped && (
      <input key={orderText(props.disciplineOrder)} className="sheet-index-order" defaultValue={orderText(props.disciplineOrder)} data-testid="sheet-index-order"
        placeholder={o?.disciplines.map((d) => d.code).join(', ') || 'A, S, M'}
        title="The disciplines' order: their names or codes, separated by commas (A, P, M, E, G); the others follow"
        onKeyDown={(e) => { if (e.key === 'Enter') (e.target as HTMLInputElement).blur(); }}
        onBlur={(e) => { const next = parseOrder(e.target.value); if (orderText(next) !== orderText(props.disciplineOrder)) update({ disciplineOrder: next }); }} />
    )}
    {o && (
      <Menu label={`Columns (${columns.length})`} title="The columns the index shows" on={Array.isArray(props.sheetColumns)} testId="sheet-index-columns">
        {o.columns.map((c) => (
          <label key={c.id} className="field-line">
            <input type="checkbox" checked={columns.includes(c.id)} data-column={c.id}
              onChange={() => update({ sheetColumns: toggleColumn(props.sheetColumns, c.id, defaults) })} />
            {/* Named as the index prints them (a module's table prints its columns in English). */}
            <span data-no-i18n>{c.label}</span>
          </label>
        ))}
      </Menu>
    )}
    {o && (
      <Menu label={excluded.length ? `Left out (${excluded.length})` : 'Every kind'} title="Kinds of drawing the index leaves out (shop drawings, details)" on={excluded.length > 0} testId="sheet-index-kinds">
        {o.kinds.map((k) => (
          <label key={k.id} className="field-line">
            <input type="checkbox" checked={!excluded.includes(k.id)} data-kind={k.id} onChange={() => update({ excludeKinds: toggleKind(props.excludeKinds, k.id) })} />
            <span>{k.name}</span><span className="muted small" data-no-i18n> · {k.count}</span>
          </label>
        ))}
      </Menu>
    )}
  </>;
}
