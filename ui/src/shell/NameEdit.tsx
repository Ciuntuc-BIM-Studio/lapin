import { useRef, useState } from 'react';
import { execute } from '../engine/session';
import { isGuest, useShare } from '../engine/share';
import { readOnlyRole, renameCommit } from './viewRename';

/** Whether this session cannot rename: a guest who joined to look (an editor guest's element.rename goes through AllowedRemote). */
export function useRenameReadOnly(): boolean {
  const role = useShare((s) => s.welcome?.role);
  return readOnlyRole(isGuest(), role);
}

/** What a finished edit does: element.rename {id, name} (one undo step; the engine's refusal shows as the app's error). */
export function commitRename(id: string, oldName: string, typed: string | null): void {
  const name = typed === null ? null : renameCommit(oldName, typed);
  if (name) void execute('element.rename', { id, name });
}

/** A name being typed in place: Enter or blur keeps it, Escape leaves the old one (the commit rules are renameCommit's). */
export function NameEdit({ value, onDone, label = 'Name' }: { value: string; onDone: (typed: string | null) => void; label?: string }) {
  const [v, setV] = useState(value);
  const done = useRef(false);
  const finish = (keep: boolean) => { if (done.current) return; done.current = true; onDone(keep ? v : null); };
  return (
    <input className="name-edit" autoFocus value={v} maxLength={120} aria-label={label} data-no-i18n data-testid="name-edit"
      onChange={(e) => setV(e.target.value)} onFocus={(e) => e.currentTarget.select()} onBlur={() => finish(true)}
      onClick={(e) => e.stopPropagation()} onDoubleClick={(e) => e.stopPropagation()} onPointerDown={(e) => e.stopPropagation()}
      onKeyDown={(e) => { e.stopPropagation(); if (e.key === 'Enter') finish(true); else if (e.key === 'Escape') finish(false); }} />
  );
}
