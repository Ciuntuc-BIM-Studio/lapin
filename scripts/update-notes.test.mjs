import { test } from 'node:test';
import assert from 'node:assert/strict';
import { MANIFEST_CHARS, MANIFEST_LINES, manifestNotes } from './update-notes.mjs';

test('short notes pass unchanged', () => {
  assert.equal(manifestNotes('Lapin 0.1.2\n\nNew\n- One thing'), 'Lapin 0.1.2\n\nNew\n- One thing');
});

test('long notes are cut to fit the update window of every build (report 195)', () => {
  const body = ['Lapin 0.1.2150', '', 'New', ...Array.from({ length: 40 }, (_, i) => `- Feature ${i} ${'x'.repeat(150)}`)].join('\n');
  const out = manifestNotes(body, 'https://lapinbim.com/releases/');
  const lines = out.split('\n');
  assert.ok(lines.length <= 10, `${lines.length} lines`);
  assert.ok(out.length <= 700, `${out.length} chars`);
  assert.equal(lines.at(-1), 'All changes: https://lapinbim.com/releases/');
  assert.equal(lines.at(-2), '…');
  assert.ok(lines.slice(0, -2).length <= MANIFEST_LINES);
  assert.ok(lines.slice(0, -2).join('\n').length <= MANIFEST_CHARS);
  assert.ok(lines.every((l) => l.length <= 120 || l.startsWith('All changes')));
});

test('blank runs collapse and no link is added when nothing was cut', () => {
  assert.equal(manifestNotes('\n\nA\n\n\n\nB\n\n', 'https://x'), 'A\n\nB');
});

test('empty notes stay empty', () => {
  assert.equal(manifestNotes(''), '');
  assert.equal(manifestNotes(null), '');
});
