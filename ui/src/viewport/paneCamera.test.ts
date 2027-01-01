/** Two 3D views in a split workspace: each one's cube and buttons read the camera of their own view (GitHub #390). */

import { describe, expect, it } from 'vitest';
import { createCameraStore, useCamera } from './camera';

describe('the camera of a 3D pane', () => {
  it('keeps one store per view, each with its own pose and api', () => {
    const left = createCameraStore(), right = createCameraStore();
    left.setState({ azimuth: 1 });
    right.setState({ azimuth: 2, api: { } as never });
    expect(left.getState().azimuth).toBe(1);
    expect(right.getState().azimuth).toBe(2);
    expect(left.getState().api).toBeNull();
  });
  it('does not touch the active view camera when a pane writes its own', () => {
    const left = createCameraStore();
    useCamera.setState({ azimuth: 3 });
    left.setState({ azimuth: 1 });
    expect(useCamera.getState().azimuth).toBe(3);
  });
});
