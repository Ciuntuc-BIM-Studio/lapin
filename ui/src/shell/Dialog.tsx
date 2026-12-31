/**
 * The dialog shell (audit U1, U2, I1): what every dialog does the same way.
 *  - the backdrop closes the dialog only when a press STARTS on it (a text selection dragged out of the dialog and released
 *    on the backdrop does not), see `backdropClose`;
 *  - focus goes into the dialog when it opens and back to where it was when it closes, and the dialog is modal for assistive
 *    technology (`useDialogLayer`, mounted once in the App, applies this to every `.dialog-backdrop`, old markup included);
 *  - Escape closes it, also from a field (app/keys.ts), unless the field took the key first;
 *  - Enter in a one-line field accepts it, like the footer's primary button (audit P2, `enterAccepts`): for every dialog, old
 *    markup included, unless the field or the dialog handled the key itself (`data-enter="own"`, a prevented key, a blurred field);
 *    the field is left first, as a click on the button leaves it, so what it commits on blur is kept (`acceptAsClick`).
 * `Dialog` is the markup with the existing class names (`dialog-backdrop`, `dialog`, `dialog-head`, `dialog-body`,
 * `dialog-foot`) so tests and guide scenes keep finding what they drive.
 * `resizable` lets the user drag the dialog's corner to a size of their own, its body scrolling and its content reflowing
 * (issue #171); `back` puts a way back to the dialog this one was opened from beside the title.
 */

import { useContext, useEffect, type ButtonHTMLAttributes, type HTMLAttributes, type MouseEvent as RMouseEvent, type ReactNode } from 'react';
import { ArrowLeft, X } from 'lucide-react';
import { InPanel, PinButton } from './PinButton';
import { isImeEnter } from './ime';

/**
 * What a dialog's outer element is: a modal dialog, or, pinned as a panel of the Properties dock (audit P23), a region of the page.
 * The keyboard layer leaves every key pressed inside `role="dialog"` to the dialog (app/keys.ts, viewport/overlayKeys.ts): a pinned
 * panel called a dialog took Undo, Delete and the tools' shortcuts away after a click on one of its tabs or buttons, and told
 * assistive technology that the rest of the window was out of reach.
 */
export const dialogRole = (inPanel: boolean): { role: 'dialog' | 'region'; 'aria-modal'?: 'true' } => (inPanel ? { role: 'region' } : { role: 'dialog', 'aria-modal': 'true' });

/** The backdrop's press handler: closes when the press began on the backdrop itself. */
export const backdropClose = (close: () => void) => (e: RMouseEvent<HTMLElement>) => { if (e.target === e.currentTarget) close(); };

export function Dialog({ title, onClose, children, footer, className, backdropClassName, dataDialog, testId, resizable, back, pin, ...rest }: {
  title: ReactNode; onClose: () => void; children: ReactNode; footer?: ReactNode; className?: string; backdropClassName?: string;
  dataDialog?: string; testId?: string; resizable?: boolean; /** The dialog's id when it may be pinned as a panel (audit P23). */ pin?: string; back?: { label: string; onBack: () => void } | null;
} & Omit<HTMLAttributes<HTMLDivElement>, 'title' | 'onClick'>) {
  const inPanel = useContext(InPanel);
  return (
    <div className={`dialog-backdrop${backdropClassName ? ` ${backdropClassName}` : ''}`} {...dialogRole(inPanel)} aria-label={typeof title === 'string' ? title : undefined}
      tabIndex={-1} data-dialog={dataDialog} onMouseDown={backdropClose(onClose)}>
      <div className={`dialog${resizable ? ' resizable' : ''}${className ? ` ${className}` : ''}`} data-testid={testId} {...rest}>
        <header className="dialog-head">
          {back && <button type="button" className="btn compact" data-action="dialog-back" onClick={back.onBack}><ArrowLeft size={13} />{back.label}</button>}
          <span className="panel-title">{title}</span>
          {resizable && pin && <PinButton id={pin} />}
          <button type="button" className="icon" onClick={onClose} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">{children}</div>
        {footer && <DialogFooter>{footer}</DialogFooter>}
      </div>
    </div>
  );
}

/**
 * The one footer of every dialog (audit P1): the only place that renders `.dialog-foot` (a test fails on any other).
 *  - `mode="live"`: the changes apply as they are made, so there is a single **Close** (no Cancel, which would be a lie).
 *  - `mode="commit"`: a **Cancel** and a verb-named primary (`primary.label`: Apply, Save, Import…), the primary LAST at the right,
 *    the same order on every OS. Enter in a field clicks the primary (audit P2).
 *  - `extra` goes left of a spacer (a Reset, an Import…), `note` is a line of text there too, `error` is an alert beside them.
 * Without a mode it draws its children as they come (a footer with buttons of its own, e.g. a wizard's Back / Next).
 */
type FooterButton = Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'children' | 'type' | 'className'> & { [k: `data-${string}`]: string | boolean | undefined };

export interface DialogFooterProps {
  mode?: 'live' | 'commit';
  /** Live: closes. Commit: the Cancel button's click (unless `cancel` has its own). */
  onClose?: () => void;
  /** Live: the label of the single button (default Close). */
  closeLabel?: ReactNode;
  /** Live: the button is the primary one, so Enter in a field closes the dialog (default); false where Enter must not close it. */
  livePrimary?: boolean;
  /** Commit: the primary button, last at the right (its label a verb: Apply, Save, Import…). */
  primary?: FooterButton & { label: ReactNode };
  /** Commit: the Cancel button when it needs more than `onClose` (a label, a test id). */
  cancel?: FooterButton & { label?: ReactNode };
  /** Left of the spacer: an action of the dialog (Reset, Import…) or its option. */
  extra?: ReactNode;
  /** A line of text left of the spacer. */
  note?: ReactNode;
  /** An alert left of the spacer. */
  error?: ReactNode;
  className?: string;
  children?: ReactNode;
}

export function DialogFooter({ mode, onClose, closeLabel, livePrimary = true, primary, cancel, extra, note, error, className, children, ...rest }: DialogFooterProps & Omit<HTMLAttributes<HTMLElement>, 'children'>) {
  const { label: primaryLabel, ...primaryProps } = primary ?? { label: null };
  const { label: cancelLabel, ...cancelProps } = cancel ?? {};
  return (
    <footer className={`dialog-foot${className ? ` ${className}` : ''}`} {...rest}>
      {mode && extra}
      {mode && note && <span className="muted small">{note}</span>}
      {mode && error && <p className="error-text" role="alert">{error}</p>}
      {mode && <span className="grow" />}
      {mode === 'live' && <button type="button" className={livePrimary ? 'btn primary' : 'btn'} data-action="dialog-close" onClick={onClose}>{closeLabel ?? 'Close'}</button>}
      {mode === 'commit' && <button type="button" className="btn" data-action="dialog-cancel" onClick={onClose} {...cancelProps}>{cancelLabel ?? 'Cancel'}</button>}
      {mode === 'commit' && primary && <button type="button" className="btn primary" data-action="dialog-primary" {...primaryProps}>{primaryLabel}</button>}
      {children}
    </footer>
  );
}

/** Field kinds whose Enter means "I am done typing". */
const ENTER_INPUTS = new Set(['text', 'number', 'search', 'email', 'url', 'tel', 'password', '']);

/**
 * Whether an Enter pressed in a dialog accepts it (audit P2): a one-line field (never a textarea, a select, a button, a
 * checkbox or a range) whose Enter nobody handled: not prevented, not blurring the field (the cells commit that way), no
 * Ctrl/Cmd/Alt/Shift, no input method composing, and not inside a part marked `data-enter="own"`.
 */
export function enterAccepts(k: {
  key: string; defaultPrevented: boolean; mod: boolean; composing: boolean;
  tag: string; inputType?: string; own: boolean; stillFocused: boolean;
}): boolean {
  if (k.key !== 'Enter' || k.defaultPrevented || k.mod || k.composing || k.own || !k.stillFocused) return false;
  return k.tag === 'INPUT' && ENTER_INPUTS.has((k.inputType ?? 'text').toLowerCase());
}

/** Ctrl/Cmd+Enter in a text area accepts the dialog too. */
export function ctrlEnterAccepts(k: { key: string; defaultPrevented: boolean; ctrlOrMeta: boolean; tag: string; own: boolean }): boolean {
  return k.key === 'Enter' && k.ctrlOrMeta && !k.defaultPrevented && !k.own && k.tag === 'TEXTAREA';
}

/** Whether a key pressed in a field of a dialog accepts the dialog: `enterAccepts` or `ctrlEnterAccepts`, read from the key event. */
export function keyAccepts(
  e: { key: string; defaultPrevented: boolean; ctrlKey: boolean; metaKey: boolean; altKey: boolean; shiftKey: boolean; isComposing?: boolean; keyCode?: number; repeat?: boolean },
  field: { tag: string; inputType?: string; own: boolean; stillFocused: boolean },
): boolean {
  // A key held down accepts once: its repeats would accept the dialog the first one opened. The Enter that takes an input method's
  // candidate is the field's (WebKit, the desktop app on macOS, sends it after the composition ended, marked by keyCode 229 alone).
  if (e.repeat) return false;
  return enterAccepts({ key: e.key, defaultPrevented: e.defaultPrevented, mod: e.ctrlKey || e.metaKey || e.altKey || e.shiftKey, composing: isImeEnter(e), ...field })
    || ctrlEnterAccepts({ key: e.key, defaultPrevented: e.defaultPrevented, ctrlOrMeta: e.ctrlKey || e.metaKey, tag: field.tag, own: field.own });
}

/**
 * The dialog accepted from a field, as a click on its primary button would: the field loses the focus first, so one that commits
 * when it is left commits (a field taken off the page while focused is never told it lost the focus: Enter in a pen width, then
 * the dialog closed by its Close, dropped the width typed). What that commit turned off or took away is not clicked.
 */
export function acceptAsClick(field: { blur(): void }, primary: { click(): void; disabled?: boolean; isConnected?: boolean }): void {
  field.blur();
  if (primary.disabled || primary.isConnected === false) return;
  primary.click();
}

/** The backdrops now on the screen, newest last. */
const layers = () => [...document.querySelectorAll<HTMLElement>('.dialog-backdrop:not(.clash-backdrop):not(.palette-backdrop):not(.dialog-pinned .dialog-backdrop)')];

/**
 * Whether the top dialog takes the focus back after the page changed: when it is new (it just opened), or when the focus fell to
 * nothing (the button that had it went away); never from what holds it outside the dialog on purpose, as the Save as box asked
 * over the Export 3D dialog (filming, decision 1154: any change on the page, a notice or a progress text, sent the focus back to
 * the dialog behind, and the name typed went nowhere).
 */
export function dialogTakesFocus(o: { topIsNew: boolean; focusLost: boolean; focusInTop: boolean }): boolean {
  return !o.focusInTop && (o.topIsNew || o.focusLost);
}

/**
 * Focus into a dialog that opens (unless something in it already has it), back to the element that had it when the last
 * dialog closes, and aria-modal on every backdrop. Mounted once, by the App.
 */
export function useDialogLayer(): void {
  useEffect(() => {
    let before: HTMLElement | null = null;
    let open = 0;
    let shown: HTMLElement | undefined;
    const sync = () => {
      const all = layers();
      for (const el of all) if (!el.hasAttribute('aria-modal')) el.setAttribute('aria-modal', 'true');
      if (all.length && !open) {
        const a = document.activeElement as HTMLElement | null;
        before = a && a !== document.body && !a.closest('.dialog-backdrop') ? a : null;
      }
      const top = all[all.length - 1];
      const active = document.activeElement;
      const topIsNew = top !== shown;
      shown = top;
      if (top && dialogTakesFocus({ topIsNew, focusLost: !active || active === document.body, focusInTop: top.contains(active) })) {
        if (!top.hasAttribute('tabindex')) top.setAttribute('tabindex', '-1');
        top.focus({ preventScroll: true });
      }
      if (!all.length && open && before?.isConnected) { const b = before; before = null; b.focus({ preventScroll: true }); }
      if (!all.length) before = null;
      open = all.length;
    };
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Enter') return;
      const all = layers();
      const top = all[all.length - 1];
      const t = e.target instanceof HTMLElement ? e.target : null;
      if (!top || !t || !top.contains(t)) return;
      const ok = keyAccepts(e, { tag: t.tagName, inputType: (t as HTMLInputElement).type, own: !!t.closest('[data-enter="own"]'), stillFocused: document.activeElement === t });
      if (!ok) return;
      const primary = top.querySelector<HTMLButtonElement>('.dialog-foot .btn.primary:not(:disabled)');
      if (!primary) return;
      e.preventDefault();
      acceptAsClick(t, primary);
    };
    document.addEventListener('keydown', onKey);
    const mo = new MutationObserver(() => sync());
    mo.observe(document.body, { childList: true, subtree: true });
    sync();
    return () => { mo.disconnect(); document.removeEventListener('keydown', onKey); };
  }, []);
}
