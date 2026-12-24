/**
 * The Prompt history (in-app report #248): the command line's whole history, as AutoCAD's and BricsCAD's F2 window shows
 * it: the commands started, each prompt with what was typed or clicked, and what the commands answered. Its text can be
 * selected and copied, or copied whole; F2 (Command line: Prompt history) opens and closes it, Esc closes it.
 */

import { useEffect, useRef } from 'react';
import { create } from 'zustand';
import { Copy, X } from 'lucide-react';
import { useCad } from './session';
import { bindingText } from '../../app/commands';
import { notify } from '../../app/store';
import { t } from '../../i18n';

export const usePromptHistory = create<{ open: boolean }>(() => ({ open: false }));

export const togglePromptHistory = (): void => usePromptHistory.setState((s) => ({ open: !s.open }));

/** The history as one text, a line each (what Copy all puts on the clipboard). */
export const historyText = (lines: readonly string[]): string => lines.join('\n');

export function PromptHistory() {
  const open = usePromptHistory((s) => s.open);
  const history = useCad((s) => s.history);
  const body = useRef<HTMLPreElement>(null);
  // The newest line in sight, as the command line has it.
  useEffect(() => { if (open && body.current) body.current.scrollTop = body.current.scrollHeight; }, [open, history]);
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape' && body.current?.contains(document.activeElement)) { e.preventDefault(); usePromptHistory.setState({ open: false }); } };
    window.addEventListener('keydown', onKey, true);
    return () => window.removeEventListener('keydown', onKey, true);
  }, [open]);
  if (!open) return null;
  const key = bindingText('app.promptHistory').split(', ')[0];
  const copyAll = () => {
    const text = historyText(history);
    void navigator.clipboard?.writeText(text).then(() => notify('The prompt history is on the clipboard.'), () => notify('The clipboard could not be written: select the lines and copy them.'));
  };
  return (
    <div className="prompt-history" role="region" aria-label="Prompt history" data-testid="prompt-history">
      <div className="prompt-history-head">
        <span className="grow">{t('Prompt history')}{key ? ` (${key})` : ''}</span>
        <button type="button" className="icon mini" title="Copy all" aria-label="Copy all" data-testid="prompt-history-copy" onClick={copyAll}><Copy size={13} /></button>
        <button type="button" className="icon mini" title="Close" aria-label="Close" onClick={() => usePromptHistory.setState({ open: false })}><X size={13} /></button>
      </div>
      <pre ref={body} className="prompt-history-body" tabIndex={0} data-no-i18n>
        {history.length ? historyText(history) : t('Nothing yet: the commands, their prompts and what was typed appear here.')}
      </pre>
    </div>
  );
}
