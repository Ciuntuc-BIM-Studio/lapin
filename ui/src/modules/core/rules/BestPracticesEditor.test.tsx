import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { BestPracticesEditor } from './RulesDialog';

/**
 * Issue #185: ionuting asked that a practice's `source` be free text the user writes, never prefilled by Lapin, since the
 * practices are the user's own. The editor's Asked by field therefore starts empty, with no example text to copy.
 */
describe('the Asked by field of a best practice (issue #185)', () => {
  it('starts empty and shows no example text', () => {
    const html = renderToStaticMarkup(
      <BestPracticesEditor values={{ items: [{ key: 'concrete.leverArm', limit: 0.95 }] }} readOnly={false} onChange={() => true} setProblem={() => {}} />,
    );
    expect(html).toMatch(/data-testid="rule-best-practice-source-concrete\.leverArm"[^>]*value=""/);
    expect(html).not.toContain('placeholder');
    expect(html).not.toContain('Office rule');
  });

  it('shows what the user wrote', () => {
    const html = renderToStaticMarkup(
      <BestPracticesEditor values={{ items: [{ key: 'concrete.leverArm', limit: 0.95, source: 'Office practice, client A' }] }} readOnly={false} onChange={() => true} setProblem={() => {}} />,
    );
    expect(html).toMatch(/data-testid="rule-best-practice-source-concrete\.leverArm"[^>]*value="Office practice, client A"/);
  });
});
