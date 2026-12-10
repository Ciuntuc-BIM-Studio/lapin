import { ChevronDown } from 'lucide-react';
import type { ToolDef } from '../platform/module';
import { openPulldownAt } from './pulldown';

/** The arrow of a split button (forum topic 439): a button of its own that opens the list of its variants under it. */
export function SplitArrow({ tool, size = 10 }: { tool: ToolDef; size?: number }) {
  return (
    <button type="button" className="tool-split-arrow" aria-label={`${tool.label}: more`} aria-haspopup="menu" data-split-arrow={tool.id}
      onClick={(e) => { e.stopPropagation(); openPulldownAt(tool, e.currentTarget.parentElement ?? e.currentTarget); }}>
      <ChevronDown size={size} strokeWidth={2} aria-hidden />
    </button>
  );
}
