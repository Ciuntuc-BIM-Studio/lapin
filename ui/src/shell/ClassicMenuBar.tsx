/**
 * The Classic menus (docs/plan-archicad-interface.md, A5; decision in docs/history.md): File, Edit, View, Design, Document, Options,
 * Window and Help as a menu bar, a part of the Info bar layout (off unless the user turns it on). Its content is shell/classicMenuModel.ts
 * (made of the commands, the File actions and the ribbon's tabs: nothing of its own). With "Menus instead of the ribbon"
 * the bar stands in the ribbon's own row and the ribbon's tabs and bands are not drawn (Ribbon.tsx); otherwise it is a band above the
 * ribbon (the layout's `aboveRibbon` slot).
 *
 * The pointer: a title clicked opens its menu, another title hovered while one is open opens that one; the menu stays open as the
 * pointer leaves it (report 387) until a command runs, Esc, or a click outside the menus.
 *
 * Keyboard: Alt and a letter of a menu's name opens it (the letter is underlined; one an Alt shortcut already has is not used),
 * ↑ ↓ move, → opens a submenu or goes to the next menu, ← closes it or goes to the previous one, Enter runs, Esc closes.
 */

import { Fragment, useEffect, useMemo } from 'react';
import { Check } from 'lucide-react';
import { bindingText, useBindings } from '../app/commands';
import { useSession } from '../engine/session';
import { isGuest, useShare } from '../engine/share';
import { t } from '../i18n';
import { ribbonTabs } from '../platform/modules';
import { useExtraTools } from '../platform/extraTools';
import { usePrefs } from '../app/prefs';
import { useUi } from '../app/store';
import { useInterface } from '../app/interface';
import { useClassicMenus, useMenusInsteadOfRibbon } from '../app/classicMenus';
import { useLayoutStyle } from '../app/layoutStyle';
import { MenuSub } from './MenuSub';
import { setMenu, useMenuOpen, useOpenMenuId } from './openMenu';
import { HelpMenu } from './HelpMenu';
import { useNativeMenuActive } from './nativeMenuState';
import { builtLayoutParts } from './layoutBuilt';
import { buildClassicMenus, isHead, isSep, itemsOf, mnemonics, type ClassicEntry, type ClassicItem, type ClassicMenu } from './classicMenuModel';

const idOf = (m: string) => `classic:${m}`;

/** A menu opened from the keyboard asks for its first item to take the focus once it is drawn. */
let focusFirst = false;

/** A menu's items at its own level (not those of an open submenu), in order. */
const levelItems = (box: HTMLElement): HTMLElement[] =>
  Array.from(box.querySelectorAll<HTMLElement>('[role^="menuitem"]:not(:disabled)')).filter((el) => !el.closest('.menu.sub'));

function Keys({ id }: { id?: string }) {
  useBindings();
  const k = id ? bindingText(id).split(', ')[0] : '';
  return k ? <kbd data-no-i18n>{k}</kbd> : null;
}

function Leaf({ item, onRun }: { item: ClassicItem; onRun: (f: () => unknown) => void }) {
  const off = item.enabled ? !item.enabled() : false;
  const checkable = !!item.checked;
  const on = checkable && item.checked!();
  const text = item.raw ? <span data-no-i18n>{item.label}</span> : <span>{item.label}</span>;
  return (
    <button type="button" role={checkable ? 'menuitemcheckbox' : 'menuitem'} aria-checked={checkable ? on : undefined} data-menu-command={item.id} disabled={off}
      onClick={() => item.run && onRun(item.run)}>
      <span className="classic-label">{checkable && <span className="classic-tick" aria-hidden>{on && <Check size={12} strokeWidth={2.4} />}</span>}{text}</span>
      <Keys id={item.keys} />
    </button>
  );
}

/** A submenu's entries, made only when it is open. */
function SubEntries({ item, onRun }: { item: ClassicItem; onRun: (f: () => unknown) => void }) {
  return <Entries entries={itemsOf(item)} onRun={onRun} />;
}

function Entries({ entries, onRun }: { entries: readonly ClassicEntry[]; onRun: (f: () => unknown) => void }) {
  return (
    <>
      {entries.map((e, i) => {
        if (isSep(e)) return <div key={`s${i}`} className="menu-sep" role="separator" />;
        if (isHead(e)) return <div key={`h${i}`} className="menu-head">{e.head}</div>;
        if (e.items) {
          return (
            <span key={e.id} style={{ display: 'contents' }} data-i18n-ctx={e.ctx}>
              <MenuSub label={e.label}><SubEntries item={e} onRun={onRun} /></MenuSub>
            </span>
          );
        }
        return <Leaf key={e.id} item={e} onRun={onRun} />;
      })}
    </>
  );
}

function MenuView({ menu, mn, prev, next }: { menu: ClassicMenu; mn: { key: string; at: number } | null; prev: string | null; next: string | null }) {
  const { open, set, hover } = useMenuOpen(idOf(menu.id));
  const name = t(menu.label, 'menu');
  const title = (
    <span data-no-i18n>
      {mn ? <>{[...name].slice(0, mn.at).join('')}<u>{[...name][mn.at]}</u>{[...name].slice(mn.at + 1).join('')}</> : name}
    </span>
  );
  const show = (on: boolean, withFocus = false) => { focusFirst = on && withFocus; set(on); };
  const go = (to: string | null, withFocus: boolean) => {
    if (!to) return;
    if (withFocus || useOpenMenuId.getState().id) { focusFirst = withFocus; setMenu(idOf(to), true); }
    document.querySelector<HTMLElement>(`[data-classic-title="${to}"]`)?.focus();
  };
  const refFocus = (el: HTMLDivElement | null) => {
    if (el && focusFirst) { focusFirst = false; levelItems(el)[0]?.focus(); }
  };
  const close = () => { set(false); document.querySelector<HTMLElement>(`[data-classic-title="${menu.id}"]`)?.focus(); };
  const run = (f: () => unknown) => { set(false); void f(); };
  const onKey = (e: React.KeyboardEvent<HTMLDivElement>) => {
    const target = e.target as HTMLElement;
    if (target.closest('.menu.sub')) return;
    const items = levelItems(e.currentTarget);
    const at = items.indexOf(document.activeElement as HTMLElement);
    const to = e.key === 'ArrowDown' ? (at + 1) % items.length : e.key === 'ArrowUp' ? (at <= 0 ? items.length - 1 : at - 1) : e.key === 'Home' ? 0 : e.key === 'End' ? items.length - 1 : -1;
    if (to >= 0 && items.length) { e.preventDefault(); items[to].focus(); return; }
    if (e.key === 'Escape') { e.preventDefault(); close(); return; }
    // A submenu's own trigger takes → (MenuSub); anywhere else the arrows go to the neighbouring menu.
    const sub = target.hasAttribute('data-menu-sub');
    if (e.key === 'ArrowRight' && !sub) { e.preventDefault(); go(next, true); }
    else if (e.key === 'ArrowLeft') { e.preventDefault(); go(prev, true); }
    else if (e.key === 'Tab') set(false);
  };
  const onTitleKey = (e: React.KeyboardEvent<HTMLButtonElement>) => {
    if (e.key === 'ArrowDown' || e.key === 'Enter' || e.key === ' ') { e.preventDefault(); show(true, true); }
    else if (e.key === 'ArrowRight') { e.preventDefault(); go(next, false); }
    else if (e.key === 'ArrowLeft') { e.preventDefault(); go(prev, false); }
    else if (e.key === 'Escape' && open) { e.preventDefault(); set(false); }
  };
  const button = (
    <button type="button" role="menuitem" className={`tab classic-title${open ? ' on' : ''}`} data-classic-title={menu.id} aria-haspopup="menu" aria-expanded={open}
      aria-keyshortcuts={mn ? `Alt+${mn.key}` : undefined} title={mn ? `${name} (Alt+${mn.key})` : name} onClick={() => show(!open)} onMouseEnter={hover} onKeyDown={onTitleKey}>{title}</button>
  );
  // Help is the top bar's own menu (its entries and dialogs), drawn under this bar's title.
  if (menu.custom === 'help') return <HelpMenu bar={{ button, onKey, popRef: refFocus }} />;
  return (
    <span className="menu-host classic-menu" data-classic-menu={menu.id}>
      {button}
      {open && (
        // It stays open as the pointer leaves it, as a menu bar's menus do: a command, Esc, a click elsewhere or another title closes it.
        // Closing on the pointer's leave lost Design → Architecture on the way to its submenu (report 387, Windows): any pixel off
        // both menus on the way (a seam, the interface text size's zoom) closed the menu and its submenu with it.
        <div className="menu classic" role="menu" aria-label={name} ref={refFocus} onKeyDown={onKey}>
          <Entries entries={menu.entries} onRun={run} />
        </div>
      )}
    </span>
  );
}

/** The menus as a bar of titles; Alt and a letter opens one. */
export function ClassicMenuBar() {
  const role = useShare((s) => s.welcome?.role);
  const who = isGuest() ? (role === 'editor' ? 'editor' : 'viewer') : 'host';
  useSession((s) => s.doc);
  useUi((s) => s.viewTabs);
  useUi((s) => s.pane);
  useInterface((s) => s.workspace);
  useLayoutStyle();
  useClassicMenus();
  const bindings = useBindings();
  const rev = useExtraTools((s) => s.rev);
  const prefs = usePrefs();
  const openId = useOpenMenuId((s) => s.id);
  const parts = builtLayoutParts();
  // Made again each time a menu opens, so what the ribbon offers now (a script's tool, a Developer group) is in it.
  const menus = useMemo(() => buildClassicMenus(who, ribbonTabs(), parts), [who, rev, prefs, openId]); // eslint-disable-line react-hooks/exhaustive-deps
  const bound = useMemo(() => new Set(Object.values(bindings).flat().filter((b) => b.startsWith('Alt+')).map((b) => b.slice(4).toLocaleUpperCase())), [bindings]);
  const keys = useMemo(() => mnemonics(menus.map((m) => t(m.label, 'menu')), (k) => bound.has(k)), [menus, bound]);

  useEffect(() => {
    const down = (e: KeyboardEvent) => {
      if (!e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || e.repeat) return;
      if ((e.target as HTMLElement | null)?.closest?.('input, select, textarea, [contenteditable=true]')) return;
      const letter = /^Key[A-Z]$/.test(e.code) ? e.code.slice(3) : null;
      const k = keys.findIndex((m) => m && (m.key === letter || m.key === e.key.toLocaleUpperCase()));
      if (k < 0) return;
      e.preventDefault(); e.stopPropagation();
      const id = idOf(menus[k].id);
      focusFirst = true;
      setMenu(id, useOpenMenuId.getState().id !== id);
    };
    window.addEventListener('keydown', down, true);
    return () => window.removeEventListener('keydown', down, true);
  }, [keys, menus]);

  return (
    <nav className="classic-menus" role="menubar" aria-label="Menus">
      {menus.map((m, i) => (
        <Fragment key={m.id}>
          <MenuView menu={m} mn={keys[i]} prev={menus[i - 1]?.id ?? null} next={menus[i + 1]?.id ?? null} />
        </Fragment>
      ))}
    </nav>
  );
}

/** The layout's part: the bar over the ribbon, unless the menus stand in the ribbon's own row. */
export function ClassicMenusPart() {
  const instead = useMenusInsteadOfRibbon();
  // The menus are in the macOS menu bar (decision 3945): no strip in the window.
  const native = useNativeMenuActive();
  if (instead || native) return null;
  return <div className="classic-bar"><ClassicMenuBar /></div>;
}
