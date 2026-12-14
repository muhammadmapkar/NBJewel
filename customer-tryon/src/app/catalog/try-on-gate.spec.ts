// Role: Proves the seller's try-on flags (on/off and sign-in) reach the product and that the guard obeys them.
import '@angular/compiler';
import { createEnvironmentInjector, EnvironmentInjector, runInInjectionContext } from '@angular/core';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, convertToParamMap } from '@angular/router';
import { expect, it, vi } from 'vitest';
import { ApiProduct, catalogFromApi } from './catalog-api.models';
import { CatalogService } from './catalog.service';
import { CustomerSession } from '../customer/customer-session';
import { tryOnGuard } from './business-routing';

function row(id: number, tryOnRequiresLogin?: boolean, tryOnEnabled?: boolean): ApiProduct {
  return { id, code: `SAMPLE-${id}`, name: 'Sample necklace', category: 'necklace', metalType: 'Gold', purity: '22K', grossWeight: 11, netWeight: 10,
    previewUrl: `/api/storefront/products/${id}/preview?v=11111111111111111111111111111111`, previewAspect: 0.6, price: null,
    storefront: { description: 'Assumed sample', tryOnRequiresLogin, tryOnEnabled } };
}

it('maps the seller flag and defaults unflagged pieces to free try-on', () => {
  const catalog = catalogFromApi([row(1, true), row(2), row(3, false)], [], 'https://api.example.test', { pricesHidden: true });
  expect(catalog.products.map(p => p.tryOnRequiresLogin)).toEqual([true, false, false]);
});

it('keeps try-on on unless the seller switched it off for that piece', () => {
  const catalog = catalogFromApi([row(1), row(2, false, true), row(3, false, false)], [], 'https://api.example.test', { pricesHidden: true });
  expect(catalog.products.map(p => p.tryOnEnabled)).toEqual([true, true, false]);
});

function gate(flagged: boolean, tryOnEnabled = true) {
  const require = vi.fn(async () => true);
  const injector = createEnvironmentInjector([
    { provide: CatalogService, useValue: { whenReady: async () => undefined, find: (id: string) => id === '7' ? { id, tryOnRequiresLogin: flagged, tryOnEnabled } : undefined,
      link: (...parts: string[]) => ['/shops', 'sample', ...parts], linkParams: () => ({}) } },
    { provide: Router, useValue: { createUrlTree: (commands: string[]) => commands.join('/') } },
    { provide: CustomerSession, useValue: { require } }
  ], null as unknown as EnvironmentInjector);
  const result = runInInjectionContext(injector, () => tryOnGuard({ paramMap: convertToParamMap({ id: '7' }) } as ActivatedRouteSnapshot, {} as RouterStateSnapshot));
  return { result, require };
}

it('asks for sign-in only when the piece is flagged', async () => {
  const flagged = gate(true);
  expect(await flagged.result).toBe(true);
  expect(flagged.require).toHaveBeenCalledOnce();
  const free = gate(false);
  expect(await free.result).toBe(true);
  expect(free.require).not.toHaveBeenCalled();
});

it('sends a piece with try-on switched off back to its product page', async () => {
  const off = gate(false, false);
  expect(await off.result).toBe('/shops/sample/p/7');
  expect(off.require).not.toHaveBeenCalled();
});
