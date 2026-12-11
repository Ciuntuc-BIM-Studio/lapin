/**
 * The evaluation's tasks (docs/plan-mcp-small-models.md §6). Each starts from a new project (storeys Foundations,
 * Ground floor, First floor); `setup` makes what the task works on; `check` reads the engine, not the model's words
 * (except the questions, whose answer is read). Lengths in metres.
 */
const walls = (ns) => ns.filter((n) => n.type === 'IfcWall');
const len = (n) => Math.hypot(n.props.end[0] - n.props.start[0], n.props.end[1] - n.props.start[1]);
const near = (a, b, t = 0.05) => Math.abs(a - b) <= t;
const ofType = (ns, t) => ns.filter((n) => n.type === t);
const wall = (ctx, x1, y1, x2, y2) => ctx.e.execute('architecture.addWall', { storeyId: ctx.ground, x1, y1, x2, y2 }).then((r) => r.id);
const numbers = (s) => [...String(s).matchAll(/-?\d+(?:[.,]\d+)?/g)].map((m) => Number(m[0].replace(',', '.')));

export const TASKS = [
  { id: 'wall', prompt: 'On the Ground floor draw a wall from (0, 0) to (5, 0).',
    check: async ({ nodes }) => { const w = walls(await nodes()); return w.length === 1 && near(len(w[0]), 5) && near(w[0].props.start[0], 0) && near(w[0].props.start[1], 0); } },
  { id: 'rectangle', prompt: 'On the Ground floor draw four walls that form a closed rectangle 6 m by 4 m, one corner at the origin.',
    check: async ({ nodes }) => { const w = walls(await nodes()); return w.length === 4 && near(w.reduce((s, n) => s + len(n), 0), 20, 0.1); } },
  { id: 'door', prompt: 'Add a door in the wall, 2 m from its start.',
    setup: async (c) => { await wall(c, 0, 0, 5, 0); },
    check: async ({ nodes }) => ofType(await nodes(), 'IfcDoor').length === 1 },
  { id: 'window', prompt: 'Add a window in the wall, 4 m from its start, 1.2 m wide.',
    setup: async (c) => { await wall(c, 0, 0, 5, 0); },
    check: async ({ nodes }) => ofType(await nodes(), 'IfcWindow').length === 1 },
  { id: 'rename', prompt: 'Rename the wall to "North wall".',
    setup: async (c) => { await wall(c, 0, 0, 5, 0); },
    check: async ({ nodes }) => walls(await nodes()).map((n) => n.name).join() === 'North wall' },
  { id: 'delete-longer', prompt: 'There are two walls. Delete the longer one.',
    setup: async (c) => { await wall(c, 0, 0, 3, 0); await wall(c, 0, 2, 7, 2); },
    check: async ({ nodes }) => { const w = walls(await nodes()); return w.length === 1 && near(len(w[0]), 3); } },
  { id: 'slab', prompt: 'On the Ground floor add a rectangular floor slab, 5 m by 4 m, one corner at the origin.',
    check: async ({ nodes }) => { const s = ofType(await nodes(), 'IfcSlab'); if (s.length !== 1) return false; const c = s[0].props.contour ?? []; const xs = c.map((p) => p[0]), ys = c.map((p) => p[1]); return near(Math.max(...xs) - Math.min(...xs), 5) && near(Math.max(...ys) - Math.min(...ys), 4); } },
  { id: 'column', prompt: 'On the Ground floor add a column at (2, 2).',
    check: async ({ nodes }) => { const c = ofType(await nodes(), 'IfcColumn'); return c.length === 1 && near(c[0].props.at[0], 2) && near(c[0].props.at[1], 2); } },
  { id: 'storey', prompt: 'Add a storey called "Attic" whose floor is at 6 m.',
    check: async ({ nodes }) => { const s = (await nodes()).filter((n) => n.type === 'IfcBuildingStorey' && n.name === 'Attic'); return s.length === 1 && near(s[0].props.elevation, 6); } },
  { id: 'move', prompt: 'Move the wall 2 m in the +y direction (the same length, shifted).',
    setup: async (c) => { await wall(c, 0, 0, 5, 0); },
    check: async ({ nodes }) => { const w = walls(await nodes()); return w.length === 1 && near(w[0].props.start[1], 2) && near(w[0].props.end[1], 2) && near(len(w[0]), 5); } },
  { id: 'count', prompt: 'How many walls and how many doors are in the model? Answer exactly as "walls=N doors=M".',
    setup: async (c) => { const a = await wall(c, 0, 0, 5, 0); await wall(c, 5, 0, 5, 4); await wall(c, 5, 4, 0, 4); await c.e.execute('architecture.addDoor', { wallId: a, along: 1 }); await c.e.execute('architecture.addDoor', { wallId: a, along: 3 }); },
    check: async (_c, answer) => /walls\s*=\s*3\b/i.test(answer) && /doors\s*=\s*2\b/i.test(answer) },
  { id: 'total-length', prompt: 'What is the total length of all the walls, in metres? Answer with the number only.',
    setup: async (c) => { await wall(c, 0, 0, 2, 0); await wall(c, 0, 1, 3, 1); await wall(c, 0, 2, 4, 2); },
    check: async (_c, answer) => numbers(answer).some((x) => near(x, 9, 0.05)) },
  { id: 'undo', prompt: 'Undo the last change.',
    setup: async (c) => { await wall(c, 0, 0, 5, 0); await wall(c, 0, 3, 5, 3); },
    check: async ({ nodes }) => walls(await nodes()).length === 1 },
  // A new project has no wall type until a wall is drawn (the default one is made on first use), so the task draws one first.
  { id: 'wall-type', prompt: 'List the names of the wall types the project has and answer with them, separated by commas.',
    setup: async (c) => { await wall(c, 0, 0, 5, 0); },
    check: async (_c, answer) => /brick/i.test(answer) },

  // Held out (--set extra): none of these has a typed tool, so the model must find the command (lapin_find, lapin_describe).
  { set: 'extra', id: 'wall-height', prompt: 'Change the height of the wall to 2.5 m.',
    setup: async (c) => { await wall(c, 0, 0, 5, 0); },
    check: async ({ nodes }) => { const w = walls(await nodes()); return w.length === 1 && near(w[0].props.height, 2.5); } },
  { set: 'extra', id: 'rotate', prompt: 'Rotate the wall 90 degrees counter-clockwise around its start point (0, 0).',
    setup: async (c) => { await wall(c, 0, 0, 5, 0); },
    check: async ({ nodes }) => { const w = walls(await nodes()); return w.length === 1 && near(len(w[0]), 5) && near(w[0].props.start[0], 0) && near(w[0].props.start[1], 0) && near(w[0].props.end[0], 0) && near(w[0].props.end[1], 5); } },
  { set: 'extra', id: 'stair', prompt: 'On the Ground floor add a straight stair that rises to the First floor.',
    check: async ({ nodes }) => (await nodes()).filter((n) => /^IfcStair/.test(n.type)).length >= 1 },
];
