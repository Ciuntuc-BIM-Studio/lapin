/**
 * The fonts a project keeps (decision 1860, GitHub #195), drawn on screen: each LapinFont resource's file, asked of the engine
 * (fonts.data) once, registered with the browser as a FontFace under its family, weight and slant, so a drawing's text in that
 * family (drawingFontFamily names it first) draws in the font the PDF embeds, in the desktop app and in the browser alike. A
 * font removed from the project (or undone) is taken out again; a font the browser cannot read is left to Lapin Sans quietly.
 */

import type { Diff, NodeDto } from './protocol';

/** A face a font file holds, as the engine read it when it was loaded. */
export interface KeptFace { family: string; style?: string; weight?: number; italic?: boolean; index?: number }

/** A font the project keeps: its node, the hash of its file (what a FontFace is made once for) and its faces. */
export interface KeptFont { id: string; sha: string; faces: KeptFace[] }

export const FONT_CLASS = 'LapinFont';

/** The fonts the project keeps, from its nodes. */
export function keptFonts(nodes: Map<string, NodeDto>): KeptFont[] {
  const o: KeptFont[] = [];
  for (const n of nodes.values()) {
    if (n.type !== FONT_CLASS) continue;
    const sha = typeof n.props.sha256 === 'string' ? n.props.sha256 : '';
    const faces = Array.isArray(n.props.faces) ? (n.props.faces as unknown as KeptFace[]).filter((f) => f && typeof f.family === 'string') : [];
    if (sha && faces.length) o.push({ id: n.id, sha, faces });
  }
  return o;
}

/** What to register and what to take out, from the files registered (by hash) and the fonts the project keeps now. */
export function fontChanges(registered: Iterable<string>, wanted: KeptFont[]): { add: KeptFont[]; remove: string[] } {
  const want = new Map(wanted.map((f) => [f.sha, f]));
  const have = new Set(registered);
  return { add: [...want.values()].filter((f) => !have.has(f.sha)), remove: [...have].filter((sha) => !want.has(sha)) };
}

/** Whether a diff may change the fonts the project keeps: a reset, a font node, or a node removed that was one. */
export const touchesFonts = (d: Diff, fontIds: ReadonlySet<string>) =>
  d.reset || d.nodes.some((n) => n.type === FONT_CLASS) || d.removedNodes.some((id) => fontIds.has(id));

/** The FontFace descriptors of a face: its weight and slant as CSS takes them. */
export const faceDescriptors = (f: KeptFace): FontFaceDescriptors => ({ weight: String(f.weight ?? 400), style: f.italic ? 'italic' : 'normal' });

const registered = new Map<string, FontFace[]>();
let fontIds = new Set<string>();
let running: Promise<void> = Promise.resolve();

const bytesOf = (b64: string) => Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));

/**
 * The browser's fonts brought in step with the project's (after a diff that may change them). `ask` reads a font's file from
 * the engine. Runs one at a time; a later call waits for the one before it.
 */
export function syncProjectFonts(d: Diff, nodes: Map<string, NodeDto>, ask: (id: string) => Promise<{ data?: string | null } | null>): Promise<void> {
  if (typeof document === 'undefined' || !('fonts' in document) || typeof FontFace === 'undefined') return running;
  if (!touchesFonts(d, fontIds)) return running;
  running = running.then(async () => {
    const wanted = keptFonts(nodes);
    fontIds = new Set(wanted.map((f) => f.id));
    const { add, remove } = fontChanges(registered.keys(), wanted);
    for (const sha of remove) {
      for (const face of registered.get(sha) ?? []) document.fonts.delete(face);
      registered.delete(sha);
    }
    for (const font of add) {
      try {
        const r = await ask(font.id);
        if (!r?.data) continue;
        const bytes = bytesOf(r.data);
        // A collection's first face is what a FontFace reads from its bytes; its other faces stay in Lapin Sans on screen.
        const faces = font.faces.filter((f) => (f.index ?? 0) === 0);
        const made = await Promise.all(faces.map(async (f) => {
          const face = new FontFace(f.family, bytes, faceDescriptors(f));
          await face.load();
          document.fonts.add(face);
          return face;
        }));
        registered.set(font.sha, made);
      } catch {
        // The browser could not read it: its texts draw in Lapin Sans on screen; the engine still prints it.
        registered.set(font.sha, []);
      }
    }
  });
  return running;
}
