/** The project browser's Ideation boards: each opens the board's view; + makes a new one. */

import { ChevronDown, ChevronRight, Lightbulb, Plus } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { newBoard, openPanel, projectBoards, useIdeation, VIEW_KIND } from './store';

export function IdeationBrowser() {
  const nodes = useSession((s) => s.nodes);
  const boards = useMemo(() => projectBoards(nodes), [nodes]);
  const open = useIdeation((s) => s.boardId);
  const shown = useUi((s) => s.view === VIEW_KIND);
  const [folded, setFolded] = useState(false);
  return (
    <div className="tree-group" data-testid="browser-ideation">
      <div className="tree-label">
        <button type="button" className="icon mini fold" title={folded ? 'Expand' : 'Collapse'} aria-label={folded ? 'Expand' : 'Collapse'} onClick={() => setFolded(!folded)}>{folded ? <ChevronRight size={12} /> : <ChevronDown size={12} />}</button>
        <Lightbulb size={13} />Ideation boards<span className="count">{boards.length}</span>
        <button type="button" className="icon mini" title="New ideation board" aria-label="New ideation board" onClick={() => void newBoard().then((id) => { if (id) void openPanel(id); })}><Plus size={14} /></button>
      </div>
      {!folded && boards.map((b) => (
        <span key={b.id} className="tree-row">
          <button type="button" className={`tree-item${shown && open === b.id ? ' on' : ''}`} data-no-i18n="" data-ideation-row={b.id} onClick={() => void openPanel(b.id)}>{b.name}</button>
        </span>
      ))}
      {!folded && boards.length === 0 && <p className="muted small pad">No ideation boards yet: + makes one.</p>}
    </div>
  );
}
