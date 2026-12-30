// Role: Proves rate age and local-date helpers and that the Metal Rates screen posts a rate and refreshes the shared list.
import '@angular/compiler';
import { createEnvironmentInjector, EnvironmentInjector, ɵINJECTOR_SCOPE, provideZonelessChangeDetection, runInInjectionContext } from '@angular/core';
import { of, throwError } from 'rxjs';
import { expect, it, vi } from 'vitest';
import { MetalRatesComponent } from '../../features/catalog/metal-rates.component';
import { MetalRate } from '../models';
import { ItemDataService } from './item-data.service';
import { RateTicker, localIsoDate, rateAgeDays } from './rate-ticker.service';

const noon = new Date(2026, 10, 19, 12, 0);

it('counts whole calendar days and never goes negative', () => {
  expect(rateAgeDays('2026-11-19', noon)).toBe(0);
  expect(rateAgeDays('2026-11-16', noon)).toBe(3);
  expect(rateAgeDays('2026-09-30', noon)).toBe(50);
  expect(rateAgeDays('2026-11-20', noon)).toBe(0);
  expect(rateAgeDays('not a date', noon)).toBeGreaterThan(100000);
  expect(localIsoDate(new Date(2026, 0, 5))).toBe('2026-01-05');
});

function setup(addMetalRate: ItemDataService['addMetalRate']) {
  const rates: MetalRate[] = [{ id: 2, metalType: 'Gold', purity: '22K', ratePerGram: 66, currency: 'AED', effectiveDate: '2026-09-30' }];
  const getLatestMetalRates = vi.fn(() => of(rates));
  const injector = createEnvironmentInjector([
    provideZonelessChangeDetection(), { provide: ɵINJECTOR_SCOPE, useValue: 'root' },
    { provide: ItemDataService, useValue: { getLatestMetalRates, addMetalRate } }
  ], null as unknown as EnvironmentInjector);
  const component = runInInjectionContext(injector, () => new MetalRatesComponent());
  return { injector, component, getLatestMetalRates, ticker: injector.get(RateTicker) };
}

it('posts the chosen rate with a local date, then reloads the shared rates', () => {
  const add = vi.fn((r: { ratePerGram: number }) => of({ id: 9, metalType: 'Gold', purity: '22K', ratePerGram: r.ratePerGram, currency: 'AED', effectiveDate: '2026-11-19' }));
  const { injector, component, getLatestMetalRates, ticker } = setup(add as unknown as ItemDataService['addMetalRate']);
  try {
    expect(ticker.rates()).toHaveLength(1);
    expect(component.pairs()).toEqual(['Gold|22K']);
    component.form.setValue({ pair: 'Gold|22K', rate: 71.5, date: '2026-11-19' });
    component.save();
    expect(add).toHaveBeenCalledWith({ metalType: 'Gold', purity: '22K', ratePerGram: 71.5, effectiveDate: '2026-11-19' });
    expect(component.saveNote()).toContain('AED 71.50');
    expect(getLatestMetalRates).toHaveBeenCalledTimes(2); // once on open, once after saving
  } finally { injector.destroy(); }
});

it('does not post an empty or non-positive form and shows the API message on refusal', () => {
  const add = vi.fn(() => throwError(() => new Error('Rate per gram must be greater than 0.')));
  const { injector, component } = setup(add as unknown as ItemDataService['addMetalRate']);
  try {
    component.save();
    expect(add).not.toHaveBeenCalled();
    component.form.setValue({ pair: 'Gold|22K', rate: 0, date: '2026-11-19' });
    component.save();
    expect(add).not.toHaveBeenCalled();
    component.form.setValue({ pair: 'Gold|22K', rate: 5, date: '2026-11-19' });
    component.save();
    expect(component.saveError()).toBe('Rate per gram must be greater than 0.');
    expect(component.saving()).toBe(false);
  } finally { injector.destroy(); }
});
