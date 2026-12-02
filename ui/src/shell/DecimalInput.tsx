/**
 * A decimal field that takes '.' and ',' as the decimal mark whatever the locale (a number input read '0.5' as 0.0015 where
 * the mark is a comma). It keeps what is typed while the text is half-written ('0,'), calls `onValue` for every valid
 * number, and shows the value again when left.
 */
import { useEffect, useState, type CSSProperties } from 'react';
import { parseDecimal } from '../app/decimal';

export function DecimalInput({ value, onValue, min, max, disabled, style, ...rest }: {
  value: number; onValue: (n: number) => void; min?: number; max?: number; disabled?: boolean; style?: CSSProperties; 'aria-label'?: string;
}) {
  const [text, setText] = useState(String(value));
  const [editing, setEditing] = useState(false);
  useEffect(() => { if (!editing) setText(String(value)); }, [value, editing]);
  return (
    <input type="text" inputMode="decimal" value={text} disabled={disabled} style={style} {...rest}
      onFocus={() => setEditing(true)}
      onBlur={() => { setEditing(false); setText(String(value)); }}
      onChange={(e) => {
        setText(e.target.value);
        const n = parseDecimal(e.target.value);
        if (n == null) return;
        onValue(Math.min(max ?? Infinity, Math.max(min ?? -Infinity, n)));
      }} />
  );
}
