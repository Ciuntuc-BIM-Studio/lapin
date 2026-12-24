/**
 * The review of a level move in 3D (forum topic 404, post 5; viewport/impactReview.ts for the rules): the host holds level moves
 * for review (`executeReviewers`), tints the 3D view while one is open and reads Enter and Esc; the bar over each view says what
 * the change would do, with Confirm and Cancel; the 3D overlay draws where the reshaped elements would stand, as coloured boxes.
 * Nothing runs per frame: the looks and the boxes are set once when a review opens and taken away when it closes.
 */

import { useEffect, useState } from 'react';
import * as THREE from 'three';
import { usePrefs } from '../app/prefs';
import { halftoneOf, scopeOpacity } from '../app/halftone';
import { executeReviewers, previewImpact, useSession } from '../engine/session';
import { setLooks } from '../platform/looks';
import type { Overlay3DProps } from '../platform/module';
import { holdForReview, impactBoxes, impactLooks, impactSummary, isLevelMove, shouldReview, useImpactReview, type Impact } from './impactReview';
import { Docked } from '../shell/OverlayDock';

/** A level move held for review when the preference and its impact say so; anything else goes through at once. */
function levelReviewer(command: string, args: Record<string, unknown>): Promise<boolean> | null {
  const mode = usePrefs.getState().reviewLevelMoves;
  if (mode === 'off' || !isLevelMove(command, args, useSession.getState().nodes)) return null;
  return (async () => {
    const answer = await previewImpact<{ impact?: Impact; problem?: string }>(command, args);
    // A refusal is the command's to say when it is sent; an engine that cannot answer does not stop the edit.
    if (!answer?.impact || !shouldReview(mode, answer.impact)) return true;
    return holdForReview(command, args, answer.impact);
  })();
}

/** Mounted once (the core module's background): the reviewer, the 3D looks and the keys. */
export function ImpactReviewHost() {
  const review = useImpactReview((s) => s.review);
  useEffect(() => {
    executeReviewers.add(levelReviewer);
    return () => { executeReviewers.delete(levelReviewer); useImpactReview.getState().review?.answer(false); };
  }, []);
  useEffect(() => {
    if (!review) { setLooks('impactReview', {}); return undefined; }
    const { nodes, render } = useSession.getState();
    setLooks('impactReview', impactLooks(review.impact, render.keys(), scopeOpacity(halftoneOf(nodes))));
    // Read before the views' own keys (capture): Enter makes the change, Esc leaves it; typing in a field is left alone.
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Enter' && e.key !== 'Escape') return;
      if ((e.target as HTMLElement)?.closest?.('input, select, textarea, [contenteditable="true"]')) return;
      e.preventDefault();
      e.stopImmediatePropagation();
      review.answer(e.key === 'Enter');
    };
    window.addEventListener('keydown', onKey, true);
    return () => { window.removeEventListener('keydown', onKey, true); setLooks('impactReview', {}); };
  }, [review]);
  return null;
}

/** The bar over the view while a review is open: what the change would do, by colour, and Confirm or Cancel. */
export function ImpactReviewBar() {
  const review = useImpactReview((s) => s.review);
  if (!review) return null;
  const s = impactSummary(review.impact);
  const row = (n: number, cls: string, text: string) => (n > 0 ? <span className={`impact-chip ${cls}`} data-impact={cls}><span data-no-i18n>{n}</span> <span>{text}</span></span> : null);
  return (
    <Docked at="tc" order={2}>
    <div className="impact-review-bar" data-overlay="impact-review-bar" role="dialog" aria-label="Review the change" data-testid="impact-review">
      <span className="impact-what">Review the change</span>
      {row(s.removed, 'removed', 'removed or with a problem')}
      {row(s.grown, 'grown', 'extended or new')}
      {row(s.changed, 'changed', 'changed in height or offset')}
      {row(s.moved, 'moved', 'move with their level')}
      <span className="muted small">Shown in the 3D view.</span>
      <button type="button" className="btn" data-testid="impact-confirm" title="Make the change (Enter)" onClick={() => review.answer(true)}>Confirm</button>
      <button type="button" className="btn" data-testid="impact-cancel" title="Leave the model as it is (Esc)" onClick={() => review.answer(false)}>Cancel</button>
    </div>
    </Docked>
  );
}

/** Where the reshaped elements would stand, as boxes in their colour (faces faint, edges full), taking no ray. */
export function ImpactReview3D({ canvas, scene, invalidate }: Overlay3DProps) {
  const review = useImpactReview((s) => s.review);
  const [ready, setReady] = useState(false);
  useEffect(() => {
    if (ready) return undefined;
    let frame = 0;
    const look = () => { if (scene?.current) setReady(true); else frame = requestAnimationFrame(look); };
    look();
    return () => cancelAnimationFrame(frame);
  }, [scene, ready]);
  useEffect(() => {
    const s = scene?.current;
    const boxes = review ? impactBoxes(review.impact) : [];
    if (!ready || !s || boxes.length === 0) return undefined;
    const root = new THREE.Group();
    root.name = 'impact-review';
    for (const { box: [lo, hi], colour } of boxes) {
      const geometry = new THREE.BoxGeometry(Math.max(hi[0] - lo[0], 1e-3), Math.max(hi[1] - lo[1], 1e-3), Math.max(hi[2] - lo[2], 1e-3));
      geometry.translate((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2);
      const faces = new THREE.Mesh(geometry, new THREE.MeshBasicMaterial({ color: colour, transparent: true, opacity: 0.12, depthWrite: false, side: THREE.DoubleSide }));
      const edges = new THREE.LineSegments(new THREE.EdgesGeometry(geometry), new THREE.LineBasicMaterial({ color: colour }));
      root.add(faces, edges);
    }
    root.traverse((o) => { o.raycast = () => undefined; o.renderOrder = 4; });
    s.add(root);
    const host = canvas.current;
    if (host) host.dataset.impactBoxes = String(boxes.length);
    invalidate?.current?.();
    return () => {
      s.remove(root);
      if (host) delete host.dataset.impactBoxes;
      root.traverse((o) => {
        const m = o as THREE.Mesh;
        m.geometry?.dispose();
        (m.material as THREE.Material | undefined)?.dispose();
      });
      invalidate?.current?.();
    };
  }, [ready, canvas, scene, invalidate, review]);
  return null;
}
