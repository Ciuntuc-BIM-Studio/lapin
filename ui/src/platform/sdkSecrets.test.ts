import { describe, expect, it } from 'vitest';
import { secretKeyOf } from './sdkSecrets';

/** The keys a plug-in keeps secrets under (`@lapin/sdk` 1.1): the shell's `secret_key_allowed` takes the same shape. */
describe("an extension's secret keys", () => {
  it('are its module id, a colon and a name, kept under ext:', () => {
    expect(secretKeyOf('convergeifc:https://cde.example.com')).toBe('ext:convergeifc:https://cde.example.com');
    expect(secretKeyOf('planning-plus:token')).toBe('ext:planning-plus:token');
  });

  it('refuse any other shape', () => {
    for (const k of ['', 'convergeifc', 'convergeifc:', ':x', 'Converge:x', '1x:y', 'a b:c', 'x:a\nb', `x:${'y'.repeat(300)}`])
      expect(() => secretKeyOf(k), JSON.stringify(k)).toThrow(/not a key/);
  });
});
