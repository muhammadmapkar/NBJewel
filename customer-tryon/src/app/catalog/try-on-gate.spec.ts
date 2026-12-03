// Role: Proves the seller's "sign in to try on" flag reaches the product and that only flagged pieces ask for sign-in.
import '@angular/compiler';
import { createEnvironmentInjector, EnvironmentInjector, runInInjectionContext } from '@angular/core';
import { ActivatedRouteSnapshot, RouterStateSnapshot, convertToParamMap } from '@angular/router';
import { expect, it, vi } from 'vitest';
import { ApiProduct, catalogFromApi } from './catalog-api.models';
import { CatalogService } from './catalog.service';
import { CustomerSession } from '../customer/customer-session';
import { tryOnGuard } from './business-routing';

function row(id: number, tryOnRequiresLogin?: boolean): ApiProduct {
  return { id, code: `SAMPLE-${id}`, name: 'Sample necklace', category: 'necklace', metalType: 'Gold', purity: '22K', grossWeight: 11, netWeight: 10,
    previewUrl: `/api/storefront/products/${id}/preview?v=11111111111111111111111111111111`, previewAspect: 0.6, price: null,
    storefront: { description: 'Assumed sample', tryOnRequiresLogin } };
}

it('maps the seller flag and defaults unflagged pieces to free try-on', () => {
  const catalog = catalogFromApi([row(1, true), row(2), row(3, false)], [], 'https://api.example.test', { pricesHidden: true });
  expect(catalog.products.map(p => p.tryOnRequiresLogin)).toEqual([true, false, false]);
});

function gate(flagged: boolean) {
  const require = vi.fn(async () => true);
  const injector = createEnvironmentInjector([
    { provide: CatalogService, useValue: { whenReady: async () => undefined, find: (id: string) => id === '7' ? { id, tryOnRequiresLogin: flagged } : undefined } },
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
