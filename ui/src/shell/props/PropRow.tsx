/**
 * One row of a panel built from descriptor files (forum topic 571): the dialog frame's row (label, control, a fixed column for
 * reset, Pick and Edit), its label from the registry. Every value looks the same: from its type (the type's value greyed, no
 * dot), changed (a dot and a reset, to its type's or to its default), read only, varies (the selection differs).
 */

import type { ReactNode } from 'react';
import { FrameRow, type RowAction } from '../DialogFrame';
import type { PropertyDescriptor } from './descriptors';

/** What the dot and the reset say, by what the property resets to. */
export function resetWords(d: PropertyDescriptor): { differs: string; reset: string } {
  return d.resetTo === 'type'
    ? { differs: 'Differs from its type', reset: 'Back to the type’s value' }
    : { differs: 'Differs from the default', reset: 'Back to the default' };
}

export function PropRow({ d, name, label, title, letter, differs, onReset, pick, pickNode, edit, testId, children }: {
  d: PropertyDescriptor; name: string;
  /** A label of its own (a base, top or bottom elevation), else the registry's. */
  label?: ReactNode;
  /** The row's tip, else the registry's help. */
  title?: string;
  /** The letter of its sub-category's picture, while it is open. */
  letter?: string;
  /** The value is the element's own and differs from what it resets to: the dot, and the reset when `onReset` is given. */
  differs?: boolean; onReset?: () => void;
  pick?: RowAction; pickNode?: ReactNode; edit?: RowAction;
  testId?: string; children: ReactNode;
}) {
  const words = resetWords(d);
  return (
    <FrameRow label={<>{letter && <b className="props-letter" aria-hidden="true">{letter}</b>}{label ?? d.label}</>} title={title ?? d.help}
      differs={differs} differsLabel={words.differs} resetLabel={words.reset} onReset={differs ? onReset : undefined}
      pick={pick} pickNode={pickNode} edit={edit} testId={testId ?? `prop-${name}`}>
      {children}
    </FrameRow>
  );
}

/** Whether a value is the element's own (set, not empty): an empty one is its type's or its default. */
export const isOwn = (v: unknown): boolean => v !== undefined && v !== null && v !== '';
