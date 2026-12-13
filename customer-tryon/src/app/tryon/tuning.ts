// Role: Temporary live tuning for the try-on. Slider ranges, and reading and saving the chosen
// values in localStorage (key below). The values are merged over the defaults in overlay-math.ts
// for every necklace and earring. Panel is on the try-on page with "?tune=1".

import { DEFAULT_TUNE, Tune, clamp } from './overlay-math';

export const TUNE_KEY = 'nbjewel.tryon.tuning.v1';

export interface TuneRange { min: number; max: number; step: number; label: string }

export const TUNE_RANGES: Record<keyof Tune, TuneRange> = {
  necklaceDrop: { min: -0.6, max: 0.6, step: 0.005, label: 'Height (lower is bigger)' },
  necklaceWidth: { min: 0.8, max: 3.2, step: 0.01, label: 'Width' },
  necklaceCut: { min: 0, max: 40, step: 0.5, label: 'Extra top cut %' },
  necklaceFade: { min: 0, max: 20, step: 0.5, label: 'Top fade %' },
  necklaceRoll: { min: 0, max: 1, step: 0.05, label: 'Follow head tilt' },
  earringAlong: { min: 0, max: 1, step: 0.01, label: 'Lobe position (down the face edge)' },
  earringOutward: { min: -0.05, max: 0.15, step: 0.002, label: 'Outward push' },
  earringDrop: { min: -0.1, max: 0.1, step: 0.002, label: 'Up and down nudge' },
  earringSize: { min: 0.6, max: 1.6, step: 0.01, label: 'Size' }
};

export const NECKLACE_KEYS: (keyof Tune)[] = ['necklaceDrop', 'necklaceWidth', 'necklaceCut', 'necklaceFade', 'necklaceRoll'];
export const EARRING_KEYS: (keyof Tune)[] = ['earringAlong', 'earringOutward', 'earringDrop', 'earringSize'];

// Defaults overlaid with every stored value that is a finite number (clamped to its slider
// range). Anything else is ignored.
export function sanitizeTune(raw: unknown): Tune {
  const out = { ...DEFAULT_TUNE };
  if (typeof raw !== 'object' || raw === null) return out;
  for (const key of Object.keys(TUNE_RANGES) as (keyof Tune)[]) {
    const value = (raw as Record<string, unknown>)[key];
    if (typeof value === 'number' && Number.isFinite(value)) out[key] = clamp(value, TUNE_RANGES[key].min, TUNE_RANGES[key].max);
  }
  return out;
}

type Store = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>;

function defaultStore(): Store | null {
  try { return localStorage; } catch { return null; }
}

export function loadTune(store: Store | null = defaultStore()): Tune {
  try { return sanitizeTune(JSON.parse(store?.getItem(TUNE_KEY) ?? 'null')); } catch { return sanitizeTune(null); }
}

export function saveTune(tune: Tune, store: Store | null = defaultStore()): void {
  try { store?.setItem(TUNE_KEY, JSON.stringify(tune)); } catch { /* storage full or blocked: the file download still has the values */ }
}

export function clearTune(store: Store | null = defaultStore()): void {
  try { store?.removeItem(TUNE_KEY); } catch { /* ignore */ }
}
