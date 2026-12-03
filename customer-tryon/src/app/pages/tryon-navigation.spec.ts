// Role: Checks that camera design/piece changes retain the selected store in shareable URLs.
import '@angular/compiler';
import { signal } from '@angular/core';
import { expect, it, vi } from 'vitest';
import { TryonPage } from './tryon.page';
import { CatalogService } from '../catalog/catalog.service';
import { PieceKind, Product } from '../catalog/catalog.models';
it('keeps ERP store context when toggling pieces and changing designs', () => {
  const navigate = vi.fn(); const route = {};
  const page = { parts: signal<PieceKind[]>(['necklace', 'earrings']), productId: signal('7'), route,
    catalog: { preview: () => false, shopSlug: () => 'sample-wholesale', link: CatalogService.prototype.link, linkParams: () => ({ source: 'erp', store: '2' }) }, router: { navigate } } as unknown as TryonPage;
  TryonPage.prototype.togglePart.call(page, 'earrings');
  expect(navigate).toHaveBeenLastCalledWith([], { relativeTo: route, queryParams: { source: 'erp', store: '2', parts: 'necklace' }, replaceUrl: true });
  TryonPage.prototype.switchTo.call(page, { id: '8' } as Product);
  expect(navigate).toHaveBeenLastCalledWith(['/shops', 'sample-wholesale', 'try', '8'], { queryParams: { source: 'erp', store: '2' }, replaceUrl: true });
});

function refreshingPage() {
  const product = signal({ id: '7', kinds: ['necklace', 'earrings'], parts: { necklace: { image: 'old.png' } } } as Product);
  const page = {
    catalog: { state: () => ({ status: 'ready' }), actionEnabled: () => true, shopSlug: signal('first-shop'), storeId: signal<string | null>(null), preview: signal(false) }, product,
    productId: signal('7'), partsQuery: signal<string | null>(null), parts: signal<PieceKind[]>([]),
    selectionFor: '', imagesFor: '', cameraStarted: true, destroyed: false, phase: signal('running'),
    loadImages: vi.fn(), resetMotion: vi.fn(), stopCamera: vi.fn(), startCamera: vi.fn()
  };
  return { page, product, apply: () => (TryonPage.prototype as unknown as { applyProduct(this: typeof page): void }).applyProduct.call(page) };
}
it('retains chosen pieces and camera while refreshing the selected design and reloads revised images', () => {
  const { page, product, apply } = refreshingPage(); apply(); page.parts.set(['earrings']); page.loadImages.mockClear(); page.resetMotion.mockClear();
  product.set({ ...product(), name: 'Updated name' }); apply();
  expect(page.parts()).toEqual(['earrings']); expect(page.loadImages).not.toHaveBeenCalled(); expect(page.stopCamera).not.toHaveBeenCalled();
  product.set({ ...product(), parts: { necklace: { image: 'revised.png' } } } as Product); apply();
  expect(page.loadImages).toHaveBeenCalledOnce(); expect(page.parts()).toEqual(['earrings']); expect(page.startCamera).not.toHaveBeenCalled();
});
it('stops try-on when the selected design or live try-on availability is withdrawn', () => {
  const { page, apply } = refreshingPage(); apply(); page.catalog.actionEnabled = () => false; apply();
  expect(page.stopCamera).toHaveBeenCalledOnce(); expect(page.phase()).toBe('missing');
});
it('ignores image completions from replaced revisions and a destroyed camera', async () => {
  const pending: { onload?: () => void; onerror?: () => void; src?: string; crossOrigin?: string }[] = [];
  vi.stubGlobal('Image', class { constructor() { pending.push(this); } });
  const page = { catalog: { url: (path: string) => path }, imagesFor: 'revision-one', images: {}, destroyed: false };
  const load = (signature: string) => (TryonPage.prototype as unknown as { loadImages(this: typeof page, product: Product, signature: string): Promise<void> }).loadImages.call(page, { id: '7', parts: { necklace: { image: `${signature}.png` } } } as Product, signature);
  try {
    const old = load('revision-one'); page.imagesFor = 'revision-two'; const current = load('revision-two');
    pending[1].onload?.(); await current; expect(page.images).toEqual({ necklace: pending[1], earringLeft: undefined, earringRight: undefined, tikka: undefined }); const images = page.images; pending[0].onload?.(); await old; expect(page.images).toBe(images);
    const late = load('revision-two'); page.destroyed = true; pending[2].onload?.(); await late; expect(page.images).toBe(images);
  } finally { vi.unstubAllGlobals(); }
});

it('keeps every piece off during catalog refresh and restores route selection after a shop change', () => {
  const { page, apply } = refreshingPage(); apply(); page.parts.set([]); apply(); expect(page.parts()).toEqual([]);
  page.catalog.shopSlug.set('other-shop'); apply(); expect(page.parts()).toEqual(['necklace', 'earrings']);
  page.parts.set(['earrings']); page.catalog.storeId.set('2'); apply(); expect(page.parts()).toEqual(['necklace', 'earrings']);
});
