import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { EngineClient } from './client';
import { EngineError, problemOf, userText } from './engineError';

class FakeSocket {
  static all: FakeSocket[] = [];
  static readonly OPEN = 1;
  readyState = 0;
  binaryType = '';
  sent: { id: number }[] = [];
  onopen: (() => void) | null = null;
  onclose: (() => void) | null = null;
  onerror: (() => void) | null = null;
  onmessage: ((ev: { data: unknown }) => void) | null = null;
  constructor(public readonly url: string) { FakeSocket.all.push(this); }
  send(text: string) { this.sent.push(JSON.parse(text)); }
  close() { this.onclose?.(); }
}

const nodes = new Map([['2O2Fr$t4X7Zf8NOew3FNr2', { name: 'Brick 285', type: 'IfcWall' }]]);

describe('the engine error contract (audit P16b)', () => {
  beforeEach(() => { FakeSocket.all = []; vi.stubGlobal('WebSocket', FakeSocket); vi.useFakeTimers(); });
  afterEach(() => { vi.useRealTimers(); vi.unstubAllGlobals(); });

  it('a refusal with a code rejects with its user message, focus ids and detail; the message stays the engine text', async () => {
    const client = new EngineClient(async () => 'ws://test', 50);
    const started = client.start();
    await Promise.resolve(); await Promise.resolve();
    const socket = FakeSocket.all[FakeSocket.all.length - 1];
    socket.readyState = 1; socket.onopen?.();
    await started;
    const call = client.call('doc.execute', {});
    const detail = '„Brick 285” is pinned: unpin it first (Modify → Unpin, or untick Pinned in its properties).';
    socket.onmessage?.({ data: JSON.stringify({ id: socket.sent[0].id, error: detail, code: 'refused-pinned', userMessage: '“{name}” is pinned: unpin it first.', focusIds: ['2O2Fr$t4X7Zf8NOew3FNr2'], detail }) });
    const e = await call.catch((x: unknown) => x);
    expect(e).toBeInstanceOf(EngineError);
    expect((e as Error).message).toBe(detail);
    expect(problemOf(e)).toMatchObject({ code: 'refused-pinned', focusIds: ['2O2Fr$t4X7Zf8NOew3FNr2'] });
  });

  it('an old-style error has no contract', () => {
    expect(problemOf(new EngineError('Something went wrong.'))).toBeNull();
    expect(problemOf(new Error('x'))).toBeNull();
  });

  it('fills the name and the class after translating the phrase, and offers to show only what the model holds', () => {
    const say = (p: string) => (p === '“{name}” is no {class}.' ? '„{name}” nu este {class}.' : p === 'building storey' ? 'nivel' : p);
    const r = userText({ error: 'There is no IfcBuildingStorey 2O2Fr$t4X7Zf8NOew3FNr2.', code: 'wrong-kind', userMessage: '“{name}” is no {class}.', focusIds: ['2O2Fr$t4X7Zf8NOew3FNr2', 'gone'], class: 'IfcBuildingStorey', detail: 'There is no IfcBuildingStorey 2O2Fr$t4X7Zf8NOew3FNr2.' }, nodes, say);
    expect(r.text).toBe('„Brick 285” nu este nivel.');
    expect(r.focus).toEqual(['2O2Fr$t4X7Zf8NOew3FNr2']);
    expect(r.details).toBe('There is no IfcBuildingStorey 2O2Fr$t4X7Zf8NOew3FNr2.');
  });

  it('a message that is its own detail shows no Details', () => {
    const r = userText({ error: 'The model has no project.', code: 'no-project', userMessage: 'The model has no project.', detail: 'The model has no project.' }, nodes);
    expect(r).toEqual({ text: 'The model has no project.', details: null, focus: [] });
  });
});
