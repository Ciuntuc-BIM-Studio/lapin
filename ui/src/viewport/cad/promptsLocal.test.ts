import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { afterAll, describe, expect, it } from 'vitest';
import { loadAllLanguages, translate, useLang, type Lang } from '../../i18n';
import { keywordIn, localPrompt } from './prompts';

await loadAllLanguages();
const SRC = join(__dirname, '..', '..');
const walk = (d: string): string[] => readdirSync(d).flatMap((n) => {
  const p = join(d, n);
  if (statSync(p).isDirectory()) return n === 'i18n' || n === 'node_modules' ? [] : walk(p);
  return /\.(ts|tsx)$/.test(n) && !/\.test\./.test(n) ? [p] : [];
});
const RE = /\bprompt: ?(['"`])((?:\\.|(?!\1)[^\\\n])*)\1/g;
/** `prompt:` values that are not command-line prompts (a banner position, an assistant's prompt, a code). */
const NOT_PROMPTS = new Set(['banner', 'commandLine', 'S2: Front/S3', '']);
const LANGS = ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as Lang[];

function prompts(): string[] {
  const found = new Set<string>();
  for (const f of walk(SRC)) {
    const s = readFileSync(f, 'utf8');
    for (let m; (m = RE.exec(s));) {
      if (m[1] === '`' && m[2].includes('${')) continue;
      const text = m[2].replace(/\\(['"`\\])/g, '$1');
      if (!NOT_PROMPTS.has(text) && /\s/.test(text)) found.add(text);
    }
  }
  return [...found];
}

describe('the command line in the interface language (forum topic 648)', () => {
  afterAll(() => useLang.setState({ lang: 'en' }));
  it('has no prompt left in English in any language', () => {
    const missing: string[] = [];
    for (const l of LANGS) for (const p of prompts()) if (translate(p, l) === null) missing.push(`${l}: ${p}`);
    expect(missing).toEqual([]);
  });
  it('shows the Spanish options and keeps English in English', () => {
    useLang.setState({ lang: 'en' });
    expect(localPrompt('Next point [Close/Undo], Enter to finish')).toBe('Next point [Close/Undo], Enter to finish');
    useLang.setState({ lang: 'es' });
    expect(localPrompt('Next point [Close/Undo], Enter to finish')).toBe('Siguiente punto [Cerrar/Deshacer], Intro para terminar');
  });
  it('takes the option word in the language chosen as well as the English ones', () => {
    useLang.setState({ lang: 'es' });
    expect(keywordIn('deshacer', ['U', 'UNDO'])).toBe('UNDO');
    expect(keywordIn('Cerrar', ['C', 'CLOSE'])).toBe('CLOSE');
    expect(keywordIn('xyz', ['U', 'UNDO'])).toBeNull();
    useLang.setState({ lang: 'en' });
    expect(keywordIn('deshacer', ['U', 'UNDO'])).toBeNull();
  });
});
