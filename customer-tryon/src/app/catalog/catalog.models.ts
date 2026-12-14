// Role: Types and pure rules for the customer shop: the catalog file shape
// mapped from the published ERP API, priced from recorded metal rates,
// catalog filters and sorting, and the try-on "parts" query. All values in the catalog are SAMPLE
// data for the demo (assumed). Unit tested in catalog.models.spec.ts.

import { Fit } from '../tryon/overlay-math';

export type PieceKind = 'necklace' | 'earrings' | 'tikka';
export type Category = 'set' | PieceKind;
export type Badge = 'new' | 'bestseller' | null;

export interface PieceImage {
  image: string; // path relative to the app root
  aspect: number; // height / width
  fit?: Fit;
  neckline?: number; // necklaces: inner front edge as a share of the image height
  cameraTrimPercent?: number; // approved camera-only crop measured from the top of the image
}

export interface Product {
  id: string;
  name: string;
  note: string;
  description: string;
  code: string;
  collection: string;
  occasions: string[];
  category: Category;
  kinds: PieceKind[];
  card: string;
  metal: string;
  purity: string; // "22K"
  hallmark: string;
  grossWeight: number; // grams
  netWeight: number; // grams of metal
  apiPrice?: PriceBreakdown; // Authoritative API calculation, including flat/per-gram making.
  makingLabel?: string;
  makingPercent: number; // of the metal value
  stones: string[];
  stoneValue: number;
  size: string;
  badge: Badge;
  popularity: number; // 1 is the most popular
  addedOn: string; // ISO date
  tryOnRequiresLogin?: boolean; // Seller flag: sign in before trying this piece on
  tryOnEnabled?: boolean; // Seller flag: false hides Try on for this piece; missing means on
  parts: { necklace?: PieceImage; earringLeft?: PieceImage; earringRight?: PieceImage; tikka?: PieceImage };
}

export interface Catalog {
  currency: string;
  rates: Record<string, number>; // Legacy bundled Gold rates per gram, by purity
  ratesNote: string;
  vatPercent: number;
  branches: string[];
  sample: boolean;
  products: Product[];
  metalRates?: PublicMetalRate[];
}

export const KIND_LABELS: Record<PieceKind, string> = { necklace: 'Necklace', earrings: 'Earrings', tikka: 'Maang tikka' };

// ---------- Price ----------

export interface PublicMetalRate { id: number; metalType: string; purity: string; ratePerGram: number; currency: string; effectiveDate: string; }
export interface PriceBreakdown { gold: number; making: number; stones: number; vat: number; total: number; rate: number; vatPercent?: number; effectiveDate?: string; changeExplanation?: string; available?: boolean; }

const round2 = (n: number) => Math.round(n * 100) / 100;

// Dates come only from the data. Legacy bundled Gold rates have no recorded effective date.
export function effectiveDateLabel(date?: string): string {
  return date ? `Effective ${date}` : 'Effective date not recorded';
}
// Prices follow the newest recorded rate, so an old rate must be called indicative. Calendar days in local time; null when no valid date.
export const DEFAULT_MAX_RATE_AGE_DAYS = 3; // assumed demo threshold, overridable with maxRateAgeDays in storefront-config.json
export function rateAgeDays(date?: string, now: Date = new Date()): number | null {
  const m = date ? /^(\d{4})-(\d{2})-(\d{2})$/.exec(date) : null;
  if (!m) return null;
  return Math.max(0, Math.round((Date.UTC(now.getFullYear(), now.getMonth(), now.getDate()) - Date.UTC(+m[1], +m[2] - 1, +m[3])) / 86_400_000));
}
export function rateIsStale(date: string | undefined, maxDays: number, now: Date = new Date()): boolean {
  const age = rateAgeDays(date, now);
  return age !== null && age > maxDays;
}
export function recordedRates(catalog: Catalog): { metalType: string; purity: string; ratePerGram: number; currency: string; effectiveDate?: string }[] {
  return catalog.metalRates ?? Object.entries(catalog.rates).map(([purity, ratePerGram]) => ({ metalType: 'Gold', purity, ratePerGram, currency: catalog.currency }));
}
// Metal value = net weight x matching metal/purity rate; VAT applies to the rounded components.
export function priceOf(product: Product, catalog: Pick<Catalog, 'rates' | 'vatPercent' | 'metalRates'>): PriceBreakdown {
  if (product.apiPrice) return product.apiPrice;
  const recorded = catalog.metalRates?.find(r => r.metalType === product.metal && r.purity === product.purity);
  const rate = catalog.metalRates ? recorded?.ratePerGram ?? 0 : product.metal === 'Gold' ? catalog.rates[product.purity] ?? 0 : 0;
  const gold = round2(product.netWeight * rate);
  const making = round2(gold * product.makingPercent / 100);
  const stones = round2(product.stoneValue);
  const vat = round2((gold + making + stones) * catalog.vatPercent / 100);
  return { gold, making, stones, vat, total: round2(gold + making + stones + vat), rate, vatPercent: catalog.vatPercent, effectiveDate: recorded?.effectiveDate, available: rate > 0 };
}

export function formatMoney(amount: number, currency: string): string {
  return `${currency} ${amount.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
}

// ---------- Filters and sorting ----------

export interface Range { label: string; min: number; max: number } // min inclusive, max exclusive

export const PRICE_RANGES: readonly Range[] = [
  { label: 'Under 10,000', min: 0, max: 10000 },
  { label: '10,000 to 25,000', min: 10000, max: 25000 },
  { label: '25,000 to 40,000', min: 25000, max: 40000 },
  { label: '40,000 and above', min: 40000, max: Infinity }
];

export const WEIGHT_RANGES: readonly Range[] = [
  { label: 'Under 20 g', min: 0, max: 20 },
  { label: '20 to 60 g', min: 20, max: 60 },
  { label: '60 g and above', min: 60, max: Infinity }
];

export const TYPE_OPTIONS: readonly { value: Category; label: string }[] = [
  { value: 'set', label: 'Sets' },
  { value: 'necklace', label: 'Necklaces' },
  { value: 'earrings', label: 'Earrings' }
];

export type SortKey = 'popular' | 'priceLow' | 'priceHigh' | 'newest';
export const SORT_OPTIONS: readonly { value: SortKey; label: string }[] = [
  { value: 'popular', label: 'Popular' },
  { value: 'priceLow', label: 'Price: low to high' },
  { value: 'priceHigh', label: 'Price: high to low' },
  { value: 'newest', label: 'Newest' }
];

export interface Filters {
  types: Category[];
  metals: string[];
  purities: string[];
  prices: string[]; // range labels
  weights: string[];
  stones: string[]; // "No stones" means a plain metal piece
  occasions: string[];
  collections: string[]; // set from the home page collection tiles
}

export const EMPTY_FILTERS: Filters = { types: [], metals: [], purities: [], prices: [], weights: [], stones: [], occasions: [], collections: [] };
export const PLAIN_GOLD = 'No stones';

export function activeFilterCount(f: Filters): number {
  return f.types.length + f.metals.length + f.purities.length + f.prices.length + f.weights.length + f.stones.length + f.occasions.length + f.collections.length;
}

// A set counts as each kind it contains, so its earrings show under Earrings too.
export function matchesType(product: Product, type: Category): boolean {
  return type === 'set' ? product.category === 'set' : product.kinds.includes(type);
}

const inRange = (value: number, ranges: readonly Range[], labels: string[]) =>
  ranges.filter(r => labels.includes(r.label)).some(r => value >= r.min && value < r.max);

// Within one group any choice may match (OR); across groups all must match (AND).
export function matchesFilters(product: Product, f: Filters, price: number): boolean {
  if (f.types.length && !f.types.some(t => matchesType(product, t))) return false;
  if (f.metals.length && !f.metals.includes(product.metal)) return false;
  if (f.purities.length && !f.purities.includes(product.purity)) return false;
  if (f.prices.length && !inRange(price, PRICE_RANGES, f.prices)) return false;
  if (f.weights.length && !inRange(product.grossWeight, WEIGHT_RANGES, f.weights)) return false;
  if (f.stones.length) {
    const stones = product.stones.length ? product.stones : [PLAIN_GOLD];
    if (!f.stones.some(s => stones.includes(s))) return false;
  }
  if (f.occasions.length && !f.occasions.some(o => product.occasions.includes(o))) return false;
  if (f.collections.length && !f.collections.includes(product.collection)) return false;
  return true;
}

export function sortProducts(list: readonly Product[], key: SortKey, priceOfId: (p: Product) => number): Product[] {
  const copy = [...list];
  switch (key) {
    case 'priceLow': return copy.sort((a, b) => priceOfId(a) - priceOfId(b));
    case 'priceHigh': return copy.sort((a, b) => priceOfId(b) - priceOfId(a));
    case 'newest': return copy.sort((a, b) => b.addedOn.localeCompare(a.addedOn));
    default: return copy.sort((a, b) => a.popularity - b.popularity);
  }
}

// Values offered in the filter panel, taken from the catalog itself.
export function filterValues(products: readonly Product[]): { metals: string[]; purities: string[]; stones: string[]; occasions: string[] } {
  const uniq = (xs: string[]) => [...new Set(xs)].sort();
  const stones = uniq(products.flatMap(p => p.stones));
  return {
    metals: uniq(products.map(p => p.metal)),
    purities: uniq(products.map(p => p.purity)),
    stones: products.some(p => !p.stones.length) ? [PLAIN_GOLD, ...stones] : stones,
    occasions: uniq(products.flatMap(p => p.occasions))
  };
}

// Same collection or same kind of piece, most popular first, not the product itself.
export function similarProducts(product: Product, all: readonly Product[], count = 4): Product[] {
  return all
    .filter(p => p.id !== product.id && (p.collection === product.collection || p.kinds.some(k => product.kinds.includes(k))))
    .sort((a, b) => a.popularity - b.popularity)
    .slice(0, count);
}

// ---------- Try-on parts ----------

// Reads the "parts" query value ("necklace,earrings") and keeps only kinds the product has.
// Empty or unknown means all of them.
export function parseParts(value: string | null, product: Pick<Product, 'kinds'>): PieceKind[] {
  const wanted = (value ?? '').split(',').map(x => x.trim()).filter((x): x is PieceKind => (product.kinds as string[]).includes(x));
  return wanted.length ? wanted : [...product.kinds];
}
