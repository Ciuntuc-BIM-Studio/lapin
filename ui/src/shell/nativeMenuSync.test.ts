import { describe, expect, it, vi } from 'vitest';
import { usePrefs, setPrefs } from '../app/prefs';
import { useUi } from '../app/store';
import { NATIVE_MENU_FAILED, nativeMenuFailed } from './nativeMenuSync';
import { useNativeMenu } from './nativeMenuState';

describe('the menu bar could not be made (decision 3945, idea of PR #268)', () => {
  it('turns the preference off, keeps the in-app menus and tells the user once', () => {
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    setPrefs({ nativeMenu: true });
    useNativeMenu.setState({ active: true });
    useUi.setState({ notice: null });
    nativeMenuFailed(new Error('no menu'));
    expect(usePrefs.getState().nativeMenu).toBe(false);
    expect(useNativeMenu.getState().active).toBe(false);
    expect(useUi.getState().notice).toBe(NATIVE_MENU_FAILED);
    useUi.setState({ notice: null });
    nativeMenuFailed(new Error('again'));
    expect(useUi.getState().notice).toBeNull();
  });
});
