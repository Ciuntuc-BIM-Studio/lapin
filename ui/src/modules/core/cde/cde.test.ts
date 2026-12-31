import { describe, expect, it } from 'vitest';
import { compareRevisions, containerFor, formatSize, groupFindings, isRevision, issuedSummary, issuePhase, nextRevision, revisionFits, revisionFor, type Finding, type IssuePhase, type IssueResult } from './cde';

describe('revisions as ISO 19650-2 has them', () => {
  it('go P01, P02… and C01, C02…, a contractual issue starting at C01', () => {
    expect(nextRevision(null)).toBe('P01');
    expect(nextRevision(undefined, true)).toBe('C01');
    expect(nextRevision('P01')).toBe('P02');
    expect(nextRevision('P09')).toBe('P10');
    expect(nextRevision('P099')).toBe('P100');
    expect(nextRevision('P03', true)).toBe('C01');
    expect(nextRevision('C01')).toBe('C02');
    expect(nextRevision('C02', false)).toBe('C02');
    expect(nextRevision('odd')).toBe('P01');
  });

  it('are recognised', () => {
    expect(isRevision('P01')).toBe(true);
    expect(isRevision('C12')).toBe(true);
    expect(isRevision('P1')).toBe(false);
    expect(isRevision('R01')).toBe(false);
  });

  it('suggest the container from the status', () => {
    expect(containerFor('S0')).toBe('WIP');
    expect(containerFor('S2')).toBe('Shared');
    expect(containerFor('S7')).toBe('Shared');
    expect(containerFor('A1')).toBe('Published');
    expect(containerFor('B3')).toBe('Published');
    expect(containerFor('CR')).toBe('Published');
  });
});

describe('the findings list', () => {
  const rules = [{ id: 'titleBlock', label: 'Title block', blocking: true }, { id: 'roomNumber', label: 'Room numbers', blocking: false }, { id: 'naming', label: 'File name', blocking: true }];
  const findings: Finding[] = [
    { rule: 'roomNumber', severity: 'warn', message: 'Room „Kitchen” has no number.', entityId: 'r1' },
    { rule: 'titleBlock', severity: 'warn', message: 'Checked by is empty.', sheetId: 's1' },
    { rule: 'titleBlock', severity: 'block', message: 'Drawn by is empty.', sheetId: 's1' },
    { rule: 'company', severity: 'block', message: 'The company says no.' },
  ];

  it('groups by rule, the blocking groups first, a rule the engine did not name kept by its id', () => {
    const groups = groupFindings(findings, rules);
    expect(groups.map((g) => g.id)).toEqual(['titleBlock', 'company', 'roomNumber']);
    expect(groups[0].label).toBe('Title block');
    expect(groups[0].blocking).toBe(true);
    expect(groups[0].findings.map((f) => f.severity)).toEqual(['warn', 'block']);
    expect(groups[1].label).toBe('company');
    expect(groups[2].blocking).toBe(false);
  });

  it('is empty for no findings', () => {
    expect(groupFindings([], rules)).toEqual([]);
  });
});

describe('the Issue dialog after an issue', () => {
  const result: IssueResult = {
    id: 'i1', number: 1, name: 'Issue 1', at: '2026-10-31T09:00:00Z', revision: 'P01', status: 'S2', container: 'Shared', folder: null, note: null, version: 1,
    files: [
      { name: 'HOUSE-CBS-ZZ-00-DR-A-0101_S2_P01.pdf', kind: 'pdf', sheetId: 's1', sha256: 'a'.repeat(64), size: 2048, stored: true },
      { name: 'HOUSE-CBS-ZZ-ZZ-M3-A-0001_S2_P01.ifc', kind: 'ifc', sha256: 'b'.repeat(64), size: 9_000_000 },
      { name: 'HOUSE-CBS-ZZ-ZZ-IE-A-0001_S2_P01.json', kind: 'json', sha256: 'c'.repeat(64), size: 400, stored: true },
    ],
    path: null, warnings: [], saved: true,
  };

  it('shows the issue made, as issued, until a new one is started', () => {
    let phase: IssuePhase = { kind: 'form' };
    phase = issuePhase(phase, { type: 'start' });
    expect(phase.kind).toBe('issuing');
    phase = issuePhase(phase, { type: 'issued', result });
    expect(phase).toEqual({ kind: 'done', result });
    // The project changing after the issue (its record, the next number) does not move what is shown: only a new issue would.
    expect(issuePhase(phase, { type: 'start' })).toBe(phase);
    expect(issuePhase(phase, { type: 'failed' })).toBe(phase);
    expect(issuePhase(phase, { type: 'new' })).toEqual({ kind: 'form' });
    // A refused issue brings the form back.
    expect(issuePhase({ kind: 'issuing' }, { type: 'failed' })).toEqual({ kind: 'form' });
  });

  it('names the issue by its own number, revision and files, the kept ones told apart', () => {
    const s = issuedSummary(result);
    expect(s.title).toBe('Issue 1 · P01 S2 · Shared');
    expect(s.files.map((f) => f.name)).toEqual(result.files.map((f) => f.name));
    expect(s.files.map((f) => f.kept)).toEqual([true, false, true]);
    expect(s.kept).toBe(2);
    expect(s.where).toBe('');
    expect(issuedSummary({ ...result, path: '/cde/Shared' }).where).toBe('/cde/Shared');
  });

  it('gives sizes as people read them', () => {
    expect(formatSize(512)).toBe('512 B');
    expect(formatSize(2048)).toBe('2 kB');
    expect(formatSize(9_000_000)).toBe('8.6 MB');
  });
});

describe('a new revision of an earlier issue (ISO 19650: the same documents issued again)', () => {
  it('orders revisions P before C, then by number, as the engine does', () => {
    expect(compareRevisions('P01', 'P02')).toBeLessThan(0);
    expect(compareRevisions('P10', 'P09')).toBeGreaterThan(0);
    expect(compareRevisions('C01', 'P99')).toBeGreaterThan(0);
    expect(compareRevisions('P02', 'P02')).toBe(0);
  });

  it('proposes the revision after that issue\'s last, C01 once contractual, and the project\'s next for a new issue', () => {
    expect(revisionFor({ lastRevision: 'P01' }, false, 'P07')).toBe('P02');
    expect(revisionFor({ lastRevision: 'P02' }, true, 'P07')).toBe('C01');
    expect(revisionFor({ lastRevision: 'C01' }, true, 'P07')).toBe('C02');
    expect(revisionFor(null, false, 'P07')).toBe('P08');
    expect(revisionFor(null, false, null)).toBe('P01');
  });

  it('takes only a revision after the issue\'s last for a new revision, any for a new issue', () => {
    expect(revisionFits('P02', { lastRevision: 'P01' })).toBe(true);
    expect(revisionFits('P01', { lastRevision: 'P01' })).toBe(false);
    expect(revisionFits('P01', { lastRevision: 'C01' })).toBe(false);
    expect(revisionFits('C01', { lastRevision: 'P04' })).toBe(true);
    expect(revisionFits('P01', null)).toBe(true);
    expect(revisionFits('X1', null)).toBe(false);
  });
});

describe('a revision from the issue\'s date', () => {
  it('accepts {revision.date} with a pattern, and fits any series', () => {
    expect(isRevision('{revision.date:yyMMdd}')).toBe(true);
    expect(isRevision('{revision.date}')).toBe(true);
    expect(isRevision('{sheet.date:yyMMdd}')).toBe(false);
    expect(revisionFits('{revision.date:yyMMdd}', { lastRevision: 'P05' })).toBe(true);
  });
  it('proposes the last revision code again, else P/C as before', () => {
    expect(revisionFor({ lastRevision: '261230', revisionCode: '{revision.date:yyMMdd}' }, false, 'P07')).toBe('{revision.date:yyMMdd}');
    expect(revisionFor(null, false, '261230', '{revision.date:yyMMdd}')).toBe('{revision.date:yyMMdd}');
    expect(revisionFor({ lastRevision: 'P01' }, false, 'P07')).toBe('P02');
    expect(revisionFor(null, false, 'P07', null)).toBe('P08');
  });
});
