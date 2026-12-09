/**
 * What a module gives the model assistant (docs/plan-assistant.md): tools of its own beside the assistant's eight, a section
 * of the system prompt that says how to use them, and example questions. The scan module's (Scan to BIM, S3) is the first:
 * `ui/src/modules/scan/assistant.ts`.
 *
 * A module's tools follow the assistant's rules: they read through the engine's queries, never run a command, and what they
 * would change goes to the changeset as a proposal (`ProposedAction`, changeset.ts) that the user ticks and applies as one
 * undo step. The runner gets no way to execute: a module's tools cannot apply anything by themselves.
 */

import type { ToolOutcome } from './tools';

/** A tool as the model sees it (Ollama's function schema). */
export interface ToolSchema {
  type: 'function';
  function: { name: string; description: string; parameters: { type: 'object'; properties: Record<string, unknown>; required?: readonly string[] } };
}

export interface AssistantToolSet {
  /** The module's id. */
  id: string;
  defs: readonly ToolSchema[];
  /** Rules for the system prompt: how to use the tools, what to ask the user. Data, in one place, easy to tune. */
  prompt: string;
  /** Questions to start with, shown in the panel (each a phrase of the interface, translated). */
  examples?: readonly string[];
  /** Run one of its tools: the arguments as the model sent them (an object); a failure thrown is a result the model reads. */
  run: (name: string, args: Record<string, unknown>, signal?: AbortSignal) => Promise<ToolOutcome>;
}
