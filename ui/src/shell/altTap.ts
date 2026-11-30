// The ribbon's key tips on Alt, as a pure state machine (the Ribbon feeds it DOM events).
// 'alt' (default) and 'always': the letters show while Alt is held alone and hide on release; nothing is prevented.
// 'toggle': a clean tap of Alt (no other key, no click, no Ctrl/Meta/Shift, not in a field) shows or hides them;
// another key, a click, Escape or a blur hides them. Only there is the keyup of a clean tap prevented, so the
// browser's menu bar (Chrome on Windows) does not take the focus and swallow the next Alt.
export type TipMode = 'alt' | 'always' | 'toggle';
export interface TipState { shown: boolean; armed: boolean }
export type TipEvent =
  | { type: 'keydown' | 'keyup'; key: string; ctrlKey?: boolean; metaKey?: boolean; shiftKey?: boolean; editable?: boolean }
  | { type: 'pointer' }
  | { type: 'blur' };

export const IDLE: TipState = { shown: false, armed: false };

export function nextTips(state: TipState, e: TipEvent, mode: TipMode): { state: TipState; prevent: boolean } {
  const same = { state, prevent: false };
  if (e.type === 'blur') return { state: IDLE, prevent: false };
  if (e.type === 'pointer') return mode === 'toggle' ? { state: IDLE, prevent: false } : same;
  if (e.key !== 'Alt') return e.type === 'keydown' ? { state: IDLE, prevent: false } : same;
  if (e.type === 'keydown') {
    if (e.ctrlKey || e.metaKey || e.shiftKey || e.editable) return mode === 'toggle' ? { state: { shown: state.shown, armed: false }, prevent: false } : same;
    return mode === 'toggle' ? { state: { shown: state.shown, armed: true }, prevent: false } : { state: { shown: true, armed: false }, prevent: false };
  }
  if (mode !== 'toggle') return { state: IDLE, prevent: false };
  if (!state.armed) return same;
  return { state: { shown: !state.shown, armed: false }, prevent: true };
}
