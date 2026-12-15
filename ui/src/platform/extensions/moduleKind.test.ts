import { describe, expect, it } from 'vitest';
import { acceptTerms, FULL_ACCESS, moduleStatus, sideloadOff, useEngineModules, type EngineExtension } from './moduleKind';

const e = (o: Partial<EngineExtension>): EngineExtension => ({ id: 'ro.test.x', status: 'loaded', enabled: true, pendingRemoval: false, ...o });

describe('an extension module in Installed', () => {
  it('says nothing when it runs, and why when it was refused or its interface left out', () => {
    expect(moduleStatus(e({}))).toBeNull();
    expect(moduleStatus(e({ status: 'failed', problem: 'It needs „planning”.' }))).toEqual({ text: 'Not loaded:', detail: 'It needs „planning”.', problem: true });
    expect(moduleStatus(e({}), 'it asks for SDK 2.x')).toEqual({ text: 'Its interface was left out:', detail: 'it asks for SDK 2.x', problem: true });
    expect(moduleStatus(undefined, 'it has no interface code')?.problem).toBe(true);
    expect(moduleStatus(undefined)).toBeNull();
  });

  it('says when the catalogue withdrew it, with its reason: refused at this start, or turned off at the next', () => {
    const revoked = { reason: 'It sends the project away.', date: '2026-11-27' };
    expect(moduleStatus(e({ status: 'failed', problemKind: 'revoked', problem: 'Lapin Extensions withdrew this version on 2026-11-27: It sends the project away.', revoked })))
      .toEqual({ text: 'Withdrawn by Lapin Extensions:', detail: 'It sends the project away.', problem: true });
    expect(moduleStatus(e({ status: 'failed', problemKind: 'revoked', problem: 'Gone.' }))).toEqual({ text: 'Withdrawn by Lapin Extensions:', detail: 'Gone.', problem: true });
    expect(moduleStatus(e({ revoked }))).toEqual({ text: 'Withdrawn by Lapin Extensions; it is turned off when Lapin restarts:', detail: 'It sends the project away.', problem: true });
    expect(moduleStatus(e({ revoked, pendingRemoval: true }))?.text).toBe('Removed when Lapin restarts.');
  });

  it('says what the next start changes', () => {
    expect(moduleStatus(e({ pendingRemoval: true }))?.text).toBe('Removed when Lapin restarts.');
    expect(moduleStatus(e({ status: 'pending' }))?.text).toBe('Loads when Lapin restarts.');
    expect(moduleStatus(e({ nextVersion: '1.1.0' }))).toMatchObject({ detail: '1.1.0', problem: false });
    expect(moduleStatus(e({ status: 'disabled', enabled: false }))?.text).toBe('Off.');
    expect(moduleStatus(e({ status: 'disabled', enabled: true }))?.text).toBe('Turns on when Lapin restarts.');
    expect(moduleStatus(e({ enabled: false }))?.text).toBe('Turns off when Lapin restarts.');
  });
});

describe('the terms at install', () => {
  it('shows the permission and the licence, then the agreement to accept; no at either step installs nothing', async () => {
    const asked: string[] = [];
    const yes = (q: string) => { asked.push(q); return true; };
    expect(await acceptTerms({ name: 'Planning+' }, { license: 'LicenseRef-X', licenseText: 'Terms.', eula: { version: '2', text: 'Agreement.' } }, yes)).toBe(true);
    expect(asked[0]).toContain(FULL_ACCESS);
    expect(asked[0]).toContain('LicenseRef-X');
    expect(asked[1]).toContain('Agreement.');
    expect(asked[1]).toContain('I accept');
    expect(await acceptTerms({ name: 'P' }, { license: 'L', eula: { version: '1' } }, (q) => !q.includes('agreement'))).toBe(false);
    expect(await acceptTerms({ name: 'P' }, { license: 'L' }, () => false)).toBe(false);
    let n = 0;
    expect(await acceptTerms({ name: 'P' }, { license: 'L' }, () => { n++; return true; })).toBe(true);
    expect(n).toBe(1);
  });
});

describe("the edition's \"sideload\" (decision 3580)", () => {
  it('hides Install from file… only when the engine said false', () => {
    expect(sideloadOff({ sideload: false })).toBe(true);
    expect(sideloadOff({ sideload: true })).toBe(false);
    // Before the engine's list is read, nothing is hidden (the engine refuses with why anyway).
    expect(sideloadOff()).toBe(false);
    useEngineModules.setState({ sideload: false, read: true });
    expect(sideloadOff()).toBe(true);
    useEngineModules.setState({ sideload: true, read: false });
  });
});
