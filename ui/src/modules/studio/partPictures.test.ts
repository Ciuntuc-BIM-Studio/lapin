import { describe, expect, it, vi } from 'vitest';

// A part's Library picture is drawn once (the film findings of 06.12.2026): the Library is gathered again after every edit, and
// asking the engine for every card's preview each time held the placement of a part behind them for seconds, a click unsaid.
const asked: unknown[] = [];
let fail = false;
vi.mock('./families/familyApi', async (orig) => ({
  ...(await orig<typeof import('./families/familyApi')>()),
  previewFamily: async (arg: unknown) => {
    asked.push(arg);
    if (fail) return { error: 'The engine is not connected.' };
    return { bodies: [] };
  },
}));

const { picture } = await import('./familyLibrary');
const text = (name: string) => JSON.stringify({ format: 'lapinpart', version: 1, name, def: { params: [], bodies: [] } });

describe('a part file\'s picture', () => {
  it('is asked of the engine once per file text, and again only after the engine could not draw it', async () => {
    await picture(text('A'));
    await picture(text('A'));
    await picture(text('A'));
    expect(asked).toHaveLength(1);
    await picture(text('B'));
    expect(asked).toHaveLength(2);
    fail = true;
    expect(await picture(text('C'))).toBeNull();
    await Promise.resolve();
    fail = false;
    await picture(text('C'));
    expect(asked).toHaveLength(4);
  });
});
