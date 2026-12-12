// Role: Proves the storefront accepts only the approved portal colour presets, including emerald.
import { expect, it } from 'vitest';
import { PublicPortal, checkedPortal } from './portal.models';

const settings = { name: 'Assumed shop', colorPreset: 'emerald', headline: '', introduction: '', story: '', phone: '', whatsApp: '', email: '', openingHours: '',
  showBanner: true, showCollections: true, showFeatured: true, showStory: true, showStores: true, showMarketRates: true, showPrices: true,
  enquiries: false, tryOn: true, bag: true, reservations: true, visibleCollections: [], featuredItemIds: [], visibleBranchIds: [1] };
const portal = (colorPreset: string) => ({ slug: 'assumed-shop', revision: 1, settings: { ...settings, colorPreset } }) as unknown as PublicPortal;

it('accepts the emerald preset and rejects an unknown one', () => {
  expect(checkedPortal(portal('emerald'), 'assumed-shop').colorPreset).toBe('emerald');
  expect(() => checkedPortal(portal('purple'), 'assumed-shop')).toThrow();
});
