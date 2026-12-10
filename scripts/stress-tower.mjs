// The generated tower the 3D view's measures and the scale guard turn (forum topics 391, decisions 1206 and 2348): a residential
// block of repeated storeys built through the engine's commands in the page, one storey drawn and copied to the others. Plain, as
// perf-3d-view.mjs built it since decision 1206: flats, corridor, windows, doors, a slab, rooms, a stair and tables. `stress`
// adds what a real tower of a user's had and the plain one lacked (decision 2348): furniture with curved faces (their silhouette
// lines), glass in three tints (windows of two more types), room separation lines, more furniture per flat (copies of a type turned
// and mirrored, decision 2408), doors of both hands and sides (decision 2433; every door and window is drawn as a copy of its body),
// and gates in the ground floor's walls. A change to this file makes the scale guard build its project again (its cache is keyed by this file's text).
//
//   import { buildTower } from './stress-tower.mjs';
//   const built = await buildTower(page.evaluate.bind(page), { storeys: 28, stress: true });

/** Builds the tower in the page (the engine's session); what it made, counted by class. */
export async function buildTower(evaluate, { storeys = 28, stress = false } = {}) {
  return evaluate(async ([storeys, stress]) => {
    const { execute, useSession } = await import('/src/engine/session.ts');
    const nodes = () => [...useSession.getState().nodes.values()];
    const first = nodes().filter((n) => n.type === 'IfcBuildingStorey').sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0))[0];
    const storeyId = first.id;
    const failed = [];
    const run = async (c, a) => { const r = await execute(c, a); if (!r) failed.push(`${c}: ${useSession.getState().error}`); return r; };
    const idOf = (r) => (r && typeof r === 'object' ? r.id ?? r.ids?.[0] : null);
    const W = 42, D = 18, flat = 7;
    // The facades and the corridor walls, a flat's party walls, a partition in each flat.
    const facade = [];
    for (const [x1, y1, x2, y2] of [[0, 0, W, 0], [W, 0, W, D], [W, D, 0, D], [0, D, 0, 0]]) facade.push({ id: idOf(await run('architecture.addWall', { storeyId, x1, y1, x2, y2, height: 3 })), len: Math.hypot(x2 - x1, y2 - y1) });
    const corridor = [];
    for (const y of [8, 10]) for (let x = 0; x < W; x += flat) corridor.push(idOf(await run('architecture.addWall', { storeyId, x1: x, y1: y, x2: x + flat, y2: y, height: 3 })));
    for (let x = flat; x < W; x += flat) { await run('architecture.addWall', { storeyId, x1: x, y1: 0, x2: x, y2: 8, height: 3 }); await run('architecture.addWall', { storeyId, x1: x, y1: 10, x2: x, y2: D, height: 3 }); }
    const parts = [];
    for (let x = 0; x < W; x += flat) for (const y of [4, 14]) parts.push(idOf(await run('architecture.addWall', { storeyId, x1: x, y1: y, x2: x + flat * 0.6, y2: y, height: 3 })));
    // Windows on the long facades (three a flat), one on each gable; a door into each flat and into its inner room.
    const windows = [];
    for (const f of [facade[0], facade[2]]) for (let a = 0.6; a + 2 < f.len; a += flat / 3) windows.push(await run('architecture.addWindow', { wallId: f.id, along: a + 0.6, width: 1.2, height: 1.5, sill: 0.9 }));
    // Stressed: the gables' windows of two more types whose glass is tinted (bronze, green): three glass materials in one view.
    const tinted = [];
    if (stress) {
      const typeNode = nodes().find((n) => n.type === 'IfcWindowType' && n.props.spec);
      for (const [name, color, mark] of [['Glass bronze', '#9c7c5a', 'WB'], ['Glass green', '#6f9a8a', 'WG']]) {
        await run('material.create', { name, color });
        if (!typeNode) continue;
        const spec = JSON.parse(JSON.stringify(typeNode.props.spec));
        spec.name = `Window ${name.toLowerCase()}`;
        spec.mark = mark;
        spec.materials = { ...(spec.materials ?? {}), glass: name };
        const made = idOf(await run('architecture.createJoineryType', { spec }));
        if (made) tinted.push(made);
      }
    }
    for (const [k, f] of [facade[1], facade[3]].entries()) for (const a of [3, 15]) await run('architecture.addWindow', { wallId: f.id, along: a, width: 1.2, height: 1.5, sill: 0.9, ...(tinted[k] ? { typeId: tinted[k] } : {}) });
    for (const w of corridor) await run('architecture.addDoor', { wallId: w, along: 1.2, width: 0.9, height: 2.1 });
    for (const w of parts) await run('architecture.addDoor', { wallId: w, along: 2.5, width: 0.8, height: 2.1 });
    // Stressed: doors of the other hand and side (decision 2433), bodies of their own, each copied up the tower as the rest are.
    if (stress) {
      const doors = nodes().filter((n) => n.type === 'IfcDoor').map((n) => n.id);
      await run('architecture.flipJoinery', { ids: doors.filter((_, i) => i % 2 === 1), axis: 'x' });
      await run('architecture.flipJoinery', { ids: doors.filter((_, i) => i % 4 === 0), axis: 'y' });
    }
    // The floor slab, the rooms, a stair in the core, a few pieces of furniture per flat.
    await run('architecture.addSlab', { storeyId, points: [[0, 0], [W, 0], [W, D], [0, D]] });
    if (stress) {
      // Rooms placed by a click (their outlines found from the walls, as a user places them): each reads its storey's free space.
      for (let x = 0; x < W; x += flat) for (const y of [6, 12]) await run('architecture.addRoom', { storeyId, x: x + 5.5, y, name: 'Flat' });
      await run('architecture.addRoom', { storeyId, x: 3, y: 9, name: 'Corridor' });
    } else {
      for (let x = 0; x < W; x += flat) for (const [y0, y1] of [[0, 4], [4, 8], [10, 14], [14, D]]) await run('architecture.addRoom', { storeyId, points: [[x, y0], [x + flat, y0], [x + flat, y1], [x, y1]], name: 'Room' });
      await run('architecture.addRoom', { storeyId, points: [[0, 8], [W, 8], [W, 10], [0, 10]], name: 'Corridor' });
    }
    await run('architecture.addStair', { storeyId, x: 19, y: 8.2, x2: 23, y2: 8.2, width: 1.2 });
    for (let x = 0; x < W; x += flat) for (const y of [2, 16]) await run('furniture.place', { storeyId, kind: 'table', x: x + 3.5, y });
    if (stress) {
      // Furniture with curved faces (round tables on a pedestal, round coffee tables): each draws its silhouette lines.
      const round = idOf(await run('furniture.createType', { kind: 'table', name: 'Round table', spec: { shape: 'round', base: 'pedestal', width: 1.1 } }));
      const coffee = idOf(await run('furniture.createType', { kind: 'coffeeTable', name: 'Round coffee table', spec: { shape: 'round', width: 0.7 } }));
      for (let x = 0; x < W; x += flat) for (const y of [1.2, 6, 12, 16.8]) {
        if (round) await run('furniture.place', { storeyId, typeId: round, x: x + 1.4, y });
        if (coffee) await run('furniture.place', { storeyId, typeId: coffee, x: x + 5.4, y });
        await run('furniture.place', { storeyId, kind: 'chair', x: x + 2.4, y });
      }
      // Repeated furniture turned and mirrored (decision 2408): a sofa a quarter turn round and a bed mirrored and turned in each
      // flat, so the copies of one type's body stand at other angles and hands (the 3D view instances them).
      for (let x = 0; x < W; x += flat) {
        const sofa = idOf(await run('furniture.place', { storeyId, kind: 'sofa', x: x + 3.9, y: 6, against: false }));
        if (sofa) await run('element.update', { id: sofa, attrs: { rotation: 90 } });
        const bed = idOf(await run('furniture.place', { storeyId, kind: 'bed', x: x + 3.9, y: 12, against: false }));
        if (bed) await run('element.update', { id: bed, attrs: { rotation: 180, mirror: true } });
      }
      // Room separation lines: one across each flat's living room (the rooms read them by storey).
      for (let x = 0; x < W; x += flat) for (const y of [2, 16]) await run('architecture.addRoomDivider', { storeyId, kind: 'line', points: [[x + 0.3, y], [x + 1.2, y]] });
    }
    // The storeys above, and everything of the first copied to them (hosted doors and windows with their walls).
    const before = new Set(nodes().filter((n) => n.type === 'IfcBuildingStorey').map((n) => n.id));
    if (storeys > 1) await run('storey.createMany', { heights: Array(storeys - 1).fill(3), start: 3, name: 'Level {n}' });
    const above = nodes().filter((n) => n.type === 'IfcBuildingStorey' && !before.has(n.id)).map((n) => n.id);
    const own = nodes().filter((n) => n.storeyId === storeyId || n.parentId === storeyId).filter((n) => !/^Ifc(Door|Window|OpeningElement)$/.test(n.type)).map((n) => n.id);
    if (above.length) await run('element.copyToStoreys', { ids: own, storeyIds: above, hosted: true });
    // Stressed: gates in the ground floor's facade (a wall's build asks every gate whether it is its host, decision 2273).
    if (stress) for (const x of [3.5, 24.5, 38.5]) await run('architecture.placeGate', { storeyId, kind: 'doubleSwing', x, y: 0 });
    const count = {};
    for (const n of nodes()) count[n.type] = (count[n.type] ?? 0) + 1;
    return { failed: [...new Set(failed)].slice(0, 8), storeys: above.length + 1, own: own.length, nodes: useSession.getState().nodes.size, render: useSession.getState().render.size, count: Object.fromEntries(Object.entries(count).filter(([k, v]) => v >= storeys || /Gate/.test(k))) };
  }, [storeys, stress]);
}
