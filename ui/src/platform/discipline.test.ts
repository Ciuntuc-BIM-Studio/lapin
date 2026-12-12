import { describe, expect, it } from 'vitest';
import { Box } from 'lucide-react';
import { disciplineIcon, disciplineOf, withDisciplines } from './discipline';
import type { LapinModule, ToolDef } from './module';

const tool = (id: string, label = id, extra: Partial<ToolDef> = {}): ToolDef => ({ id, label, icon: Box, ...extra });
const mod = (id: string, tools: ToolDef[]): LapinModule => ({ id, tabs: [{ id: 't', label: 'T', order: 1, groups: [{ label: 'G', tools, small: tools }] }], hotbar: tools } as unknown as LapinModule);

describe('the discipline of a tool', () => {
  it('follows its module', () => {
    expect(disciplineOf('architecture', tool('a.wall'))).toBe('architecture');
    expect(disciplineOf('transport', tool('t.lift'))).toBe('architecture'); // lifts and escalators are a building's
    for (const m of ['structure', 'steel', 'wood', 'rebar', 'analysis']) expect(disciplineOf(m, tool('x'))).toBe('structure');
    for (const m of ['civil', 'sitework', 'garden']) expect(disciplineOf(m, tool('x'))).toBe('civil');
  });
  it('is none for the general tools and for modules it does not know', () => {
    for (const m of ['core', 'drafting', 'studio', 'phases', 'cost', 'planning', 'urban', 'some-premium', '']) expect(disciplineOf(m, tool('x'))).toBeNull();
  });
  it('lets a tool say its own, and reads the service of a MEP tool', () => {
    expect(disciplineOf('drafting', tool('x', 'X', { discipline: 'civil' }))).toBe('civil');
    expect(disciplineOf('mep', tool('mep.run', 'Duct run'))).toBe('mechanical');
    expect(disciplineOf('mep', tool('mep.outlet', 'Outlet'))).toBe('electrical');
    expect(disciplineOf('mep', tool('mep.sink', 'Kitchen sink'))).toBe('plumbing');
    expect(disciplineOf('mep', tool('mep.smokeDetector', 'Smoke detector'))).toBe('fire');
    expect(disciplineOf('mep', tool('mep.hydrant', 'Fire hydrant'))).toBe('fire');
    expect(disciplineOf('mep', tool('mep.dataOutlet', 'Data outlet'))).toBe('telecom');
    expect(disciplineOf('mep', tool('mep.more.newSystem', 'New system'))).toBe('mechanical');
  });
});

describe('tagging the modules', () => {
  it('tags the icons of a discipline module (ribbon, small tools, quick tools) and leaves the others as they are', () => {
    const arch = mod('architecture', [tool('a.wall')]);
    const draft = mod('drafting', [tool('d.line')]);
    const foreign = mod('premium', [tool('p.x')]);
    const [a, d, f] = withDisciplines([arch, draft, foreign]);
    expect(d.tabs![0].groups[0].tools[0].icon).toBe(Box);
    expect(f.tabs![0].groups[0].tools[0].icon).toBe(Box);
    expect(a.tabs![0].groups[0].tools[0].icon).toBe(disciplineIcon(Box, 'architecture'));
    expect(a.tabs![0].groups[0].small![0].icon).not.toBe(Box);
    expect(a.hotbar![0].icon).toBe(disciplineIcon(Box, 'architecture'));
    expect(a.tabs![0].groups[0].tools[0].id).toBe('a.wall');
    withDisciplines([arch]); // again: not wrapped twice
    expect(a.tabs![0].groups[0].tools[0].icon).toBe(disciplineIcon(Box, 'architecture'));
  });
  it('tags the tools of a pulldown and keeps one component per icon and discipline', () => {
    const pull = tool('a.pull', 'Pull', { items: [tool('a.in')] });
    const [a] = withDisciplines([mod('structure', [pull])]);
    expect(a.tabs![0].groups[0].tools[0].items![0].icon).toBe(disciplineIcon(Box, 'structure'));
    expect(disciplineIcon(Box, 'structure')).toBe(disciplineIcon(Box, 'structure'));
  });
});
