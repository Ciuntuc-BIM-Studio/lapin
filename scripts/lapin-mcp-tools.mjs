/**
 * The typed tools and the profiles of the MCP bridge (docs/plan-mcp-small-models.md, S3). A small model calls a tool with a
 * strict schema far more reliably than a free `lapin_execute {command, args}`: each entry of lapin-mcp-tools.json is one
 * engine command with the few arguments a model needs. The `small` profile offers fewer tools with terse descriptions
 * (a small context pays for every definition on every call); `full` is the bridge as it was, plus the read-only questions.
 */

const JSON_TYPE = {
  string: { type: 'string' }, number: { type: 'number' }, boolean: { type: 'boolean' },
  strings: { type: 'array', items: { type: 'string' } }, numbers: { type: 'array', items: { type: 'number' } },
  points: { type: 'array', items: { type: 'array', items: { type: 'number' }, minItems: 2, maxItems: 2 } },
};

/** The tools a JSON entry makes: name, description, schema, and the command with its fixed arguments. */
export function typedTools(file) {
  return (file.tools ?? []).map((t) => ({
    name: t.tool,
    description: t.summary,
    inputSchema: {
      type: 'object',
      properties: Object.fromEntries(Object.entries(t.args).map(([k, [kind, doc]]) => [k, { ...JSON_TYPE[kind], description: doc }])),
      required: t.required ?? [],
    },
    command: t.command,
    fixed: t.fixed ?? {},
  }));
}

/** The names the `small` profile keeps of the bridge's own tools: the questions, the escape hatch, undo and save. */
export const SMALL_KEEPS = ['lapin_find', 'lapin_describe', 'lapin_related', 'lapin_overview', 'lapin_elements', 'lapin_aggregate', 'lapin_neighbors', 'lapin_path', 'lapin_pick', 'lapin_execute', 'lapin_query', 'lapin_undo', 'lapin_save'];

/** One line each for the `small` profile, in place of the full descriptions. */
export const SHORT = {
  lapin_find: 'Search commands and queries by what you want to do, in words. Then lapin_describe one.',
  lapin_describe: 'One command or query: its arguments, an example, what makes what it needs.',
  lapin_related: 'Commands that go with one: what it needs, the same thing another way, edits every element has.',
  lapin_overview: 'The project in one answer: storeys with ids, elements by class, types in use. Read first.',
  lapin_elements: 'A page of elements picked by class, storey, type, name or conditions, with fields (Length, Width…).',
  lapin_aggregate: 'Counts, sums, averages, minima, maxima by code, grouped if asked. Use it for every number.',
  lapin_neighbors: 'What an element is tied to: storey, type, host, fill, materials, parts.',
  lapin_path: 'How two elements are tied (shortest chain of relations).',
  lapin_pick: 'Find elements from words: "door first floor". Best 8 with the reason.',
  lapin_execute: 'Run any engine command by name (see lapin_find). Metres. One undo step.',
  lapin_query: 'Ask the engine something without changing anything (e.g. types.list).',
  lapin_undo: 'Undo the last step.',
  lapin_save: 'Save the project.',
};

/** A schema with the descriptions of its nested properties dropped (a small model reads the names; the top level keeps its own). */
export const compact = (s) => (s && typeof s === 'object' && s.properties
  ? { ...s, properties: Object.fromEntries(Object.entries(s.properties).map(([k, v]) => [k, v.description && v.description.length > 40 ? { ...v, description: v.description.slice(0, 40) } : v])) }
  : s);

/** The profile named by --profile or LAPIN_MCP_PROFILE: 'small', else 'full'. */
export function profileOf(argv = process.argv, env = process.env) {
  const i = argv.indexOf('--profile');
  const p = (i >= 0 ? argv[i + 1] : env.LAPIN_MCP_PROFILE) ?? 'full';
  return p === 'small' ? 'small' : 'full';
}

/** What the `small` profile tells the model at the start (the MCP `instructions`): about 150 tokens, the working order. */
export const SMALL_INSTRUCTIONS = [
  'You drive the open Lapin (a BIM modeller). Lengths are metres; every change is one undo step.',
  'Look before you write: lapin_overview gives the storey ids, lapin_elements or lapin_pick the element ids. Never invent an id; an element the task calls "the wall" is already there, so find it, do not add another.',
  'Use the tool made for the job (lapin_add_wall, lapin_move, lapin_rename…). For anything else: lapin_find, then lapin_describe, then lapin_execute with exactly the arguments it lists.',
  'For a big or risky change, lapin_execute with dryRun true first says what it would do and changes nothing. Every number (count, total length, area) comes from lapin_aggregate, never from your own sum. If a call fails, read the hint and call again.',
].join('\n');
