import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { BestPractices } from './ChecksSection';

/**
 * Issue #185: a reader of the practice table must not take a row of passes for a verdict on the elements the practice never
 * reads. The line under the table says what it reads and what it does not, whatever the rows say.
 */
describe('the line under the project best practices table on what it does not measure (issue #185)', () => {
  const scope = [{ key: 'concrete.leverArm', name: 'Lever arm z/d', measured: 'concrete beams in bending', notMeasured: 'slabs and columns' }];
  const pass = { key: 'concrete.leverArm', name: 'Lever arm z/d', elementId: 'beam-1', elementName: 'B30x50', value: 0.95, limit: 0.95, ok: true, combinationName: 'ULS 1' };

  it('shows with every row passing, so a Pass is not read as covering slabs and columns', () => {
    const html = renderToStaticMarkup(<BestPractices rules={1} rows={[pass, { ...pass, elementId: 'beam-2' }]} total={2} scope={scope} />);
    expect(html).toContain('Pass');
    expect(html).toContain('Lever arm z/d is read on concrete beams in bending only.');
    expect(html).toContain('Not measured yet: slabs and columns.');
    expect(html).toContain('A Pass covers the rows listed and nothing else.');
  });

  it('shows a row where As,min governs as not measured, not as a Fail (decision 1129)', () => {
    const na = { ...pass, elementId: 'beam-3', value: null, ok: null, notMeasured: 'As,min governs' };
    const html = renderToStaticMarkup(<BestPractices rules={1} rows={[pass, na]} total={2} scope={scope} />);
    expect(html).toContain('As,min governs');
    expect(html).toContain('Not measured');
    expect(html).not.toContain('Fail');
  });

  it('says it too when no element here gives the value', () => {
    const html = renderToStaticMarkup(<BestPractices rules={1} rows={[]} total={0} scope={scope} />);
    expect(html).toContain('no element here gives the value it reads');
    expect(html).toContain('Not measured yet: slabs and columns.');
  });

  it('says nothing when the pack lists no practice', () => {
    expect(renderToStaticMarkup(<BestPractices rules={0} rows={[]} total={0} scope={[]} />)).toBe('');
  });
});
