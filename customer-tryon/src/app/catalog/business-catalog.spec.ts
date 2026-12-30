// Role: Proves assumed shop selection clears old data, applies live price policy, preserves links and uses published enquiry destinations.
import '@angular/compiler';
import { createEnvironmentInjector, EnvironmentInjector, ɵINJECTOR_SCOPE, provideZonelessChangeDetection } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, expect, it, vi } from 'vitest';
import { CatalogService } from './catalog.service';
import { STOREFRONT_CONFIG } from '../config/storefront-config';
let injector: EnvironmentInjector; let http: HttpTestingController; let service: CatalogService;
const api = 'https://api.example.test';
const settings = { name: 'Assumed wholesale', colorPreset: 'gold', headline: 'Assumed headline', introduction: '', story: '', showPrices: false, enquiries: true, whatsApp: '+12025550123', phone: '', email: '', openingHours: '', tryOn: false, bag: false, reservations: false, showBanner: true, showCollections: true, showFeatured: true, showStory: true, showStores: true, showMarketRates: false, visibleCollections: [], featuredItemIds: [], visibleBranchIds: [1] };
function product(slug: string) { return { id: 7, code: 'WS-ONLY', name: 'Assumed necklace', category: 'necklace', metalType: 'Gold', purity: '22K', grossWeight: 10, netWeight: 10, previewUrl: `/api/shops/${slug}/products/7/preview?v=11111111111111111111111111111111`, previewAspect: 1, price: null }; }
function setup() { vi.stubGlobal('document', { baseURI: 'https://shop.example.test/' }); injector = createEnvironmentInjector([provideZonelessChangeDetection(), { provide: ɵINJECTOR_SCOPE, useValue: 'root' }, { provide: STOREFRONT_CONFIG, useValue: { apiBaseUrl: api } }, CatalogService, provideHttpClient(), provideHttpClientTesting()], null as unknown as EnvironmentInjector); http = injector.get(HttpTestingController); service = injector.get(CatalogService); }
function finish(slug: string, policy = settings) { http.expectOne(`${api}/api/shops/${slug}`).flush({ slug, revision: 1, settings: policy }); http.expectOne(`${api}/api/shops/${slug}/products?page=1&pageSize=100`).flush({ items: [product(slug)], page: 1, pageSize: 100, totalCount: 1 }); http.expectOne(`${api}/api/shops/${slug}/metal-rates`).flush({ pricesHidden: true, rates: [] }); }
afterEach(() => { http?.verify(); injector?.destroy(); vi.useRealTimers(); vi.unstubAllGlobals(); });
it('uses scoped API-only data and accepts absent prices only under the published hidden policy', () => { setup(); service.selectShop('sample-wholesale'); finish('sample-wholesale'); expect(service.state().status).toBe('ready'); expect(service.showPrices()).toBe(false); expect(service.products()[0].apiPrice).toBeUndefined(); expect(service.actionEnabled('bag')).toBe(false); http.expectNone('https://shop.example.test/catalog/catalog.json'); });
it('clears the prior business immediately and cancels its pending catalog request', () => { setup(); service.selectShop('first-shop'); http.expectOne(`${api}/api/shops/first-shop`).flush({ slug: 'first-shop', revision: 1, settings }); const oldProducts = http.expectOne(`${api}/api/shops/first-shop/products?page=1&pageSize=100`); const oldRates = http.expectOne(`${api}/api/shops/first-shop/metal-rates`); service.selectShop('sample-wholesale'); expect(oldProducts.cancelled).toBe(true); expect(oldRates.cancelled).toBe(true); expect(service.products()).toEqual([]); expect(service.portal()).toBeNull(); finish('sample-wholesale'); expect(service.products()[0].code).toBe('WS-ONLY'); });
it('keeps product and navigation links scoped and builds enquiry text from the published name and number', () => { setup(); service.selectShop('sample-wholesale'); finish('sample-wholesale'); expect(service.link('p', '7')).toEqual(['/shops', 'sample-wholesale', 'p', '7']); expect(service.link()).toEqual(['/shops', 'sample-wholesale']); service.storeId.set('1'); const url = service.enquiry(service.products())!; expect(url).toContain('https://wa.me/12025550123?text='); expect(decodeURIComponent(url)).toContain('Assumed wholesale'); expect(decodeURIComponent(url)).toContain('/shops/sample-wholesale/p/7?store=1'); expect(decodeURIComponent(url)).not.toContain('AED'); });
it('shows an unavailable state with no catalog fallback for an offline or unknown shop', () => { setup(); service.selectShop('offline-shop'); http.expectOne(`${api}/api/shops/offline-shop`).flush({}, { status: 404, statusText: 'Not Found' }); expect(service.state().status).toBe('error'); expect(service.products()).toEqual([]); expect(service.portal()).toBeNull(); http.expectNone(`${api}/api/storefront/products?page=1&pageSize=100`); });
it('uses authenticated draft preview data and disables every customer action', () => {
  setup(); service.selectPreview('sample-wholesale');
  const request = http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`); expect(request.request.withCredentials).toBe(true);
  request.flush({ revision: 2, settings: { ...settings, bag: true, tryOn: true }, preview: true, products: { items: [{ ...product('sample-wholesale'), previewUrl: '/api/businesses/sample-wholesale/portal/products/7/preview?v=11111111111111111111111111111111' }], totalCount: 1, page: 1, pageSize: 100 } });
  expect(service.state().status).toBe('ready'); expect(service.preview()).toBe(true); expect(service.actionEnabled('bag')).toBe(false); expect(service.actionEnabled('tryOn')).toBe(false); expect(service.enquiry(service.products())).toBeNull(); http.expectNone(`${api}/api/shops/sample-wholesale`);
});
it('revalidates staff authentication instead of reusing a cached draft on another preview navigation', () => {
  setup(); service.selectPreview('sample-wholesale');
  http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`).flush({ revision: 2, settings, preview: true, products: { items: [], totalCount: 0, page: 1, pageSize: 100 } });
  service.selectPreview('sample-wholesale'); expect(service.portal()).toBeNull();
  http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`).flush({}, { status: 401, statusText: 'Unauthorized' });
  expect(service.state().status).toBe('error'); expect(service.products()).toEqual([]);
});

it('keeps selected store filtering in authenticated preview requests', () => {
  setup(); service.selectPreview('sample-wholesale');
  const response = { revision: 2, settings, preview: true, products: { items: [], totalCount: 0, page: 1, pageSize: 100 } };
  http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`).flush(response);
  service.selectStore('1'); http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1&storeId=1`).flush(response);
  expect(service.state().status).toBe('ready');
});

function liveEvents() {
  vi.useFakeTimers(); setup();
  const page = Object.assign(new EventTarget(), { baseURI: 'https://shop.example.test/', visibilityState: 'visible' });
  vi.stubGlobal('document', page); vi.stubGlobal('window', new EventTarget());
}
it('polls authenticated preview without public fallback and fails closed after authentication expires', () => {
  liveEvents(); service.selectPreview('sample-wholesale');
  const response = { revision: 2, settings, preview: true, products: { items: [ { ...product('sample-wholesale'), previewUrl: '/api/businesses/sample-wholesale/portal/products/7/preview?v=11111111111111111111111111111111' } ], totalCount: 1, page: 1, pageSize: 100 } };
  http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`).flush(response);
  vi.advanceTimersByTime(20000); expect(service.state().status).toBe('ready');
  const refresh = http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`); expect(refresh.request.withCredentials).toBe(true);
  refresh.flush({}, { status: 401, statusText: 'Unauthorized' });
  expect(service.state().status).toBe('error'); expect(service.products()).toEqual([]); expect(service.portal()).toBeNull();
  http.expectNone(request => request.url.includes('/api/shops/'));
});
it('cancels a pending private preview before switching to the public shop even with the same slug', () => {
  liveEvents(); service.selectPreview('sample-wholesale');
  const pending = http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`);
  service.selectShop('sample-wholesale'); expect(pending.cancelled).toBe(true); expect(service.preview()).toBe(false);
  finish('sample-wholesale'); expect(service.state().status).toBe('ready');
});
it('cancels a polling request on store and shop changes and retains the new store across pagination', () => {
  liveEvents(); service.selectShop('sample-wholesale'); finish('sample-wholesale'); vi.advanceTimersByTime(20000);
  const old = http.expectOne(`${api}/api/shops/sample-wholesale`);
  service.selectStore('2'); expect(old.cancelled).toBe(true);
  http.expectOne(`${api}/api/shops/sample-wholesale`).flush({ slug: 'sample-wholesale', revision: 2, settings });
  http.expectOne(`${api}/api/shops/sample-wholesale/products?page=1&pageSize=100&storeId=2`).flush({ items: Array.from({ length: 100 }, (_, i) => ({ ...product('sample-wholesale'), id: i + 1 })), totalCount: 101, page: 1, pageSize: 100 });
  const second = http.expectOne(`${api}/api/shops/sample-wholesale/products?page=2&pageSize=100&storeId=2`);
  const rates = http.expectOne(`${api}/api/shops/sample-wholesale/metal-rates`);
  service.selectShop('other-shop', '3'); expect(second.cancelled).toBe(true); expect(rates.cancelled).toBe(true); expect(service.products()).toEqual([]);
  http.expectOne(`${api}/api/shops/other-shop`).flush({ slug: 'other-shop', revision: 1, settings });
  http.expectOne(`${api}/api/shops/other-shop/products?page=1&pageSize=100&storeId=3`).flush({ items: [product('other-shop')], totalCount: 1, page: 1, pageSize: 100 });
  http.expectOne(`${api}/api/shops/other-shop/metal-rates`).flush({ pricesHidden: true, rates: [] });
  vi.advanceTimersByTime(20000);
  http.expectOne(`${api}/api/shops/other-shop`).flush({ slug: 'other-shop', revision: 2, settings });
  http.expectOne(`${api}/api/shops/other-shop/products?page=1&pageSize=100&storeId=3`).flush({ items: [], totalCount: 0, page: 1, pageSize: 100 });
  http.expectOne(`${api}/api/shops/other-shop/metal-rates`).flush({ pricesHidden: true, rates: [] }); expect(service.products()).toEqual([]);
});

function pricedProduct(slug: string, id = 7) {
  return { ...product(slug), id, name: 'Fresh priced design', previewUrl: `/api/shops/${slug}/products/${id}/preview?v=11111111111111111111111111111111`, price: {
    itemId: id, currency: 'AED', ratePerGram: 10, metalValue: 100, makingType: 'flat', makingValue: 0, makingCharge: 0, stoneValue: 0, vatPercent: 0, vatAmount: 0, totalPrice: 100, effectiveDate: '2026-11-17'
  } };
}
it('commits newly permitted prices and actions only with their matching complete catalog', () => {
  liveEvents(); service.selectShop('sample-wholesale'); finish('sample-wholesale'); const old = service.products()[0]; const oldPolicy = service.portal();
  vi.advanceTimersByTime(20000);
  http.expectOne(`${api}/api/shops/sample-wholesale`).flush({ slug: 'sample-wholesale', revision: 2, settings: { ...settings, showPrices: true, bag: true } });
  const products = http.expectOne(`${api}/api/shops/sample-wholesale/products?page=1&pageSize=100`); const rates = http.expectOne(`${api}/api/shops/sample-wholesale/metal-rates`);
  expect(service.portal()).toBe(oldPolicy); expect(service.showPrices()).toBe(false); expect(service.actionEnabled('bag')).toBe(false); expect(service.products()[0]).toBe(old);
  products.flush({ items: [pricedProduct('sample-wholesale')], totalCount: 1, page: 1, pageSize: 100 });
  expect(service.showPrices()).toBe(false); expect(service.actionEnabled('bag')).toBe(false); expect(service.products()[0]).toBe(old);
  rates.flush([]); expect(service.showPrices()).toBe(true); expect(service.actionEnabled('bag')).toBe(true); expect(service.price(service.products()[0]).total).toBe(100); expect(service.products()[0].name).toBe('Fresh priced design');
});
it('never exposes an enabling policy from an incomplete or cancelled refresh', () => {
  liveEvents(); service.selectShop('sample-wholesale'); finish('sample-wholesale'); vi.advanceTimersByTime(20000);
  http.expectOne(`${api}/api/shops/sample-wholesale`).flush({ slug: 'sample-wholesale', revision: 2, settings: { ...settings, showPrices: true, bag: true } });
  const products = http.expectOne(`${api}/api/shops/sample-wholesale/products?page=1&pageSize=100`); const rates = http.expectOne(`${api}/api/shops/sample-wholesale/metal-rates`);
  expect(service.showPrices()).toBe(false); expect(service.actionEnabled('bag')).toBe(false);
  products.flush({}, { status: 503, statusText: 'Unavailable' }); expect(rates.cancelled).toBe(true); expect(service.portal()).toBeNull(); expect(service.products()).toEqual([]); expect(service.actionEnabled('bag')).toBe(false);
  window.dispatchEvent(new Event('focus')); http.expectOne(`${api}/api/shops/sample-wholesale`).flush({ slug: 'sample-wholesale', revision: 2, settings: { ...settings, showPrices: true, bag: true } });
  const cancelled = http.expectOne(`${api}/api/shops/sample-wholesale/products?page=1&pageSize=100`); const cancelledRates = http.expectOne(`${api}/api/shops/sample-wholesale/metal-rates`);
  service.selectShop('other-shop'); expect(cancelled.cancelled).toBe(true); expect(cancelledRates.cancelled).toBe(true); expect(service.portal()).toBeNull(); finish('other-shop'); expect(service.showPrices()).toBe(false); expect(service.actionEnabled('bag')).toBe(false);
});
it.each(['configuration', 'products', 'rates', 'pagination'])('times out a stalled %s within the total refresh budget and recovers on the next poll', stage => {
  liveEvents(); service.selectShop('sample-wholesale'); finish('sample-wholesale', { ...settings, bag: true }); vi.advanceTimersByTime(20000);
  const config = http.expectOne(`${api}/api/shops/sample-wholesale`); let pending = config; let rates: typeof config | undefined;
  if (stage !== 'configuration') {
    vi.advanceTimersByTime(2000); config.flush({ slug: 'sample-wholesale', revision: 2, settings: { ...settings, bag: true } });
    pending = http.expectOne(`${api}/api/shops/sample-wholesale/products?page=1&pageSize=100`); rates = http.expectOne(`${api}/api/shops/sample-wholesale/metal-rates`);
    if (stage === 'rates') { vi.advanceTimersByTime(4000); pending.flush({ items: [product('sample-wholesale')], totalCount: 1, page: 1, pageSize: 100 }); pending = rates; }
    else if (stage === 'pagination') {
      vi.advanceTimersByTime(4000); pending.flush({ items: Array.from({ length: 100 }, (_, i) => ({ ...product('sample-wholesale'), id: i + 1, previewUrl: `/api/shops/sample-wholesale/products/${i + 1}/preview?v=11111111111111111111111111111111` })), totalCount: 101, page: 1, pageSize: 100 });
      pending = http.expectOne(`${api}/api/shops/sample-wholesale/products?page=2&pageSize=100`);
    }
  }
  const remaining = stage === 'configuration' ? 8000 : stage === 'products' ? 6000 : 2000;
  vi.advanceTimersByTime(remaining - 1); window.dispatchEvent(new Event('focus')); http.expectNone(() => true); expect(service.actionEnabled('bag')).toBe(true);
  vi.advanceTimersByTime(1); expect(pending.cancelled).toBe(true); if (rates && stage !== 'rates') expect(rates.cancelled).toBe(true);
  expect(service.state().status).toBe('error'); expect(service.portal()).toBeNull(); expect(service.products()).toEqual([]); expect(service.actionEnabled('bag')).toBe(false);
  vi.advanceTimersByTime(12000); finish('sample-wholesale'); expect(service.state().status).toBe('ready');
});
it('times out the whole authenticated preview pagination and retries without public fallback', () => {
  liveEvents(); service.selectPreview('sample-wholesale');
  const previewProduct = { ...product('sample-wholesale'), previewUrl: '/api/businesses/sample-wholesale/portal/products/7/preview?v=11111111111111111111111111111111' };
  const response = { revision: 1, settings, preview: true, products: { items: [previewProduct], totalCount: 1, page: 1, pageSize: 100 } };
  http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`).flush(response); const oldPolicy = service.portal();
  vi.advanceTimersByTime(20000); const first = http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`); expect(first.request.withCredentials).toBe(true);
  vi.advanceTimersByTime(6000); first.flush({ ...response, revision: 2, settings: { ...settings, headline: 'New draft' }, products: { items: Array.from({ length: 100 }, (_, i) => ({ ...previewProduct, id: i + 1 })), totalCount: 101, page: 1, pageSize: 100 } });
  const second = http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=2`); expect(second.request.withCredentials).toBe(true);
  expect(service.portal()).toBe(oldPolicy); vi.advanceTimersByTime(1999); expect(service.state().status).toBe('ready'); vi.advanceTimersByTime(1);
  expect(second.cancelled).toBe(true); expect(service.portal()).toBeNull(); expect(service.state().status).toBe('error'); expect(service.products()).toEqual([]);
  window.dispatchEvent(new Event('focus')); const retry = http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`); expect(retry.request.withCredentials).toBe(true); retry.flush(response);
  expect(service.state().status).toBe('ready'); expect(service.actionEnabled('bag')).toBe(false); http.expectNone(request => request.url.includes('/api/shops/'));
});
it('commits matching preview prices and draft settings only after the last authenticated page', () => {
  liveEvents(); service.selectPreview('sample-wholesale');
  const initial = { revision: 1, settings, preview: true, products: { items: [], totalCount: 0, page: 1, pageSize: 100 } };
  http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`).flush(initial); const oldPolicy = service.portal();
  vi.advanceTimersByTime(20000);
  const revisedSettings = { ...settings, showPrices: true, headline: 'Updated private preview', bag: true };
  const row = (id: number) => ({ ...pricedProduct('sample-wholesale', id), previewUrl: `/api/businesses/sample-wholesale/portal/products/${id}/preview?v=11111111111111111111111111111111` });
  http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=1`).flush({ revision: 2, settings: revisedSettings, preview: true, products: { items: Array.from({ length: 100 }, (_, i) => row(i + 1)), totalCount: 101, page: 1, pageSize: 100 } });
  const last = http.expectOne(`${api}/api/businesses/sample-wholesale/portal/preview?page=2`); expect(last.request.withCredentials).toBe(true);
  expect(service.portal()).toBe(oldPolicy); expect(service.showPrices()).toBe(false); expect(service.products()).toEqual([]);
  last.flush({ revision: 2, settings: revisedSettings, preview: true, products: { items: [row(101)], totalCount: 101, page: 2, pageSize: 100 } });
  expect(service.portal()?.headline).toBe('Updated private preview'); expect(service.showPrices()).toBe(true); expect(service.products()).toHaveLength(101); expect(service.price(service.products()[0]).total).toBe(100); expect(service.actionEnabled('bag')).toBe(false);
});
