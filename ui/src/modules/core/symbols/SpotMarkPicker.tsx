/**
 * A spot level's mark chosen (forum topic 364, decision 1123): inherited (the standards', or an open triangle), one of Lapin's
 * triangles, or a symbol picked with its preview (the level's category first).
 */

import { useEffect, useState } from 'react';
import { SymbolPicker, useSymbolList } from './SlotPicker';
import { SPOT_MARK_LABELS, SPOT_MARK_STYLES, spotMarkChoice } from './spotMark';

export function SpotMarkPicker({ value, onChange, inheritLabel, field }: {
  value: string | null | undefined; onChange: (mark: string | null) => void; inheritLabel: string; field: string;
}) {
  const list = useSymbolList();
  const stored = spotMarkChoice(value);
  // "A symbol…" chosen before one is picked: the picker shows, nothing is stored yet.
  const [wantSymbol, setWantSymbol] = useState(false);
  useEffect(() => setWantSymbol(false), [value]);
  const choice = wantSymbol ? 'symbol' : stored;
  return (
    <>
      <select data-field={field} value={choice} onChange={(e) => {
        const v = e.target.value;
        if (v === 'symbol') { setWantSymbol(true); return; }
        setWantSymbol(false);
        onChange(v || null);
      }}>
        <option value="">{inheritLabel}</option>
        {SPOT_MARK_STYLES.map((s) => <option key={s} value={s}>{SPOT_MARK_LABELS[s]}</option>)}
        <option value="symbol">A symbol…</option>
      </select>
      {choice === 'symbol' && (
        <SymbolPicker field={`${field}-symbol`} value={stored === 'symbol' ? (value ?? null) : null} list={list} category="level" noneLabel="Choose a symbol"
          onChange={(id) => { if (id) onChange(id); else { setWantSymbol(false); onChange(null); } }} />
      )}
    </>
  );
}
