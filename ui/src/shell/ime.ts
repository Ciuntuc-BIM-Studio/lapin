/**
 * Whether a key event is the Enter (or any key) that accepts an IME candidate (Chinese, Japanese, Thai): not the user's Enter.
 * keyCode 229 is what browsers send for a key the IME took, also on the event after composition ended (Safari).
 */
export const isImeEnter = (e: { nativeEvent?: { isComposing?: boolean }; isComposing?: boolean; keyCode?: number }): boolean =>
  !!(e.nativeEvent?.isComposing ?? e.isComposing) || e.keyCode === 229;
