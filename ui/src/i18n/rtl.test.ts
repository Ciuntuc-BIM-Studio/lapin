import { beforeAll, describe, expect, it, vi } from 'vitest';
import { isRtl, setLang } from './index';

describe('right-to-left interface', () => {
  beforeAll(() => { vi.stubGlobal('document', { documentElement: {} }); });

  it('knows which languages are written right to left', () => {
    expect(isRtl('he')).toBe(true);
    expect(isRtl('ar')).toBe(true);
    expect(isRtl('fa-IR')).toBe(true);
    for (const l of ['en', 'ro', 'de', 'ja', 'pt-PT', 'th']) expect(isRtl(l)).toBe(false);
  });

  it('sets the root\'s dir with the language and restores it without a reload', async () => {
    await setLang('he');
    expect(document.documentElement.dir).toBe('rtl');
    expect(document.documentElement.lang).toBe('he');
    await setLang('ro');
    expect(document.documentElement.dir).toBe('ltr');
    await setLang('en');
    expect(document.documentElement.dir).toBe('ltr');
  }, 30_000);
});
