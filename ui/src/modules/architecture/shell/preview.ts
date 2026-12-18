/**
 * The shell's live preview (docs/plan-shell-simple.md §2.4, decision 3843): in edit mode the draft is built into the model a
 * moment after each gesture, so the house behind the schema follows it. The builds go into one step held open on the engine
 * (`doc.begin`, the step a script's run uses): **Done** keeps them as one undo step (`doc.commit`), **Cancel** takes them back
 * (`doc.rollback`), every element and GlobalId as before edit mode.
 *
 * - The step opens at the first build, not when edit mode opens, so a script's `Shell.show()` follow mode holds none.
 * - One build at a time: a gesture made while one builds is built after it, the newest draft only.
 * - A step that cannot open (a script is editing) leaves the preview waiting; Done then applies as one command, as before.
 * - `hold()` opens the step before a build, for a command that must go into it (*Add storey above* makes a storey, decision
 *   3885); `restart()` takes the step back and leaves it closed, so the next build starts again from the model as it was.
 *
 * Pure of the session: the engine calls come in as `PreviewDeps`, so it is tested with fakes.
 */

export interface PreviewDeps<S> {
  /** Opens the step; false when the engine refuses it (a script is editing). */
  begin: () => Promise<boolean>;
  /** Builds the draft (`architecture.applyShell {spec, conflict: "auto"}`); false when the build was refused. */
  apply: (spec: S) => Promise<boolean>;
  commit: () => Promise<void>;
  rollback: () => Promise<void>;
  /** Told when a build starts or ends, and when the step could not open. */
  status?: (s: PreviewStatus) => void;
  wait?: (fn: () => void, ms: number) => unknown;
  stop?: (handle: unknown) => void;
}

export type PreviewStatus = 'idle' | 'building' | 'blocked' | 'failed';

export interface Preview<S> {
  /** A gesture changed the draft: build it after the delay (the newest one wins). */
  schedule: (spec: S) => void;
  /** Done: the newest draft built (when it is not the last one built) and the step kept. False when there was no step (nothing applied). */
  done: (spec: S | null) => Promise<boolean>;
  /** Cancel: the step taken back. */
  cancel: () => Promise<void>;
  /** The step opened now, the builds under way ended first (a command of the edit mode's own goes into it). False when it cannot open. */
  hold: () => Promise<boolean>;
  /** The step taken back and closed, edit mode going on (a draft waiting dropped): the next build opens a new one from the model as before edit mode. */
  restart: () => Promise<void>;
  /** Whether the step is open. */
  readonly open: boolean;
}

export const PREVIEW_DELAY = 350;

export function createPreview<S>(deps: PreviewDeps<S>, delay = PREVIEW_DELAY): Preview<S> {
  const wait = deps.wait ?? ((fn: () => void, ms: number) => setTimeout(fn, ms));
  const stop = deps.stop ?? ((h: unknown) => clearTimeout(h as ReturnType<typeof setTimeout>));
  let open = false;
  let timer: unknown = null;
  let wanted: S | null = null;
  let built: string | null = null;
  let running: Promise<void> | null = null;
  let ending = false;
  const key = (s: S) => JSON.stringify(s);

  const say = (s: PreviewStatus) => deps.status?.(s);

  async function build(): Promise<void> {
    while (wanted != null && !ending) {
      const spec = wanted;
      wanted = null;
      if (built === key(spec)) continue;
      if (!open) {
        open = await deps.begin().catch(() => false);
        if (!open) { say('blocked'); return; }
      }
      say('building');
      const ok = await deps.apply(spec).catch(() => false);
      if (ok) built = key(spec);
      say(ok ? 'idle' : 'failed');
    }
  }

  function run(): void {
    timer = null;
    if (running) return; // the build under way goes on to the newest draft when it ends
    running = build().finally(() => { running = null; });
  }

  async function settle(): Promise<void> {
    if (timer != null) { stop(timer); timer = null; }
    while (running) await running;
  }

  return {
    get open() { return open; },
    schedule(spec: S) {
      if (ending) return;
      wanted = spec;
      if (timer != null) stop(timer);
      timer = wait(run, delay);
    },
    async done(spec: S | null) {
      ending = true;
      wanted = null;
      await settle();
      const had = open;
      try {
        if (open && spec != null && built !== key(spec)) await deps.apply(spec).catch(() => false);
        if (open) await deps.commit();
      } finally {
        open = false; built = null; ending = false;
        say('idle');
      }
      return had;
    },
    async hold() {
      await settle();
      if (!open) open = await deps.begin().catch(() => false);
      if (!open) say('blocked');
      return open;
    },
    async restart() {
      wanted = null;
      await settle();
      if (open) await deps.rollback();
      open = false; built = null;
    },
    async cancel() {
      ending = true;
      wanted = null;
      await settle();
      try {
        if (open) await deps.rollback();
      } finally {
        open = false; built = null; ending = false;
        say('idle');
      }
    },
  };
}
