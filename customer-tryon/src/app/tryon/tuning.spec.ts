// Role: Tests that tuning values read back from localStorage are validated and clamped.

import { describe, expect, it } from 'vitest';
import { DEFAULT_TUNE } from './overlay-math';
import { TUNE_KEY, TUNE_RANGES, clearTune, loadTune, saveTune, sanitizeTune } from './tuning';

function fakeStore(initial?: string) {
  const data = new Map<string, string>(initial === undefined ? [] : [[TUNE_KEY, initial]]);
  return { getItem: (k: string) => data.get(k) ?? null, setItem: (k: string, v: string) => void data.set(k, v), removeItem: (k: string) => void data.delete(k) };
}

describe('tuning storage', () => {
  it('uses the defaults when nothing valid is stored', () => {
    expect(loadTune(fakeStore())).toEqual(DEFAULT_TUNE);
    expect(loadTune(fakeStore('not json'))).toEqual(DEFAULT_TUNE);
    expect(loadTune(fakeStore('[1,2]'))).toEqual(DEFAULT_TUNE);
    expect(loadTune(null)).toEqual(DEFAULT_TUNE);
  });

  it('ignores values that are not finite numbers and clamps the rest to the slider range', () => {
    const t = sanitizeTune({ necklaceWidth: 9, necklaceCut: -5, earringAlong: '0.7', earringSize: null, earringDrop: NaN, necklaceDrop: 0.2, unknown: 1 });
    expect(t.necklaceWidth).toBe(TUNE_RANGES.necklaceWidth.max);
    expect(t.necklaceCut).toBe(0);
    expect(t.earringAlong).toBe(DEFAULT_TUNE.earringAlong);
    expect(t.earringSize).toBe(DEFAULT_TUNE.earringSize);
    expect(t.earringDrop).toBe(DEFAULT_TUNE.earringDrop);
    expect(t.necklaceDrop).toBe(0.2);
    expect(t).not.toHaveProperty('unknown');
  });

  it('saves, reads back and clears', () => {
    const store = fakeStore();
    saveTune({ ...DEFAULT_TUNE, earringAlong: 0.6 }, store);
    expect(loadTune(store).earringAlong).toBe(0.6);
    clearTune(store);
    expect(loadTune(store)).toEqual(DEFAULT_TUNE);
  });
});
