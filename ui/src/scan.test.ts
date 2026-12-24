import { it } from 'vitest';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { RO, RO_PATTERNS } from '/Users/ionutciuntuc/Documents/GitHub/lapin-pro-wtaudc/ui/src/i18n/ro';
const walk = (d: string): string[] => readdirSync(d).flatMap((n) => { const p = join(d, n); return statSync(p).isDirectory() ? (n === 'i18n' || n === 'node_modules' ? [] : walk(p)) : /\.(ts|tsx)$/.test(n) && !/\.test\./.test(n) ? [p] : []; });
it('scan', () => {
  const re = /\b(notify|notifyProblem|t)\(\s*(['"`])((?:\\.|(?!\2)[^\\\n])*)\2\s*[,)]/g;
  const miss = new Map<string, string>();
  for (const f of walk('/Users/ionutciuntuc/Documents/GitHub/lapin-pro-wtaudc/ui/src')) {
    const s = readFileSync(f, 'utf8'); let m;
    while ((m = re.exec(s))) {
      if (m[2] === '`' && m[3].includes('${')) continue;
      const text = m[3].replace(/\\(['"`\\])/g, '$1');
      if (text in RO || RO_PATTERNS.some(([r]) => r.test(text))) continue;
      miss.set(text, f.split('/src/')[1]);
    }
  }
  console.log('MISSING', miss.size); for (const [k, v] of miss) console.log(v + ' | ' + k);
});
