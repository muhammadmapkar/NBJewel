// Role: Loads and refreshes the scoped ERP catalog and dated rates while the storefront is visible.
// Legacy demo links use this same catalog; missing configuration and API failures fail closed.
import { CanActivateFn } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { Observable, Subscription, forkJoin, map, of, switchMap, timeout } from 'rxjs';
import { STOREFRONT_CONFIG, resolveApiBase } from '../config/storefront-config';
import { ApiPage, ApiProduct, catalogFromApi } from './catalog-api.models';
import { checkedPortal, PortalSettings, PublicPortal } from './portal.models';
import { Catalog, DEFAULT_MAX_RATE_AGE_DAYS, PriceBreakdown, Product, PublicMetalRate, formatMoney, priceOf, rateAgeDays, rateIsStale } from './catalog.models';
type CatalogSnapshot = { catalog: Catalog; portal: PortalSettings | null };
export type CatalogState = { status: 'loading' } | ({ status: 'ready' } & CatalogSnapshot) | { status: 'error' };
@Injectable({ providedIn: 'root' })
export class CatalogService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(STOREFRONT_CONFIG);
  private readonly destroyRef = inject(DestroyRef);
  private polling = false;
  private destroyed = false;
  private startPolling(): void {
    if (this.polling) return;
    this.polling = true;
    const refresh = () => {
      if (!this.destroyed && document.visibilityState === 'visible' && (!this.active || this.active.closed)) this.load(true, true);
    };
    const timer = setInterval(refresh, 20000);
    const page = document;
    const browser = typeof window === 'undefined' ? undefined : window;
    page.addEventListener?.('visibilitychange', refresh);
    browser?.addEventListener?.('focus', refresh);
    this.destroyRef.onDestroy(() => {
      this.destroyed = true; clearInterval(timer); this.active?.unsubscribe(); this.settle();
      page.removeEventListener?.('visibilitychange', refresh); browser?.removeEventListener?.('focus', refresh);
    });
  }
  readonly state = signal<CatalogState>({ status: 'loading' });
  readonly catalog = computed(() => { const s = this.state(); return s.status === 'ready' ? s.catalog : null; });
  readonly products = computed(() => this.catalog()?.products ?? []);
  readonly source = signal<'demo' | 'erp'>('erp');
  readonly storeId = signal<string | null>(null);
  readonly shopSlug = signal<string | null>(null);
  readonly portal = computed(() => { const s = this.state(); return s.status === 'ready' ? s.portal : null; });
  readonly preview = signal(false);
  isRateStale(date?: string): boolean { return rateIsStale(date, this.config.maxRateAgeDays ?? DEFAULT_MAX_RATE_AGE_DAYS); }
  // The oldest rate any shown price relies on, when it is too old to call current. Null when prices are hidden or fresh.
  readonly staleRate = computed(() => {
    const c = this.catalog(); if (!c || !this.showPrices()) return null;
    const oldest = c.products.map(p => priceOf(p, c).effectiveDate).filter((d): d is string => !!d).sort()[0];
    return oldest && this.isRateStale(oldest) ? { date: oldest, days: rateAgeDays(oldest) ?? 0 } : null;
  });
  readonly showPrices = computed(() => this.portal()?.showPrices ?? this.shopSlug() === null);
  selectPreview(slug: string, store: string | null = null): void {
    if (!/^[a-z0-9-]{3,40}$/.test(slug)) throw new Error('Invalid shop.');
    if (this.preview() && slug === this.shopSlug()) { this.storeId.set(store); this.load(true); return; }
    this.active?.unsubscribe(); this.preview.set(true); this.shopSlug.set(slug); this.storeId.set(store); this.requested = false; this.load();
  }
  selectShop(slug: string, store: string | null = null): void {
    if (this.preview()) { this.active?.unsubscribe(); this.preview.set(false); this.requested = false; this.shopSlug.set(null); }
    if (!/^[a-z0-9-]{3,40}$/.test(slug)) throw new Error('Invalid shop.');
    if (slug === this.shopSlug()) { if (store !== this.storeId()) this.selectStore(store); else this.load(); return; }
    this.active?.unsubscribe(); this.shopSlug.set(slug); this.storeId.set(store); this.requested = false; this.state.set({ status: 'loading' }); this.load();
  }
  link(...parts: (string | number)[]): string[] { return ['/shops', this.shopSlug() ?? 'nb-jewel-gold', ...(this.preview() ? ['preview'] : []), ...parts.flatMap(part => String(part).split('/').filter(Boolean))]; }
  contextParams(extra: Record<string, unknown> = {}): Record<string, unknown> { return { ...this.linkParams(), ...extra }; }
  actionEnabled(action: 'bag' | 'reservations' | 'tryOn' | 'enquiries'): boolean { return !this.preview() && this.state().status === 'ready' && (this.shopSlug() === null || this.portal()?.[action] === true); }
  // Try on shows only when the shop allows it and the seller has not switched it off for this piece.
  canTryOn(p: Product): boolean { return this.actionEnabled('tryOn') && p.tryOnEnabled !== false; }
  tryOnProducts(): Product[] { return this.products().filter(p => p.tryOnEnabled !== false); }
  assetUrl(id: string | null | undefined): string | null { if (!id || !/^[a-f0-9]{32}$/.test(id)) return null; const base = resolveApiBase(this.config.apiBaseUrl ?? this.config.portalApiBaseUrl, document.baseURI); return base ? `${base}${this.preview() ? `/api/businesses/${this.shopSlug()}/portal` : `/api/shops/${this.shopSlug()}`}/assets/${id}` : null; }
  enquiry(products: Product[]): string | null {
    const portal = this.portal(); if (!portal || !this.actionEnabled('enquiries') || !/^\+[1-9][0-9]{7,14}$/.test(portal.whatsApp)) return null;
    const lines = products.map(p => { const url = new URL(this.url(this.link('p', p.id).join('/'))); if (this.storeId()) url.searchParams.set('store', this.storeId()!); return `${p.name} (${p.code})${this.showPrices() ? ' ' + this.money(this.price(p).total) : ''} ${url.href}`; });
    return `https://wa.me/${portal.whatsApp.slice(1)}?text=${encodeURIComponent(`Hello ${portal.name}, I would like to enquire about:\n${lines.join('\n')}`)}`;
  }
  readonly linkParams = computed(() => ({ source: this.source(), store: this.storeId() }));
  selectStore(id: string | null, source: 'demo' | 'erp' = 'erp'): void {
    if (source === 'demo') id = null; // Old demo store IDs are not ERP store IDs.
    source = 'erp';
    if (this.storeId() === id && this.source() === source) { this.load(); return; }
    this.storeId.set(id); this.source.set(source); this.load(true);
  }
  private settle: () => void = () => {};
  private readyPromise: Promise<void> = Promise.resolve();
  whenReady(): Promise<void> { return this.readyPromise; }
  private requested = false;
  private active?: Subscription;
  load(force = false, background = false): void {
    if (this.destroyed) return;
    this.startPolling();
    if (this.requested && !force) return;
    this.requested = true; this.active?.unsubscribe(); this.settle(); this.readyPromise = new Promise(resolve => { this.settle = resolve; }); if (!background || this.state().status !== 'ready') this.state.set({ status: 'loading' });
    try {
      if (this.config.error) throw new Error(this.config.error);
      const base = resolveApiBase(this.config.apiBaseUrl ?? this.config.portalApiBaseUrl, document.baseURI);
      if (!base) throw new Error('API not configured.');
      const slug = this.shopSlug();
      const prefix = slug ? `/api/shops/${slug}` : '/api/storefront';
      const configuration: Observable<PortalSettings | null> = slug ? this.http.get<PublicPortal>(`${base}${prefix}`).pipe(map(value => checkedPortal(value, slug))) : of(null);
      const source: Observable<CatalogSnapshot> = this.preview() && slug ? this.previewPage(base, slug) : configuration.pipe(switchMap(settings => {
        return forkJoin({ products: this.apiPage(base, prefix), rates: this.http.get<PublicMetalRate[] | { pricesHidden: boolean; rates: PublicMetalRate[] }>(`${base}${prefix}/metal-rates`) })
          .pipe(map(({ products, rates }) => ({ portal: settings, catalog: catalogFromApi(products, Array.isArray(rates) ? rates : rates.pricesHidden && settings?.showPrices === false ? rates.rates : [], base, slug ? { pricesHidden: settings?.showPrices === false, slug } : undefined) })));
      }));
      // One deadline covers configuration, all product pages and rates, including authenticated preview.
      this.active = source.pipe(timeout({ first: 8000 })).subscribe({ next: snapshot => { this.state.set({ status: 'ready', ...snapshot }); this.settle(); }, error: () => { this.state.set({ status: 'error' }); this.settle(); } });
    } catch { this.state.set({ status: 'error' }); this.settle(); }
  }
  private apiPage(base: string, prefix: string, page = 1, previous: ApiProduct[] = [], expected?: number, store = this.storeId()): Observable<ApiProduct[]> {
    return this.http.get<ApiPage>(`${base}${prefix}/products`, { params: { page, pageSize: 100, ...(store ? { storeId: store } : {}) } }).pipe(switchMap(batch => {
      if (!Array.isArray(batch.items) || !Number.isInteger(batch.totalCount) || batch.totalCount < 0 || batch.totalCount > 10000 ||
          batch.page !== page || batch.pageSize !== 100 || (expected !== undefined && expected !== batch.totalCount)) throw new Error('Invalid catalog pagination.');
      const all = [...previous, ...batch.items];
      if (all.length > batch.totalCount || (all.length < batch.totalCount && batch.items.length !== 100)) throw new Error('Incomplete catalog page.');
      return all.length < batch.totalCount ? this.apiPage(base, prefix, page + 1, all, batch.totalCount, store) : of(all);
    }));
  }
  private previewPage(base: string, slug: string, page = 1, previous: ApiProduct[] = [], revision?: number, expected?: number, store = this.storeId()): Observable<CatalogSnapshot> {
    return this.http.get<{ revision: number; settings: PortalSettings; preview: boolean; products: ApiPage }>(`${base}/api/businesses/${slug}/portal/preview`, { params: { page, ...(store ? { storeId: store } : {}) }, withCredentials: true }).pipe(switchMap(value => {
      const settings = checkedPortal({ slug, revision: value.revision, settings: value.settings }, slug); const batch = value.products;
      if (!value.preview || (revision !== undefined && revision !== value.revision) || !Array.isArray(batch.items) || batch.page !== page || batch.pageSize !== 100 || !Number.isInteger(batch.totalCount) || batch.totalCount < 0 || batch.totalCount > 10000 || (expected !== undefined && expected !== batch.totalCount)) throw new Error('Draft preview changed.');
      const all = [...previous, ...batch.items]; if (all.length > batch.totalCount || (all.length < batch.totalCount && batch.items.length !== 100)) throw new Error('Incomplete preview.');
      if (all.length < batch.totalCount) return this.previewPage(base, slug, page + 1, all, value.revision, batch.totalCount, store);
      const rates: PublicMetalRate[] = []; if (settings.showPrices) for (const product of all) { const p = product.price; if (p && !rates.some(r => r.metalType === product.metalType && r.purity === product.purity)) rates.push({ id: 0, metalType: product.metalType, purity: product.purity, ratePerGram: p.ratePerGram, currency: p.currency, effectiveDate: p.effectiveDate }); }
      return of({ portal: settings, catalog: catalogFromApi(all, rates, base, { pricesHidden: !settings.showPrices, slug, preview: true }) });
    }));
  }
  find(id: string): Product | undefined { return this.products().find(p => p.id === id); }
  price(product: Product): PriceBreakdown { if (!this.showPrices()) return { gold: 0, making: 0, stones: 0, vat: 0, total: 0, rate: 0, available: false }; return priceOf(product, this.catalog() ?? { rates: {}, vatPercent: 0 }); }
  money(amount: number): string { return formatMoney(amount, this.catalog()?.currency ?? 'AED'); }
  url(path: string): string { return new URL(path, document.baseURI).href; }
}

// Restore the catalog source before opening a shared product, camera or account link.
export const catalogContextGuard: CanActivateFn = route => {
  const catalog = inject(CatalogService); const source = route.queryParamMap.get('source');
  if (source === 'demo' || source === 'erp') catalog.selectStore(route.queryParamMap.get('store'), source);
  else catalog.selectStore(route.queryParamMap.get('store'));
  return true;
};
