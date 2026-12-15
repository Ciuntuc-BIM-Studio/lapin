import { describe, expect, it } from 'vitest';
import { formatRepairPrompt, validateLapinCode } from './validate';
import type { Catalogue } from './logic';

const CAT: Catalogue = {
  commands: [
    {
      name: 'architecture.addWall',
      module: 'architecture',
      args: [
        { name: 'storeyId', type: 'str' },
        { name: 'x1', type: 'float' },
        { name: 'y1', type: 'float' },
        { name: 'x2', type: 'float' },
        { name: 'y2', type: 'float' },
        { name: 'height', type: 'float' },
      ],
    },
    {
      name: 'structure.addColumn',
      module: 'structure',
      args: [{ name: 'storeyId', type: 'str' }, { name: 'x', type: 'float' }, { name: 'y', type: 'float' }],
    },
  ],
  queries: [],
};

describe('static pre-flight lapinbim validator', () => {
  it('accepts valid lapin calls and ignores built-in namespaces like lapin.model / lapin.ui', () => {
    const code = [
      's = lapin.model.storeys[0].id',
      'lapin.architecture.add_wall(storey_id=s, x1=0, y1=0, x2=5, y2=0, height=3.0)',
      'lapin.ui.ask("Title", fields={"h": 3})',
    ].join('\n');
    expect(validateLapinCode(code, CAT)).toEqual([]);
  });

  it('catches hallucinated commands and suggests the closest real command', () => {
    const code = 'lapin.architecture.create_wall(x1=0, y1=0)\n';
    const issues = validateLapinCode(code, CAT);
    expect(issues).toHaveLength(1);
    expect(issues[0].kind).toBe('unknown_command');
    expect(issues[0].suggestion).toContain('lapin.architecture.add_wall');
  });

  it('catches wrong keyword arguments and suggests the real snake_case parameter', () => {
    const code = 'lapin.structure.add_column(storey=s, x=1, y=2)\n';
    const issues = validateLapinCode(code, CAT);
    expect(issues).toHaveLength(1);
    expect(issues[0].kind).toBe('unknown_arg');
    expect(issues[0].suggestion).toContain('storey_id');

    const prompt = formatRepairPrompt(code, issues);
    expect(prompt).toContain('storey_id');
  });

  it('accepts the short creators of lapinbim.easy and checks their keywords and positional arguments', () => {
    const ok = [
      'wall((0, 0), (5, 0), h=3, storey="Ground floor")',
      'slab([(0, 0), (5, 0), (5, 4)], t=20*cm)',
      'column((1, 2), 2.8, base=0.1)',
      'w = walls()[0]',
      'door(w, at=1.2, width=0.9)',
      'window(w, at=3, sill=0.9, height=1.2)',
      'room(pts, name="Kitchen")',
      'x = lapin.model.wall(1)',
    ].join('\n');
    expect(validateLapinCode(ok, CAT)).toEqual([]);
    expect(validateLapinCode(ok, null)).toEqual([]);

    const bad = 'wall((0, 0), (5, 0), heigth=3)\ncolumn((1, 2), 3, 4)\nroom(pts, nam="x")\n';
    const issues = validateLapinCode(bad, CAT);
    expect(issues.map((i) => [i.line, i.kind, i.call])).toEqual([[1, 'unknown_arg', 'wall'], [2, 'too_many_args', 'column'], [3, 'unknown_arg', 'room']]);
    expect(issues[0].suggestion).toContain('Use `height`');
    expect(issues[2].suggestion).toContain('Use `name`');
  });

  it('leaves alone a name the code defines itself', () => {
    expect(validateLapinCode('def door(a, b, c):\n    return a\ndoor(1, 2, bogus=3)\n', CAT)).toEqual([]);
    expect(validateLapinCode('wall = walls()[0]\nprint(wall(1, 2, 3))\n', CAT)).toEqual([]);
  });
});
