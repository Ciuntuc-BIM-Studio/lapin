/**
 * The engine's error contract (audit P16b): a refused call answers its `error` (the engine's own text, which older readers
 * keep reading) and, when the refusal is one Lapin knows the kind of, a stable `code`, a `userMessage` without ids or IFC
 * class names (`{name}` the first focus element's name, `{class}` the class it names), the `focusIds` it is about and the
 * technical `detail`. The window shows the user message, translated, with a "Show" for the focus elements and the detail under
 * "Details"; a reply without them goes through `humanizeError` as before (P16a).
 */

import type { NodeDto } from './protocol';
import { classWords } from './humanizeError';

export interface EngineProblem {
  /** The engine's text: what `Error.message` and the session's `error` hold. */
  error: string;
  code?: string;
  userMessage?: string;
  focusIds?: string[];
  detail?: string;
  class?: string;
}

/** A refused call, with the contract's fields when the engine gave them. */
export class EngineError extends Error {
  readonly problem: EngineProblem;
  constructor(message: string, reply: { code?: unknown; userMessage?: unknown; focusIds?: unknown; detail?: unknown; class?: unknown } = {}) {
    super(message);
    this.name = 'EngineError';
    const str = (v: unknown) => (typeof v === 'string' && v ? v : undefined);
    this.problem = {
      error: message,
      code: str(reply.code),
      userMessage: str(reply.userMessage),
      focusIds: Array.isArray(reply.focusIds) ? reply.focusIds.filter((x): x is string => typeof x === 'string' && !!x) : undefined,
      detail: str(reply.detail),
      class: str(reply.class),
    };
  }
}

/** The problem a caught error carries: its contract when it is an engine refusal with one, else null. */
export function problemOf(e: unknown): EngineProblem | null {
  return e instanceof EngineError && e.problem.code ? e.problem : null;
}

/**
 * What the error box says for a refusal with the contract: its user message in the language chosen (`say` translates the
 * phrase as written, placeholders and all), `{name}` then filled with the focus element's name, `{class}` with the class in
 * words; `details` the engine's text when it says more than the message. `focus` the focus ids the model holds.
 */
export function userText(p: EngineProblem, nodes: ReadonlyMap<string, Pick<NodeDto, 'name' | 'type'>>, say: (phrase: string) => string = (x) => x): { text: string; details: string | null; focus: string[] } {
  const focus = (p.focusIds ?? []).filter((id) => nodes.has(id));
  const first = focus.length ? nodes.get(focus[0]) : undefined;
  const message = p.userMessage ?? p.error;
  const name = first ? first.name || say(classWords(first.type)) : say('this element');
  const text = say(message).replace(/\{name\}/g, () => name).replace(/\{class\}/g, () => say(classWords(p.class ?? 'element')));
  const detail = p.detail ?? p.error;
  return { text, details: detail && detail !== text && detail !== message ? detail : null, focus };
}

