/**
 * The divider of the Properties panel's two columns (forum topic 661 item 1.1, topic 571; decision 5180): a slim bar above the rows
 * with “Name” and “Value” and the one separator, dragged (or moved with the arrow keys; double-click or Home: the default) and kept
 * on this computer. `usePropsColumns` sets the panel's width variable and says when it is too narrow for two columns.
 */

import { useEffect, useRef, useState, type CSSProperties, type KeyboardEvent as ReactKeyboardEvent, type PointerEvent as ReactPointerEvent, type RefObject } from 'react';
import { setPrefs, usePrefs } from '../../app/prefs';
import { dragNameWidth, NAME_WIDTH_DEFAULT, nameWidthByKey, stacked } from './columns';

/** The panel's style (its names' share) and whether it stacks; `ref` is the panel's element, watched for its width. */
export function usePropsColumns(ref: RefObject<HTMLElement | null>): { style: CSSProperties | undefined; stack: boolean } {
  const width = usePrefs((p) => p.propsNameWidth);
  const [stack, setStack] = useState(false);
  useEffect(() => {
    const el = ref.current;
    if (!el || typeof ResizeObserver === 'undefined') return;
    const update = () => setStack(stacked(el.clientWidth));
    update();
    const ro = new ResizeObserver(update);
    ro.observe(el);
    return () => ro.disconnect();
  }, [ref]);
  return { style: width != null ? ({ '--props-name-w': `${width}%` } as CSSProperties) : undefined, stack };
}

export function ColumnsBar() {
  const width = usePrefs((p) => p.propsNameWidth);
  const shown = width ?? NAME_WIDTH_DEFAULT;
  const bar = useRef<HTMLDivElement>(null);
  const start = (e: ReactPointerEvent) => {
    if (e.button !== 0 || !bar.current) return;
    e.preventDefault();
    const x0 = e.clientX, w0 = shown, total = bar.current.getBoundingClientRect().width;
    const move = (ev: PointerEvent) => setPrefs({ propsNameWidth: dragNameWidth(w0, ev.clientX - x0, total) });
    const stop = () => { window.removeEventListener('pointermove', move); window.removeEventListener('pointerup', stop); window.removeEventListener('pointercancel', stop); };
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', stop);
    window.addEventListener('pointercancel', stop);
  };
  const key = (e: ReactKeyboardEvent) => {
    const next = nameWidthByKey(shown, e.key, e.shiftKey);
    if (next == null) return;
    e.preventDefault();
    setPrefs({ propsNameWidth: next === NAME_WIDTH_DEFAULT ? null : next });
  };
  return (
    <div className="props-columns" ref={bar} data-testid="props-columns" style={{ '--props-name-w': `${shown}%`, '--props-name-n': shown } as CSSProperties}>
      <span className="props-columns-name">Name</span>
      <span className="props-columns-value">Value</span>
      <div className="props-columns-sep" role="separator" aria-orientation="vertical" aria-label="Width of the names" aria-valuemin={25} aria-valuemax={65} aria-valuenow={shown}
        tabIndex={0} title="Drag to change the width of the names · double-click: back to the default" data-testid="props-columns-sep"
        onPointerDown={start} onKeyDown={key} onDoubleClick={() => setPrefs({ propsNameWidth: null })} />
    </div>
  );
}
