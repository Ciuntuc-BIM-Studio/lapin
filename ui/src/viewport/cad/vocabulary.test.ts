import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { describe, expect, it } from 'vitest';
import { COMMANDS, TOOL_WORDS, findCommand, registerCommand, submit, useCad } from './session';
import { TOOL_ALIASES, VOCABULARY, entryOfWord, helpLines, rhinoAliasesOf } from './vocabulary';

const SRC = resolve(__dirname, '../..');

// Commands other modules register when they load: the table is checked against what their source names, and a stand-in is
// registered here for each so the resolution runs the same way it does in the app.
for (const e of VOCABULARY) if (!e.tool && !COMMANDS.some((c) => c.names.includes(e.command))) registerCommand({ names: [e.command], label: e.label, start: () => null });

/** Every `names: [...]` array in the interface's source (a command's words), as upper-case lists. */
function declaredNames(): string[][] {
  const out: string[][] = [];
  const walk = (dir: string) => {
    for (const f of readdirSync(dir)) {
      const p = join(dir, f);
      if (statSync(p).isDirectory()) { if (f !== 'node_modules') walk(p); continue; }
      if (!/\.tsx?$/.test(f) || /\.test\./.test(f)) continue;
      for (const m of readFileSync(p, 'utf8').matchAll(/\bnames:\s*\[([^\]]*)\]/g)) {
        const words = [...m[1].matchAll(/'([^']+)'/g)].map((x) => x[1].toUpperCase());
        if (words.length) out.push(words);
      }
    }
  };
  walk(SRC);
  return out;
}

/** Every `shortcut: 'KL'` a tool declares. */
function declaredShortcuts(): string[] {
  const out: string[] = [];
  const walk = (dir: string) => {
    for (const f of readdirSync(dir)) {
      const p = join(dir, f);
      if (statSync(p).isDirectory()) { if (f !== 'node_modules') walk(p); continue; }
      if (!/\.tsx?$/.test(f) || /\.test\./.test(f)) continue;
      for (const m of readFileSync(p, 'utf8').matchAll(/\bshortcut:\s*'([A-Za-z]{1,3})'/g)) out.push(m[1].toUpperCase());
    }
  };
  walk(SRC);
  return out;
}

describe('the typed vocabulary', () => {
  it('lists every command once, with its words', () => {
    const cmds = VOCABULARY.map((e) => e.command);
    expect(new Set(cmds).size).toBe(cmds.length);
    expect(cmds.length).toBeGreaterThanOrEqual(20);
    // Rhino keeps no sketch constraints: their words have none (docs/plan-unified-modelling.md §4.1, decision 3804).
    const noRhino = new Set(['CDIM', 'DRIVING', 'DRIVEN', 'EQ']);
    for (const e of VOCABULARY) { expect(e.rhino.length > 0 || noRhino.has(e.command), e.command).toBe(true); expect(e.prompts.length).toBeGreaterThan(0); }
  });

  it('starts the same command by a Rhino word as by the existing name, in any case', () => {
    for (const e of VOCABULARY.filter((x) => !x.tool)) {
      const named = findCommand(e.command);
      expect(named, e.command).toBeDefined();
      for (const w of e.rhino) {
        expect(findCommand(w), w).toBe(named);
        expect(findCommand(w.toLowerCase()), w.toLowerCase()).toBe(named);
        expect(findCommand(` ${w} `), w).toBe(named);
      }
    }
  });

  it('lists the AutoCAD words the command table has, no more and no fewer', () => {
    const declared = declaredNames();
    for (const e of VOCABULARY.filter((x) => !x.tool)) {
      const own = declared.find((n) => n[0] === e.command);
      expect(own, e.command).toBeDefined();
      expect(e.autocad, e.command).toEqual(own);
    }
  });

  it('names the examples of the plan', () => {
    const is = (word: string, command: string) => expect(findCommand(word)).toBe(findCommand(command));
    is('Polyline', 'PLINE'); is('Lines', 'LINE'); is('InterpCrv', 'SPLINE'); is('Curve', 'SPLINE');
    is('ExtrudeCrv', 'EXTRUDE'); is('Sweep1', 'SWEEP'); is('Sweep2', 'SWEEP'); is('ArrayPolar', 'ARRAY');
    is('BooleanUnion', 'UNION'); is('BooleanDifference', 'SUBTRACT'); is('BooleanIntersection', 'INTERSECT');
  });

  it('starts Save as part by SAVEPART or Rhino\'s Block, and Explode part by EXPLODEPART or ExplodeBlock, leaving EXPLODE and X as they were (stage U7)', () => {
    const is = (word: string, command: string) => expect(findCommand(word)?.names[0], word).toBe(command);
    is('SAVEPART', 'SAVEPART'); is('Block', 'SAVEPART'); is('block', 'SAVEPART'); is(' BLOCK ', 'SAVEPART');
    is('EXPLODEPART', 'EXPLODEPART'); is('ExplodeBlock', 'EXPLODEPART'); is('explodeblock', 'EXPLODEPART');
    // The older meanings are untouched: EXPLODE keeps X (drafts), and no command already carries BLOCK or ExplodeBlock as a word.
    const declared = declaredNames();
    expect(declared.find((n) => n[0] === 'EXPLODE')).toEqual(['EXPLODE', 'X']);
    expect(declared.filter((n) => n.includes('BLOCK') || n.includes('EXPLODEBLOCK')).map((n) => n[0])).toEqual([]);
    is('Explode', 'EXPLODE');
    expect(entryOfWord('Block')?.engine).toEqual(['studio.partFromSelection']);
    expect(entryOfWord('ExplodeBlock')?.engine).toEqual(['studio.explodePart']);
    // The words clash with no AutoCAD word of another command, and no ribbon shortcut is one of them.
    const shortcuts = declaredShortcuts();
    for (const w of ['BLOCK', 'EXPLODEBLOCK', 'SAVEPART', 'EXPLODEPART']) expect(shortcuts.includes(w), w).toBe(false);
  }, 30_000);

  it('gives Push/Pull a word of its own, answered by its ribbon tool', () => {
    expect(TOOL_ALIASES.PUSHPULL).toBe('studio.pushPull');
    expect(TOOL_WORDS.PUSHPULL).toBe('studio.pushPull');
    expect(findCommand('PushPull')).toBeUndefined();
  });

  it('keeps every existing word and shortcut on its command', () => {
    const is = (word: string, first: string) => expect(findCommand(word)?.names[0]).toBe(first);
    is('L', 'LINE'); is('PL', 'PLINE'); is('REC', 'RECTANGLE'); is('C', 'CIRCLE'); is('A', 'ARC'); is('O', 'OFFSET'); is('TR', 'TRIM');
    is('EX', 'EXTEND'); is('F', 'FILLET'); is('M', 'MOVE'); is('CO', 'COPY'); is('RO', 'ROTATE'); is('MI', 'MIRROR'); is('SC', 'SCALE'); is('E', 'ERASE');
    // KL, KR… are ribbon shortcuts, never command words: a Rhino word never takes them.
    expect(findCommand('KL')).toBeUndefined();
  });

  it('never takes a word another command or a shortcut already owns', () => {
    const declared = declaredNames();
    const shortcuts = new Set(declaredShortcuts());
    for (const e of VOCABULARY) {
      for (const w of e.rhino.map((x) => x.toUpperCase())) {
        // Every command whose words include it is the entry's own command.
        for (const names of declared.filter((n) => n.includes(w))) expect(names, `${w} also belongs to ${names[0]}`).toContain(e.command);
        expect(shortcuts.has(w), `${w} is a shortcut`).toBe(false);
        expect(entryOfWord(w)?.command, w).toBe(e.command);
      }
    }
  });

  it('has no word of two commands (a Rhino word names one command)', () => {
    const seen = new Map<string, string>();
    for (const e of VOCABULARY) for (const w of e.rhino.map((x) => x.toUpperCase())) {
      expect(seen.get(w), `${w} twice`).toBeUndefined();
      seen.set(w, e.command);
    }
  });

  it('gains only the Rhino words a command did not have', () => {
    expect(rhinoAliasesOf(['LINE', 'L'])).toEqual(['LINES']);
    expect(rhinoAliasesOf(['SWEEP', 'SW'])).toEqual(['SWEEP1', 'SWEEP2']);
    expect(rhinoAliasesOf(['CIRCLE', 'C'])).toEqual([]);
    expect(rhinoAliasesOf(['NOSUCH'])).toEqual([]);
  });

  it('keeps a word a command already owns with that command', () => {
    registerCommand({ names: ['CURVE'], label: 'Own curve word', start: () => null });
    // A command registered later with a Rhino word as its name: its own name goes first.
    expect(findCommand('CURVE')?.names[0]).toBe('CURVE');
    expect(findCommand('InterpCrv')?.names[0]).toBe('SPLINE');
    COMMANDS.splice(COMMANDS.findIndex((c) => c.names[0] === 'CURVE'), 1);
  });
});

describe('HELP', () => {
  it('says the words, where a command runs and what it asks', () => {
    const lines = helpLines('Sweep1', findCommand('Sweep1')?.names) ?? [];
    expect(lines[0]).toContain('SWEEP');
    expect(lines[0]).toContain('SWEEP1');
    expect(lines.join(' ')).toContain('Runs in');
    expect(lines.some((l) => l.includes('path'))).toBe(true);
  });
  it('is typed as HELP then a word (Space ends a word), or pasted as HELP <word>, or ?<word>, and writes to the command history', async () => {
    useCad.setState({ history: [], step: null });
    await submit('help interpcrv');
    expect(useCad.getState().history.join('\n')).toContain('Spline');
    useCad.setState({ history: [] });
    await submit('?line');
    expect(useCad.getState().history.join('\n')).toContain('LINES');
    useCad.setState({ history: [] });
    await submit('HELP nosuchword');
    expect(useCad.getState().history.join('\n')).toContain('not a command');
    // HELP alone asks for the word; Enter with none lists every command.
    useCad.setState({ history: [] });
    await submit('HELP');
    expect(useCad.getState().step?.want).toBe('text');
    await submit('loft');
    expect(useCad.getState().step).toBeNull();
    expect(useCad.getState().history.join('\n')).toContain('Loft: LOFT');
    useCad.setState({ history: [] });
    await submit('HELP');
    await submit('');
    expect(useCad.getState().history.length).toBeGreaterThan(10);
  });
});
