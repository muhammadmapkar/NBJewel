// Role: Restores assumed shop context before rendering and redirects legacy URLs without losing valid product/store/try-on selections.
import { CanActivateFn, DefaultUrlSerializer, Router, UrlTree } from '@angular/router';
import { inject } from '@angular/core';
import { CatalogService } from './catalog.service';
import { StoreService } from './store.service';
import { StoreDirectoryService } from '../customer/store-directory.service';
import { CustomerSession } from '../customer/customer-session';
export function legacyShopUrl(url: string): UrlTree {
  const serializer = new DefaultUrlSerializer(); const original = serializer.parse(url);
  const serialized = serializer.serialize(original); const path = serialized.split(/[?#]/, 1)[0];
  const target = serializer.parse(`/shops/nb-jewel-gold${path === '/' ? '' : path}`);
  target.queryParams = { ...original.queryParams }; delete target.queryParams['source'];
  if (original.queryParams['source'] === 'demo') delete target.queryParams['store'];
  target.fragment = original.fragment; return target;
}
export const legacyPortalRedirect: CanActivateFn = (_route, state) => legacyShopUrl(state.url);
export const shopContextGuard: CanActivateFn = async route => {
  const catalog = inject(CatalogService); const store = inject(StoreService); const directory = inject(StoreDirectoryService); const router = inject(Router);
  const slug = route.paramMap.get('slug') ?? route.pathFromRoot.map(parent => parent.paramMap.get('slug')).find(value => !!value);
  if (!slug) return false;
  catalog.selectShop(slug, route.queryParamMap.get('source') === 'demo' ? null : route.queryParamMap.get('store'));
  store.selectShop(slug); directory.selectShop(slug); await catalog.whenReady();
  if (slug !== catalog.shopSlug()) return false;
  if (route.routeConfig?.path?.startsWith('try/') && !catalog.actionEnabled('tryOn')) return router.createUrlTree(catalog.link('shop'), { queryParams: catalog.linkParams() });
  return true;
};

// Only pieces the seller flagged ask for sign-in; every other try-on stays free.
export const tryOnGuard: CanActivateFn = async route => {
  const catalog = inject(CatalogService); const session = inject(CustomerSession); const router = inject(Router);
  await catalog.whenReady(); // Guards run alongside shopContextGuard, so wait for the catalog here too.
  const piece = catalog.find(route.paramMap.get('id') ?? '');
  if (piece?.tryOnEnabled === false) return router.createUrlTree(catalog.link('p', piece.id), { queryParams: catalog.linkParams() });
  return piece?.tryOnRequiresLogin
    ? session.require('This is an exclusive piece. Sign in or create an account to try it on') : true;
};

export const previewContextGuard: CanActivateFn = async route => {
  const catalog = inject(CatalogService); const store = inject(StoreService); const directory = inject(StoreDirectoryService);
  const slug = route.paramMap.get('slug') ?? route.pathFromRoot.map(parent => parent.paramMap.get('slug')).find(value => !!value);
  if (!slug) return false; catalog.selectPreview(slug, route.queryParamMap.get('store')); store.selectShop(slug); directory.selectShop(slug); await catalog.whenReady(); return slug === catalog.shopSlug();
};
