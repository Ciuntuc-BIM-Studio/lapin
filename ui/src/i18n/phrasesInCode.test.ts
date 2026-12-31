import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import { loadAllLanguages, translate, type Lang } from './index';
import { RO, RO_PATTERNS } from './ro';

await loadAllLanguages();

const SRC = join(__dirname, '..');
const walk = (d: string): string[] => readdirSync(d).flatMap((n) => {
  const p = join(d, n);
  if (statSync(p).isDirectory()) return n === 'i18n' || n === 'node_modules' ? [] : walk(p);
  return /\.(ts|tsx)$/.test(n) && !/\.test\./.test(n) ? [p] : [];
});

/** Calls whose first argument is a phrase shown to the user, and the constants that hold notices. */
const CALL = /\b(?:notify|notifyProblem|t)\(\s*(['"`])((?:\\.|(?!\1)[^\\\n])*)\1\s*[,)]/g;
const NOTICE = /\b[A-Z_]*NOTICE\s*=\s*(['"`])((?:\\.|(?!\1)[^\\\n])*)\1/g;
/** Strings these calls take that are not phrases (a word the code compares, not one the user reads). */
const NOT_PHRASES = new Set<string>([]);

function phrasesInCode(): Map<string, string> {
  const found = new Map<string, string>();
  for (const f of walk(SRC)) {
    const s = readFileSync(f, 'utf8');
    for (const re of [CALL, NOTICE]) {
      re.lastIndex = 0;
      for (let m; (m = re.exec(s));) {
        if (m[1] === '`' && m[2].includes('${')) continue;
        const text = m[2].replace(/\\(['"`\\])/g, '$1');
        if (/^[a-z]+\.[a-zA-Z.]+$/.test(text) || NOT_PHRASES.has(text)) continue; // an RPC name, not a phrase
        found.set(text, f.slice(SRC.length + 1));
      }
    }
  }
  return found;
}

describe('the phrases the code shows', () => {
  it('are all in the Romanian dictionary (so every language file is checked against them below)', () => {
    const missing = [...phrasesInCode()].filter(([text]) => !(text in RO) && !RO_PATTERNS.some(([r]) => r.test(text))).map(([text, file]) => `${file}: ${text}`);
    expect(missing).toEqual([]);
  });

  it('are translated in every language, the three axes of the move gizmo too', () => {
    const langs = ['da', 'de', 'el', 'es', 'fr', 'he', 'it', 'ja', 'lo', 'lt', 'pl', 'pt', 'pt-PT', 'ro', 'ru', 'sv', 'th', 'uk', 'vi', 'zh'] as Lang[];
    const phrases = ['Move along X', 'Move along Y', 'Move along Z', 'The engine stopped; restarting…', 'Your unsaved work is back. Save it to keep it.'];
    for (const l of langs) for (const p of phrases) expect(translate(p, l), `${l}: ${p}`).not.toBeNull();
  });
});
