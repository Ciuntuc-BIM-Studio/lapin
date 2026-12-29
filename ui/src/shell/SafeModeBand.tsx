/** The band safe mode shows (report 172, decision 1273): why it is on, and the ways back. */

import { ShieldAlert } from 'lucide-react';
import { resetPreferences, restartNormally, useSafeMode, type SafeWhy } from '../app/safeMode';
import { confirmAction } from './prompts';

const WHY: Record<SafeWhy, string> = {
  address: 'Safe mode (?safe=1 in the address):',
  asked: 'Safe mode, as you asked:',
  desktop: 'Safe mode (started with --safe):',
  failedStarts: 'Safe mode: the last starts did not finish.',
};

export function SafeModeBand() {
  const { on, why } = useSafeMode();
  if (!on || !why) return null;
  return (
    <div data-overlay="safe-mode-band" className="safe-mode-band" role="status" data-testid="safe-mode-band">
      <ShieldAlert size={14} />
      <span>{WHY[why]}</span>
      <span>Extensions are off and the workspace is Lapin's default. Your own settings are kept for the next normal start.</span>
      <button type="button" className="btn small" data-action="safe-restart" onClick={() => void restartNormally()}>Restart normally</button>
      <button type="button" className="btn small" data-action="safe-reset" onClick={async () => { if (await confirmAction(RESET_QUESTION)) void resetPreferences(); }}>Reset preferences…</button>
    </div>
  );
}

export const RESET_QUESTION = 'Reset the preferences and the workspace to Lapin\'s defaults? Your libraries, recent projects, language and extensions are kept. Lapin starts again.';
