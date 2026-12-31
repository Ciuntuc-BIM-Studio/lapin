/** The Edit, Project and Tools menus beside File (shell/menus.ts holds what they list). */

import { Fragment, useRef } from 'react';
import { bindingText, useBindings } from '../app/commands';
import { useSession } from '../engine/session';
import { isGuest, useShare } from '../engine/share';
import { t } from '../i18n';
import { useMenuOpen } from './openMenu';
import { MENUS, menuGroups, type MenuId, type MenuItem } from './menus';

/** Arrow keys, Home and End move between a menu's entries; Escape closes it (the same for the mouse and the keyboard). */
function moveFocus(e: React.KeyboardEvent<HTMLElement>): void {
  const items = Array.from(e.currentTarget.querySelectorAll<HTMLElement>('[role="menuitem"]:not(:disabled)'));
  if (!items.length) return;
  const at = items.indexOf(document.activeElement as HTMLElement);
  const next = e.key === 'ArrowDown' ? (at + 1) % items.length : e.key === 'ArrowUp' ? (at <= 0 ? items.length - 1 : at - 1) : e.key === 'Home' ? 0 : e.key === 'End' ? items.length - 1 : -1;
  if (next < 0) return;
  e.preventDefault();
  items[next].focus();
}

function Entry({ item, step, onRun }: { item: MenuItem; step: string | null; onRun: (f: () => unknown) => void }) {
  const keys = item.keys ? bindingText(item.keys).split(', ')[0] : '';
  const doc = useSession.getState().doc;
  const off = ((item.id === 'app.undo' || item.id === 'app.undoHistory') && !doc?.canUndo) || ((item.id === 'app.redo' || item.id === 'app.redoHistory') && !doc?.canRedo) || (item.id === 'app.adjustLast' && !doc?.adjust?.params.length);
  return (
    <button type="button" role="menuitem" data-menu-command={item.id} disabled={off} onClick={() => onRun(item.run)}>
      <span>{item.label}{step && <span className="muted small" data-no-i18n> {step}</span>}</span>
      {keys && <kbd data-no-i18n>{keys}</kbd>}
    </button>
  );
}

/** One menu of the top bar; hidden when the edition or the participant leaves it nothing. */
export function TopMenu({ menu }: { menu: MenuId }) {
  const { open, set: setOpen, hover } = useMenuOpen(menu);
  const ref = useRef<HTMLDivElement>(null);
  useBindings();
  const doc = useSession((s) => s.doc);
  const role = useShare((s) => s.welcome?.role);
  const who = isGuest() ? (role === 'editor' ? 'editor' : 'viewer') : 'host';
  const groups = menuGroups(menu, who);
  if (groups.length === 0) return null;
  const run = (f: () => unknown) => { setOpen(false); void f(); };
  const show = (on: boolean, focus = false) => { setOpen(on); if (on && focus) setTimeout(() => ref.current?.querySelector<HTMLElement>('[role="menuitem"]:not(:disabled)')?.focus(), 0); };
  return (
    <span className="menu-host" data-menu-of={menu} onKeyDown={(e) => { if (open && e.key === 'Escape') { setOpen(false); (ref.current?.previousElementSibling as HTMLElement | null)?.focus(); } }}>
      <button type="button" className={`tab${open ? ' on' : ''}`} aria-haspopup="menu" aria-expanded={open} onClick={() => show(!open)} onMouseEnter={hover}
        onKeyDown={(e) => { if (e.key === 'ArrowDown') { e.preventDefault(); show(true, true); } }}>{t(MENUS[menu].label)}</button>
      {open && (
        <div className="menu" role="menu" ref={ref} onMouseLeave={() => setOpen(false)}
          onKeyDown={moveFocus}>
          {groups.map((g, i) => (
            <Fragment key={i}>
              {i > 0 && <div className="menu-sep" role="separator" />}
              {g.map((item) => <Entry key={item.id} item={item} onRun={run} step={item.id === 'app.undo' ? doc?.undoLabel ?? null : item.id === 'app.redo' ? doc?.redoLabel ?? null : null} />)}
            </Fragment>
          ))}
        </div>
      )}
    </span>
  );
}
