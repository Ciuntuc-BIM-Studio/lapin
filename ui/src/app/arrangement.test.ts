import { describe, expect, it } from 'vitest';
import { usePrefs } from './prefs';
import { arrangementOf, NEW_ARRANGEMENT, OLD_ARRANGEMENT, setArrangement } from './arrangement';

describe('the arrangement of the commands by the selection (U7)', () => {
  it('is the new one by default, and the old one is one choice away', () => {
    expect(arrangementOf(usePrefs.getState())).toBe('new');
    setArrangement('old');
    expect(arrangementOf(usePrefs.getState())).toBe('old');
    expect(usePrefs.getState()).toMatchObject(OLD_ARRANGEMENT);
    setArrangement('new');
    expect(usePrefs.getState()).toMatchObject(NEW_ARRANGEMENT);
  });
  it('says custom for a mix, and leaves the Tool column and Compact Properties alone', () => {
    expect(arrangementOf({ classicBars: true, modifyTab: true, modifyTabGo: false })).toBe('custom');
    usePrefs.setState({ compactProps: true });
    setArrangement('old');
    expect(usePrefs.getState().compactProps).toBe(true);
    setArrangement('new');
    usePrefs.setState({ compactProps: false });
  });
});
