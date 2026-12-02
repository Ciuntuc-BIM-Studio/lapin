import { describe, expect, it } from 'vitest';
import { DEFAULT_MOVIE, readKey, readMovie } from './movieSettings';

describe('the movie settings as kept', () => {
  it('falls back to the defaults for what is missing or wrong', () => {
    expect(readMovie(null)).toEqual(DEFAULT_MOVIE);
    const s = readMovie({ tab: 'video', fps: 25, samples: 'many', panoramaWidth: 8192, sun: { from: { date: 'tomorrow', hour: 99 } } });
    expect(s.tab).toBe('video'); expect(s.fps).toBe(30); expect(s.samples).toBe(DEFAULT_MOVIE.samples); expect(s.panoramaWidth).toBe(8192);
    expect(s.sun.from).toEqual({ date: DEFAULT_MOVIE.sun.from.date, hour: 24 });
  });
  it('reads a key or refuses it', () => {
    expect(readKey({ time: 2, position: [1, 2, 3], target: [0, 0, 0], fov: 50 })).toEqual({ time: 2, position: [1, 2, 3], target: [0, 0, 0], fov: 50 });
    expect(readKey({ time: 2, position: [1, 2], target: [0, 0, 0] })).toBeNull();
    expect(readKey('x')).toBeNull();
  });
});
