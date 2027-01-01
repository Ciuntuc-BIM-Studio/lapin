/**
 * The open Parts editor windows in the project's window (docs/plan-parts-editor-window.md §4.1): one chip per part document in the
 * tabs' row ("Table ↗"), marked when it holds changes not loaded into the project; a click brings its window forward. Shown only
 * in the project's own windows, and only while a part is open.
 */

import { useEffect } from 'react';
import { Shapes } from 'lucide-react';
import { focusPartWindow, followOpenParts, useOpenParts } from '../app/partWindows';
import { thisPartWindow } from '../engine/partDocument';
import { isGuest } from '../engine/share';

export function PartWindowChips() {
  const documents = useOpenParts((s) => s.documents);
  useEffect(() => { if (!thisPartWindow && !isGuest()) followOpenParts(); }, []);
  if (thisPartWindow || documents.length === 0) return null;
  return (
    <span className="part-chips" aria-label="Parts editor windows" data-testid="part-chips">
      {documents.map((d) => (
        <button type="button" key={d.document} className={`part-chip${d.changed ? ' changed' : ''}`} data-document={d.document}
          title={d.changed ? 'Bring the Parts editor window forward (changes not loaded into the project)' : 'Bring the Parts editor window forward'}
          onClick={() => void focusPartWindow(d)}>
          <Shapes size={13} /><span data-no-i18n>{d.name}</span><span aria-hidden>↗</span>
        </button>
      ))}
    </span>
  );
}
