/**
 * The realistic look kept in step with the engine for the render links (docs/plan-render-bridge.md R5, decision 1090): while the
 * project has a render link, the engine holds what the realistic view draws that only the interface makes (the plantings' plants,
 * their prototypes, the foliage atlas and the bark; the materials' drawn textures), so the file it writes after each save shows the
 * same. Only what changed is sent (a fingerprint per planting and per material); everything again when the engine says another
 * project opened (its epoch). The engine checks each planting against the model at every write: one not yet sent here goes as
 * its body, never wrong. Sent: when the links are loaded, a moment after the model changes, before every save from the
 * interface, and before Send to renderer and Write now.
 */

import { engine, query, useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { plantSourceOf } from '../viewport/plantSources';
import { imageLook, plantingLook, plantingSignature, prototypeLook, type PlantingLook, type ProtoLook } from '../viewport/realisticLook';
import { drawnPixels, imageOf, textureOf, TILE, tileOf } from '../viewport/textures';
import { atlasPixels, barkPixels } from '../viewport/vegetationTextures';
import { plantsOf, type PlantingPlants } from '../viewport/vegetation';
import { plantSlot, readyPrototype } from '../viewport/plantProviders';
import { providerLook } from '../viewport/providerLook';
import { useRenderLinks } from './renderLinks';

interface Sent { epoch: number; plantings: Map<string, string>; materials: Map<string, string>; prototypes: Set<string>; images: boolean }
const sent: Sent = { epoch: 0, plantings: new Map(), materials: new Map(), prototypes: new Set(), images: false };

function forget(): void {
  sent.epoch = 0; sent.plantings.clear(); sent.materials.clear(); sent.prototypes.clear(); sent.images = false;
}

/** Whether the engine needs the look: a render link in the project, on the desktop. */
export const wantsLook = (): boolean => { const s = useRenderLinks.getState(); return s.available && s.links.length > 0; };

/** A material's drawn texture as the view lays it: its kind, colour and size in metres; null for one with its own image or none. */
export function drawnOf(m: NodeDto, nodes: Map<string, NodeDto>): { kind: string; color: string; size: [number, number] } | null {
  if (m.type !== 'IfcMaterial' || imageOf(m, nodes)) return null;
  const kind = textureOf(m, 'side');
  const color = typeof m.props.color === 'string' ? m.props.color.toLowerCase() : null;
  if (!kind || !color) return null;
  const tile = tileOf(m) ?? [TILE[kind], TILE[kind]];
  return { kind, color, size: [tile[0], tile[1]] };
}

/** What to send now: the plantings and materials that changed since the last send (all after a reset), and the prototypes they need. */
async function payload(reset: boolean): Promise<Record<string, unknown> | null> {
  const { nodes, render } = useSession.getState();
  // The plantings, asked of each source of plants (the app's, an extension's) for its own elements.
  const bySource = new Map<string, NodeDto[]>();
  for (const n of nodes.values()) {
    const src = plantSourceOf(n.type);
    if (!src) continue;
    const list = bySource.get(src.query);
    if (list) list.push(n); else bySource.set(src.query, [n]);
  }
  const plantings: PlantingLook[] = [];
  const prototypes: ProtoLook[] = [];
  const seen = new Set<string>();
  for (const [source, list] of bySource) {
    const r = await query<{ items: PlantingPlants[] }>(source, { ids: list.map((n) => n.id) });
    for (const item of r?.items ?? []) {
      const owner = nodes.get(item.id);
      const keepParts = plantSourceOf(owner?.type)?.keepParts;
      const keep = keepParts ? [...new Set((render.get(item.id)?.parts ?? []).map((p) => p.key).filter((k): k is string => typeof k === 'string' && keepParts(k)))] : [];
      seen.add(item.id);
      // A plant provider's prototypes (docs/plan-plant-providers.md S6): those ready in the view and whose data the cache still has go
      // with their own geometry and pictures; the others as Lapin's own.
      const ownKeys = new Map<string, string>();
      for (const p of plantsOf(item)) {
        const slot = plantSlot(p.species, p.seed);
        if (!slot || !readyPrototype(slot) || ownKeys.has(slot.key)) continue;
        if (sent.prototypes.has(slot.key) || prototypes.some((x) => x.key === slot.key)) { ownKeys.set(slot.key, slot.key); continue; }
        const look = await providerLook(slot, p.species);
        if (look) { prototypes.push(look); ownKeys.set(slot.key, slot.key); }
      }
      const sig = `${plantingSignature(item, keep)}|${[...ownKeys.keys()].sort().join(',')}`;
      if (!reset && sent.plantings.get(item.id) === sig) continue;
      const { planting, needs } = plantingLook(item, source, keep, (p) => { const slot = plantSlot(p.species, p.seed); return slot && ownKeys.has(slot.key) ? slot.key : null; });
      plantings.push(planting);
      for (const need of needs) if (!sent.prototypes.has(need.key) && !prototypes.some((p) => p.key === need.key)) prototypes.push(prototypeLook(need));
      sent.plantings.set(item.id, sig);
    }
  }
  const removed = [...sent.plantings.keys()].filter((id) => !seen.has(id));
  for (const id of removed) sent.plantings.delete(id);
  for (const p of prototypes) sent.prototypes.add(p.key);

  // The materials' drawn textures.
  const materials: Record<string, unknown>[] = [];
  const drawn = new Set<string>();
  for (const m of nodes.values()) {
    const d = drawnOf(m, nodes);
    if (!d) continue;
    drawn.add(m.id);
    const sig = `${d.kind}|${d.color}|${d.size.join('x')}`;
    if (!reset && sent.materials.get(m.id) === sig) continue;
    const px = drawnPixels(d.kind as Parameters<typeof drawnPixels>[0], d.color);
    if (!px) continue;
    materials.push({ id: m.id, kind: d.kind, color: d.color, size: d.size, image: imageLook(px) });
    sent.materials.set(m.id, sig);
  }
  const materialsRemoved = [...sent.materials.keys()].filter((id) => !drawn.has(id));
  for (const id of materialsRemoved) sent.materials.delete(id);

  const images: Record<string, unknown> = {};
  if (reset || !sent.images) {
    const atlas = atlasPixels(), bark = barkPixels();
    if (atlas) images.foliage = imageLook(atlas);
    if (bark) images.bark = imageLook(bark);
    sent.images = !!(atlas && bark);
  }
  if (!reset && !plantings.length && !prototypes.length && !removed.length && !materials.length && !materialsRemoved.length && !Object.keys(images).length) return null;
  return { reset, images, prototypes, plantings, removed, materials, materialsRemoved };
}

let running: Promise<void> = Promise.resolve();

/**
 * The look sent where it changed (one send at a time, in order); resolves when the engine has it. Nothing without a render link,
 * unless `force` (a link about to be made).
 */
export function syncRealistic(force = false): Promise<void> {
  const run = running.catch(() => undefined).then(async () => {
    if (!(force ? useRenderLinks.getState().available : wantsLook()) || !useSession.getState().connected) return;
    for (let attempt = 0; attempt < 2; attempt++) {
      const reset = sent.epoch === 0;
      const body = await payload(reset);
      if (!body) return;
      let reply: { epoch?: number } | null;
      try { reply = await engine.call<{ epoch?: number }>('mesh.realistic', body, { timeoutMs: 120_000 }); } catch { forget(); return; }
      const epoch = typeof reply?.epoch === 'number' ? reply.epoch : 0;
      // Another project opened in the engine since the last send: what it held is gone, so everything goes again.
      if (!reset && epoch !== sent.epoch) { forget(); continue; }
      sent.epoch = epoch;
      return;
    }
  });
  running = run;
  return run;
}

/** Kept in step a moment after the model changes, while there is a render link; returns what stops it. */
export function keepRealisticInStep(delay = 800): () => void {
  let timer: ReturnType<typeof setTimeout> | null = null;
  const later = () => { if (timer) clearTimeout(timer); timer = setTimeout(() => { timer = null; void syncRealistic(); }, delay); };
  const offSession = useSession.subscribe((s, prev) => {
    if (s.connected !== prev.connected) forget();
    if (s.nodes !== prev.nodes || s.render !== prev.render) later();
  });
  const offLinks = useRenderLinks.subscribe((s, prev) => { if (s.links !== prev.links) later(); });
  return () => { if (timer) clearTimeout(timer); offSession(); offLinks(); };
}

/** For tests: what was sent is forgotten. */
export const resetRealisticForTests = forget;
